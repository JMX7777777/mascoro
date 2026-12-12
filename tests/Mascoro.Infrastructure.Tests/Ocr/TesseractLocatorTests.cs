using Mascoro.Infrastructure.Ocr;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Ocr;

/// <summary>Tesseract finden — auf Windows, macOS und Linux an den üblichen Orten.</summary>
public sealed class TesseractLocatorTests
{
    private static readonly char Sep = Path.PathSeparator;
    private static readonly string Exe = OperatingSystem.IsWindows() ? "tesseract.exe" : "tesseract";

    private static string P(params string[] parts) => Path.Combine([Path.GetTempPath(), .. parts]);

    [Fact]
    public void Configured_path_wins_if_it_exists()
    {
        var configured = P("eigen", Exe);

        TesseractLocator.Find(configured, pathVariable: null, wellKnown: [], exists: p => p == configured)
            .Should().Be(configured);
    }

    [Fact]
    public void Configured_but_missing_path_is_not_silently_replaced_by_another_installation()
    {
        var other = P("bin", Exe);

        TesseractLocator.Find(P("fehlt", Exe), pathVariable: P("bin"), wellKnown: [], exists: p => p == other)
            .Should().BeNull("eine ausdrücklich eingestellte Installation darf nicht unbemerkt ersetzt werden");
    }

    [Fact]
    public void Tesseract_shipped_with_the_installer_comes_before_the_search_path()
    {
        // Phase 15f: Der Windows-Installer bringt Tesseract mit (Ordner „tesseract“ neben dem Programm).
        var bundled = P("app", "tesseract", Exe);
        var inPath = P("bin", Exe);

        TesseractLocator.Find(null, pathVariable: P("bin"), wellKnown: [], exists: p => p == bundled || p == inPath, bundled: bundled)
            .Should().Be(bundled);
        TesseractLocator.Find(inPath, pathVariable: null, wellKnown: [], exists: p => p == bundled || p == inPath, bundled: bundled)
            .Should().Be(inPath, "eine ausdrücklich eingestellte Installation gewinnt");
        TesseractLocator.BundledPath(P("app")).Should().Be(bundled);
    }

    [Fact]
    public void Language_data_next_to_the_program_is_passed_explicitly()
    {
        var exe = P("app", "tesseract", Exe);
        var tessdata = P("app", "tesseract", "tessdata");

        TesseractLocator.TessdataFor(exe, configured: null, directoryExists: d => d == tessdata).Should().Be(tessdata);
        TesseractLocator.TessdataFor(exe, configured: P("eigen"), directoryExists: _ => true).Should().Be(P("eigen"));
        TesseractLocator.TessdataFor(exe, configured: null, directoryExists: _ => false).Should().BeNull("Systeminstallationen finden ihre Sprachdaten selbst");
    }

    [Fact]
    public void Runner_passes_the_language_data_next_to_a_shipped_tesseract()
    {
        var app = Directory.CreateTempSubdirectory("mascoro-tess-").FullName;
        try
        {
            var exe = Path.Combine(app, "tesseract", Exe);
            Directory.CreateDirectory(Path.Combine(app, "tesseract", "tessdata"));

            var start = TesseractRunner.CreateStartInfo(exe, "bild.png", new OcrOptions());

            start.ArgumentList.Should().ContainInConsecutiveOrder("--tessdata-dir", Path.Combine(app, "tesseract", "tessdata"));
            start.ArgumentList.Should().ContainInConsecutiveOrder("bild.png", "stdout", "-l");
        }
        finally
        {
            Directory.Delete(app, recursive: true);
        }
    }

    [Fact]
    public void Search_path_is_used_before_well_known_locations()
    {
        var inPath = P("b", Exe);
        var wellKnown = P("programme", Exe);

        TesseractLocator.Find(null, pathVariable: $"{P("a")}{Sep}{P("b")}", wellKnown: [wellKnown], exists: p => p == inPath || p == wellKnown)
            .Should().Be(inPath);
    }

    [Fact]
    public void Well_known_location_is_used_when_not_in_search_path()
    {
        var wellKnown = P("programme", Exe);

        TesseractLocator.Find(null, pathVariable: $"{P("a")}{Sep}{Sep} ", wellKnown: [P("x", Exe), wellKnown], exists: p => p == wellKnown)
            .Should().Be(wellKnown);
    }

    [Fact]
    public void Relative_entries_in_the_search_path_are_ignored()
    {
        // Ein relativer Eintrag („.“) würde ein Programm aus dem aktuellen Ordner starten — z. B. aus einem Download-Ordner.
        TesseractLocator.Find(null, pathVariable: ".", wellKnown: [], exists: _ => true).Should().BeNull();
    }

    [Fact]
    public void Nothing_found_returns_null()
    {
        TesseractLocator.Find(null, pathVariable: P("a"), wellKnown: [P("b", Exe)], exists: _ => false).Should().BeNull();
    }

    [Fact]
    public void Well_known_locations_cover_every_operating_system()
    {
        var locations = TesseractLocator.WellKnownLocations();

        if (OperatingSystem.IsWindows())
            locations.Should().Contain(l => l.EndsWith(Path.Combine("Tesseract-OCR", "tesseract.exe")));
        else if (OperatingSystem.IsMacOS())
            locations.Should().Contain("/opt/homebrew/bin/tesseract").And.Contain("/usr/local/bin/tesseract");
        else
            locations.Should().Contain("/usr/bin/tesseract");
    }
}
