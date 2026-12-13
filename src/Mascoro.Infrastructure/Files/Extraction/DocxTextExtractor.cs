using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>
/// Word (DOCX): Haupttext, Kopf-/Fußzeilen, Fuß-/Endnoten — inklusive verstecktem Text und eingefügten
/// Änderungen (sie stehen im Dokument und müssen anonymisiert werden). Gelöschter Text der
/// Änderungsverfolgung, Feldbefehle und Kommentare gehören nicht zum Text (Kommentare entfernt der MetaSanitizer).
/// </summary>
internal sealed class DocxTextExtractor : ITextExtractor
{
    public string FormatName => "DOCX";

    public IReadOnlyList<string> Extensions { get; } = [".docx"];

    public void Extract(byte[] content, TextCollector text, FileEngineOptions options, CancellationToken cancellationToken)
    {
        ZipGuard.EnsureWithinLimits(content, options);

        using var doc = WordprocessingDocument.Open(new MemoryStream(content, writable: false), isEditable: false, OpenXmlLimits.Settings(options));
        var main = doc.MainDocumentPart ?? throw new InvalidDataException("Kein Hauptdokument.");

        var roots = new List<OpenXmlElement?>();
        roots.AddRange(main.HeaderParts.Select(p => (OpenXmlElement?)p.Header));
        roots.Add(main.Document?.Body);
        roots.Add(main.FootnotesPart?.Footnotes);
        roots.Add(main.EndnotesPart?.Endnotes);
        roots.AddRange(main.FooterParts.Select(p => (OpenXmlElement?)p.Footer));

        foreach (var root in roots.OfType<OpenXmlElement>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            Walk(root, text);
            text.BlankLine();
        }
    }

    private static void Walk(OpenXmlElement element, TextCollector text)
    {
        switch (element)
        {
            case W.Text t:
                text.Append(t.Text);
                return;
            case W.TabChar:
                text.Append('\t');
                return;
            case W.Break or W.CarriageReturn:
                text.NewLine();
                return;
            // Nicht (mehr) Teil des sichtbaren Inhalts:
            case W.DeletedRun or W.DeletedText or W.MoveFromRun or W.FieldCode or W.DeletedFieldCode:
            // Ersatzdarstellung für alte Word-Versionen — Inhalt steht doppelt im „Choice“-Zweig:
            case AlternateContentFallback:
                return;
        }

        foreach (var child in element.ChildElements)
            Walk(child, text);

        if (element is W.Paragraph)
            text.NewLine();
    }
}
