using System.Text;
using Mascoro.Infrastructure.Files;
using Mascoro.Infrastructure.Files.Isolation;
using Mascoro.Infrastructure.Ocr;
using Mascoro.Infrastructure.Tests.Ocr;
using FluentAssertions;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace Mascoro.Infrastructure.Tests.Files.Isolation;

/// <summary>
/// Phase 18: Der Leser-Gastgeber (läuft später im abgeschotteten Prozess) beantwortet genau einen Auftrag.
/// Hier im selben Prozess über Speicherströme geprüft — der Prozessstart folgt in <c>IsolatedReaderTests</c>.
/// </summary>
public sealed class FileReaderHostTests
{
    private static ReaderResponse Answer(ReaderJob job, string extension, byte[] content,
        IReadOnlyDictionary<string, Func<byte[], string>>? testFormats = null)
    {
        var input = new MemoryStream();
        ReaderProtocol.WriteRequest(input, new ReaderRequest(job, extension, content, new FileEngineOptions(), new OcrOptions()));
        input.Position = 0;
        var output = new MemoryStream();

        FileReaderHost.Run(input, output, testFormats).Should().Be(0);

        output.Position = 0;
        return ReaderProtocol.ReadResponse(output, maxBytes: 64L * 1024 * 1024);
    }

    [Fact]
    public void Text_request_is_answered_with_the_text()
    {
        Answer(ReaderJob.Text, ".txt", Encoding.UTF8.GetBytes("Hallo Welt"))
            .Should().Be(new TextResult("Hallo Welt"));
    }

    [Fact]
    public void Unicode_text_is_unchanged()
    {
        const string text = "Grüße 🙂 Łódź ß \u202Ex";

        Answer(ReaderJob.Text, ".txt", Encoding.UTF8.GetBytes(text)).Should().Be(new TextResult(text));
    }

    [Fact]
    public void Scan_image_request_returns_the_page_images()
    {
        var builder = new PdfDocumentBuilder();
        builder.AddPage(PageSize.A4).AddPng(new MemoryStream(File.ReadAllBytes(OcrFixtures.Path("pruefprotokoll_300dpi.png"))), new PdfRectangle(0, 300, 595, 842));

        var response = Answer(ReaderJob.ScanImages, ".pdf", builder.Build());

        response.Should().BeOfType<ImagesResult>().Which.Images.Should().ContainSingle()
            .Which.Extension.Should().Be(".png");
    }

    [Fact]
    public void Unreadable_file_is_answered_with_the_everyday_message()
    {
        var response = Answer(ReaderJob.Text, ".docx", Encoding.ASCII.GetBytes("kein Word-Dokument"));

        response.Should().BeOfType<FailureResult>().Which.Message.Should().Contain("DOCX");
    }

    [Fact]
    public void Unexpected_errors_do_not_leak_their_message()
    {
        var formats = new Dictionary<string, Func<byte[], string>>
        {
            [".boom"] = _ => throw new InvalidOperationException(@"geheim D:\Akten\Brief an Erika.docx"),
        };

        Answer(ReaderJob.Text, ".boom", [1], formats)
            .Should().Be(new FailureResult("Die Datei konnte nicht gelesen werden."));
    }

    [Fact]
    public void Broken_request_gets_no_answer()
    {
        var output = new MemoryStream();

        FileReaderHost.Run(new MemoryStream([1, 2, 3, 4, 5]), output).Should().Be(2);

        output.Length.Should().Be(0);
    }

    [Fact]
    public void Response_larger_than_the_limit_is_rejected()
    {
        var stream = new MemoryStream();
        ReaderProtocol.WriteResponse(stream, new TextResult(new string('a', 100)));
        stream.Position = 0;

        var act = () => ReaderProtocol.ReadResponse(stream, maxBytes: 10);

        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void Truncated_response_is_rejected()
    {
        var stream = new MemoryStream();
        ReaderProtocol.WriteResponse(stream, new TextResult("Hallo Welt"));
        var cut = new MemoryStream(stream.ToArray()[..^3]);

        var act = () => ReaderProtocol.ReadResponse(cut, maxBytes: 1024);

        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void Garbage_instead_of_a_response_is_rejected()
    {
        var garbage = new byte[4096];
        new Random(18).NextBytes(garbage);

        var act = () => ReaderProtocol.ReadResponse(new MemoryStream(garbage), maxBytes: 1024 * 1024);

        act.Should().Throw<InvalidDataException>();
    }
}
