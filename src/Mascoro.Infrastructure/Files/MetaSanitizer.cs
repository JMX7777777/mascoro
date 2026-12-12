using Mascoro.Core.Engines;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files.Sanitizing;

namespace Mascoro.Infrastructure.Files;

/// <summary>
/// Entfernt Metadaten (Autor, Firma, Kommentare, Änderungsverfolgung, Dateipfade, technische E-Mail-Kopfzeilen …)
/// und schreibt eine bereinigte Kopie (Pipeline-Schritt 2). Plattformunabhängig.
/// Sicherheitsregeln:
/// <list type="bullet">
/// <item>Das Original wird nie verändert, eine vorhandene Zieldatei nie überschrieben.</item>
/// <item>Bereinigt wird eine Arbeitskopie in einem privaten Arbeitsordner (Unix: Rechte 700, Windows: Benutzerprofil).
/// Das unbereinigte Original landet so nie im Zielordner (der z. B. von OneDrive synchronisiert werden könnte).</item>
/// <item>In den Zielordner kommt nur bereinigter Inhalt — zuerst unter einem Zwischennamen, der erst nach
/// vollständigem Schreiben in den Zielnamen umbenannt wird (Fail-Closed, keine halbe Zieldatei).</item>
/// <item>Bei Fehlern bleibt weder Ziel-, Zwischen- noch Arbeitsdatei zurück.</item>
/// <item>Gemeldet werden nur Namen entfernter Metadaten (für das Audit-Log), nie Werte, Pfade oder Dateinamen.</item>
/// </list>
/// </summary>
public sealed class MetaSanitizer : IMetaSanitizer
{
    private readonly FileEngineOptions _options;
    private readonly string? _workingRoot;
    private readonly Dictionary<string, IFormatSanitizer> _sanitizers = new(StringComparer.OrdinalIgnoreCase);

    public MetaSanitizer(FileEngineOptions? options = null)
        : this(options ?? new FileEngineOptions(), workingRoot: null)
    {
    }

    /// <param name="workingRoot">Nur für Tests: Ort der privaten Arbeitsordner (Standard: System-Temp).</param>
    internal MetaSanitizer(FileEngineOptions options, string? workingRoot)
    {
        _options = options;
        _workingRoot = workingRoot;
        IFormatSanitizer[] all =
        [
            new PlainTextSanitizer(), new DocxSanitizer(), new XlsxSanitizer(),
            new PdfSanitizer(), new RtfSanitizer(), new EmlSanitizer(),
        ];
        foreach (var sanitizer in all)
            foreach (var extension in sanitizer.Extensions)
                _sanitizers.Add(extension, sanitizer);
    }

    public async Task<IReadOnlyList<string>> SanitizeAsync(
        string filePath, string outputPath, CancellationToken cancellationToken = default)
    {
        ValidatePaths(filePath, outputPath);
        cancellationToken.ThrowIfCancellationRequested();

        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        if (extension == ".msg")
            throw new DocumentProcessingException(
                "Metadaten von Outlook-Dateien (.msg) können nicht bereinigt werden. Bitte die Nachricht als .eml speichern.");
        if (!_sanitizers.TryGetValue(extension, out var sanitizer))
            throw new DocumentProcessingException($"Dateiformat '{extension}' wird nicht unterstützt.");

        var source = new FileInfo(filePath);
        if (!source.Exists)
            throw new DocumentProcessingException("Die Datei wurde nicht gefunden.");
        if (source.Length > _options.MaxFileSizeBytes)
            throw new DocumentProcessingException($"Die Datei ist zu groß (Grenze {_options.MaxFileSizeBytes / 1024:N0} KiB).");
        if (File.Exists(outputPath))
            throw new DocumentProcessingException("Die Zieldatei existiert bereits — sie wird nie überschrieben.");

        var outputDirectory = Path.GetDirectoryName(outputPath)!;
        if (!Directory.Exists(outputDirectory))
            throw new DocumentProcessingException("Der Zielordner existiert nicht.");

        var workingDirectory = PrivateWorkingDirectory.Create(_workingRoot);
        var workingCopy = Path.Combine(workingDirectory.FullName, "arbeitskopie" + extension);
        var partialOutput = Path.Combine(outputDirectory, $".mascoro-{Guid.NewGuid():N}.partial{extension}");
        var removed = new SortedSet<string>(StringComparer.Ordinal);
        try
        {
            File.Copy(filePath, workingCopy, overwrite: false);
            await Task.Run(() => sanitizer.Sanitize(workingCopy, removed, _options, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            // Ab hier nur noch bereinigter Inhalt: vollständig unter Zwischennamen schreiben, dann umbenennen.
            File.Copy(workingCopy, partialOutput, overwrite: false);
            File.Move(partialOutput, outputPath, overwrite: false);
        }
        catch (Exception ex)
        {
            TryDelete(partialOutput);
            if (ex is OperationCanceledException or DocumentProcessingException)
                throw;
            // Bewusst ohne InnerException und ohne ex.Message (können Pfad oder Inhalt enthalten).
            throw new DocumentProcessingException(
                $"Die {sanitizer.FormatName}-Datei konnte nicht bereinigt werden ({ex.GetType().Name}).");
        }
        finally
        {
            PrivateWorkingDirectory.TryDelete(workingDirectory);
        }

        return removed.ToArray();
    }

    private static void ValidatePaths(string filePath, string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (!Path.IsPathFullyQualified(filePath))
            throw new ArgumentException("Es wird ein absoluter Pfad erwartet.", nameof(filePath));
        if (!Path.IsPathFullyQualified(outputPath))
            throw new ArgumentException("Es wird ein absoluter Pfad erwartet.", nameof(outputPath));
        // Vergleich ohne Groß-/Kleinschreibung: auf Windows/macOS ist das dieselbe Datei.
        if (string.Equals(Path.GetFullPath(filePath), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Die Zieldatei darf nicht die Quelldatei sein.", nameof(outputPath));
        if (!string.Equals(Path.GetExtension(filePath), Path.GetExtension(outputPath), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Die Zieldatei muss dasselbe Dateiformat haben.", nameof(outputPath));
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
