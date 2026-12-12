using Mascoro.Application.Common;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;

namespace Mascoro.Security.Tests.Vault;

/// <summary>
/// Phase 11 (Entscheidung JMX: „Wartezeit wächst“): ab dem 5. Fehlversuch in Folge muss man warten —
/// 30 s, dann jeweils doppelt so lange, höchstens 15 Minuten. Niemand wird dauerhaft ausgesperrt.
/// </summary>
public sealed class SignInThrottleTests : IDisposable
{
    private static readonly Argon2idParameters FastKdf = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);
    private const string User = "op.yilmaz";
    private const string Password = "Operator#Passwort26";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-throttle-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 5, 9, 0, 0, TimeSpan.Zero));

    public SignInThrottleTests()
    {
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "vault.db");
        VaultAccounts.SetUp(_path, new NewAccount("admin.krause", "Admin#Passwort26"), new NewAccount(User, Password), FastKdf);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private Task<VaultAccess> SignIn(string password = Password) => VaultAccounts.SignInAsync(_path, User, password, _clock);

    private async Task Fail(int times)
    {
        for (var i = 0; i < times; i++)
            await FluentActions.Awaiting(() => SignIn("falsch#Passwort26")).Should().ThrowAsync<VaultException>().WithMessage("Benutzername oder Passwort falsch.");
    }

    [Fact]
    public async Task Four_wrong_passwords_cost_no_waiting()
    {
        await Fail(4);

        using var access = await SignIn();
        access.FailedAttemptsSinceLastSignIn.Should().Be(4);
    }

    [Fact]
    public async Task The_fifth_wrong_password_forces_a_30_second_wait()
    {
        await Fail(5);

        (await FluentActions.Awaiting(() => SignIn()).Should().ThrowAsync<VaultException>())
            .WithMessage("Zu viele Fehlversuche. Nächster Versuch in 30 Sekunden möglich.");
        _clock.Advance(TimeSpan.FromSeconds(30));
        using var access = await SignIn();
        access.FailedAttemptsSinceLastSignIn.Should().Be(5, "Versuche während der Wartezeit werden gar nicht erst geprüft");
    }

    [Fact]
    public async Task Each_further_failure_doubles_the_wait()
    {
        await Fail(5);
        _clock.Advance(TimeSpan.FromSeconds(30));
        await Fail(1);

        _clock.Advance(TimeSpan.FromSeconds(59));
        (await FluentActions.Awaiting(() => SignIn()).Should().ThrowAsync<VaultException>()).WithMessage("*1 Sekunde*");
        _clock.Advance(TimeSpan.FromSeconds(1));
        using var access = await SignIn();
    }

    [Fact]
    public async Task The_wait_never_exceeds_15_minutes()
    {
        await Fail(5);
        for (var i = 0; i < 8; i++)
        {
            _clock.Advance(TimeSpan.FromMinutes(15));
            await Fail(1);
        }

        (await FluentActions.Awaiting(() => SignIn()).Should().ThrowAsync<VaultException>()).WithMessage("*15 Minuten*");
        _clock.Advance(TimeSpan.FromMinutes(15));
        using var access = await SignIn();
    }

    [Fact]
    public async Task A_successful_sign_in_starts_counting_from_zero()
    {
        await Fail(4);
        (await SignIn()).Dispose();

        await Fail(4);

        using var access = await SignIn();
        access.FailedAttemptsSinceLastSignIn.Should().Be(4);
    }

    [Fact]
    public async Task Waiting_for_one_account_does_not_block_the_others()
    {
        await Fail(5);

        using var admin = await VaultAccounts.SignInAsync(_path, "admin.krause", "Admin#Passwort26", _clock);
    }
}
