using FluentAssertions;
using Mascoro.Application.Sessions;
using Mascoro.Application.Settings;
using Mascoro.Core.Domain;

namespace Mascoro.Presentation.Tests;

/// <summary>Phase 15c — Einstellungen: Aussehen für alle, Mein Konto, Mein Protokoll (Bearbeiter; zog aus der Navigation hierher).</summary>
[Collection(nameof(Mascoro.Presentation.Tests.Texts.LanguageCollection))]
public sealed class SettingsViewModelTests
{
    private readonly FakeAuth _auth = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeAuditLog _audit = new();
    private readonly FakeTheme _theme = new();

    private SettingsViewModel Settings(UserRole role) =>
        new(new FakeSession(new CurrentUser("jemand", role), _auth),
            new WorkspaceServices(_auth, new FakeAnonymize(), new FakeDetokenize(), _audit, _audit, _dialogs, _dialogs, TimeProvider.System, new ImmediateUiThread(),
                new FakeRecovery(), new Mascoro.Application.History.HistoryRetentionUseCase(TimeProvider.System), _theme));

    [Fact]
    public void Operator_finds_own_protocol_in_settings()
    {
        var settings = Settings(UserRole.Operator);

        settings.Tabs.Select(t => t.Title).Should().Equal("Aussehen", "Mein Konto", "Mein Protokoll", "Gelernte Begriffe", "Branchenpakete", "Eigene Begriffe", "Über Mascoro");
        settings.Tabs[1].Page.Should().BeOfType<AccountViewModel>();
        settings.Tabs[2].Page.Should().BeOfType<AuditViewModel>();
        settings.Tabs[3].Page.Should().BeOfType<LearnedTermsViewModel>("nur Bearbeiter besitzen den Schlüssel dazu (Phase 15d)");
    }

    [Fact]
    public void Admin_has_no_own_protocol_tab()
    {
        // Admins verwalten Konten und Protokoll in eigenen Bereichen der Navigation.
        Settings(UserRole.Admin).Tabs.Select(t => t.Title).Should().Equal("Aussehen", "Branchenpakete", "Eigene Begriffe", "Über Mascoro");
        Settings(UserRole.Viewer).Tabs.Select(t => t.Title).Should().Equal("Aussehen", "Mein Konto", "Über Mascoro");
    }

    [Fact]
    public void About_shows_version_license_and_every_shipped_component()
    {
        // Phase 15g (Spec §5.6): Version und Lizenzen stehen im Fenster — die Liste kommt aus THIRD-PARTY-NOTICES.md (eine Quelle).
        var about = Settings(UserRole.Viewer).Tabs.Last().Page.Should().BeOfType<AboutViewModel>().Subject;

        about.Version.Should().MatchRegex(@"^\d+\.\d+\.\d+$");
        about.Notices.Should().Contain("Tesseract").And.Contain("AFL-3.0").And.Contain("Avalonia");
        about.License.Should().Contain("MIT");
        about.Components.Should().Contain(c => c.Name.StartsWith("Tesseract OCR") && c.License == "Apache-2.0");
        about.Components.Should().NotContain(c => c.Name == "Komponente" || c.Name.StartsWith("---"), "Kopfzeile und Trennlinie sind keine Bausteine");
        about.Components.Should().Contain(c => c.Name == "Tesseract deu.traineddata (tessdata)", "Code-Zeichen aus der Markdown-Tabelle verschwinden");
        about.Components.Should().Contain(c => c.Name.StartsWith("Avalonia") && c.Purpose == "Oberfläche");
    }

    [Fact]
    public void About_lists_the_components_in_english_when_english_is_chosen()
    {
        // Phase 16: THIRD-PARTY-NOTICES.md hat eine englische Spalte — das Fenster zeigt die Spalte der gewählten Sprache.
        try
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.English);
            var about = new AboutViewModel();

            about.Components.Should().Contain(c => c.Name.StartsWith("Avalonia") && c.Purpose == "User interface");
            about.Components.Should().OnlyContain(c => !System.Text.RegularExpressions.Regex.IsMatch(c.Name + c.Purpose, "[äöüÄÖÜß]"));
            about.Components.Should().HaveCount(new AboutViewModel().Components.Count);
        }
        finally
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.German);
        }
    }

    [Fact]
    public void Choosing_a_tab_loads_its_page()
    {
        var settings = Settings(UserRole.Operator);

        settings.Selected = settings.Tabs[2];

        _audit.Loads.Should().ContainSingle();
        settings.Selected.Should().BeSameAs(settings.Tabs[2]);
        settings.Selected = null!;
        settings.Selected.Should().BeSameAs(settings.Tabs[2], "Abwahl durch die Liste wird ignoriert");
    }

    [Fact]
    public void Choosing_a_style_applies_it_at_once()
    {
        var appearance = Settings(UserRole.Viewer).Appearance;

        appearance.Selected = appearance.Choices.Single(c => c.Style == AppStyle.Warm);

        _theme.Applied.Should().Equal(AppStyle.Warm);
    }

    [Fact]
    public void Style_choices_explain_themselves()
    {
        var appearance = new AppearanceViewModel(_theme);

        appearance.Choices.Select(c => (c.Style, c.Title, c.Description)).Should().Equal(
            (AppStyle.Light, "Hell", "ruhig & klar"),
            (AppStyle.Dark, "Dunkel", "modern & augenschonend"),
            (AppStyle.Warm, "Warm", "freundlich & persönlich"),
            (AppStyle.Automatic, "Automatisch", "wie dein System"));
    }

    [Fact]
    public void Current_style_is_preselected()
    {
        _theme.Apply(AppStyle.Dark);
        _theme.Applied.Clear();

        var appearance = new AppearanceViewModel(_theme);

        appearance.Selected.Style.Should().Be(AppStyle.Dark);
        _theme.Applied.Should().BeEmpty("Vorauswahl ist kein Wechsel");
        appearance.Selected = null!;
        appearance.Selected.Style.Should().Be(AppStyle.Dark);
    }
}
