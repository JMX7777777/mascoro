namespace Mascoro.Infrastructure.Tests.Detection;

/// <summary>
/// Prüfkatalog 2 — unabhängige Messung („Holdout“). Geschrieben, NACHDEM die Regeln fertig waren; die Regeln werden
/// daran NICHT angepasst. Er misst ehrlich, wie gut die Erkennung bei unbekannten Texten ist; die Lücken stehen im
/// Phasenbericht. (Prüfkatalog 1 wurde zur Verbesserung genutzt und ist jetzt Teil von <see cref="DsgvoCatalog"/>.)
/// </summary>
public static class HoldoutCatalog
{
    public static readonly string[] Samples =
    [
        "Anwesend: Hr. ⟦Person|Pfeiffer⟧ (Netzbetrieb), Fr. Dr. ⟦Person|Ulrike Sandmann⟧ (Recht)",
        "Telefonnotiz 14:20 – Familie ⟦Person|Okonkwo⟧ ruft wegen hoher Abrechnung an, Rückruf unter ⟦Phone|0234 / 9 87 65 43⟧.",
        "Der Kunde ⟦Person|Jens-Uwe Klapproth⟧ widerspricht der Schätzung.",
        "Unterschrieben: ⟦Person|A. Brzezinski⟧",
        "Mail von ⟦Email|g.terhorst@kommunal-online.de⟧ an das Sammelpostfach.",
        "Zahlung per SEPA-Lastschrift vom Konto ⟦Iban|DE74 6422 1019 1635 3201 16⟧ (Inhaberin: ⟦Person|Petra Wollny⟧).",
        "Anschrift der Liegenschaft: ⟦Address|Zechenstraße 9⟧ in ⟦Address|44575 Castrop-Rauxel⟧",
        "Mieterin im 2. OG: Frau ⟦Person|Ewa Zielinska⟧, Tel. privat ⟦Phone|0162-7766554⟧",
        "Login für das Portal: Benutzer ⟦Credential|t.krings⟧, Passwort ⟦Credential|Hydrant!2025⟧",
        "Schadensmeldung von ⟦Person|Marius Gottschalk⟧ (geb. ⟦DateOfBirth|1979⟧)",
        "SV-Nummer des Mitarbeiters: ⟦SocialSecurity|13 110471 S 047⟧",
        "Server-Log: Anmeldung von ⟦IpAddress|192.0.2.44⟧ fehlgeschlagen.",
        "Die Steuer-Identifikationsnummer lautet ⟦TaxId|58376402791⟧.",
        "Ihr Zeichen: ⟦CustomerNumber|KA/2026/1187⟧",
        "Kundenkonto-Nr. ⟦CustomerNumber|7001-445-218⟧",
        "Ich habe gestern mit ⟦Person|Lisa⟧ aus der Leitstelle gesprochen.",
        "Im Anhang die Fotos von ⟦Person|Mustafa Erdem⟧s Hausanschluss.",
        "Ansprechpartnerin vor Ort ist Frau ⟦Person|Lüdtke⟧.",
        "Bei Fragen: ⟦Phone|+49 160 99887766⟧ oder ⟦Email|leitstelle@gwv-sued.de⟧",
        "Die GDR-Anlage ⟦StationId|Am Lohtor⟧ wurde am ⟦InspectionDate|17.09.2026⟧ gewartet.",
        "Leitung ⟦NetworkSegment|HD-07⟧ (Stahl, DN 300) zwischen den Stationen ⟦StationId|Nord⟧ und ⟦StationId|Süd⟧.",
        "Gemessener Eingangsdruck: ⟦PressureValue|3.900 mbar⟧",
        "Die zulässige Leckrate wurde mit ⟦LeakRate|0,2 Prozent⟧ überschritten.",
        "Position: ⟦GeoCoordinate|52°31′N 13°24′O⟧",
        "Gaszähler G4, Nr. ⟦AssetSerial|83 140 552⟧",
        "Netzbetreiber-Code ⟦OperatorId|9870059400004⟧",
        "Grundstück: Gemarkung ⟦CadastralRef|Bövinghausen⟧, Flur ⟦CadastralRef|4⟧, Flurstück ⟦CadastralRef|77⟧",
        "Letzte Funktionsprüfung des SAV: ⟦InspectionDate|Juli 2025⟧",
        "Ausgangsseitig ⟦SafetyClass|MOPd 1 bar⟧",
        "Das Pumpwerk ⟦StationId|Ruhrwiesen⟧ speist in die Zone ⟦NetworkSegment|West⟧.",
    ];
}
