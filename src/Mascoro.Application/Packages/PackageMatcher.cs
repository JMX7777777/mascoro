using System.Text.RegularExpressions;
using Mascoro.Application.Learning;
using Mascoro.Application.Repositories;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;

namespace Mascoro.Application.Packages;

/// <summary>
/// Findet die Einträge der aktiven Pakete (Phase 15e) und gibt ihnen die Bezeichnung des Pakets („Aktenzeichen“).
/// <list type="bullet">
/// <item>Wörter: wie gelernte Begriffe — ganzes Wort, Groß/klein egal, mit deutscher Endung.</item>
/// <item>Muster: linear (NonBacktracking) und mit Zeitlimit je Muster und Dokument; Überschreitung → Abbruch (Fail-Closed).</item>
/// <item>Hinweiswörter: Ein Muster-Treffer zählt nur, wenn zwischen dem vorigen Treffer und ihm (höchstens
///       <see cref="HintWindow"/> Zeichen davor) eines der Wörter steht.</item>
/// <item>„Nie schützen“: Kürzel + Nummer („G 491“) nimmt nur Paket-Treffer aus — bestehende Fundstellen bleiben immer.</item>
/// <item>Bestehende Fundstellen werden nie zerschnitten.</item>
/// </list>
/// </summary>
public static class PackageMatcher
{
    private static string LabelOf(PackageEntry entry, bool english) => english ? entry.EnglishLabel ?? entry.Label : entry.Label;

    /// <summary>Zweite Sicherung neben NonBacktracking (linear). Großzügig: der erste Lauf baut den Automaten auf (Phase 15f, unter Linux gefunden).</summary>
    public static readonly TimeSpan DefaultPatternTimeout = TimeSpan.FromSeconds(2);
    public const int HintWindow = 40;

    /// <param name="english">Phase 16: englische Bezeichnung nehmen, wo das Paket eine mitbringt (mitgelieferte Pakete).</param>
    public static Document Apply(Document document, IReadOnlyList<DetectionPackage> packages, TimeSpan? patternTimeout = null, bool english = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(packages);
        if (packages.All(p => p.Entries.Count == 0))
            return document;

        var text = document.RawText;
        var spared = NeverRedactSpans(text, packages.SelectMany(p => p.NeverRedact).Distinct(StringComparer.Ordinal).ToList());

        // 1. Wörter (gemeinsamer Kern mit den gelernten Begriffen)
        var words = new List<LearnedTerm>();
        var labels = new Dictionary<Guid, string>();
        foreach (var entry in packages.SelectMany(p => p.Entries).Where(e => e.Kind == PackageEntryKind.Words))
        {
            foreach (var value in entry.Values)
            {
                var id = Guid.NewGuid();
                words.Add(new LearnedTerm(id, value, EntityType.Unknown, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch));
                labels[id] = LabelOf(entry, english);
            }
        }
        var original = document.Entities.ToHashSet(ReferenceEqualityComparer.Instance);
        var withWords = LearnedTermMatcher.Apply(document, words, labels).Document;
        var entities = withWords.Entities.Where(e => original.Contains(e) || !Overlaps(spared, e.StartIndex, e.EndIndex)).ToList();

        // 2. Muster
        var covered = new bool[text.Length];
        foreach (var e in entities)
            covered.AsSpan(e.StartIndex, Math.Min(text.Length, e.EndIndex) - e.StartIndex).Fill(true);
        foreach (var package in packages)
        {
            foreach (var entry in package.Entries.Where(e => e.Kind == PackageEntryKind.Pattern))
            {
                var regex = PackageValidator.CompilePattern(entry.Pattern, patternTimeout ?? DefaultPatternTimeout);
                try
                {
                    var previousEnd = 0;
                    for (var match = regex.Match(text); match.Success; match = match.NextMatch())
                    {
                        var (start, end) = (match.Index, match.Index + match.Length);
                        var hinted = entry.Hints.Count == 0 || HasHint(text, Math.Max(previousEnd, start - HintWindow), start, entry.Hints);
                        previousEnd = end;
                        if (!hinted || covered.AsSpan(start, end - start).Contains(true) || Overlaps(spared, start, end))
                            continue;
                        entities.Add(new Entity(EntityType.Unknown, start, end, text[start..end]) { Label = LabelOf(entry, english) });
                        covered.AsSpan(start, end - start).Fill(true);
                    }
                }
                catch (RegexMatchTimeoutException)
                {
                    // Bewusst ohne InnerException: RegexMatchTimeoutException.Input enthält den Dokumenttext.
                    throw new AnonymizationPipelineException($"Ein Muster im Paket „{package.Name}“ ist zu kompliziert — Vorgang abgebrochen.");
                }
            }
        }

        if (entities.Count == document.Entities.Count)
            return document;
        entities.Sort((a, b) => a.StartIndex.CompareTo(b.StartIndex));
        return new Document(document.Id, document.FilePath, text, entities);
    }

    private static bool HasHint(string text, int from, int to, IReadOnlyList<string> hints)
    {
        var window = text.AsSpan(from, Math.Max(0, to - from));
        foreach (var hint in hints)
        {
            if (window.Contains(hint, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>„G 491“, „DIN 1988-300“: Kürzel als ganzes Wort, dann (optional Leerzeichen) eine Nummer.</summary>
    private static bool[] NeverRedactSpans(string text, IReadOnlyList<string> abbreviations)
    {
        var mask = new bool[text.Length];
        if (abbreviations.Count == 0)
            return mask;
        var pattern = @"\b(?:" + string.Join("|", abbreviations.Select(Regex.Escape)) + @") ?\d{1,5}(?:-\d{1,4})*\b";
        var regex = new Regex(pattern, PackageValidator.PatternOptions, TimeSpan.FromSeconds(1));
        try
        {
            foreach (Match m in regex.Matches(text))
                mask.AsSpan(m.Index, m.Length).Fill(true);
            return mask;
        }
        catch (RegexMatchTimeoutException)
        {
            throw new AnonymizationPipelineException("Die Liste „nie schützen“ ist zu umfangreich — Vorgang abgebrochen.");
        }
    }

    private static bool Overlaps(bool[] mask, int start, int end) => mask.AsSpan(start, end - start).Contains(true);
}
