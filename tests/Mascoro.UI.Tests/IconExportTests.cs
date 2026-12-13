using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using FluentAssertions;
using Mascoro.UI.Theming;

namespace Mascoro.UI.Tests;

/// <summary>
/// Phase 15c — die App-Symbole entstehen aus dem Vektor-Logo. Mit <c>MASCORO_WRITE_ICONS=1</c> schreibt dieser Test sie neu
/// (z. B. nach einer Logo-Änderung); sonst prüft er, dass alle Größen da sind.
/// </summary>
public sealed class IconExportTests
{
    internal static readonly int[] Sizes = [16, 32, 48, 64, 128, 256, 512];
    internal static readonly int[] IcoSizes = [16, 32, 48, 256];

    private static string Assets => Path.Combine(ThemeServiceTests.RepositoryRoot(), "src", "Mascoro.UI", "Assets");

    [AvaloniaFact]
    public void Icons_match_the_logo()
    {
        if (Environment.GetEnvironmentVariable("MASCORO_WRITE_ICONS") == "1")
            AppIcons.WriteAll(Assets, Sizes, IcoSizes);

        foreach (var size in Sizes)
        {
            var file = Path.Combine(Assets, $"mascoro-{size}.png");
            File.Exists(file).Should().BeTrue($"{file} fehlt — mit MASCORO_WRITE_ICONS=1 erzeugen");
            using var bitmap = new Bitmap(file);
            bitmap.PixelSize.Width.Should().Be(size);
            bitmap.PixelSize.Height.Should().Be(size);
        }

        AppIcons.ReadIcoSizes(Path.Combine(Assets, "mascoro.ico")).Should().Equal(IcoSizes);
        File.Exists(Path.Combine(Assets, "mascoro.icns")).Should().BeTrue("macOS-Symbol (Phase 15f) — mit MASCORO_WRITE_ICONS=1 erzeugen");
    }

    [AvaloniaFact]
    public void Mac_icon_is_written_with_every_size_as_png()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mascoro-{Guid.NewGuid():N}.icns");
        try
        {
            AppIcons.WriteIcns(path);
            var bytes = File.ReadAllBytes(path);

            System.Text.Encoding.ASCII.GetString(bytes, 0, 4).Should().Be("icns");
            System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(4)).Should().Be(bytes.Length);
            var sizes = new List<int>();
            for (var at = 8; at < bytes.Length; at += System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(at + 4)))
            {
                var length = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(at + 4));
                using var bitmap = new Bitmap(new MemoryStream(bytes, at + 8, length - 8));
                bitmap.PixelSize.Width.Should().Be(bitmap.PixelSize.Height);
                sizes.Add(bitmap.PixelSize.Width);
            }
            sizes.Should().Equal(16, 32, 64, 128, 256, 512, 1024);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Das Logo ist eine Augenmaske: Körper gefärbt, Augen durchsichtig, darüber und darunter leer.</summary>
    [AvaloniaFact]
    public void Logo_is_an_eye_mask()
    {
        using var png = new MemoryStream();
        AppIcons.RenderPng(64, png);
        png.Position = 0;
        using var bitmap = new Bitmap(png);
        var pixels = new byte[64 * 64 * 4];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new Avalonia.PixelRect(0, 0, 64, 64), handle.AddrOfPinnedObject(), pixels.Length, 64 * 4);
        }
        finally
        {
            handle.Free();
        }
        byte Alpha(int x, int y) => pixels[(y * 64 + x) * 4 + 3];

        foreach (var (x, y) in new[] { (19, 30), (45, 30), (32, 8), (32, 56) })
            Alpha(x, y).Should().Be(0, $"({x},{y}) ist ein Auge oder liegt außerhalb der Maske");
        foreach (var (x, y) in new[] { (32, 30), (6, 28), (58, 28) })
            Alpha(x, y).Should().BeGreaterThan(200, $"({x},{y}) gehört zum Maskenkörper");
    }

    [AvaloniaFact]
    public void Rendered_logo_is_not_empty()
    {
        using var png = new MemoryStream();
        AppIcons.RenderPng(64, png);
        png.Position = 0;
        using var bitmap = new Bitmap(png);
        bitmap.PixelSize.Width.Should().Be(64);
        png.Length.Should().BeGreaterThan(300, "ein leeres Bild wäre viel kleiner");
    }
}
