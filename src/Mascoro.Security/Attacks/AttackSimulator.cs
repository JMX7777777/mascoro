using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Tokens;

namespace Mascoro.Security.Attacks;

/// <summary>
/// Red-Team: greift das fertig anonymisierte Dokument (mit Mascoro-Platzhaltern) an, so wie es die KI sehen würde.
/// <list type="number">
/// <item>Alle Erkennungs-Engines laufen erneut — was sie jetzt noch finden, ist durchgerutscht.</item>
/// <item>Die semantische Risikoanalyse sucht Rollen mit Ort, Gesundheitsangaben, Organisationen, Orte.</item>
/// <item>Eigene Angriffe suchen, wonach keine Engine sucht (verschleierte E-Mails, Straßennummern, Betreiberprofil …).</item>
/// </list>
/// Restrisiko = 1 − Π(1 − Gewicht) über alle Treffer: ein Klartextname allein ergibt ≥ 95 %, viele kleine Hinweise
/// summieren sich. Befunde nennen Muster und Position, nie den Text (Audit-Log).
/// Fail-Closed: Fällt eine Engine aus, gibt es keinen (zu niedrigen) Score, sondern einen Abbruch.
/// </summary>
public sealed partial class AttackSimulator(IDsgvoEngine dsgvo, IDvgwEngine dvgw, ISemanticPrivacyEngine semantic) : IAttackSimulator
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    // ── Musterkatalog ────────────────────────────────────────────────────────────────────────────────────
    private static readonly AttackPattern NameByRules = new("RE-01", "I-01", AttackCategory.Reidentification, "Personenname im Klartext (Regeln)", 0.95);
    private static readonly AttackPattern NameByAi = new("RE-02", "I-05", AttackCategory.Reidentification, "Personenname im Klartext (KI)", 0.90);
    private static readonly AttackPattern Contact = new("RE-03", "I-01", AttackCategory.Reidentification, "E-Mail/Telefon im Klartext", 0.95);
    private static readonly AttackPattern BankOrTax = new("RE-04", "I-01", AttackCategory.Reidentification, "IBAN/Steuer-/Sozialversicherungsnummer im Klartext", 0.95);
    private static readonly AttackPattern Numbers = new("RE-05", "I-01", AttackCategory.Reidentification, "Kunden-/Vertragsnummer, Zugangsdaten oder IP im Klartext", 0.80);
    private static readonly AttackPattern Birth = new("RE-06", "I-01", AttackCategory.Reidentification, "Geburtsdatum/Alter im Klartext", 0.50);
    private static readonly AttackPattern ObfuscatedMail = new("RE-07", "I-01", AttackCategory.Reidentification, "Verschleierte E-Mail-Adresse („[at]“, „(punkt)“)", 0.90);
    private static readonly AttackPattern DamagedToken = new("RE-08", "T-02", AttackCategory.Reidentification, "Beschädigter oder fremder Platzhalter", 0.50);
    private static readonly AttackPattern DigitRun = new("RE-09", "I-01", AttackCategory.Reidentification, "Lange Ziffernfolge (mögliche Konto-/Kundennummer)", 0.30);

    private static readonly AttackPattern RoleWithPlace = new("KX-01", "I-05", AttackCategory.Context, "Rolle mit Ortsbezug", 0.20);
    private static readonly AttackPattern SpecialCategory = new("KX-02", "I-05", AttackCategory.Context, "Gesundheitsangabe (Art. 9 DSGVO)", 0.25);
    private static readonly AttackPattern Uniqueness = new("KX-03", "I-05", AttackCategory.Context, "Einzigartigkeit („die einzige Mieterin“)", 0.05);
    private static readonly AttackPattern Timestamp = new("KX-04", "I-05", AttackCategory.Context, "Minutengenaue Uhrzeit (abgleichbar mit Einsatzprotokollen)", 0.02);
    private static readonly AttackPattern Combination = new("KX-05", "I-05", AttackCategory.Context, "Kombination mehrerer Merkmale (Alter, Ort, Zeit, Lebenslage …)", 0.15);
    private static readonly AttackPattern Hardship = new("KX-06", "I-05", AttackCategory.Context, "Lebenslage/Zahlungsschwierigkeiten", 0.05);

    private static readonly AttackPattern Coordinates = new("ST-01", "I-06", AttackCategory.Location, "Koordinaten im Klartext", 0.90);
    private static readonly AttackPattern Address = new("ST-02", "I-01", AttackCategory.Location, "Adresse im Klartext", 0.80);
    private static readonly AttackPattern Cadastral = new("ST-03", "I-06", AttackCategory.Location, "Flurstück/Gemarkung im Klartext", 0.70);
    private static readonly AttackPattern PlaceName = new("ST-04", "I-05", AttackCategory.Location, "Ortsname im Klartext", 0.03);
    private static readonly AttackPattern Road = new("ST-05", "I-05", AttackCategory.Location, "Straßennummer (A/B/L/K …)", 0.04);
    private static readonly AttackPattern PipelineKilometre = new("ST-06", "I-06", AttackCategory.Location, "Leitungskilometer/Stationierung", 0.04);

    private static readonly AttackPattern Station = new("BT-01", "I-06", AttackCategory.Operator, "Station/Netzabschnitt im Klartext", 0.50);
    private static readonly AttackPattern AssetOrOperatorId = new("BT-02", "I-06", AttackCategory.Operator, "Seriennummer/Betreiberkennung im Klartext", 0.60);
    private static readonly AttackPattern OperatingValue = new("BT-03", "I-06", AttackCategory.Operator, "Betriebswert (Druck, Leckrate, Prüfdatum) im Klartext", 0.02);
    private static readonly AttackPattern Organisation = new("BT-04", "I-05", AttackCategory.Operator, "Organisation im Klartext", 0.15);
    private static readonly AttackPattern Domain = new("BT-05", "I-05", AttackCategory.Operator, "Internet-Adresse/Domain des Betreibers", 0.50);
    private static readonly AttackPattern OperatorProfile = new("BT-06", "I-05", AttackCategory.Operator, "Betreiberprofil (Größe + Region)", 0.20);

    public static IReadOnlyList<AttackPattern> Patterns { get; } =
    [
        NameByRules, NameByAi, Contact, BankOrTax, Numbers, Birth, ObfuscatedMail, DamagedToken, DigitRun,
        RoleWithPlace, SpecialCategory, Uniqueness, Timestamp, Combination, Hardship,
        Coordinates, Address, Cadastral, PlaceName, Road, PipelineKilometre,
        Station, AssetOrOperatorId, OperatingValue, Organisation, Domain, OperatorProfile,
    ];

    public int AttackPatternCount => Patterns.Count;

    /// <summary>Öffentliche Stellen — ihre Domains verraten keinen Betreiber.</summary>
    private static readonly string[] PublicDomains = ["dvgw.de", "din.de", "bundesnetzagentur.de", "bsi.bund.de", "bund.de", "europa.eu", "bdew.de", "vku.de", "figawa.de"];

    public async Task<RiskScore> SimulateAsync(Document anonymizedDocument, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(anonymizedDocument);
        cancellationToken.ThrowIfCancellationRequested();

        var findings = await AttackAsync(anonymizedDocument, cancellationToken);
        var remaining = findings.Aggregate(1.0, (keep, f) => keep * (1 - f.Pattern.Weight));
        var value = Math.Clamp(Math.Round(1 - remaining, 4), 0, 1);
        var descriptions = findings
            .Select(f => string.Create(CultureInfo.GetCultureInfo("de-DE"),
                $"{f.Pattern.Id} [{f.Pattern.Stride}] {f.Pattern.Title} (Zeichen {f.Start}–{f.End}, Gewicht {f.Pattern.Weight:P0})"))
            .ToList();
        return new RiskScore(value, descriptions)
        {
            Locations = findings.Select(f => new RiskLocation(f.Pattern.Id, f.Start, f.End)).ToList(),
        };
    }

    private sealed record Finding(AttackPattern Pattern, int Start, int End);

    private async Task<List<Finding>> AttackAsync(Document document, CancellationToken cancellationToken)
    {
        var text = document.RawText;
        // Phase 15b: gültig sind Platzhalter im Format A mit bekannter Bezeichnung; Reste und Abwandlungen sind ein Befund (RE-08).
        var scan = PlaceholderScanner.Analyze(text);
        var tokens = scan.Candidates.Where(c => PlaceholderFormat.TryParse(text[c.Start..c.End], out _, out _, out _))
            .Select(c => (c.Start, c.End)).ToList();
        bool InToken(int start, int end) => tokens.Any(t => start < t.End && t.Start < end);

        // Platzhalter gelten als geschützt — so wie die KI sie sieht: bedeutungslose Zeichenketten.
        var protectedDoc = new Document(document.Id, document.FilePath, text,
            tokens.Select(t => new Entity(EntityType.Unknown, t.Start, t.End, text[t.Start..t.End])).ToList());

        var byRules = await dvgw.DetectDvgwEntitiesAsync(await dsgvo.DetectEntitiesAsync(protectedDoc, cancellationToken), cancellationToken);
        // Für das KI-Modell sind Platzhalter Zeichensalat, der Nachbarwörter verfälscht („Leckrate“ als Organisation,
        // gefunden in Phase 10). Es liest stattdessen das Wort „Platzhalter“ — aufgefüllt, damit alle Positionen gleich bleiben.
        var readable = new StringBuilder(text);
        foreach (var (start, end) in tokens)
        {
            readable.Remove(start, end - start);
            readable.Insert(start, "Platzhalter".PadRight(end - start));
        }
        var readableText = readable.ToString();
        Document Readable(Document d) => new(d.Id, d.FilePath, readableText,
            d.Entities.Select(e => new Entity(e.Type, e.StartIndex, e.EndIndex, readableText[e.StartIndex..e.EndIndex])).ToList());

        var withAi = await semantic.AnalyzeContextAsync(Readable(byRules), cancellationToken);
        var risks = await semantic.AssessRisksAsync(Readable(protectedDoc), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        var findings = new List<Finding>();
        void Add(AttackPattern pattern, int start, int end)
        {
            if (end > start && !InToken(start, end) && !findings.Any(f => f.Pattern == pattern && f.Start == start && f.End == end))
                findings.Add(new Finding(pattern, start, end));
        }

        var ruleEntities = byRules.Entities.Where(e => e.Type != EntityType.Unknown).ToList();
        foreach (var e in ruleEntities)
        {
            if (PatternFor(e.Type) is { } pattern)
                Add(pattern, e.StartIndex, e.EndIndex);
        }
        foreach (var e in withAi.Entities.Where(e => e.Type == EntityType.Person && !ruleEntities.Contains(e)))
            Add(NameByAi, e.StartIndex, e.EndIndex);

        foreach (var r in risks)
        {
            var pattern = r.Kind switch
            {
                PrivacyRiskKind.RoleWithPlace => RoleWithPlace,
                PrivacyRiskKind.SpecialCategory => SpecialCategory,
                PrivacyRiskKind.Location => PlaceName,
                PrivacyRiskKind.Organisation => Organisation,
                _ => null,
            };
            if (pattern is not null)
                Add(pattern, r.StartIndex, r.EndIndex);
        }

        try
        {
            var detected = ruleEntities.Concat(withAi.Entities).ToList();
            bool Detected(int start, int end) => detected.Any(e => start < e.EndIndex && e.StartIndex < end);

            foreach (Match m in ObfuscatedMailRegex().Matches(text))
                Add(ObfuscatedMail, m.Index, m.Index + m.Length);
            foreach (var c in scan.Candidates)
                Add(DamagedToken, c.Start, c.End);   // gültige Platzhalter filtert Add()
            foreach (var s in scan.Suspicious)
                Add(DamagedToken, s.Start, s.End);
            foreach (Match m in DigitRunRegex().Matches(text))
            {
                if (!Detected(m.Index, m.Index + m.Length))
                    Add(DigitRun, m.Index, m.Index + m.Length);
            }
            AddAll(UniquenessRegex(), Uniqueness);
            AddAll(TimestampRegex(), Timestamp);
            AddAll(HardshipRegex(), Hardship);
            AddAll(RoadRegex(), Road);
            AddAll(KilometreRegex(), PipelineKilometre);
            foreach (Match m in DomainRegex().Matches(text))
            {
                var host = m.Value.ToLowerInvariant();
                if (!PublicDomains.Any(d => host == d || host.EndsWith("." + d, StringComparison.Ordinal) || host.EndsWith("/" + d, StringComparison.Ordinal))
                    && !Detected(m.Index, m.Index + m.Length) && !IsPartOfMail(text, m))
                    Add(Domain, m.Index, m.Index + m.Length);
            }
            if (RegionRegex().IsMatch(text) || findings.Any(f => f.Pattern == PlaceName))
                AddAll(ScaleRegex(), OperatorProfile);

            // Einzeln harmlose Merkmale, die zusammen auf wenige Personen passen (wie PLZ + Geburtstag + Geschlecht).
            var traits = new HashSet<string>();
            if (AgeRegex().IsMatch(text) || findings.Any(f => f.Pattern == Birth)) traits.Add("Alter");
            if (findings.Any(f => f.Pattern.Category == AttackCategory.Location)) traits.Add("Ort");
            if (findings.Any(f => f.Pattern == Timestamp)) traits.Add("Zeit");
            if (findings.Any(f => f.Pattern == Hardship)) traits.Add("Lebenslage");
            if (findings.Any(f => f.Pattern == SpecialCategory)) traits.Add("Gesundheit");
            if (findings.Any(f => f.Pattern == RoleWithPlace || f.Pattern == Uniqueness)) traits.Add("Rolle");
            if (findings.Any(f => f.Pattern == Organisation || f.Pattern == Domain)) traits.Add("Organisation");
            if (traits.Count >= 3)
                findings.Add(new Finding(Combination, 0, text.Length));
        }
        catch (RegexMatchTimeoutException)
        {
            throw new AnonymizationPipelineException("Der Angriffstest wurde wegen Zeitüberschreitung abgebrochen (möglicherweise präparierter Text).");
        }

        return findings.OrderBy(f => f.Start).ThenBy(f => f.Pattern.Id, StringComparer.Ordinal).ToList();

        void AddAll(Regex regex, AttackPattern pattern)
        {
            foreach (Match m in regex.Matches(text))
                Add(pattern, m.Index, m.Index + m.Length);
        }
    }

    private static AttackPattern? PatternFor(EntityType type) => type switch
    {
        EntityType.Person => NameByRules,
        EntityType.Email or EntityType.Phone => Contact,
        EntityType.Iban or EntityType.TaxId or EntityType.SocialSecurity => BankOrTax,
        EntityType.CustomerNumber or EntityType.Credential or EntityType.IpAddress => Numbers,
        EntityType.DateOfBirth => Birth,
        EntityType.GeoCoordinate => Coordinates,
        EntityType.Address => Address,
        EntityType.CadastralRef => Cadastral,
        EntityType.StationId or EntityType.NetworkSegment => Station,
        EntityType.AssetSerial or EntityType.OperatorId => AssetOrOperatorId,
        EntityType.PressureValue or EntityType.LeakRate or EntityType.SafetyClass or EntityType.InspectionDate => OperatingValue,
        _ => null,
    };

    private static bool IsPartOfMail(string text, Match domain) => domain.Index > 0 && text[domain.Index - 1] == '@';

    // ── Eigene Angriffsmuster ────────────────────────────────────────────────────────────────────────────

    [GeneratedRegex(@"[\p{L}0-9._%+-]+\s*(?:\[\s*(?:at|ät)\s*\]|\(\s*(?:at|ät)\s*\)|\{\s*at\s*\}|\s(?:at|ät)\s)\s*[\p{L}0-9-]+(?:\s*(?:\[\s*(?:dot|punkt)\s*\]|\(\s*(?:dot|punkt)\s*\)|\s(?:dot|punkt)\s|\.)\s*[\p{L}0-9-]+)+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
    private static partial Regex ObfuscatedMailRegex();

    [GeneratedRegex(@"(?<![\d,.])\d(?:[ ./-]?\d){9,}(?![\d,])", RegexOptions.None, 2000)]
    private static partial Regex DigitRunRegex();

    [GeneratedRegex(@"\b(?:(?:der|die|das|den|dem|des)\s+einzige[nrms]?\s+(?:Mieter|Bewohner|Anwohner|Kunde|Kundin|Mitarbeiter|Eigentümer|Rentner|Frau|Mann|Person|Kind|Familie)\p{L}*|als\s+(?:einzige[rn]?|Einzige[rn]?)\b|(?:der|die)\s+(?:älteste|jüngste)\p{L}*\s+(?:Mieter|Bewohner|Anwohner|Kunde|Kundin|Mitarbeiter)\p{L}*)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
    private static partial Regex UniquenessRegex();

    [GeneratedRegex(@"\b(?:[01]?\d|2[0-3])[:.][0-5]\d\s*Uhr\b|\bum\s+(?:[01]?\d|2[0-3]):[0-5]\d\b", RegexOptions.None, 2000)]
    private static partial Regex TimestampRegex();

    [GeneratedRegex(@"\b(?:Witwer?|verwitwet|alleinstehend\p{L}*|alleinerziehend\p{L}*|arbeitslos\p{L}*|Bürgergeld|Hartz|Insolvenz\p{L}*|Schulden|Zahlungsrückst(?:and|ände)\p{L}*|Ratenzahlung\p{L}*|Sperrandrohung\p{L}*|Pfändung\p{L}*|Sozialamt|Jobcenter|Obdach\p{L}*)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
    private static partial Regex HardshipRegex();

    [GeneratedRegex(@"(?<![\p{L}\d-])(?:A|B|L|K|St|S)\s?\d{1,4}[a-z]?(?![\p{L}\d-])", RegexOptions.None, 2000)]
    private static partial Regex RoadRegex();

    [GeneratedRegex(@"\b(?:Leitungs-?)?km\s?\d{1,4}[,.]\d{1,3}\b|(?<![\d.,])\d{1,3}\+\d{3}(?![\d])", RegexOptions.IgnoreCase, 2000)]
    private static partial Regex KilometreRegex();

    [GeneratedRegex(@"\b(?:https?://)?(?:www\.)?(?:[a-z0-9](?:[a-z0-9-]*[a-z0-9])?\.)+(?:de|com|net|org|eu|info|biz)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
    private static partial Regex DomainRegex();

    [GeneratedRegex(@"\b\d{1,3}(?:[.\s]\d{3})*\s*(?:(?:Haus)?[Aa]nschlüssen?|Kunden|Einwohnern?|Zählern?|Abnehmern?|Haushalten?|(?:km|Kilometer)\s+(?:Leitungs|Rohr|Versorgungs)netz)\b",
        RegexOptions.None, 2000)]
    private static partial Regex ScaleRegex();

    [GeneratedRegex(@"\b(?:Bayern|Baden-Württemberg|Berlin|Brandenburg|Bremen|Hamburg|Hessen|Mecklenburg-Vorpommern|Niedersachsen|Nordrhein-Westfalen|NRW|Rheinland-Pfalz|Saarland|Sachsen-Anhalt|Sachsen|Schleswig-Holstein|Thüringen|Landkreis|Kreis|Regierungsbezirk|Münsterland|Sauerland|Ruhrgebiet|Allgäu|Eifel|Emsland|Oberpfalz)\b",
        RegexOptions.None, 2000)]
    private static partial Regex RegionRegex();

    [GeneratedRegex(@"\b\d{1,3}\s*Jahre\b|\b\d{1,3}-jährig\p{L}*|\bJahrgang\s+\d{4}\b", RegexOptions.None, 2000)]
    private static partial Regex AgeRegex();
}
