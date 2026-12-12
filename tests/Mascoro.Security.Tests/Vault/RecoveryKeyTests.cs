using Mascoro.Application.Common;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Tokens;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Tests.Vault;

/// <summary>
/// Phase 13 — Notfallschlüssel gegen „alle Operator-Passwörter vergessen = Originalwerte verloren“ (offen seit Phase 11).
/// Admin + Operator erzeugen ihn gemeinsam; er besteht aus zwei Teilen für zwei verschiedene Personen (Vier-Augen, auf Papier =
/// Air-Gap). Nur mit beiden Teilen kann ein Admin ein neues Operator-Konto anlegen. Ein Teil allein verrät nichts (XOR-Teilung).
/// </summary>
public sealed class RecoveryKeyTests : IDisposable
{
    private static readonly Argon2idParameters FastKdf = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);
    private static readonly NewAccount Admin = new("admin.krause", "Admin#Passwort26");
    private static readonly NewAccount Operator = new("op.yilmaz", "Operator#Passwort26");
    private static readonly NewAccount Rescue = new("op.notfall", "Notfall#Passwort26");

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-recoverykey-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private readonly List<IDisposable> _open = [];

    public RecoveryKeyTests()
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

    private async Task<RecoveryKeyParts> CreateKey() => await (await SignIn(Admin)).CreateRecoveryKeyAsync(await SignIn(Operator));

    private async Task<(Guid Document, string Anonymized)> Tokenize(VaultAccess op)
    {
        var doc = new Document(Guid.CreateVersion7(), "x.txt", "Prüfer Jonas Wennekamp", [new Entity(EntityType.Person, 7, 22, "Jonas Wennekamp")]);
        var (anonymized, _) = await new TokenEngine(op.Vault).TokenizeAsync(doc);
        return (doc.Id, anonymized.RawText);
    }

    private void Sql(string sql)
    {
        SqliteConnection.ClearAllPools();
        using var connection = new SqliteConnection($"Data Source={_path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    [Fact]
    public async Task With_both_parts_a_new_operator_reaches_the_old_originals()
    {
        var (document, anonymized) = await Tokenize(await SignIn(Operator));
        var parts = await CreateKey();
        // Alle Operatoren haben ihr Passwort vergessen: das bisherige Konto ist nicht mehr nutzbar.

        await (await SignIn(Admin)).CreateOperatorWithRecoveryKeyAsync(Rescue, parts.Part1, parts.Part2);

        var rescue = await SignIn(Rescue);
        rescue.Role.Should().Be(UserRole.Operator);
        (await new TokenEngine(rescue.Vault).DetokenizeAsync(anonymized, document, UserRole.Operator)).Should().Be("Prüfer Jonas Wennekamp");
    }

    [Fact]
    public async Task Parts_are_readable_groups_and_typing_errors_are_caught()
    {
        var parts = await CreateKey();

        parts.Part1.Should().MatchRegex("^([A-Z2-7]{5}-){10}[A-Z2-7]{5}$");
        parts.Part2.Should().MatchRegex("^([A-Z2-7]{5}-){10}[A-Z2-7]{5}$");
        parts.Part1.Should().NotBe(parts.Part2);
        parts.ToString().Should().NotContain(parts.Part1[..11]);

        var typo = (parts.Part1[0] == 'A' ? "B" : "A") + parts.Part1[1..];
        await FluentActions.Awaiting(async () => await (await SignIn(Admin)).CreateOperatorWithRecoveryKeyAsync(Rescue, typo, parts.Part2))
            .Should().ThrowAsync<ArgumentException>().WithMessage("*Teil 1*");
    }

    [Fact]
    public async Task Spaces_lower_case_and_missing_dashes_are_fine()
    {
        var parts = await CreateKey();
        var sloppy = parts.Part2.Replace("-", " ", StringComparison.Ordinal).ToLowerInvariant();

        await (await SignIn(Admin)).CreateOperatorWithRecoveryKeyAsync(Rescue, parts.Part1.Replace("-", "", StringComparison.Ordinal), sloppy);

        (await SignIn(Rescue)).Role.Should().Be(UserRole.Operator);
    }

    [Fact]
    public async Task Creating_it_needs_an_admin_and_an_operator()
    {
        var admin = await SignIn(Admin);
        var op = await SignIn(Operator);

        await FluentActions.Awaiting(() => op.CreateRecoveryKeyAsync(op)).Should().ThrowAsync<UnauthorizedAccessException>();
        await FluentActions.Awaiting(() => admin.CreateRecoveryKeyAsync(admin)).Should().ThrowAsync<UnauthorizedAccessException>();
        (await admin.GetRecoveryKeyCreatedAsync()).Should().BeNull();
    }

    [Fact]
    public async Task Using_it_needs_an_admin()
    {
        var parts = await CreateKey();

        await FluentActions.Awaiting(async () => await (await SignIn(Operator)).CreateOperatorWithRecoveryKeyAsync(Rescue, parts.Part1, parts.Part2))
            .Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task A_new_key_makes_the_old_parts_worthless()
    {
        var old = await CreateKey();
        await CreateKey();

        await FluentActions.Awaiting(async () => await (await SignIn(Admin)).CreateOperatorWithRecoveryKeyAsync(Rescue, old.Part1, old.Part2))
            .Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public async Task Parts_of_two_different_keys_do_not_fit_together()
    {
        var first = await CreateKey();
        var second = await CreateKey();

        await FluentActions.Awaiting(async () => await (await SignIn(Admin)).CreateOperatorWithRecoveryKeyAsync(Rescue, first.Part1, second.Part2))
            .Should().ThrowAsync<VaultException>();
        (await (await SignIn(Admin)).ListAccountsAsync()).Should().HaveCount(2);
    }

    [Fact]
    public async Task Without_a_key_nothing_can_be_recovered()
    {
        await FluentActions.Awaiting(async () => await (await SignIn(Admin))
                .CreateOperatorWithRecoveryKeyAsync(Rescue, new string('A', 55), new string('A', 55)))
            .Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task A_tampered_key_in_the_file_is_refused()
    {
        var parts = await CreateKey();
        Sql("UPDATE recovery_key SET wrapped = randomblob(length(wrapped))");

        await FluentActions.Awaiting(async () => await (await SignIn(Admin)).CreateOperatorWithRecoveryKeyAsync(Rescue, parts.Part1, parts.Part2))
            .Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public async Task Creation_and_use_are_logged_without_the_key()
    {
        var parts = await CreateKey();
        var admin = await SignIn(Admin);
        await admin.CreateOperatorWithRecoveryKeyAsync(Rescue, parts.Part1, parts.Part2);

        using var log = admin.CreateAuditLog();
        var entries = await log.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
        entries.Where(e => e.EventType == AuditEventType.RecoveryKeyCreated).Select(e => (e.UserId, e.Details)).Should().Equal(
            ("admin.krause", "Teile=2; Rolle=Admin"), ("op.yilmaz", "Teile=2; Rolle=Operator (Vier-Augen)"));
        entries.Should().Contain(e => e.EventType == AuditEventType.RecoveryKeyUsed && e.UserId == "admin.krause" && e.Details == "Neues Konto=Operator");
        var start = parts.Part1[..5];
        entries.Should().NotContain(e => e.Details.Contains(start, StringComparison.Ordinal));
        (await admin.GetRecoveryKeyCreatedAsync()).Should().NotBeNull();
    }

    [Fact]
    public async Task The_key_is_not_stored_readably_in_the_file()
    {
        var parts = await CreateKey();
        SqliteConnection.ClearAllPools();

        var bytes = System.Text.Encoding.ASCII.GetString(await File.ReadAllBytesAsync(_path));
        bytes.Should().NotContain(parts.Part1.Replace("-", "", StringComparison.Ordinal)[..20]);
    }

    [Fact]
    public async Task A_changed_creation_date_is_detected()
    {
        var parts = await CreateKey();
        Sql("UPDATE recovery_key SET created = created + 1");

        await FluentActions.Awaiting(async () => await (await SignIn(Admin)).CreateOperatorWithRecoveryKeyAsync(Rescue, parts.Part1, parts.Part2))
            .Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public async Task An_admin_cannot_be_the_witness()
    {
        using (var admin = await SignIn(Admin))
            await admin.CreateAccountAsync(new NewAccount("admin.weber", "Admin#Weber-2026"), UserRole.Admin);

        await FluentActions.Awaiting(async () => await (await SignIn(Admin)).CreateRecoveryKeyAsync(
                Keep(await VaultAccounts.SignInAsync(_path, "admin.weber", "Admin#Weber-2026"))))
            .Should().ThrowAsync<UnauthorizedAccessException>();
        (await (await SignIn(Admin)).GetRecoveryKeyCreatedAsync()).Should().BeNull();
    }

    [Fact]
    public async Task The_witness_must_be_an_operator_of_this_vault()
    {
        var other = Path.Combine(_dir, "anderer.db");
        VaultAccounts.SetUp(other, Admin, Operator, FastKdf);
        var stranger = Keep(await VaultAccounts.SignInAsync(other, Operator.UserName, Operator.Password));

        await FluentActions.Awaiting(async () => await (await SignIn(Admin)).CreateRecoveryKeyAsync(stranger))
            .Should().ThrowAsync<UnauthorizedAccessException>();
        (await (await SignIn(Admin)).GetRecoveryKeyCreatedAsync()).Should().BeNull();
    }
}
