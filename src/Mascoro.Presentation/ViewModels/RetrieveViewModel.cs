using System.Collections.ObjectModel;
using System.Globalization;
using Mascoro.Application.Anonymization;
using Mascoro.Application.Sessions;
using Mascoro.Core.Exceptions;
using Mascoro.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mascoro.Presentation;

/// <summary>Auswahl, zu welchem Dokument die KI-Antwort gehört. <c>DocumentId = null</c> = automatisch.</summary>
public sealed record DocumentChoice(Guid? DocumentId, string Title);

/// <summary>
/// Zurückholen (Phase 15c; vorher „Zurückwandeln“, Phase 11): KI-Antwort einfügen → links die Antwort mit Markierungen, rechts der
/// Text mit den echten Angaben. Kopierter Text wird nach <see cref="ClipboardLifetime"/> aus der Zwischenablage entfernt, falls er dort
/// noch steht (Entscheidung JMX, Phase 11). Fehler werden je Art in Alltagssprache erklärt; die technische Meldung bleibt im Log.
/// </summary>
public sealed partial class RetrieveViewModel : ObservableObject, ILoadablePage
{
    public static TimeSpan ClipboardLifetime { get; } = TimeSpan.FromSeconds(60);

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private static readonly DocumentChoice Automatic = new(null, UiText.Retrieve_Automatic);
    private readonly IUserSession _session;
    private readonly IDetokenizeUseCase _useCase;
    private readonly IClipboardService _clipboard;
    private readonly TimeProvider _clock;
    private readonly IUiThread _ui;
    private ITimer? _clearTimer;

    public RetrieveViewModel(IUserSession session, IDetokenizeUseCase useCase, IClipboardService clipboard, TimeProvider clock, IUiThread ui)
    {
        _session = session;
        _useCase = useCase;
        _clipboard = clipboard;
        _clock = clock;
        _ui = ui;
        Documents = [Automatic];
        _selectedDocument = Automatic;
    }

    public ObservableCollection<DocumentChoice> Documents { get; }

    [ObservableProperty] private DocumentChoice _selectedDocument;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(RunCommand))] private string _aiAnswer = "";
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(CopyCommand)), NotifyPropertyChangedFor(nameof(HasResult))]
    private string _result = "";

    public bool HasResult => Result.Length > 0;

    /// <summary>Links: die (reparierte) Antwort mit Markierungen.</summary>
    [ObservableProperty] private IReadOnlyList<TextSegment> _answerSegments = [];

    /// <summary>Rechts: derselbe Text mit den echten Angaben (farbig abgesetzt).</summary>
    [ObservableProperty] private IReadOnlyList<TextSegment> _resultSegments = [];

    [ObservableProperty] private string? _status;
    [ObservableProperty] private string? _repairNotice;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _copyNotice;

    /// <summary>Neue Antwort → altes Ergebnis weg: echte Angaben stehen nicht länger als nötig auf dem Bildschirm.</summary>
    partial void OnAiAnswerChanged(string value) => Reset();

    partial void OnSelectedDocumentChanged(DocumentChoice value)
    {
        if (value is null)
            SelectedDocument = Automatic;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var entries = await _session.History.ListAsync();
        var selected = SelectedDocument.DocumentId;
        Documents.Clear();
        Documents.Add(Automatic);
        foreach (var entry in entries)
            Documents.Add(new DocumentChoice(entry.DocumentId, $"{UserMessages.Date(entry.Released)} · {entry.Preview}"));
        SelectedDocument = Documents.FirstOrDefault(d => d.DocumentId == selected) ?? Automatic;
    }

    [RelayCommand]
    private async Task PasteAsync() => AiAnswer = await _clipboard.GetTextAsync() ?? "";

    private bool CanRun() => !string.IsNullOrWhiteSpace(AiAnswer);

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunAsync()
    {
        Reset();
        try
        {
            var result = await _useCase.ExecuteAsync(AiAnswer, SelectedDocument.DocumentId, _session);
            Result = result.Text;
            Status = result.PlaceholderCount switch
            {
                0 => UiText.Retrieve_StatusNone,
                1 => UiText.Retrieve_StatusOne,
                var n => string.Format(German, UiText.Retrieve_Status, n),
            };
            RepairNotice = result.Repaired switch
            {
                0 => null,
                1 => UiText.Retrieve_RepairedOne,
                var n => string.Format(German, UiText.Retrieve_RepairedMany, n),
            };
            if (result.Originals.Count > 0)
            {
                AnswerSegments = MarkedText.Split(result.Answer, result.Originals);
                ResultSegments = AnswerSegments.Select(s => s.IsMark ? s with { Text = s.Original! } : s).ToList();
            }
        }
#pragma warning disable CA1031 // Jeder Fehler endet ohne Text; gezeigt wird nur eine sichere Meldung.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Error = ex is TokenVerificationException failure ? Explain(failure) : UserMessages.For(ex);
        }
    }

    /// <summary>Jede Art in Alltagssprache; der Ausschnitt ist die Stelle aus der KI-Antwort, nie ein Original.</summary>
    internal static string Explain(TokenVerificationException failure) => failure.Kind switch
    {
        VerificationFailure.OtherDocument => UiText.Error_OtherDocument,
        VerificationFailure.CodesMissing => UiText.Error_CodesMissing,
        _ when string.IsNullOrWhiteSpace(failure.Excerpt) => UiText.Error_ChangedMarkNoExcerpt,
        _ => string.Format(German, UiText.Error_ChangedMark, failure.Excerpt),
    };

    private void Reset()
    {
        Result = "";
        AnswerSegments = [];
        ResultSegments = [];
        Status = null;
        RepairNotice = null;
        Error = null;
    }

    private bool CanCopy() => HasResult;

    [RelayCommand(CanExecute = nameof(CanCopy))]
    private async Task CopyAsync()
    {
        var copied = Result;
        await _clipboard.SetSensitiveTextAsync(copied);
        CopyNotice = string.Format(German, UiText.Retrieve_CopyNotice, ClipboardLifetime.TotalSeconds.ToString("0", German));
        _clearTimer?.Dispose();
        _clearTimer = _clock.CreateTimer(_ => _ui.Post(() => _ = ClearIfUnchangedAsync(copied)), null, ClipboardLifetime, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Nur leeren, wenn dort noch unser Text steht — etwas inzwischen anders Kopiertes bleibt.</summary>
    private async Task ClearIfUnchangedAsync(string copied)
    {
        CopyNotice = null;
        if (await _clipboard.GetTextAsync() == copied)
            await _clipboard.ClearAsync();
    }
}
