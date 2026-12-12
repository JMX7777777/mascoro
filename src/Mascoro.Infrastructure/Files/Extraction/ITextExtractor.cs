namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>Liest den Text eines Dateiformats. Fehler dürfen beliebig geworfen werden — die FileEngine
/// übersetzt sie in eine <see cref="Mascoro.Core.Exceptions.DocumentProcessingException"/> ohne Pfad/Inhalt.</summary>
internal interface ITextExtractor
{
    /// <summary>Kurzname für Fehlermeldungen, z. B. „DOCX“.</summary>
    string FormatName { get; }

    /// <summary>Unterstützte Endungen in Kleinbuchstaben mit Punkt.</summary>
    IReadOnlyList<string> Extensions { get; }

    void Extract(string filePath, TextCollector text, FileEngineOptions options, CancellationToken cancellationToken);
}
