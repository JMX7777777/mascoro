using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Files;

/// <summary>RED: PDF — Text aller Seiten; Passwortschutz und Scans ohne Text führen zum Abbruch (Fail-Closed).</summary>
public sealed class PdfExtractionTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FileEngine _engine = new();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public async Task Text_of_all_pages_is_read_with_pages_separated()
    {
        var path = PdfFixtures.WithPages(_dir.File("a.pdf"),
            // ASCII: Die eingebaute Standardschrift des Test-Erzeugers (PdfPig) kann keine Umlaute schreiben.
            ["Pruefbericht Station Nord\nPruefer: Hans Mueller", "Seite zwei: Leckrate 0,5 l/h"]);

        var text = (await _engine.ExtractTextAsync(path)).RawText;

        text.Should().Contain("Pruefbericht Station Nord")
            .And.Contain("Hans Mueller")
            .And.Contain("Leckrate 0,5 l/h");
        text.IndexOf("Hans Mueller", StringComparison.Ordinal)
            .Should().BeLessThan(text.IndexOf("Seite zwei", StringComparison.Ordinal));
        text.Should().MatchRegex(@"Mueller\s*\n\s*\n\s*Seite zwei", "Seiten werden durch eine Leerzeile getrennt");
    }

    [Fact]
    public async Task Password_protected_PDF_is_rejected_with_a_clear_reason()
    {
        var path = PdfFixtures.PasswordProtected(_dir.File("Max_Mustermann.pdf"));

        var act = () => _engine.ExtractTextAsync(path);

        var ex = (await act.Should().ThrowAsync<DocumentProcessingException>()).Which;
        ex.Message.Should().Contain("Passwort").And.NotContain("Mustermann");
    }

    [Fact]
    public async Task PDF_without_text_layer_is_rejected_with_OCR_hint()
    {
        var path = PdfFixtures.WithoutText(_dir.File("scan.pdf"));

        var act = () => _engine.ExtractTextAsync(path);

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().Contain("OCR");
    }
}

public sealed class HostilePdfTests : IDisposable
{
    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public async Task Extracting_an_extremely_deeply_nested_PDF_fails_cleanly_instead_of_crashing()
    {
        var path = HostilePdf.DeeplyNested(_dir.File("tief.pdf"), depth: 100_000);

        var act = () => new FileEngine().ExtractTextAsync(path);

        await act.Should().ThrowAsync<DocumentProcessingException>();
    }

    [Fact]
    public async Task Sanitizing_an_extremely_deeply_nested_PDF_fails_cleanly_instead_of_crashing()
    {
        var path = HostilePdf.DeeplyNested(_dir.File("tief.pdf"), depth: 100_000);

        var act = () => new MetaSanitizer().SanitizeAsync(path, _dir.File("sauber.pdf"));

        await act.Should().ThrowAsync<DocumentProcessingException>();
        File.Exists(_dir.File("sauber.pdf")).Should().BeFalse();
    }

    [Fact]
    public async Task Deep_nesting_hidden_in_compressed_page_content_fails_cleanly_instead_of_crashing()
    {
        var path = HostilePdf.DeeplyNestedInCompressedContent(_dir.File("versteckt.pdf"), depth: 100_000);

        var act = () => new FileEngine().ExtractTextAsync(path);

        await act.Should().ThrowAsync<DocumentProcessingException>();
    }

    [Fact]
    public async Task Compressed_PDF_unpacking_beyond_the_limit_is_rejected_as_possible_bomb()
    {
        var engine = new FileEngine(new FileEngineOptions { MaxUncompressedBytes = 50 });
        var path = HostilePdf.DeeplyNestedInCompressedContent(_dir.File("gross.pdf"), depth: 10);

        var act = () => engine.ExtractTextAsync(path);

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().Contain("entpackt");
    }

    [Fact]
    public async Task Normally_nested_compressed_PDF_is_still_read()
    {
        var path = HostilePdf.DeeplyNestedInCompressedContent(_dir.File("flach.pdf"), depth: 3);

        (await new FileEngine().ExtractTextAsync(path)).RawText.Should().Contain("tief");
    }

    [Fact]
    public async Task Normally_nested_hand_written_PDF_is_still_read()
    {
        var path = HostilePdf.DeeplyNested(_dir.File("flach.pdf"), depth: 3);

        (await new FileEngine().ExtractTextAsync(path)).RawText.Should().Contain("tief");
    }
}
