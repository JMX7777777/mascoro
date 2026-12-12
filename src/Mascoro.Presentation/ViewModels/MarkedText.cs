using System.Text.RegularExpressions;
using Mascoro.Core.Domain;

namespace Mascoro.Presentation;

/// <summary>
/// Ein Stück Text im Prüfen-Schritt (Phase 15c). <see cref="Label"/> ≠ <c>null</c> = Markierung („Person 1“, ohne Code);
/// <see cref="Original"/> = was dahinter steckt (nur auf dem Bildschirm des Bearbeiters, beim Überfahren mit der Maus).
/// </summary>
public sealed record TextSegment(string Text, string? Label, string? Original)
{
    public bool IsMark => Label is not null;
}

/// <summary>Zerlegt einen geschützten Text in normale Stücke und Markierungen.</summary>
public static class MarkedText
{
    /// <param name="originals">
    /// Platzhalter → Original. Nur Platzhalter, die hier stehen, werden Markierungen (alles andere bleibt Text, auch wenn es so
    /// aussieht). <c>null</c> = gesperrte Vorschau: jeder Platzhalter im Format A ist eine Markierung, ohne Original — der Tresor
    /// nimmt nie Texte an, die schon Platzhalter enthalten, also stammen sie alle von Mascoro.
    /// </param>
    public static IReadOnlyList<TextSegment> Split(string text, IReadOnlyDictionary<string, string>? originals)
    {
        ArgumentNullException.ThrowIfNull(text);
        var segments = new List<TextSegment>();
        var position = 0;
        foreach (Match match in PlaceholderFormat.Canonical.Matches(text))
        {
            string? original = null;
            if (originals is not null && !originals.TryGetValue(match.Value, out original))
                continue;
            if (match.Index > position)
                segments.Add(new TextSegment(text[position..match.Index], null, null));
            segments.Add(new TextSegment(match.Value, $"{match.Groups["label"].Value} {match.Groups["number"].Value}", original));
            position = match.Index + match.Length;
        }
        if (position < text.Length)
            segments.Add(new TextSegment(text[position..], null, null));
        return segments;
    }
}
