using System.Text;
using System.Text.RegularExpressions;
using Mascoro.Core.Engines;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files;
using Mascoro.Infrastructure.Files.Isolation;

namespace Mascoro.Infrastructure.Ocr;

/// <summary>
/// Texterkennung für Scans mit Tesseract (eigener Prozess, offline). Unterstützt PNG, JPEG, TIFF (auch mehrseitig),
/// BMP und gescannte PDFs. Vor dem Start werden Dateigröße, Format und Pixelmaße geprüft (Schutz vor Bildbomben).
/// Seitenbilder aus PDFs holt der abgeschottete Leser (Phase 18); sie landen nur kurz in einem privaten Arbeitsordner,
/// der danach immer gelöscht wird.
/// Entscheidung JMX 2026-12-04: nur Tesseract (kein Windows-OCR) — gleiche Ergebnisse auf allen Systemen.
/// </summary>
public sealed partial class TesseractOcrEngine : IOcrEngine
{
    public static IReadOnlyList<string> SupportedExtensions { get; } = [".png", ".jpg", ".jpeg", ".tif", ".tiff", ".bmp", ".pdf"];

    private readonly OcrOptions _options;
    private readonly string? _workingRoot;
    private readonly IsolatedReader _reader;

    /// <param name="reader">Liest die Seitenbilder gescannter PDFs; Standard: Mascoro selbst als abgeschotteter Leser.</param>
    public TesseractOcrEngine(OcrOptions? options = null, IsolatedReader? reader = null)
        : this(options ?? new OcrOptions(), workingRoot: null, reader)
    {
    }

    /// <param name="workingRoot">Nur für Tests: Ort der privaten Arbeitsordner (Standard: System-Temp).</param>
    internal TesseractOcrEngine(OcrOptions options, string? workingRoot, IsolatedReader? reader = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _workingRoot = workingRoot;
        _reader = reader ?? new IsolatedReader(ReaderCommand.ForCurrentProcess());
    }

    /// <summary>Ob Tesseract gefunden wird (wird bei jedem Aufruf neu gesucht — eine spätere Installation zählt sofort).</summary>
    public bool IsAvailable => TesseractLocator.Find(_options.TesseractPath) is not null;

    public bool CanProcess(string filePath) =>
        !string.IsNullOrWhiteSpace(filePath)
        && SupportedExtensions.Contains(Path.GetExtension(filePath), StringComparer.OrdinalIgnoreCase);

    public async Task<string> ExtractTextFromImageAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(imagePath);
        if (!Path.IsPathFullyQualified(imagePath))
            throw new ArgumentException("Es wird ein absoluter Pfad erwartet.", nameof(imagePath));
        cancellationToken.ThrowIfCancellationRequested();

        if (!CanProcess(imagePath))
            throw new DocumentProcessingException($"Dateiformat '{Path.GetExtension(imagePath).ToLowerInvariant()}' wird von der Texterkennung nicht unterstützt.");

        var info = new FileInfo(imagePath);
        if (!info.Exists)
            throw new DocumentProcessingException("Die Datei wurde nicht gefunden.");
        if (info.Length > _options.MaxFileSizeBytes)
            throw new DocumentProcessingException($"Die Datei ist zu groß für die Texterkennung (Grenze {_options.MaxFileSizeBytes / 1024:N0} KiB).");

        if (info.Extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            return await RecognizePdfAsync(imagePath, cancellationToken).ConfigureAwait(false);

        var pages = Inspect(imagePath);
        return Normalize(await TesseractRunner.RunAsync(Locate(), imagePath, _options, pages, cancellationToken).ConfigureAwait(false));
    }

    private async Task<string> RecognizePdfAsync(string pdfPath, CancellationToken cancellationToken)
    {
        var workingDirectory = PrivateWorkingDirectory.Create(_workingRoot);
        try
        {
            var content = await File.ReadAllBytesAsync(pdfPath, cancellationToken).ConfigureAwait(false);
            var response = await _reader.RunAsync(new ReaderRequest(ReaderJob.ScanImages, ".pdf", content, new FileEngineOptions(), _options), cancellationToken)
                .ConfigureAwait(false);
            var images = Save(response is ImagesResult result ? result.Images : throw new DocumentProcessingException(IsolatedReader.Stopped), workingDirectory);
            if (images.Count == 0)
                return "";

            var executable = Locate();
            var text = new StringBuilder();
            foreach (var image in images)
            {
                var pages = Inspect(image); // Maße des echten Bildinhalts, nicht nur der PDF-Angabe
                var pageText = Normalize(await TesseractRunner.RunAsync(executable, image, _options, pages, cancellationToken).ConfigureAwait(false));
                if (pageText.Length > 0)
                    text.Append(text.Length > 0 ? "\n\n" : "").Append(pageText);
            }
            return text.ToString();
        }
        finally
        {
            PrivateWorkingDirectory.TryDelete(workingDirectory);
        }
    }

    /// <summary>
    /// Legt die Seitenbilder im privaten Arbeitsordner ab (in Seitenreihenfolge) — Tesseract liest nur Dateien. Die Endung kommt
    /// aus dem Leser-Prozess und wird darum nur als <c>.png</c> oder <c>.jpg</c> angenommen (sie darf nie einen Pfad bilden).
    /// </summary>
    internal static List<string> Save(IReadOnlyList<ScanImage> scans, DirectoryInfo workingDirectory)
    {
        if (scans.Any(s => s.Extension is not (".png" or ".jpg")))
            throw new DocumentProcessingException(IsolatedReader.Stopped);

        var files = new List<string>(scans.Count);
        foreach (var scan in scans)
        {
            var path = Path.Combine(workingDirectory.FullName, $"seite-{files.Count:D4}{scan.Extension}");
            File.WriteAllBytes(path, scan.Data);
            files.Add(path);
        }
        return files;
    }

    /// <summary>Prüft Format und Pixelmaße; liefert die Seitenzahl.</summary>
    private int Inspect(string path)
    {
        ImageInfo image;
        using (var stream = File.OpenRead(path))
            image = ImageInspector.Inspect(stream, _options.MaxPages);

        if (image.Pages.Any(p => (long)p.Width * p.Height > _options.MaxPixelsPerPage))
            throw new DocumentProcessingException(
                $"Das Bild ist zu groß für die Texterkennung (Grenze {_options.MaxPixelsPerPage / 1_000_000:N0} Mio. Pixel je Seite).");
        return image.Pages.Count;
    }

    private string Locate() =>
        TesseractLocator.Find(_options.TesseractPath)
        ?? throw new DocumentProcessingException(
            "Texterkennung nicht möglich: Tesseract ist nicht installiert (Windows: UB-Mannheim-Installer, macOS: brew install tesseract tesseract-lang, Linux: tesseract-ocr tesseract-ocr-deu).");

    /// <summary>Einheitliche Zeilenumbrüche, kein Seitenvorschub, höchstens eine Leerzeile am Stück.</summary>
    internal static string Normalize(string raw)
    {
        var lines = raw.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\f', '\n')
            .Split('\n')
            .Select(line => line.TrimEnd());
        return MultipleBlankLines().Replace(string.Join('\n', lines), "\n\n").Trim();
    }

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex MultipleBlankLines();
}
