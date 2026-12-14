using System.Text.RegularExpressions;
using Mascoro.Core.Domain;

namespace Mascoro.Application.Generalization;

/// <summary>
/// Phase 20: Organisationen aus „Art-Wort + Ort“ („Klinikum Lüneburg“, „Wasserverband Peine“) und „Ort + Art-Wort“ („Manchester Airport“) —
/// das Modell erkennt dort oft nur den Ort. Ort = vom Modell gefundener Ort oder Name aus der Ortsliste (hinter dem Art-Wort).
/// </summary>
internal static partial class OrganisationFinder
{
    [GeneratedRegex(@"[\p{L}][\p{L}\p{N}.-]*", RegexOptions.None, 1000)]
    private static partial Regex Word();

    public static IReadOnlyList<(int Start, int End)> Find(string text, IEnumerable<PrivacyRisk> risks)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(risks);
        var words = Word().Matches(text).Select(m => (Start: m.Index, End: m.Index + m.Length, Value: m.Value.TrimEnd('.'))).ToList();
        var places = risks.Where(r => r.Kind == PrivacyRiskKind.Location).Select(r => (r.StartIndex, r.EndIndex)).ToList();
        var found = new List<(int Start, int End)>();
        var kindWords = new Dictionary<string, bool>(StringComparer.Ordinal);   // gleiche Wörter kommen oft vor

        for (var i = 0; i < words.Count; i++)
        {
            if (!kindWords.TryGetValue(words[i].Value, out var isKind))
                kindWords[words[i].Value] = isKind = Organisations.IsKindWord(words[i].Value);
            if (!isKind)
                continue;

            // Art-Wort + Ort dahinter (vom Modell gefunden oder 1–3 Wörter aus der Ortsliste)
            var after = AdjacentAfter(text, words, i);
            if (after is not null)
            {
                var place = places.FirstOrDefault(p => p.StartIndex == words[after.Value].Start);
                if (place != default)
                {
                    found.Add((words[i].Start, place.EndIndex));
                    continue;
                }
                for (var length = Math.Min(3, words.Count - after.Value); length >= 1; length--)
                {
                    var last = words[after.Value + length - 1];
                    if (!Spaced(text, words, after.Value, length) || !PlaceNames.IsKnown(text[words[after.Value].Start..last.End].TrimEnd('.')))
                        continue;
                    found.Add((words[i].Start, last.End - (last.Value.Length < text[last.Start..last.End].Length ? 1 : 0)));
                    break;
                }
                if (found.Count > 0 && found[^1].Start == words[i].Start)
                    continue;
            }

            // Ort (vom Modell gefunden) direkt davor + Art-Wort: „Manchester Airport“
            var before = places.FirstOrDefault(p => p.EndIndex <= words[i].Start && string.IsNullOrWhiteSpace(text[p.EndIndex..words[i].Start])
                                                    && words[i].Start - p.EndIndex <= 2);
            if (before != default)
                found.Add((before.StartIndex, words[i].End - (words[i].Value.Length < words[i].End - words[i].Start ? 1 : 0)));
        }
        return found;
    }

    /// <summary>Endet das Wort mit einem Punkt (Satzende)? Abkürzungen mit Punkt im Wort („e.V.“) zählen nicht.</summary>
    private static bool EndsSentence(string text, (int Start, int End, string Value) word) =>
        text[word.End - 1] == '.' && !word.Value.Contains('.', StringComparison.Ordinal);

    private static int? AdjacentAfter(string text, List<(int Start, int End, string Value)> words, int i) =>
        i + 1 < words.Count && !EndsSentence(text, words[i]) && string.IsNullOrWhiteSpace(text[words[i].End..words[i + 1].Start]) && words[i + 1].Start - words[i].End <= 2
            && char.IsUpper(words[i + 1].Value[0]) ? i + 1 : null;

    private static bool Spaced(string text, List<(int Start, int End, string Value)> words, int from, int length)
    {
        for (var j = from; j < from + length - 1; j++)
            if (EndsSentence(text, words[j]) || !string.IsNullOrWhiteSpace(text[words[j].End..words[j + 1].Start]) || words[j + 1].Start - words[j].End > 2)
                return false;
        return true;
    }
}
