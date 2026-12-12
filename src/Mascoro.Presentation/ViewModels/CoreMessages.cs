using System.Globalization;
using System.Text.RegularExpressions;

namespace Mascoro.Presentation;

/// <summary>
/// Phase 16: Meldungen aus dem Programmkern sind deutsch (Protokolle und Tests lesen sie so). Für die englische Oberfläche
/// werden sie hier übersetzt — über die Tabelle in <c>CoreMessages.English.cs</c>, deren Vollständigkeit ein Test am Quelltext prüft.
/// Eingesetzte Werte (Zahlen, Aktionen, verschachtelte Meldungen) werden mit übersetzt; unbekannte Werte bleiben unverändert.
/// </summary>
internal static partial class CoreMessages
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(1);

    /// <summary>Meldungen mit eingesetzten Werten als Suchmuster: „{0}“ trifft beliebigen Text.</summary>
    private static (Regex Pattern, string English)[]? _withValues;

    // Erst beim ersten Gebrauch bauen: die Tabelle steht in einer anderen Datei derselben Klasse.
    private static (Regex Pattern, string English)[] WithValues => _withValues ??=
        EnglishTemplates.Where(t => t.Key.Contains('{', StringComparison.Ordinal))
            .Select(t => (new Regex("^" + MarkInEscaped().Replace(Regex.Escape(t.Key), m => $"(?<v{m.Groups[1].Value}>.+?)") + "$",
                RegexOptions.CultureInvariant | RegexOptions.Singleline, Limit), t.Value))
            .ToArray();

    [GeneratedRegex(@"\\\{(\d+)\}")]
    private static partial Regex MarkInEscaped();

    [GeneratedRegex(@"^(\d+) (Sekunden?|Minuten?)$")]
    private static partial Regex Duration();

    /// <summary>Englische Fassung einer deutschen Kern-Meldung oder <c>null</c>, wenn sie unbekannt ist.</summary>
    public static string? ToEnglish(string message)
    {
        if (EnglishTemplates.TryGetValue(message, out var english) && !english.Contains('{', StringComparison.Ordinal))
            return english;
        foreach (var (pattern, template) in WithValues)
        {
            var match = pattern.Match(message);
            if (!match.Success)
                continue;
            var values = match.Groups.Cast<Group>().Where(g => g.Name.StartsWith('v')).OrderBy(g => int.Parse(g.Name[1..], CultureInfo.InvariantCulture))
                .Select(g => (object)Part(g.Value)).ToArray();
            return string.Format(CultureInfo.InvariantCulture, template, values);
        }
        return null;
    }

    /// <summary>Ein eingesetzter Wert: bekannter Teil, Zeitangabe, verschachtelte Meldung — sonst unverändert (Zahlen, Dateiformate).</summary>
    private static string Part(string value)
    {
        if (EnglishFragments.TryGetValue(value, out var fragment))
            return fragment;
        var duration = Duration().Match(value);
        if (duration.Success)
        {
            var count = duration.Groups[1].Value;
            var unit = duration.Groups[2].Value.StartsWith("Sekunde", StringComparison.Ordinal) ? "second" : "minute";
            return count == "1" ? $"1 {unit}" : $"{count} {unit}s";
        }
        return ToEnglish(value) ?? value;
    }
}
