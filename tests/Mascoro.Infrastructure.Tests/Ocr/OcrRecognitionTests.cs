using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Detection;
using Mascoro.Infrastructure.Ocr;
using Mascoro.Infrastructure.Tests.Files;
using FluentAssertions;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;
using Xunit.Abstractions;

namespace Mascoro.Infrastructure.Tests.Ocr;

/// <summary>
/// Echte Texterkennung mit installiertem Tesseract (Windows: UB-Mannheim-Build, Linux: tesseract-ocr + -deu).
/// Abnahme Masterplan: „Mindestens 90 % OCR-Genauigkeit“ — hier je Testbild gemessen.
/// </summary>
[Trait("Category", "Ocr")]
public sealed class OcrRecognitionTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mascoro-ocr-run-").FullName;
    private readonly string _workingRoot = Directory.CreateTempSubdirectory("mascoro-ocr-work-").FullName;

    public void Dispose()
    {
        Directory.Delete(_dir, recursive: true);
        Directory.Delete(_workingRoot, recursive: true);
    }

    private TesseractOcrEngine Engine(OcrOptions? options = null)
    {
        // Phase 18: Seitenbilder gescannter PDFs liest der abgeschottete Leser (hier das Testprogramm).
        var engine = new TesseractOcrEngine(options ?? new OcrOptions(), _workingRoot, new Mascoro.Infrastructure.Files.Isolation.IsolatedReader(Mascoro.FileReader.TestHost.TestReader.Command));
        engine.IsAvailable.Should().BeTrue("für diese Tests muss Tesseract mit Sprachpaket Deutsch installiert sein");
        return engine;
    }

    [Theory]
    [InlineData("pruefprotokoll_300dpi.png")]
    [InlineData("kundenbrief_scan.jpg")]
    [InlineData("stoerungsmeldung_schreibmaschine.png")]
    [InlineData("formular.bmp")]
    [InlineData("wartungsbericht_2seiten.tif")]
    public async Task Scans_are_recognised_with_at_least_90_percent_character_accuracy(string file)
    {
        var text = await Engine().ExtractTextFromImageAsync(OcrFixtures.Path(file));

        var accuracy = OcrFixtures.CharacterAccuracy(OcrFixtures.ExpectedText(file), text);
        output.WriteLine($"{file}: {accuracy:P1}");
        accuracy.Should().BeGreaterThanOrEqualTo(0.90, $"erkannt wurde:\n{text}");
    }

    [Fact]
    public async Task Personal_data_in_a_scanned_letter_is_still_detected_despite_reading_errors()
    {
        // Tesseract liest die IBAN dieses Scans als „DES89 …“ — die Prüfsumme stimmt dann nicht mehr.
        var text = await Engine().ExtractTextFromImageAsync(OcrFixtures.Path("kundenbrief_scan.jpg"));

        var result = await new DsgvoEngine().DetectEntitiesAsync(new Document(Guid.CreateVersion7(), "/scan.jpg", text, []));

        result.Entities.Should().Contain(e => e.Type == EntityType.Iban && e.OriginalValue.Contains("3704 0044 0532"));
        result.Entities.Should().Contain(e => e.Type == EntityType.Person && e.OriginalValue.Contains("Lindqvist"));
        result.Entities.Should().Contain(e => e.Type == EntityType.CustomerNumber && e.OriginalValue.Contains("4711"));
    }

    [Fact]
    public async Task All_pages_of_a_multipage_tiff_are_recognised_in_order()
    {
        var text = await Engine().ExtractTextFromImageAsync(OcrFixtures.Path("wartungsbericht_2seiten.tif"));

        text.IndexOf("Seite 1", StringComparison.Ordinal).Should().BeGreaterThanOrEqualTo(0)
            .And.BeLessThan(text.IndexOf("Seite 2", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Output_uses_plain_line_breaks_without_page_feed_characters()
    {
        var text = await Engine().ExtractTextFromImageAsync(OcrFixtures.Path("wartungsbericht_2seiten.tif"));

        text.Should().NotContain("\f").And.NotContain("\r").And.NotContain("\n\n\n");
        text.Should().Be(text.Trim());
    }

    [Fact]
    public async Task Paths_with_spaces_and_umlauts_work()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_dir, "Prüf Ordner")).FullName;
        var path = Path.Combine(folder, "Scan Müller ä.png");
        File.Copy(OcrFixtures.Path("pruefprotokoll_300dpi.png"), path);

        var text = await Engine().ExtractTextFromImageAsync(path);

        text.Should().Contain("Prüfprotokoll");
    }

    private string ScanPdf(params string[] images)
    {
        var builder = new PdfDocumentBuilder();
        foreach (var image in images)
        {
            var page = builder.AddPage(PageSize.A4);
            var area = new PdfRectangle(0, 300, 595, 842);
            var bytes = File.ReadAllBytes(OcrFixtures.Path(image));
            if (image.EndsWith(".jpg", StringComparison.Ordinal))
                page.AddJpeg(bytes, area);
            else
                page.AddPng(new MemoryStream(bytes), area);
        }
        var path = Path.Combine(_dir, "scan.pdf");
        File.WriteAllBytes(path, builder.Build());
        return path;
    }

    [Fact]
    public async Task Scanned_pdf_pages_are_recognised_in_order()
    {
        // Seite 1: verlustfrei eingebettetes Bild (FlateDecode), Seite 2: JPEG (DCTDecode) — die zwei üblichen Scan-Arten.
        var pdf = ScanPdf("pruefprotokoll_300dpi.png", "kundenbrief_scan.jpg");

        var text = await Engine().ExtractTextFromImageAsync(pdf);

        var expected = OcrFixtures.ExpectedText("pruefprotokoll_300dpi.png") + OcrFixtures.ExpectedText("kundenbrief_scan.jpg");
        var accuracy = OcrFixtures.CharacterAccuracy(expected, text);
        output.WriteLine($"PDF-Scan: {accuracy:P1}");
        accuracy.Should().BeGreaterThanOrEqualTo(0.90, text);
        text.IndexOf("Prüfprotokoll", StringComparison.Ordinal).Should().BeLessThan(text.IndexOf("Lindqvist", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Pdf_without_images_yields_no_text()
    {
        var pdf = PdfFixtures.WithPages(Path.Combine(_dir, "text.pdf"), ["Nur Text, kein Scan."]);

        var text = await Engine().ExtractTextFromImageAsync(pdf);

        text.Should().BeEmpty("eine Textebene liest die FileEngine, OCR ist nur für Bilder da");
    }

    [Fact]
    public async Task Private_working_folder_is_removed_after_a_pdf_scan()
    {
        await Engine().ExtractTextFromImageAsync(ScanPdf("pruefprotokoll_300dpi.png"));

        Directory.EnumerateFileSystemEntries(_workingRoot).Should().BeEmpty("ausgelagerte Seitenbilder enthalten Klartext");
    }

    [Fact]
    public async Task Private_working_folder_is_removed_even_when_recognition_fails()
    {
        var engine = Engine(new OcrOptions { PageTimeout = TimeSpan.FromMilliseconds(1) });

        var act = () => engine.ExtractTextFromImageAsync(ScanPdf("pruefprotokoll_300dpi.png"));

        await act.Should().ThrowAsync<DocumentProcessingException>();
        Directory.EnumerateFileSystemEntries(_workingRoot).Should().BeEmpty();
    }

    [Fact]
    public async Task Recognition_that_takes_too_long_is_stopped()
    {
        var engine = Engine(new OcrOptions { PageTimeout = TimeSpan.FromMilliseconds(1) });

        var act = () => engine.ExtractTextFromImageAsync(OcrFixtures.Path("pruefprotokoll_300dpi.png"));

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().Contain("Zeit");
    }

    [Fact]
    public async Task Cancelled_or_timed_out_tesseract_process_is_really_stopped()
    {
        var executable = TesseractLocator.Find(null);
        executable.Should().NotBeNull();
        var processIds = new List<int>();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(30));

        var act = () => TesseractRunner.RunAsync(executable!, OcrFixtures.Path("formular.bmp"), new OcrOptions(), 1, cts.Token, processIds.Add);

        await act.Should().ThrowAsync<OperationCanceledException>();
        processIds.Should().ContainSingle();
        var stillRunning = System.Diagnostics.Process.GetProcesses().Any(p => p.Id == processIds[0] && !p.HasExited);
        stillRunning.Should().BeFalse("ein abgebrochener Tesseract darf nicht unsichtbar weiterrechnen");
    }

    [Fact]
    public async Task Running_recognition_can_be_cancelled()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(30));

        var act = () => Engine().ExtractTextFromImageAsync(OcrFixtures.Path("formular.bmp"), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
