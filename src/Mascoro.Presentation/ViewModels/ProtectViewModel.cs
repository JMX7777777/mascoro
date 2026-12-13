using System.Collections.ObjectModel;
using System.Globalization;
using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mascoro.Presentation;

/// <summary>Eine wählbare Sicherheitsstufe (Normal / Streng / Höchste Sicherheit).</summary>
public sealed record ModeOption(ProcessingMode Mode, string Title, string Hint);

/// <summary>Ein Fund, der das Dokument noch erkennbar macht — mit Begründung in Alltagssprache; Häkchen = „auch schützen“.</summary>
public sealed partial class FindingViewModel(string value, string reason) : ObservableObject
{
    public string Value { get; } = value;

    public string Reason { get; } = reason;

    [ObservableProperty] private bool _isSelected = true;
}

/// <summary>Phase 19: eine Angabe, die zusammen mit anderen viel verrät, und ihre grobe Form; Häkchen = „vergröbern“.</summary>
public sealed partial class GeneralizeOptionViewModel(string original, string label) : ObservableObject
{
    public string Original { get; } = original;

    public string Label { get; } = label;

    [ObservableProperty] private bool _isSelected = true;
}

/// <summary>Die drei Schritte von „Schützen“.</summary>
public enum ProtectStep
{
    File,
    Check,
    Share,
}

/// <summary>
/// Schützen in 3 Schritten (Phase 15c; vorher „Anonymisieren“, Phase 10/11):
/// <list type="number">
/// <item>Datei auswählen, hineinziehen oder Text einfügen — die Prüfung startet sofort.</item>
/// <item>Prüfen: Text mit Markierungen (Original beim Überfahren), grüne Karte „Sicher zum Teilen“ oder gelbe Karte mit Funden.
/// Die Sperre ist nicht übergehbar: gesperrter Text erreicht nie den Teilen-Schritt oder die Zwischenablage.</item>
/// <item>Teilen: kopieren → in die KI einfügen → Antwort zurückholen.</item>
/// </list>
/// </summary>
public sealed partial class ProtectViewModel : ObservableObject
{
    private readonly IUserSession _session;
    private readonly IAnonymizeDocumentUseCase _useCase;
    private readonly IFileDialogService _files;
    private readonly IClipboardService _clipboard;
    private readonly Action _openRetrieve;
    private readonly List<string> _redactions = [];
    private readonly List<string> _generalize = [];
    private ModeOption _selectedMode;
    private string? _pastedText;

    public ProtectViewModel(IUserSession session, IAnonymizeDocumentUseCase useCase, IFileDialogService files, IClipboardService clipboard,
        Action? openRetrieve = null)
    {
        _session = session;
        _useCase = useCase;
        _files = files;
        _clipboard = clipboard;
        _openRetrieve = openRetrieve ?? (() => { });
        Modes =
        [
            new(ProcessingMode.Standard, UiText.Mode_Normal, UiText.Mode_Normal_Hint),
            new(ProcessingMode.Extended, UiText.Mode_Strict, UiText.Mode_Strict_Hint),
            new(ProcessingMode.CriticalInfrastructure, UiText.Mode_Highest, UiText.Mode_Highest_Hint),
        ];
        _selectedMode = Modes[0];
    }

    public IReadOnlyList<ModeOption> Modes { get; }

    /// <summary>Gewählte Stufe. <c>null</c> wird ignoriert, damit „Höchste Sicherheit“ nie still herabgestuft wird.</summary>
    public ModeOption SelectedMode
    {
        get => _selectedMode;
        set
        {
            if (value is null || !SetProperty(ref _selectedMode, value))
                return;
            OnPropertyChanged(nameof(ModeSummary));
            OnPropertyChanged(nameof(IsHighest));
        }
    }

    public string ModeSummary => SelectedMode.Hint;

    public bool IsHighest => SelectedMode.Mode == ProcessingMode.CriticalInfrastructure;

    [ObservableProperty] private bool _showMoreOptions;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsFileStep), nameof(IsCheckStep), nameof(IsShareStep))]
    private ProtectStep _step;

    public bool IsFileStep => Step == ProtectStep.File;
    public bool IsCheckStep => Step == ProtectStep.Check;
    public bool IsShareStep => Step == ProtectStep.Share;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(RunCommand))]
    private string? _fileName;

    private string? _filePath;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(CopyCommand), nameof(ShareCommand)), NotifyPropertyChangedFor(nameof(IsSafe))]
    private string _protectedText = "";

    /// <summary>Freigegeben: es gibt geschützten Text zum Teilen.</summary>
    public bool IsSafe => ProtectedText.Length > 0;

    [ObservableProperty] private IReadOnlyList<TextSegment> _segments = [];
    [ObservableProperty] private string? _safeSummary;
    [ObservableProperty] private string? _learnedNotice;
    [ObservableProperty] private string? _riskText;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _copyNotice;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(RedactAndRunCommand))] private bool _isBlocked;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(RedactAndRunCommand))] private string _extraRedaction = "";

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(RunCommand), nameof(RedactAndRunCommand))]
    private bool _isBusy;

    public ObservableCollection<FindingViewModel> Findings { get; } = [];

    /// <summary>Phase 19, Modus Normal: Angaben, die Mascoro vergröbern kann.</summary>
    public ObservableCollection<GeneralizeOptionViewModel> GeneralizeOptions { get; } = [];

    [ObservableProperty] private bool _hasGeneralizeOptions;

    [RelayCommand]
    private Task GeneralizeAndRunAsync()
    {
        foreach (var option in GeneralizeOptions.Where(o => o.IsSelected && !_generalize.Contains(o.Original, StringComparer.Ordinal)))
            _generalize.Add(option.Original);
        return ExecuteAsync();
    }

    [RelayCommand]
    private async Task ChooseFileAsync()
    {
        var path = await _files.PickDocumentAsync();
        if (path is not null)
            await StartAsync(path, null);
    }

    /// <summary>Datei aus dem Hineinziehen (die Ansicht reicht den ersten lokalen Pfad weiter).</summary>
    public Task DropFileAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return StartAsync(path, null);
    }

    [RelayCommand]
    private async Task PasteTextAsync()
    {
        var text = await _clipboard.GetTextAsync();
        if (string.IsNullOrWhiteSpace(text))
        {
            Error = UiText.Protect_NoClipboardText;
            return;
        }
        await StartAsync(null, text);
    }

    private Task StartAsync(string? path, string? pastedText)
    {
        _filePath = path;
        _pastedText = pastedText;
        FileName = path is null ? UiText.Protect_PastedName : Path.GetFileName(path);
        _redactions.Clear();
        _generalize.Clear();
        return ExecuteAsync();
    }

    private bool CanRun() => FileName is not null && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task RunAsync() => ExecuteAsync();

    private bool CanRedact() => (IsBlocked || IsSafe || ExtraRedaction.Trim().Length > 0) && !IsBusy && FileName is not null;

    [RelayCommand(CanExecute = nameof(CanRedact))]
    private Task RedactAndRunAsync()
    {
        AddRedaction();
        foreach (var value in Findings.Where(s => s.IsSelected).Select(s => s.Value))
        {
            if (!_redactions.Contains(value, StringComparer.Ordinal))
                _redactions.Add(value);
        }
        return ExecuteAsync();
    }

    [RelayCommand]
    private void AddRedaction()
    {
        var value = ExtraRedaction.Trim();
        if (value.Length > 0 && !Findings.Any(s => s.Value == value))
            Findings.Add(new FindingViewModel(value, UiText.Protect_OwnMark));
        ExtraRedaction = "";
    }

    private bool CanShare() => IsSafe;

    [RelayCommand(CanExecute = nameof(CanShare))]
    private void Share() => Step = ProtectStep.Share;

    [RelayCommand(CanExecute = nameof(CanShare))]
    private async Task CopyAsync()
    {
        await _clipboard.SetTextAsync(ProtectedText);
        CopyNotice = UiText.Protect_Copied;
    }

    [RelayCommand]
    private void GoToRetrieve() => _openRetrieve();

    /// <summary>Neues Dokument: alles vergessen, auch die Originale hinter den Markierungen.</summary>
    [RelayCommand]
    private void StartOver()
    {
        _filePath = null;
        _pastedText = null;
        _redactions.Clear();
        _generalize.Clear();
        FileName = null;
        Reset();
        Findings.Clear();
        ShowGeneralizeOptions([]);
        Step = ProtectStep.File;
    }

    private async Task ExecuteAsync()
    {
        Reset();
        IsBusy = true;
        try
        {
            var request = _pastedText is not null
                ? AnonymizationRequest.FromText(_pastedText, SelectedMode.Mode) with { AdditionalRedactions = _redactions.ToList(), Generalize = _generalize.ToList(), EnglishMarkers = EnglishMarkers }
                : new AnonymizationRequest(_filePath!, SelectedMode.Mode) { AdditionalRedactions = _redactions.ToList(), Generalize = _generalize.ToList(), EnglishMarkers = EnglishMarkers };
            var result = await _useCase.ExecuteAsync(request, _session);
            Findings.Clear();
            switch (result)
            {
                case AnonymizationReleased released:
                    ShowGeneralizeOptions(released.Generalizable);
                    ProtectedText = released.AnonymizedText;
                    Segments = MarkedText.Split(released.AnonymizedText, released.Originals);
                    SafeSummary = string.Format(Localization.Current, UiText.Protect_SafeSummary, released.PlaceholderCount);
                    LearnedNotice = released.LearnedCount switch
                    {
                        0 => null,
                        1 => UiText.Protect_LearnedNoticeOne,
                        var n => string.Format(Localization.Current, UiText.Protect_LearnedNotice, n),
                    };
                    break;
                case AnonymizationBlocked blocked:
                    ShowGeneralizeOptions(blocked.Generalizable);
                    IsBlocked = true;
                    Segments = MarkedText.Split(blocked.Preview, originals: null);
                    RiskText = string.Format(Localization.Current, UiText.Protect_RiskText, UserMessages.Percent(blocked.Risk.Value), MaximumRisk(SelectedMode.Mode));
                    var findings = blocked.Findings.Count > 0
                        ? blocked.Findings
                        : blocked.SuggestedRedactions.Select(v => new BlockedFinding(v, "")).ToList();
                    foreach (var finding in findings)
                        Findings.Add(new FindingViewModel(finding.Value, Reason(finding.PatternId)));
                    break;
            }
            Step = ProtectStep.Check;
        }
#pragma warning disable CA1031 // Jeder Fehler endet ohne Text; gezeigt wird nur eine sichere Meldung (UserMessages).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Error = UserMessages.For(ex);
            Step = ProtectStep.File;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowGeneralizeOptions(IReadOnlyList<GeneralizationCandidate> candidates)
    {
        GeneralizeOptions.Clear();
        foreach (var candidate in candidates)
            GeneralizeOptions.Add(new GeneralizeOptionViewModel(candidate.Original, candidate.Label));
        HasGeneralizeOptions = GeneralizeOptions.Count > 0;
    }

    private void Reset()
    {
        ProtectedText = "";
        Segments = [];
        SafeSummary = null;
        LearnedNotice = null;
        RiskText = null;
        Error = null;
        CopyNotice = null;
        IsBlocked = false;
    }

    /// <summary>Begründung je Fundgruppe (Präfix der Muster-Kennung).</summary>
    internal static string Reason(string patternId) => patternId.Split('-')[0] switch
    {
        "RE" => UiText.Reason_RE,
        "ST" => UiText.Reason_ST,
        "BT" => UiText.Reason_BT,
        "KX" => UiText.Reason_KX,
        _ => UiText.Reason_Other,
    };

    private static string MaximumRisk(ProcessingMode mode) =>
        $"{Math.Round((1 - mode.GetAnonymizationThreshold()) * 100):0} %";

    /// <summary>Phase 16: Markierungen in der Sprache der Oberfläche.</summary>
    private static bool EnglishMarkers => Localization.Current.TwoLetterISOLanguageName == "en";
}
