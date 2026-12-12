using Mascoro.Core.Domain;

namespace Mascoro.Core.Engines;

/// <summary>
/// Entfernt Metadaten aus Dokumenten (Autor, Erstelldatum, Revisionsverlauf, etc.).
/// Wichtig für DSGVO Art. 17 (Recht auf Löschung) und technische Anonymisierung.
/// </summary>
public interface IMetaSanitizer
{
    /// <summary>
    /// Bereinigt Metadaten aus der angegebenen Datei.
    /// </summary>
    /// <param name="filePath">Absoluter Pfad zur Quelldatei.</param>
    /// <param name="outputPath">Pfad der bereinigten Ausgabedatei.</param>
    /// <param name="cancellationToken">Abbruch-Token.</param>
    /// <returns>Liste entfernter Metadaten-Keys (für Audit-Log, ohne Werte).</returns>
    Task<IReadOnlyList<string>> SanitizeAsync(
        string filePath,
        string outputPath,
        CancellationToken cancellationToken = default);
}
