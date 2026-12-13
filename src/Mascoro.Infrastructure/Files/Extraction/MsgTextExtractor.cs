using System.Text;
using Mascoro.Core.Exceptions;
using OpenMcdf;

namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>
/// Outlook-Nachricht (.msg, [MS-OXMSG]) — eigener schlanker Leser auf Basis von OpenMcdf (Compound File).
/// Gelesen werden nur die nötigen MAPI-Eigenschaften: Absender, Empfänger, Betreff, Text/HTML, Anhang-Namen.
/// Bewusst nicht MsgReader: zieht viele Zusatzpakete (.NET 10, MAUI) nach.
/// </summary>
internal sealed class MsgTextExtractor : ITextExtractor
{
    // MAPI-Eigenschafts-IDs (MS-OXPROPS)
    private const string Subject = "0037";
    private const string Body = "1000";
    private const string Html = "1013";
    private const string SenderName = "0C1A";
    private const string SenderEmail = "0C1F";
    private const string SenderSmtp = "5D01";
    private const string RepresentingName = "0042";
    private const string RepresentingEmail = "0065";
    private const string DisplayName = "3001";
    private const string EmailAddress = "3003";
    private const string SmtpAddress = "39FE";
    private const string AttachLongFilename = "3707";
    private const string AttachFilename = "3704";

    private const int MaxRecipientsOrAttachments = 10_000;

    public string FormatName => "Outlook";

    public IReadOnlyList<string> Extensions { get; } = [".msg"];

    public void Extract(byte[] content, TextCollector text, FileEngineOptions options, CancellationToken cancellationToken)
    {
        using var root = RootStorage.Open(new MemoryStream(content, writable: false), StorageModeFlags.None);
        var reader = new PropertyReader(options.MaxUncompressedBytes);

        EmailText.Header(text, "Von", [
            EmailText.Person(reader.String(root, SenderName), reader.String(root, SenderSmtp) ?? reader.String(root, SenderEmail)),
            EmailText.Person(reader.String(root, RepresentingName), reader.String(root, RepresentingEmail)),
        ]);

        var recipients = Children(root, "__recip_version1.0_#")
            .Select(r => EmailText.Person(reader.String(r, DisplayName), reader.String(r, SmtpAddress) ?? reader.String(r, EmailAddress)))
            .ToList();
        cancellationToken.ThrowIfCancellationRequested();
        EmailText.Header(text, "Empfänger", recipients);
        EmailText.Header(text, "Betreff", [reader.String(root, Subject) ?? string.Empty]);

        EmailText.Body(text, reader.String(root, Body), reader.String(root, Html));

        EmailText.Attachments(text, Children(root, "__attach_version1.0_#")
            .Select(a => reader.String(a, AttachLongFilename) ?? reader.String(a, AttachFilename) ?? reader.String(a, DisplayName)));
    }

    private static IEnumerable<Storage> Children(Storage parent, string prefix)
    {
        var count = 0;
        foreach (var entry in parent.EnumerateEntries())
        {
            if (entry.Type != EntryType.Storage || !entry.Name.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            if (++count > MaxRecipientsOrAttachments)
                throw new DocumentProcessingException("Die Outlook-Datei enthält zu viele Empfänger oder Anhänge.");
            yield return parent.OpenStorage(entry.Name);
        }
    }

    /// <summary>Liest Zeichenketten-Eigenschaften: Unicode (001F), 8-Bit (001E) oder — für HTML — Binär (0102).</summary>
    private sealed class PropertyReader(long maxBytes)
    {
        public string? String(Storage storage, string id)
        {
            if (Read(storage, $"__substg1.0_{id}001F") is { } unicode)
                return Encoding.Unicode.GetString(unicode).TrimEnd('\0');
            if (Read(storage, $"__substg1.0_{id}001E") is { } ansi)
                return CodePages.Windows1252.GetString(ansi).TrimEnd('\0');
            if (Read(storage, $"__substg1.0_{id}0102") is { } binary)
                return PlainTextExtractor.Decode(binary).TrimEnd('\0');
            return null;
        }

        private byte[]? Read(Storage storage, string name)
        {
            if (!storage.TryOpenStream(name, out var stream))
                return null;
            using (stream)
            {
                if (stream.Length > maxBytes)
                    throw new DocumentProcessingException("Ein Bestandteil der Outlook-Datei ist zu groß.");
                var buffer = new byte[stream.Length];
                stream.ReadExactly(buffer);
                return buffer;
            }
        }
    }
}
