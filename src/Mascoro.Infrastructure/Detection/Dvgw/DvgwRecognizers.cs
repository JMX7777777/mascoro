using System.Globalization;
using System.Text.RegularExpressions;
using Mascoro.Core.Domain;

namespace Mascoro.Infrastructure.Detection.Dvgw;

/// <summary>
/// Erkenner für Betriebsdaten der Gas- und Wasserversorgung (DVGW G/W/GW-Regelwerk, threat-model I-06):
/// Kombiniert verraten Anlagen und Betreiber („Station mit 185 Anschlüssen, MOP 16 bar, Leckrate 0,003 %“).
/// Regelwerksverweise selbst sind öffentlich und bleiben lesbar (<see cref="ReferenceSpans"/>).
/// </summary>
internal static class DvgwRecognizers
{
    private const string N = Patterns.Number;
    private const string Name = @"\p{Lu}[\p{Ll}ß]+(?:-\p{Lu}[\p{Ll}ß]+)*";

    /// <summary>Werkstoff-/Maßangaben, die nach Stichwörtern wie „Leitung“ keine Kennungen sind (DN 200, PE 100 …).</summary>
    private static readonly HashSet<string> TechnicalPrefixes = new(StringComparer.Ordinal)
    {
        "DN", "PE", "PN", "SDR", "PVC", "GG", "GGG", "ST", "St", "PP", "PA", "OD", "DA", "NW", "DIN", "EN",
    };

    private static bool NotTechnical(string value)
    {
        var first = value.Split(' ', '-', '/')[0];
        return !TechnicalPrefixes.Contains(first);
    }

    // ── Druck ────────────────────────────────────────────────────────────────────
    private static readonly Recognizer Pressure = new PatternRecognizer(EntityType.PressureValue, Patterns.Create(
        @"(?<![\p{L}\p{N},.])(?:" + N + @")(?:\s?[–-]\s?(?:" + N + @"))?\s?(?:mbar|bar|MPa|kPa|hPa|Pa|psi)(?:\s?\(ü\)|\s?ü)?(?![\p{L}])"));

    /// <summary>Auslegungsgrenzen: MOP/MAOP/MIP/DP (Druckgeräte-/Gasnetz-Sicherheit), Druckstufen ND/MD/HD.</summary>
    private static readonly Recognizer SafetyClass = new PatternRecognizer(EntityType.SafetyClass, Patterns.Create(
        @"(?<![\p{L}\p{N}])(?:MOP[ud]?|MAOP|MIP|DP|TOP|STP)\s?(?:[≤<=]\s?)?(?:" + N + @")(?:\s?(?:mbar|bar))?(?![\p{L}\p{N}])"), strength: 2);

    private static readonly Recognizer PressureStage = Labelled.Create(EntityType.SafetyClass,
        @"Druckstufe|Druckbereich", value: @"(?:ND|MD|HD|NDü|HDü|NDü)(?![\p{L}])", requireDigit: false);

    // ── Leckrate ─────────────────────────────────────────────────────────────────
    private const string LeakUnits =
        @"l/h|ml/h|dm³/h|dm3/h|cm³/h|cm3/h|ml/min|l/min|cm³/min|cm3/min|mbar·l/s|mbar\*l/s|mbar l/s|Pa·m³/s|Pa\*m³/s" +
        @"|m³/\(h·km\)|m³/\(h\*km\)|m3/\(h·km\)|m³/\(km·h\)|l/\(h·km\)";

    private static readonly Recognizer LeakRate = new PatternRecognizer(EntityType.LeakRate, Patterns.Create(
        @"(?<![\p{L}\p{N},.])(?:" + N + @")\s?(?:" + LeakUnits + @")(?![\p{L}])"), strength: 2);

    /// <summary>„40 Liter pro Stunde“, „2 Liter je Minute“</summary>
    private static readonly Recognizer LeakRateWords = new PatternRecognizer(EntityType.LeakRate, Patterns.Create(
        @"(?<![\p{L}\p{N},.])(?:" + N + @")\s?(?:Liter|Litern|Milliliter|Kubikmeter|Kubikzentimeter|m³|l)\s(?:pro|je|in\sder|/)\s?(?:Stunde|Minute|h|min)(?![\p{L}])"),
        strength: 2);

    private static readonly Recognizer LeakPercent = new PatternRecognizer(EntityType.LeakRate, Patterns.Create(
        @"(?:Leck|Verlust|[Uu]ndicht|Dichtheit|Gasverlust|Wasserverlust)[\p{L}]*[^.\n]{0,30}?(?<value>(?<![\p{N},.])(?:" + N + @")\s?%)"),
        strength: 2);

    // ── Koordinaten ──────────────────────────────────────────────────────────────
    private static readonly Recognizer DecimalPair = new PatternRecognizer(EntityType.GeoCoordinate, Patterns.Create(
        @"(?<![\p{N}.,])(?<lat>-?\d{1,2}\.\d{3,8})\s*,\s*(?<lon>-?\d{1,3}\.\d{3,8})(?![\p{N}])"),
        m => Math.Abs(Parse(m.Groups["lat"].Value)) <= 90 && Math.Abs(Parse(m.Groups["lon"].Value)) <= 180, 2);

    private static readonly Recognizer Hemisphere = new PatternRecognizer(EntityType.GeoCoordinate, Patterns.Create(
        @"(?<![\p{N}])\d{1,2}[.,]\d{2,8}\s?°?\s?[NS]\s*,?\s*\d{1,3}[.,]\d{2,8}\s?°?\s?[EOW](?![\p{L}])"), strength: 2);

    private static readonly Recognizer Dms = new PatternRecognizer(EntityType.GeoCoordinate, Patterns.Create(
        @"(?<![\p{N}])\d{1,2}°\s?\d{1,2}['′’]\s?\d{1,2}(?:[.,]\d+)?[""″”]\s?[NS]\s*,?\s*\d{1,3}°\s?\d{1,2}['′’]\s?\d{1,2}(?:[.,]\d+)?[""″”]\s?[EOW](?![\p{L}])"),
        strength: 2);

    private static readonly Recognizer DegreesMinutes = new PatternRecognizer(EntityType.GeoCoordinate, Patterns.Create(
        @"(?<![\p{L}])[NS]\s?\d{1,2}°\s?\d{1,2}[.,]\d+['′’]\s*,?\s*[EOW]\s?\d{1,3}°\s?\d{1,2}[.,]\d+['′’]"), strength: 2);

    private static readonly Recognizer Utm = new PatternRecognizer(EntityType.GeoCoordinate, Patterns.Create(
        @"(?<![\p{L}\p{N}])\d{1,2}[C-HJ-NP-X]\s?\d{6}(?:[.,]\d+)?\s\d{7}(?:[.,]\d+)?(?![\p{N}])"), strength: 2);

    private static readonly Recognizer GaussKrueger = new PatternRecognizer(EntityType.GeoCoordinate, Patterns.Create(
        @"(?<![\p{L}\p{N}])R(?:echts(?:wert)?)?\s?[:=]?\s?\d{7}(?:[.,]\d+)?\s*,?\s*H(?:och(?:wert)?)?\s?[:=]?\s?\d{7}(?:[.,]\d+)?(?![\p{N}])"),
        strength: 2);

    private static readonly Recognizer LatLon = new PatternRecognizer(EntityType.GeoCoordinate, Patterns.Create(
        @"(?<![\p{L}])(?:lat|lon|lng|latitude|longitude)\s*[=:]\s*(?<value>-?\d{1,3}[.,]\d{3,10})", RegexOptions.IgnoreCase), strength: 2);

    // ── Seriennummern ────────────────────────────────────────────────────────────
    private static readonly Recognizer SerialLabelled = Labelled.Create(EntityType.AssetSerial,
        @"Zählernummer|Zähler-?Nr\.?|Zählernr\.?|Seriennummer|Serien-?Nr\.?|S/N|SN|Gerätenummer|Geräte-?Nr\.?" +
        @"|Fabrikationsnummer|Fabrik(?:ations)?-?Nr\.?|Fabr\.?-?Nr\.?|Fabriknummer|Herstellnummer|Hersteller-?Nr\.?|Herstellernummer" +
        @"|Inventarnummer|Inventar-?Nr\.?|Equipmentnummer|Equipment-?Nr\.?|Anlagennummer|Typenschild-?Nr\.?|Werksnummer|Werk-?Nr\.?",
        strength: 3);

    /// <summary>Zählernummer nach DIN 43863-5 (Ziffer, Herstellerkürzel, Ziffern): „1ESY1160123456“.</summary>
    private static readonly Recognizer MeterId = new PatternRecognizer(EntityType.AssetSerial, Patterns.Create(
        @"(?<![\p{L}\p{N}])\d[A-Z]{3}\d{8,11}(?![\p{L}\p{N}])"), strength: 2);

    // ── Betreiber ────────────────────────────────────────────────────────────────
    private static readonly Recognizer OperatorLabelled = Labelled.Create(EntityType.OperatorId,
        @"DVGW-Code(?:nummer)?|BDEW-Code(?:nummer)?|Codenummer|Netzbetreibernummer|Netzbetreiber-?Nr\.?|Netzbetreiber-?ID" +
        @"|Betreibernummer|Betreiber-?Nr\.?|Betreiber-?ID|Marktpartner-?ID|MP-?ID|GLN|ILN|Lieferanten-?ID|Bilanzkreis(?:code)?|EIC|Unternehmensnummer",
        strength: 3);

    private static readonly Recognizer Gln = new PatternRecognizer(EntityType.OperatorId, Patterns.Create(
        @"(?<![\p{L}\p{N}])(?:98|99)\d{11}(?![\p{L}\p{N}])"), m => Checksums.IsValidGln(m.Value), 2);

    // ── Kataster ─────────────────────────────────────────────────────────────────
    private static readonly Recognizer Cadastral = new PatternRecognizer(EntityType.CadastralRef, Patterns.Create(
        @"(?<![\p{L}])(?:Gemarkung|Gmkg\.?)\s+(?<value>" + Name + @"(?:\s" + Name + @")?)" +
        @"|(?<![\p{L}])(?:Flurstück(?:e|s)?|Flurst\.|Flst\.|Flur)\s*(?:Nr\.\s*)?(?<value>\d{1,5}(?:/\d{1,5})?(?:\s?(?:,|und|u\.|sowie)\s?\d{1,5}(?:/\d{1,5})?)*)(?![\d/])" +
        @"|(?<![\p{L}])Grundbuch\s(?:von\s)?(?<value>" + Name + @")" +
        @"|(?<=Grundbuch[^.\n]{0,40})(?<![\p{L}])Blatt\s(?<value>\d{1,6})(?!\d)"), strength: 3);

    // ── Prüfdaten (§ 16 BetrSichV, wiederkehrende Prüfungen) ──────────────────────
    private static readonly Recognizer InspectionDate = new PatternRecognizer(EntityType.InspectionDate, Patterns.Create(
        @"(?i:prüf|geprüft|abnahme|abgenommen|begehung|wartung|gewartet|inspektion|revision|kontrolle|kontrolliert" +
        @"|dichtheit|tüv|fällig|wiederkehrend|instandhaltung|sachkundige|sachverständigenprüfung)[\p{L}]*" +
        @"[^.!?\n\d]{0,30}?(?<value>" + Patterns.Date + ")"), strength: 2);

    // ── Stationen ────────────────────────────────────────────────────────────────
    private const string StationTypes =
        @"GDRM(?:A)?(?:-(?:Station|Anlage))?|GDRA|GDR-Anlage|GDR-Station|Gasdruckregel(?:-\s?und\s?Mess|\s?und\s?Mess)?anlage" +
        @"|Gasdruckregel(?:-\s?und\s?Mess)?station|Übergabestation|Übernahmestation|Regelstation|Messstation|Verdichterstation" +
        @"|Odorieranlage|Schieberstation|Hochbehälter|Tiefbehälter|Wasserbehälter|Wasserturm|Pumpwerk|Pumpstation" +
        @"|Druckerhöhungsanlage|Druckerhöhungsstation|Druckminderanlage|Wasserwerk|Brunnen|Quellfassung|Aufbereitungsanlage" +
        @"|Station|Anlage";

    private static readonly Regex StationRegex = Patterns.Create(
        @"(?<![\p{L}])(?:" + StationTypes + @")\s(?<value>" +
        @"(?:[A-ZÄÖÜ]{1,4}[ -](?=\d))?[A-ZÄÖÜ0-9][A-Za-zÄÖÜäöü0-9]*(?:[-.][A-Za-zÄÖÜ0-9]+)*(?=[\s,.:;)]|$)(?<=\d.*)" +
        @"|(?:(?:Am|An der|Im|Auf der|Zum|Zur)\s)?" + Name + @"(?:\s\d{1,4}[a-z]?(?![\p{L}\p{N}]))?)");

    private static readonly HashSet<string> NotAStationName = new(StringComparer.Ordinal)
    {
        "Betrieb", "Gebäude", "Bereich", "Gelände", "Anlage", "Station", "Typ", "Nr", "Gas", "Wasser", "Strom",
        "DN", "PN", "Revision", "Störung", "Wartung", "Prüfung", "Betreiber", "Nord-", "Teil", "Ebene",
        "Road", "Street", "Lane", "Avenue", "Drive", "Way", "Close", "Place", "Square", "Hill", "Park", "Manager", "Staff", // Phase 17: englisch
    };

    private static readonly Recognizer Station = new PatternRecognizer(EntityType.StationId, StationRegex,
        m => !NotAStationName.Contains(m.Groups["value"].Value.Split(' ')[0]) && NotTechnical(m.Groups["value"].Value), 2);

    private static readonly Recognizer StationLabelled = Labelled.Create(EntityType.StationId,
        @"Stationskennzeichen|Stationsnummer|Stations-?Nr\.?|Anlagenkennzeichen|Anlagen-?Nr\.?|Stations-?ID|Anlagen-?ID", strength: 3);

    // ── Netzdaten ────────────────────────────────────────────────────────────────
    private const string NetworkLabels =
        @"Leitungsabschnitt|Netzabschnitt|Netzkennzahl|Netzkennzeichen|Netz-?Nr\.?|Netznummer|Netzgebiet|Teilnetz|Netzbezirk" +
        @"|Versorgungsgebiet|Versorgungszone|Druckzone|Strang|Leitungsstrang|Versorgungsleitung|Hauptleitung|Transportleitung" +
        @"|Verteilleitung|Zubringerleitung|Haltung|Leitungs-?Nr\.?|Leitungsnummer|Trasse|Hochzone|Tiefzone";

    private static readonly Recognizer NetworkLabelled = Labelled.Create(EntityType.NetworkSegment, NetworkLabels,
        acceptValue: NotTechnical, strength: 3);

    private static readonly Recognizer NetworkNamed = new PatternRecognizer(EntityType.NetworkSegment, Patterns.Create(
        @"(?<![\p{L}])(?:Netzgebiet|Versorgungsgebiet|Netzbezirk|Teilnetz|Versorgungszone)\s(?<value>" + Name + @")"), strength: 2);

    private static double Parse(string value) => double.Parse(value.Replace(',', '.'), CultureInfo.InvariantCulture);

    // Am Ende: statische Felder werden in Textreihenfolge initialisiert.
    public static IReadOnlyList<Recognizer> All { get; } =
    [
        Station, StationLabelled, NetworkLabelled, NetworkNamed, Pressure, SafetyClass, PressureStage, LeakRate, LeakRateWords, LeakPercent,
        DecimalPair, Hemisphere, Dms, DegreesMinutes, Utm, GaussKrueger, LatLon, SerialLabelled, MeterId,
        OperatorLabelled, Gln, Cadastral, InspectionDate,
    ];
}
