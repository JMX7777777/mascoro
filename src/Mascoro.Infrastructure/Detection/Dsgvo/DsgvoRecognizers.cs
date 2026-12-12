using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Mascoro.Core.Domain;
using PhoneNumbers;

namespace Mascoro.Infrastructure.Detection.Dsgvo;

/// <summary>Erkenner für personenbezogene Daten (DSGVO Art. 4 Nr. 1) außer Namen.</summary>
internal static class DsgvoRecognizers
{
    // ── E-Mail ────────────────────────────────────────────────────────────────────
    private static readonly Recognizer Email = new PatternRecognizer(EntityType.Email, Patterns.Create(
        @"(?<![\p{L}\p{N}._%+-])[\p{L}\p{N}](?:[\p{L}\p{N}._%+-]{0,63})@(?:[\p{L}\p{N}](?:[\p{L}\p{N}-]{0,61}[\p{L}\p{N}])?\.)+\p{L}{2,24}(?![\p{L}\p{N}])"));

    /// <summary>„anna.lehmann [at] firma [dot] de“, „max (at) firma.de“</summary>
    private static readonly Recognizer ObfuscatedEmail = new PatternRecognizer(EntityType.Email, Patterns.Create(
        @"(?<![\p{L}\p{N}._%+-])[\p{L}\p{N}][\p{L}\p{N}._%+-]{0,63}\s?[\[(]\s?(?:at|AT|ät)\s?[\])]\s?" +
        @"[\p{L}\p{N}-]{1,63}(?:(?:\s?[\[(]\s?(?:dot|DOT|punkt|Punkt)\s?[\])]\s?|\.)[\p{L}\p{N}-]{1,63})+"));

    // ── Steuer ────────────────────────────────────────────────────────────────────
    private static readonly Recognizer TaxIdLabelled = Labelled.Create(EntityType.TaxId,
        @"Steuer-?ID|Steuer-?Identifikationsnummer|Steueridentifikationsnummer|Identifikationsnummer|IdNr\.?|TIN",
        value: @"\d{2} ?\d{3} ?\d{3} ?\d{3}(?!\d)", strength: 3);

    private static readonly Recognizer TaxNumberLabelled = Labelled.Create(EntityType.TaxId,
        @"Steuernummer|Steuer-Nr\.?|St\.?-?Nr\.?|StNr\.?",
        value: @"\d{2,3}/\d{3,4}/\d{4,5}|\d{13}(?!\d)", strength: 3);

    private static readonly Recognizer VatIdLabelled = Labelled.Create(EntityType.TaxId,
        @"USt-?Id(?:Nr)?\.?|USt-?ID-?Nr\.?|Umsatzsteuer-?Identifikationsnummer|Umsatzsteuer-?ID|VAT(?:\sID)?",
        value: @"[A-Z]{2}[A-Z0-9]{8,12}(?![A-Za-z0-9])", strength: 3);

    // ── Sozialversicherung ────────────────────────────────────────────────────────
    private const string PensionPattern = @"\d{2} ?\d{6} ?[A-Z] ?\d{3}(?!\d)";

    private static readonly Recognizer PensionNumber = new PatternRecognizer(EntityType.SocialSecurity,
        Patterns.Create(@"(?<![\p{L}\p{N}])" + PensionPattern), m => Checksums.IsValidPensionInsuranceNumber(m.Value), 2);

    private static readonly Recognizer PensionNumberLabelled = Labelled.Create(EntityType.SocialSecurity,
        @"Rentenversicherungsnummer|Sozialversicherungsnummer|Versicherungsnummer|SV-?Nr\.?|RV-?Nr\.?|SVNR",
        value: PensionPattern, strength: 3);

    // ── Geburtsdatum ─────────────────────────────────────────────────────────────
    private static readonly Recognizer DateOfBirth = new PatternRecognizer(EntityType.DateOfBirth, Patterns.Create(
        @"(?:(?<![\p{L}])(?:geb\.|geboren(?:\s(?:am|den))?|Geburtsdatum|Geb\.-?Datum|Geburtstag|DOB|date of birth)\s*:?\s*|\*\s?)" +
        "(?<value>" + Patterns.Date + ")", RegexOptions.IgnoreCase), strength: 3);

    /// <summary>Alter und Jahrgang sind Merkmale zur Wiedererkennung: „(81 Jahre)“, „Jahrgang 1958“, „52-jährige“.</summary>
    private static readonly Recognizer AgeOrBirthYear = new PatternRecognizer(EntityType.DateOfBirth, Patterns.Create(
        @"\(\s?(?<value>\d{1,3})\s?(?:Jahre|J\.)\s?\)" +
        @"|(?<![\p{N}])(?<value>\d{1,3})\s?Jahre\salt" +
        @"|im\sAlter\svon\s(?<value>\d{1,3})(?!\d)" +
        @"|(?<![\p{N}])(?<value>\d{1,3})-?jährige[rnms]?(?![\p{L}])" +
        @"|(?<![\p{L}])(?:Jahrgang|Jg\.)\s?(?<value>(?:19|20)\d{2})(?!\d)"), strength: 2);

    // ── IP-Adressen ──────────────────────────────────────────────────────────────
    private static readonly Regex IpV4 = Patterns.Create(
        @"(?<![\d.])(?:(?:25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)\.){3}(?:25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)(?!\d|\.\d)");

    private static readonly Regex IpV6Candidate = Patterns.Create(
        @"(?<![\p{L}\p{N}:])(?:[0-9A-Fa-f]{0,4}:){2,7}[0-9A-Fa-f]{0,4}(?![\p{L}\p{N}:])");

    private static bool IsIpV6(Match m) =>
        (m.Value.Contains("::", StringComparison.Ordinal) || m.Value.Count(c => c == ':') == 7)
        && m.Value.Any(char.IsAsciiHexDigit)
        && IPAddress.TryParse(m.Value, out var ip) && ip.AddressFamily == AddressFamily.InterNetworkV6;

    // ── Zugangsdaten ─────────────────────────────────────────────────────────────
    /// <summary>
    /// „Passwort: …“, „PIN: …“, „password=…“. Nach Doppelpunkt/Gleichheitszeichen zählt jedes Wort, nach bloßem
    /// Leerzeichen nur eines mit Ziffer oder Sonderzeichen (sonst wäre „Kennwort bitte ändern“ ein Treffer).
    /// </summary>
    private static readonly Recognizer Credential = new PatternRecognizer(EntityType.Credential, Patterns.Create(
        @"(?<![\p{L}])(?:Passwort|Kennwort|Password|Passwd|Pwd|PIN|PUK|Zugangscode|Zugangsdaten|Zugangsschlüssel" +
        @"|WLAN-Schlüssel|WLAN-Passwort|WLAN-Kennwort|WPA-Schlüssel|API-?Key|API-?Schlüssel|Secret|Token|Geheimwort|Login-Passwort" +
        @"|Wi-?Fi\spassword|Passcode|pw|User\s?name|User|Login)" + // Phase 17: englische Stichwörter
        @"(?:\s+(?:is|was|lautet|ist))?(?:(?<sep>\s*[:=]\s*)|\s+)(?<value>[^\s,;]+?)(?=[.,;)]?(?:\s|$))", RegexOptions.IgnoreCase),
        m => m.Groups["sep"].Success || m.Groups["value"].Value.Any(c => !char.IsLetter(c)), strength: 3);

    // ── Kundennummern (Masterplan) ────────────────────────────────────────────────
    private static readonly Recognizer CustomerNumberLabelled = Labelled.Create(EntityType.CustomerNumber,
        @"Kundennummer|Kunden-?Nr\.?|Kundennr\.?|Kd\.?-?Nr\.?|Kundenkonto|Vertragskonto(?:nummer)?|Vertragsnummer" +
        @"|Vertrags-?Nr\.?|Rechnungsnummer|Rechnungs-?Nr\.?|Debitor(?:ennummer)?|Kreditor(?:ennummer)?|Mandatsreferenz" +
        @"|Marktlokations?-?ID|Marktlokation|MaLo(?:-?ID)?|Messlokations?-?ID|Messlokation|MeLo(?:-?ID)?" +
        @"|Zählpunkt(?:bezeichnung|nummer)?|Anschlussobjekt|Verbrauchsstelle|Abnahmestelle|Auftragsnummer|Auftrags-?Nr\.?" +
        @"|Mitgliedsnummer|Personalnummer|Personal-?Nr\.?|Aktenzeichen|Az\.",
        strength: 3);

    // Am Ende: statische Felder werden in Textreihenfolge initialisiert.
    /// <summary>
    /// IBAN hinter dem Stichwort „IBAN“/„Bankverbindung“ — auch mit falscher Prüfsumme. Grund: Ein einziges von der
    /// Texterkennung falsch gelesenes Zeichen („DES89“, „37O4“, „0l30“) zerstört die Prüfsumme; die Kontonummer bleibt
    /// trotzdem personenbezogen. Ohne Stichwort gilt weiter nur eine gültige Prüfsumme (sonst Fehlalarme).
    /// </summary>
    private static readonly Recognizer IbanLabelled = Labelled.Create(EntityType.Iban, "IBAN|Bankverbindung",
        value: @"[A-Z]{2}[A-Z0-9]{1,3}(?: ?[A-Z0-9lO]{2,5}){3,8}(?![\p{L}\p{N}])",
        acceptValue: v => v.Count(char.IsAsciiDigit) >= 12, strength: 2);

    public static IReadOnlyList<Recognizer> All { get; } =
    [
        new PersonRecognizer(),
        Email,
        ObfuscatedEmail,
        new PhoneRecognizer(),
        new IbanRecognizer(),
        IbanLabelled,
        TaxIdLabelled,
        TaxNumberLabelled,
        VatIdLabelled,
        new PatternRecognizer(EntityType.TaxId, Patterns.Create(@"(?<![\p{L}\p{N}])DE\d{9}(?![\p{L}\p{N}])")),
        new PatternRecognizer(EntityType.TaxId, Patterns.Create(@"(?<!\d)(?<!\d )\d{2} ?\d{3} ?\d{3} ?\d{3}(?!\d)(?! \d)"),
            m => Checksums.IsValidGermanTaxId(m.Value)),
        PensionNumber,
        PensionNumberLabelled,
        DateOfBirth,
        AgeOrBirthYear,
        new PatternRecognizer(EntityType.IpAddress, IpV4),
        new PatternRecognizer(EntityType.IpAddress, IpV6Candidate, IsIpV6),
        Credential,
        CustomerNumberLabelled,
        new PatternRecognizer(EntityType.CustomerNumber,
            Patterns.Create(@"(?<![\p{L}\p{N}])DE\d{11}[A-Z0-9]{20}(?![\p{L}\p{N}])"), strength: 2), // Zählpunktbezeichnung
        new AddressRecognizer(),
        new TableRecognizer(),
        .. EnglishRecognizers.All, // Phase 17
    ];
}

/// <summary>
/// Telefon- und Faxnummern über libphonenumber (Google, Apache-2.0): prüft Vorwahlen und Längen für alle Länder.
/// Standardland Deutschland, internationale Nummern (+43, +41, 0049 …) werden ebenfalls erkannt.
/// Nummern direkt hinter Kennungs-Stichwörtern („Herstellnummer 0815-4711“) gelten nicht als Telefonnummer.
/// </summary>
internal sealed class PhoneRecognizer : Recognizer
{
    private static readonly PhoneNumberUtil Util = PhoneNumberUtil.GetInstance();

    private static readonly Regex IdentifierLabelBefore = Patterns.Create(
        @"(?:nummer|nr\.?|-id|\bid|code|kennzahl|kennzeichen|konto|zähler|iban|bic|blz|plz)\s*[:.#]?\s*$", RegexOptions.IgnoreCase);

    private static readonly Regex DateLike = Patterns.Create(@"^\d{1,2}\.\d{1,2}\.(?:\d{2}|\d{4})$");

    private static readonly Regex PhoneLabelBefore = Patterns.Create(
        @"(?<![\p{L}])(?:telefon|tel|fax|mobil|handy|ruf|durchwahl|hotline|zentrale|phone)\w*\.?\s*[:.]?\s*(?:\w+\s*[:.]?\s*)?$", RegexOptions.IgnoreCase);

    public override IEnumerable<Candidate> Find(string text, CancellationToken cancellationToken)
    {
        foreach (var match in Util.FindNumbers(text, "DE", PhoneNumberUtil.Leniency.VALID, long.MaxValue))
        {
            cancellationToken.ThrowIfCancellationRequested();
            // libphonenumber hält Datumsangaben wie „03.02.2025“ für gültige Rufnummern (0302 …).
            if (DateLike.IsMatch(match.RawString))
                continue;

            var before = text.AsSpan(Math.Max(0, match.Start - 30), Math.Min(30, match.Start)).ToString();
            if (IdentifierLabelBefore.IsMatch(before) && !PhoneLabelBefore.IsMatch(before))
                continue;

            yield return new Candidate(EntityType.Phone, match.Start, match.Start + match.Length, 2);
        }
    }
}

/// <summary>IBAN mit Prüfsumme; bei angehängten Zeichen wird die längste gültige Teilfolge genommen.</summary>
internal sealed class IbanRecognizer : Recognizer
{
    private static readonly Regex IbanPattern = Patterns.Create(
        @"(?<![\p{L}\p{N}])[A-Z]{2}\d{2}(?: ?[A-Z0-9]{4}){2,7}(?: ?[A-Z0-9]{1,3})?(?![\p{L}\p{N}])", RegexOptions.IgnoreCase);

    public override IEnumerable<Candidate> Find(string text, CancellationToken cancellationToken)
    {
        foreach (Match m in IbanPattern.Matches(text))
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var length = m.Length; length >= 15; length--)
            {
                if (char.IsWhiteSpace(text[m.Index + length - 1]))
                    continue;
                if (Checksums.IsValidIban(text.Substring(m.Index, length)))
                {
                    yield return new Candidate(EntityType.Iban, m.Index, m.Index + length, 3);
                    break;
                }
            }
        }
    }
}

/// <summary>
/// Anschriften: „Hauptstraße 12“, „Alte Dorfstraße 8“, „Am Wasserturm 3a“, „Lindenallee 7-9“, „Postfach 10 12 34“,
/// „45127 Essen“, „D-80331 München“, „60311 Frankfurt am Main“.
/// Postleitzahl + Ort zählt mit Länderkürzel, nach einer Straßenangabe/einem Stichwort oder wenn das Wort danach
/// kein typisches Mengenwort ist („10000 Kunden“).
/// </summary>
internal sealed class AddressRecognizer : Recognizer
{
    private const string Word = @"\p{Lu}[\p{Ll}ß]+";
    private const string HouseNumber = @"\d{1,3}(?:\s?[a-zA-Z])?(?:\s?[-/–]\s?\d{1,3}(?:\s?[a-zA-Z])?)?(?![\d\p{L}])";

    private const string StreetSuffix =
        "straße|strasse|str\\.|weg|allee|platz|gasse|ring|damm|ufer|chaussee|steig|pfad|stieg|markt|graben|wall|kamp" +
        "|feld|berg|tor|brücke|kai|zeile|promenade|garten|winkel|siedlung|höhe|hof|park|anger|aue|bogen|grund|heide" +
        "|hang|kreuz|wiese|stätte|leite|tal|eck|kehre|redder|twiete|stiege|terrasse|passage|achse|wende";

    private const string Adjective =
        "Alte|Alter|Altes|Neue|Neuer|Neues|Große|Großer|Kleine|Kleiner|Obere|Oberer|Untere|Unterer|Hohe|Hoher|Lange|Langer" +
        "|Breite|Breiter|Kurze|Kurzer|Schöne|Grüne|Grüner|Rote|Roter|Weiße|Schwarze|Hintere|Vordere|Mittlere|Innere|Äußere|Sankt|St\\.";

    private static readonly Regex Street = Patterns.Create(
        @"(?<![\p{L}\p{N}-])(?:" +
        // Hauptstraße, Alte Dorfstraße, Bahnhofstr., Rheinuferweg
        @"(?:(?:" + Adjective + @")[ ])?\p{Lu}[\p{Ll}ß]*(?:-\p{Ll}[\p{Ll}ß]*)*(?:" + StreetSuffix + @")" +
        // Dorstener Str., Essener Straße, Bochumer Landstraße (Ortsadjektiv + Straßenwort)
        @"|\p{Lu}[\p{Ll}]+er[ ](?:Straße|Strasse|Str\.|Weg|Allee|Platz|Ring|Damm|Chaussee|Landstraße|Tor|Markt|Gasse)" +
        // Kurt-Schumacher-Platz, Hans-Böckler-Straße
        @"|(?:" + Word + @"-)+(?:Straße|Strasse|Str\.|Weg|Allee|Platz|Gasse|Ring|Damm|Ufer|Markt|Brücke|Kai|Promenade|Park|Steig|Pfad|Hof|Chaussee)" +
        // Straße des 17. Juni, Platz der Republik
        @"|(?:Straße|Strasse|Platz|Allee)[ ](?:des|der|am|zum|zur)[ ](?:\d{1,2}\.[ ])?" + Word +
        // Am Wasserturm, An der Kirche, Im Winkel
        @"|(?:Am|An der|An den|An dem|Auf der|Auf dem|Auf den|Im|In der|In den|Zum|Zur|Unter den|Unter der|Hinter der" +
        @"|Hinter dem|Vor dem|Vor der|Bei der|Über der|Alter|Alte|Neue|Neuer|Großer|Große|Kleiner|Kleine)[ ]" + Word + @"(?:[ ]" + Word + @")?" +
        @")\s(?<number>" + HouseNumber + ")");

    /// <summary>Wörter nach „Im/Am/In der“, die keine Straßen sind („Im Abschnitt 4“, „In der Anlage 2“).</summary>
    private static readonly HashSet<string> NotAStreetName = new(StringComparer.Ordinal)
    {
        "Abschnitt", "Kapitel", "Anlage", "Anhang", "Seite", "Punkt", "Jahr", "Jahre", "Monat", "Bereich", "Absatz",
        "Tabelle", "Bild", "Abbildung", "Schritt", "Teil", "Fall", "Rahmen", "Zuge", "Stadium", "Ende", "Raum",
        "Gebäude", "Keller", "Geschoss", "Stockwerk", "Haus", "Stunden", "Minuten", "Tagen", "Wochen", "Monaten",
        "Durchschnitt", "Mittel", "Schnitt", "Rang", "Platz", "Position", "Zeile", "Spalte", "Feld", "Bauabschnitt",
        "Los", "Phase", "Stufe", "Version", "Kalenderwoche", "Quartal", "Netz", "Strang", "Leitung", "Station",
    };

    /// <summary>„Haus Nr. 14“, „Hausnummer 7a“ — Hausnummer ohne Straße im selben Satz.</summary>
    private static readonly Regex HouseReference = Patterns.Create(
        @"(?<![\p{L}])(?:Haus(?:nummer)?|Hausnr\.|Haus-Nr\.)\s*(?:Nr\.\s*)?(?<value>\d{1,3}\s?[a-z]?)(?![\d\p{L}])");

    /// <summary>Straßenname ohne Hausnummer — nur gemeldet, wenn im selben Satz eine Hausnummer steht.</summary>
    private static readonly Regex BareStreet = Patterns.Create(
        @"(?<![\p{L}\p{N}-])(?:(?:" + Adjective + @")[ ])?\p{Lu}[\p{Ll}ß]*(?:straße|strasse|weg|allee|platz|gasse|ring|damm|ufer)(?![\p{L}])");

    private static readonly Regex PostBox = Patterns.Create(@"(?<![\p{L}])Postfach\s\d[\d ]{1,10}\d(?!\d)");

    private static readonly Regex PostalCodeCity = Patterns.Create(
        @"(?<![\p{L}\p{N}-])(?<country>(?:D|DE|A|AT|CH)-)?(?<code>\d{5}|(?<=-)\d{4})\s(?<city>" + Word +
        @"(?:-" + Word + @")*(?:\s(?:am|an der|im|in|bei|ob der|vor der|v\. d\.|a\.)\s" + Word + @")?(?:\s\(\p{Lu}[\p{L}. ]{1,20}\))?)(?![\p{L}])");

    private static readonly Regex AddressContextBefore = Patterns.Create(
        @"(?:Anschrift|Adresse|wohnhaft|Wohnort|Sitz|PLZ|Ort|Postanschrift|Lieferadresse|Rechnungsadresse)\s*:?\s*$",
        RegexOptions.IgnoreCase);

    private static readonly HashSet<string> CountingWords = new(StringComparer.Ordinal)
    {
        "Kunden", "Kundinnen", "Liter", "Euro", "EUR", "Meter", "Stunden", "Haushalte", "Einwohner", "Anschlüsse",
        "Hausanschlüsse", "Zähler", "Mitarbeiter", "Mitarbeitende", "Kilometer", "Stück", "Tonnen", "Kubikmeter",
        "Jahre", "Tage", "Minuten", "Sekunden", "Menschen", "Personen", "Fälle", "Seiten", "Einheiten", "Punkte",
        "Messungen", "Datensätze", "Zeilen", "Dateien", "Megawatt", "Kilowatt", "Kilowattstunden", "Abnehmer",
        "Versicherte", "Nutzer", "Besucher", "Teilnehmer", "Euro.", "Mal", "Exemplare", "Proben", "Bäume",
    };

    public override IEnumerable<Candidate> Find(string text, CancellationToken cancellationToken)
    {
        var streetEnds = new List<int>();
        foreach (Match m in Street.Matches(text))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var nameWords = m.Value[..(m.Groups["number"].Index - m.Index)].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (nameWords.Any(NotAStreetName.Contains))
                continue;

            streetEnds.Add(m.Index + m.Length);
            yield return new Candidate(EntityType.Address, m.Index, m.Index + m.Length, 2);
        }

        foreach (Match m in HouseReference.Matches(text))
        {
            var number = m.Groups["value"];
            yield return new Candidate(EntityType.Address, number.Index, number.Index + number.Length, 2);

            var sentenceStart = Math.Max(text.LastIndexOfAny(['.', '!', '?', '\n'], Math.Max(0, m.Index - 1)) + 1, m.Index - 80);
            var sentenceEnd = text.IndexOfAny(['!', '?', '\n'], m.Index);
            var limit = Math.Min(sentenceEnd < 0 ? text.Length : sentenceEnd, m.Index + m.Length + 80);
            foreach (Match street in BareStreet.Matches(text[..limit], Math.Max(0, sentenceStart)))
                yield return new Candidate(EntityType.Address, street.Index, street.Index + street.Length, 1);
        }

        foreach (Match m in PostBox.Matches(text))
        {
            streetEnds.Add(m.Index + m.Length);
            yield return new Candidate(EntityType.Address, m.Index, m.Index + m.Length, 2);
        }

        foreach (Match m in PostalCodeCity.Matches(text))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var before = text.AsSpan(Math.Max(0, m.Index - 40), Math.Min(40, m.Index)).ToString();
            var afterStreet = streetEnds.Any(end => end <= m.Index && m.Index - end <= 8
                                                    && text.AsSpan(end, m.Index - end).Trim().TrimStart(',').Trim().IsEmpty);
            var firstCityWord = m.Groups["city"].Value.Split(' ', '-')[0];
            if (m.Groups["country"].Success || afterStreet || AddressContextBefore.IsMatch(before)
                || !CountingWords.Contains(firstCityWord))
            {
                yield return new Candidate(EntityType.Address, m.Index, m.Index + m.Length, 2);
            }
        }
    }
}
