using MimeKit;

namespace Mascoro.Infrastructure.Files.Sanitizing;

/// <summary>
/// E-Mail (.eml): behält nur Absender, Empfänger (An/Cc), Antwortadresse, Betreff und die für den Aufbau nötigen
/// MIME-Kopfzeilen. Entfernt werden u. a. Received (Server, IP-Adressen), Message-Id, Datum, Mailprogramm,
/// DKIM/Authentifizierung, Bcc (verdeckte Empfänger) und Zeitstempel an Anhängen.
/// </summary>
internal sealed class EmlSanitizer : IFormatSanitizer
{
    private static readonly HashSet<string> KeptMessageHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "From", "To", "Cc", "Reply-To", "Subject", "MIME-Version",
    };

    public string FormatName => "E-Mail";

    public IReadOnlyList<string> Extensions { get; } = [".eml"];

    public void Sanitize(string workingCopy, ISet<string> removed, FileEngineOptions options, CancellationToken cancellationToken)
    {
        MimeMessage message;
        using (var input = new MemoryStream(File.ReadAllBytes(workingCopy)))
            message = MimeMessage.Load(input, cancellationToken);

        using (message)
        {
            foreach (var header in message.Headers.ToList())
            {
                if (KeptMessageHeaders.Contains(header.Field) || IsMimeStructure(header.Field))
                    continue;
                removed.Add("header:" + header.Field);
                message.Headers.Remove(header);
            }

            foreach (var entity in message.BodyParts)
            {
                cancellationToken.ThrowIfCancellationRequested();
                foreach (var header in entity.Headers.ToList())
                {
                    if (IsMimeStructure(header.Field))
                        continue;
                    removed.Add("header:" + header.Field);
                    entity.Headers.Remove(header);
                }
                if (entity.ContentDisposition is { } disposition
                    && (disposition.CreationDate ?? disposition.ModificationDate ?? disposition.ReadDate) is not null)
                {
                    removed.Add("attachment-dates");
                    disposition.CreationDate = null;
                    disposition.ModificationDate = null;
                    disposition.ReadDate = null;
                }
            }

            using var output = File.Create(workingCopy);
            message.WriteTo(output, cancellationToken);
        }
    }

    private static bool IsMimeStructure(string field) => field.StartsWith("Content-", StringComparison.OrdinalIgnoreCase);
}
