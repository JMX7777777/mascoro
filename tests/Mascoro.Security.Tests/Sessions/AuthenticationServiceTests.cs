using Mascoro.Application.Common;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Sessions;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Tests.Sessions;

/// <summary>Anmeldedienst + Sitzung, wie die Oberfläche sie benutzt.</summary>
public sealed class AuthenticationServiceTests : IDisposable
{
    private static readonly Argon2idParameters FastKdf = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);
    private static readonly NewAccount Admin = new("admin.krause", "Admin#Passwort26");
    private static readonly NewAccount Operator = new("op.yilmaz", "Operator#Passwort26");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-auth-tests", Guid.NewGuid().ToString("N"));
    private readonly VaultAuthenticationService _auth;

    public AuthenticationServiceTests()
    {
        _auth = new VaultAuthenticationService(new VaultLocation(Path.Combine(_dir, "daten", "vault.db")), FastKdf);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task First_start_sets_up_the_vault_in_a_new_folder()
    {
        _auth.IsSetUp.Should().BeFalse();

        await _auth.SetUpAsync(Admin, Operator);

        _auth.IsSetUp.Should().BeTrue();
        File.Exists(Path.Combine(_dir, "daten", "vault.db")).Should().BeTrue();
    }

    [Fact]
    public void Default_location_is_the_app_data_folder()
    {
        VaultLocation.Default().Path.Should().EndWith(Path.Combine("Mascoro", "vault", "vault.db"));
    }

    [Fact]
    public async Task Operator_session_can_tokenize_and_return_values()
    {
        await _auth.SetUpAsync(Admin, Operator);
        using var session = await _auth.SignInAsync(Operator.UserName, Operator.Password);
        var doc = new Document(Guid.CreateVersion7(), "x.txt", "Prüfer Jonas Wennekamp", [new Entity(EntityType.Person, 7, 22, "Jonas Wennekamp")]);

        var (anonymized, _) = await session.Tokens.TokenizeAsync(doc);

        session.User.Should().Be(new Mascoro.Application.Sessions.CurrentUser("op.yilmaz", UserRole.Operator));
        (await session.Tokens.DetokenizeAsync(anonymized.RawText, doc.Id, session.User.Role)).Should().Be("Prüfer Jonas Wennekamp");
        (await session.Audit.VerifyChainIntegrityAsync()).Should().BeTrue();
    }

    [Fact]
    public async Task Admin_session_has_no_token_engine_but_history_and_audit()
    {
        await _auth.SetUpAsync(Admin, Operator);
        using var session = await _auth.SignInAsync(Admin.UserName, Admin.Password);

        FluentActions.Invoking(() => session.Tokens).Should().Throw<UnauthorizedAccessException>();
        (await session.History.ListAsync()).Should().BeEmpty();
        (await session.Audit.VerifyChainIntegrityAsync()).Should().BeTrue();
        (await session.Accounts.ListAsync()).Should().HaveCount(2);
    }

    [Fact]
    public async Task Admin_creates_an_operator_with_an_operator_session_as_witness()
    {
        await _auth.SetUpAsync(Admin, Operator);
        using var admin = await _auth.SignInAsync(Admin.UserName, Admin.Password);
        using var op = await _auth.SignInAsync(Operator.UserName, Operator.Password);

        await admin.Accounts.CreateAsync(new NewAccount("op.schulte", "Operator2#Pass26"), UserRole.Operator, witness: op);

        using var second = await _auth.SignInAsync("op.schulte", "Operator2#Pass26");
        second.User.Role.Should().Be(UserRole.Operator);
    }

    [Fact]
    public async Task Signing_in_before_set_up_fails_clearly()
    {
        await FluentActions.Awaiting(() => _auth.SignInAsync("x", "y")).Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public async Task Session_is_unusable_after_sign_out()
    {
        await _auth.SetUpAsync(Admin, Operator);
        var session = await _auth.SignInAsync(Operator.UserName, Operator.Password);
        session.Dispose();

        FluentActions.Invoking(() => session.Tokens).Should().Throw<ObjectDisposedException>();
        FluentActions.Invoking(() => session.Audit).Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public async Task Expired_history_entries_are_removed_at_sign_in()
    {
        var clock = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.UtcNow);
        var path = Path.Combine(_dir, "daten", "vault.db");
        var auth = new VaultAuthenticationService(new VaultLocation(path), FastKdf, clock);
        await auth.SetUpAsync(Admin, Operator);
        using (var access = await VaultAccounts.SignInAsync(path, Operator.UserName, Operator.Password))
            await access.CreateHistory(clock).AddAsync(Guid.CreateVersion7(), "op.yilmaz", ProcessingMode.Standard, 1, 0, "Alt");
        clock.Advance(TimeSpan.FromDays(91));

        using var session = await auth.SignInAsync(Admin.UserName, Admin.Password);

        (await session.History.ListAsync()).Should().BeEmpty();
        var log = await session.Audit.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
        log[^1].Should().BeEquivalentTo(new { EventType = AuditEventType.HistoryPurged, UserId = "admin.krause", Details = "Einträge=1; Frist=90 Tage" });
    }

    [Fact]
    public async Task Sign_in_forgets_unseen_terms_even_as_admin()
    {
        var clock = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.UtcNow);
        var path = Path.Combine(_dir, "daten", "vault.db");
        var auth = new VaultAuthenticationService(new VaultLocation(path), FastKdf, clock);
        await auth.SetUpAsync(Admin, Operator);
        using (var access = await VaultAccounts.SignInAsync(path, Operator.UserName, Operator.Password))
            await access.CreateLearnedTerms(clock).AddAsync(["Hellweg"], Core.Domain.EntityType.Unknown);
        clock.Advance(TimeSpan.FromDays(366));

        using (var session = await auth.SignInAsync(Admin.UserName, Admin.Password))
        {
            var log = await session.Audit.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
            log[^1].Should().BeEquivalentTo(new { EventType = AuditEventType.TermForgotten, UserId = "admin.krause", Details = "Anzahl=1; Grund=365 Tage ohne Treffer" });
        }
        using var op = await auth.SignInAsync(Operator.UserName, Operator.Password);
        (await op.LearnedTerms.ListAsync()).Should().BeEmpty();
    }
}
