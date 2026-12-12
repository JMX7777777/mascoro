using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files;
using FluentAssertions;
using W = DocumentFormat.OpenXml.Wordprocessing;
using static Mascoro.Infrastructure.Tests.Files.OfficeFixtures;

namespace Mascoro.Infrastructure.Tests.Files;

/// <summary>
/// RED: Word (DOCX) und Excel (XLSX). Alles, was im Dokument steht oder versteckt darin steckt,
/// muss im Text landen (sonst wird es später nicht anonymisiert). Gelöschter Text aus der
/// Änderungsverfolgung und Kommentare gehören nicht dazu — die entfernt der MetaSanitizer.
/// </summary>
public sealed class OfficeExtractionTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FileEngine _engine = new();

    public void Dispose() => _dir.Dispose();

    private async Task<string> TextOf(string path) => (await _engine.ExtractTextAsync(path)).RawText;

    // ---------- DOCX ----------

    [Fact]
    public async Task Docx_paragraphs_are_read_in_order_on_separate_lines()
    {
        var path = Docx(_dir.File("a.docx"), [Para(Run("Sehr geehrter Herr "), Run("Müller,")), Para(Run("vielen Dank."))]);

        (await TextOf(path)).Should().Be("Sehr geehrter Herr Müller,\nvielen Dank.");
    }

    [Fact]
    public async Task Docx_table_cells_are_read()
    {
        var table = new W.Table(new W.TableRow(
            new W.TableCell(Para(Run("Name"))), new W.TableCell(Para(Run("Erika Muster")))));
        var path = Docx(_dir.File("a.docx"), [table]);

        (await TextOf(path)).Should().Contain("Name").And.Contain("Erika Muster");
    }

    [Fact]
    public async Task Docx_headers_footers_and_footnotes_are_read()
    {
        var path = Docx(_dir.File("a.docx"), [Para(Run("Inhalt"))], doc =>
        {
            AddHeaderAndFooter(doc, "Stadtwerke Musterstadt", "Tel. 0123 456789");
            AddFootnote(doc, "Quelle: Prüfbericht Herr Schmidt");
        });

        (await TextOf(path)).Should().Contain("Inhalt")
            .And.Contain("Stadtwerke Musterstadt")
            .And.Contain("Tel. 0123 456789")
            .And.Contain("Prüfbericht Herr Schmidt");
    }

    [Fact]
    public async Task Docx_hidden_text_is_read_so_it_can_be_anonymised()
    {
        var path = Docx(_dir.File("a.docx"), [Para(Run("Sichtbar "), HiddenRun("versteckt: Max Geheim"))]);

        (await TextOf(path)).Should().Contain("Max Geheim");
    }

    [Fact]
    public async Task Docx_tracked_insertions_are_read_but_deleted_text_is_not()
    {
        var path = Docx(_dir.File("a.docx"), [Para(Run("Kunde: "), Inserted("Neu GmbH"), Deleted("Alt-Name Krause"))]);

        var text = await TextOf(path);

        text.Should().Contain("Neu GmbH");
        text.Should().NotContain("Krause");
    }

    [Fact]
    public async Task Docx_comments_are_not_part_of_the_text()
    {
        var path = Docx(_dir.File("a.docx"), [Para(Run("Vertrag"))],
            doc => AddComment(doc, "Erika Prüferin", "Bitte mit Herrn Weber klären"));

        (await TextOf(path)).Should().Be("Vertrag");
    }

    [Fact]
    public async Task Docx_exceeding_the_unpacked_size_limit_is_rejected_as_possible_zip_bomb()
    {
        var engine = new FileEngine(new FileEngineOptions { MaxUncompressedBytes = 200 });
        var path = Docx(_dir.File("a.docx"), [Para(Run(new string('A', 5000)))]);

        var act = () => engine.ExtractTextAsync(path);

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().Contain("entpackt");
    }

    [Fact]
    public async Task Docx_with_extremely_deep_nesting_is_rejected_without_crashing()
    {
        var path = DeeplyNestedDocx(_dir.File("tief.docx"), depth: 100_000);

        var act = () => _engine.ExtractTextAsync(path);

        (await act.Should().ThrowAsync<Mascoro.Core.Exceptions.DocumentProcessingException>())
            .Which.Message.Should().Contain("verschachtelt");
    }

    // ---------- XLSX ----------

    [Fact]
    public async Task Xlsx_cells_are_read_row_by_row_with_tabs_and_sheet_name()
    {
        var path = Xlsx(_dir.File("a.xlsx"), (_, wb, sheets) =>
        {
            AddSharedStrings(wb, "Name", "Erika Muster");
            AddSheet(wb, sheets, "Kunden", [XRow(Shared(0), InlineText("Betrag")), XRow(Shared(1), Number("1250.5"))]);
        });

        (await TextOf(path)).Should().Be("Kunden\nName\tBetrag\nErika Muster\t1250.5");
    }

    [Fact]
    public async Task Xlsx_hidden_sheets_are_read_too()
    {
        var path = Xlsx(_dir.File("a.xlsx"), (_, wb, sheets) =>
        {
            AddSheet(wb, sheets, "Übersicht", [XRow(InlineText("Summe"))]);
            AddSheet(wb, sheets, "Intern", [XRow(InlineText("Gehalt Herr Klein"))], hidden: true);
        });

        (await TextOf(path)).Should().Contain("Gehalt Herr Klein");
    }

    [Fact]
    public async Task Xlsx_date_cells_are_shown_as_dates_not_as_serial_numbers()
    {
        // 32874 = 1990-01-01 als Excel-Seriennummer. Als Zahl würde ein Geburtsdatum später nicht erkannt.
        var path = Xlsx(_dir.File("a.xlsx"), (_, wb, sheets) =>
        {
            AddDateStyle(wb);
            AddSheet(wb, sheets, "Personal", [XRow(InlineText("Geburtstag"), Number("32874", styleIndex: 1))]);
        });

        var text = await TextOf(path);

        text.Should().Contain("1990-01-01").And.NotContain("32874");
    }

    [Fact]
    public async Task Xlsx_cell_comments_are_not_part_of_the_text()
    {
        var path = Xlsx(_dir.File("a.xlsx"), (_, wb, sheets) =>
        {
            var sheet = AddSheet(wb, sheets, "Daten", [XRow(InlineText("Wert"))]);
            AddCellComment(sheet, "A1", "Erika Prüferin", "Rückfrage an Herrn Weber");
        });

        (await TextOf(path)).Should().NotContain("Weber");
    }
}
