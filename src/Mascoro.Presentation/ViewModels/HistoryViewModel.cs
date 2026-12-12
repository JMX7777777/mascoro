using System.Collections.ObjectModel;
using Mascoro.Application.Repositories;
using Mascoro.Application.Sessions;
using Mascoro.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mascoro.Presentation;

/// <summary>Eine Zeile im Verlauf.</summary>
public sealed record HistoryItem(HistoryEntry Entry, string Summary)
{
    public string Preview => Entry.Preview;
}

/// <summary>Verlauf (jede Rolle): freigegebene, anonymisierte Texte ansehen und kopieren.</summary>
public sealed partial class HistoryViewModel(IUserSession session, IClipboardService clipboard) : ObservableObject, ILoadablePage
{
    public ObservableCollection<HistoryItem> Entries { get; } = [];

    [ObservableProperty] private HistoryItem? _selectedEntry;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(CopyCommand))] private string _selectedText = "";
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string? _error;

    partial void OnSelectedEntryChanged(HistoryItem? value) => _ = ShowTextCommand.ExecuteAsync(null);

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        try
        {
            var entries = await session.History.ListAsync();
            Entries.Clear();
            foreach (var e in entries)
                Entries.Add(new HistoryItem(e, string.Format(System.Globalization.CultureInfo.CurrentCulture, UiText.History_Summary, UserMessages.Date(e.Released), UserMessages.ModeTitle(e.Mode), e.PlaceholderCount)));
            IsEmpty = Entries.Count == 0;
        }
#pragma warning disable CA1031 // nur sichere Meldung zeigen
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Error = UserMessages.For(ex);
        }
    }

    [RelayCommand]
    private async Task ShowTextAsync()
    {
        SelectedText = SelectedEntry is null ? "" : await session.History.GetTextAsync(SelectedEntry.Entry.DocumentId);
    }

    private bool CanCopy() => SelectedText.Length > 0;

    [RelayCommand(CanExecute = nameof(CanCopy))]
    private Task CopyAsync() => clipboard.SetTextAsync(SelectedText);
}
