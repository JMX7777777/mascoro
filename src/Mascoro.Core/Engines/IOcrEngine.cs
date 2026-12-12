using Mascoro.Core.Domain;

namespace Mascoro.Core.Engines;

/// <summary>
/// OCR-Engine für gescannte Dokumente und Bilder (PNG, JPEG, TIFF, BMP).
/// Verwendet lokal ausgeführtes Modell (offline-fähig, kein Cloud-OCR).
/// Benötigt für DVGW-Prüfprotokolle, die oft als Scan vorliegen.
/// </summary>
public interface IOcrEngine
{
    /// <summary>
    /// Extrahiert Text aus einem Bild mittels OCR.
    /// </summary>
    /// <param name="imagePath">Absoluter Pfad zum Bild.</param>
    /// <param name="cancellationToken">Abbruch-Token.</param>
    /// <returns>Erkannter Text (Rohtext, noch ohne Anonymisierung).</returns>
    Task<string> ExtractTextFromImageAsync(
        string imagePath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Prüft ob die angegebene Datei von dieser OCR-Engine verarbeitet werden kann.
    /// </summary>
    bool CanProcess(string filePath);
}
