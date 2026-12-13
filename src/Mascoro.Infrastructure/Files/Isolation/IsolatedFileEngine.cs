using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Ocr;

namespace Mascoro.Infrastructure.Files.Isolation;

/// <summary>
/// Liest Dateien im abgeschotteten Leser (Phase 18) statt im Hauptprogramm. Pfad, Endung, Existenz und Größe werden hier
/// geprüft; dem Leser wird nur der Inhalt übergeben. Es gibt keinen Rückfall auf das Lesen im Hauptprogramm.
/// </summary>
public sealed class IsolatedFileEngine : IFileEngine
{
    private readonly IsolatedReader _reader;
    private readonly FileEngineOptions _options;
    private readonly HashSet<string> _readable;

    public IsolatedFileEngine(IsolatedReader reader, FileEngineOptions? options = null)
        : this(reader, options, [])
    {
    }

    /// <param name="testFormats">Nur für Tests: Endungen, die zusätzlich an den Leser gehen (Testformate des Test-Lesers).</param>
    internal IsolatedFileEngine(IsolatedReader reader, FileEngineOptions? options, IReadOnlyList<string> testFormats)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _options = options ?? new FileEngineOptions();
        SupportedExtensions = new FileEngine(_options).SupportedExtensions;
        _readable = new HashSet<string>(SupportedExtensions.Concat(testFormats), StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<string> SupportedExtensions { get; }

    public async Task<Document> ExtractTextAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!Path.IsPathFullyQualified(filePath))
            throw new ArgumentException("Es wird ein absoluter Pfad erwartet.", nameof(filePath));
        cancellationToken.ThrowIfCancellationRequested();

        var extension = Path.GetExtension(filePath);
        if (!_readable.Contains(extension))
            throw new DocumentProcessingException($"Dateiformat '{extension.ToLowerInvariant()}' wird nicht unterstützt.");

        var info = new FileInfo(filePath);
        if (!info.Exists)
            throw new DocumentProcessingException("Die Datei wurde nicht gefunden.");
        if (info.Length > _options.MaxFileSizeBytes)
            throw new DocumentProcessingException($"Die Datei ist zu groß (Grenze {_options.MaxFileSizeBytes / 1024:N0} KiB).");

        var content = await File.ReadAllBytesAsync(filePath, cancellationToken).ConfigureAwait(false);
        var response = await _reader.RunAsync(new ReaderRequest(ReaderJob.Text, extension, content, _options, new OcrOptions()), cancellationToken)
            .ConfigureAwait(false);

        // Der Leser verarbeitet eine fremde Datei — seine Antwort wird nicht blind übernommen.
        if (response is not TextResult { Text: var text } || string.IsNullOrWhiteSpace(text) || text.Length > _options.MaxExtractedCharacters)
            throw new DocumentProcessingException(IsolatedReader.Stopped);

        return new Document(Guid.CreateVersion7(), filePath, text, Array.Empty<Entity>());
    }
}
