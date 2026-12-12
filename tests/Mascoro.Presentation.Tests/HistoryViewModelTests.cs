using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using FluentAssertions;

namespace Mascoro.Presentation.Tests;

/// <summary>Verlauf: freigegebene, anonymisierte Texte — für jede Rolle.</summary>
public sealed class HistoryViewModelTests
{
    private readonly FakeSession _session = new(new CurrentUser("leser.berg", UserRole.Viewer), new FakeAuth());
    private readonly FakeDialogs _dialogs = new();

    [Fact]
    public async Task Shows_the_released_documents_and_their_text()
    {
        _session.AddHistory("Prüfbericht [Person 1 · K7Q2] Station", ProcessingMode.CriticalInfrastructure);
        var vm = new HistoryViewModel(_session, _dialogs);

        await vm.LoadCommand.ExecuteAsync(null);
        vm.Entries.Should().ContainSingle().Which.Summary.Should().EndWith("· Höchste Sicherheit · 2 Markierungen");
        vm.SelectedEntry = vm.Entries[0];
        await vm.ShowTextCommand.ExecuteAsync(null);

        vm.SelectedText.Should().Be("Prüfbericht [Person 1 · K7Q2] Station");
        await vm.CopyCommand.ExecuteAsync(null);
        _dialogs.Clipboard.Should().Be("Prüfbericht [Person 1 · K7Q2] Station");
    }

    [Fact]
    public async Task Empty_history_says_so()
    {
        var vm = new HistoryViewModel(_session, _dialogs);

        await vm.LoadCommand.ExecuteAsync(null);

        vm.IsEmpty.Should().BeTrue();
        vm.CopyCommand.CanExecute(null).Should().BeFalse();
    }
}
