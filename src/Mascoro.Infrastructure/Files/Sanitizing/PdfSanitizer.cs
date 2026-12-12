using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files.Extraction;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;

namespace Mascoro.Infrastructure.Files.Sanitizing;

/// <summary>
/// PDF über PDFsharp 6.2.4 (MIT, plattformunabhängig): Dokumentinfo (Autor, Titel …), XMP-Metadaten,
/// anwendungsspezifische Daten (PieceInfo), Kommentar-/Markierungs-Anmerkungen, eingebettete Dateien,
/// JavaScript und automatische Aktionen. Die Datei wird vollständig neu geschrieben — frühere Fassungen
/// aus inkrementellen Speicherungen (die oft gelöschten Text enthalten) fallen dabei weg.
/// Links und Formularfelder bleiben erhalten.
/// </summary>
internal sealed class PdfSanitizer : IFormatSanitizer
{
    private static readonly HashSet<string> KeptAnnotationTypes = ["/Link", "/Widget"];

    public string FormatName => "PDF";

    public IReadOnlyList<string> Extensions { get; } = [".pdf"];

    public void Sanitize(string workingCopy, ISet<string> removed, FileEngineOptions options, CancellationToken cancellationToken)
    {
        var passwordRequested = false;
        var bytes = File.ReadAllBytes(workingCopy);
        PdfStructureGuard.EnsureSafe(bytes, options);

        PdfDocument? doc;
        try
        {
            using var input = new MemoryStream(bytes);
            doc = PdfReader.Open(input, PdfDocumentOpenMode.Modify, args =>
            {
                passwordRequested = true;
                args.Abort = true;
            });
        }
        catch (Exception) when (passwordRequested)
        {
            doc = null;
        }
        // Bei abgebrochener Passwortabfrage liefert PDFsharp null statt eines Fehlers.
        if (doc is null || passwordRequested)
            throw new DocumentProcessingException("Die PDF-Datei ist durch ein Passwort geschützt und kann nicht bereinigt werden.");

        using (doc)
        {
            foreach (var key in doc.Info.Elements.Keys.ToList())
            {
                if (doc.Info.Elements[key] is PdfString { Value.Length: > 0 } or PdfDate or not PdfString)
                    removed.Add("pdf:" + key.TrimStart('/'));
                doc.Info.Elements.Remove(key);
            }

            var catalog = doc.Internals.Catalog;
            RemoveKey(catalog, "/Metadata", "pdf:xmp-metadata", removed);
            RemoveKey(catalog, "/PieceInfo", "pdf:piece-info", removed);
            RemoveKey(catalog, "/AA", "pdf:actions", removed);
            if (catalog.Elements.GetObject("/OpenAction") is PdfDictionary { } openAction
                && openAction.Elements.GetName("/S") == "/JavaScript")
                RemoveKey(catalog, "/OpenAction", "pdf:javascript", removed);
            if (catalog.Elements.GetDictionary("/Names") is { } names)
            {
                RemoveKey(names, "/EmbeddedFiles", "pdf:embedded-files", removed);
                RemoveKey(names, "/JavaScript", "pdf:javascript", removed);
            }

            foreach (var page in doc.Pages)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RemoveKey(page, "/Metadata", "pdf:xmp-metadata", removed);
                RemoveKey(page, "/PieceInfo", "pdf:piece-info", removed);
                RemoveKey(page, "/AA", "pdf:actions", removed);
                StripAnnotations(page, removed);
            }

            doc.Save(workingCopy);
        }
    }

    private static void StripAnnotations(PdfPage page, ISet<string> removed)
    {
        if (page.Elements.GetArray("/Annots") is not { } annotations)
            return;

        var kept = new PdfArray(page.Owner);
        foreach (var item in annotations.Elements)
        {
            var dictionary = item is PdfReference reference ? reference.Value as PdfDictionary : item as PdfDictionary;
            if (dictionary is not null && KeptAnnotationTypes.Contains(dictionary.Elements.GetName("/Subtype")))
                kept.Elements.Add(item);
            else
                removed.Add("pdf:annotations");
        }

        if (kept.Elements.Count == 0)
            page.Elements.Remove("/Annots");
        else
            page.Elements["/Annots"] = kept;
    }

    private static void RemoveKey(PdfDictionary dictionary, string key, string reportAs, ISet<string> removed)
    {
        if (!dictionary.Elements.ContainsKey(key))
            return;
        dictionary.Elements.Remove(key);
        removed.Add(reportAs);
    }
}
