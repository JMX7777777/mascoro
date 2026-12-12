using FluentAssertions;
using Mascoro.Application.Packages;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;

namespace Mascoro.Presentation.Tests;

/// <summary>Phase 15e — Branche in der Einführung, Einstellungen „Branchenpakete“ und „Eigene Begriffe“.</summary>
[Collection(nameof(Mascoro.Presentation.Tests.Texts.LanguageCollection))]
public sealed class PackagesViewModelTests
{
    private const string Imported = """
        { "id": "steuerbuero", "name": "Steuerbüro", "version": "1.0", "description": "Mandanten",
          "entries": [ { "label": "Mandant", "kind": "pattern", "pattern": "M-\\d{6}" } ], "neverRedact": [] }
        """;

    private readonly FakeAuth _auth = new();
    private readonly FakeDialogs _dialogs = new();

    private FakeSession Session(UserRole role)
    {
        var session = new FakeSession(new CurrentUser(role == UserRole.Admin ? "admin.krause" : "op.yilmaz", role), _auth);
        session.Detection.Current = DetectionSettings.Empty;
        return session;
    }

    // ── Einführung ───────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Onboarding_asks_for_the_industry_before_the_accounts()
    {
        var setUp = new SetUpViewModel(_auth, () => { });
        var onboarding = new OnboardingViewModel(new AppearanceViewModel(new FakeTheme()), setUp);

        onboarding.Steps.Should().Equal(OnboardingStep.Welcome, OnboardingStep.Appearance, OnboardingStep.Industry, OnboardingStep.Accounts);
        onboarding.NextCommand.Execute(null);
        onboarding.NextCommand.Execute(null);
        onboarding.CurrentPage.Should().BeSameAs(setUp.Industry);
        onboarding.Title.Should().Be(UiText.Onboarding_IndustryTitle);
        setUp.Industry.Choices.Select(c => c.Name).Should().Equal("Gas & Wasser", "Kanzlei", "Praxis");
        setUp.Industry.Choices.Should().OnlyContain(c => !c.IsSelected, "nichts ist vorausgewählt — der Grundschutz gilt ohnehin");
    }

    [Fact]
    public async Task Setup_passes_the_chosen_packages()
    {
        var setUp = new SetUpViewModel(_auth, () => { })
        {
            AdminName = "admin.krause", AdminPassword = "Admin#Passwort26", AdminPasswordRepeat = "Admin#Passwort26",
            OperatorName = "op.yilmaz", OperatorPassword = "Operator#Passwort26", OperatorPasswordRepeat = "Operator#Passwort26",
        };
        setUp.Industry.Choices.Single(c => c.Id == "kanzlei").IsSelected = true;

        await setUp.SetUpCommand.ExecuteAsync(null);

        _auth.SetUpPackages.Should().Equal("kanzlei");
    }

    // ── Branchenpakete ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Admin_sees_all_packages_and_switches_them()
    {
        var session = Session(UserRole.Admin);
        var page = new PackagesViewModel(session, new DetectionSettingsUseCase(), _dialogs);
        await page.LoadCommand.ExecuteAsync(null);

        page.CanEdit.Should().BeTrue();
        page.Packages.Select(p => p.Name).Should().Equal("Gas & Wasser", "Kanzlei", "Praxis");
        await page.ToggleCommand.ExecuteAsync(page.Packages[1]);

        session.Detection.Current.EnabledPackages.Should().Equal("kanzlei");
        page.Packages[1].IsEnabled.Should().BeTrue();
    }

    [Fact]
    public async Task Operator_sees_packages_but_cannot_switch_or_import()
    {
        var page = new PackagesViewModel(Session(UserRole.Operator), new DetectionSettingsUseCase(), _dialogs);
        await page.LoadCommand.ExecuteAsync(null);

        page.CanEdit.Should().BeFalse();
        page.Packages.Should().HaveCount(3);
        page.ImportCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Admin_imports_a_package_file()
    {
        var session = Session(UserRole.Admin);
        var page = new PackagesViewModel(session, new DetectionSettingsUseCase(), _dialogs);
        await page.LoadCommand.ExecuteAsync(null);
        _dialogs.NextPackage = Imported;

        await page.ImportCommand.ExecuteAsync(null);

        page.Packages.Select(p => p.Name).Should().Contain("Steuerbüro");
        page.Message.Should().Contain("Steuerbüro");
    }

    [Fact]
    public async Task Broken_package_file_shows_a_plain_message()
    {
        var page = new PackagesViewModel(Session(UserRole.Admin), new DetectionSettingsUseCase(), _dialogs);
        _dialogs.NextPackage = "{ kaputt";

        await page.ImportCommand.ExecuteAsync(null);

        page.Error.Should().Contain("keine gültige Paketdatei");
    }

    // ── Eigene Begriffe ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Words_are_added_from_a_comma_list()
    {
        var session = Session(UserRole.Operator);
        var page = new OwnTermsViewModel(session, new DetectionSettingsUseCase());
        await page.LoadCommand.ExecuteAsync(null);
        page.NewLabel = "Projekt";
        page.Kind = OwnTermKind.Words;
        page.NewWords = "Sonnenhof, Blaue Lagune";

        await page.AddCommand.ExecuteAsync(null);

        session.Detection.Current.OwnTerms.Should().ContainSingle().Which.Values.Should().Equal("Sonnenhof", "Blaue Lagune");
        page.Terms.Should().ContainSingle().Which.Label.Should().Be("Projekt");
        page.NewWords.Should().BeEmpty();
    }

    [Fact]
    public async Task Builder_makes_a_pattern_and_the_test_line_shows_hits_live()
    {
        var page = new OwnTermsViewModel(Session(UserRole.Operator), new DetectionSettingsUseCase())
        {
            NewLabel = "Auftrag",
            Kind = OwnTermKind.Builder,
            BuilderPrefix = "AU-",
            BuilderDigits = 5,
        };

        page.TestLine = "Auftrag AU-12345 und AU-1234 und XAU-99999";

        page.PreviewPattern.Should().Be(@"\bAU-\d{5}\b");
        page.TestResult.Should().Be("Treffer: AU-12345");
    }

    [Fact]
    public void Invalid_expression_shows_why_in_the_test_line()
    {
        var page = new OwnTermsViewModel(Session(UserRole.Operator), new DetectionSettingsUseCase())
        {
            NewLabel = "Auftrag",
            Kind = OwnTermKind.Expression,
            Expression = @"\d*",
            TestLine = "123",
        };

        page.TestResult.Should().Contain("leeren Text");
        page.AddCommand.CanExecute(null).Should().BeTrue("Fehler zeigt erst das Hinzufügen verbindlich");
    }

    [Fact]
    public async Task Deleting_a_term_removes_it()
    {
        var session = Session(UserRole.Admin);
        session.Detection.Current = new DetectionSettings([], [], [PackageEntry.Words("Projekt", "Sonnenhof"), PackageEntry.ForPattern("Auftrag", @"AU-\d{5}")]);
        var page = new OwnTermsViewModel(session, new DetectionSettingsUseCase());
        await page.LoadCommand.ExecuteAsync(null);
        page.Selected = page.Terms[0];

        await page.DeleteCommand.ExecuteAsync(null);

        session.Detection.Current.OwnTerms.Should().ContainSingle().Which.Label.Should().Be("Auftrag");
        page.Terms.Should().ContainSingle();
    }

    [Fact]
    public async Task Term_rows_describe_words_and_patterns()
    {
        var session = Session(UserRole.Operator);
        session.Detection.Current = new DetectionSettings([], [], [PackageEntry.Words("Projekt", "Sonnenhof", "Linde"), PackageEntry.ForPattern("Auftrag", @"AU-\d{5}")]);
        var page = new OwnTermsViewModel(session, new DetectionSettingsUseCase());

        await page.LoadCommand.ExecuteAsync(null);

        page.Terms.Select(t => t.Description).Should().Equal("Wörter: Sonnenhof, Linde", @"Muster: AU-\d{5}");
    }

    [Fact]
    public void Built_in_packages_are_named_in_the_language_of_the_screen()
    {
        try
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.English);
            new IndustryViewModel().Choices.Select(c => c.Name).Should().Equal("Gas & water", "Law firm", "Medical practice");
        }
        finally
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.German);
        }
        new IndustryViewModel().Choices.Select(c => c.Name).Should().Equal("Gas & Wasser", "Kanzlei", "Praxis");
    }
}
