using System.Text.RegularExpressions;
using Mascoro.Core.Domain;

namespace Mascoro.Infrastructure.Detection;

/// <summary>
/// Erkenner „Stichwort + Kennung“: z. B. „Kundennummer: 100234567“, „Zähler-Nr. 12345678“, „Strang S 17“.
/// Gemeldet wird nur die Kennung (das Stichwort bleibt für die KI lesbar).
/// </summary>
internal static class Labelled
{
    /// <param name="labels">Stichwörter als Muster-Alternativen (ohne Gruppen).</param>
    /// <param name="value">Muster der Kennung; Standard: <see cref="Patterns.Identifier"/>.</param>
    /// <param name="requireDigit">Kennung muss eine Ziffer enthalten (sonst z. B. „Kundennummer bitte angeben“).</param>
    public static Recognizer Create(
        EntityType type, string labels, string? value = null, bool requireDigit = true,
        Func<string, bool>? acceptValue = null, int strength = 2)
    {
        var regex = Patterns.Create(
            @"(?<![\p{L}\p{N}])(?:" + labels + @")(?:\s?(?:Nr\.?|-Nr\.?|-?ID|Nummer))?\s*[:.#]?\s*(?<value>(?-i:" +
            (value ?? Patterns.Identifier) + "))",
            RegexOptions.IgnoreCase);

        return new PatternRecognizer(type, regex, m =>
        {
            var v = m.Groups["value"].Value;
            return (!requireDigit || Patterns.HasDigit(v)) && (acceptValue?.Invoke(v) ?? true);
        }, strength);
    }
}
