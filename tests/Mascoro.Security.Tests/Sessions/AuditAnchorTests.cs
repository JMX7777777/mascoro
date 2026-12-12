using Mascoro.Application.Audit;
using Mascoro.Application.Common;
using Mascoro.Security.Sessions;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Tests.Sessions;

/// <summary>
/// Phase 12 — Prüfanker gegen den echten Vault: Wer mit Dateizugriff die neuesten Audit-Einträge abschneidet, hinterlässt eine
/// in sich stimmige Kette (security-concept §5.3). Der Anker aus dem letzten Bericht deckt es trotzdem auf.
/// </summary>
public sealed class AuditAnchorTests : IDisposable
{
    private static readonly Argon2idParameters FastKdf = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);
    private static readonly NewAccount Admin = new("admin.krause", "Admin#Passwort26");
    private static readonly NewAccount Operator = new("op.yilmaz", "Operator#Passwort26");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-anchor-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private readonly VaultAuthenticationService _auth;
    private readonly AuditLogUseCase _auditLog = new();

    public AuditAnchorTests()
    {
        _path = Path.Combine(_dir, "vault.db");
        _auth = new VaultAuthenticationService(new VaultLocation(_path), FastKdf);
        _auth.SetUpAsync(Admin, Operator).GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private async Task<AuditAnchor> CurrentAnchor()
    {
        using var admin = await _auth.SignInAsync(Admin.UserName, Admin.Password);
        var page = await _auditLog.LoadAsync(admin, DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
        page.ChainIntact.Should().BeTrue();
        return page.Anchor!;
    }

    private void CutOffNewest(int count)
    {
        using var raw = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _path, Pooling = false }.ToString());
        raw.Open();
        using var cut = raw.CreateCommand();
        cut.CommandText = $"DROP TRIGGER audit_no_delete; DELETE FROM audit WHERE seq > (SELECT MAX(seq) - {count} FROM audit);";
        cut.ExecuteNonQuery();
    }

    [Fact]
    public async Task Anchor_of_the_real_log_survives_writing_it_down_and_reading_it_back()
    {
        var anchor = await CurrentAnchor();

        AuditAnchor.TryParse(anchor.ToString(), out var back).Should().BeTrue();
        back.Should().Be(anchor);
    }

    [Fact]
    public async Task Anchor_is_confirmed_while_the_log_keeps_growing()
    {
        var anchor = await CurrentAnchor();
        (await _auth.SignInAsync(Operator.UserName, Operator.Password)).Dispose();

        using var admin = await _auth.SignInAsync(Admin.UserName, Admin.Password);
        (await _auditLog.CheckAnchorAsync(admin, anchor)).Should().Be(AnchorCheck.Confirmed);
    }

    [Fact]
    public async Task Cutting_off_the_newest_entries_keeps_the_chain_intact_but_fails_the_anchor()
    {
        (await _auth.SignInAsync(Operator.UserName, Operator.Password)).Dispose();
        var anchor = await CurrentAnchor();
        SqliteConnection.ClearAllPools();
        CutOffNewest(3);   // die letzten Anmeldungen verschwinden

        using var admin = await _auth.SignInAsync(Admin.UserName, Admin.Password);
        var page = await _auditLog.LoadAsync(admin, DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
        page.ChainIntact.Should().BeTrue("Abschneiden am Ende lässt die Kette in sich stimmig");
        (await _auditLog.CheckAnchorAsync(admin, anchor)).Should().Be(AnchorCheck.Mismatch);
    }
}
