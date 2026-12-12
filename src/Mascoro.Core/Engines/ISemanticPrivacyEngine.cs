using Mascoro.Core.Domain;

namespace Mascoro.Core.Engines;

/// <summary>
/// Erkennt datenschutzrelevante Informationen durch semantischen Kontext.
/// Beispiel: "der Betriebsleiter der Station Hauptstraße 42" → Person + Adresse, auch ohne expliziten Namen.
/// Umsetzung (Phase 8, Entscheidung JMX 2026-12-04): lokales Erkennungsmodell (mehrsprachiges BERT, ONNX, CPU, offline)
/// + Regeln — statt Phi-3-mini (zu langsam ohne Grafikkarte, kann Fundstellen erfinden).
/// </summary>
public interface ISemanticPrivacyEngine
{
    /// <summary>
    /// Analysiert den Dokumentkontext auf implizite Datenschutzrisiken.
    /// Ergänzt regelbasierte Erkennung (DSGVO + DVGW) um semantisches Verständnis.
    /// </summary>
    /// <param name="document">Dokument (ggf. bereits mit Entitäten).</param>
    /// <param name="cancellationToken">Abbruch-Token.</param>
    /// <returns>Dokument mit zusätzlichen semantisch erkannten Entitäten.</returns>
    Task<Document> AnalyzeContextAsync(
        Document document,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Semantische Risikoanalyse: Textstellen, die nach dem Schwärzen (<see cref="Document.Entities"/>) im Klartext
    /// bleiben und trotzdem Rückschlüsse erlauben — Rolle mit Ortsbezug, Gesundheitsangaben (Art. 9 DSGVO),
    /// Organisationen, Orte. Ändert das Dokument nicht; die Entscheidung trifft der Benutzer bzw. die Pipeline.
    /// </summary>
    Task<IReadOnlyList<PrivacyRisk>> AssessRisksAsync(
        Document document,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gibt die Version des verwendeten lokalen KI-Modells zurück (für Audit-Log).
    /// </summary>
    string ModelVersion { get; }
}
