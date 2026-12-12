using System.ComponentModel;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using FluentAssertions;

namespace Mascoro.Presentation.Tests;

/// <summary>Arbeitsbereich: jede Rolle sieht nur, was sie darf (Phase 11).</summary>
public sealed class ShellViewModelTests
{
    private readonly FakeAuth _auth = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeAuditLog _audit = new();

    private ShellViewModel Shell(UserRole role) =>
        new(new FakeSession(new CurrentUser("jemand", role), _auth),
            new WorkspaceServices(_auth, new FakeAnonymize(), new FakeDetokenize(), _audit, _audit, _dialogs, _dialogs, TimeProvider.System, new ImmediateUiThread(),
                new FakeRecovery(), new Mascoro.Application.History.HistoryRetentionUseCase(TimeProvider.System), _theme), () => Task.CompletedTask);

    private readonly FakeTheme _theme = new();

    [Theory]
    [InlineData(UserRole.Operator, new[] { AppSection.Protect, AppSection.Retrieve, AppSection.History, AppSection.Settings })]
    [InlineData(UserRole.Admin, new[] { AppSection.History, AppSection.Settings, AppSection.Accounts, AppSection.Audit, AppSection.Backup })]
    [InlineData(UserRole.Viewer, new[] { AppSection.History, AppSection.Settings })]
    public void Each_role_sees_only_its_sections(UserRole role, AppSection[] expected)
    {
        Shell(role).NavigationItems.Select(i => i.Section).Should().Equal(expected);
    }

    [Fact]
    public void Operator_sees_protect_retrieve_history_settings() =>
        Shell(UserRole.Operator).NavigationItems.Select(i => i.Title).Should().Equal("Schützen", "Zurückholen", "Verlauf", "Einstellungen");

    [Fact]
    public void Admin_sees_history_settings_accounts_audit_backup() =>
        Shell(UserRole.Admin).NavigationItems.Select(i => i.Title).Should().Equal("Verlauf", "Einstellungen", "Konten", "Protokoll", "Sicherung");

    [Fact]
    public void Admin_never_gets_protect_or_retrieve() =>
        Shell(UserRole.Admin).NavigationItems.Select(i => i.Section).Should().NotContain([AppSection.Protect, AppSection.Retrieve]);

    [Theory]
    [InlineData(UserRole.Operator, "jemand · Bearbeiter")]
    [InlineData(UserRole.Admin, "jemand · Admin")]
    [InlineData(UserRole.Viewer, "jemand · Nur lesen")]
    public void User_summary_says_bearbeiter_not_operator(UserRole role, string expected) =>
        Shell(role).UserSummary.Should().Be(expected);

    [Fact]
    public void Settings_section_opens_the_settings_page() =>
        Open(Shell(UserRole.Viewer), AppSection.Settings).Should().BeOfType<SettingsViewModel>();

    private static object Open(ShellViewModel shell, AppSection section)
    {
        shell.SelectedItem = shell.NavigationItems.Single(i => i.Section == section);
        return shell.CurrentPage;
    }

    [Fact]
    public void Audit_section_opens_the_audit_page_and_loads_it()
    {
        var shell = Shell(UserRole.Admin);

        shell.SelectedItem = shell.NavigationItems.Single(i => i.Section == AppSection.Audit);

        shell.CurrentPage.Should().BeOfType<AuditViewModel>();
        _audit.Loads.Should().ContainSingle();
    }

    [Theory]
    [InlineData(UserRole.Operator, typeof(ProtectViewModel))]
    [InlineData(UserRole.Viewer, typeof(HistoryViewModel))]
    public void Starts_on_the_first_section(UserRole role, Type page)
    {
        Shell(role).CurrentPage.Should().BeOfType(page);
    }

    [Fact]
    public void Selecting_a_section_shows_its_page_and_keeps_its_state()
    {
        var shell = Shell(UserRole.Operator);
        var changed = new List<string>();
        ((INotifyPropertyChanged)shell).PropertyChanged += (_, e) => changed.Add(e.PropertyName!);
        var anonymize = shell.CurrentPage;

        shell.SelectedItem = shell.NavigationItems.Single(i => i.Section == AppSection.Retrieve);
        shell.CurrentPage.Should().BeOfType<RetrieveViewModel>();
        shell.SelectedItem = shell.NavigationItems[0];

        shell.CurrentPage.Should().BeSameAs(anonymize, "eine halb fertige Eingabe geht beim Wechseln nicht verloren");
        changed.Should().Contain([nameof(ShellViewModel.SelectedItem), nameof(ShellViewModel.CurrentPage)]);
    }

    [Fact]
    public void Clearing_the_selection_keeps_the_current_section()
    {
        var shell = Shell(UserRole.Operator);
        var history = shell.NavigationItems.Single(i => i.Section == AppSection.History);
        shell.SelectedItem = history;

        shell.SelectedItem = null!;

        shell.SelectedItem.Should().BeSameAs(history);
    }

    [Fact]
    public void Title_names_the_app()
    {
        Shell(UserRole.Viewer).Title.Should().Be("Mascoro");
    }
}
