using System.Buffers.Binary;
using Mascoro.Core.Exceptions;

namespace Mascoro.Infrastructure.Ocr;

internal enum ImageFormat { Png, Jpeg, Tiff, Bmp }

/// <summary>Bildformat und Pixelmaße je Seite, gelesen aus dem Dateikopf.</summary>
internal sealed record ImageInfo(ImageFormat Format, IReadOnlyList<(int Width, int Height)> Pages)
{
    public bool Equals(ImageInfo? other) => other is not null && Format == other.Format && Pages.SequenceEqual(other.Pages);

    public override int GetHashCode() => HashCode.Combine(Format, Pages.Count);
}

/// <summary>
/// Liest Format und Pixelmaße aus dem Dateikopf, ohne das Bild zu entpacken. So fallen „Bildbomben“ (winzige Datei,
/// riesige Maße) auf, bevor Tesseract Speicher anfordert — und Dateien, die nur wie ein Bild heißen.
/// Das Format wird am Inhalt erkannt, nicht an der Endung.
/// </summary>
internal static class ImageInspector
{
    public static ImageInfo Inspect(Stream stream, int maxPages)
    {
        try
        {
            var head = new byte[8];
            ReadExactly(stream, 0, head);
            if (head.AsSpan().SequenceEqual((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
                return new ImageInfo(ImageFormat.Png, [Png(stream)]);
            if (head[0] == 0xFF && head[1] == 0xD8)
                return new ImageInfo(ImageFormat.Jpeg, [Jpeg(stream)]);
            if (head[0] == 'B' && head[1] == 'M')
                return new ImageInfo(ImageFormat.Bmp, [Bmp(stream)]);
            if ((head[0] == 'I' && head[1] == 'I' && head[2] == 42 && head[3] == 0) || (head[0] == 'M' && head[1] == 'M' && head[2] == 0 && head[3] == 42))
                return new ImageInfo(ImageFormat.Tiff, Tiff(stream, bigEndian: head[0] == 'M', maxPages));
        }
        catch (EndOfStreamException)
        {
        }
        catch (InvalidDataException)
        {
        }
        throw new DocumentProcessingException("Die Datei ist kein lesbares Bild (unterstützt: PNG, JPEG, TIFF, BMP) oder ist beschädigt.");
    }

    private static (int, int) Png(Stream stream)
    {
        var ihdr = new byte[25];
        ReadExactly(stream, 8, ihdr);
        if (!ihdr.AsSpan(4, 4).SequenceEqual("IHDR"u8))
            throw new InvalidDataException();
        return Size(BinaryPrimitives.ReadUInt32BigEndian(ihdr.AsSpan(8)), BinaryPrimitives.ReadUInt32BigEndian(ihdr.AsSpan(12)));
    }

    private static (int, int) Jpeg(Stream stream)
    {
        var position = 2L;
        var buffer = new byte[9];
        while (position + 4 <= stream.Length)
        {
            ReadExactly(stream, position, buffer.AsSpan(0, 2));
            if (buffer[0] != 0xFF)
                throw new InvalidDataException();
            var marker = buffer[1];
            if (marker == 0xFF)
            {
                position++; // Füllbyte
                continue;
            }
            if (marker is 0xD9 or 0xDA)
                break; // Bildende oder Bilddaten ohne vorherigen Bildkopf
            if (marker is 0x01 or >= 0xD0 and <= 0xD7)
            {
                position += 2;
                continue;
            }

            ReadExactly(stream, position + 2, buffer.AsSpan(0, 2));
            var length = BinaryPrimitives.ReadUInt16BigEndian(buffer);
            if (length < 2)
                throw new InvalidDataException();
            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
            {
                ReadExactly(stream, position + 4, buffer.AsSpan(0, 5));
                return Size(BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(3)), BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(1)));
            }
            position += 2 + length;
        }
        throw new InvalidDataException();
    }

    private static (int, int) Bmp(Stream stream)
    {
        var header = new byte[8];
        ReadExactly(stream, 18, header);
        var width = BinaryPrimitives.ReadInt32LittleEndian(header);
        var height = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
        if (width <= 0 || height == 0 || height == int.MinValue)
            throw new InvalidDataException();
        return (width, Math.Abs(height));
    }

    private static List<(int, int)> Tiff(Stream stream, bool bigEndian, int maxPages)
    {
        var buffer = new byte[12];
        uint U32(ReadOnlySpan<byte> s) => bigEndian ? BinaryPrimitives.ReadUInt32BigEndian(s) : BinaryPrimitives.ReadUInt32LittleEndian(s);
        ushort U16(ReadOnlySpan<byte> s) => bigEndian ? BinaryPrimitives.ReadUInt16BigEndian(s) : BinaryPrimitives.ReadUInt16LittleEndian(s);

        ReadExactly(stream, 4, buffer.AsSpan(0, 4));
        long offset = U32(buffer);
        var pages = new List<(int, int)>();
        var visited = new HashSet<long>();
        while (offset != 0)
        {
            if (!visited.Add(offset))
                throw new InvalidDataException(); // Schleife in der Seitenkette
            if (pages.Count == maxPages)
                throw new DocumentProcessingException($"Das Bild hat zu viele Seiten (Grenze {maxPages}).");

            ReadExactly(stream, offset, buffer.AsSpan(0, 2));
            var entries = U16(buffer);
            uint width = 0, height = 0;
            for (var i = 0; i < entries; i++)
            {
                ReadExactly(stream, offset + 2 + i * 12, buffer);
                var tag = U16(buffer);
                if (tag is not (256 or 257))
                    continue;
                var value = U16(buffer.AsSpan(2)) switch
                {
                    3 => U16(buffer.AsSpan(8)), // SHORT
                    4 => U32(buffer.AsSpan(8)), // LONG
                    _ => throw new InvalidDataException(),
                };
                if (tag == 256)
                    width = value;
                else
                    height = value;
            }
            pages.Add(Size(width, height));
            ReadExactly(stream, offset + 2 + entries * 12, buffer.AsSpan(0, 4));
            offset = U32(buffer);
        }
        return pages.Count > 0 ? pages : throw new InvalidDataException();
    }

    private static (int, int) Size(uint width, uint height) =>
        width is > 0 and <= int.MaxValue && height is > 0 and <= int.MaxValue ? ((int)width, (int)height) : throw new InvalidDataException();

    private static void ReadExactly(Stream stream, long position, Span<byte> buffer)
    {
        stream.Position = position;
        stream.ReadExactly(buffer);
    }
}
