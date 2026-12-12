namespace Mascoro.Infrastructure.Tests.Detection;

/// <summary>
/// DVGW-Testkatalog (Masterplan Phase „DVGW-Engine“: Testkatalog erfolgreich).
/// Typische Formulierungen aus Prüfberichten, Störungsmeldungen und Netzunterlagen (G/W/GW-Regelwerke).
/// Markiert ist jeweils der identifizierende Teil — die Erkennung darf mehr abdecken (z. B. „GDRM-Station 17“).
/// </summary>
public static class DvgwCatalog
{
    public static readonly string[] Samples =
    [
        // ── Stationen ───────────────────────────────────────────────────────────
        "Prüfung der GDRM-Station ⟦StationId|17⟧ nach G 491 abgeschlossen.",
        "Stationskennzeichen ⟦StationId|DS 3001.A⟧ im Netzplan ergänzt.",
        "Die GDRA ⟦StationId|Lindenhof⟧ wird außer Betrieb genommen.",
        "Übergabestation ⟦StationId|Ü-42⟧ meldet Störung.",
        "Hochbehälter ⟦StationId|Am Kahlenberg⟧ wurde gereinigt.",
        "Pumpwerk ⟦StationId|PW 3⟧ läuft im Notbetrieb.",
        "Wasserwerk ⟦StationId|Süd⟧: Rohwasserentnahme reduziert.",
        "Druckerhöhungsanlage ⟦StationId|DEA 12⟧ ausgefallen.",
        "Gasdruckregel- und Messanlage ⟦StationId|Haarzopf 2⟧ in Revision.",
        "Brunnen ⟦StationId|B7⟧ zeigt erhöhte Nitratwerte.",

        // ── Netzdaten ───────────────────────────────────────────────────────────
        "Leitungsabschnitt ⟦NetworkSegment|LA-12-034⟧ wird erneuert.",
        "Netzkennzahl ⟦NetworkSegment|4711-03⟧ laut GIS.",
        "Strang ⟦NetworkSegment|S 17⟧ ist abgeschiebert.",
        "Das Netzgebiet ⟦NetworkSegment|Ruhr-Mitte⟧ wird aus zwei Stationen versorgt.",
        "Teilnetz ⟦NetworkSegment|TN 5⟧ hat 185 Hausanschlüsse.",
        "Druckzone ⟦NetworkSegment|DZ 3⟧ (Hochzone) betroffen.",
        "Versorgungsleitung ⟦NetworkSegment|VL-0815⟧ undicht.",
        "Haltung ⟦NetworkSegment|H-2034⟧ in der Kamerabefahrung.",

        // ── Druckwerte ──────────────────────────────────────────────────────────
        "Betriebsdruck ⟦PressureValue|4 bar⟧, Eingangsdruck ⟦PressureValue|16 bar⟧.",
        "Ausgangsdruck ⟦PressureValue|22 mbar⟧ eingestellt.",
        "Prüfdruck ⟦PressureValue|1,5 bar⟧ über 2 Stunden gehalten.",
        "Der Systemdruck beträgt ⟦PressureValue|0,1 MPa⟧.",
        "Ruhedruck ⟦PressureValue|25 mbar⟧, Fließdruck ⟦PressureValue|20,5 mbar⟧.",
        "Versorgungsdruck im Netz: ⟦PressureValue|5,2 bar⟧",
        "Luftdruck während der Messung ⟦PressureValue|1013 hPa⟧.",
        "Der Druck fiel von ⟦PressureValue|6 bar⟧ auf ⟦PressureValue|5,7 bar⟧.",
        "Einstellwert SAV ⟦PressureValue|60 mbar⟧, SBV ⟦PressureValue|45 mbar⟧.",
        "Wasserdruck am Hydranten ⟦PressureValue|4,8 bar⟧",

        // ── Sicherheitsklassen ─────────────────────────────────────────────────
        "Auslegung ⟦SafetyClass|MOP 5⟧ nach G 459-1.",
        "Fernleitung ⟦SafetyClass|MAOP 70 bar⟧.",
        "Ausgangsseite ⟦SafetyClass|MOP 100 mbar⟧, Eingangsseite ⟦SafetyClass|MOPu 16 bar⟧.",
        "Auslegungsdruck ⟦SafetyClass|DP 25⟧ gemäß DIN EN 12186.",
        "Leitung der Druckstufe ⟦SafetyClass|MD⟧ (Mitteldruck).",
        "Hochdruckleitung ⟦SafetyClass|MOP 16 bar⟧ quert die Bahn.",

        // ── Leckraten ───────────────────────────────────────────────────────────
        "Leckrate ⟦LeakRate|0,5 l/h⟧ festgestellt.",
        "Gemessene Leckmenge ⟦LeakRate|1,2 dm³/h⟧, Gebrauchsfähigkeit eingeschränkt.",
        "Leckrate ⟦LeakRate|3 ml/min⟧ an der Verschraubung.",
        "Leckrate von ⟦LeakRate|0,003 %⟧ des Jahresdurchsatzes.",
        "Gasverlust ca. ⟦LeakRate|12 l/h⟧.",
        "Spezifische Wasserverluste ⟦LeakRate|0,08 m³/(h·km)⟧.",
        "Undichtheit mit ⟦LeakRate|150 cm³/h⟧ (Grenzwert eingehalten).",

        // ── Koordinaten ─────────────────────────────────────────────────────────
        "Schieber bei ⟦GeoCoordinate|51.4556, 7.0116⟧ geschlossen.",
        "Lage: ⟦GeoCoordinate|51°27'20\"N 7°00'42\"E⟧",
        "GPS ⟦GeoCoordinate|N 51° 27.333' E 007° 00.700'⟧",
        "UTM ⟦GeoCoordinate|32U 362345 5701234⟧",
        "Gauß-Krüger ⟦GeoCoordinate|R 2573456 H 5702345⟧",
        "Standort ⟦GeoCoordinate|51,4556° N, 7,0116° O⟧",

        // ── Seriennummern ──────────────────────────────────────────────────────
        "Zählernummer ⟦AssetSerial|1ESY1160123456⟧ getauscht.",
        "Seriennummer ⟦AssetSerial|SN 2019-44871⟧",
        "Gerätenummer: ⟦AssetSerial|7GB0034512⟧",
        "Regler Typ RMG 330, Fabr.-Nr. ⟦AssetSerial|A123456⟧",
        "Herstellnummer ⟦AssetSerial|0815-4711⟧ am Typenschild.",
        "Zähler-Nr. ⟦AssetSerial|12345678⟧ abgelesen.",
        "Inventarnummer ⟦AssetSerial|INV-00321⟧",

        // ── Betreiber ───────────────────────────────────────────────────────────
        "DVGW-Codenummer ⟦OperatorId|9870419390716⟧",
        "Netzbetreibernummer: ⟦OperatorId|9870895429160⟧",
        "Marktpartner-ID ⟦OperatorId|9900830452103⟧",
        "BDEW-Code ⟦OperatorId|9907275050512⟧ im Datenaustausch.",
        "Betreiber-ID ⟦OperatorId|GW-NRW-0471⟧",
        "Absender (GLN ⟦OperatorId|4043596545414⟧)",

        // ── Kataster ────────────────────────────────────────────────────────────
        "Gemarkung ⟦CadastralRef|Altenessen⟧, Flur ⟦CadastralRef|12⟧, Flurstück ⟦CadastralRef|345/6⟧",
        "Leitungsrecht auf Flurstück ⟦CadastralRef|1234/5⟧ eingetragen.",
        "Flst. ⟦CadastralRef|87⟧ (Grundbuch von ⟦CadastralRef|Kettwig⟧ Blatt ⟦CadastralRef|4711⟧)",

        // ── Prüfdaten ───────────────────────────────────────────────────────────
        "Prüfdatum: ⟦InspectionDate|14.08.2026⟧",
        "Geprüft am ⟦InspectionDate|03.02.2025⟧ durch den Sachkundigen.",
        "Nächste Prüfung ⟦InspectionDate|08/2027⟧.",
        "Prüffrist bis ⟦InspectionDate|31.12.2027⟧",
        "Letzte wiederkehrende Prüfung: ⟦InspectionDate|März 2024⟧",
        "Abnahme am ⟦InspectionDate|12. Juni 2026⟧ erfolgt.",
        "Begehung vom ⟦InspectionDate|2026-05-04⟧ ohne Befund.",
        "Wartung zuletzt ⟦InspectionDate|11.11.2025⟧, Dichtheitsprüfung ⟦InspectionDate|12.11.2025⟧.",
    ];

    /// <summary>Fachtexte ohne schützenswerte Betriebsdaten — jede Fundstelle hier ist ein Fehlalarm.</summary>
    public static readonly string[] Negatives =
    [
        "Die Anlage wurde nach DVGW G 491 und G 495 errichtet.",
        "Arbeitsblatt W 400-1 regelt die Planung von Wasserverteilungsanlagen.",
        "Rohr DN 200 PE 100 SDR 11 nach GW 335-A2.",
        "Flansch PN 16, Temperatur 15 °C, Länge 120 m.",
        "Der Regler vom Typ RMG 330 ist bewährt.",
        "Gemäß Merkblatt G 465-3 wird das Netz regelmäßig überprüft.",
        "Die Begehung erfolgt im Frühjahr.",
        "Das Wasserwerk liefert Trinkwasser nach Trinkwasserverordnung.",
        "Seit 1998 sind 3 Pumpen im Einsatz.",
        "Kapitel 5.2 beschreibt die Druckprüfung allgemein.",
        "Die Station ist eingezäunt und videoüberwacht.",
        "Für Hochdruckleitungen gilt ein Schutzstreifen von 4 m.",
    ];

    /// <summary>Regelwerksverweise: werden erkannt (Audit), aber NICHT anonymisiert — die KI braucht sie.</summary>
    public static readonly (string Text, string[] References)[] RulesetSamples =
    [
        ("Prüfung nach DVGW G 260 und G 459-1.", ["G 260", "G 459-1"]),
        ("Arbeitsblatt W 400-1, Merkblatt GW 301 und G 465-3 beachten.", ["W 400-1", "GW 301", "G 465-3"]),
        ("Siehe DVGW-Arbeitsblatt G 491 (A).", ["G 491"]),
        ("Sachverständiger nach G 1000; Qualifikation nach GW 15.", ["G 1000", "GW 15"]),
    ];
}
