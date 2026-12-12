using System.Security.Cryptography;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Recovery;
using Mascoro.Security.Sessions;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Tests.Recovery;

/// <summary>
/// Phase 13 — Sicherung (Admin) und Wiederherstellung (Vier-Augen: Admin + Operator aus der Sicherung), mit echtem Vault.
/// </summary>
public sealed class VaultRecoveryTests : IDisposable
{
    private static readonly Argon2idParameters FastKdf = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);
    private static readonly NewAccount Admin = new("admin.krause", "Admin#Passwort26");
    private static readonly NewAccount Operator = new("op.yilmaz", "Operator#Passwort26");
    private static readonly Credential AdminId = new(Admin.UserName, Admin.Password);
    private static readonly Credential OperatorId = new(Operator.UserName, Operator.Password);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-recovery-tests", Guid.NewGuid().ToString("N"));
    private readonly string _vault;
    private readonly string _stick;   // „USB-Stick“: ein anderer Ordner
    private readonly VaultAuthenticationService _auth;
    private readonly VaultRecoveryEngine _engine;

    public VaultRecoveryTests()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "stick"));
        _vault = Path.Combine(_dir, "vault", "vault.db");
        _stick = Path.Combine(_dir, "stick", "mascoro-sicherung.mascoro-backup");
        _auth = new VaultAuthenticationService(new VaultLocation(_vault), FastKdf);
        _auth.SetUpAsync(Admin, Operator).GetAwaiter().GetResult();
        _engine = new VaultRecoveryEngine(new VaultLocation(_vault));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private async Task<(Guid Document, string Anonymized)> Tokenize(string person)
    {
        using var session = await _auth.SignInAsync(Operator.UserName, Operator.Password);
        var text = $"Prüfer {person}";
        var doc = new Document(Guid.CreateVersion7(), "x.txt", text, [new Entity(EntityType.Person, 7, text.Length, person)]);
        var (anonymized, _) = await session.Tokens.TokenizeAsync(doc);
        return (doc.Id, anonymized.RawText);
    }

    private async Task<IReadOnlyList<Application.Common.AuditEntry>> Log()
    {
        using var session = await _auth.SignInAsync(Admin.UserName, Admin.Password);
        return await session.Audit.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
    }

    private void Sql(string path, string sql)
    {
        SqliteConnection.ClearAllPools();
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    // ── Sichern ─────────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Admin_creates_a_checked_backup_file()
    {
        await Tokenize("Jonas Wennekamp");

        var receipt = await _engine.CreateBackupAsync(_stick, AdminId);

        File.Exists(_stick).Should().BeTrue();
        receipt.Should().BeEquivalentTo(new { Tokens = 1L, Accounts = 2, HistoryEntries = 0, AuditChainIntact = true });
        receipt.Sha256.Should().Be(Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(_stick))));
        var log = await Log();
        var entry = log.Single(e => e.EventType == AuditEventType.VaultBackupCreated);
        entry.UserId.Should().Be("admin.krause");
        entry.Details.Should().Be($"Token=1; Konten=2; SHA-256={receipt.Sha256[..16]}");
    }

    [Fact]
    public async Task The_backup_contains_no_readable_originals()
    {
        await Tokenize("Jonas Wennekamp");

        await _engine.CreateBackupAsync(_stick, AdminId);

        System.Text.Encoding.UTF8.GetString(await File.ReadAllBytesAsync(_stick)).Should().NotContain("Wennekamp");
    }

    [Fact]
    public async Task Operators_may_not_create_backups()
    {
        await FluentActions.Awaiting(() => _engine.CreateBackupAsync(_stick, OperatorId)).Should().ThrowAsync<UnauthorizedAccessException>();

        File.Exists(_stick).Should().BeFalse();
        (await Log()).Should().Contain(e => e.EventType == AuditEventType.AccessDenied && e.Details == "Aktion=Sicherung erstellen; Rolle=Operator");
    }

    [Fact]
    public async Task A_wrong_password_creates_nothing()
    {
        await FluentActions.Awaiting(() => _engine.CreateBackupAsync(_stick, AdminId with { Password = "falsch-falsch-falsch" }))
            .Should().ThrowAsync<VaultException>();

        File.Exists(_stick).Should().BeFalse();
        Directory.GetFiles(Path.GetDirectoryName(_stick)!).Should().BeEmpty("auch keine halbe Datei bleibt liegen");
    }

    [Fact]
    public async Task Existing_files_are_never_overwritten()
    {
        await File.WriteAllTextAsync(_stick, "alt");

        await FluentActions.Awaiting(() => _engine.CreateBackupAsync(_stick, AdminId)).Should().ThrowAsync<VaultException>();

        (await File.ReadAllTextAsync(_stick)).Should().Be("alt");
    }

    [Fact]
    public async Task Re_entering_the_password_is_not_logged_as_a_sign_in()
    {
        var before = (await Log()).Count(e => e.EventType == AuditEventType.LoginSuccess);

        await _engine.CreateBackupAsync(_stick, AdminId);

        (await Log()).Count(e => e.EventType == AuditEventType.LoginSuccess).Should().Be(before + 1, "nur die Anmeldung in Log() selbst");
    }

    // ── Wiederherstellen ────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_destroyed_vault_comes_back_with_four_eyes()
    {
        var (document, anonymized) = await Tokenize("Jonas Wennekamp");
        await _engine.CreateBackupAsync(_stick, AdminId);
        var (_, later) = await Tokenize("Erika Berg");          // nach der Sicherung — geht beim Einspielen verloren
        await File.WriteAllBytesAsync(_vault, RandomNumberGenerator.GetBytes(4096));   // Festplattenfehler / Schadsoftware

        var receipt = await _engine.RestoreAsync(_stick, AdminId, OperatorId);

        receipt.Tokens.Should().Be(1);
        using var session = await _auth.SignInAsync(Operator.UserName, Operator.Password);
        (await session.Tokens.DetokenizeAsync(anonymized, document, UserRole.Operator)).Should().Be("Prüfer Jonas Wennekamp");
        (await session.Vault.RetrieveTokenAsync(later[7..])).Should().BeNull();
        (await session.Audit.VerifyChainIntegrityAsync()).Should().BeTrue();
        var restored = (await session.Audit.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue))
            .Where(e => e.EventType == AuditEventType.VaultRestored).ToList();
        restored.Select(e => (e.UserId, e.Details)).Should().Equal(
            ("admin.krause", $"Rolle=Admin; Stand={receipt.StateAt.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}; SHA-256={receipt.Sha256[..16]}"),
            ("op.yilmaz", $"Rolle=Operator (Vier-Augen); Stand={receipt.StateAt.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}; SHA-256={receipt.Sha256[..16]}"));
    }

    [Fact]
    public async Task A_lost_vault_file_is_restored_too()
    {
        await _engine.CreateBackupAsync(_stick, AdminId);
        SqliteConnection.ClearAllPools();
        File.Delete(_vault);

        await _engine.RestoreAsync(_stick, AdminId, OperatorId);

        _auth.IsSetUp.Should().BeTrue();
        using var session = await _auth.SignInAsync(Admin.UserName, Admin.Password);
        session.User.Role.Should().Be(UserRole.Admin);
    }

    [Fact]
    public async Task The_replaced_vault_is_kept_as_a_copy()
    {
        await _engine.CreateBackupAsync(_stick, AdminId);
        SqliteConnection.ClearAllPools();
        var before = await File.ReadAllBytesAsync(_vault);

        await _engine.RestoreAsync(_stick, AdminId, OperatorId);

        var copy = Directory.GetFiles(Path.GetDirectoryName(_vault)!, "vault.db.pre-restore-*").Should().ContainSingle().Subject;
        (await File.ReadAllBytesAsync(copy)).Should().Equal(before);
    }

    public static TheoryData<string, string, string, string> NotFourEyes => new()
    {
        { "op.yilmaz", "Operator#Passwort26", "admin.krause", "Admin#Passwort26" },   // Rollen vertauscht
        { "admin.krause", "Admin#Passwort26", "admin.weber", "Admin#Weber-2026" },    // zwei Admins, kein Operator
        { "admin.krause", "Admin#Passwort26", "leser.berg", "Leser#Passwort26" },     // Viewer statt Operator
        { "leser.berg", "Leser#Passwort26", "op.yilmaz", "Operator#Passwort26" },     // Viewer statt Admin
    };

    [Theory]
    [MemberData(nameof(NotFourEyes))]
    public async Task Restore_needs_an_admin_and_an_operator(string first, string firstPassword, string second, string secondPassword)
    {
        using (var admin = await _auth.SignInAsync(Admin.UserName, Admin.Password))
        {
            await admin.Accounts.CreateAsync(new NewAccount("admin.weber", "Admin#Weber-2026"), UserRole.Admin);
            await admin.Accounts.CreateAsync(new NewAccount("leser.berg", "Leser#Passwort26"), UserRole.Viewer);
        }
        await _engine.CreateBackupAsync(_stick, AdminId);
        SqliteConnection.ClearAllPools();
        var before = await File.ReadAllBytesAsync(_vault);

        await FluentActions.Awaiting(() => _engine.RestoreAsync(_stick, new Credential(first, firstPassword), new Credential(second, secondPassword)))
            .Should().ThrowAsync<UnauthorizedAccessException>().WithMessage("*einen Admin und einen Operator*");

        (await File.ReadAllBytesAsync(_vault)).Should().Equal(before);
    }

    [Fact]
    public async Task A_wrong_password_leaves_everything_unchanged()
    {
        await _engine.CreateBackupAsync(_stick, AdminId);
        SqliteConnection.ClearAllPools();
        var before = await File.ReadAllBytesAsync(_vault);

        await FluentActions.Awaiting(() => _engine.RestoreAsync(_stick, AdminId, OperatorId with { Password = "falsch-falsch-falsch" }))
            .Should().ThrowAsync<VaultException>();

        (await File.ReadAllBytesAsync(_vault)).Should().Equal(before);
        Directory.GetFiles(Path.GetDirectoryName(_vault)!).Should().Equal(_vault);
    }

    [Fact]
    public async Task Passwords_of_the_backup_count_not_the_current_ones()
    {
        await _engine.CreateBackupAsync(_stick, AdminId);
        using (var op = await _auth.SignInAsync(Operator.UserName, Operator.Password))
            await op.Accounts.ChangeOwnPasswordAsync(Operator.Password, "Ganz#Neues-Passwort");

        await FluentActions.Awaiting(() => _engine.VerifyBackupAsync(_stick, AdminId, OperatorId with { Password = "Ganz#Neues-Passwort" }))
            .Should().ThrowAsync<VaultException>();
        (await _engine.VerifyBackupAsync(_stick, AdminId, OperatorId)).Accounts.Should().Be(2);
    }

    [Fact]
    public async Task A_manipulated_original_in_the_backup_is_detected()
    {
        await Tokenize("Jonas Wennekamp");
        await _engine.CreateBackupAsync(_stick, AdminId);
        Sql(_stick, "UPDATE tokens SET encrypted_value = randomblob(length(encrypted_value))");

        await FluentActions.Awaiting(() => _engine.RestoreAsync(_stick, AdminId, OperatorId))
            .Should().ThrowAsync<VaultException>().WithMessage("*manipuliert*");
    }

    [Fact]
    public async Task A_manipulated_audit_log_in_the_backup_is_detected()
    {
        await Tokenize("Jonas Wennekamp");
        await _engine.CreateBackupAsync(_stick, AdminId);
        Sql(_stick, "DROP TRIGGER IF EXISTS audit_no_delete; DELETE FROM audit WHERE rowid = (SELECT MIN(rowid) FROM audit)");

        await FluentActions.Awaiting(() => _engine.RestoreAsync(_stick, AdminId, OperatorId))
            .Should().ThrowAsync<VaultException>().WithMessage("*manipuliert*");
    }

    [Fact]
    public async Task An_emptied_audit_log_in_the_backup_is_detected()
    {
        // Jeder Vault beginnt mit „Vault eingerichtet“ — ein leeres Log ist nie echt (eine leere Kette wäre sonst „unversehrt“).
        await _engine.CreateBackupAsync(_stick, AdminId);
        Sql(_stick, "DROP TRIGGER IF EXISTS audit_no_delete; DELETE FROM audit");

        await FluentActions.Awaiting(() => _engine.RestoreAsync(_stick, AdminId, OperatorId))
            .Should().ThrowAsync<VaultException>().WithMessage("*manipuliert*");
    }

    [Fact]
    public async Task Checking_a_backup_changes_nothing()
    {
        await Tokenize("Jonas Wennekamp");
        await _engine.CreateBackupAsync(_stick, AdminId);
        SqliteConnection.ClearAllPools();
        var vaultBefore = await File.ReadAllBytesAsync(_vault);
        var backupBefore = await File.ReadAllBytesAsync(_stick);

        var receipt = await _engine.VerifyBackupAsync(_stick, AdminId, OperatorId);

        receipt.Tokens.Should().Be(1);
        (await File.ReadAllBytesAsync(_vault)).Should().Equal(vaultBefore);
        (await File.ReadAllBytesAsync(_stick)).Should().Equal(backupBefore);
        Directory.GetFiles(Path.GetDirectoryName(_vault)!).Should().Equal(_vault);
    }

    [Fact]
    public async Task Files_that_are_no_backup_are_refused()
    {
        await File.WriteAllBytesAsync(_stick, RandomNumberGenerator.GetBytes(2048));

        await FluentActions.Awaiting(() => _engine.RestoreAsync(_stick, AdminId, OperatorId)).Should().ThrowAsync<VaultException>();
        await FluentActions.Awaiting(() => _engine.RestoreAsync(Path.Combine(_dir, "fehlt.mascoro-backup"), AdminId, OperatorId))
            .Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public void Credentials_never_show_the_password()
    {
        AdminId.ToString().Should().NotContain(Admin.Password).And.Contain("admin.krause");
    }

    [Fact]
    public async Task The_same_person_twice_is_named_as_the_reason()
    {
        await _engine.CreateBackupAsync(_stick, AdminId);

        await FluentActions.Awaiting(() => _engine.RestoreAsync(_stick, AdminId, AdminId with { UserName = " ADMIN.krause " }))
            .Should().ThrowAsync<UnauthorizedAccessException>().WithMessage("*zwei verschiedene Personen*");
    }

    [Theory]
    [InlineData("admin.krause", "Admin#Passwort26")]
    [InlineData("op.yilmaz", "Operator#Passwort26")]
    public async Task The_same_person_cannot_confirm_twice(string user, string password)
    {
        await _engine.CreateBackupAsync(_stick, AdminId);

        await FluentActions.Awaiting(() => _engine.RestoreAsync(_stick, new Credential(user, password), new Credential(user, password)))
            .Should().ThrowAsync<UnauthorizedAccessException>().WithMessage("*zwei verschiedene Personen*");
    }
}
