using Mascoro.Application.Repositories;
using Mascoro.Core.Domain;

namespace Mascoro.Application.Learning;

/// <summary>Ergebnis: Dokument mit zusätzlichen Fundstellen und die Kennungen der gelernten Werte, die getroffen haben.</summary>
public sealed record LearnedTermMatch(Document Document, IReadOnlyList<Guid> Hits);

/// <summary>
/// Findet gelernte Werte im Text (Phase 15d): nur ganze Wörter, Groß/klein egal, auch mit deutscher Endung
/// (<c>s</c>, <c>es</c>, <c>'</c>, <c>’</c>). Längere Werte gehen vor; bestehende Fundstellen werden nie zerschnitten.
/// Linear: jeder Wortanfang wird einmal über ein Wörterbuch (erstes Wort des Werts) nachgeschlagen — kein Regex.
/// </summary>
public static class LearnedTermMatcher
{
    public static LearnedTermMatch Apply(Document document, IReadOnlyList<LearnedTerm> terms) => Apply(document, terms, labels: null);

    /// <param name="labels">Phase 15e: Bezeichnung je Begriff (Paket-Wortlisten); fehlt sie, gilt die des Typs.</param>
    internal static LearnedTermMatch Apply(Document document, IReadOnlyList<LearnedTerm> terms, IReadOnlyDictionary<Guid, string>? labels)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(terms);
        var usable = terms.Where(t => t.Value.Trim().Length >= ILearnedTermsRepository.MinimumLength).ToList();
        if (usable.Count == 0)
            return new LearnedTermMatch(document, []);

        var byFirstWord = new Dictionary<string, List<LearnedTerm>>(StringComparer.OrdinalIgnoreCase);
        foreach (var term in usable.OrderByDescending(t => t.Value.Trim().Length))
        {
            var value = term.Value.Trim();
            var first = FirstWord(value);
            if (first.Length == 0)
                continue;   // Werte ohne Buchstaben/Ziffern am Anfang gibt es nach dem Trim praktisch nicht; ohne Wortanfang kein Treffer
            if (!byFirstWord.TryGetValue(first, out var list))
                byFirstWord[first] = list = [];
            list.Add(term);
        }

        var text = document.RawText;
        var covered = new bool[text.Length];
        foreach (var e in document.Entities)
        {
            for (var i = Math.Max(0, e.StartIndex); i < Math.Min(text.Length, e.EndIndex); i++)
                covered[i] = true;
        }

        var added = new List<Entity>();
        var hits = new List<Guid>();
        var lookup = byFirstWord.GetAlternateLookup<ReadOnlySpan<char>>();
        var position = 0;
        while (position < text.Length)
        {
            // Nach jedem Schritt steht position am Wortende oder hinter einem Treffer — also nie mitten in einem Wort.
            if (!IsWordChar(text[position]))
            {
                position++;
                continue;
            }
            var wordEnd = position;
            while (wordEnd < text.Length && IsWordChar(text[wordEnd]))
                wordEnd++;

            var next = wordEnd;
            if (lookup.TryGetValue(text.AsSpan(position, wordEnd - position), out var candidates)
                || TryWithoutEnding(lookup, text, position, wordEnd, out candidates))
            {
                foreach (var term in candidates)
                {
                    var end = MatchEnd(text, position, term.Value.Trim());
                    if (end < 0 || Covered(covered, position, end))
                        continue;
                    added.Add(new Entity(term.Type, position, end, text[position..end]) { Label = labels?.GetValueOrDefault(term.Id) });
                    for (var i = position; i < end; i++)
                        covered[i] = true;
                    if (!hits.Contains(term.Id))
                        hits.Add(term.Id);
                    next = end;
                    break;
                }
            }
            position = next;
        }

        if (added.Count == 0)
            return new LearnedTermMatch(document, []);
        var entities = document.Entities.Concat(added).OrderBy(e => e.StartIndex).ToList();
        return new LearnedTermMatch(new Document(document.Id, document.FilePath, text, entities), hits);
    }

    /// <summary>„Hubers“/„Huberes“: das erste Wort des Werts ist hier ohne Endung zu suchen.</summary>
    private static bool TryWithoutEnding(Dictionary<string, List<LearnedTerm>>.AlternateLookup<ReadOnlySpan<char>> lookup,
        string text, int start, int wordEnd, out List<LearnedTerm> candidates)
    {
        foreach (var ending in (ReadOnlySpan<int>)[2, 1])
        {
            var stem = wordEnd - ending;
            if (stem - start >= 1 && text.AsSpan(stem, ending).Equals(ending == 2 ? "es" : "s", StringComparison.OrdinalIgnoreCase)
                && lookup.TryGetValue(text.AsSpan(start, stem - start), out candidates!))
                return true;
        }
        candidates = null!;
        return false;
    }

    /// <summary>Ende des Treffers (mit Endung) oder −1.</summary>
    private static int MatchEnd(string text, int start, string value)
    {
        if (start + value.Length > text.Length
            || !text.AsSpan(start, value.Length).Equals(value, StringComparison.OrdinalIgnoreCase))
            return -1;
        var end = start + value.Length;
        if (end < text.Length && text[end] is '\'' or '’')
            return end + 1;
        foreach (var ending in (string[])["es", "s"])
        {
            if (end + ending.Length <= text.Length && text.AsSpan(end, ending.Length).Equals(ending, StringComparison.OrdinalIgnoreCase)
                && Boundary(text, end + ending.Length))
                return end + ending.Length;
        }
        return Boundary(text, end) ? end : -1;
    }

    private static bool Boundary(string text, int index) => index >= text.Length || !IsWordChar(text[index]);

    private static bool Covered(bool[] covered, int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (covered[i])
                return true;
        }
        return false;
    }

    private static string FirstWord(string value)
    {
        var end = 0;
        while (end < value.Length && IsWordChar(value[end]))
            end++;
        return value[..end];
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c);
}
