using System.Text;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Files;

/// <summary>
/// RED: Allgemeines Verhalten der FileEngine — Eingaben prüfen (Zero Trust), Grenzen (D-02),
/// Fail-Closed und keine Dateinamen/Pfade in Fehlermeldungen (Dateinamen enthalten oft Personennamen).
/// </summary>
public sealed class FileEngineTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FileEngine _engine = new();

    public void Dispose() => _dir.Dispose();

    private string WriteText(string name, string text) => _dir.Write(name, Encoding.UTF8.GetBytes(text));

    [Fact]
    public void Supports_exactly_the_eight_documented_formats()
    {
        _engine.SupportedExtensions.Should().BeEquivalentTo(
            ".txt", ".csv", ".docx", ".xlsx", ".pdf", ".rtf", ".eml", ".msg");
    }

    [Fact]
    public async Task Returns_a_document_with_new_UUIDv7_id_path_text_and_no_entities_yet()
    {
        var path = WriteText("brief.txt", "Hallo Welt");

        var document = await _engine.ExtractTextAsync(path);

        document.Id.Version.Should().Be(7, "Dokument-IDs sind UUIDv7 (zeitlich sortierbar, wie die Tokens)");
        document.FilePath.Should().Be(path);
        document.RawText.Should().Be("Hallo Welt");
        document.Entities.Should().BeEmpty();
    }

    [Fact]
    public async Task Every_extraction_gets_its_own_document_id()
    {
        var path = WriteText("brief.txt", "Hallo");

        var a = await _engine.ExtractTextAsync(path);
        var b = await _engine.ExtractTextAsync(path);

        a.Id.Should().NotBe(b.Id);
    }

    [Fact]
    public async Task File_extension_is_matched_case_insensitively()
    {
        var path = WriteText("BRIEF.TXT", "Hallo");

        var document = await _engine.ExtractTextAsync(path);

        document.RawText.Should().Be("Hallo");
    }

    [Fact]
    public async Task Relative_paths_are_rejected()
    {
        var act = () => _engine.ExtractTextAsync(Path.Combine("ordner", "brief.txt"));

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Missing_file_fails_without_revealing_the_file_name()
    {
        var act = () => _engine.ExtractTextAsync(_dir.File("Max_Mustermann_Gehalt.txt"));

        var ex = (await act.Should().ThrowAsync<DocumentProcessingException>()).Which;
        ex.Message.Should().NotContain("Mustermann").And.NotContain(_dir.Path);
    }

    [Fact]
    public async Task Unsupported_format_fails_closed_and_names_only_the_extension()
    {
        var path = WriteText("Max_Mustermann.exe", "MZ");

        var act = () => _engine.ExtractTextAsync(path);

        var ex = (await act.Should().ThrowAsync<DocumentProcessingException>()).Which;
        ex.Message.Should().Contain(".exe").And.NotContain("Mustermann");
    }

    [Fact]
    public async Task File_larger_than_the_limit_is_rejected_before_reading()
    {
        var engine = new FileEngine(new FileEngineOptions { MaxFileSizeBytes = 10 });
        var path = WriteText("gross.txt", "Dieser Text ist länger als zehn Byte.");

        var act = () => engine.ExtractTextAsync(path);

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().Contain("groß");
    }

    [Fact]
    public async Task Text_longer_than_the_character_limit_is_rejected()
    {
        var engine = new FileEngine(new FileEngineOptions { MaxExtractedCharacters = 5 });
        var path = WriteText("lang.txt", "sechs!");

        var act = () => engine.ExtractTextAsync(path);

        await act.Should().ThrowAsync<DocumentProcessingException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \r\n\t ")]
    public async Task File_without_readable_text_is_rejected(string content)
    {
        var path = WriteText("leer.txt", content);

        var act = () => _engine.ExtractTextAsync(path);

        await act.Should().ThrowAsync<DocumentProcessingException>();
    }

    [Fact]
    public async Task Cancellation_is_honoured()
    {
        var path = WriteText("brief.txt", "Hallo");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => _engine.ExtractTextAsync(path, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Corrupt_file_fails_closed_with_DocumentProcessingException()
    {
        var path = _dir.Write("Max_Mustermann.docx", Encoding.UTF8.GetBytes("das ist kein Word-Dokument"));

        var act = () => _engine.ExtractTextAsync(path);

        var ex = (await act.Should().ThrowAsync<DocumentProcessingException>()).Which;
        ex.Message.Should().NotContain("Mustermann");
        ex.InnerException.Should().BeNull();
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public void Options_reject_non_positive_limits(long limit)
    {
        var act1 = () => new FileEngineOptions { MaxFileSizeBytes = limit };
        var act2 = () => new FileEngineOptions { MaxUncompressedBytes = limit };
        var act3 = () => new FileEngineOptions { MaxExtractedCharacters = (int)limit };

        act1.Should().Throw<ArgumentOutOfRangeException>();
        act2.Should().Throw<ArgumentOutOfRangeException>();
        act3.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Text_is_read_from_bytes_without_a_file()
    {
        // Phase 18: Der abgeschottete Leser bekommt nur den Inhalt, nie den Pfad.
        _engine.ExtractText(".txt", Encoding.UTF8.GetBytes("Grüße aus Köln"), default).Should().Be("Grüße aus Köln");
    }

    [Fact]
    public void Unknown_extension_from_bytes_is_rejected()
    {
        var act = () => _engine.ExtractText(".xyz", new byte[] { 1, 2, 3 }, default);

        act.Should().Throw<DocumentProcessingException>().WithMessage("*.xyz*");
    }
}
