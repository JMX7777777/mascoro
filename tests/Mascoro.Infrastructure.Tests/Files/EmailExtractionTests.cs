using Mascoro.Infrastructure.Files;
using FluentAssertions;
using MimeKit;
using Email = MsgKit.Email;
using Sender = MsgKit.Sender;

namespace Mascoro.Infrastructure.Tests.Files;

/// <summary>
/// RED: E-Mails (.eml und Outlook-.msg). Absender, Empfänger (auch CC/BCC), Betreff, Text und
/// Anhang-Namen gehören zum Text — dort stehen Namen und Adressen, die anonymisiert werden müssen.
/// Technische Kopfzeilen (Server, IP-Adressen, Nachrichten-IDs) gehören nicht dazu.
/// </summary>
public sealed class EmailExtractionTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FileEngine _engine = new();

    public void Dispose() => _dir.Dispose();

    private async Task<string> TextOf(string path) => (await _engine.ExtractTextAsync(path)).RawText;

    private string Eml(Action<MimeMessage, BodyBuilder> build)
    {
        var message = new MimeMessage();
        var body = new BodyBuilder();
        build(message, body);
        message.Body = body.ToMessageBody();
        var path = _dir.File("mail.eml");
        message.WriteTo(path);
        return path;
    }

    // ---------- EML ----------

    [Fact]
    public async Task Eml_people_subject_and_body_are_read()
    {
        var path = Eml((m, b) =>
        {
            m.From.Add(new MailboxAddress("Hans Müller", "hans.mueller@stadtwerke.de"));
            m.To.Add(new MailboxAddress("Erika Weber", "erika.weber@example.de"));
            m.Cc.Add(new MailboxAddress("Klaus Kopie", "klaus@example.de"));
            m.Bcc.Add(new MailboxAddress("Geheim Blind", "blind@example.de"));
            m.Subject = "Prüfbericht Station Nord";
            b.TextBody = "Hallo Frau Weber,\nanbei der Bericht.";
        });

        var text = await TextOf(path);

        text.Should().Contain("Hans Müller").And.Contain("hans.mueller@stadtwerke.de")
            .And.Contain("Erika Weber").And.Contain("Klaus Kopie").And.Contain("Geheim Blind")
            .And.Contain("Prüfbericht Station Nord")
            .And.Contain("Hallo Frau Weber,\nanbei der Bericht.");
    }

    [Fact]
    public async Task Eml_HTML_only_body_is_converted_to_plain_text()
    {
        var path = Eml((m, b) =>
        {
            m.From.Add(new MailboxAddress("A", "a@example.de"));
            b.HtmlBody = "<html><body><p>Kundennummer <b>4711</b></p><script>alert(1)</script></body></html>";
        });

        var text = await TextOf(path);

        text.Should().Contain("Kundennummer 4711").And.NotContain("<b>").And.NotContain("alert");
    }

    [Fact]
    public async Task Eml_attachment_names_are_listed_but_technical_headers_are_not()
    {
        var path = Eml((m, b) =>
        {
            m.From.Add(new MailboxAddress("A", "a@example.de"));
            m.Headers.Add("Received", "from mail.intern.stadtwerke.de (10.1.2.3)");
            m.Headers.Add("X-Originating-IP", "10.1.2.3");
            b.TextBody = "Siehe Anhang.";
            b.Attachments.Add("Gehalt_Max_Muster.pdf", new byte[] { 1, 2, 3 });
        });

        var text = await TextOf(path);

        text.Should().Contain("Gehalt_Max_Muster.pdf");
        text.Should().NotContain("10.1.2.3").And.NotContain("mail.intern");
    }

    // ---------- MSG (Outlook) ----------

    private string Msg(Action<Email> build)
    {
        var path = _dir.File("mail.msg");
        using var email = new Email(new Sender("hans.mueller@stadtwerke.de", "Hans Müller"), "Prüfbericht Station Nord");
        build(email);
        email.Save(path);
        return path;
    }

    [Fact]
    public async Task Msg_people_subject_and_body_are_read()
    {
        var path = Msg(e =>
        {
            e.Recipients.AddTo("erika.weber@example.de", "Erika Weber");
            e.Recipients.AddCc("klaus@example.de", "Klaus Kopie");
            e.BodyText = "Hallo Frau Weber, anbei der Bericht.";
        });

        var text = await TextOf(path);

        text.Should().Contain("Hans Müller").And.Contain("hans.mueller@stadtwerke.de")
            .And.Contain("Erika Weber").And.Contain("erika.weber@example.de").And.Contain("Klaus Kopie")
            .And.Contain("Prüfbericht Station Nord")
            .And.Contain("Hallo Frau Weber, anbei der Bericht.");
    }

    [Fact]
    public async Task Msg_HTML_only_body_is_converted_to_plain_text()
    {
        var path = Msg(e =>
        {
            e.Recipients.AddTo("a@example.de", "A");
            e.BodyHtml = "<html><body><p>Kundennummer <b>4711</b></p></body></html>";
        });

        var text = await TextOf(path);

        text.Should().Contain("Kundennummer 4711").And.NotContain("<b>");
    }

    [Fact]
    public async Task Msg_attachment_names_are_listed()
    {
        var attachment = _dir.Write("Gehalt_Max_Muster.pdf", [1, 2, 3]);
        var path = Msg(e =>
        {
            e.Recipients.AddTo("a@example.de", "A");
            e.BodyText = "Siehe Anhang.";
            e.Attachments.Add(attachment);
        });

        (await TextOf(path)).Should().Contain("Gehalt_Max_Muster.pdf");
    }
}
