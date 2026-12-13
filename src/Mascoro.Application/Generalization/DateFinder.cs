using System.Globalization;
using System.Text.RegularExpressions;

namespace Mascoro.Application.Generalization;

/// <summary>
/// Phase 19: findet tagesgenaue Daten (deutsch und englisch) und benennt sie grob: „Tag im März 2026“, in der höchsten Stufe
/// „Tag im Jahr 2026“. Monat/Jahr allein, Jahreszahlen, Normen („DIN 1988-300:2012-05“) und ungültige Daten bleiben unberührt.
/// Bei „03/04/2026“ ist der Monat unklar (deutsch/britisch oder amerikanisch) → nur das Jahr (kein Raten).
/// </summary>
internal static class DateFinder
{
    private const RegexOptions Options = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    private static readonly string[] GermanMonths =
        ["Januar", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember"];

    private static readonly string[] EnglishMonths =
        ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

    private const string GermanMonth = "(?<mn>januar|jänner|februar|märz|april|mai|juni|juli|august|september|oktober|november|dezember)";
    private const string EnglishMonth = "(?<mn>january|february|march|april|may|june|july|august|september|october|november|december)";
    private const string Day = "(?<d>[0-9]{1,2})";
    private const string Year = "(?<y>[12][0-9]{3})";

    private static readonly Regex[] Patterns =
    [
        new($@"{Day}\. ?(?<m>[0-9]{{1,2}})\. ?{Year}", Options, Timeout),
        new($@"{Day}\. ?{GermanMonth} {Year}", Options, Timeout),
        new($@"{Year}-(?<m>[0-9]{{2}})-{Day}", Options, Timeout),
        new($@"{Day}(?:st|nd|rd|th)? (?:of )?{EnglishMonth},? {Year}", Options, Timeout),
        new($@"{EnglishMonth} {Day}(?:st|nd|rd|th)?,? {Year}", Options, Timeout),
        new($@"(?<a>[0-9]{{1,2}})/(?<b>[0-9]{{1,2}})/{Year}", Options, Timeout),
    ];

    /// <summary>Fundstellen in Textreihenfolge, ohne Überlappung.</summary>
    public static IReadOnlyList<(int Start, int End, string Label)> Find(string text, bool yearOnly, bool english)
    {
        ArgumentNullException.ThrowIfNull(text);
        var found = new List<(int Start, int End, string Label)>();
        foreach (var pattern in Patterns)
        {
            foreach (Match match in pattern.Matches(text))
            {
                var start = match.Index;
                var end = match.Index + match.Length;
                if (!FreeBefore(text, start) || !FreeAfter(text, end) || found.Any(f => start < f.End && f.Start < end))
                    continue;
                if (Month(match) is not { } date)
                    continue;
                found.Add((start, end, Label(date.Year, yearOnly ? null : date.Month, english)));
            }
        }
        return found.OrderBy(f => f.Start).ToList();
    }

    /// <summary>Gültiges Datum → (Jahr, Monat oder null, wenn der Monat unklar ist); ungültig → null.</summary>
    private static (int Year, int? Month)? Month(Match match)
    {
        var year = int.Parse(match.Groups["y"].Value, CultureInfo.InvariantCulture);
        if (match.Groups["a"].Success)
        {
            var a = int.Parse(match.Groups["a"].Value, CultureInfo.InvariantCulture);
            var b = int.Parse(match.Groups["b"].Value, CultureInfo.InvariantCulture);
            var dayFirst = Valid(year, b, a);
            var monthFirst = Valid(year, a, b);
            if (dayFirst && monthFirst)
                return a == b ? (year, a) : (year, null);
            return dayFirst ? (year, b) : monthFirst ? (year, a) : null;
        }
        var day = int.Parse(match.Groups["d"].Value, CultureInfo.InvariantCulture);
        var month = match.Groups["m"].Success
            ? int.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture)
            : MonthNumber(match.Groups["mn"].Value);
        return Valid(year, month, day) ? (year, month) : null;
    }

    private static int MonthNumber(string name)
    {
        if (name.Equals("jänner", StringComparison.OrdinalIgnoreCase))
            return 1;
        var german = Array.FindIndex(GermanMonths, m => m.Equals(name, StringComparison.OrdinalIgnoreCase));
        return german >= 0 ? german + 1 : Array.FindIndex(EnglishMonths, m => m.Equals(name, StringComparison.OrdinalIgnoreCase)) + 1;
    }

    private static bool Valid(int year, int month, int day) =>
        month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month);

    private static string Label(int year, int? month, bool english) => (month, english) switch
    {
        (null, false) => $"Tag im Jahr {year}",
        (null, true) => $"Day in {year}",
        (_, false) => $"Tag im {GermanMonths[month.Value - 1]} {year}",
        _ => $"Day in {EnglishMonths[month.Value - 1]} {year}",
    };

    private static bool FreeBefore(string text, int start) =>
        start == 0 || !(char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is ':' or '-' or '.' or '/');

    private static bool FreeAfter(string text, int end) =>
        end == text.Length || !(char.IsLetterOrDigit(text[end]) || text[end] is '-' or '/' || (text[end] == '.' && end + 1 < text.Length && char.IsDigit(text[end + 1])));
}
