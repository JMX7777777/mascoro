namespace Mascoro.Infrastructure.Semantic;

/// <summary>
/// Nachfilter für Personen-Fundstellen des Modells. Das Modell wurde auf Zeitungstexten trainiert und greift in
/// Betriebstexten typisch daneben (gemessen an Prüfkatalog 1 und den Negativbeispielen):
/// Abkürzungen („gez.“, „Hr.“), Anreden/Grüße am Rand („Hallo Markus“), nach Personen benannte Fachbegriffe
/// („Gauß-Krüger“, „Venturi-Rohr“) und großgeschriebene Hauptwörter am Satzanfang („Rohrbruch“).
/// </summary>
internal static class PersonSpanFilter
{
    /// <summary>Wörter, die am Anfang einer Fundstelle stehen können, aber nicht zum Namen gehören.</summary>
    private static readonly HashSet<string> LeadingNonNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Hallo", "Hi", "Moin", "Servus", "Liebe", "Lieber", "Liebes", "Gruß", "Grüße", "Grüßen", "Gruss", "Grüsse",
        "Herr", "Herrn", "Frau", "Hr", "Hrn", "Fr", "Frl", "Fam", "Familie", "gez", "Sehr", "geehrte", "geehrter",
    };

    /// <summary>Nach Personen benannte Maßeinheiten — nach einer Zahl oder „in“ sind sie keine Person („12 Ohm“,
    /// „in Pascal angegeben“). Ohne diesen Zusammenhang bleiben sie geschützt („Rückruf an Pascal“, „Kunde Weber“).</summary>
    private static readonly HashSet<string> UnitsNamedAfterPeople = new(StringComparer.Ordinal)
    {
        "Pascal", "Kelvin", "Newton", "Ohm", "Volt", "Watt", "Ampere", "Joule", "Hertz", "Celsius", "Fahrenheit",
        "Tesla", "Siemens", "Weber", "Henry", "Coulomb", "Farad", "Gauß", "Becquerel", "Gray", "Sievert",
    };

    public static (int Start, int End)? Refine(string text, NerSpan span, float singleWordThreshold, float multiWordThreshold)
    {
        var (start, end) = Trim(text, span.Start, span.End);
        while (start < end && FirstWord(text, start, end) is var (wordEnd, word) && LeadingNonNames.Contains(word))
            (start, end) = Trim(text, wordEnd, end);
        if (start >= end)
            return null;

        var words = text[start..end].Split((char[])[' ', '\t', '\n', '\r', ' '], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 1)
        {
            var letters = words[0].Count(char.IsLetter);
            if (letters < 3 || !words[0].Any(char.IsUpper) || span.Score < singleWordThreshold
                || IsPartOfHyphenCompound(text, start, end) || IsUnit(text, start, words[0]))
                return null;
            return (start, end);
        }

        if (span.Score < multiWordThreshold || !text[start..end].Any(char.IsUpper))
            return null;
        // „Christina Albrecht“-Kühn: Doppelnamen vollständig schützen.
        while (end + 1 < text.Length && text[end] == '-' && char.IsLetter(text[end + 1]))
        {
            end++;
            while (end < text.Length && char.IsLetter(text[end]))
                end++;
        }
        return (start, end);
    }

    private static bool IsUnit(string text, int start, string word)
    {
        if (!UnitsNamedAfterPeople.Contains(word))
            return false;
        var before = text[..start].TrimEnd();
        return before.Length > 0 && (char.IsDigit(before[^1]) || before.EndsWith(" in", StringComparison.OrdinalIgnoreCase));
    }

    private static (int Start, int End) Trim(string text, int start, int end)
    {
        while (start < end && !char.IsLetter(text[start]))
            start++;
        while (end > start && !char.IsLetter(text[end - 1]))
            end--;
        return (start, end);
    }

    private static (int End, string Word)? FirstWord(string text, int start, int end)
    {
        var i = start;
        while (i < end && char.IsLetter(text[i]))
            i++;
        return i == start ? null : (i, text[start..i]);
    }

    private static bool IsPartOfHyphenCompound(string text, int start, int end) =>
        (start >= 2 && text[start - 1] == '-' && char.IsLetter(text[start - 2]))
        || (end + 1 < text.Length && text[end] == '-' && char.IsLetter(text[end + 1]));
}
