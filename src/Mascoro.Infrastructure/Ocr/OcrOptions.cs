using System.Text.RegularExpressions;

namespace Mascoro.Infrastructure.Ocr;

/// <summary>
/// Einstellungen und Grenzen der Texterkennung (threat-model.md D-02: präparierte oder riesige Bilder).
/// Grenzwerte ≤ 0 werden abgelehnt, damit kein Limit versehentlich abgeschaltet wird.
/// </summary>
public sealed partial class OcrOptions
{
    private readonly string? _tesseractPath;
    private readonly string? _tessdataDirectory;
    private readonly string _language = "deu";
    private readonly TimeSpan _pageTimeout = TimeSpan.FromMinutes(2);
    private readonly long _maxFileSizeBytes = 100L * 1024 * 1024;
    private readonly long _maxPixelsPerPage = 60_000_000;
    private readonly int _maxPages = 500;

    /// <summary>Pfad zu tesseract(.exe). Leer = automatisch suchen. Ist er gesetzt, wird nie eine andere Installation genommen.</summary>
    public string? TesseractPath
    {
        get => _tesseractPath;
        init => _tesseractPath = FullyQualifiedOrNull(value);
    }

    /// <summary>Ordner mit den Sprachdaten (*.traineddata). Leer = Standard der Tesseract-Installation.</summary>
    public string? TessdataDirectory
    {
        get => _tessdataDirectory;
        init => _tessdataDirectory = FullyQualifiedOrNull(value);
    }

    /// <summary>Tesseract-Sprachcode(s), z. B. „deu“ oder „deu+eng“ (Standard „deu“).</summary>
    public string Language
    {
        get => _language;
        init => _language = LanguagePattern().IsMatch(value ?? "")
            ? value!
            : throw new ArgumentException("Ungültiger Sprachcode (erlaubt z. B. „deu“ oder „deu+eng“).", nameof(Language));
    }

    /// <summary>Höchstdauer der Erkennung je Seite (Standard 2 Minuten).</summary>
    public TimeSpan PageTimeout
    {
        get => _pageTimeout;
        init => _pageTimeout = value > TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(PageTimeout), value, "Grenzwert muss größer als 0 sein.");
    }

    /// <summary>Maximale Dateigröße (Standard 100 MiB).</summary>
    public long MaxFileSizeBytes
    {
        get => _maxFileSizeBytes;
        init => _maxFileSizeBytes = Positive(value);
    }

    /// <summary>Maximale Pixelzahl je Seite (Standard 60 Mio. — A4 mit 600 dpi hat ≈ 35 Mio.).</summary>
    public long MaxPixelsPerPage
    {
        get => _maxPixelsPerPage;
        init => _maxPixelsPerPage = Positive(value);
    }

    /// <summary>Maximale Seitenzahl (TIFF/PDF, Standard 500).</summary>
    public int MaxPages
    {
        get => _maxPages;
        init => _maxPages = (int)Positive(value);
    }

    private static long Positive(long value, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        value > 0 ? value : throw new ArgumentOutOfRangeException(name, value, "Grenzwert muss größer als 0 sein.");

    private static string? FullyQualifiedOrNull(string? path, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        string.IsNullOrWhiteSpace(path) ? null
        : Path.IsPathFullyQualified(path) ? path
        : throw new ArgumentException("Es wird ein absoluter Pfad erwartet.", name);

    [GeneratedRegex(@"^[a-z]{3}(?:_[a-z]+)?(?:\+[a-z]{3}(?:_[a-z]+)?)*$", RegexOptions.CultureInvariant)]
    private static partial Regex LanguagePattern();
}
