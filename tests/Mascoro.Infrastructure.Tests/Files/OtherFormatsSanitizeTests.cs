using System.Text;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files;
using FluentAssertions;
using MimeKit;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Annotations;
using PigDocument = UglyToad.PdfPig.PdfDocument;
using SharpDocument = PdfSharp.Pdf.PdfDocument;
using PdfRectangle = PdfSharp.Pdf.PdfRectangle;
using XRect = PdfSharp.Drawing.XRect;

namespace Mascoro.Infrastructure.Tests.Files;

/// <summary>
/// RED: Metadaten aus PDF, RTF und E-Mail entfernen. PDF-Ergebnisse werden mit einer anderen Bibliothek
/// (PdfPig) geprüft als der, die bereinigt (PDFsharp) — keine Selbstbestätigung.
/// </summary>
public sealed class OtherFormatsSanitizeTests : IDisposable
{
    private const string Author = "Erika Pruefer";

    private readonly TempDirectory _dir = new();
    private readonly MetaSanitizer _sanitizer = new();
    private readonly FileEngine _engine = new();

    public void Dispose() => _dir.Dispose();

    // ---------- PDF ----------

    private string PdfWithEverything()
    {
        var path = _dir.File("quelle.pdf");
        using var doc = new SharpDocument();
        doc.Info.Author = Author;
        doc.Info.Title = "Gutachten Familie Krause";
        doc.Info.Subject = "Vertraulich";
        doc.Info.Keywords = "Krause, Weber";
        doc.Info.Creator = "Word - C:\\Users\\erika.pruefer\\Bericht.docx";
        var page = doc.AddPage();
        page.Annotations.Add(new PdfTextAnnotation
        {
            Title = Author,
            Contents = "Rückfrage an Herrn Weber",
            Rectangle = new PdfRectangle(new XRect(50, 50, 20, 20)),
        });

        var xmp = new PdfDictionary(doc);
        xmp.Elements.SetName("/Type", "/Metadata");
        xmp.Elements.SetName("/Subtype", "/XML");
        xmp.CreateStream(Encoding.UTF8.GetBytes(
            "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
            "<rdf:Description xmlns:dc=\"http://purl.org/dc/elements/1.1/\"><dc:creator>" + Author +
            "</dc:creator></rdf:Description></rdf:RDF></x:xmpmeta>"));
        doc.Internals.AddObject(xmp);
        doc.Internals.Catalog.Elements.SetReference("/Metadata", xmp);

        doc.Save(path);
        return path;
    }

    [Fact]
    public async Task Pdf_document_info_xmp_and_comments_are_removed()
    {
        var output = _dir.File("sauber.pdf");

        var removed = await _sanitizer.SanitizeAsync(PdfWithEverything(), output);

        using (var pdf = PigDocument.Open(output))
        {
            pdf.NumberOfPages.Should().Be(1);
            pdf.Information.Author.Should().BeNullOrEmpty();
            pdf.Information.Title.Should().BeNullOrEmpty();
            pdf.Information.Subject.Should().BeNullOrEmpty();
            pdf.Information.Keywords.Should().BeNullOrEmpty();
            (pdf.Information.Creator ?? string.Empty).Should().NotContain("erika");
            // PDFsharp schreibt beim Speichern selbst ein neutrales XMP (Programmname, leere Felder, Zeitpunkt
            // der Bereinigung). Entscheidend: Die ursprünglichen persönlichen Angaben stehen nicht mehr darin.
            if (pdf.TryGetXmpMetadata(out var xmp))
                xmp.GetXDocument().ToString().Should().NotContain(Author).And.NotContain("Krause");
            pdf.GetPage(1).GetAnnotations().Should().BeEmpty();
        }

        Encoding.Latin1.GetString(await File.ReadAllBytesAsync(output)).Should()
            .NotContain(Author).And.NotContain("Krause").And.NotContain("Weber").And.NotContain("erika.pruefer");
        removed.Should().Contain(["pdf:Author", "pdf:Title", "pdf:Keywords", "pdf:xmp-metadata", "pdf:annotations"]);
    }

    [Fact]
    public async Task Pdf_text_content_is_kept()
    {
        var source = PdfFixtures.WithPages(_dir.File("text.pdf"), ["Inhalt Seite eins"], info => info.Author = Author);
        var output = _dir.File("sauber.pdf");

        await _sanitizer.SanitizeAsync(source, output);

        (await _engine.ExtractTextAsync(output)).RawText.Should().Contain("Inhalt Seite eins");
    }

    [Fact]
    public async Task Password_protected_pdf_is_rejected()
    {
        var source = PdfFixtures.PasswordProtected(_dir.File("geschuetzt.pdf"));

        var act = () => _sanitizer.SanitizeAsync(source, _dir.File("sauber.pdf"));

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().Contain("Passwort");
        File.Exists(_dir.File("sauber.pdf")).Should().BeFalse();
    }

    // ---------- RTF ----------

    private const string RtfWithEverything =
        @"{\rtf1\ansi\ansicpg1252{\fonttbl{\f0 Arial;}}" +
        @"{\info{\title Gutachten Krause}{\author Erika Pruefer}{\operator Erika Pruefer}{\creatim\yr2023\mo5\dy1}}" +
        @"{\*\generator Msftedit 5.41;}{\*\revtbl{Unknown;}{Erika Pruefer;}}{\*\rsidtbl \rsid1234567}" +
        @"\pard\insrsid1234567 Sichtbarer Inhalt\chatn{\*\atnid EP}{\*\atnauthor Erika Pruefer}{\*\annotation Rueckfrage Weber}\par}";

    [Fact]
    public async Task Rtf_info_revision_tables_comments_and_ids_are_removed_but_text_kept()
    {
        var source = _dir.Write("quelle.rtf", Encoding.ASCII.GetBytes(RtfWithEverything));
        var output = _dir.File("sauber.rtf");

        var removed = await _sanitizer.SanitizeAsync(source, output);

        var raw = await File.ReadAllTextAsync(output);
        raw.Should().NotContain("Pruefer").And.NotContain("Krause").And.NotContain("Weber")
            .And.NotContain("Msftedit").And.NotContain("1234567");
        (await _engine.ExtractTextAsync(output)).RawText.Should().Be("Sichtbarer Inhalt");
        removed.Should().Contain(["rtf:info", "rtf:generator", "rtf:revision-table", "rtf:comments", "rtf:revision-ids"]);
    }

    [Fact]
    public async Task Rtf_with_tracked_deletions_is_rejected_because_deleted_text_would_remain()
    {
        var source = _dir.Write("quelle.rtf", Encoding.ASCII.GetBytes(@"{\rtf1 Kunde: {\deleted Krause}Neu\par}"));

        var act = () => _sanitizer.SanitizeAsync(source, _dir.File("sauber.rtf"));

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().Contain("Änderungsverfolgung");
    }

    // ---------- EML ----------

    private string EmlWithEverything()
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress("Hans Müller", "hans@stadtwerke.de"));
        message.To.Add(new MailboxAddress("Erika Weber", "erika@example.de"));
        message.Bcc.Add(new MailboxAddress("Geheim Blind", "blind@example.de"));
        message.Subject = "Prüfbericht";
        message.MessageId = "abc123@mail.intern.stadtwerke.de";
        message.Headers.Add("Received", "from mail.intern.stadtwerke.de (10.1.2.3)");
        message.Headers.Add("X-Originating-IP", "10.1.2.3");
        message.Headers.Add("User-Agent", "Thunderbird 115 (Windows NT 10.0)");

        var body = new BodyBuilder { TextBody = "Sichtbarer Inhalt" };
        var attachment = (MimePart)body.Attachments.Add("bericht.pdf", [1, 2, 3]);
        attachment.ContentDisposition!.CreationDate = new DateTimeOffset(2023, 5, 1, 8, 0, 0, TimeSpan.Zero);
        attachment.ContentDisposition.ModificationDate = new DateTimeOffset(2023, 5, 2, 8, 0, 0, TimeSpan.Zero);
        message.Body = body.ToMessageBody();

        var path = _dir.File("quelle.eml");
        message.WriteTo(path);
        return path;
    }

    [Fact]
    public async Task Eml_technical_headers_hidden_recipients_and_attachment_dates_are_removed()
    {
        var output = _dir.File("sauber.eml");

        var removed = await _sanitizer.SanitizeAsync(EmlWithEverything(), output);

        var raw = await File.ReadAllTextAsync(output);
        raw.Should().NotContain("10.1.2.3").And.NotContain("mail.intern").And.NotContain("Thunderbird")
            .And.NotContain("blind@example.de").And.NotContain("2023");
        removed.Should().Contain(["header:Received", "header:X-Originating-IP", "header:Message-Id",
            "header:User-Agent", "header:Bcc", "attachment-dates"]);
    }

    [Fact]
    public async Task Eml_people_subject_body_and_attachments_are_kept()
    {
        var output = _dir.File("sauber.eml");

        await _sanitizer.SanitizeAsync(EmlWithEverything(), output);

        var message = await MimeMessage.LoadAsync(output);
        message.From.Mailboxes.Single().Address.Should().Be("hans@stadtwerke.de");
        message.To.Mailboxes.Single().Address.Should().Be("erika@example.de");
        message.Subject.Should().Be("Prüfbericht");
        message.TextBody.Should().Contain("Sichtbarer Inhalt");
        message.Attachments.Should().ContainSingle();
    }
}
