using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using Mascoro.Infrastructure.Detection.Dsgvo;

namespace Mascoro.Infrastructure.Detection;

/// <summary>
/// Erkennt personenbezogene Daten (DSGVO Art. 4 Nr. 1): Namen, E-Mail, Telefon, Anschrift, IBAN, Steuer-ID/-nummer,
/// Sozialversicherungsnummer, Geburtsdatum, IP-Adressen, Zugangsdaten und Kundennummern.
/// Regelbasiert mit Prüfziffern, vollständig offline und plattformunabhängig. Kontextbasierte KI-Erkennung folgt
/// in Phase 8 (ISemanticPrivacyEngine).
/// </summary>
public sealed class DsgvoEngine : IDsgvoEngine
{
    public Task<Document> DetectEntitiesAsync(Document document, CancellationToken cancellationToken = default) =>
        DetectionPipeline.RunAsync(document, DsgvoRecognizers.All, cancellationToken);
}
