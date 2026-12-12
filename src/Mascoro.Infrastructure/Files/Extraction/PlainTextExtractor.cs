using System.Text;
using Mascoro.Core.Exceptions;

namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>
/// TXT und CSV. Kodierung: BOM (UTF-8/UTF-16/UTF-32) → striktes UTF-8 → Windows-1252 (ältere deutsche Dateien).
/// CSV wird wortgetreu übernommen (Struktur bleibt für die spätere Rekonstruktion erhalten).
/// </summary>
internal sealed class PlainTextExtractor : ITextExtractor
{
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public string FormatName => "Text";

    public IReadOnlyList<string> Extensions { get; } = [".txt", ".csv"];

    public void Extract(string filePath, TextCollector text, FileEngineOptions options, CancellationToken cancellationToken)
    {
        var bytes = File.ReadAllBytes(filePath);
        cancellationToken.ThrowIfCancellationRequested();

        var decoded = Decode(bytes);
        if (decoded.Contains('\0'))
            throw new DocumentProcessingException("Die Datei enthält Binärdaten und ist keine Textdatei.");

        text.Append(decoded);
    }

    internal static string Decode(byte[] bytes)
    {
        var span = bytes.AsSpan();
        if (span.StartsWith(new byte[] { 0xFF, 0xFE, 0x00, 0x00 }))
            return Encoding.UTF32.GetString(span[4..]);
        if (span.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
            return Encoding.UTF8.GetString(span[3..]);
        if (span.StartsWith(new byte[] { 0xFF, 0xFE }))
            return Encoding.Unicode.GetString(span[2..]);
        if (span.StartsWith(new byte[] { 0xFE, 0xFF }))
            return Encoding.BigEndianUnicode.GetString(span[2..]);

        try
        {
            return StrictUtf8.GetString(span);
        }
        catch (DecoderFallbackException)
        {
            return CodePages.Windows1252.GetString(span);
        }
    }
}
