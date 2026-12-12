using Mascoro.Core.Domain;

namespace Mascoro.Core.Engines;

/// <summary>
/// Erkennt personenbezogene Daten gemäß DSGVO (Art. 4 Abs. 1):
/// Namen, E-Mail, Telefon, Adresse, IBAN, SteuerId, Sozialversicherung, Geburtsdatum, IP-Adressen.
/// Verwendet Regex + NER-Modell (ONNX Phi-3-mini für semantischen Kontext).
/// </summary>
public interface IDsgvoEngine
{
    /// <summary>
    /// Erkennt DSGVO-relevante Entitäten im Dokumenttext.
    /// </summary>
    /// <param name="document">Dokument mit extrahiertem Rohtext.</param>
    /// <param name="cancellationToken">Abbruch-Token.</param>
    /// <returns>Dokument mit erkannten DSGVO-Entitäten (Entities-Liste befüllt).</returns>
    Task<Document> DetectEntitiesAsync(
        Document document,
        CancellationToken cancellationToken = default);
}
