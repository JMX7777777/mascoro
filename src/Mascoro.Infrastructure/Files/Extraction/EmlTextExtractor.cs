using MimeKit;

namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>E-Mail im Internetformat (.eml, RFC 5322) über MimeKit — verwaltet, plattformunabhängig.</summary>
internal sealed class EmlTextExtractor : ITextExtractor
{
    public string FormatName => "E-Mail";

    public IReadOnlyList<string> Extensions { get; } = [".eml"];

    public void Extract(byte[] content, TextCollector text, FileEngineOptions options, CancellationToken cancellationToken)
    {
        var message = MimeMessage.Load(new MemoryStream(content, writable: false), cancellationToken);

        EmailText.Header(text, "Von", People(message.From));
        if (message.Sender is { } sender)
            EmailText.Header(text, "Gesendet von", [EmailText.Person(sender.Name, sender.Address)]);
        EmailText.Header(text, "Antwort an", People(message.ReplyTo));
        EmailText.Header(text, "An", People(message.To));
        EmailText.Header(text, "Cc", People(message.Cc));
        EmailText.Header(text, "Bcc", People(message.Bcc));
        EmailText.Header(text, "Betreff", [message.Subject ?? string.Empty]);

        EmailText.Body(text, message.TextBody, message.HtmlBody);

        EmailText.Attachments(text, message.Attachments.Select(a =>
            a is MimePart part ? part.FileName ?? part.ContentType.Name : (a as MessagePart)?.Message?.Subject));
    }

    private static IEnumerable<string> People(InternetAddressList list) =>
        list.Mailboxes.Select(m => EmailText.Person(m.Name, m.Address));
}
