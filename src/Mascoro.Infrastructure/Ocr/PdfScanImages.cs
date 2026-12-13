using System.IO.Compression;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files;
using Mascoro.Infrastructure.Files.Extraction;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Exceptions;

namespace Mascoro.Infrastructure.Ocr;

/// <summary>
/// Holt die Seitenbilder aus einem gescannten PDF (eines je Bild, in Seitenreihenfolge) — aus dem Dateiinhalt, ohne eine Datei
/// zu schreiben (Phase 18: läuft im abgeschotteten Leser). Unterstützt: verlustfrei gespeicherte Bilder (Flate, CCITT-Fax u. a. — über PdfPig nach PNG)
/// und JPEG. Fail-Closed: Ein Bild, das nicht ausgelesen werden kann (z. B. JBIG2, JPEG 2000), bricht ab, statt
/// still Text zu verlieren.
/// </summary>
internal static class PdfScanImages
{
    /// <summary>Bilder unter dieser Kantenlänge (Logos, Linien) tragen keinen lesbaren Text.</summary>
    private const int MinimumEdge = 32;

    public static IReadOnlyList<ScanImage> Read(byte[] bytes, OcrOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        PdfStructureGuard.EnsureSafe(bytes, new FileEngineOptions { MaxFileSizeBytes = options.MaxFileSizeBytes });

        PdfDocument pdf;
        try
        {
            pdf = PdfDocument.Open(bytes);
        }
        catch (PdfDocumentEncryptedException)
        {
            throw new DocumentProcessingException("Die PDF-Datei ist durch ein Passwort geschützt und kann nicht gelesen werden.");
        }

        var images = new List<ScanImage>();
        using (pdf)
        {
            if (pdf.NumberOfPages > options.MaxPages)
                throw new DocumentProcessingException($"Die PDF-Datei hat zu viele Seiten (Grenze {options.MaxPages}).");

            foreach (var page in pdf.GetPages())
            {
                foreach (var image in page.GetImages())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (image.IsImageMask || image.WidthInSamples < MinimumEdge || image.HeightInSamples < MinimumEdge)
                        continue;
                    if ((long)image.WidthInSamples * image.HeightInSamples > options.MaxPixelsPerPage)
                        throw new DocumentProcessingException("Ein Seitenbild der PDF-Datei ist zu groß für die Texterkennung.");

                    images.Add(ToScanImage(image));
                }
            }
        }
        return images;
    }

    private static ScanImage ToScanImage(IPdfImage image)
    {
        var raw = image.RawMemory.Span;
        if (raw.Length > 2 && raw[0] == 0x78)
            EnsureNoCompressionBomb(image);

        if (image.TryGetPng(out var png))
            return new ScanImage(".png", png);
        if (raw.Length > 2 && raw[0] == 0xFF && raw[1] == 0xD8)
            return new ScanImage(".jpg", raw.ToArray());
        throw new DocumentProcessingException(
            "Ein Seitenbild der PDF-Datei hat ein nicht unterstütztes Format (z. B. JBIG2 oder JPEG 2000). Bitte als PNG/TIFF scannen.");
    }

    /// <summary>
    /// Ein Flate-komprimiertes Bild darf entpackt nicht größer sein, als seine Maße erlauben (Schutz vor
    /// „Kompressionsbomben“, die PdfPig sonst vollständig im Speicher entpacken würde).
    /// </summary>
    private static void EnsureNoCompressionBomb(IPdfImage image)
    {
        var limit = (long)image.WidthInSamples * image.HeightInSamples * 4 + 1024 * 1024;
        try
        {
            using var inflater = new ZLibStream(new MemoryStream(image.RawMemory.ToArray()), CompressionMode.Decompress);
            var buffer = new byte[81920];
            long total = 0;
            int read;
            while ((read = inflater.Read(buffer)) > 0)
            {
                total += read;
                if (total > limit)
                    throw new DocumentProcessingException("Ein Seitenbild der PDF-Datei ist ungewöhnlich stark komprimiert (mögliche Kompressionsbombe).");
            }
        }
        catch (InvalidDataException)
        {
            // Kein gültiger zlib-Strom — PdfPig entscheidet beim Auslesen.
        }
    }
}

/// <summary>Ein Seitenbild aus einem gescannten PDF: Endung (<c>.png</c>/<c>.jpg</c>) und Bilddaten.</summary>
internal sealed record ScanImage(string Extension, byte[] Data);
