using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mascoro.Presentation;

/// <summary>Bereiche des Arbeitsbereichs (Phase 11; Audit seit Phase 12; Sicherung &amp; Notfall seit Phase 13).</summary>
public enum AppSection
{
    Protect,
    Retrieve,
    History,
    Settings,
    Accounts,
    Audit,
    Backup,
}

/// <summary>Ein Eintrag der Hauptnavigation. Das Symbol wählt die Oberfläche anhand von <paramref name="Section"/>.</summary>
public sealed record NavigationItem(AppSection Section, string Title);

/// <summary>Seiten, die beim Öffnen ihre Daten neu laden.</summary>
public interface ILoadablePage
{
    IAsyncRelayCommand LoadCommand { get; }
}

/// <summary>Arbeitsbereich nach der Anmeldung: Navigation nur mit den Bereichen, die die Rolle darf.</summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly Dictionary<AppSection, object> _pages = [];
    private readonly IUserSession _session;
    private readonly WorkspaceServices _services;
    private readonly Func<Task> _signOut;
    private readonly Action<string> _restored;
    private NavigationItem _selectedItem;

    /// <param name="restored">Nach dem Einspielen einer Sicherung: Sitzung schließen und mit dieser Meldung zur Anmeldung.</param>
    public ShellViewModel(IUserSession session, WorkspaceServices services, Func<Task> signOut, Action<string>? restored = null)
    {
        _session = session;
        _services = services;
        _signOut = signOut;
        _restored = restored ?? (_ => { });
        var role = session.User.Role;
        List<NavigationItem> items = [];
        if (role == UserRole.Operator)
        {
            items.Add(new(AppSection.Protect, UiText.Nav_Protect));
            items.Add(new(AppSection.Retrieve, UiText.Nav_Retrieve));
        }
        items.Add(new(AppSection.History, UiText.Nav_History));
        items.Add(new(AppSection.Settings, UiText.Nav_Settings));
        if (role == UserRole.Admin)
        {
            items.Add(new(AppSection.Accounts, UiText.Nav_Accounts));
            items.Add(new(AppSection.Audit, UiText.Nav_Audit));
            items.Add(new(AppSection.Backup, UiText.Nav_Backup));
        }
        NavigationItems = items;
        _selectedItem = items[0];
        Open(_selectedItem.Section);
    }

    public string Title => UiText.App_Title;

    public CurrentUser User => _session.User;

    public string UserSummary => $"{User.UserName} · {UserMessages.RoleTitle(User.Role)}";

    public string? FailedAttemptsNotice => _session.FailedAttemptsSinceLastSignIn switch
    {
        0 => null,
        1 => UiText.Shell_FailedOne,
        var n => string.Format(System.Globalization.CultureInfo.GetCultureInfo("de-DE"), UiText.Shell_FailedMany, n),
    };

    public IReadOnlyList<NavigationItem> NavigationItems { get; }

    /// <summary>Gewählter Bereich. <c>null</c> (Abwahl durch die Liste) wird ignoriert.</summary>
    public NavigationItem SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (value is null || !SetProperty(ref _selectedItem, value))
                return;
            Open(value.Section);
            OnPropertyChanged(nameof(CurrentPage));
        }
    }

    public object CurrentPage => _pages[_selectedItem.Section];

    [RelayCommand]
    private Task SignOutAsync() => _signOut();

    private void Open(AppSection section)
    {
        if (!_pages.TryGetValue(section, out var page))
        {
            page = section switch
            {
                AppSection.Protect => new ProtectViewModel(_session, _services.Anonymize, _services.Files, _services.Clipboard,
                    () => SelectedItem = NavigationItems.Single(i => i.Section == AppSection.Retrieve)),
                AppSection.Retrieve => new RetrieveViewModel(_session, _services.Detokenize, _services.Clipboard, _services.Clock, _services.Ui),
                AppSection.History => new HistoryViewModel(_session, _services.Clipboard),
                AppSection.Audit => new AuditViewModel(_session, _services.AuditLog, _services.Reports, _services.Files, _services.Clock),
                AppSection.Settings => new SettingsViewModel(_session, _services),
                AppSection.Accounts => new AccountViewModel(_session, _services.Authentication),
                AppSection.Backup => new RecoveryViewModel(_session, _services, _restored),
                _ => throw new ArgumentOutOfRangeException(nameof(section)),
            };
            _pages[section] = page;
        }
        if (page is ILoadablePage loadable)
            _ = loadable.LoadCommand.ExecuteAsync(null);
    }
}
