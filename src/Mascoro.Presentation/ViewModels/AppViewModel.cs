using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Mascoro.Presentation;

/// <summary>
/// Wurzel der Oberfläche (Phase 11): Ersteinrichtung → Anmelden → Arbeitsbereich.
/// Nach <see cref="IdleLimit"/> ohne Eingabe wird automatisch gesperrt (Entscheidung JMX): Sitzung schließen
/// (Schlüssel überschreiben), Eintrag im Audit-Log, zurück zur Anmeldung.
/// </summary>
public sealed partial class AppViewModel : ObservableObject, IDisposable
{
    public static TimeSpan IdleLimit { get; } = TimeSpan.FromMinutes(15);

    private readonly IAuthenticationService _auth;
    private readonly WorkspaceServices _services;
    private readonly IUiThread _ui;
    private readonly TimeProvider _clock;
    private IUserSession? _session;
    private ITimer? _idleTimer;

    [ObservableProperty]
    private object _current;

    public AppViewModel(IAuthenticationService auth, IAnonymizeDocumentUseCase anonymize, IDetokenizeUseCase detokenize,
        Mascoro.Application.Audit.IAuditLogUseCase auditLog, Mascoro.Application.Audit.IKritisReportUseCase reports,
        IFileDialogService files, IClipboardService clipboard, IUiThread ui, TimeProvider clock,
        Mascoro.Core.Engines.IRecoveryEngine recovery, Mascoro.Application.History.IHistoryRetentionUseCase retention,
        Theming.IThemeService theme, ILanguageService? language = null)
    {
        _auth = auth;
        _services = new WorkspaceServices(auth, anonymize, detokenize, auditLog, reports, files, clipboard, clock, ui, recovery, retention, theme)
        {
            Learning = new Mascoro.Application.Learning.LearnedTermsUseCase(clock),
            Language = language ?? new MemoryLanguageService(),
        };
        _ui = ui;
        _clock = clock;
        _current = auth.IsSetUp ? NewSignIn(null) : NewSetUp();
        Localization.Changed += OnLanguageChanged;
    }

    /// <summary>
    /// Phase 16: Texte werden beim Aufbau gelesen — darum nach einem Sprachwechsel die aktuelle Seite neu aufbauen.
    /// Die Anmeldung bleibt bestehen; die Einführung bleibt im selben Schritt; angemeldet geht es zurück in die Einstellungen.
    /// </summary>
    private void OnLanguageChanged(object? sender, EventArgs e) => _ui.Post(() =>
    {
        Current = Current switch
        {
            OnboardingViewModel onboarding => SameStep(NewSetUp(), onboarding.CurrentIndex),
            ShellViewModel when _session is { } session => NewShell(session, AppSection.Settings),
            SignInViewModel => NewSignIn(null),
            _ => Current,
        };
    });

    public string Title => UiText.App_Title;

    /// <summary>Jede Eingabe (Maus, Tastatur) verschiebt die automatische Sperre.</summary>
    public void RegisterActivity() => _idleTimer?.Change(IdleLimit, Timeout.InfiniteTimeSpan);

    public void Dispose()
    {
        Localization.Changed -= OnLanguageChanged;
        Close();
    }

    private SignInViewModel NewSignIn(string? notice) => new(_auth, OnSignedIn, OpenRestore) { Notice = notice };

    /// <summary>Erster Start (Phase 15c): Einführung, deren letzter Schritt die Konten anlegt.</summary>
    private OnboardingViewModel NewSetUp() =>
        new(new AppearanceViewModel(_services.Theme, _services.Language),
            new SetUpViewModel(_auth, () => Current = NewSignIn(UiText.Onboarding_Done), OpenRestore));

    /// <summary>Vom Anmeldebildschirm/der Ersteinrichtung: Vault aus einer Sicherung einspielen (z. B. nach Festplattenschaden).</summary>
    private void OpenRestore()
    {
        Current = new RestoreViewModel(_services.Recovery, _services.Files, AfterRestore, () => Current = _auth.IsSetUp ? NewSignIn(null) : NewSetUp());
    }

    /// <summary>Nach dem Einspielen: offene Sitzung schließen (ihr Vault wurde ersetzt) und neu anmelden lassen.</summary>
    private void AfterRestore(string notice)
    {
        Close();
        Current = NewSignIn(notice);
    }

    private void OnSignedIn(IUserSession session)
    {
        Close();
        _session = session;
        Current = NewShell(session, null);
        _idleTimer = _clock.CreateTimer(_ => _ui.Post(() => _ = LockIfStillOpenAsync(session)), null, IdleLimit, Timeout.InfiniteTimeSpan);
    }

    private static OnboardingViewModel SameStep(OnboardingViewModel onboarding, int index)
    {
        onboarding.CurrentIndex = index;
        return onboarding;
    }

    private ShellViewModel NewShell(IUserSession session, AppSection? section)
    {
        var shell = new ShellViewModel(session, _services, () => EndAsync(AuditEventType.VaultClosed, "Grund=abgemeldet", null), AfterRestore);
        if (section is { } wanted)
            shell.SelectedItem = shell.NavigationItems.Single(i => i.Section == wanted);
        return shell;
    }

    private Task LockIfStillOpenAsync(IUserSession session) =>
        ReferenceEquals(session, _session)
            ? EndAsync(AuditEventType.SessionExpired, "Grund=15 Minuten ohne Eingabe", "Nach 15 Minuten ohne Eingabe gesperrt — bitte neu anmelden.")
            : Task.CompletedTask;

    private async Task EndAsync(AuditEventType reason, string details, string? notice)
    {
        var session = _session;
        if (session is null)
            return;
        try
        {
            await session.Audit.AppendAsync(reason, session.User.UserName, null, details, CancellationToken.None);
        }
#pragma warning disable CA1031 // Sperren/Abmelden darf nie am Protokoll scheitern — die Schlüssel werden in jedem Fall überschrieben.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
        finally
        {
            Close();
            Current = NewSignIn(notice);
        }
    }

    private void Close()
    {
        _idleTimer?.Dispose();
        _idleTimer = null;
        _session?.Dispose();
        _session = null;
    }
}
