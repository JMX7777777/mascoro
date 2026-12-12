using System.Text;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Files;

/// <summary>
/// RED: TXT und CSV — Zeichenkodierung sicher erkennen (UTF-8/UTF-16 mit BOM, UTF-8, sonst Windows-1252),
/// damit Umlaute und Namen nicht verstümmelt werden (sonst erkennt die DSGVO-Engine sie später nicht).
/// </summary>
public sealed class PlainTextExtractionTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FileEngine _engine = new();

    static PlainTextExtractionTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public void Dispose() => _dir.Dispose();

    private async Task<string> ExtractAsync(string name, byte[] content) =>
        (await _engine.ExtractTextAsync(_dir.Write(name, content))).RawText;

    [Fact]
    public async Task Reads_UTF8_text_with_umlauts()
    {
        var text = await ExtractAsync("a.txt", Encoding.UTF8.GetBytes("Jürgen Größe, Straße 5"));

        text.Should().Be("Jürgen Größe, Straße 5");
    }

    [Fact]
    public async Task Strips_the_UTF8_byte_order_mark()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("Grüße")).ToArray();

        (await ExtractAsync("a.txt", bytes)).Should().Be("Grüße");
    }

    [Fact]
    public async Task Reads_UTF16_text_with_byte_order_mark()
    {
        var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("Müller")).ToArray();

        (await ExtractAsync("a.txt", bytes)).Should().Be("Müller");
    }

    [Fact]
    public async Task Falls_back_to_Windows_1252_for_old_German_files()
    {
        var bytes = Encoding.GetEncoding(1252).GetBytes("Gebühr: 5 € für Müller");

        (await ExtractAsync("alt.txt", bytes)).Should().Be("Gebühr: 5 € für Müller");
    }

    [Fact]
    public async Task Reads_CSV_verbatim()
    {
        const string csv = "Name;E-Mail\r\nMax Muster;max@example.de\r\n";

        (await ExtractAsync("liste.csv", Encoding.UTF8.GetBytes(csv))).Should().Be(csv);
    }

    [Fact]
    public async Task Binary_content_disguised_as_text_is_rejected()
    {
        var bytes = new byte[] { 0x48, 0x61, 0x00, 0x00, 0x01, 0x02, 0x6C, 0x6F };

        var act = () => ExtractAsync("getarnt.txt", bytes);

        await act.Should().ThrowAsync<DocumentProcessingException>();
    }
}
