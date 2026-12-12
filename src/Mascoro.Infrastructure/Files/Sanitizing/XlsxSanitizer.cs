using Mascoro.Infrastructure.Files.Extraction;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace Mascoro.Infrastructure.Files.Sanitizing;

/// <summary>
/// Excel (XLSX): Paket-Metadaten, Zell- und Thread-Kommentare (+ Personenliste), Benutzername der Dateifreigabe,
/// absoluter Speicherpfad (x15ac:absPath), Änderungsprotokoll freigegebener Arbeitsmappen, eigene XML-Daten.
/// </summary>
internal sealed class XlsxSanitizer : IFormatSanitizer
{
    public string FormatName => "XLSX";

    public IReadOnlyList<string> Extensions { get; } = [".xlsx"];

    public void Sanitize(string workingCopy, ISet<string> removed, FileEngineOptions options, CancellationToken cancellationToken)
    {
        ZipGuard.EnsureWithinLimits(workingCopy, options);

        using var doc = SpreadsheetDocument.Open(workingCopy, isEditable: true, OpenXmlLimits.Settings(options));
        var workbookPart = doc.WorkbookPart ?? throw new InvalidDataException("Keine Arbeitsmappe.");

        OpenXmlPackageMetadata.Strip(doc, removed);
        OpenXmlPackageMetadata.StripCustomXml(workbookPart, removed);

        foreach (var sheet in workbookPart.WorksheetParts.ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();
            StripComments(sheet, removed);
        }

        if (workbookPart.WorkbookPersonParts.ToList() is { Count: > 0 } persons)
        {
            removed.Add("comment-authors");
            foreach (var person in persons)
                workbookPart.DeletePart(person);
        }

        var revisionParts = workbookPart.Parts.Select(p => p.OpenXmlPart)
            .Where(p => p is WorkbookRevisionHeaderPart or WorkbookUserDataPart).ToList();
        if (revisionParts.Count > 0)
        {
            removed.Add("revision-log");
            foreach (var part in revisionParts)
                workbookPart.DeletePart(part);
        }

        if (workbookPart.Workbook is { } workbook)
        {
            if (workbook.FileSharing?.UserName is not null)
            {
                removed.Add("file-sharing-user");
                workbook.FileSharing.UserName = null;
            }
            foreach (var alternate in workbook.Elements<AlternateContent>().ToList())
            {
                if (alternate.Descendants().Any(e => e.LocalName == "absPath"))
                {
                    removed.Add("file-path");
                    alternate.Remove();
                }
            }
            workbook.Save();
        }
    }

    private static void StripComments(WorksheetPart sheet, ISet<string> removed)
    {
        var hadComments = false;
        if (sheet.WorksheetCommentsPart is { } comments)
        {
            sheet.DeletePart(comments);
            hadComments = true;
        }
        foreach (var threaded in sheet.WorksheetThreadedCommentsParts.ToList())
        {
            sheet.DeletePart(threaded);
            hadComments = true;
        }
        if (!hadComments)
            return;

        removed.Add("comments");
        // Die VML-Zeichnung zeigt die Kommentar-Kästchen an — sie enthält ebenfalls den Kommentartext.
        if (sheet.Worksheet?.GetFirstChild<LegacyDrawing>() is { } legacy)
        {
            if (legacy.Id?.Value is { } id && sheet.GetPartById(id) is VmlDrawingPart vml)
                sheet.DeletePart(vml);
            legacy.Remove();
        }
        sheet.Worksheet?.Save();
    }
}
