using System.Text;

namespace Mascoro.Infrastructure.Detection;

/// <summary>
/// Bereinigte Sicht auf den Dokumenttext für die Erkennung — mit Rückrechnung auf den Originaltext.
/// Schutz vor Tarnung (threat-model: Umgehung der Erkennung):
/// <list type="bullet">
/// <item>Unsichtbare Zeichen (Null-Breite-Leerzeichen, weiches Trennzeichen, Wortverbinder …) werden ausgeblendet,
/// sonst würde „max​.mueller@firma.de“ nicht als E-Mail erkannt.</item>
/// <item>Sonder-Leerzeichen (geschützt, schmal …) werden zu normalen Leerzeichen.</item>
/// <item>Vollbreite Zeichen (＠, Ｄ, １ …) werden zu den gewöhnlichen Zeichen (Unicode-Kompatibilitätszerlegung).</item>
/// </list>
/// Fundstellen werden auf den Originaltext zurückgerechnet und umfassen dort auch die ausgeblendeten Zeichen.
/// </summary>
internal sealed class TextView
{
    private readonly string _original;
    private readonly int[] _map;

    private TextView(string original, string text, int[] map)
    {
        _original = original;
        Text = text;
        _map = map;
    }

    public string Text { get; }

    public static TextView Create(string original)
    {
        var text = new StringBuilder(original.Length);
        var map = new List<int>(original.Length);

        for (var i = 0; i < original.Length; i++)
        {
            var c = original[i];
            if (IsInvisible(c))
                continue;

            if (IsSpecialSpace(c))
            {
                text.Append(' ');
                map.Add(i);
            }
            else if (c is >= '！' and <= '～')
            {
                // Vollbreite ASCII-Varianten (＠ → @, １ → 1, Ａ → A)
                text.Append((char)(c - 0xFEE0));
                map.Add(i);
            }
            else if (c is '﹫')
            {
                text.Append('@');
                map.Add(i);
            }
            else
            {
                text.Append(c);
                map.Add(i);
            }
        }

        return new TextView(original, text.ToString(), [.. map]);
    }

    /// <summary>Rechnet eine Fundstelle [start, end) der bereinigten Sicht auf den Originaltext um.</summary>
    public (int Start, int End) ToOriginal(int start, int end)
    {
        var originalStart = _map[start];
        var last = _map[end - 1];
        var originalEnd = last + 1;
        if (char.IsHighSurrogate(_original[last]) && originalEnd < _original.Length)
            originalEnd++;
        return (originalStart, originalEnd);
    }

    private static bool IsInvisible(char c) => c is
        '­'   // weiches Trennzeichen
        or '͏' // Combining Grapheme Joiner
        or '؜' // Arabic Letter Mark
        or '᠎' // Mongolischer Vokaltrenner
        or >= '​' and <= '‏' // Null-Breite-Leerzeichen/-Verbinder, Richtungsmarken
        or >= '‪' and <= '‮' // Richtungssteuerung
        or >= '⁠' and <= '⁤' // Wortverbinder, unsichtbare Operatoren
        or >= '⁦' and <= '⁩'
        or '﻿'; // Byte-Order-Mark / Null-Breite-Leerzeichen

    private static bool IsSpecialSpace(char c) => c is
        ' ' or ' ' or >= ' ' and <= ' ' or ' ' or ' ' or '　' or '\t';
}
