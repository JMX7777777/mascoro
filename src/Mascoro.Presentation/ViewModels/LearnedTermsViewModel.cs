using System.Collections.ObjectModel;
using Mascoro.Application.Learning;
using Mascoro.Application.Sessions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mascoro.Presentation;

/// <summary>Eine Zeile der Liste „Gelernte Begriffe“.</summary>
public sealed record LearnedTermRow(Guid Id, string Value, string Learned, string LastSeen);

/// <summary>
/// Einstellungen → Gelernte Begriffe (Phase 15d, nur Bearbeiter): was Mascoro sich gemerkt hat, mit Datum; einzeln löschbar.
/// Die Werte stehen nur hier auf dem Bildschirm, nie im Protokoll.
/// </summary>
public sealed partial class LearnedTermsViewModel(IUserSession session, ILearnedTermsUseCase useCase) : ObservableObject, ILoadablePage
{
    public ObservableCollection<LearnedTermRow> Terms { get; } = [];

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(DeleteCommand))] private LearnedTermRow? _selected;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string? _message;
    [ObservableProperty] private string? _error;

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        await RunAsync(ReloadAsync);
    }

    private bool CanDelete() => Selected is not null;

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private async Task DeleteAsync()
    {
        var id = Selected!.Id;
        Message = null;
        Error = null;
        await RunAsync(async () =>
        {
            await useCase.RemoveAsync(session, id);
            Message = UiText.Learned_Deleted;
            await ReloadAsync();
        });
    }

    private async Task ReloadAsync()
    {
        var terms = await useCase.ListAsync(session);
        Terms.Clear();
        foreach (var term in terms)
            Terms.Add(new LearnedTermRow(term.Id, term.Value, UserMessages.Date(term.Learned), UserMessages.Date(term.LastSeen)));
        Selected = null;
        IsEmpty = Terms.Count == 0;
    }

    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
#pragma warning disable CA1031 // Jeder Fehler wird als sichere Meldung gezeigt (UserMessages), nie mit Inhalten.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Error = UserMessages.For(ex);
        }
    }
}
