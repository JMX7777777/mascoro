using Mascoro.Application.Common;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Tests.History;

/// <summary>Verlauf der freigegebenen Texte: verschlüsselt im Vault, für alle Rollen lesbar, nie mit Originalwerten.</summary>
public sealed class HistoryTests : IDisposable
{
    private static readonly Argon2idParameters FastKdf = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);
    private static readonly NewAccount Admin = new("admin.krause", "Admin#Passwort26");
    private static readonly NewAccount Operator = new("op.yilmaz", "Operator#Passwort26");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-history-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private readonly List<IDisposable> _open = [];

    public HistoryTests()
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

    private async Task<Mascoro.Security.History.SqliteHistory> History(NewAccount account)
    {
        var access = await VaultAccounts.SignInAsync(_path, account.UserName, account.Password);
        _open.Add(access);
        return access.CreateHistory();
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
    public async Task What_the_operator_released_is_visible_to_other_roles_newest_first()
    {
        var op = await History(Operator);
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        await op.AddAsync(first, "op.yilmaz", ProcessingMode.Standard, 3, 0.0, "Erster Bericht");
        await op.AddAsync(second, "op.yilmaz", ProcessingMode.CriticalInfrastructure, 7, 0.005, "Prüfer [Person 1 · K7Q2]\n\n  maß   4 bar.");

        var list = await (await History(Admin)).ListAsync();

        list.Select(e => e.DocumentId).Should().Equal(second, first);
        list[0].Should().BeEquivalentTo(new { UserName = "op.yilmaz", Mode = ProcessingMode.CriticalInfrastructure, PlaceholderCount = 7, Risk = 0.005,
            Preview = "Prüfer [Person 1 · K7Q2] maß 4 bar." });
        (await (await History(Admin)).GetTextAsync(second)).Should().Be("Prüfer [Person 1 · K7Q2]\n\n  maß   4 bar.");
    }

    [Fact]
    public async Task Preview_is_short()
    {
        var op = await History(Operator);
        var doc = Guid.CreateVersion7();
        await op.AddAsync(doc, "op.yilmaz", ProcessingMode.Standard, 0, 0, new string('x', 500));

        (await op.ListAsync()).Single().Preview.Length.Should().BeLessThanOrEqualTo(121);
    }

    [Fact]
    public async Task Texts_are_encrypted_in_the_file()
    {
        var op = await History(Operator);
        await op.AddAsync(Guid.CreateVersion7(), "op.yilmaz", ProcessingMode.Standard, 1, 0, "Geheimer-Verlaufstext-XYZ");
        SqliteConnection.ClearAllPools();

        System.Text.Encoding.UTF8.GetString(await File.ReadAllBytesAsync(_path)).Should().NotContain("Verlaufstext-XYZ");
    }

    [Fact]
    public async Task Swapped_entries_are_detected()
    {
        var op = await History(Operator);
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        await op.AddAsync(a, "op.yilmaz", ProcessingMode.Standard, 1, 0, "Text A");
        await op.AddAsync(b, "op.yilmaz", ProcessingMode.Standard, 1, 0, "Text B");

        Sql($"UPDATE history SET payload = (SELECT payload FROM history WHERE document_id = '{b:D}') WHERE document_id = '{a:D}'");

        await FluentActions.Awaiting(() => op.GetTextAsync(a)).Should().ThrowAsync<Mascoro.Core.Exceptions.VaultException>();
    }

    [Fact]
    public async Task Entries_swapped_with_their_time_are_detected()
    {
        var op = await History(Operator);
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        await op.AddAsync(a, "op.yilmaz", ProcessingMode.Standard, 1, 0, "Text A");
        await op.AddAsync(b, "op.yilmaz", ProcessingMode.Standard, 1, 0, "Text B");

        Sql($"UPDATE history SET payload = (SELECT payload FROM history WHERE document_id = '{b:D}'), " +
            $"released = (SELECT released FROM history WHERE document_id = '{b:D}') WHERE document_id = '{a:D}'");

        await FluentActions.Awaiting(() => op.GetTextAsync(a)).Should().ThrowAsync<Mascoro.Core.Exceptions.VaultException>();
    }

    [Fact]
    public async Task Backdated_entries_are_detected()
    {
        var op = await History(Operator);
        var doc = Guid.CreateVersion7();
        await op.AddAsync(doc, "op.yilmaz", ProcessingMode.Standard, 1, 0, "Text");

        Sql($"UPDATE history SET released = released - 864000000000 WHERE document_id = '{doc:D}'");

        await FluentActions.Awaiting(() => op.ListAsync()).Should().ThrowAsync<Mascoro.Core.Exceptions.VaultException>();
    }

    [Fact]
    public async Task Entries_can_be_taken_back_and_unknown_ones_are_reported()
    {
        var op = await History(Operator);
        var doc = Guid.CreateVersion7();
        await op.AddAsync(doc, "op.yilmaz", ProcessingMode.Standard, 1, 0, "Text");

        await op.RemoveAsync(doc);

        (await op.ListAsync()).Should().BeEmpty();
        await FluentActions.Awaiting(() => op.GetTextAsync(doc)).Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task The_same_document_cannot_be_added_twice()
    {
        var op = await History(Operator);
        var doc = Guid.CreateVersion7();
        await op.AddAsync(doc, "op.yilmaz", ProcessingMode.Standard, 1, 0, "Text");

        await FluentActions.Awaiting(() => op.AddAsync(doc, "op.yilmaz", ProcessingMode.Standard, 1, 0, "Anders"))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    // ── Aufbewahrungsfrist (Phase 13, DSGVO Art. 5 (1) e) ─────────────────────────────────────────────

    private async Task<Mascoro.Security.History.SqliteHistory> HistoryAt(NewAccount account, TimeProvider clock)
    {
        var access = await VaultAccounts.SignInAsync(_path, account.UserName, account.Password);
        _open.Add(access);
        return access.CreateHistory(clock);
    }

    [Fact]
    public async Task Retention_is_90_days_until_changed()
    {
        var history = await History(Admin);

        (await history.GetRetentionDaysAsync()).Should().Be(90);
        await history.SetRetentionDaysAsync(30);
        (await (await History(Operator)).GetRetentionDaysAsync()).Should().Be(30);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(3651)]
    public async Task Retention_must_be_between_one_day_and_ten_years(int days)
    {
        var history = await History(Admin);

        await FluentActions.Awaiting(() => history.SetRetentionDaysAsync(days)).Should().ThrowAsync<ArgumentOutOfRangeException>();
        (await history.GetRetentionDaysAsync()).Should().Be(90);
    }

    [Fact]
    public async Task A_tampered_retention_value_falls_back_to_90_days()
    {
        var history = await History(Admin);
        Sql("INSERT INTO meta (key, value) VALUES ('history_retention_days', x'00')");

        (await history.GetRetentionDaysAsync()).Should().Be(90);
    }

    [Fact]
    public async Task Only_entries_released_before_the_cutoff_are_removed()
    {
        var clock = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var op = await HistoryAt(Operator, clock);
        var old = Guid.CreateVersion7();
        var young = Guid.CreateVersion7();
        await op.AddAsync(old, "op.yilmaz", ProcessingMode.Standard, 1, 0, "Alt");
        clock.Advance(TimeSpan.FromDays(10));
        await op.AddAsync(young, "op.yilmaz", ProcessingMode.Standard, 1, 0, "Jung");

        (await op.RemoveReleasedBeforeAsync(clock.GetUtcNow().AddDays(-10))).Should().Be(0, "genau auf der Grenze bleibt");
        (await op.RemoveReleasedBeforeAsync(clock.GetUtcNow().AddDays(-5))).Should().Be(1);

        (await op.ListAsync()).Select(e => e.DocumentId).Should().Equal(young);
        (await op.ListAsync())[0].Released.Should().Be(clock.GetUtcNow());
    }

    [Theory]
    [InlineData("x'00000000'")]    // 0 Tage: würde sonst alles löschen
    [InlineData("x'FFFFFF7F'")]    // int.MaxValue: würde ewig aufbewahren
    public async Task An_out_of_range_retention_value_falls_back_to_90_days(string value)
    {
        var history = await History(Admin);
        Sql($"INSERT INTO meta (key, value) VALUES ('history_retention_days', {value})");

        (await history.GetRetentionDaysAsync()).Should().Be(90);
    }
}
