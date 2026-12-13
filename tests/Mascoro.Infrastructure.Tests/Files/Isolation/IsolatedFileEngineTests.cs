using System.Text;
using Mascoro.Core.Exceptions;
using Mascoro.FileReader.TestHost;
using Mascoro.Infrastructure.Files;
using Mascoro.Infrastructure.Files.Isolation;
using Mascoro.Infrastructure.Ocr;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Files.Isolation;

/// <summary>Phase 18: Die App liest Dateien nur noch über den abgeschotteten Leser — Prüfungen davor bleiben im Hauptprozess.</summary>
public sealed class IsolatedFileEngineTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly IsolatedReader _reader = new(TestReader.Command, new ReaderLimits { Timeout = TimeSpan.FromSeconds(30) });

    public void Dispose() => _dir.Dispose();

    [Fact]
    public async Task Docx_is_read_through_the_reader_process()
    {
        var path = OfficeFixtures.Docx(_dir.File("bericht.docx"), [OfficeFixtures.Para(OfficeFixtures.Run("Prüfung durch Erika Muster"))]);

        var isolated = await new IsolatedFileEngine(_reader).ExtractTextAsync(path);

        isolated.RawText.Should().Be((await new FileEngine().ExtractTextAsync(path)).RawText);
        isolated.FilePath.Should().Be(path);
        isolated.Id.Version.Should().Be(7);
        _reader.LastProcessId.Should().NotBeNull();
    }

    [Fact]
    public async Task Crashing_reader_ends_in_an_everyday_message()
    {
        var path = _dir.Write("anlage.crash", [1, 2, 3]);

        var act = () => new IsolatedFileEngine(_reader, null, [".crash"]).ExtractTextAsync(path);

        (await act.Should().ThrowAsync<DocumentProcessingException>()).WithMessage(IsolatedReader.Stopped);
    }

    [Fact]
    public async Task Blank_answer_from_the_reader_is_not_accepted()
    {
        // Zweite Verteidigungslinie: Auch wenn der Leser seine eigene Prüfung umgeht, nimmt das Hauptprogramm keinen leeren Text an.
        var path = _dir.Write("leer.blank", [1]);

        var act = () => new IsolatedFileEngine(_reader, null, [".blank"]).ExtractTextAsync(path);

        (await act.Should().ThrowAsync<DocumentProcessingException>()).WithMessage(IsolatedReader.Stopped);
    }

    [Fact]
    public async Task Missing_file_is_reported_without_starting_a_process()
    {
        var act = () => new IsolatedFileEngine(_reader).ExtractTextAsync(_dir.File("fehlt.txt"));

        await act.Should().ThrowAsync<DocumentProcessingException>().WithMessage("Die Datei wurde nicht gefunden.");
        _reader.LastProcessId.Should().BeNull();
    }

    [Fact]
    public async Task Unsupported_format_is_reported_without_starting_a_process()
    {
        var path = _dir.Write("bild.xyz", [1]);

        var act = () => new IsolatedFileEngine(_reader).ExtractTextAsync(path);

        await act.Should().ThrowAsync<DocumentProcessingException>().WithMessage("*.xyz*");
        _reader.LastProcessId.Should().BeNull();
    }

    [Fact]
    public async Task Too_large_file_is_reported_without_starting_a_process()
    {
        var path = _dir.Write("gross.txt", Encoding.UTF8.GetBytes(new string('a', 2048)));

        var act = () => new IsolatedFileEngine(_reader, new FileEngineOptions { MaxFileSizeBytes = 1024 }).ExtractTextAsync(path);

        await act.Should().ThrowAsync<DocumentProcessingException>().WithMessage("*zu groß*");
        _reader.LastProcessId.Should().BeNull();
    }

    [Fact]
    public void Supports_the_same_formats_as_before()
    {
        new IsolatedFileEngine(_reader).SupportedExtensions.Should().BeEquivalentTo(new FileEngine().SupportedExtensions);
    }

    [Fact]
    public async Task Empty_text_keeps_the_message_that_leads_to_text_recognition()
    {
        var path = _dir.Write("leer.txt", Encoding.UTF8.GetBytes("   "));

        var act = () => new IsolatedFileEngine(_reader).ExtractTextAsync(path);

        await act.Should().ThrowAsync<DocumentProcessingException>().WithMessage("*keinen lesbaren Text*");
    }

    [Theory]
    [InlineData("../../ausbruch.png")]
    [InlineData(".exe")]
    [InlineData("")]
    public void Scan_images_with_a_foreign_extension_are_refused(string extension)
    {
        // Die Endung kommt aus dem Leser-Prozess — sie darf nie einen Pfad bilden.
        var working = Directory.CreateTempSubdirectory("mascoro-scan-test-");
        try
        {
            var act = () => TesseractOcrEngine.Save([new ScanImage(extension, [1, 2, 3])], working);

            act.Should().Throw<DocumentProcessingException>().WithMessage(IsolatedReader.Stopped);
            working.GetFiles("*", SearchOption.AllDirectories).Should().BeEmpty();
        }
        finally
        {
            working.Delete(recursive: true);
        }
    }
}
