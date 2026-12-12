using System.Text.RegularExpressions;
using Mascoro.Core.Domain;

namespace Mascoro.Infrastructure.Detection;

/// <summary>Gemeinsame Musterbausteine und ein einfacher Erkenner „Muster → Art“.</summary>
internal static class Patterns
{
    /// <summary>Zahl in deutscher oder englischer Schreibweise: „4“, „1,5“, „0.1“, „1.013“, „1.234,5“.</summary>
    public const string Number = @"\d{1,3}(?:\.\d{3})+(?:,\d+)?|\d+(?:[.,]\d+)?";

    /// <summary>Datumsangaben: 14.08.2026 · 2.2.88 · 2026-05-04 · 12. Juni 2026 · März 2024 · 08/2027</summary>
    public const string Months =
        "Januar|Jänner|Februar|März|April|Mai|Juni|Juli|August|September|Oktober|November|Dezember|" +
        @"Jan\.?|Feb\.?|Mär\.?|Mrz\.?|Apr\.?|Jun\.?|Jul\.?|Aug\.?|Sep\.?|Sept\.?|Okt\.?|Nov\.?|Dez\.?";

    public const string Date =
        @"(?:\d{1,2}\.\s?\d{1,2}\.\s?(?:\d{4}|\d{2})(?!\d)" +
        @"|\d{4}-\d{2}-\d{2}(?!\d)" +
        @"|\d{1,2}\.?\s(?:" + Months + @")\s\d{4}(?!\d)" +
        @"|(?:" + Months + @")\s\d{4}(?!\d)" +
        @"|(?<![\d/.])\d{1,2}/\d{4}(?!\d)" +
        @"|Q[1-4]\s?/\s?\d{4}(?!\d)|[1-4]\.\s?Quartal\s\d{4}(?!\d)|KW\s?\d{1,2}\s?/\s?\d{4}(?!\d))";

    /// <summary>
    /// Kennung hinter einem Stichwort („Kundennummer: K-2024-0815“, „VN 4711-0815“, „2000 1234 5678“, „DS 3001.A“).
    /// Optionaler Buchstaben-Präfix mit Leerzeichen, dann Buchstaben/Ziffern mit inneren Trennzeichen,
    /// dann optionale Zifferngruppen. Muss mindestens eine Ziffer enthalten (wird im Code geprüft).
    /// </summary>
    public const string Identifier =
        @"(?:[A-ZÄÖÜ]{1,4}\s(?=\d))?[A-Za-z0-9ÄÖÜäöü](?:[A-Za-z0-9ÄÖÜäöü]|[-/.](?=[A-Za-z0-9ÄÖÜäöü])){0,40}(?:\s\d{3,6}(?![\d\p{L}]))*";

    public static Regex Create(string pattern, RegexOptions extra = RegexOptions.None) =>
        new(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant | extra, DetectionPipeline.RegexTimeout);

    public static bool HasDigit(ReadOnlySpan<char> value)
    {
        foreach (var c in value)
        {
            if (char.IsAsciiDigit(c))
                return true;
        }
        return false;
    }
}

/// <summary>
/// Erkenner aus einem Muster. Ist eine Gruppe „value“ vorhanden, wird nur sie gemeldet (das Stichwort davor nicht).
/// </summary>
internal sealed class PatternRecognizer(
    EntityType type, Regex regex, Func<Match, bool>? accept = null, int strength = 1) : Recognizer
{
    public override IEnumerable<Candidate> Find(string text, CancellationToken cancellationToken)
    {
        foreach (Match m in regex.Matches(text))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (accept is not null && !accept(m))
                continue;

            var value = m.Groups["value"];
            var group = value.Success ? value : m.Groups[0];
            yield return new Candidate(type, group.Index, group.Index + group.Length, strength);
        }
    }
}
