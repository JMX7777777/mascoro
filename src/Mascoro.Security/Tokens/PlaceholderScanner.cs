using System.Globalization;
using System.Text;
using Mascoro.Core.Domain;

namespace Mascoro.Security.Tokens;

/// <summary>
/// Phase 15b — findet Platzhalter im Format A (<c>[Person 1 · K7Q2]</c>), auch wenn eine KI, Markdown oder das Kopieren sie
/// verändert hat. Grundlage für Reparatur und Rückwandlung, damit beide genau dasselbe als Platzhalter ansehen.
/// <list type="bullet">
/// <item>Toleriert: fehlende oder andere Klammern (<c>( ) { } 【 】</c>), anderes Trennzeichen (<c>· • - – — | : / ,</c>) oder nur
///       Leerraum, Zeilenumbrüche, Null-Breite- und weiche Trennzeichen, Markdown-Zeichen (<c>\ * `</c>), breite Zeichen,
///       Groß-/Kleinschreibung, kein Leerzeichen zwischen Bezeichnung und Nummer.</item>
/// <item>Die Bezeichnung muss <b>genau</b> eine aus <see cref="PlaceholderFormat.AllLabels"/> sein (nicht übersetzt, nicht gebeugt).
///       Ohne Code zählt eine Stelle nur in Klammern (<c>[Person 1]</c>) — „Person 1“ im Fließtext kann normale Sprache sein.</item>
/// <item>Ohne Klammern braucht es ein deutliches Trennzeichen (<c>· • |</c>) — sonst wäre „Person 1 sagt“ ein Platzhalter mit Code „SAGT“.</item>
/// <item><see cref="Analysis.Suspicious"/>: Reste wie <c>[Persona 1 · K7Q2]</c> oder <c>[Person 1 · K7</c> — keine Reparatur, aber
///       die Rückwandlung bricht ab, statt sie still im Text zu lassen.</item>
/// <item>Handgeschrieben statt Regex, jede Stelle wird höchstens <see cref="Window"/> Zeichen weit gelesen → linear (kein ReDoS).</item>
/// </list>
/// </summary>
internal static class PlaceholderScanner
{
    private const int Window = 120;
    private const int MaxBracketLookBack = 4;
    private const string Separators = "·•‧∙-‐‑‒–—|:/,";
    /// <summary>Ohne Klammern nur diese Trennzeichen: „Person 1 sagt“ oder „Person 1: Herr …“ ist normale Sprache.</summary>
    private const string StrongSeparators = "·•‧∙|";
    private const string OpenBrackets = "[({【";
    private const string CloseBrackets = "])}】";

    /// <summary>Eine gefundene Stelle im Originaltext. <paramref name="Code"/> ist <c>null</c>, wenn die KI ihn entfernt hat.</summary>
    internal sealed record Candidate(int Start, int End, EntityType Type, string Label, int Number, string? Code, bool Bracketed)
    {
        public string Canonical(string code) => PlaceholderFormat.Create(Label, Number, code);
    }

    /// <summary>Verdächtiger Rest (Bereich im Originaltext, höchstens ein paar Dutzend Zeichen — enthält nur KI-Text, keine Originale).</summary>
    internal sealed record Suspect(int Start, int End);

    internal sealed record Analysis(IReadOnlyList<Candidate> Candidates, IReadOnlyList<Suspect> Suspicious);

    private static readonly HashSet<string> KnownLabels = new(PlaceholderFormat.AllLabels, StringComparer.OrdinalIgnoreCase);

    /// <summary>Feste Bezeichnungen beider Sprachen (Phase 16), längste zuerst.</summary>
    private static readonly (string Label, EntityType Type)[] Labels =
        PlaceholderFormat.AllLabels.Select(l => (l, PlaceholderFormat.TypeOfLabel(l)!.Value)).OrderByDescending(l => l.l.Length).ToArray();

    public static Analysis Analyze(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var folded = Fold(text, out var map);
        var candidates = new List<Candidate>();
        var taken = new bool[folded.Length + 1];

        // Phase 15e: Bezeichnungen aus Branchenpaketen („Aktenzeichen“) kennt die tolerante Suche nicht. Sie zählen nur in
        // exakter Form — verändert die KI sie, wird nichts erraten (die Stelle bleibt verdächtig, die Rückwandlung bricht ab).
        var exact = PlaceholderFormat.Canonical.Matches(text)
            .Where(m => !KnownLabels.Contains(m.Groups["label"].Value))
            .Select(m => (Start: m.Index, End: m.Index + m.Length, Match: m))
            .ToList();
        foreach (var (start, end, m) in exact)
        {
            candidates.Add(new Candidate(start, end, EntityType.Unknown, m.Groups["label"].Value,
                int.Parse(m.Groups["number"].Value, CultureInfo.InvariantCulture), m.Groups["code"].Value, Bracketed: true));
        }
        // map ist aufsteigend: je Treffer ab dem ersten passenden Index belegen — linear statt Textlänge × Treffer.
        var cursor = 0;
        foreach (var (start, end, _) in exact)
        {
            while (cursor < folded.Length && map[cursor] < start)
                cursor++;
            for (; cursor < folded.Length && map[cursor] < end; cursor++)
                taken[cursor] = true;
        }

        for (var i = 0; i < folded.Length; i++)
        {
            if (taken[i] || !char.IsLetter(folded[i]) || (i > 0 && char.IsLetterOrDigit(folded[i - 1])) || !TryRead(folded, i, out var c))
                continue;
            if (exact.Count > 0 && taken.AsSpan(c.Start, c.End - c.Start).Contains(true))
                continue;
            var start = c.Start;
            // Markdown-Escape „\[“ gehört mit zum Platzhalter, sonst bliebe ein „\“ vor dem Wert stehen.
            var originalStart = map[start];
            if (c.Bracketed && originalStart > 0 && text[originalStart - 1] == '\\')
                originalStart--;
            candidates.Add(c with { Start = originalStart, End = map[c.End - 1] + Length(text, map[c.End - 1]) });
            Array.Fill(taken, true, start, c.End - start);
            i = c.End - 1;
        }

        candidates.Sort((a, b) => a.Start.CompareTo(b.Start));
        return new Analysis(candidates, FindSuspicious(text, folded, map, taken));
    }

    /// <summary>Enthält der Text etwas, das wie ein Platzhalter (mit Code) aussieht? Für die Prüfung von Ausgangsdokumenten.</summary>
    public static bool ContainsPlaceholderLike(string text)
    {
        var analysis = Analyze(text);
        return analysis.Suspicious.Count > 0 || analysis.Candidates.Any(c => c.Code is not null);
    }

    private static int Length(string text, int index) => char.IsHighSurrogate(text[index]) && index + 1 < text.Length ? 2 : 1;

    /// <summary>
    /// Gefaltete Kopie: breite Zeichen → normale (NFKC), Groß-/Kleinschreibung bleibt (Vergleiche ignorieren sie),
    /// Null-Breite-/Formatzeichen und Markdown-Zeichen <c>\ * `</c> entfallen. <paramref name="map"/>: gefaltete → Originalposition.
    /// </summary>
    private static string Fold(string text, out int[] map)
    {
        var result = new StringBuilder(text.Length);
        var positions = new List<int>(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is '\\' or '*' or '`' || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format)
                continue;
            if (c < 0x80 || char.IsSurrogate(c))
            {
                result.Append(c);
                positions.Add(i);
                continue;
            }
            foreach (var n in c.ToString().Normalize(NormalizationForm.FormKC))
            {
                result.Append(n);
                positions.Add(i);
            }
        }
        map = positions.ToArray();
        return result.ToString();
    }

    private static bool TryRead(string s, int labelStart, out Candidate candidate)
    {
        candidate = null!;
        var limit = Math.Min(s.Length, labelStart + Window);
        foreach (var (label, type) in Labels)
        {
            var p = MatchLabel(s, labelStart, limit, label);
            if (p < 0 || (p < limit && char.IsLetter(s[p])))
                continue;   // andere Bezeichnung oder gebeugt/übersetzt („Personen“, „Persona“)

            p = SkipSpace(s, p, limit);
            var numberStart = p;
            while (p < limit && p - numberStart < 6 && char.IsAsciiDigit(s[p]))
                p++;
            var digits = p - numberStart;
            if (digits is 0 or > 5 || s[numberStart] == '0' || (p < limit && char.IsAsciiDigit(s[p])))
                return false;
            var number = int.Parse(s.AsSpan(numberStart, digits), CultureInfo.InvariantCulture);
            var afterNumber = p;

            var open = FindOpenBracket(s, labelStart);
            var code = ReadCode(s, afterNumber, limit, open >= 0, out var afterCode);
            var end = code is null ? afterNumber : afterCode;
            var q = SkipSpace(s, end, limit);
            var closed = q < limit && CloseBrackets.Contains(s[q]);
            var bracketed = open >= 0 && closed;
            if (code is null && !bracketed)
                return false;   // „Person 1“ im Fließtext ist kein Platzhalter
            if (closed && (open >= 0 || code is not null))
                end = q + 1;

            candidate = new Candidate(open >= 0 && closed ? open : labelStart, end, type, label, number, code, bracketed);
            return true;
        }
        return false;
    }

    /// <summary>Position hinter der Bezeichnung oder −1. Leerzeichen in der Bezeichnung passen auf Leerraum, Bindestriche auf jeden Strich.</summary>
    private static int MatchLabel(string s, int p, int limit, string label)
    {
        foreach (var expected in label)
        {
            if (expected == ' ')
            {
                if (p >= limit || !char.IsWhiteSpace(s[p]))
                    return -1;
                p = SkipSpace(s, p, limit);
                continue;
            }
            if (p >= limit)
                return -1;
            var actual = s[p];
            var same = expected == '-'
                ? CharUnicodeInfo.GetUnicodeCategory(actual) == UnicodeCategory.DashPunctuation
                : char.ToUpperInvariant(actual) == char.ToUpperInvariant(expected);
            if (!same)
                return -1;
            p++;
        }
        return p;
    }

    /// <summary>Trennzeichen (oder nur Leerraum) und genau 4 Zeichen aus dem Code-Alphabet (Groß/klein egal), danach kein Buchstabe/Ziffer.</summary>
    private static string? ReadCode(string s, int p, int limit, bool opened, out int end)
    {
        end = p;
        var q = SkipSpace(s, p, limit);
        var hadSpace = q > p;
        var strong = false;
        if (q < limit && Separators.Contains(s[q]))
        {
            strong = StrongSeparators.Contains(s[q]);
            q = SkipSpace(s, q + 1, limit);
            hadSpace = true;
        }
        if (!hadSpace || (!opened && !strong) || q + PlaceholderFormat.CodeLength > limit)
            return null;
        var code = s.Substring(q, PlaceholderFormat.CodeLength).ToUpperInvariant();
        if (!code.All(PlaceholderFormat.CodeAlphabet.Contains))
            return null;
        var after = q + PlaceholderFormat.CodeLength;
        if (after < s.Length && char.IsLetterOrDigit(s[after]))
            return null;
        end = after;
        return code;
    }

    private static int FindOpenBracket(string s, int labelStart)
    {
        for (var p = labelStart - 1; p >= 0 && labelStart - p <= MaxBracketLookBack; p--)
        {
            if (OpenBrackets.Contains(s[p]))
                return p;
            if (!char.IsWhiteSpace(s[p]))
                return -1;
        }
        return -1;
    }

    /// <summary>
    /// Steht zwischen <paramref name="from"/> und <paramref name="to"/> (exklusiv) „Wort [Wort] Nummer“ oder eine bekannte Bezeichnung
    /// mit optionaler Nummer? <paramref name="known"/>: Die Bezeichnung ist eine aus <see cref="PlaceholderFormat.AllLabels"/>.
    /// </summary>
    private static bool LabelBefore(string s, int from, int to, out bool known)
    {
        var p = SkipSpace(s, from, to);
        var labelStart = p;
        known = false;
        foreach (var (label, _) in Labels)
        {
            var end = MatchLabel(s, labelStart, to, label);
            if (end >= 0 && (end >= to || !char.IsLetter(s[end])))
            {
                known = true;
                p = end;
                break;
            }
        }
        if (!known)
        {
            for (var word = 0; word < 2; word++)
            {
                var wordStart = p;
                while (p < to && (char.IsLetter(s[p]) || (p > wordStart && s[p] == '-')))
                    p++;
                if (p - wordStart < 2)
                {
                    if (word == 0)
                        return false;
                    p = wordStart;
                    break;
                }
                var next = SkipSpace(s, p, to);
                if (next >= to || !char.IsLetter(s[next]))
                    break;
                p = next;
            }
        }
        p = SkipSpace(s, p, to);
        var digits = p;
        while (p < to && char.IsAsciiDigit(s[p]))
            p++;
        var hasNumber = p > digits;
        p = SkipSpace(s, p, to);
        return p == to && (hasNumber || known);
    }

    private static int SkipSpace(string s, int p, int limit)
    {
        while (p < limit && char.IsWhiteSpace(s[p]))
            p++;
        return p;
    }

    /// <summary>
    /// Reste, die wie ein Platzhalter enden: Ziffer oder Buchstabe, Trennpunkt (<c>·</c> oder <c>•</c>), 2–4 Code-Zeichen, dann
    /// schließende Klammer oder Textende — z. B. <c>[Persona 1 · K7Q2]</c>, <c>[Person · K7Q2]</c>, <c>[Person 1 · K7</c>.
    /// Normaler Text wie <c>[Quelle 3 · Seite 4]</c> fällt nicht darunter (nach „Seit“ folgt ein Buchstabe). Geht der Text nach dem
    /// Rest weiter („[Person 1 · K7 ok“), zählt er nur, wenn die Klammer mit einer bekannten Bezeichnung beginnt.
    /// </summary>
    private static List<Suspect> FindSuspicious(string text, string s, int[] map, bool[] taken)
    {
        var found = new List<Suspect>();
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] is not ('·' or '•') || taken[i])
                continue;
            var before = i - 1;
            while (before >= 0 && char.IsWhiteSpace(s[before]))
                before--;
            if (before < 0 || !char.IsLetterOrDigit(s[before]))
                continue;
            var p = SkipSpace(s, i + 1, Math.Min(s.Length, i + 1 + Window));
            var codeStart = p;
            while (p < s.Length && p - codeStart <= PlaceholderFormat.CodeLength && char.IsAsciiLetterOrDigit(s[p]))
                p++;
            var length = p - codeStart;
            if (length is < 2 or > 4)
                continue;
            var q = SkipSpace(s, p, Math.Min(s.Length, p + Window));
            var start = -1;
            for (var b = before; b >= 0 && before - b < 40; b--)
            {
                if (OpenBrackets.Contains(s[b]))
                {
                    start = b;
                    break;
                }
            }
            if (start < 0)
                continue;   // ohne öffnende Klammer: „Preis 5 · 10“ am Textende ist normaler Text
            // Vor dem Punkt muss eine Bezeichnung stehen: Wort (≥ 2 Buchstaben) mit Nummer oder eine bekannte Bezeichnung —
            // sonst wäre die Einheit „m³/(h·km)“ ein Rest (Messkatalog, Phase 15b gefunden).
            if (!LabelBefore(s, start + 1, before + 1, out var known))
                continue;
            // Endet der Rest nicht an Klammer/Textende („[Person 1 · K7 ok“), zählt er nur mit bekannter Bezeichnung vorn.
            if (q < s.Length && !CloseBrackets.Contains(s[q]) && !known)
                continue;
            var end = q < s.Length ? q : p - 1;
            found.Add(new Suspect(map[start], map[end] + Length(text, map[end])));
            i = end;
        }
        return found;
    }
}
