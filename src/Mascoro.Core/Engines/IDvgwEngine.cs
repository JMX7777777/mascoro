using Mascoro.Core.Domain;

namespace Mascoro.Core.Engines;

/// <summary>
/// Erkennt DVGW-spezifische Entitäten für Gas- und Wasserversorgung (G/W/GW-Regelwerke).
/// Spezialwissen: Stationskennzeichen, Netzkennnummern, Druckwerte, Leckraten,
/// Sicherheitsklassen (MOP/MAOP), Prüfdaten (§16 BetrSichV), Betreiber-IDs.
/// Dies ist die einzigartige Komponente — kein Open-Source-Equivalent gefunden (GitHub-Research).
/// </summary>
public interface IDvgwEngine
{
    /// <summary>
    /// Erkennt DVGW-spezifische Entitäten im Dokumenttext.
    /// Ergänzt die DSGVO-Erkennung um versorgungsspezifische Daten.
    /// </summary>
    /// <param name="document">Dokument (ggf. bereits mit DSGVO-Entitäten).</param>
    /// <param name="cancellationToken">Abbruch-Token.</param>
    /// <returns>Dokument mit zusätzlichen DVGW-Entitäten (merge mit bestehenden).</returns>
    Task<Document> DetectDvgwEntitiesAsync(
        Document document,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gibt die aktive Version der DVGW-Regelwerke zurück (für Audit-Log).
    /// z.B. "DVGW G 440:2021-05, W 400-1:2015-05"
    /// </summary>
    string ActiveRulesetVersion { get; }
}
