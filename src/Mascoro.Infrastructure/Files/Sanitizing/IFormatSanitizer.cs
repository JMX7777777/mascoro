namespace Mascoro.Infrastructure.Files.Sanitizing;

/// <summary>
/// Bereinigt eine Arbeitskopie an Ort und Stelle. Meldet entfernte Metadaten nur mit Namen (nie Werte)
/// über <paramref name="removed"/>. Fehler dürfen beliebig geworfen werden — der MetaSanitizer übersetzt sie.
/// </summary>
internal interface IFormatSanitizer
{
    string FormatName { get; }

    IReadOnlyList<string> Extensions { get; }

    void Sanitize(string workingCopy, ISet<string> removed, FileEngineOptions options, CancellationToken cancellationToken);
}

/// <summary>TXT/CSV: Das Format kennt keine eingebetteten Metadaten — die Kopie bleibt unverändert.</summary>
internal sealed class PlainTextSanitizer : IFormatSanitizer
{
    public string FormatName => "Text";

    public IReadOnlyList<string> Extensions { get; } = [".txt", ".csv"];

    public void Sanitize(string workingCopy, ISet<string> removed, FileEngineOptions options, CancellationToken cancellationToken)
    {
    }
}
