using System.Text.RegularExpressions;
using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using Mascoro.Infrastructure.Detection.Dvgw;

namespace Mascoro.Infrastructure.Detection;

/// <summary>
/// Erkennt Betriebsdaten der Gas- und Wasserversorgung (DVGW G/W/GW-Regelwerk): Stationen, Netzabschnitte,
/// Druckwerte, Sicherheitsklassen (MOP/MAOP), Leckraten, Koordinaten, Seriennummern, Betreiberkennungen,
/// Katasterangaben und Prüfdaten. Ergänzt die DSGVO-Erkennung; deren Fundstellen bleiben erhalten.
/// Regelwerksverweise („G 260“) werden erkannt, aber nicht anonymisiert.
/// </summary>
public sealed class DvgwEngine : IDvgwEngine
{
    /// <summary>Version des Erkennungskatalogs (für das Audit-Log).</summary>
    public string ActiveRulesetVersion =>
        "Mascoro-DVGW-Erkennung 1.0 (2026-12): Muster für G/W/GW-Regelwerksverweise, Druck/MOP, Leckrate, Stationen, Netze, Kataster, Prüfdaten";

    public Task<Document> DetectDvgwEntitiesAsync(Document document, CancellationToken cancellationToken = default) =>
        DetectionPipeline.RunAsync(document, DvgwRecognizers.All, cancellationToken);

    /// <summary>Gefundene Regelwerksverweise in Textreihenfolge, z. B. „G 260“, „W 400-1“, „GW 301“.</summary>
    public IReadOnlyList<string> FindRulesetReferences(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var view = TextView.Create(text);
        return ReferenceSpans.Dvgw.Matches(view.Text).Select(m => m.Groups["code"].Value).ToList();
    }
}
