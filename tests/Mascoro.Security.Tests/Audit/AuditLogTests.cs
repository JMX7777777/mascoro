using Mascoro.Application.Common;
using Mascoro.Security.Audit;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;

namespace Mascoro.Security.Tests.Audit;

/// <summary>
/// Audit-Log (security-concept §3.3): nur anhängen, jede Zeile signiert (HMAC mit HKDF(Master Key, "audit-mac")) und mit der
/// vorherigen verkettet; Benutzer und Details verschlüsselt. Liegt in der Vault-Datei.
/// </summary>
public sealed class AuditLogTests : IDisposable
{
    private static readonly Argon2idParameters FastKdf = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-audit-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private readonly SqliteVaultRepository _vault;

    public AuditLogTests()
    {
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "vault.db");
        _vault = SqliteVaultRepository.Create(_path, "Leitstelle#2026", FastKdf);
    }

    public void Dispose()
    {
        _vault.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private void Sql(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={_path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    [Fact]
    public async Task Entries_are_chained_and_can_be_read_back()
    {
        using var log = _vault.CreateAuditLog();
        var doc = Guid.CreateVersion7();

        var first = await log.AppendAsync(AuditEventType.DocumentProcessed, "operator-1", doc, "Platzhalter=3");
        var second = await log.AppendAsync(AuditEventType.AttackSimulatorRun, "operator-1", doc, "Restrisiko=0 %");
        await log.AppendAsync(AuditEventType.SystemStarted, "system", null, "");

        first.PreviousHash.Should().BeNull();
        second.PreviousHash.Should().Be(first.Hash);
        second.Hash.Should().NotBe(first.Hash);
        (await log.GetEntriesForDocumentAsync(doc)).Should().BeEquivalentTo([first, second], o => o.WithStrictOrdering());
        (await log.VerifyChainIntegrityAsync()).Should().BeTrue();
    }

    [Fact]
    public async Task Entries_of_a_period_are_returned_in_order()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero));
        using var log = _vault.CreateAuditLog(clock);
        await log.AppendAsync(AuditEventType.LoginSuccess, "a", null, "1");
        clock.Advance(TimeSpan.FromHours(2));
        var inside = await log.AppendAsync(AuditEventType.LoginSuccess, "b", null, "2");
        clock.Advance(TimeSpan.FromHours(2));
        await log.AppendAsync(AuditEventType.LoginSuccess, "c", null, "3");

        var period = await log.GetEntriesForPeriodAsync(clock.Start.AddHours(1), clock.Start.AddHours(3));

        period.Should().ContainSingle().Which.Should().BeEquivalentTo(inside);
    }

    [Fact]
    public async Task Timestamps_never_run_backwards_even_if_the_clock_does()
    {
        var clock = new SettableClock { Now = new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero) };
        using var log = _vault.CreateAuditLog(clock);
        var first = await log.AppendAsync(AuditEventType.LoginSuccess, "a", null, "");
        clock.Now = clock.Now.AddMinutes(-30);   // Zeitumstellung, falsch gestellte Uhr …

        var second = await log.AppendAsync(AuditEventType.LoginSuccess, "a", null, "");

        second.Timestamp.Should().BeOnOrAfter(first.Timestamp);
    }

    [Fact]
    public async Task Chain_continues_after_reopening_the_vault()
    {
        AuditEntry first;
        using (var log = _vault.CreateAuditLog())
            first = await log.AppendAsync(AuditEventType.VaultOpened, "operator-1", null, "");

        using var reopened = SqliteVaultRepository.Open(_path, "Leitstelle#2026");
        using var log2 = reopened.CreateAuditLog();
        var second = await log2.AppendAsync(AuditEventType.VaultClosed, "operator-1", null, "");

        second.PreviousHash.Should().Be(first.Hash);
        (await log2.VerifyChainIntegrityAsync()).Should().BeTrue();
    }

    [Fact]
    public async Task Parallel_appends_keep_a_single_valid_chain()
    {
        using var log = _vault.CreateAuditLog();

        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => log.AppendAsync(AuditEventType.TokenCreated, "op", null, $"Nr={i}")));

        var all = await log.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
        all.Should().HaveCount(20);
        all.Select(e => e.PreviousHash).Skip(1).Should().Equal(all.Select(e => e.Hash).SkipLast(1));
        (await log.VerifyChainIntegrityAsync()).Should().BeTrue();
    }

    [Fact]
    public async Task Database_refuses_to_change_or_delete_entries()
    {
        using var log = _vault.CreateAuditLog();
        await log.AppendAsync(AuditEventType.DocumentProcessed, "op", null, "x");

        FluentActions.Invoking(() => Sql("UPDATE audit SET event_type = 2")).Should().Throw<SqliteException>();
        FluentActions.Invoking(() => Sql("DELETE FROM audit")).Should().Throw<SqliteException>();
    }

    [Theory]
    [InlineData("UPDATE audit SET event_type = 3 WHERE seq = 2")]                                 // Ereignis umgedeutet
    [InlineData("UPDATE audit SET timestamp = timestamp - 1 WHERE seq = 2")]                       // Zeit verschoben
    [InlineData("DELETE FROM audit WHERE seq = 2")]                                                // Eintrag entfernt
    [InlineData("UPDATE audit SET payload = (SELECT payload FROM audit WHERE seq = 1) WHERE seq = 3")] // Inhalt kopiert
    [InlineData("UPDATE audit SET document_id = NULL WHERE seq = 1")]
    public async Task Tampering_by_someone_with_file_access_is_detected(string attack)
    {
        using var log = _vault.CreateAuditLog();
        var doc = Guid.CreateVersion7();
        for (var i = 0; i < 4; i++)
            await log.AppendAsync(AuditEventType.DocumentProcessed, "op", doc, $"Nr={i}");

        // Wer die Datei hat, kann die Schutz-Trigger löschen — die Signaturen kann er ohne Passwort nicht neu berechnen.
        Sql("DROP TRIGGER audit_no_update; DROP TRIGGER audit_no_delete; " + attack);

        (await log.VerifyChainIntegrityAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task User_and_details_are_not_readable_in_the_file()
    {
        using (var log = _vault.CreateAuditLog())
            await log.AppendAsync(AuditEventType.LoginFailed, "schichtleiter.wennekamp", null, "Grund=Passwort-falsch-XYZ");
        SqliteConnection.ClearAllPools();

        var raw = System.Text.Encoding.UTF8.GetString(await File.ReadAllBytesAsync(_path));

        raw.Should().NotContain("wennekamp").And.NotContain("Passwort-falsch-XYZ");
    }

    [Fact]
    public async Task Another_vault_cannot_vouch_for_this_log()
    {
        using (var log = _vault.CreateAuditLog())
            await log.AppendAsync(AuditEventType.DocumentProcessed, "op", null, "x");

        var otherPath = Path.Combine(_dir, "other.db");
        using var other = SqliteVaultRepository.Create(otherPath, "Anderes#Passwort1", FastKdf);
        using (var otherLog = other.CreateAuditLog())
            await otherLog.AppendAsync(AuditEventType.DocumentProcessed, "op", null, "x");
        Sql($"ATTACH '{otherPath}' AS o; DROP TRIGGER audit_no_update; DROP TRIGGER audit_no_delete; " +
            "DELETE FROM audit; INSERT INTO audit SELECT * FROM o.audit;");

        using var log2 = _vault.CreateAuditLog();
        (await log2.VerifyChainIntegrityAsync()).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Entry_without_user_is_rejected(string user)
    {
        using var log = _vault.CreateAuditLog();

        await FluentActions.Awaiting(() => log.AppendAsync(AuditEventType.LoginSuccess, user, null, "")).Should().ThrowAsync<ArgumentException>();
        (await log.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue)).Should().BeEmpty("abgelehnt heißt: nichts geschrieben");
    }

    [Fact]
    public async Task Log_is_unusable_after_dispose()
    {
        var log = _vault.CreateAuditLog();
        log.Dispose();

        await FluentActions.Awaiting(() => log.AppendAsync(AuditEventType.LoginSuccess, "a", null, "")).Should().ThrowAsync<ObjectDisposedException>();
    }

    private sealed class SettableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
