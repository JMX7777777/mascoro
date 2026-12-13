using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Ocr;
using FluentAssertions;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace Mascoro.Infrastructure.Tests.Ocr;

/// <summary>Prüfungen der OcrEngine, die ohne installiertes Tesseract laufen.</summary>
public sealed class OcrEngineTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mascoro-ocr-tests-").FullName;
    private static readonly string Missing = Path.Combine(Path.GetTempPath(), "gibt-es-nicht", "tesseract.exe");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string Write(string name, byte[] bytes)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    [Theory]
    [InlineData("scan.png", true)]
    [InlineData("SCAN.JPG", true)]
    [InlineData("scan.jpeg", true)]
    [InlineData("scan.tif", true)]
    [InlineData("scan.tiff", true)]
    [InlineData("scan.bmp", true)]
    [InlineData("scan.pdf", true)]
    [InlineData("brief.docx", false)]
    [InlineData("notiz.txt", false)]
    [InlineData("ohne-endung", false)]
    [InlineData("", false)]
    public void Supported_formats_are_png_jpeg_tiff_bmp_and_pdf_scans(string file, bool expected)
    {
        new TesseractOcrEngine().CanProcess(file).Should().Be(expected);
    }

    [Fact]
    public async Task Relative_paths_are_rejected()
    {
        var act = () => new TesseractOcrEngine().ExtractTextFromImageAsync(Path.Combine("ordner", "scan.png"));

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Missing_file_is_reported_without_its_path()
    {
        var path = Path.Combine(_dir, "Müller_Ausweis.png");

        var act = () => new TesseractOcrEngine().ExtractTextFromImageAsync(path);

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().NotContain("Müller");
    }

    [Fact]
    public async Task Unsupported_format_is_rejected()
    {
        var act = () => new TesseractOcrEngine().ExtractTextFromImageAsync(Write("brief.docx", [1, 2, 3]));

        await act.Should().ThrowAsync<DocumentProcessingException>();
    }

    [Fact]
    public async Task File_that_only_pretends_to_be_an_image_is_rejected()
    {
        var act = () => new TesseractOcrEngine().ExtractTextFromImageAsync(Write("scan.png", "Name: Müller"u8.ToArray()));

        await act.Should().ThrowAsync<DocumentProcessingException>();
    }

    [Fact]
    public async Task Image_bomb_is_rejected_before_tesseract_is_started()
    {
        // 100.000 × 100.000 Pixel in einer 33-Byte-Datei: Tesseract würde ~10 GB Speicher anfordern.
        var engine = new TesseractOcrEngine(new OcrOptions { TesseractPath = Missing });

        var act = () => engine.ExtractTextFromImageAsync(Write("bombe.png", ImageInspectorTests.PngHeader(100_000, 100_000)));

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().Contain("groß");
    }

    [Fact]
    public async Task Files_above_the_size_limit_are_rejected()
    {
        var engine = new TesseractOcrEngine(new OcrOptions { MaxFileSizeBytes = 10 });

        var act = () => engine.ExtractTextFromImageAsync(Write("scan.png", ImageInspectorTests.PngHeader(10, 10)));

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().Contain("groß");
    }

    [Fact]
    public async Task Missing_tesseract_gives_a_clear_message_without_paths()
    {
        var engine = new TesseractOcrEngine(new OcrOptions { TesseractPath = Missing });

        engine.IsAvailable.Should().BeFalse();
        var act = () => engine.ExtractTextFromImageAsync(Write("scan.png", ImageInspectorTests.PngHeader(10, 10)));

        var error = (await act.Should().ThrowAsync<DocumentProcessingException>()).Which;
        error.Message.Should().Contain("Tesseract").And.Contain("nicht installiert").And.NotContain("gibt-es-nicht");
    }

    [Fact]
    public async Task Cancellation_is_honoured_before_any_work()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var act = () => new TesseractOcrEngine().ExtractTextFromImageAsync(Write("scan.png", ImageInspectorTests.PngHeader(10, 10)), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData("deu")]
    [InlineData("deu+eng")]
    [InlineData("chi_sim")]
    public void Valid_language_codes_are_accepted(string language)
    {
        new OcrOptions { Language = language }.Language.Should().Be(language);
    }

    [Theory]
    [InlineData("")]
    [InlineData("deu --tessdata-dir /tmp")]
    [InlineData("deu;rm")]
    [InlineData("../deu")]
    public void Language_cannot_smuggle_extra_arguments(string language)
    {
        var act = () => new OcrOptions { Language = language };

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Limits_cannot_be_switched_off()
    {
        FluentActions.Invoking(() => new OcrOptions { PageTimeout = TimeSpan.Zero }).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new OcrOptions { MaxFileSizeBytes = 0 }).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new OcrOptions { MaxPixelsPerPage = -1 }).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new OcrOptions { MaxPages = 0 }).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Scan_images_are_read_from_bytes()
    {
        // Phase 18: Seitenbilder kommen aus dem Dateiinhalt, ohne dass eine Datei geschrieben wird.
        var builder = new PdfDocumentBuilder();
        builder.AddPage(PageSize.A4).AddPng(new MemoryStream(File.ReadAllBytes(OcrFixtures.Path("pruefprotokoll_300dpi.png"))), new PdfRectangle(0, 300, 595, 842));
        builder.AddPage(PageSize.A4).AddJpeg(File.ReadAllBytes(OcrFixtures.Path("kundenbrief_scan.jpg")), new PdfRectangle(0, 300, 595, 842));

        var images = PdfScanImages.Read(builder.Build(), new OcrOptions(), default);

        images.Select(i => i.Extension).Should().Equal(".png", ".jpg");
        images.Should().OnlyContain(i => i.Data.Length > 0);
    }
}
