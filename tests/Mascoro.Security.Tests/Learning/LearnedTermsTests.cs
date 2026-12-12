using System.Text;
using Mascoro.Application.Common;
using Mascoro.Application.Repositories;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Learning;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;

namespace Mascoro.Security.Tests.Learning;

/// <summary>Phase 15d: gelernte Werte — verschlüsselt im Vault, nur für Operatoren, Vergessen ohne Schlüssel.</summary>
public sealed class LearnedTermsTests : IDisposable
{
    private static readonly Argon2idParameters FastKdf = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);
    private static readonly NewAccount Admin = new("admin.krause", "Admin#Passwort26");
    private static readonly NewAccount Operator = new("op.yilmaz", "Operator#Passwort26");
    private static readonly NewAccount Viewer = new("leser.a", "Viewer#Passwort26");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-learned-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private readonly List<IDisposable> _open = [];
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero));

    public LearnedTermsTests()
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

    private async Task<SqliteLearnedTerms> Terms(NewAccount account)
    {
        var access = await VaultAccounts.SignInAsync(_path, account.UserName, account.Password);
        _open.Add(access);
        return access.CreateLearnedTerms(_clock);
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
    public async Task Add_then_list_returns_value_type_and_dates()
    {
        var terms = await Terms(Operator);

        (await terms.AddAsync(["Gasthof Linde"], EntityType.Unknown)).Should().Be(1);
        _clock.Advance(TimeSpan.FromHours(1));
        await terms.AddAsync(["Huber"], EntityType.Person);

        var list = await terms.ListAsync();
        list.Select(t => t.Value).Should().Equal("Huber", "Gasthof Linde");
        list[1].Should().BeEquivalentTo(new { Type = EntityType.Unknown, Learned = _clock.GetUtcNow().AddHours(-1), LastSeen = _clock.GetUtcNow().AddHours(-1) });
        list[0].Type.Should().Be(EntityType.Person);
    }

    [Fact]
    public async Task Add_ignores_duplicates_case_insensitively_and_short_values()
    {
        var terms = await Terms(Operator);
        await terms.AddAsync(["Huber"], EntityType.Unknown);

        (await terms.AddAsync(["HUBER", " huber ", "Xa", "  ", "Linde", "linde"], EntityType.Unknown)).Should().Be(1);

        (await terms.ListAsync()).Select(t => t.Value).Should().BeEquivalentTo("Huber", "Linde");
    }

    [Fact]
    public async Task Add_skips_values_longer_than_the_maximum()
    {
        var terms = await Terms(Operator);
        var longest = new string('a', ILearnedTermsRepository.MaximumLength);

        (await terms.AddAsync([longest, longest + "b"], EntityType.Unknown)).Should().Be(1);

        (await terms.ListAsync()).Should().ContainSingle().Which.Value.Should().Be(longest);
    }

    [Fact]
    public async Task Add_stops_at_the_maximum_count_so_the_list_cannot_be_flooded()
    {
        var terms = await Terms(Operator);
        var many = Enumerable.Range(0, ILearnedTermsRepository.MaximumCount + 5).Select(i => $"Begriff{i:D5}").ToList();

        (await terms.AddAsync(many, EntityType.Unknown)).Should().Be(ILearnedTermsRepository.MaximumCount);
        (await terms.AddAsync(["Nachzuegler"], EntityType.Unknown)).Should().Be(0);

        (await terms.ListAsync()).Should().HaveCount(ILearnedTermsRepository.MaximumCount);
    }

    [Fact]
    public async Task Value_is_not_stored_in_plain_text()
    {
        await (await Terms(Operator)).AddAsync(["Geheimwort-Quark"], EntityType.Unknown);
        foreach (var d in _open)
            d.Dispose();
        _open.Clear();
        SqliteConnection.ClearAllPools();

        var bytes = await File.ReadAllBytesAsync(_path);
        Encoding.UTF8.GetString(bytes).Should().NotContain("Geheimwort");
        Encoding.Unicode.GetString(bytes).Should().NotContain("Geheimwort");
    }

    [Fact]
    public async Task Swapped_payload_is_detected()
    {
        var terms = await Terms(Operator);
        await terms.AddAsync(["Huber"], EntityType.Unknown);
        _clock.Advance(TimeSpan.FromSeconds(1));
        await terms.AddAsync(["Linde"], EntityType.Unknown);
        Sql("""
            UPDATE learned_terms SET payload = (SELECT payload FROM learned_terms t2 WHERE t2.id <> learned_terms.id);
            """);

        var act = () => terms.ListAsync();

        await act.Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public async Task Admin_and_viewer_cannot_read_or_add()
    {
        var setup = await VaultAccounts.SignInAsync(_path, Admin.UserName, Admin.Password);
        await setup.CreateAccountAsync(Viewer, UserRole.Viewer);
        setup.Dispose();

        foreach (var account in new[] { Admin, Viewer })
        {
            var terms = await Terms(account);
            await ((Func<Task>)(() => terms.ListAsync())).Should().ThrowAsync<UnauthorizedAccessException>();
            await ((Func<Task>)(() => terms.AddAsync(["Huber"], EntityType.Unknown))).Should().ThrowAsync<UnauthorizedAccessException>();
            await ((Func<Task>)(() => terms.RemoveAsync(Guid.CreateVersion7()))).Should().ThrowAsync<UnauthorizedAccessException>();
        }
    }

    [Fact]
    public async Task Touch_updates_last_seen()
    {
        var terms = await Terms(Operator);
        await terms.AddAsync(["Huber", "Linde"], EntityType.Unknown);
        var huber = (await terms.ListAsync()).Single(t => t.Value == "Huber");
        _clock.Advance(TimeSpan.FromDays(10));

        await terms.TouchAsync([huber.Id]);

        var list = await terms.ListAsync();
        list.Single(t => t.Value == "Huber").LastSeen.Should().Be(_clock.GetUtcNow());
        list.Single(t => t.Value == "Linde").LastSeen.Should().Be(_clock.GetUtcNow().AddDays(-10));
    }

    [Fact]
    public async Task RemoveUnseenBefore_removes_only_old_entries_and_works_without_originals_key()
    {
        var terms = await Terms(Operator);
        await terms.AddAsync(["Huber"], EntityType.Unknown);
        _clock.Advance(TimeSpan.FromDays(100));
        await terms.AddAsync(["Linde"], EntityType.Unknown);

        var removed = await (await Terms(Admin)).RemoveUnseenBeforeAsync(_clock.GetUtcNow().AddDays(-50));

        removed.Should().Be(1);
        (await terms.ListAsync()).Select(t => t.Value).Should().Equal("Linde");
    }

    [Fact]
    public async Task RemoveUnseenBefore_keeps_old_terms_that_were_seen_recently()
    {
        var terms = await Terms(Operator);
        await terms.AddAsync(["Huber"], EntityType.Unknown);
        _clock.Advance(TimeSpan.FromDays(100));
        await terms.TouchAsync([(await terms.ListAsync()).Single().Id]);

        (await terms.RemoveUnseenBeforeAsync(_clock.GetUtcNow().AddDays(-50))).Should().Be(0);
    }

    [Fact]
    public async Task Remove_deletes_entry()
    {
        var terms = await Terms(Operator);
        await terms.AddAsync(["Huber"], EntityType.Unknown);
        var id = (await terms.ListAsync()).Single().Id;

        (await terms.RemoveAsync(id)).Should().BeTrue();
        (await terms.RemoveAsync(id)).Should().BeFalse();
        (await terms.ListAsync()).Should().BeEmpty();
    }
}
