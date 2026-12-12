using Mascoro.Application.Sessions;
using Mascoro.Application.Settings;
using Mascoro.Core.Domain;
using Mascoro.Presentation.Theming;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Mascoro.Presentation;

/// <summary>Ein wählbarer Stil (Phase 15c).</summary>
public sealed record StyleChoice(AppStyle Style, string Title, string Description)
{
    /// <summary>Farben für die Vorschau-Kachel („Automatisch“ zeigt Hell).</summary>
    public Palette Preview => Palettes.For(Style, systemIsDark: false);
}

/// <summary>Aussehen wählen — der Stil wechselt sofort (auch in der Einführung beim ersten Start).</summary>
public sealed partial class AppearanceViewModel : ObservableObject
{
    private readonly IThemeService _theme;
    private readonly ILanguageService _language;
    private StyleChoice _selected;
    private LanguageChoice _selectedLanguage;

    public AppearanceViewModel(IThemeService theme, ILanguageService? language = null)
    {
        _theme = theme;
        _language = language ?? new MemoryLanguageService();
        LanguageChoices =
        [
            new(AppLanguage.Automatic, UiText.Language_Automatic),
            new(AppLanguage.German, "Deutsch"),
            new(AppLanguage.English, "English"),
        ];
        _selectedLanguage = LanguageChoices.Single(c => c.Language == _language.Selected);
        Choices =
        [
            new(AppStyle.Light, UiText.Style_Light, UiText.Style_Light_Description),
            new(AppStyle.Dark, UiText.Style_Dark, UiText.Style_Dark_Description),
            new(AppStyle.Warm, UiText.Style_Warm, UiText.Style_Warm_Description),
            new(AppStyle.Automatic, UiText.Style_Automatic, UiText.Style_Automatic_Description),
        ];
        _selected = Choices.Single(c => c.Style == theme.Selected);
    }

    public IReadOnlyList<StyleChoice> Choices { get; }

    /// <summary>Phase 16: wählbare Sprachen. Der Wechsel gilt sofort — die Fenster bauen sich mit den neuen Texten neu auf.</summary>
    public IReadOnlyList<LanguageChoice> LanguageChoices { get; }

    public LanguageChoice SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (value is null || !SetProperty(ref _selectedLanguage, value))
                return;
            _language.Apply(value.Language);
        }
    }

    /// <summary>Gewählter Stil. <c>null</c> (Abwahl durch die Liste) wird ignoriert.</summary>
    public StyleChoice Selected
    {
        get => _selected;
        set
        {
            if (value is null || !SetProperty(ref _selected, value))
                return;
            _theme.Apply(value.Style);
        }
    }
}

/// <summary>Ein Reiter der Einstellungen.</summary>
public sealed record SettingsTab(string Title, object Page);

/// <summary>
/// Einstellungen (Phase 15c): Aussehen für alle; Mein Konto für Nicht-Admins (Admins haben „Konten“); Mein Protokoll für Bearbeiter
/// (bisher eigener Navigationspunkt); Gelernte Begriffe für Bearbeiter (15d); Branchenpakete + Eigene Begriffe für Admin und Bearbeiter (15e).
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private SettingsTab _selected;

    public SettingsViewModel(IUserSession session, WorkspaceServices services)
    {
        Appearance = new AppearanceViewModel(services.Theme, services.Language);
        List<SettingsTab> tabs = [new(UiText.Settings_Appearance, Appearance)];
        var role = session.User.Role;
        if (role != UserRole.Admin)
            tabs.Add(new(UiText.Settings_MyAccount, new AccountViewModel(session, services.Authentication)));
        if (role == UserRole.Operator)
        {
            tabs.Add(new(UiText.Settings_MyProtocol, new AuditViewModel(session, services.AuditLog, services.Reports, services.Files, services.Clock)));
            tabs.Add(new(UiText.Settings_Learned, new LearnedTermsViewModel(session, services.Learning)));
        }
        if (role is UserRole.Admin or UserRole.Operator)
        {
            tabs.Add(new(UiText.Settings_Packages, new PackagesViewModel(session, services.Detection, services.Files)));
            tabs.Add(new(UiText.Settings_OwnTerms, new OwnTermsViewModel(session, services.Detection)));
        }
        tabs.Add(new(UiText.Settings_About, new AboutViewModel()));
        Tabs = tabs;
        _selected = tabs[0];
    }

    public AppearanceViewModel Appearance { get; }

    public IReadOnlyList<SettingsTab> Tabs { get; }

    /// <summary>Gewählter Reiter. <c>null</c> wird ignoriert; Seiten mit Daten laden beim Öffnen neu.</summary>
    public SettingsTab Selected
    {
        get => _selected;
        set
        {
            if (value is null || !SetProperty(ref _selected, value))
                return;
            if (value.Page is ILoadablePage loadable)
                _ = loadable.LoadCommand.ExecuteAsync(null);
        }
    }
}
