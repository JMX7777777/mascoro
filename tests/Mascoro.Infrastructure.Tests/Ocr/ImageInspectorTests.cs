using System.Buffers.Binary;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Ocr;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Ocr;

/// <summary>
/// Vorprüfung von Bildern anhand des Dateikopfs — bevor Tesseract sie bekommt. Schutz vor „Bildbomben“
/// (winzige Datei, riesige Pixelmaße) und vor Dateien, die nur so heißen wie ein Bild.
/// </summary>
public sealed class ImageInspectorTests
{
    private static ImageInfo Inspect(byte[] bytes, int maxPages = 500) => ImageInspector.Inspect(new MemoryStream(bytes), maxPages);

    internal static byte[] PngHeader(uint width, uint height)
    {
        var bytes = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16), width);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20), height);
        bytes[24] = 8;
        return bytes;
    }

    private static byte[] Jpeg(ushort width, ushort height)
    {
        var stream = new MemoryStream();
        stream.Write([0xFF, 0xD8]);                                              // SOI
        stream.Write([0xFF, 0xE0, 0x00, 0x10, .. "JFIF\0"u8, 1, 1, 0, 0, 1, 0, 1, 0, 0]); // APP0
        var sof = new byte[] { 0xFF, 0xC2, 0x00, 0x11, 8, 0, 0, 0, 0, 3, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1 };
        BinaryPrimitives.WriteUInt16BigEndian(sof.AsSpan(5), height);
        BinaryPrimitives.WriteUInt16BigEndian(sof.AsSpan(7), width);
        stream.Write(sof);
        stream.Write([0xFF, 0xDA, 0x00, 0x02]);                                  // SOS
        return stream.ToArray();
    }

    private static byte[] Bmp(int width, int height)
    {
        var bytes = new byte[54];
        bytes[0] = (byte)'B';
        bytes[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18), width);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22), height);
        return bytes;
    }

    /// <summary>TIFF mit einem IFD pro Seite (Breite als SHORT, Höhe als LONG).</summary>
    private static byte[] Tiff(bool bigEndian, params (int Width, int Height)[] pages)
    {
        var bytes = new byte[8 + pages.Length * (2 + 2 * 12 + 4)];
        void U16(int at, int v) { if (bigEndian) BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(at), (ushort)v); else BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at), (ushort)v); }
        void U32(int at, int v) { if (bigEndian) BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(at), (uint)v); else BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at), (uint)v); }

        bytes[0] = bytes[1] = (byte)(bigEndian ? 'M' : 'I');
        U16(2, 42);
        U32(4, 8);
        var at = 8;
        for (var p = 0; p < pages.Length; p++)
        {
            U16(at, 2);
            U16(at + 2, 256); U16(at + 4, 3); U32(at + 6, 1); U16(at + 10, pages[p].Width);   // ImageWidth SHORT
            U16(at + 14, 257); U16(at + 16, 4); U32(at + 18, 1); U32(at + 22, pages[p].Height); // ImageLength LONG
            var next = p + 1 < pages.Length ? at + 30 : 0;
            U32(at + 26, next);
            at += 30;
        }
        return bytes;
    }

    [Fact]
    public void Png_size_is_read_from_the_header()
    {
        Inspect(PngHeader(2480, 3508)).Should().Be(new ImageInfo(ImageFormat.Png, [(2480, 3508)]));
    }

    [Fact]
    public void Jpeg_size_is_read_from_the_frame_header()
    {
        var info = Inspect(Jpeg(1654, 2339));

        info.Format.Should().Be(ImageFormat.Jpeg);
        info.Pages.Should().Equal((1654, 2339));
    }

    [Theory]
    [InlineData(800, 600)]
    [InlineData(800, -600)] // „top-down“-BMP: negative Höhe
    public void Bmp_size_is_read_from_the_header(int width, int height)
    {
        Inspect(Bmp(width, height)).Pages.Should().Equal((800, 600));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_page_of_a_tiff_is_measured_in_both_byte_orders(bool bigEndian)
    {
        var info = Inspect(Tiff(bigEndian, (2480, 3508), (1240, 1754)));

        info.Format.Should().Be(ImageFormat.Tiff);
        info.Pages.Should().Equal((2480, 3508), (1240, 1754));
    }

    [Theory]
    [InlineData("pruefprotokoll_300dpi.png", "Png", 1)]
    [InlineData("kundenbrief_scan.jpg", "Jpeg", 1)]
    [InlineData("formular.bmp", "Bmp", 1)]
    [InlineData("wartungsbericht_2seiten.tif", "Tiff", 2)]
    public void Real_scan_files_are_recognised(string file, string format, int pages)
    {
        using var stream = File.OpenRead(OcrFixtures.Path(file));

        var info = ImageInspector.Inspect(stream, 500);

        info.Format.ToString().Should().Be(format);
        info.Pages.Should().HaveCount(pages).And.OnlyContain(p => p.Width > 1000 && p.Height > 300);
    }

    public static TheoryData<string, byte[]> NotAnImage => new()
    {
        { "Text",                 "Name;Telefon\nMüller;0201"u8.ToArray() },
        { "PDF",                  "%PDF-1.7\n"u8.ToArray() },
        { "leer",                 [] },
        { "PNG abgeschnitten",    PngHeader(10, 10)[..18] },
        { "PNG mit 0 Pixeln",     PngHeader(0, 10) },
        { "JPEG ohne Bildkopf",   [0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02] },
        { "JPEG abgeschnitten",   [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A] },
    };

    [Theory]
    [MemberData(nameof(NotAnImage))]
    public void Files_that_are_not_readable_images_are_rejected(string reason, byte[] bytes)
    {
        var act = () => Inspect(bytes);

        act.Should().Throw<DocumentProcessingException>(reason);
    }

    [Fact]
    public void Tiff_with_a_page_loop_is_rejected_instead_of_hanging()
    {
        var bytes = Tiff(false, (100, 100));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8 + 26), 8); // nächste Seite = dieselbe Seite

        var act = () => Inspect(bytes);

        act.Should().Throw<DocumentProcessingException>();
    }

    [Fact]
    public void Tiff_with_more_pages_than_allowed_is_rejected()
    {
        var act = () => Inspect(Tiff(false, (10, 10), (10, 10), (10, 10)), maxPages: 2);

        act.Should().Throw<DocumentProcessingException>();
    }
}
