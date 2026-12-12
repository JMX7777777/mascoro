using Mascoro.Application.Common;
using Mascoro.Core.Domain;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;

namespace Mascoro.Presentation.Tests;

/// <summary>Phase 11: Ersteinrichtung → Anmelden → Arbeitsbereich; Abmelden; automatische Sperre nach 15 Minuten.</summary>
public sealed class AppViewModelTests
{
    private readonly FakeAuth _auth = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeTimeProvider _clock = new();
    private FakeRecovery Recovery { get; } = new();

    private AppViewModel App() => new(_auth, new FakeAnonymize(), new FakeDetokenize(), new FakeAuditLog(), new FakeAuditLog(), _dialogs, _dialogs, new ImmediateUiThread(), _clock,
        Recovery, new Mascoro.Application.History.HistoryRetentionUseCase(_clock), new FakeTheme());

    private FakeAuth WithAccounts()
    {
        _auth.Accounts["admin.krause"] = ("Admin#Passwort26", UserRole.Admin);
        _auth.Accounts["op.yilmaz"] = ("Operator#Passwort26", UserRole.Operator);
        return _auth;
    }

    private async Task<(AppViewModel App, ShellViewModel Shell)> SignedIn(string user = "op.yilmaz", string password = "Operator#Passwort26")
    {
        WithAccounts();
        var app = App();
        var signIn = (SignInViewModel)app.Current;
        signIn.UserName = user;
        signIn.Password = password;
        await signIn.SignInCommand.ExecuteAsync(null);
        return (app, (ShellViewModel)app.Current);
    }

    // ── Start ──────────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void First_start_shows_onboarding_then_sign_in()
    {
        var onboarding = App().Current.Should().BeOfType<OnboardingViewModel>().Subject;

        onboarding.Current.Should().Be(OnboardingStep.Welcome);
        onboarding.SetUp.Should().NotBeNull("der letzte Schritt ist die bisherige Ersteinrichtung");
    }

    [Fact]
    public void Set_up_vault_skips_onboarding()
    {
        WithAccounts();

        App().Current.Should().NotBeOfType<OnboardingViewModel>();
    }

    [Fact]
    public void Later_starts_show_the_sign_in()
    {
        WithAccounts();

        App().Current.Should().BeOfType<SignInViewModel>();
    }

    // ── Ersteinrichtung ────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Set_up_creates_admin_and_operator_and_continues_to_sign_in()
    {
        var app = App();
        var setUp = ((OnboardingViewModel)app.Current).SetUp;
        setUp.AdminName = "admin.krause";
        setUp.AdminPassword = setUp.AdminPasswordRepeat = "Admin#Passwort26";
        setUp.OperatorName = "op.yilmaz";
        setUp.OperatorPassword = setUp.OperatorPasswordRepeat = "Operator#Passwort26";

        await setUp.SetUpCommand.ExecuteAsync(null);

        _auth.SetUpWith.Should().Be((new NewAccount("admin.krause", "Admin#Passwort26"), new NewAccount("op.yilmaz", "Operator#Passwort26")));
        app.Current.Should().BeOfType<SignInViewModel>().Which.Notice.Should().Contain("eingerichtet");
        setUp.AdminPassword.Should().BeEmpty("Passwörter bleiben nicht im Speicher der Oberfläche");
        setUp.OperatorPassword.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Admin#Passwort26", "Admin#Passwort27", "Operator#Passwort26", "stimmen nicht überein")]
    [InlineData("Admin#Passwort26", "Admin#Passwort26", "Op#Kurz", "12 Zeichen")]
    public async Task Set_up_checks_the_passwords_before_creating_anything(string admin, string repeat, string op, string message)
    {
        var app = App();
        var setUp = ((OnboardingViewModel)app.Current).SetUp;
        setUp.AdminName = "admin.krause";
        setUp.AdminPassword = admin;
        setUp.AdminPasswordRepeat = repeat;
        setUp.OperatorName = "op.yilmaz";
        setUp.OperatorPassword = setUp.OperatorPasswordRepeat = op;

        await setUp.SetUpCommand.ExecuteAsync(null);

        setUp.Error.Should().Contain(message);
        _auth.IsSetUp.Should().BeFalse();
        ((OnboardingViewModel)app.Current).SetUp.Should().BeSameAs(setUp);
    }

    [Fact]
    public async Task Set_up_errors_are_shown()
    {
        var setUp = ((OnboardingViewModel)App().Current).SetUp;
        setUp.AdminName = setUp.OperatorName = "gleich";
        setUp.AdminPassword = setUp.AdminPasswordRepeat = setUp.OperatorPassword = setUp.OperatorPasswordRepeat = "Passwort#2026ab";

        await setUp.SetUpCommand.ExecuteAsync(null);

        setUp.Error.Should().Contain("verschiedene Namen");
    }

    // ── Anmelden ───────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Signing_in_opens_the_workspace_for_this_user()
    {
        var (_, shell) = await SignedIn();

        shell.User.Should().Be(new Mascoro.Application.Sessions.CurrentUser("op.yilmaz", UserRole.Operator));
        shell.UserSummary.Should().Be("op.yilmaz · Bearbeiter");
    }

    [Fact]
    public async Task Wrong_password_stays_on_sign_in_with_a_message_and_clears_the_password()
    {
        WithAccounts();
        var app = App();
        var signIn = (SignInViewModel)app.Current;
        signIn.UserName = "op.yilmaz";
        signIn.Password = "falsch";

        await signIn.SignInCommand.ExecuteAsync(null);

        app.Current.Should().BeSameAs(signIn);
        signIn.Error.Should().Be("Benutzername oder Passwort falsch.");
        signIn.Password.Should().BeEmpty();
        signIn.UserName.Should().Be("op.yilmaz");
    }

    [Fact]
    public async Task Failed_attempts_since_the_last_sign_in_are_shown()
    {
        _auth.FailedAttempts = 3;

        var (_, shell) = await SignedIn();

        shell.FailedAttemptsNotice.Should().Contain("3 fehlgeschlagene");
    }

    [Fact]
    public async Task No_notice_without_failed_attempts()
    {
        var (_, shell) = await SignedIn();

        shell.FailedAttemptsNotice.Should().BeNull();
    }

    // ── Abmelden + automatische Sperre ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Signing_out_closes_the_session()
    {
        var (app, shell) = await SignedIn();

        await shell.SignOutCommand.ExecuteAsync(null);

        _auth.Sessions.Single().Disposed.Should().BeTrue();
        _auth.Sessions.Single().AuditEntries.Should().ContainSingle(e => e.EventType == AuditEventType.VaultClosed);
        app.Current.Should().BeOfType<SignInViewModel>().Which.Password.Should().BeEmpty();
    }

    [Fact]
    public async Task Fifteen_idle_minutes_lock_the_app()
    {
        var (app, _) = await SignedIn();

        _clock.Advance(TimeSpan.FromMinutes(15));

        var session = _auth.Sessions.Single();
        session.Disposed.Should().BeTrue("die Schlüssel werden überschrieben");
        session.AuditEntries.Should().ContainSingle(e => e.EventType == AuditEventType.SessionExpired)
            .Which.Details.Should().Be("Grund=15 Minuten ohne Eingabe");
        app.Current.Should().BeOfType<SignInViewModel>().Which.Notice.Should().Contain("15 Minuten");
    }

    [Fact]
    public async Task Activity_postpones_the_lock()
    {
        var (app, shell) = await SignedIn();

        _clock.Advance(TimeSpan.FromMinutes(14));
        app.RegisterActivity();
        _clock.Advance(TimeSpan.FromMinutes(14));

        app.Current.Should().BeSameAs(shell);
        _clock.Advance(TimeSpan.FromMinutes(1));
        app.Current.Should().BeOfType<SignInViewModel>();
    }

    [Fact]
    public async Task No_lock_after_signing_out()
    {
        var (app, shell) = await SignedIn();
        await shell.SignOutCommand.ExecuteAsync(null);
        var signIn = app.Current;

        _clock.Advance(TimeSpan.FromMinutes(30));

        app.Current.Should().BeSameAs(signIn);
        _auth.Sessions.Single().AuditEntries.Should().NotContain(e => e.EventType == AuditEventType.SessionExpired);
    }

    private sealed class QueuedUiThread : Mascoro.Presentation.Services.IUiThread
    {
        public Queue<Action> Pending { get; } = new();
        public void Post(Action action) => Pending.Enqueue(action);
    }

    [Fact]
    public async Task A_lock_that_was_already_on_its_way_does_not_hit_the_next_user()
    {
        // Die Sperre ist ausgelöst, aber der Oberflächen-Thread kommt erst dran, nachdem jemand neu angemeldet ist.
        WithAccounts();
        var ui = new QueuedUiThread();
        var app = new AppViewModel(_auth, new FakeAnonymize(), new FakeDetokenize(), new FakeAuditLog(), new FakeAuditLog(), _dialogs, _dialogs, ui, _clock,
            Recovery, new Mascoro.Application.History.HistoryRetentionUseCase(_clock), new FakeTheme());
        async Task SignIn(string user, string password)
        {
            var signIn = (SignInViewModel)app.Current;
            signIn.UserName = user;
            signIn.Password = password;
            await signIn.SignInCommand.ExecuteAsync(null);
        }

        await SignIn("op.yilmaz", "Operator#Passwort26");
        _clock.Advance(TimeSpan.FromMinutes(15));
        ui.Pending.Should().ContainSingle("die Sperre wartet auf den Oberflächen-Thread");
        await ((ShellViewModel)app.Current).SignOutCommand.ExecuteAsync(null);
        await SignIn("admin.krause", "Admin#Passwort26");
        var second = app.Current;

        ui.Pending.Dequeue()();

        app.Current.Should().BeSameAs(second);
        _auth.Sessions[1].Disposed.Should().BeFalse();
    }

    [Fact]
    public async Task Closing_the_app_closes_the_session()
    {
        var (app, _) = await SignedIn();

        app.Dispose();

        _auth.Sessions.Single().Disposed.Should().BeTrue();
    }
    // ── Phase 13: Sicherung einspielen ─────────────────────────────────────────────────────────────────

    private static void Fill(RestoreViewModel restore)
    {
        restore.BackupPath = "/stick/mascoro.mascoro-backup";
        restore.AdminName = "admin.krause";
        restore.AdminPassword = "Admin#Passwort26";
        restore.OperatorName = "op.yilmaz";
        restore.OperatorPassword = "Operator#Passwort26";
        restore.Confirmed = true;
    }

    [Fact]
    public async Task A_broken_vault_can_be_restored_from_the_sign_in()
    {
        WithAccounts();
        var app = App();

        ((SignInViewModel)app.Current).OpenRestoreCommand.Execute(null);
        var restore = app.Current.Should().BeOfType<RestoreViewModel>().Subject;
        Fill(restore);
        await restore.RestoreCommand.ExecuteAsync(null);

        Recovery.Restored.Should().ContainSingle();
        app.Current.Should().BeOfType<SignInViewModel>().Which.Notice.Should().Contain("wiederhergestellt");
    }

    [Fact]
    public void A_lost_vault_can_be_restored_instead_of_set_up_again()
    {
        var app = App();

        (((OnboardingViewModel)app.Current).SetUp).OpenRestoreCommand.Execute(null);
        var restore = app.Current.Should().BeOfType<RestoreViewModel>().Subject;
        restore.BackCommand.Execute(null);

        app.Current.Should().BeOfType<OnboardingViewModel>("ohne Vault geht es zurück zur Ersteinrichtung");
    }

    [Fact]
    public async Task Restoring_on_the_admin_page_closes_the_session()
    {
        var (app, shell) = await SignedIn("admin.krause", "Admin#Passwort26");
        shell.SelectedItem = shell.NavigationItems.Single(i => i.Section == AppSection.Backup);
        var page = (RecoveryViewModel)shell.CurrentPage;
        Fill(page.Restore);

        await page.Restore.RestoreCommand.ExecuteAsync(null);

        _auth.Sessions.Single().Disposed.Should().BeTrue("ihr Vault wurde ersetzt");
        app.Current.Should().BeOfType<SignInViewModel>().Which.Notice.Should().Contain("Bitte neu anmelden");
    }
}
