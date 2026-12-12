using Mascoro.Core.Domain;

namespace Mascoro.Core.Engines;

/// <summary>
/// Liest Dateien (PDF, DOCX, XLSX, TXT, E-Mail) und extrahiert den Rohtext.
/// Unterstützt: .pdf, .docx, .xlsx, .txt, .msg, .eml
/// Fail-Closed: Bei Lesefehler wird Exception ausgelöst, kein Partial-Text zurückgegeben.
/// </summary>
public interface IFileEngine
{
    /// <summary>Extrahiert Text aus der angegebenen Datei.</summary>
    /// <param name="filePath">Absoluter Pfad zur Datei.</param>
    /// <param name="cancellationToken">Abbruch-Token.</param>
    /// <returns>Dokument mit Rohtext, noch ohne erkannte Entitäten.</returns>
    Task<Document> ExtractTextAsync(string filePath, CancellationToken cancellationToken = default);

    /// <summary>Gibt die Liste unterstützter Dateierweiterungen zurück.</summary>
    IReadOnlyList<string> SupportedExtensions { get; }
}
