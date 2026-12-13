using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Presentation;
using Mascoro.Presentation.Services;
using Mascoro.Security.Sessions;
using Mascoro.Security.Vault;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.UI.Tests;

/// <summary>
/// Phase 11: das echte Fenster ohne Bildschirm — Ersteinrichtung, Anmeldung mit echtem Konten-Vault,
/// Navigation je Rolle, Anonymisieren-Seite.
/// </summary>
public sealed class MainWindowTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-ui-tests", Guid.NewGuid().ToString("N"));
    private readonly VaultAuthenticationService _auth;

    public MainWindowTests()
    {
        _auth = new VaultAuthenticationService(new VaultLocation(Path.Combine(_dir, "vault.db")), new Argon2idParameters(3, 19 * 1024 * 1024));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private sealed class NoPipeline : IAnonymizeDocumentUseCase, IDetokenizeUseCase
    {
        public Task<AnonymizationResult> ExecuteAsync(AnonymizationRequest request, IUserSession session, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<DetokenizationResult> ExecuteAsync(string aiAnswer, Guid? documentId, IUserSession session, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class Dialogs : IFileDialogService, IClipboardService, IUiThread
    {
        public Task<string?> PickDocumentAsync(CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<bool> SaveTextAsync(string suggestedName, string content, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public string? BackupTarget { get; set; }
        public string? BackupFile { get; set; }
        public Task<string?> PickBackupTargetAsync(string suggestedName, CancellationToken cancellationToken = default) => Task.FromResult(BackupTarget);
        public Task<string?> PickBackupFileAsync(CancellationToken cancellationToken = default) => Task.FromResult(BackupFile);
        public Task<string?> OpenPackageAsync(CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task SetTextAsync(string text) => Task.CompletedTask;
        public Task SetSensitiveTextAsync(string text) => Task.CompletedTask;
        public Task<string?> GetTextAsync() => Task.FromResult<string?>(null);
        public Task ClearAsync() => Task.CompletedTask;
        public void Post(Action action) => Dispatcher.UIThread.Post(action);
    }

    private readonly Dialogs _dialogs = new();
    private object _pipeline = new NoPipeline();

    private (MainWindow Window, AppViewModel App) Show()
    {
        var dialogs = _dialogs;
        var auditLog = new Mascoro.Application.Audit.AuditLogUseCase();
        var app = new AppViewModel(_auth, (IAnonymizeDocumentUseCase)_pipeline, (IDetokenizeUseCase)_pipeline, auditLog, new Mascoro.Application.Audit.KritisReportUseCase(auditLog, TimeProvider.System),
            dialogs, dialogs, dialogs, TimeProvider.System,
            new Mascoro.Security.Recovery.VaultRecoveryEngine(new VaultLocation(Path.Combine(_dir, "vault.db"))),
            new Mascoro.Application.History.HistoryRetentionUseCase(TimeProvider.System), new Mascoro.Presentation.Theming.MemoryThemeService());
        var window = new MainWindow { DataContext = app };
        window.Show();
        Settle(window);
        return (window, app);
    }

    private static void Settle(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static T Find<T>(Window window, string name) where T : Control =>
        window.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.Name == name)
        ?? throw new InvalidOperationException($"Steuerelement '{name}' fehlt.");

    private static bool Has(Window window, string name) => window.GetVisualDescendants().OfType<Control>().Any(c => c.Name == name);

    private static IEnumerable<string> Texts(Control root) =>
        root.GetLogicalDescendants().OfType<TextBlock>().Where(t => t.IsVisible).Select(t => t.Text ?? "");

    private static async Task Click(Window window, string name)
    {
        var button = Find<Button>(window, name);
        button.IsEffectivelyEnabled.Should().BeTrue($"'{name}' muss bedienbar sein");
        if (button.Command is CommunityToolkit.Mvvm.Input.IAsyncRelayCommand command)
            await command.ExecuteAsync(null);
        else
            button.Command!.Execute(null);
        Settle(window);
    }

    private async Task<MainWindow> SignedIn(string user, string password)
    {
        await _auth.SetUpAsync(new NewAccount("admin.krause", "Admin#Passwort26"), new NewAccount("op.yilmaz", "Operator#Passwort26"));
        var (window, _) = Show();
        Find<TextBox>(window, "UserName").Text = user;
        Find<TextBox>(window, "Password").Text = password;
        await Click(window, "SignInButton");
        return window;
    }

    [AvaloniaFact]
    public void Window_title_names_the_application()
    {
        Show().Window.Title.Should().Be("Mascoro");
    }

    // ── Phase 15c: Alltagssprache, Hilfe, Übergang ─────────────────────────────────────────────────────

    private static readonly string[] ForbiddenWords = ["Restrisiko", "§", "BSIG", "schwärz", "Token", "Vault", "Platzhalter", "anonymisier", "Operator"];
    private static readonly string[] AdminOnlyWords = ["KRITIS", "Tresor"];

    /// <summary>Alles, was man auf dem Bildschirm lesen kann: Texte, Knöpfe, Überschriften, Hinweise in leeren Feldern.</summary>
    private static IEnumerable<string> VisibleTexts(Window window) =>
        window.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible).SelectMany(c => c switch
        {
            TextBlock t => [t.Text ?? "", .. t.Inlines?.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text ?? "") ?? []],
            TextBox b => [b.PlaceholderText ?? ""],
            Avalonia.Controls.Primitives.HeaderedContentControl h => [h.Header as string ?? ""],
            _ => Enumerable.Empty<string>(),
        }).Concat(window.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible)
            .Select(c => ToolTip.GetTip(c) as string ?? ""));

    private static List<string> Violations(Window window, bool admin, string page) =>
        VisibleTexts(window)
            .SelectMany(text => ForbiddenWords.Concat(admin ? [] : AdminOnlyWords)
                .Where(word => text.Contains(word, StringComparison.OrdinalIgnoreCase))
                .Select(word => $"{page}: „{word}“ in „{text}“"))
            .ToList();

    private static void ExpectHelp(Window window, string page)
    {
        var help = window.GetVisualDescendants().OfType<Control>().Where(c => c.Name == "HelpText" && c.IsEffectivelyVisible).ToList();
        help.Should().NotBeEmpty($"die Seite „{page}“ erklärt sich selbst");
        help.SelectMany(h => h.GetVisualDescendants().OfType<TextBlock>()).Should().Contain(t => !string.IsNullOrWhiteSpace(t.Text), page);
    }

    [AvaloniaTheory]
    [InlineData("admin.krause", "Admin#Passwort26", true)]
    [InlineData("op.yilmaz", "Operator#Passwort26", false)]
    public async Task Every_page_speaks_everyday_language_and_has_a_help_text(string user, string password, bool admin)
    {
        var window = await SignedIn(user, password);
        var navigation = Find<ListBox>(window, "Navigation");
        var problems = new List<string>();

        for (var page = 0; page < navigation.ItemCount; page++)
        {
            navigation.SelectedIndex = page;
            Settle(window);
            var name = Texts(navigation).ElementAt(page);
            problems.AddRange(Violations(window, admin, name));
            ExpectHelp(window, name);
            if (Has(window, "SettingsTabs"))
            {
                var tabs = Find<ListBox>(window, "SettingsTabs");
                for (var tab = 0; tab < tabs.ItemCount; tab++)
                {
                    tabs.SelectedIndex = tab;
                    Settle(window);
                    problems.AddRange(Violations(window, admin, $"{name}/{tab}"));
                }
            }
        }

        problems.Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task Sign_in_and_restore_speak_everyday_language_and_have_a_help_text()
    {
        await _auth.SetUpAsync(new NewAccount("admin.krause", "Admin#Passwort26"), new NewAccount("op.yilmaz", "Operator#Passwort26"));
        var (window, _) = Show();

        Violations(window, admin: false, "Anmelden").Should().BeEmpty();
        ExpectHelp(window, "Anmelden");
    }

    [AvaloniaFact]
    public async Task Page_change_fades()
    {
        var window = await SignedIn("op.yilmaz", "Operator#Passwort26");

        var host = Find<TransitioningContentControl>(window, "PageHost");
        var fade = host.PageTransition.Should().BeOfType<Avalonia.Animation.CrossFade>().Subject;
        fade.Duration.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(150)).And.BeLessThanOrEqualTo(TimeSpan.FromMilliseconds(250));
    }

    [AvaloniaFact]
    public async Task First_start_sets_up_the_vault_and_continues_to_sign_in()
    {
        var (window, _) = Show();
        await Click(window, "OnboardingNext");
        await Click(window, "OnboardingNext");
        // Phase 15e: Schritt „Branche“ — die Wahl landet signiert im Vault.
        Find<Control>(window, "HelpText").IsVisible.Should().BeTrue();
        var kanzlei = Find<ItemsControl>(window, "IndustryChoices").GetVisualDescendants().OfType<CheckBox>()
            .Single(c => c.DataContext is Mascoro.Presentation.IndustryChoice { Id: "kanzlei" });
        kanzlei.IsChecked = true;
        await Click(window, "OnboardingNext");
        Find<TextBox>(window, "AdminPassword").PasswordChar.Should().NotBe(default(char), "Passwörter werden nie im Klartext angezeigt");

        Find<TextBox>(window, "AdminName").Text = "admin.krause";
        Find<TextBox>(window, "AdminPassword").Text = "Admin#Passwort26";
        Find<TextBox>(window, "AdminPasswordRepeat").Text = "Admin#Passwort26";
        Find<TextBox>(window, "OperatorName").Text = "op.yilmaz";
        Find<TextBox>(window, "OperatorPassword").Text = "Operator#Passwort26";
        Find<TextBox>(window, "OperatorPasswordRepeat").Text = "Operator#Passwort26";
        await Click(window, "SetUpButton");

        _auth.IsSetUp.Should().BeTrue();
        Has(window, "SignInButton").Should().BeTrue();
        Texts(window).Should().Contain(t => t.Contains("eingerichtet"));
        using var admin = await _auth.SignInAsync("admin.krause", "Admin#Passwort26");
        (await admin.DetectionSettings.LoadAsync()).EnabledPackages.Should().Equal("kanzlei");
    }

    [AvaloniaFact]
    public async Task Onboarding_dots_show_progress()
    {
        var (window, _) = Show();
        Find<Control>(window, "WelcomeLogo").IsVisible.Should().BeTrue();

        await Click(window, "OnboardingNext");

        var dots = Find<ItemsControl>(window, "OnboardingDots").GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>().ToList();
        dots.Should().HaveCount(4);
        dots.Select(d => d.Classes.Contains("current")).Should().Equal(false, true, false, false);
        Find<ListBox>(window, "StyleChoices").ItemCount.Should().Be(4, "im Schritt Aussehen stehen die Stile zur Wahl");
        Find<Button>(window, "OnboardingBack").IsVisible.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Wrong_password_shows_the_message()
    {
        var window = await SignedIn("op.yilmaz", "falsch#Passwort");

        Texts(window).Should().Contain("Benutzername oder Passwort falsch.");
        Find<TextBox>(window, "Password").Text.Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task Operator_sees_four_sections_and_starts_on_protect()
    {
        var window = await SignedIn("op.yilmaz", "Operator#Passwort26");

        var navigation = Find<ListBox>(window, "Navigation");
        navigation.ItemCount.Should().Be(4);
        Texts(navigation).Should().Equal("Schützen", "Zurückholen", "Verlauf", "Einstellungen");
        Has(window, "ChooseFileButton").Should().BeTrue();
        Texts(window).Should().Contain("op.yilmaz · Bearbeiter");
    }

    [AvaloniaFact]
    public async Task Sidebar_shows_logo_and_window_has_icon()
    {
        var window = await SignedIn("op.yilmaz", "Operator#Passwort26");

        Find<Control>(window, "Logo").IsVisible.Should().BeTrue();
        window.Icon.Should().NotBeNull("das Fenster trägt das Mascoro-Symbol");
    }

    [AvaloniaFact]
    public async Task Operator_finds_appearance_account_and_protocol_in_settings()
    {
        var window = await SignedIn("op.yilmaz", "Operator#Passwort26");

        Find<ListBox>(window, "Navigation").SelectedIndex = 3;
        Settle(window);

        Texts(Find<ListBox>(window, "SettingsTabs")).Should().Equal("Aussehen", "Mein Konto", "Mein Protokoll", "Gelernte Begriffe", "Branchenpakete", "Eigene Begriffe", "Über Mascoro");
        Find<ListBox>(window, "StyleChoices").ItemCount.Should().Be(4);
    }

    [AvaloniaFact]
    public async Task Admin_sees_history_audit_and_accounts()
    {
        var window = await SignedIn("admin.krause", "Admin#Passwort26");

        Texts(Find<ListBox>(window, "Navigation")).Should().Equal("Verlauf", "Einstellungen", "Konten", "Protokoll", "Sicherung");
        Has(window, "ChooseFileButton").Should().BeFalse();
        Has(window, "HistoryList").Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Choosing_a_section_switches_the_page()
    {
        var window = await SignedIn("op.yilmaz", "Operator#Passwort26");

        Find<ListBox>(window, "Navigation").SelectedIndex = 1;
        Settle(window);

        Has(window, "AiAnswer").Should().BeTrue();
        // Die alte Seite blendet 200 ms lang aus (echte Zeit) — entscheidend ist, was die Seitenfläche jetzt zeigt.
        Find<TransitioningContentControl>(window, "PageHost").Content.Should().BeOfType<RetrieveViewModel>();
    }

    [AvaloniaFact]
    public async Task Highest_level_shows_its_limit_and_the_warning()
    {
        var window = await SignedIn("op.yilmaz", "Operator#Passwort26");
        Find<Expander>(window, "MoreOptions").IsExpanded.Should().BeFalse("die Stufe ist unter „Weitere Optionen“ eingeklappt");
        Find<Expander>(window, "MoreOptions").IsExpanded = true;
        Settle(window);
        Find<Control>(window, "HighestWarning").IsVisible.Should().BeFalse();

        Find<ComboBox>(window, "ModeSelector").SelectedIndex = 2;
        Settle(window);

        Find<TextBlock>(window, "ModeSummary").Text.Should().Be("Für besonders schützenswerte Unterlagen: höchstens 1 % Chance, die Person zu erraten.");
        Find<Control>(window, "HighestWarning").IsVisible.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Protect_page_shows_drop_zone_and_hint()
    {
        var window = await SignedIn("op.yilmaz", "Operator#Passwort26");

        var zone = Find<Border>(window, "DropZone");
        zone.IsVisible.Should().BeTrue();
        Avalonia.Input.DragDrop.GetAllowDrop(zone).Should().BeTrue("Dateien lassen sich hineinziehen");
        Find<TextBlock>(window, "LocalHint").Text.Should().Be("Die Datei verlässt deinen Computer nicht.");
        Has(window, "PasteTextButton").Should().BeTrue();
        Find<Control>(window, "HelpText").IsVisible.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Admin_audit_page_shows_the_real_log_and_the_report_panel()
    {
        var window = await SignedIn("admin.krause", "Admin#Passwort26");

        Find<ListBox>(window, "Navigation").SelectedIndex = 3;
        Settle(window);
        await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)Find<Button>(window, "LoadAuditButton").Command!).ExecuteAsync(null);
        Settle(window);

        Find<TextBlock>(window, "ChainStatus").Text.Should().StartWith("Audit-Kette intakt");
        Texts(Find<ListBox>(window, "AuditList")).Should().Contain(["Anmeldung", "Einstellung geändert"]);
        Find<Control>(window, "ReportPanel").IsVisible.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Operator_sees_and_deletes_learned_terms_in_settings()
    {
        // Phase 15d: was Mascoro sich gemerkt hat, steht nur hier — mit Hilfetext und Löschen.
        await _auth.SetUpAsync(new NewAccount("admin.krause", "Admin#Passwort26"), new NewAccount("op.yilmaz", "Operator#Passwort26"));
        using (var op = await _auth.SignInAsync("op.yilmaz", "Operator#Passwort26"))
            await op.LearnedTerms.AddAsync(["Hellweg"], Mascoro.Core.Domain.EntityType.Unknown);
        var (window, _) = Show();
        Find<TextBox>(window, "UserName").Text = "op.yilmaz";
        Find<TextBox>(window, "Password").Text = "Operator#Passwort26";
        await Click(window, "SignInButton");

        Find<ListBox>(window, "Navigation").SelectedIndex = 3;
        Settle(window);
        Find<ListBox>(window, "SettingsTabs").SelectedIndex = 3;
        Settle(window);
        var list = Find<ListBox>(window, "LearnedTermsList");
        await ((Mascoro.Presentation.LearnedTermsViewModel)list.DataContext!).LoadCommand.ExecuteAsync(null);
        Settle(window);

        Texts(list).Should().Contain("Hellweg");
        Find<Control>(window, "LearnedHelpText").IsVisible.Should().BeTrue();
        list.SelectedIndex = 0;
        Settle(window);
        await Click(window, "DeleteLearnedButton");
        Settle(window);

        Texts(list).Should().NotContain("Hellweg");
        Find<Control>(window, "LearnedEmpty").IsVisible.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Admin_switches_a_package_and_adds_an_own_term_with_live_test()
    {
        // Phase 15e: echte Seiten, echter Vault.
        var window = await SignedIn("admin.krause", "Admin#Passwort26");
        Find<ListBox>(window, "Navigation").SelectedIndex = 1;
        Settle(window);
        Find<ListBox>(window, "SettingsTabs").SelectedIndex = 1;
        Settle(window);
        var packages = Find<ItemsControl>(window, "PackagesList");
        var page = (Mascoro.Presentation.PackagesViewModel)packages.DataContext!;
        await page.LoadCommand.ExecuteAsync(null);
        Settle(window);
        Texts(packages).Should().Contain(["Gas & Wasser", "Kanzlei", "Praxis"]);
        Find<Control>(window, "PackagesHelpText").IsVisible.Should().BeTrue();
        Find<Control>(window, "ImportPackageButton").IsVisible.Should().BeTrue();
        await page.ToggleCommand.ExecuteAsync(page.Packages.Single(p => p.Id == "kanzlei"));
        Settle(window);
        page.Packages.Single(p => p.Id == "kanzlei").IsEnabled.Should().BeTrue();

        Find<ListBox>(window, "SettingsTabs").SelectedIndex = 2;
        Settle(window);
        Find<TextBox>(window, "OwnTermLabel").Text = "Projekt";
        Find<TextBox>(window, "OwnTermWords").Text = "Sonnenhof";
        Find<TextBox>(window, "OwnTermTestLine").Text = "Projekt Sonnenhof startet.";
        Settle(window);
        Find<TextBlock>(window, "OwnTermTestResult").Text.Should().Be("Treffer: Sonnenhof");
        await Click(window, "AddOwnTermButton");
        Settle(window);
        Texts(Find<ListBox>(window, "OwnTermsList")).Should().Contain("Projekt");
    }

    [AvaloniaFact]
    public async Task Operator_protocol_shows_only_own_entries_and_no_report()
    {
        await _auth.SetUpAsync(new NewAccount("admin.krause", "Admin#Passwort26"), new NewAccount("op.yilmaz", "Operator#Passwort26"));
        (await _auth.SignInAsync("admin.krause", "Admin#Passwort26")).Dispose();
        var (window, _) = Show();
        Find<TextBox>(window, "UserName").Text = "op.yilmaz";
        Find<TextBox>(window, "Password").Text = "Operator#Passwort26";
        await Click(window, "SignInButton");

        Find<ListBox>(window, "Navigation").SelectedIndex = 3;
        Settle(window);
        Find<ListBox>(window, "SettingsTabs").SelectedIndex = 2;
        Settle(window);
        await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)Find<Button>(window, "LoadAuditButton").Command!).ExecuteAsync(null);
        Settle(window);

        var list = Texts(Find<ListBox>(window, "AuditList")).ToList();
        list.Should().Contain("op.yilmaz").And.NotContain("admin.krause");
        Find<Control>(window, "ReportPanel").IsVisible.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Signing_out_returns_to_the_sign_in()
    {
        var window = await SignedIn("op.yilmaz", "Operator#Passwort26");

        await Click(window, "SignOutButton");

        Has(window, "SignInButton").Should().BeTrue();
        Has(window, "Navigation").Should().BeFalse();
    }
    // ── Phase 13: Sicherung & Notfall, echt bis in die Datei ───────────────────────────────────────────

    [AvaloniaFact]
    public async Task Admin_creates_a_backup_and_two_people_restore_it_from_the_sign_in()
    {
        var backup = Path.Combine(_dir, "stick", "mascoro.mascoro-backup");
        Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
        _dialogs.BackupTarget = backup;
        var window = await SignedIn("admin.krause", "Admin#Passwort26");
        Find<ListBox>(window, "Navigation").SelectedIndex = 4;
        Settle(window);

        Find<TextBox>(window, "BackupPassword").Text = "Admin#Passwort26";
        await Click(window, "BackupButton");

        File.Exists(backup).Should().BeTrue();
        Find<SelectableTextBlock>(window, "BackupMessage").Text.Should().Contain("Prüfsumme");
        Find<Control>(window, "KeyParts").IsVisible.Should().BeFalse();

        await Click(window, "SignOutButton");
        await Click(window, "OpenRestoreButton");
        _dialogs.BackupFile = backup;
        await Click(window, "PickBackupButton");
        Find<TextBox>(window, "RestoreAdminName").Text = "admin.krause";
        Find<TextBox>(window, "RestoreAdminPassword").Text = "Admin#Passwort26";
        Find<TextBox>(window, "RestoreOperatorName").Text = "op.yilmaz";
        Find<TextBox>(window, "RestoreOperatorPassword").Text = "Operator#Passwort26";
        Find<CheckBox>(window, "RestoreConfirmed").IsChecked = true;
        Settle(window);
        await Click(window, "RestoreButton");

        Has(window, "SignInButton").Should().BeTrue();
        Texts(window).Should().Contain(t => t.Contains("wiederhergestellt"));
    }

    // ── Bildschirmfotos (Phase 15c) ────────────────────────────────────────────────────────────────────

    /// <summary>Beispieldaten für die Bildschirmfotos (erfundene Namen, kein echter Vorgang) — je Sprache (Phase 16).</summary>
    private sealed record SampleTexts(string Released, string Answer, string AnswerChanged, Dictionary<string, string> Originals,
        string OwnLabel, string OwnTestLine, GeneralizationCandidate[] Generalizable);

    private static readonly SampleTexts GermanSample = new(
        "Prüfbericht vom 12. März: [Person 1 · K7Q2] hat an der Station [Station 1 · K7Q2] einen Druckabfall festgestellt. Der Elektriker aus Visselhövede bestätigt das. Rückfragen bitte an [E-Mail 1 · K7Q2].",
        "Kurz gesagt: [Person 1 · K7Q2] sollte die Station [Station 1 · K7Q2] diese Woche erneut prüfen lassen.",
        "Kurz gesagt: [person 1 · k7q2] sollte die Station [Station 1 · K7Q2] diese Woche erneut prüfen lassen.",
        new() { ["[Person 1 · K7Q2]"] = "Petra Wennekamp", ["[Station 1 · K7Q2]"] = "GDRM Nordtor", ["[E-Mail 1 · K7Q2]"] = "p.wennekamp@stadtwerke-test.de" },
        "Auftrag", "Bitte Auftrag AU-12345 bis Freitag abschließen.",
        [new("Visselhövede", "Kleinstadt in Niedersachsen", Mascoro.Core.Domain.EntityType.Place),
         new("Elektriker", "Handwerksberuf", Mascoro.Core.Domain.EntityType.Occupation)]);

    private static readonly SampleTexts EnglishSample = new(
        "Inspection report of 12 March: [Person 1 · K7Q2] found a pressure drop at station [Station 1 · K7Q2]. The electrician from Visselhövede confirms this. Please send questions to [Email 1 · K7Q2].",
        "In short: [Person 1 · K7Q2] should have station [Station 1 · K7Q2] checked again this week.",
        "In short: [person 1 · k7q2] should have station [Station 1 · K7Q2] checked again this week.",
        new() { ["[Person 1 · K7Q2]"] = "Petra Wennekamp", ["[Station 1 · K7Q2]"] = "GDRM Nordtor", ["[Email 1 · K7Q2]"] = "p.wennekamp@utility-test.example" },
        "Order", "Please finish order AU-12345 by Friday.",
        [new("Visselhövede", "Small town in Lower Saxony", Mascoro.Core.Domain.EntityType.Place),
         new("electrician", "Skilled trade", Mascoro.Core.Domain.EntityType.Occupation)]);

    private static SampleTexts Sample => Localization.Current.TwoLetterISOLanguageName == "en" ? EnglishSample : GermanSample;

    private sealed class SamplePipeline : IAnonymizeDocumentUseCase, IDetokenizeUseCase
    {
        public Task<AnonymizationResult> ExecuteAsync(AnonymizationRequest request, IUserSession session, CancellationToken cancellationToken = default) =>
            Task.FromResult<AnonymizationResult>(new AnonymizationReleased(Guid.NewGuid(), new Mascoro.Core.Domain.RiskScore(0.03, []), Sample.Released, 3)
            {
                Originals = Sample.Originals,
                Generalizable = request.Generalize.Count == 0 ? Sample.Generalizable : [],
            });

        public Task<DetokenizationResult> ExecuteAsync(string aiAnswer, Guid? documentId, IUserSession session, CancellationToken cancellationToken = default)
        {
            var answer = Sample.Answer;
            var text = Sample.Originals.Aggregate(answer, (t, pair) => t.Replace(pair.Key, pair.Value, StringComparison.Ordinal));
            return Task.FromResult(new DetokenizationResult(Guid.NewGuid(), text, 2, Repaired: 1) { Answer = answer, Originals = Sample.Originals });
        }
    }

    private static readonly (string Name, string English, Mascoro.Presentation.Theming.Palette Palette, Avalonia.Styling.ThemeVariant Variant)[] Styles =
    [
        ("hell", "light", Mascoro.Presentation.Theming.Palettes.Light, Avalonia.Styling.ThemeVariant.Light),
        ("dunkel", "dark", Mascoro.Presentation.Theming.Palettes.Dark, Avalonia.Styling.ThemeVariant.Dark),
        ("warm", "warm", Mascoro.Presentation.Theming.Palettes.Warm, Mascoro.UI.Theming.ThemeService.WarmVariant),
    ];

    /// <summary>Seiten der Handbuch-Bilder: deutscher und englischer Dateiname (Phase 16).</summary>
    private static readonly Dictionary<string, string> EnglishPageNames = new()
    {
        ["01-willkommen"] = "01-welcome", ["02-aussehen"] = "02-appearance", ["03-branche"] = "03-industry", ["04-anmelden"] = "04-sign-in",
        ["05-schuetzen"] = "05-protect", ["06-pruefen"] = "06-check", ["07-teilen"] = "07-share", ["08-zurueckholen"] = "08-get-back",
        ["09-verlauf"] = "09-history", ["10-einstellungen"] = "10-settings", ["11-gelernte-begriffe"] = "11-learned-terms",
        ["12-branchenpakete"] = "12-industry-packages", ["13-eigene-begriffe"] = "13-own-terms", ["14-ueber-mascoro"] = "14-about",
        ["15-konten"] = "15-accounts", ["16-protokoll"] = "16-activity-log", ["17-sicherung"] = "17-backup",
    };

    /// <summary>
    /// Rendert jede Seite in allen drei Stilen und beiden Sprachen. Mit <c>MASCORO_WRITE_SCREENSHOTS=1</c> landen die Bilder in
    /// <c>docs/handbuch/bilder/</c> (Deutsch) und <c>docs/handbook/images/</c> (Englisch); sonst wird nur geprüft, dass jede Seite ein Bild ergibt.
    /// </summary>
    [AvaloniaFact]
    public async Task Every_page_renders_in_every_style()
    {
        var write = Environment.GetEnvironmentVariable("MASCORO_WRITE_SCREENSHOTS") == "1";
        _pipeline = new SamplePipeline();
        var app = Avalonia.Application.Current!;
        var shots = 0;
        try
        {
            foreach (var english in new[] { false, true })
            {
                Localization.Apply(english ? Mascoro.Application.Settings.AppLanguages.English : Mascoro.Application.Settings.AppLanguages.German);
                // Phase 15g/16: Bilder der Handbücher — immer aus der echten Oberfläche, darum nach Änderungen einfach neu erzeugen.
                var folder = english
                    ? Path.Combine(ThemeServiceTests.RepositoryRoot(), "docs", "handbook", "images")
                    : Path.Combine(ThemeServiceTests.RepositoryRoot(), "docs", "handbuch", "bilder");
                if (write)
                    Directory.CreateDirectory(folder);

                foreach (var (style, englishStyle, palette, variant) in Styles)
                {
                    app.RequestedThemeVariant = variant;
                    Mascoro.UI.Theming.ThemeService.Write(app, palette);

                    async Task Shoot(Window window, string page)
                    {
                        Settle(window);
                        await Task.Delay(260); // Überblenden (200 ms) abwarten
                        Settle(window);
                        var frame = window.CaptureRenderedFrame();
                        frame.Should().NotBeNull(page);
                        frame!.PixelSize.Width.Should().BeGreaterThan(0);
                        var name = english ? $"{EnglishPageNames[page]}-{englishStyle}.png" : $"{page}-{style}.png";
                        if (write)
                            frame.Save(Path.Combine(folder, name), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
                        shots++;
                    }

                    // Ersteinrichtung (eigener Vault-Ordner, weil noch nichts eingerichtet ist)
                    using (var fresh = new MainWindowTests())
                    {
                        var (welcome, _) = fresh.Show();
                        await Shoot(welcome, "01-willkommen");
                        await Click(welcome, "OnboardingNext");
                        await Shoot(welcome, "02-aussehen");
                        await Click(welcome, "OnboardingNext");
                        await Shoot(welcome, "03-branche");
                        welcome.Close();
                    }

                    if (!_auth.IsSetUp)
                    {
                        await _auth.SetUpAsync(new NewAccount("admin.krause", "Admin#Passwort26"), new NewAccount("op.yilmaz", "Operator#Passwort26"), ["gas-wasser"]);
                        using var op = await _auth.SignInAsync("op.yilmaz", "Operator#Passwort26");
                        await op.LearnedTerms.AddAsync(["Hellweg", "Sonnenhof"], Mascoro.Core.Domain.EntityType.Unknown);
                    }
                    var (window, _) = Show();
                    await Shoot(window, "04-anmelden");
                    Find<TextBox>(window, "UserName").Text = "op.yilmaz";
                    Find<TextBox>(window, "Password").Text = "Operator#Passwort26";
                    await Click(window, "SignInButton");
                    await Shoot(window, "05-schuetzen");
                    var protect = (ProtectViewModel)Find<TransitioningContentControl>(window, "PageHost").Content!;
                    await protect.DropFileAsync(english ? "/example/inspection-report.docx" : "/beispiel/pruefbericht.docx");
                    Find<Border>(window, "GeneralizeCard").IsEffectivelyVisible.Should().BeTrue("Modus Normal schlägt Vergröbern vor");
                    Violations(window, admin: false, "06-pruefen").Should().BeEmpty();
                    await Shoot(window, "06-pruefen");
                    protect.ShareCommand.Execute(null);
                    await Shoot(window, "07-teilen");

                    var navigation = Find<ListBox>(window, "Navigation");
                    navigation.SelectedIndex = 1;
                    Settle(window);
                    var retrieve = (RetrieveViewModel)Find<TransitioningContentControl>(window, "PageHost").Content!;
                    retrieve.AiAnswer = Sample.AnswerChanged;
                    await retrieve.RunCommand.ExecuteAsync(null);
                    await Shoot(window, "08-zurueckholen");
                    navigation.SelectedIndex = 2;
                    await Shoot(window, "09-verlauf");
                    navigation.SelectedIndex = 3;
                    await Shoot(window, "10-einstellungen");
                    var tabs = Find<ListBox>(window, "SettingsTabs");
                    tabs.SelectedIndex = 3;
                    Settle(window);
                    await ((Mascoro.Presentation.LearnedTermsViewModel)Find<ListBox>(window, "LearnedTermsList").DataContext!).LoadCommand.ExecuteAsync(null);
                    await Shoot(window, "11-gelernte-begriffe");
                    tabs.SelectedIndex = 4;
                    Settle(window);
                    await ((Mascoro.Presentation.PackagesViewModel)Find<ItemsControl>(window, "PackagesList").DataContext!).LoadCommand.ExecuteAsync(null);
                    await Shoot(window, "12-branchenpakete");
                    tabs.SelectedIndex = 5;
                    Settle(window);
                    var ownTerms = (Mascoro.Presentation.OwnTermsViewModel)Find<ListBox>(window, "OwnTermsList").DataContext!;
                    await ownTerms.LoadCommand.ExecuteAsync(null);
                    ownTerms.NewLabel = Sample.OwnLabel;
                    ownTerms.Kind = Mascoro.Presentation.OwnTermKind.Builder;
                    ownTerms.BuilderPrefix = "AU-";
                    ownTerms.BuilderDigits = 5;
                    ownTerms.TestLine = Sample.OwnTestLine;
                    await Shoot(window, "13-eigene-begriffe");
                    tabs.SelectedIndex = 6;
                    await Shoot(window, "14-ueber-mascoro");
                    await Click(window, "SignOutButton");

                    Find<TextBox>(window, "UserName").Text = "admin.krause";
                    Find<TextBox>(window, "Password").Text = "Admin#Passwort26";
                    await Click(window, "SignInButton");
                    navigation = Find<ListBox>(window, "Navigation");
                    navigation.SelectedIndex = 2;
                    await Shoot(window, "15-konten");
                    navigation.SelectedIndex = 3;
                    await Shoot(window, "16-protokoll");
                    navigation.SelectedIndex = 4;
                    await Shoot(window, "17-sicherung");
                    window.Close();
                }
            }
        }
        finally
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.German);
            app.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
            Mascoro.UI.Theming.ThemeService.Write(app, Mascoro.Presentation.Theming.Palettes.Light);
        }

        shots.Should().Be(102);
    }

    // ── Phase 16: Sprache ──────────────────────────────────────────────────────────────────────────────

    private static void Choose(Window window, string comboName, Mascoro.Application.Settings.AppLanguage language)
    {
        var combo = Find<ComboBox>(window, comboName);
        combo.SelectedItem = combo.Items.OfType<LanguageChoice>().Single(c => c.Language == language);
        Settle(window);
    }

    [AvaloniaFact]
    public void Language_can_be_chosen_on_the_welcome_page_and_everything_switches_at_once()
    {
        try
        {
            var (window, _) = Show();
            VisibleTexts(window).Should().Contain("Willkommen bei Mascoro");

            Choose(window, "WelcomeLanguage", Mascoro.Application.Settings.AppLanguage.English);

            VisibleTexts(window).Should().Contain("Welcome to Mascoro").And.Contain("Next").And.NotContain("Willkommen bei Mascoro");
            Find<ComboBox>(window, "WelcomeLanguage").SelectedItem.Should().BeOfType<LanguageChoice>()
                .Which.Language.Should().Be(Mascoro.Application.Settings.AppLanguage.English);
        }
        finally
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.German);
        }
    }

    [AvaloniaFact]
    public async Task Language_can_be_changed_in_the_settings_without_signing_out()
    {
        try
        {
            var window = await SignedIn("op.yilmaz", "Operator#Passwort26");
            Find<ListBox>(window, "Navigation").SelectedItem = Find<ListBox>(window, "Navigation").Items.OfType<NavigationItem>().Single(i => i.Section == AppSection.Settings);
            Settle(window);

            Choose(window, "LanguageChoices", Mascoro.Application.Settings.AppLanguage.English);

            VisibleTexts(window).Should().Contain("Protect").And.Contain("Get back").And.Contain("Appearance").And.NotContain("Schützen");
            Has(window, "SignInButton").Should().BeFalse("die Anmeldung bleibt bestehen");
        }
        finally
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.German);
        }
    }

    private static readonly System.Text.RegularExpressions.Regex GermanMarks = new(
        @"[äöüÄÖÜß]|(der|die|das|und|nicht|bitte|oder|mit|für|ist|eine?|dein|deine|Datei|Konto|Passwort|Sicherung|Verlauf|Schützen|Rolle|Grund|abgemeldet|Bearbeiter)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static readonly string[] ForbiddenEnglish = ["residual risk", "§", "BSIG", "redact", "token", "vault", "placeholder", "anonymi", "operator"];

    private static List<string> GermanLeftovers(Window window, string page) =>
        VisibleTexts(window).Where(t => GermanMarks.IsMatch(t) || ForbiddenEnglish.Any(w => t.Contains(w, StringComparison.OrdinalIgnoreCase)))
            .Select(t => $"{page}: „{t}“").ToList();

    [AvaloniaTheory]
    [InlineData("admin.krause", "Admin#Passwort26")]
    [InlineData("op.yilmaz", "Operator#Passwort26")]
    public async Task In_english_every_page_is_english(string user, string password)
    {
        try
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.English);
            var window = await SignedIn(user, password);
            var navigation = Find<ListBox>(window, "Navigation");
            var problems = new List<string>();
            for (var page = 0; page < navigation.ItemCount; page++)
            {
                navigation.SelectedIndex = page;
                Settle(window);
                var name = Texts(navigation).ElementAt(page);
                problems.AddRange(GermanLeftovers(window, name));
                if (Has(window, "SettingsTabs"))
                {
                    var tabs = Find<ListBox>(window, "SettingsTabs");
                    for (var tab = 0; tab < tabs.ItemCount; tab++)
                    {
                        tabs.SelectedIndex = tab;
                        Settle(window);
                        problems.AddRange(GermanLeftovers(window, $"{name}/{tab}"));
                    }
                }
            }

            problems.Should().BeEmpty();
        }
        finally
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.German);
        }
    }

    [AvaloniaFact]
    public void In_english_the_first_start_is_english()
    {
        try
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.English);
            var (window, app) = Show();
            var onboarding = (OnboardingViewModel)app.Current;
            var problems = new List<string>();
            for (var step = 0; step < onboarding.Steps.Count; step++)
            {
                onboarding.CurrentIndex = step;
                Settle(window);
                problems.AddRange(GermanLeftovers(window, onboarding.Steps[step].ToString()));
            }

            problems.Should().BeEmpty();
        }
        finally
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.German);
        }
    }
}
