using Mascoro.Infrastructure.Files.Extraction;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Mascoro.Infrastructure.Files.Sanitizing;

/// <summary>
/// Word (DOCX): Paket-Metadaten, Kommentare + Autorenliste, Änderungsverfolgung (angenommen: Einfügungen
/// bleiben, gelöschter Text verschwindet), Revisions-IDs (rsid), Vorlagenpfad, Dokumentvariablen, eigene XML-Daten.
/// </summary>
internal sealed class DocxSanitizer : IFormatSanitizer
{
    private const string WordNamespace = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    private static readonly HashSet<string> RemoveWithContent = ["del", "moveFrom"];
    private static readonly HashSet<string> Unwrap = ["ins", "moveTo"];
    private static readonly HashSet<string> RevisionMarkers =
    [
        "moveFromRangeStart", "moveFromRangeEnd", "moveToRangeStart", "moveToRangeEnd", "cellIns", "cellDel", "cellMerge",
        "customXmlInsRangeStart", "customXmlInsRangeEnd", "customXmlDelRangeStart", "customXmlDelRangeEnd",
        "customXmlMoveFromRangeStart", "customXmlMoveFromRangeEnd", "customXmlMoveToRangeStart", "customXmlMoveToRangeEnd",
    ];
    private static readonly HashSet<string> CommentMarkers = ["commentRangeStart", "commentRangeEnd", "commentReference"];

    public string FormatName => "DOCX";

    public IReadOnlyList<string> Extensions { get; } = [".docx"];

    public void Sanitize(string workingCopy, ISet<string> removed, FileEngineOptions options, CancellationToken cancellationToken)
    {
        ZipGuard.EnsureWithinLimits(workingCopy, options);

        using var doc = WordprocessingDocument.Open(workingCopy, isEditable: true, OpenXmlLimits.Settings(options));
        var main = doc.MainDocumentPart ?? throw new InvalidDataException("Kein Hauptdokument.");

        OpenXmlPackageMetadata.Strip(doc, removed);
        OpenXmlPackageMetadata.StripCustomXml(main, removed);
        StripCommentParts(main, removed);
        StripSettings(main, removed);

        var roots = new List<OpenXmlPartRootElement?> { main.Document, main.FootnotesPart?.Footnotes, main.EndnotesPart?.Endnotes };
        roots.AddRange(main.HeaderParts.Select(p => (OpenXmlPartRootElement?)p.Header));
        roots.AddRange(main.FooterParts.Select(p => (OpenXmlPartRootElement?)p.Footer));

        foreach (var root in roots.OfType<OpenXmlPartRootElement>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var deletedRows = new List<OpenXmlElement>();
            Clean(root, removed, deletedRows);
            foreach (var row in deletedRows)
                row.Remove();
            root.Save();
        }
    }

    private static void StripCommentParts(MainDocumentPart main, ISet<string> removed)
    {
        var commentParts = main.Parts.Select(p => p.OpenXmlPart)
            // Alle Kommentar-Varianten (comments, commentsExtended, commentsIds, commentsExtensible, künftige).
            .Where(p => p.GetType().Name.Contains("Comments", StringComparison.Ordinal))
            .ToList();
        if (commentParts.Count > 0)
            removed.Add("comments");
        foreach (var part in commentParts)
            main.DeletePart(part);

        if (main.WordprocessingPeoplePart is { } people)
        {
            removed.Add("comment-authors");
            main.DeletePart(people);
        }
    }

    private static void StripSettings(MainDocumentPart main, ISet<string> removed)
    {
        if (main.DocumentSettingsPart is not { Settings: { } settings } settingsPart)
            return;

        if (settings.GetFirstChild<W.AttachedTemplate>() is { } template)
        {
            removed.Add("template-path");
            if (template.Id?.Value is { } id && settingsPart.ExternalRelationships.Any(r => r.Id == id))
                settingsPart.DeleteExternalRelationship(id);
            template.Remove();
        }
        if (settings.GetFirstChild<W.DocumentVariables>() is { } variables)
        {
            removed.Add("document-variables");
            variables.Remove();
        }
        if (settings.GetFirstChild<W.Rsids>() is { } rsids)
        {
            removed.Add("revision-ids");
            rsids.Remove();
        }
        settings.Save();
    }

    /// <summary>
    /// Ein Durchgang: Kommentare, Änderungen, rsid-Attribute. Rekursiv über die XML-Tiefe — die ist durch
    /// <see cref="ZipGuard"/> begrenzt, bevor die Datei überhaupt geladen wird.
    /// </summary>
    private static void Clean(OpenXmlElement parent, ISet<string> removed, List<OpenXmlElement> deletedRows)
    {
        foreach (var child in parent.ChildElements.ToList())
        {
            if (child.NamespaceUri == WordNamespace)
            {
                var name = child.LocalName;
                if (RemoveWithContent.Contains(name))
                {
                    // Gelöschte Tabellenzeile: Annehmen heißt, die ganze Zeile entfernen.
                    if (parent is W.TableRowProperties { Parent: W.TableRow row })
                        deletedRows.Add(row);
                    removed.Add("tracked-changes");
                    child.Remove();
                    continue;
                }
                if (Unwrap.Contains(name))
                {
                    removed.Add("tracked-changes");
                    Clean(child, removed, deletedRows);
                    foreach (var grandChild in child.ChildElements.ToList())
                    {
                        grandChild.Remove();
                        child.InsertBeforeSelf(grandChild);
                    }
                    child.Remove();
                    continue;
                }
                if (RevisionMarkers.Contains(name) || name.EndsWith("Change", StringComparison.Ordinal))
                {
                    removed.Add("tracked-changes");
                    child.Remove();
                    continue;
                }
                if (CommentMarkers.Contains(name))
                {
                    removed.Add("comments");
                    var run = child.Parent as W.Run;
                    child.Remove();
                    if (run is not null && run.ChildElements.All(e => e is W.RunProperties))
                        run.Remove();
                    continue;
                }
            }

            StripRsidAttributes(child, removed);
            Clean(child, removed, deletedRows);
        }
    }

    private static void StripRsidAttributes(OpenXmlElement element, ISet<string> removed)
    {
        foreach (var attribute in element.GetAttributes())
        {
            if (attribute.NamespaceUri == WordNamespace && attribute.LocalName.StartsWith("rsid", StringComparison.Ordinal))
            {
                element.RemoveAttribute(attribute.LocalName, attribute.NamespaceUri);
                removed.Add("revision-ids");
            }
        }
    }
}
