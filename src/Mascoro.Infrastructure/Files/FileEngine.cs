using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files.Extraction;

namespace Mascoro.Infrastructure.Files;

/// <summary>
/// Liest Dateien und liefert ihren Text als <see cref="Document"/> (Pipeline-Schritt 1).
/// Läuft auf Windows, macOS und Linux (nur verwaltete Bibliotheken, keine Systemdienste).
/// Fail-Closed: Jeder Fehler wird zur <see cref="DocumentProcessingException"/> — nie Teiltext.
/// Fehlermeldungen nennen nie Pfad oder Dateiname (enthalten oft Personennamen).
/// </summary>
public sealed class FileEngine : IFileEngine
{
    private readonly FileEngineOptions _options;
    private readonly Dictionary<string, ITextExtractor> _extractors = new(StringComparer.OrdinalIgnoreCase);

    public FileEngine(FileEngineOptions? options = null)
    {
        _options = options ?? new FileEngineOptions();
        foreach (var extractor in CreateExtractors())
            foreach (var extension in extractor.Extensions)
                _extractors.Add(extension, extractor);
        SupportedExtensions = _extractors.Keys.ToArray();
    }

    public IReadOnlyList<string> SupportedExtensions { get; }

    public async Task<Document> ExtractTextAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!Path.IsPathFullyQualified(filePath))
            throw new ArgumentException("Es wird ein absoluter Pfad erwartet.", nameof(filePath));
        cancellationToken.ThrowIfCancellationRequested();

        var extension = Path.GetExtension(filePath);
        if (!_extractors.ContainsKey(extension))
            throw Unsupported(extension);

        var info = new FileInfo(filePath);
        if (!info.Exists)
            throw new DocumentProcessingException("Die Datei wurde nicht gefunden.");
        if (info.Length > _options.MaxFileSizeBytes)
            throw new DocumentProcessingException($"Die Datei ist zu groß (Grenze {_options.MaxFileSizeBytes / 1024:N0} KiB).");

        var content = await File.ReadAllBytesAsync(filePath, cancellationToken).ConfigureAwait(false);

        // Die Bibliotheken arbeiten synchron — im Hintergrund ausführen, damit die Oberfläche nicht blockiert.
        var text = await Task.Run(() => ExtractText(extension, content, cancellationToken), cancellationToken).ConfigureAwait(false);
        return new Document(Guid.CreateVersion7(), filePath, text, Array.Empty<Entity>());
    }

    /// <summary>
    /// Liest den Text aus dem Dateiinhalt (Phase 18: so arbeitet der abgeschottete Leser — er kennt keinen Pfad).
    /// Fail-Closed wie <see cref="ExtractTextAsync"/>: nicht unterstützt, unlesbar oder leer → <see cref="DocumentProcessingException"/>.
    /// </summary>
    internal string ExtractText(string extension, byte[] content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_extractors.TryGetValue(extension, out var extractor))
            throw Unsupported(extension);
        if (content.LongLength > _options.MaxFileSizeBytes)
            throw new DocumentProcessingException($"Die Datei ist zu groß (Grenze {_options.MaxFileSizeBytes / 1024:N0} KiB).");

        var text = Extract(extractor, content, cancellationToken);
        if (string.IsNullOrWhiteSpace(text))
            throw new DocumentProcessingException(
                $"Die {extractor.FormatName}-Datei enthält keinen lesbaren Text (gescannte Dokumente benötigen OCR).");
        return text;
    }

    private static DocumentProcessingException Unsupported(string extension) =>
        new($"Dateiformat '{extension.ToLowerInvariant()}' wird nicht unterstützt.");

    private string Extract(ITextExtractor extractor, byte[] content, CancellationToken cancellationToken)
    {
        var collector = new TextCollector(_options.MaxExtractedCharacters);
        try
        {
            extractor.Extract(content, collector, _options, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (DocumentProcessingException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Bewusst ohne InnerException und ohne ex.Message (können Pfad oder Inhalt enthalten).
            throw new DocumentProcessingException(
                $"Die {extractor.FormatName}-Datei konnte nicht gelesen werden ({ex.GetType().Name}).");
        }
        return collector.ToString();
    }

    private static IEnumerable<ITextExtractor> CreateExtractors() =>
    [
        new PlainTextExtractor(),
        new DocxTextExtractor(),
        new XlsxTextExtractor(),
        new PdfTextExtractor(),
        new RtfTextExtractor(),
        new EmlTextExtractor(),
        new MsgTextExtractor(),
    ];
}
