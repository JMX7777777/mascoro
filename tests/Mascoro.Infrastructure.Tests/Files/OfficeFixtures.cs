using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Mascoro.Infrastructure.Tests.Files;

/// <summary>Erzeugt echte DOCX-/XLSX-Dateien für Tests (mit dem offiziellen Open-XML-SDK).</summary>
internal static class OfficeFixtures
{
    public static W.Paragraph Para(params OpenXmlElement[] content) => new(content);

    public static W.Run Run(string text) => new(new W.Text(text) { Space = SpaceProcessingModeValues.Preserve });

    public static W.Run HiddenRun(string text) =>
        new(new W.RunProperties(new W.Vanish()), new W.Text(text) { Space = SpaceProcessingModeValues.Preserve });

    public static W.InsertedRun Inserted(string text) =>
        new(Run(text)) { Id = "1", Author = "Erika Prüferin", Date = new DateTime(2024, 1, 2) };

    public static W.DeletedRun Deleted(string text) =>
        new(new W.Run(new W.DeletedText(text) { Space = SpaceProcessingModeValues.Preserve }))
        { Id = "2", Author = "Erika Prüferin", Date = new DateTime(2024, 1, 2) };

    /// <summary>Word-Dokument; <paramref name="configure"/> darf weitere Teile (Kopfzeile, Kommentare …) ergänzen.</summary>
    public static string Docx(string path, IEnumerable<OpenXmlElement> body, Action<WordprocessingDocument>? configure = null)
    {
        using var doc = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = doc.AddMainDocumentPart();
        main.Document = new W.Document(new W.Body(body));
        configure?.Invoke(doc);
        main.Document.Save();
        return path;
    }

    public static void AddHeaderAndFooter(WordprocessingDocument doc, string header, string footer)
    {
        var main = doc.MainDocumentPart!;
        var headerPart = main.AddNewPart<HeaderPart>();
        headerPart.Header = new W.Header(Para(Run(header)));
        var footerPart = main.AddNewPart<FooterPart>();
        footerPart.Footer = new W.Footer(Para(Run(footer)));
        main.Document!.Body!.Append(new W.SectionProperties(
            new W.HeaderReference { Type = W.HeaderFooterValues.Default, Id = main.GetIdOfPart(headerPart) },
            new W.FooterReference { Type = W.HeaderFooterValues.Default, Id = main.GetIdOfPart(footerPart) }));
    }

    public static void AddFootnote(WordprocessingDocument doc, string text)
    {
        var part = doc.MainDocumentPart!.AddNewPart<FootnotesPart>();
        part.Footnotes = new W.Footnotes(new W.Footnote(Para(Run(text))) { Id = 1 });
    }

    public static void AddComment(WordprocessingDocument doc, string author, string text)
    {
        var part = doc.MainDocumentPart!.AddNewPart<WordprocessingCommentsPart>();
        part.Comments = new W.Comments(new W.Comment(Para(Run(text))) { Id = "0", Author = author, Initials = "EP" });
        var firstParagraph = doc.MainDocumentPart.Document!.Body!.Elements<W.Paragraph>().First();
        firstParagraph.PrependChild(new W.CommentRangeStart { Id = "0" });
        firstParagraph.Append(new W.CommentRangeEnd { Id = "0" }, new W.Run(new W.CommentReference { Id = "0" }));
    }

    /// <summary>
    /// Präparierte Word-Datei: Hauptdokument mit <paramref name="depth"/> verschachtelten Elementen
    /// (Angriff auf rekursive Verarbeitung → Stapelüberlauf, der den ganzen Prozess beenden würde).
    /// </summary>
    public static string DeeplyNestedDocx(string path, int depth)
    {
        Docx(path, [Para(Run("x"))]);
        using var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Update);
        zip.GetEntry("word/document.xml")!.Delete();
        using var writer = new StreamWriter(zip.CreateEntry("word/document.xml").Open());
        writer.Write("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>");
        for (var i = 0; i < depth; i++) writer.Write("<w:customXml>");
        writer.Write("<w:p><w:r><w:t>tief</w:t></w:r></w:p>");
        for (var i = 0; i < depth; i++) writer.Write("</w:customXml>");
        writer.Write("</w:body></w:document>");
        return path;
    }

    public static string Xlsx(string path, Action<SpreadsheetDocument, WorkbookPart, Sheets>? sheets)
    {
        using var doc = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
        var workbook = doc.AddWorkbookPart();
        workbook.Workbook = new Workbook();
        var sheetList = workbook.Workbook.AppendChild(new Sheets());
        sheets?.Invoke(doc, workbook, sheetList);
        workbook.Workbook.Save();
        return path;
    }

    public static WorksheetPart AddSheet(WorkbookPart workbook, Sheets sheets, string name, IEnumerable<Row> rows, bool hidden = false)
    {
        var part = workbook.AddNewPart<WorksheetPart>();
        part.Worksheet = new Worksheet(new SheetData(rows));
        var sheet = new Sheet { Name = name, SheetId = (uint)(sheets.Count() + 1), Id = workbook.GetIdOfPart(part) };
        if (hidden)
            sheet.State = SheetStateValues.Hidden;
        sheets.Append(sheet);
        return part;
    }

    public static Row XRow(params Cell[] cells) => new(cells);

    public static Cell InlineText(string text) =>
        new() { DataType = CellValues.InlineString, InlineString = new InlineString(new Text(text)) };

    public static Cell Number(string value, uint? styleIndex = null) =>
        new() { CellValue = new CellValue(value), StyleIndex = styleIndex is null ? null : (UInt32Value)styleIndex.Value };

    public static Cell Shared(int index) => new() { DataType = CellValues.SharedString, CellValue = new CellValue(index.ToString()) };

    public static void AddSharedStrings(WorkbookPart workbook, params string[] strings)
    {
        var part = workbook.AddNewPart<SharedStringTablePart>();
        part.SharedStringTable = new SharedStringTable(strings.Select(s => new SharedStringItem(new Text(s))));
    }

    /// <summary>Formatvorlagen: Index 0 = Standard, Index 1 = Datum (eingebautes Format 14).</summary>
    public static void AddDateStyle(WorkbookPart workbook)
    {
        var part = workbook.AddNewPart<WorkbookStylesPart>();
        part.Stylesheet = new Stylesheet(
            new Fonts(new Font()) { Count = 1 },
            new Fills(new Fill()) { Count = 1 },
            new Borders(new Border()) { Count = 1 },
            new CellFormats(
                new CellFormat { NumberFormatId = 0 },
                new CellFormat { NumberFormatId = 14, ApplyNumberFormat = true }) { Count = 2 });
    }

    public static void AddCellComment(WorksheetPart sheet, string reference, string author, string text)
    {
        var part = sheet.AddNewPart<WorksheetCommentsPart>();
        part.Comments = new Comments(
            new Authors(new Author(author)),
            new CommentList(new Comment(new CommentText(new Text(text))) { Reference = reference, AuthorId = 0 }));
    }
}
