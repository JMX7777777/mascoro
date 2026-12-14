namespace Mascoro.Core.Domain;

/// <summary>
/// Klassifizierung erkannter personenbezogener / DVGW-relevanter Datenkategorien.
/// Reihenfolge: Zuerst DSGVO-Entitäten, dann DVGW-spezifische.
/// </summary>
public enum EntityType
{
    // ── DSGVO-Kategorien ─────────────────────────────────────────────────────
    Person        = 1,
    Email         = 2,
    Phone         = 3,
    Address       = 4,
    Iban          = 5,
    TaxId         = 6,
    SocialSecurity = 7,
    DateOfBirth   = 8,
    IpAddress     = 9,
    Credential    = 10,
    CustomerNumber = 11,   // Kunden-, Vertrags-, Rechnungsnummer, Marktlokation, Zählpunkt (Masterplan: „Kundennummern“)
    Place          = 12,   // Phase 19: vergröberter Ort („Kleinstadt in Niedersachsen“)
    EventDate      = 13,   // Phase 19: vergröbertes Datum („Tag im März 2026“)
    Occupation     = 14,   // Phase 19: vergröberter Beruf („Handwerksberuf“)
    Organisation   = 15,   // Phase 20: vergröberte Organisation („Energieversorger in Niedersachsen“)
    Pet            = 16,   // Phase 21: Name eines Haustiers („Kater [Haustier 1 · K7Q2]“)
    Hobby          = 17,   // Phase 21: seltenes Hobby, vergröbert zur Gruppe („Tierhobby“)

    // ── DVGW-spezifische Kategorien (G/W/GW-Regelwerke) ─────────────────────
    StationId         = 100,   // Stationskennzeichen (z.B. DS 3001.A)
    NetworkSegment    = 101,   // Netzkennzeichen (Leitungsabschnitt)
    PressureValue     = 102,   // Betriebsdruck / Prüfdruck in bar
    LeakRate          = 103,   // Leckrate (ml/h oder %)
    GeoCoordinate     = 104,   // GPS-Koordinaten einer Anlage
    AssetSerial       = 105,   // Seriennummer Zähler / Regler / Armatur
    OperatorId        = 106,   // Betreiber-ID (Versorger-Kennung)
    CadastralRef      = 107,   // Flurstücknummer / Katasterreferenz
    SafetyClass       = 108,   // Sicherheitsklasse (MOP, MAOP)
    InspectionDate    = 109,   // Prüfdatum (§16 BetrSichV)

    // ── Fallback ──────────────────────────────────────────────────────────────
    Unknown = 999
}
