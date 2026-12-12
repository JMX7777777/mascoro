using System.Text.RegularExpressions;
using Mascoro.Core.Domain;

namespace Mascoro.Infrastructure.Detection.Dsgvo;

/// <summary>
/// Regelbasierte Namenserkennung (ohne KI-Modell — das folgt in Phase 8):
/// <list type="number">
/// <item>Anrede: „Herr/Frau/Familie [Dr.] Name“</item>
/// <item>Stichwort mit Doppelpunkt: „Prüfer: K. Zimmermann“, „Teilnehmer: A, B und C“, „Kunde: Weber, Klaus“, „gez. …“</item>
/// <item>Grußformel + Namenszeile: „Mit freundlichen Grüßen\nSabine Kowalski“</item>
/// <item>Begrüßung: „Hallo Markus,“</item>
/// <item>Bekannter Vorname (+ weitere Vornamen) + Nachname: „Hans Peter Lorenz“, auch ein einzelner Vorname</item>
/// <item>Folgeerwähnungen: Ist „Herr Brandt“ erkannt, ist auch ein späteres „Brandt“ ein Name.</item>
/// </list>
/// </summary>
internal sealed class PersonRecognizer : Recognizer
{
    /// <summary>Name = „Müller“, Upper = „MÜLLER“ (nur in Stichwort-/Anredezusammenhang), Initial = „M.“</summary>
    private enum Kind { Name, Upper, Initial }

    private readonly record struct Token(int Start, int End, string Value, Kind Kind);

    private static readonly Regex Tokens = Patterns.Create(
        @"(?<![\p{L}\p{N}'’-])(?:(?<name>\p{Lu}[\p{Ll}\p{Lo}]+(?:-\p{Lu}[\p{Ll}\p{Lo}]+)?)(?![\p{L}\p{N}]|-\p{L})" +
        @"|(?<upper>\p{Lu}{2,}(?:-\p{Lu}{2,})?)(?![\p{L}\p{N}]|-\p{L})|\p{Lu}\.(?!\p{L}))");

    private static readonly HashSet<string> Titles = new(StringComparer.Ordinal) { "Dr", "Prof", "Dipl", "Ing", "Mag", "Med" };

    /// <summary>Phase 17: englische Titel ohne Punkt („Dr Okafor“, „Prof Marsh“) — im Englischen üblich.</summary>
    private static readonly HashSet<string> TitlesWithoutDot = new(StringComparer.Ordinal) { "Dr", "Prof" };

    /// <summary>Anreden innerhalb von Listen („Teilnehmer: Hr. Pfeiffer, Frau Albers“) — kein Teil des Namens.</summary>
    private static readonly HashSet<string> Salutations = new(StringComparer.Ordinal) { "Herr", "Herrn", "Frau", "Familie", "Mr", "Mrs", "Ms", "Miss", "Mx" };

    private static readonly HashSet<string> AbbreviatedSalutations = new(StringComparer.Ordinal) { "Hr", "Fr", "Fam" };

    private static readonly Regex Salutation = Patterns.Create(
        @"(?<![\p{L}])(?:Herrn?|Frau|Hr\.|Fr\.|Familie|Fam\.|Mrs?\.?|Ms\.?|Miss|Mx\.?|Dr\.?(?=[ \t]+\p{Lu}))[ \t]+");

    private static readonly Regex ColonLabel = Patterns.Create(
        @"(?<![\p{L}])(?i:(?:Prüfer|Antragsteller|Anmelder|Besteller|Ersteller|Sachverständige[rn]?|Ansprechpartner|Ansprechperson|Kontaktperson|Kontakt|Bearbeiter" +
        @"|Sachbearbeiter|Verfasser|Autor|Melder|Monteur|Techniker|Netzmeister|Bauleiter|Projektleiter|Leiter|Kunde|Kundin" +
        @"|Mieter|Vermieter|Eigentümer|Auftraggeber|Teilnehmer|Teilnehmende|Anwesend|Anwesende|Name|Vorname|Nachname" +
        @"|Unterschrift|Unterzeichner|Absender|Empfänger|Von|An|Cc|CC|cc|Bcc|Verteiler|Zeuge|Zeugin|Ableser|Fahrer" +
        @"|Erstellt von|Geprüft von|Freigegeben von|Verantwortlich|Verantwortlicher" +
        // Phase 17: englische Stichwörter
        @"|Contact(?: person)?|Prepared by|Written by|Approved by|Checked by|Reported by|Requested by|Signed|Signed by|Customer|Client" +
        @"|Tenant|Landlord|Owner|Attendees|Present|Participants|Witness|Engineer|Technician|Inspector|Applicant|Claimant|Author" +
        @"|From|Sender|Recipient|Account holder|Full name|First name|Surname|Last name)(?:in|innen|en)?[ \t]*:" +
        @"|gez\.|i\.[ ]?A\.|i\.[ ]?V\.|ppa\.)[ \t]*");

    private static readonly Regex Closing = Patterns.Create(
        @"(?:Mit (?:freundlichen|besten|herzlichen|kollegialen|freundlichem) Gr(?:ü|ue)(?:ß|ss)(?:en)?|Freundliche Grüße|Viele Grüße" +
        @"|Beste Grüße|Herzliche Grüße|Schöne Grüße|Liebe Grüße|Gruß|Grüße|MfG|LG|VG" +
        @"|Kind regards|Best regards|Warm regards|Regards|Yours sincerely|Yours faithfully|Yours truly|Many thanks|Thanks|Best wishes|Cheers)" +
        @"[ \t]*,?[ \t]*\r?\n[ \t]*" +
        @"(?:(?:i\.[ ]?A\.|i\.[ ]?V\.|ppa\.)[ \t]*)?");

    private static readonly Regex Greeting = Patterns.Create(
        @"(?<![\p{L}])(?:Hallo|Hi|Moin|Servus|Liebe|Lieber|Liebes|Guten Morgen|Guten Tag|Hello|Hey|Dear|Good morning|Good afternoon)[ \t]+");

    public override IEnumerable<Candidate> Find(string text, CancellationToken cancellationToken)
    {
        var tokens = Tokens.Matches(text)
            .Select(m => m.Groups["name"].Success ? new Token(m.Index, m.Index + m.Length, m.Value, Kind.Name)
                : m.Groups["upper"].Success ? new Token(m.Index, m.Index + m.Length, TitleCase(m.Value), Kind.Upper)
                : new Token(m.Index, m.Index + m.Length, m.Value.TrimEnd('.'), Kind.Initial))
            .ToList();
        var starts = tokens.Select(t => t.Start).ToArray();
        var found = new List<Candidate>();

        void Add(int first, int last, int strength) =>
            found.Add(new Candidate(EntityType.Person, tokens[first].Start, tokens[last].End, strength));

        int TokenAt(int position)
        {
            var i = Array.BinarySearch(starts, position);
            return i >= 0 ? i : -1;
        }

        // 1. Anrede
        foreach (Match m in Salutation.Matches(text))
        {
            var i = SkipTitles(text, tokens, TokenAt(m.Index + m.Length));
            var end = ParseName(text, tokens, i, strong: false);
            if (end >= 0)
                Add(i, end, 3);
        }
        cancellationToken.ThrowIfCancellationRequested();

        // 2. Stichwort mit Doppelpunkt, auch Listen
        foreach (Match m in ColonLabel.Matches(text))
            ParseList(text, tokens, TokenAt(m.Index + m.Length), Add);
        cancellationToken.ThrowIfCancellationRequested();

        // 3. Grußformel + Namenszeile (der Name muss allein in der Zeile stehen)
        foreach (Match m in Closing.Matches(text))
        {
            var i = SkipTitles(text, tokens, TokenAt(m.Index + m.Length));
            var end = ParseName(text, tokens, i, strong: true);
            if (end >= 0 && RestOfLineIsEmpty(text, tokens[end].End))
                Add(i, end, 3);
        }

        // 4. Begrüßung „Hallo Markus,“
        foreach (Match m in Greeting.Matches(text))
        {
            var i = TokenAt(m.Index + m.Length);
            if (i < 0 || tokens[i].Kind != Kind.Name || PersonNames.NotASurname.Contains(tokens[i].Value))
                continue;
            if (PersonNames.IsFirstName(tokens[i].Value))
            {
                Add(i, ParseName(text, tokens, i, strong: false), 2);
            }
            else if (!PersonNames.NotAGreetingName.Contains(tokens[i].Value)
                     && tokens[i].End < text.Length && text[tokens[i].End] is ',' or '!' or '\n' or '\r')
            {
                Add(i, i, 2);
            }
        }
        cancellationToken.ThrowIfCancellationRequested();

        // 5. Vornamen-Ketten
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind != Kind.Name || !PersonNames.IsFirstName(tokens[i].Value))
                continue;

            var end = i;
            // Großbuchstaben-Wörter (Abkürzungen wie „DVGW“) zählen hier nicht — nur in Stichwort-Zusammenhang.
            while (Adjacent(text, tokens, end) && tokens[end + 1].Kind == Kind.Name && PersonNames.IsFirstName(tokens[end + 1].Value))
                end++;

            var hasSurname = Adjacent(text, tokens, end) && tokens[end + 1].Kind == Kind.Name && IsSurnameCandidate(tokens[end + 1].Value);
            if (hasSurname)
                end++;

            var firstNamesOnly = tokens.Skip(i).Take(hasSurname ? end - i : end - i + 1);
            var allAmbiguous = firstNamesOnly.All(t => PersonNames.IsAmbiguous(t.Value));
            if (allAmbiguous && !(hasSurname && PersonNames.Surnames.Contains(tokens[end].Value)))
                continue;

            Add(i, end, 1);
            i = end;
        }

        // 6. Folgeerwähnungen bereits erkannter Nachnamen
        var known = found
            .SelectMany(c => tokens.Where(t => t.Start >= c.Start && t.End <= c.End && t.Kind != Kind.Initial))
            .Select(t => t.Value)
            .Where(v => v.Length >= 3 && !PersonNames.NotASurname.Contains(v)
                        && (!PersonNames.FirstNames.Contains(v) || PersonNames.Surnames.Contains(v)))
            .ToHashSet(StringComparer.Ordinal);
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind == Kind.Name && known.Contains(tokens[i].Value))
                Add(i, i, 1);
        }

        // 7. Allein stehender, eindeutiger Nachname („Rücksprache mit Kowalczyk“) — nicht bei Wörtern wie Koch/Bauer
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind == Kind.Name && PersonNames.IsDistinctiveSurname(tokens[i].Value))
                Add(i, i, 1);
        }

        return found;
    }

    private static bool IsSurnameCandidate(string token) => !PersonNames.NotASurname.Contains(token);

    private static string TitleCase(string upper) =>
        string.Join('-', upper.Split('-').Select(p => p[..1] + p[1..].ToLowerInvariant()));

    /// <summary>Folgt das nächste Wort direkt (nur Leerzeichen dazwischen, gleiche Zeile)?</summary>
    private static bool Adjacent(string text, List<Token> tokens, int i)
    {
        if (i < 0 || i + 1 >= tokens.Count || tokens[i + 1].Kind == Kind.Initial)
            return false;
        var gap = tokens[i + 1].Start - tokens[i].End;
        return gap is >= 1 and <= 2 && text.AsSpan(tokens[i].End, gap).Trim(' ').IsEmpty;
    }

    private static int SkipTitles(string text, List<Token> tokens, int i)
    {
        while (i >= 0 && i < tokens.Count && Titles.Contains(tokens[i].Value)
               && tokens[i].End < text.Length
               && (text[tokens[i].End] == '.' || (TitlesWithoutDot.Contains(tokens[i].Value) && text[tokens[i].End] == ' ')))
        {
            i = i + 1 < tokens.Count && tokens[i + 1].Start - tokens[i].End <= 3 ? i + 1 : -1;
        }
        return i < tokens.Count ? i : -1;
    }

    /// <summary>
    /// Liest einen Namen ab Token <paramref name="i"/>. Liefert das letzte Token oder −1.
    /// strong (Stichwort/Grußformel): bis zu drei beliebige großgeschriebene Wörter.
    /// sonst (Anrede): weiter nur, solange das bisherige Wort ein Vorname oder das nächste ein bekannter Nachname ist.
    /// </summary>
    private static int ParseName(string text, List<Token> tokens, int i, bool strong)
    {
        if (i < 0 || i >= tokens.Count)
            return -1;

        if (tokens[i].Kind == Kind.Initial)
        {
            var gap = i + 1 < tokens.Count ? tokens[i + 1].Start - tokens[i].End : int.MaxValue;
            return gap <= 1 && tokens[i + 1].Kind != Kind.Initial && IsSurnameCandidate(tokens[i + 1].Value) ? i + 1 : -1;
        }

        if (!IsSurnameCandidate(tokens[i].Value))
            return -1;

        var end = i;
        while (end - i < 2 && Adjacent(text, tokens, end) && IsSurnameCandidate(tokens[end + 1].Value)
               && (strong || PersonNames.IsFirstName(tokens[end].Value) || PersonNames.Surnames.Contains(tokens[end + 1].Value)))
        {
            end++;
        }
        return end;
    }

    /// <summary>Namensliste hinter einem Stichwort: „A, B und C“, „A; B“, sowie „Nachname, Vorname“.</summary>
    private static void ParseList(string text, List<Token> tokens, int i, Action<int, int, int> add)
    {
        var first = true;
        while (true)
        {
            var salutation = false;
            while (i >= 0 && i < tokens.Count && IsSalutation(text, tokens[i]))
            {
                salutation = true;
                i = i + 1 < tokens.Count && tokens[i + 1].Start - tokens[i].End <= 3 ? i + 1 : -1;
            }
            i = SkipTitles(text, tokens, i);
            if (i < 0)
                return;
            if (!first && !salutation && !(PersonNames.IsFirstName(tokens[i].Value) || tokens[i].Kind == Kind.Initial))
                return;

            var end = ParseName(text, tokens, i, strong: true);
            if (end < 0)
                return;

            var separator = end + 1 < tokens.Count ? Separator(text, tokens[end].End, tokens[end + 1].Start) : null;

            // „Weber, Klaus“: einzelnes Wort, Komma, Vorname, danach kein weiterer Name
            if (end == i && separator == "," && PersonNames.IsFirstName(tokens[end + 1].Value) && !Adjacent(text, tokens, end + 1))
            {
                add(i, end + 1, 3);
                i = end + 2;
                if (i >= tokens.Count || Separator(text, tokens[end + 1].End, tokens[i].Start) is null)
                    return;
                first = false;
                continue;
            }

            add(i, end, 3);
            if (separator is null)
                return;
            i = end + 1;
            first = false;
        }
    }

    private static bool IsSalutation(string text, Token token) =>
        Salutations.Contains(token.Value)
        || (AbbreviatedSalutations.Contains(token.Value) && token.End < text.Length && text[token.End] == '.');

    private static string? Separator(string text, int from, int to)
    {
        var gap = text.AsSpan(from, to - from).Trim();
        return gap switch
        {
            "," => ",",
            ";" => ";",
            "und" or "&" or "sowie" or "and" => "und",
            _ => null,
        };
    }

    private static bool RestOfLineIsEmpty(string text, int from)
    {
        for (var i = from; i < text.Length && text[i] is not '\n' and not '\r'; i++)
        {
            if (!char.IsWhiteSpace(text[i]) && text[i] is not ',')
                return false;
        }
        return true;
    }
}
