using System.Text;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Files;

/// <summary>
/// RED: RTF — eigener, robuster Leser. Steuerbefehle, Schrift-/Farbtabellen und Dokumentinfo (Autor)
/// gehören nicht zum Text; Sonderzeichen (\'fc, 荤) werden richtig dekodiert.
/// Präparierte Dateien (extreme Verschachtelung) dürfen das Programm nicht abstürzen lassen.
/// </summary>
public sealed class RtfExtractionTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FileEngine _engine = new();

    public void Dispose() => _dir.Dispose();

    private Task<string> TextOf(string rtf) => TextOf(Encoding.ASCII.GetBytes(rtf));

    private async Task<string> TextOf(byte[] bytes) =>
        (await _engine.ExtractTextAsync(_dir.Write("a.rtf", bytes))).RawText;

    private const string Header = @"{\rtf1\ansi\ansicpg1252\deff0{\fonttbl{\f0 Arial;}}{\colortbl;\red255\green0\blue0;}";

    [Fact]
    public async Task Paragraphs_become_lines_and_formatting_is_ignored()
    {
        var text = await TextOf(Header + @"\f0\fs24 Sehr geehrter Herr {\b Weber},\par vielen Dank.\par}");

        text.Should().Be("Sehr geehrter Herr Weber,\nvielen Dank.");
    }

    [Fact]
    public async Task Hex_escapes_are_decoded_with_the_document_codepage()
    {
        (await TextOf(Header + @"Gr\'fc\'dfe aus K\'f6ln\par}")).Should().Be("Grüße aus Köln");
    }

    [Fact]
    public async Task Unicode_escapes_are_decoded_and_their_fallback_characters_skipped()
    {
        // Normale Zeichenkette mit "\\u": C# wandelt \uXXXX sonst selbst in ein Zeichen um.
        (await TextOf(Header + "\\uc1 Preis 5 \\u8364? netto\\par}")).Should().Be("Preis 5 € netto");
    }

    [Fact]
    public async Task Document_info_with_author_and_hidden_destinations_are_not_text()
    {
        var rtf = Header + @"{\info{\author Erika Pruefer}{\operator Hans Admin}}{\*\generator Riched20;}Inhalt\par}";

        (await TextOf(rtf)).Should().Be("Inhalt");
    }

    [Fact]
    public async Task Escaped_braces_backslashes_and_tabs_are_kept()
    {
        (await TextOf(Header + @"a\{b\}c\\d\tab e\par}")).Should().Be("a{b}c\\d\te");
    }

    [Fact]
    public async Task Tracked_deletions_and_comments_are_not_text()
    {
        var rtf = Header + @"Kunde: {\deleted Alt-Name Krause}Neu GmbH{\*\atnauthor EP}{\*\annotation Rueckfrage Weber}\par}";

        var text = await TextOf(rtf);

        text.Should().Be("Kunde: Neu GmbH");
    }

    [Fact]
    public async Task Extremely_deep_nesting_is_rejected_without_crashing()
    {
        var bomb = @"{\rtf1 " + new string('{', 200_000) + "x" + new string('}', 200_000) + "}";

        var act = () => TextOf(bomb);

        await act.Should().ThrowAsync<DocumentProcessingException>();
    }

    [Theory]
    [InlineData("kein RTF, nur Text")]
    [InlineData(@"{\rtf1 offen ohne Ende")]
    public async Task Invalid_or_truncated_RTF_is_rejected(string content)
    {
        var act = () => TextOf(content);

        await act.Should().ThrowAsync<DocumentProcessingException>();
    }
}
