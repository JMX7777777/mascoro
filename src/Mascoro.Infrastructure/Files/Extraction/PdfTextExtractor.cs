using Mascoro.Core.Exceptions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;

namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>
/// PDF über PdfPig (verwaltet, plattformunabhängig). Text in Lesereihenfolge, Seiten durch Leerzeile getrennt.
/// Passwortgeschützte PDFs werden abgelehnt (kein Knacken, kein Teiltext). PDFs ohne Textebene (Scans)
/// liefern keinen Text → die FileEngine bricht mit OCR-Hinweis ab (OCR folgt in Phase 7).
/// </summary>
internal sealed class PdfTextExtractor : ITextExtractor
{
    public string FormatName => "PDF";

    public IReadOnlyList<string> Extensions { get; } = [".pdf"];

    public void Extract(string filePath, TextCollector text, FileEngineOptions options, CancellationToken cancellationToken)
    {
        var bytes = File.ReadAllBytes(filePath);
        PdfStructureGuard.EnsureSafe(bytes, options);

        PdfDocument pdf;
        try
        {
            pdf = PdfDocument.Open(bytes);
        }
        catch (PdfDocumentEncryptedException)
        {
            throw new DocumentProcessingException("Die PDF-Datei ist durch ein Passwort geschützt und kann nicht gelesen werden.");
        }

        using (pdf)
        {
            foreach (var page in pdf.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                text.Append(ContentOrderTextExtractor.GetText(page).Trim());
                text.BlankLine();
            }
        }
    }
}
