using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Mascoro.Presentation.Theming;
using Mascoro.UI.Controls;

namespace Mascoro.UI.Theming;

/// <summary>
/// Phase 15c: erzeugt die App-Symbole (PNG in mehreren Größen + Windows-<c>.ico</c>) aus dem Vektor-Logo, in der Akzentfarbe von
/// „Hell“. Das <c>.ico</c> enthält PNG-Bilder (seit Windows Vista erlaubt). Seit Phase 15f auch <c>.icns</c> (macOS, PNG-Einträge 16–1024).
/// </summary>
public static class AppIcons
{
    public static void RenderPng(int size, Stream target)
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext())
            LogoMark.Draw(context, size, new SolidColorBrush(Color.Parse(Palettes.Light.Accent)));
        bitmap.Save(target, new PngBitmapEncoderOptions());
    }

    public static void WriteAll(string directory, IReadOnlyList<int> pngSizes, IReadOnlyList<int> icoSizes)
    {
        ArgumentNullException.ThrowIfNull(pngSizes);
        ArgumentNullException.ThrowIfNull(icoSizes);
        Directory.CreateDirectory(directory);
        foreach (var size in pngSizes)
        {
            using var file = File.Create(Path.Combine(directory, $"mascoro-{size}.png"));
            RenderPng(size, file);
        }

        var images = icoSizes.Select(size =>
        {
            using var png = new MemoryStream();
            RenderPng(size, png);
            return (size, png.ToArray());
        }).ToList();
        using var ico = new BinaryWriter(File.Create(Path.Combine(directory, "mascoro.ico")));
        ico.Write((ushort)0);
        ico.Write((ushort)1);
        ico.Write((ushort)images.Count);
        var offset = 6 + 16 * images.Count;
        foreach (var (size, data) in images)
        {
            ico.Write((byte)(size >= 256 ? 0 : size));
            ico.Write((byte)(size >= 256 ? 0 : size));
            ico.Write((byte)0);
            ico.Write((byte)0);
            ico.Write((ushort)1);
            ico.Write((ushort)32);
            ico.Write(data.Length);
            ico.Write(offset);
            offset += data.Length;
        }
        foreach (var (_, data) in images)
            ico.Write(data);
        WriteIcns(Path.Combine(directory, "mascoro.icns"));
    }

    /// <summary>Typen der <c>.icns</c>-Einträge mit PNG-Inhalt und ihre Kantenlängen.</summary>
    internal static readonly (string Type, int Size)[] IcnsEntries =
        [("icp4", 16), ("icp5", 32), ("icp6", 64), ("ic07", 128), ("ic08", 256), ("ic09", 512), ("ic10", 1024)];

    /// <summary>macOS-Symbol: Kopf „icns“ + Gesamtlänge, dann je Größe Typ + Länge + PNG (alles Big Endian).</summary>
    public static void WriteIcns(string path)
    {
        var entries = IcnsEntries.Select(e =>
        {
            using var png = new MemoryStream();
            RenderPng(e.Size, png);
            return (e.Type, Data: png.ToArray());
        }).ToList();
        using var file = File.Create(path);
        file.Write("icns"u8);
        WriteBigEndian(file, 8 + entries.Sum(e => 8 + e.Data.Length));
        foreach (var (type, data) in entries)
        {
            file.Write(System.Text.Encoding.ASCII.GetBytes(type));
            WriteBigEndian(file, 8 + data.Length);
            file.Write(data);
        }
    }

    private static void WriteBigEndian(Stream stream, int value)
    {
        Span<byte> buffer = stackalloc byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(buffer, value);
        stream.Write(buffer);
    }

    /// <summary>Kantenlängen der Bilder in einer <c>.ico</c>-Datei (0 im Eintrag = 256).</summary>
    public static IReadOnlyList<int> ReadIcoSizes(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        if (reader.ReadUInt16() != 0 || reader.ReadUInt16() != 1)
            throw new InvalidDataException("Keine .ico-Datei.");
        var count = reader.ReadUInt16();
        var sizes = new List<int>();
        for (var i = 0; i < count; i++)
        {
            var width = reader.ReadByte();
            reader.ReadBytes(15);
            sizes.Add(width == 0 ? 256 : width);
        }
        return sizes;
    }
}
