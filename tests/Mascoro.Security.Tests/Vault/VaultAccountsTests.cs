using Mascoro.Application.Common;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Tests.Vault;

/// <summary>
/// Phase 11 (Entscheidung JMX): eigene Konten mit Schlüssel-Trennung. Jedes Konto erhält — verschlüsselt mit seinem
/// eigenen Passwort — nur die Schlüssel seiner Rolle. Admin und Viewer besitzen den Schlüssel für Originalwerte nicht.
/// </summary>
public sealed class VaultAccountsTests : IDisposable
{
    private static readonly Argon2idParameters FastKdf = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);
    private static readonly NewAccount Admin = new("admin.krause", "Admin#Passwort26");
    private static readonly NewAccount Operator = new("op.yilmaz", "Operator#Passwort26");

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-account-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private readonly List<IDisposable> _open = [];

    public VaultAccountsTests()
    {
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "vault.db");
        VaultAccounts.SetUp(_path, Admin, Operator, FastKdf);
    }

    public void Dispose()
    {
        foreach (var d in _open)
            d.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private async Task<VaultAccess> SignIn(NewAccount account) => Keep(await VaultAccounts.SignInAsync(_path, account.UserName, account.Password));
    private T Keep<T>(T d) where T : IDisposable { _open.Add(d); return d; }

    private void Sql(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={_path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static Token TokenFor(Guid doc) => new(TestCodes.Placeholder(), doc, EntityType.Person);

    // ── Einrichten + Anmelden ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Both_initial_accounts_can_sign_in_with_their_role()
    {
        var admin = await SignIn(Admin);
        var op = await SignIn(Operator);

        (admin.UserName, admin.Role).Should().Be(("admin.krause", UserRole.Admin));
        (op.UserName, op.Role).Should().Be(("op.yilmaz", UserRole.Operator));
    }

    [Fact]
    public async Task User_names_are_case_insensitive()
    {
        Keep(await VaultAccounts.SignInAsync(_path, "OP.Yilmaz", Operator.Password)).Role.Should().Be(UserRole.Operator);
    }

    [Theory]
    [InlineData("op.yilmaz", "falsch#Passwort26")]
    [InlineData("niemand", "Operator#Passwort26")]
    public async Task Wrong_password_and_unknown_user_look_the_same(string user, string password)
    {
        var act = () => VaultAccounts.SignInAsync(_path, user, password);

        (await act.Should().ThrowAsync<VaultException>()).WithMessage("Benutzername oder Passwort falsch.");
    }

    [Fact]
    public void Set_up_never_overwrites_an_existing_vault()
    {
        var act = () => VaultAccounts.SetUp(_path, Admin, Operator, FastKdf);

        act.Should().Throw<VaultException>();
    }

    [Theory]
    [InlineData("gleich", "gleich")]
    [InlineData("Gleich", "gleich")]
    [InlineData("", "op")]
    public void Set_up_needs_two_different_named_accounts(string admin, string op)
    {
        var act = () => VaultAccounts.SetUp(Path.Combine(_dir, "neu.db"), Admin with { UserName = admin }, Operator with { UserName = op }, FastKdf);

        act.Should().Throw<ArgumentException>();
        File.Exists(Path.Combine(_dir, "neu.db")).Should().BeFalse();
    }

    [Fact]
    public void Passwords_need_at_least_12_characters()
    {
        var act = () => VaultAccounts.SetUp(Path.Combine(_dir, "neu.db"), Admin with { Password = "Kurz#2026ab" }, Operator, FastKdf);

        act.Should().Throw<ArgumentException>().WithMessage("*12*");
    }

    [Fact]
    public void Old_single_password_access_does_not_work_on_an_account_vault()
    {
        var act = () => SqliteVaultRepository.Open(_path, Admin.Password);

        act.Should().Throw<VaultException>();
    }

    // ── Schlüssel-Trennung ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Only_the_operator_holds_the_keys_for_original_values()
    {
        var admin = await SignIn(Admin);
        var op = await SignIn(Operator);

        op.Capabilities.Should().BeEquivalentTo(Enum.GetValues<VaultCapability>().Except([VaultCapability.AccountAdministration]));
        admin.Capabilities.Should().NotContain([VaultCapability.Originals, VaultCapability.TokenSigning]);
    }

    [Fact]
    public async Task Admin_cannot_read_what_the_operator_stored()
    {
        var op = await SignIn(Operator);
        var doc = Guid.CreateVersion7();
        var token = TokenFor(doc);
        await op.Vault.StoreTokenAsync(token, "Petra Wollny");
        var admin = await SignIn(Admin);

        await FluentActions.Awaiting(() => admin.Vault.RetrieveTokenAsync(token.Value)).Should().ThrowAsync<UnauthorizedAccessException>();
        (await op.Vault.RetrieveTokenAsync(token.Value))!.Value.OriginalValue.Should().Be("Petra Wollny");
    }

    [Fact]
    public async Task Every_role_can_write_the_audit_log()
    {
        foreach (var account in new[] { Admin, Operator })
        {
            using var log = (await SignIn(account)).CreateAuditLog();
            await log.AppendAsync(AuditEventType.DocumentDelivered, account.UserName, null, "");
            (await log.VerifyChainIntegrityAsync()).Should().BeTrue();
        }
    }

    [Fact]
    public async Task Changing_the_role_in_the_file_locks_the_account_out()
    {
        Sql("UPDATE accounts SET role = 1 WHERE user_name = 'admin.krause'");   // Admin → Operator

        await FluentActions.Awaiting(() => VaultAccounts.SignInAsync(_path, Admin.UserName, Admin.Password)).Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public async Task Swapping_key_bundles_between_accounts_does_not_work()
    {
        // Ein Admin mit Dateizugriff kopiert das Schlüsselpaket des Operators in sein eigenes Konto.
        Sql("UPDATE accounts SET wrapped_keys = (SELECT wrapped_keys FROM accounts WHERE user_name = 'op.yilmaz'), " +
            "salt = (SELECT salt FROM accounts WHERE user_name = 'op.yilmaz') WHERE user_name = 'admin.krause'");

        await FluentActions.Awaiting(() => VaultAccounts.SignInAsync(_path, Admin.UserName, Operator.Password)).Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public async Task Changing_admin_to_viewer_in_the_file_locks_the_account_out()
    {
        // Admin und Viewer haben dieselben Schlüssel — nur die mitauthentifizierte Rolle verrät die Änderung.
        Sql("UPDATE accounts SET role = 0 WHERE user_name = 'admin.krause'");

        await FluentActions.Awaiting(() => VaultAccounts.SignInAsync(_path, Admin.UserName, Admin.Password)).Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public async Task Swapping_key_bundles_between_accounts_of_the_same_role_does_not_work()
    {
        // Sonst meldet sich jemand mit dem eigenen Passwort unter fremdem Namen an — und steht so im Audit-Log.
        var admin = await SignIn(Admin);
        await admin.CreateAccountAsync(new NewAccount("leser.a", "Viewer#Passwort26"), UserRole.Viewer);
        await admin.CreateAccountAsync(new NewAccount("leser.b", "Viewer#Passwort27"), UserRole.Viewer);
        Sql("UPDATE accounts SET wrapped_keys = (SELECT wrapped_keys FROM accounts WHERE user_name = 'leser.b'), " +
            "salt = (SELECT salt FROM accounts WHERE user_name = 'leser.b') WHERE user_name = 'leser.a'");

        await FluentActions.Awaiting(() => VaultAccounts.SignInAsync(_path, "leser.a", "Viewer#Passwort27")).Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public async Task Self_made_operator_account_without_the_original_key_is_refused()
    {
        // Ein Admin mit Dateizugriff baut ein Konto „Operator“ mit eigenem Passwort — korrekt verschlüsselt,
        // aber ohne den Schlüssel für Originalwerte (den besitzt er nicht).
        var salt = VaultKeyDerivation.GenerateSalt();
        var wrapping = VaultKeyDerivation.DerivePasswordKey("Selbstgebaut#2026", salt, FastKdf);
        var bundle = new byte[3 * 33];
        for (var i = 0; i < 3; i++)
            bundle[i * 33] = (byte)(i + 3);   // AuditSigning, AuditEncryption, History
        var wrapped = VaultEncryption.Encrypt(bundle, wrapping, System.Text.Encoding.UTF8.GetBytes("mascoro-account-v1|fake.op|1"));
        Sql($"INSERT INTO accounts (user_name, role, salt, iterations, memory_bytes, wrapped_keys, created) VALUES " +
            $"('fake.op', 1, X'{Convert.ToHexString(salt)}', {FastKdf.Iterations}, {FastKdf.MemoryBytes}, X'{Convert.ToHexString(wrapped)}', 0)");

        await FluentActions.Awaiting(() => VaultAccounts.SignInAsync(_path, "fake.op", "Selbstgebaut#2026")).Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public async Task Viewer_cannot_make_themselves_admin_by_editing_the_file()
    {
        // Ein Viewer kennt seine eigenen Schlüssel (Audit + Verlauf) und baut daraus ein Konto mit der Rolle Admin.
        var salt = VaultKeyDerivation.GenerateSalt();
        var wrapping = VaultKeyDerivation.DerivePasswordKey("Selbstgebaut#2026", salt, FastKdf);
        var bundle = new byte[3 * 33];
        for (var i = 0; i < 3; i++)
            bundle[i * 33] = (byte)(i + 3);   // AuditSigning, AuditEncryption, History
        var wrapped = VaultEncryption.Encrypt(bundle, wrapping, System.Text.Encoding.UTF8.GetBytes("mascoro-account-v1|neu.admin|2"));
        Sql($"INSERT INTO accounts (user_name, role, salt, iterations, memory_bytes, wrapped_keys, created) VALUES " +
            $"('neu.admin', 2, X'{Convert.ToHexString(salt)}', {FastKdf.Iterations}, {FastKdf.MemoryBytes}, X'{Convert.ToHexString(wrapped)}', 0)");

        await FluentActions.Awaiting(() => VaultAccounts.SignInAsync(_path, "neu.admin", "Selbstgebaut#2026")).Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public async Task Only_admins_hold_the_account_key()
    {
        var admin = await SignIn(Admin);
        var op = await SignIn(Operator);
        await admin.CreateAccountAsync(new NewAccount("leser.berg", "Viewer#Passwort26"), UserRole.Viewer);
        var viewer = await SignIn(new NewAccount("leser.berg", "Viewer#Passwort26"));

        admin.Capabilities.Should().Contain(VaultCapability.AccountAdministration);
        op.Capabilities.Should().NotContain(VaultCapability.AccountAdministration);
        viewer.Capabilities.Should().NotContain(VaultCapability.AccountAdministration);
    }

    [Fact]
    public async Task Admin_cannot_even_learn_whether_a_placeholder_exists()
    {
        var admin = await SignIn(Admin);

        await FluentActions.Awaiting(() => admin.Vault.RetrieveTokenAsync("PV::gibt-es-nicht")).Should().ThrowAsync<UnauthorizedAccessException>();
    }

    // ── Kontenverwaltung ────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Admin_creates_a_viewer_who_sees_no_originals()
    {
        var admin = await SignIn(Admin);
        var viewer = new NewAccount("leser.berg", "Viewer#Passwort26");

        await admin.CreateAccountAsync(viewer, UserRole.Viewer);

        var signedIn = await SignIn(viewer);
        signedIn.Role.Should().Be(UserRole.Viewer);
        signedIn.Capabilities.Should().NotContain(VaultCapability.Originals);
    }

    [Fact]
    public async Task New_operator_needs_an_existing_operator_as_witness()
    {
        var admin = await SignIn(Admin);
        var second = new NewAccount("op.schulte", "Operator2#Pass26");

        await FluentActions.Awaiting(() => admin.CreateAccountAsync(second, UserRole.Operator)).Should().ThrowAsync<UnauthorizedAccessException>();

        var op = await SignIn(Operator);
        var token = TokenFor(Guid.CreateVersion7());
        await op.Vault.StoreTokenAsync(token, "Petra Wollny");
        await admin.CreateAccountAsync(second, UserRole.Operator, witness: op);

        (await (await SignIn(second)).Vault.RetrieveTokenAsync(token.Value))!.Value.OriginalValue.Should().Be("Petra Wollny");
    }

    [Fact]
    public async Task A_witness_must_be_an_operator()
    {
        var admin = await SignIn(Admin);
        await admin.CreateAccountAsync(new NewAccount("leser.berg", "Viewer#Passwort26"), UserRole.Viewer);
        var viewer = await SignIn(new NewAccount("leser.berg", "Viewer#Passwort26"));

        await FluentActions.Awaiting(() => admin.CreateAccountAsync(new NewAccount("op.x", "Operator3#Pass26"), UserRole.Operator, witness: viewer))
            .Should().ThrowAsync<UnauthorizedAccessException>();
        using var log = admin.CreateAuditLog();
        (await log.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue)).Should()
            .Contain(e => e.EventType == AuditEventType.AccessDenied && e.Details == "Aktion=Operator anlegen ohne Operator-Zeugen");
    }

    [Fact]
    public async Task Only_admins_manage_accounts()
    {
        var op = await SignIn(Operator);

        await FluentActions.Awaiting(() => op.CreateAccountAsync(new NewAccount("leser.berg", "Viewer#Passwort26"), UserRole.Viewer))
            .Should().ThrowAsync<UnauthorizedAccessException>();
        await FluentActions.Awaiting(() => op.DeleteAccountAsync("admin.krause")).Should().ThrowAsync<UnauthorizedAccessException>();
        await FluentActions.Awaiting(() => op.ListAccountsAsync()).Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Duplicate_account_name_is_rejected()
    {
        var admin = await SignIn(Admin);

        await FluentActions.Awaiting(() => admin.CreateAccountAsync(new NewAccount("OP.YILMAZ", "Viewer#Passwort26"), UserRole.Viewer))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Admin_lists_and_deletes_accounts()
    {
        var admin = await SignIn(Admin);
        await admin.CreateAccountAsync(new NewAccount("leser.berg", "Viewer#Passwort26"), UserRole.Viewer);

        (await admin.ListAccountsAsync()).Select(a => (a.UserName, a.Role)).Should()
            .BeEquivalentTo([("admin.krause", UserRole.Admin), ("op.yilmaz", UserRole.Operator), ("leser.berg", UserRole.Viewer)]);

        await admin.DeleteAccountAsync("leser.berg");

        await FluentActions.Awaiting(() => VaultAccounts.SignInAsync(_path, "leser.berg", "Viewer#Passwort26")).Should().ThrowAsync<VaultException>();
    }

    [Theory]
    [InlineData("admin.krause")]
    [InlineData("op.yilmaz")]
    public async Task The_last_admin_and_the_last_operator_cannot_be_deleted(string name)
    {
        // Ohne Operator wären alle Originalwerte für immer verloren, ohne Admin niemand mehr verwaltbar.
        var admin = await SignIn(Admin);

        await FluentActions.Awaiting(() => admin.DeleteAccountAsync(name)).Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Users_change_their_own_password()
    {
        var op = await SignIn(Operator);

        await FluentActions.Awaiting(() => op.ChangePasswordAsync("falsch#Passwort26", "Neues#Passwort2026")).Should().ThrowAsync<VaultException>();
        await op.ChangePasswordAsync(Operator.Password, "Neues#Passwort2026");

        await FluentActions.Awaiting(() => VaultAccounts.SignInAsync(_path, Operator.UserName, Operator.Password)).Should().ThrowAsync<VaultException>();
        (await SignIn(Operator with { Password = "Neues#Passwort2026" })).Capabilities.Should().Contain(VaultCapability.Originals);
    }

    // ── Nachweis ────────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Failed_attempts_are_reported_at_the_next_sign_in_and_logged()
    {
        for (var i = 0; i < 2; i++)
            await FluentActions.Awaiting(() => VaultAccounts.SignInAsync(_path, Operator.UserName, "falsch#Passwort26")).Should().ThrowAsync<VaultException>();

        var op = await SignIn(Operator);
        op.FailedAttemptsSinceLastSignIn.Should().Be(2);
        (await SignIn(Operator)).FailedAttemptsSinceLastSignIn.Should().Be(0);

        using var log = op.CreateAuditLog();
        var events = await log.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
        events.Should().Contain(e => e.EventType == AuditEventType.LoginFailed && e.UserId == "op.yilmaz" && e.Details == "Fehlversuche=2");
        events.Count(e => e.EventType == AuditEventType.LoginSuccess).Should().Be(2);
    }

    [Fact]
    public async Task Account_changes_and_refusals_are_in_the_audit_log()
    {
        var admin = await SignIn(Admin);
        var op = await SignIn(Operator);
        await admin.CreateAccountAsync(new NewAccount("leser.berg", "Viewer#Passwort26"), UserRole.Viewer);
        await admin.DeleteAccountAsync("leser.berg");
        await FluentActions.Awaiting(() => op.ListAccountsAsync()).Should().ThrowAsync<UnauthorizedAccessException>();

        using var log = admin.CreateAuditLog();
        var events = await log.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);

        events.Select(e => e.EventType).Should().ContainInOrder(AuditEventType.ConfigurationChanged,   // Vault eingerichtet
            AuditEventType.UserCreated, AuditEventType.UserDeleted, AuditEventType.AccessDenied);
        events.Single(e => e.EventType == AuditEventType.UserCreated).Details.Should().Be("Rolle=Viewer");
        (await log.VerifyChainIntegrityAsync()).Should().BeTrue();
    }

    [Fact]
    public async Task Access_is_unusable_after_sign_out()
    {
        var op = await VaultAccounts.SignInAsync(_path, Operator.UserName, Operator.Password);
        op.Dispose();

        FluentActions.Invoking(() => op.Vault).Should().Throw<ObjectDisposedException>();
        FluentActions.Invoking(() => op.CreateAuditLog()).Should().Throw<ObjectDisposedException>();
        FluentActions.Invoking(() => op.Capabilities).Should().Throw<ObjectDisposedException>("die Schlüssel selbst sind überschrieben");
    }

    [Fact]
    public async Task An_emptied_audit_log_of_an_account_vault_is_not_intact()
    {
        // Phase 14 (Bericht Phase 13, R3): Jeder Konten-Vault beginnt mit „Vault eingerichtet“. Eine leere Kette ist formal
        // unversehrt — hier aber der Beweis, dass jemand mit Dateizugriff alles gelöscht hat.
        var admin = await SignIn(Admin);
        using var log = admin.CreateAuditLog();
        (await log.VerifyChainIntegrityAsync()).Should().BeTrue();

        Sql("DROP TRIGGER audit_no_delete; DELETE FROM audit;");

        (await log.VerifyChainIntegrityAsync()).Should().BeFalse();
    }
}
