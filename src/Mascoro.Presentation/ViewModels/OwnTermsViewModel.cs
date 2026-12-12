using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.RegularExpressions;
using Mascoro.Application.Packages;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mascoro.Presentation;

/// <summary>Wie ein eigener Begriff angegeben wird.</summary>
public enum OwnTermKind
{
    /// <summary>Feste Wörter, mit Komma getrennt.</summary>
    Words,

    /// <summary>Baukasten: „beginnt mit … dann N Ziffern“.</summary>
    Builder,

    /// <summary>Freier Ausdruck (für Fachleute).</summary>
    Expression,
}

/// <summary>Eine Zeile der Liste „Eigene Begriffe“.</summary>
public sealed record OwnTermRow(int Index, string Label, string Description);

/// <summary>
/// Einstellungen → Eigene Begriffe (Phase 15e, Admin und Bearbeiter): Wörter, Nummern-Baukasten oder freier Ausdruck, mit einer
/// Testzeile, die sofort zeigt, was getroffen würde — mit genau der Erkennung, die beim Schützen läuft.
/// </summary>
public sealed partial class OwnTermsViewModel(IUserSession session, IDetectionSettingsUseCase useCase) : ObservableObject, ILoadablePage
{
    public ObservableCollection<OwnTermRow> Terms { get; } = [];

    public IReadOnlyList<OwnTermKind> Kinds { get; } = [OwnTermKind.Words, OwnTermKind.Builder, OwnTermKind.Expression];

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(DeleteCommand))] private OwnTermRow? _selected;
    [ObservableProperty] private bool _isEmpty = true;
    [ObservableProperty] private string? _message;
    [ObservableProperty] private string? _error;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(TestResult))] private string _newLabel = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(TestResult), nameof(PreviewPattern), nameof(IsWords), nameof(IsBuilder), nameof(IsExpression))]
    private OwnTermKind _kind;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(TestResult))] private string _newWords = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(TestResult), nameof(PreviewPattern))] private string _builderPrefix = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(TestResult), nameof(PreviewPattern))] private int _builderDigits = 5;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(TestResult), nameof(PreviewPattern))] private string _expression = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(TestResult))] private string _testLine = "";

    public bool IsWords => Kind == OwnTermKind.Words;
    public bool IsBuilder => Kind == OwnTermKind.Builder;
    public bool IsExpression => Kind == OwnTermKind.Expression;

    /// <summary>Das Muster, das aus Baukasten oder Ausdruck entsteht (bei Wörtern leer).</summary>
    public string PreviewPattern => Kind switch
    {
        OwnTermKind.Builder => BuilderPattern(BuilderPrefix, BuilderDigits),
        OwnTermKind.Expression => Expression,
        _ => "",
    };

    /// <summary>Live: was in der Testzeile getroffen würde — oder warum der Eintrag ungültig ist.</summary>
    public string TestResult
    {
        get
        {
            if (TestLine.Length == 0)
                return "";
            try
            {
                var entry = BuildEntry();
                PackageValidator.ValidateEntry(entry);
                var package = new DetectionPackage("test", "Test", "", "", [entry], []);
                var hits = PackageMatcher.Apply(new Document(Guid.NewGuid(), "testzeile", TestLine, []), [package]).Entities
                    .OrderBy(e => e.StartIndex).Select(e => e.OriginalValue).ToList();
                return hits.Count == 0 ? UiText.OwnTerms_NoHits : string.Format(CultureInfo.CurrentCulture, UiText.OwnTerms_Hits, string.Join(", ", hits));
            }
            catch (ArgumentException ex)
            {
                return UserMessages.For(ex);
            }
#pragma warning disable CA1031 // z. B. Zeitüberschreitung eines Musters: als sichere Meldung zeigen.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                return UserMessages.For(ex);
            }
        }
    }

    /// <summary>„beginnt mit AU- dann 5 Ziffern“ → <c>\bAU-\d{5}\b</c> (Wortgrenze vorn nur, wenn das Präfix mit Buchstabe/Ziffer beginnt).</summary>
    internal static string BuilderPattern(string prefix, int digits)
    {
        var trimmed = prefix.Trim();
        var start = trimmed.Length > 0 && char.IsLetterOrDigit(trimmed[0]) ? @"\b" : "";
        return string.Create(CultureInfo.InvariantCulture, $@"{start}{Regex.Escape(trimmed)}\d{{{Math.Clamp(digits, 1, 20)}}}\b");
    }

    private PackageEntry BuildEntry() => Kind == OwnTermKind.Words
        ? PackageEntry.Words(NewLabel.Trim(), NewWords.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        : PackageEntry.ForPattern(NewLabel.Trim(), PreviewPattern);

    /// <summary>Für die Auswahlknöpfe der Oberfläche.</summary>
    [RelayCommand]
    private void SetKind(OwnTermKind kind) => Kind = kind;

    [RelayCommand]
    private Task LoadAsync()
    {
        Error = null;
        return RunAsync(ReloadAsync);
    }

    [RelayCommand]
    private Task AddAsync()
    {
        Message = Error = null;
        return RunAsync(async () =>
        {
            await useCase.AddOwnTermAsync(session, BuildEntry());
            NewWords = Expression = BuilderPrefix = "";
            Message = UiText.OwnTerms_Added;
            await ReloadAsync();
        });
    }

    private bool CanDelete() => Selected is not null;

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private Task DeleteAsync()
    {
        var index = Selected!.Index;
        Message = Error = null;
        return RunAsync(async () =>
        {
            await useCase.RemoveOwnTermAsync(session, index);
            Message = UiText.OwnTerms_Deleted;
            await ReloadAsync();
        });
    }

    private async Task ReloadAsync()
    {
        var settings = await useCase.GetAsync(session);
        Terms.Clear();
        for (var i = 0; i < settings.OwnTerms.Count; i++)
        {
            var entry = settings.OwnTerms[i];
            var description = entry.Kind == PackageEntryKind.Words
                ? string.Format(CultureInfo.CurrentCulture, UiText.OwnTerms_DescWords, string.Join(", ", entry.Values))
                : string.Format(CultureInfo.CurrentCulture, UiText.OwnTerms_DescPattern, entry.Pattern);
            Terms.Add(new OwnTermRow(i, entry.Label, description));
        }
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
