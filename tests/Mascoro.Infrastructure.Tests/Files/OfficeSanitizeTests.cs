using System.IO.Compression;
using Mascoro.Infrastructure.Files;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.CustomProperties;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.VariantTypes;
using FluentAssertions;
using Ap = DocumentFormat.OpenXml.ExtendedProperties;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;
using static Mascoro.Infrastructure.Tests.Files.OfficeFixtures;

namespace Mascoro.Infrastructure.Tests.Files;

/// <summary>
/// RED: Metadaten aus Word/Excel entfernen — Autor, Firma, Vorlagenpfad, eigene Eigenschaften, Vorschaubild,
/// Kommentare (+ Autorenliste), Änderungsverfolgung (gelöschter Text!), Revisions-IDs, Dateipfade.
/// Härtester Prüfstein: In KEINEM Bestandteil der bereinigten Datei darf ein persönlicher Wert stehen,
/// der sichtbare Inhalt muss erhalten bleiben.
/// </summary>
public sealed class OfficeSanitizeTests : IDisposable
{
    private const string Author = "Erika Prüferin";
    private const string Company = "Stadtwerke Geheimstadt";
    private const string TemplatePath = @"C:\Users\erika.pruefer\Vorlagen\Bericht.dotx";

    private readonly TempDirectory _dir = new();
    private readonly MetaSanitizer _sanitizer = new();
    private readonly FileEngine _engine = new();

    public void Dispose() => _dir.Dispose();

    /// <summary>Inhalt aller Bestandteile der Office-Datei (entpackt) als Text.</summary>
    private static string AllPartsText(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        return string.Concat(zip.Entries.Select(e =>
        {
            using var reader = new StreamReader(e.Open());
            return e.FullName + "\n" + reader.ReadToEnd() + "\n";
        }));
    }

    private static void AddPackageMetadata(OpenXmlPackage doc)
    {
        doc.PackageProperties.Creator = Author;
        doc.PackageProperties.LastModifiedBy = Author;
        doc.PackageProperties.Title = "Gutachten Familie Krause";
        doc.PackageProperties.Created = new DateTime(2023, 5, 1, 8, 0, 0, DateTimeKind.Utc);
        doc.PackageProperties.Modified = new DateTime(2023, 5, 2, 9, 0, 0, DateTimeKind.Utc);

        var app = doc switch
        {
            WordprocessingDocument w => w.AddExtendedFilePropertiesPart(),
            SpreadsheetDocument s => s.AddExtendedFilePropertiesPart(),
            _ => throw new NotSupportedException(),
        };
        app.Properties = new Ap.Properties(new Ap.Company(Company), new Ap.Manager("Dr. Chef"), new Ap.Template(TemplatePath));

        var custom = doc switch
        {
            WordprocessingDocument w => w.AddCustomFilePropertiesPart(),
            SpreadsheetDocument s => s.AddCustomFilePropertiesPart(),
            _ => throw new NotSupportedException(),
        };
        custom.Properties = new Properties(new CustomDocumentProperty(new VTLPWSTR("Kunde 4711 Krause"))
        {
            FormatId = "{D5CDD505-2E9C-101B-9397-08002B2CF9AE}", PropertyId = 2, Name = "Kundennummer",
        });
    }

    private string DocxWithEverything()
    {
        var paragraph = Para(Run("Sichtbarer Inhalt bleibt. "), Inserted("Eingefügt bleibt."), Deleted("Gelöscht: Alt-Name Krause"));
        return Docx(_dir.File("quelle.docx"), [paragraph], doc =>
        {
            AddPackageMetadata(doc);
            AddComment(doc, Author, "Bitte mit Herrn Weber klären");
            var settings = doc.MainDocumentPart!.AddNewPart<DocumentSettingsPart>();
            settings.Settings = new W.Settings(
                new W.AttachedTemplate { Id = "rIdTpl" },
                new W.DocumentVariables(new W.DocumentVariable { Name = "Sachbearbeiter", Val = "Herr Weber" }),
                new W.Rsids(new W.RsidRoot { Val = "00AB12CD" }, new W.Rsid { Val = "00AB12CD" }));
            settings.AddExternalRelationship(
                "http://schemas.openxmlformats.org/officeDocument/2006/relationships/attachedTemplate",
                new Uri("file:///" + TemplatePath.Replace('\\', '/')), "rIdTpl");
            doc.MainDocumentPart.Document!.Body!.Elements<W.Paragraph>().First().RsidParagraphAddition = "00AB12CD";
        });
    }

    // ---------- DOCX ----------

    [Fact]
    public async Task Docx_no_personal_metadata_remains_in_any_part_of_the_file()
    {
        var output = _dir.File("sauber.docx");

        await _sanitizer.SanitizeAsync(DocxWithEverything(), output);

        AllPartsText(output).Should()
            .NotContain(Author).And.NotContain(Company).And.NotContain("erika.pruefer")
            .And.NotContain("Dr. Chef").And.NotContain("Krause").And.NotContain("Weber")
            .And.NotContain("00AB12CD").And.NotContain("2023-05-01");
    }

    [Fact]
    public async Task Docx_visible_content_and_accepted_insertions_are_kept()
    {
        var output = _dir.File("sauber.docx");

        await _sanitizer.SanitizeAsync(DocxWithEverything(), output);

        (await _engine.ExtractTextAsync(output)).RawText.Should().Be("Sichtbarer Inhalt bleibt. Eingefügt bleibt.");
        using var doc = WordprocessingDocument.Open(output, false);
        doc.MainDocumentPart!.Document!.Descendants<W.InsertedRun>().Should().BeEmpty("Änderungen werden angenommen");
    }

    [Fact]
    public async Task Docx_reports_what_was_removed_by_name_only()
    {
        var removed = await _sanitizer.SanitizeAsync(DocxWithEverything(), _dir.File("sauber.docx"));

        removed.Should().Contain(["core:creator", "core:lastModifiedBy", "core:title", "core:created", "app:Company",
            "app:Template", "custom-properties", "comments", "tracked-changes", "revision-ids", "template-path",
            "document-variables"]);
        string.Join("|", removed).Should().NotContain(Author).And.NotContain("Krause").And.NotContain("Weber");
        removed.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Docx_without_metadata_reports_nothing()
    {
        var source = Docx(_dir.File("schlicht.docx"), [Para(Run("Nur Text"))]);

        var removed = await _sanitizer.SanitizeAsync(source, _dir.File("sauber.docx"));

        removed.Should().BeEmpty();
    }

    [Fact]
    public async Task Docx_source_file_stays_untouched()
    {
        var source = DocxWithEverything();
        var before = await File.ReadAllBytesAsync(source);

        await _sanitizer.SanitizeAsync(source, _dir.File("sauber.docx"));

        (await File.ReadAllBytesAsync(source)).Should().Equal(before);
    }

    [Fact]
    public async Task Docx_with_extremely_deep_nesting_is_rejected_without_crashing()
    {
        var source = DeeplyNestedDocx(_dir.File("tief.docx"), depth: 100_000);

        var act = () => _sanitizer.SanitizeAsync(source, _dir.File("sauber.docx"));

        (await act.Should().ThrowAsync<Mascoro.Core.Exceptions.DocumentProcessingException>())
            .Which.Message.Should().Contain("verschachtelt");
        File.Exists(_dir.File("sauber.docx")).Should().BeFalse();
    }

    // ---------- XLSX ----------

    private string XlsxWithEverything() => Xlsx(_dir.File("quelle.xlsx"), (doc, wb, sheets) =>
    {
        AddPackageMetadata(doc);
        var sheet = AddSheet(wb, sheets, "Daten", [XRow(InlineText("Sichtbarer Wert"))]);
        AddCellComment(sheet, "A1", Author, "Rückfrage an Herrn Weber");
        wb.Workbook!.FileSharing = new S.FileSharing { UserName = Author };
        wb.Workbook.AppendChild(new AlternateContent(new AlternateContentChoice(
            new OpenXmlUnknownElement("x15ac", "absPath", "http://schemas.microsoft.com/office/spreadsheetml/2010/11/ac"))
        { Requires = "x15" }));
        var absPath = wb.Workbook.Descendants<OpenXmlUnknownElement>().Single();
        absPath.SetAttribute(new OpenXmlAttribute("url", "", @"C:\Users\erika.pruefer\Dokumente\"));
    });

    [Fact]
    public async Task Xlsx_no_personal_metadata_remains_in_any_part_of_the_file()
    {
        var output = _dir.File("sauber.xlsx");

        await _sanitizer.SanitizeAsync(XlsxWithEverything(), output);

        AllPartsText(output).Should()
            .NotContain(Author).And.NotContain(Company).And.NotContain("erika.pruefer")
            .And.NotContain("Krause").And.NotContain("Weber");
    }

    [Fact]
    public async Task Xlsx_visible_content_is_kept_and_removals_are_reported()
    {
        var output = _dir.File("sauber.xlsx");

        var removed = await _sanitizer.SanitizeAsync(XlsxWithEverything(), output);

        (await _engine.ExtractTextAsync(output)).RawText.Should().Contain("Sichtbarer Wert");
        removed.Should().Contain(["core:creator", "app:Company", "custom-properties", "comments", "file-sharing-user", "file-path"]);
    }
}
