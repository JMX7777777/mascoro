using MimeKit.Text;

namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>
/// Gemeinsame Textform für E-Mails (.eml und .msg): Personen, Betreff, Nachricht, Anhang-Namen.
/// Technische Kopfzeilen (Received, IP-Adressen, Nachrichten-IDs) werden bewusst nicht übernommen.
/// </summary>
internal static class EmailText
{
    public static void Header(TextCollector text, string label, IEnumerable<string> values)
    {
        var joined = string.Join(", ", values.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct());
        if (joined.Length == 0)
            return;
        text.Append($"{label}: {joined}");
        text.NewLine();
    }

    public static string Person(string? name, string? address) =>
        (string.IsNullOrWhiteSpace(name), string.IsNullOrWhiteSpace(address)) switch
        {
            (false, false) when !string.Equals(name, address, StringComparison.OrdinalIgnoreCase) => $"{name} <{address}>",
            (true, false) => address!,
            _ => name ?? string.Empty,
        };

    public static void Body(TextCollector text, string? plain, string? html)
    {
        text.BlankLine();
        if (!string.IsNullOrWhiteSpace(plain))
            text.Append(plain.Replace("\r\n", "\n").Trim());
        else if (!string.IsNullOrWhiteSpace(html))
            text.Append(HtmlToPlainText(html));
        text.BlankLine();
    }

    public static void Attachments(TextCollector text, IEnumerable<string?> names)
    {
        foreach (var name in names.Where(n => !string.IsNullOrWhiteSpace(n)))
        {
            text.Append($"Anhang: {name}");
            text.NewLine();
        }
    }

    /// <summary>HTML → Text; Skripte und Formatangaben fallen weg (MimeKit-Umwandler).</summary>
    public static string HtmlToPlainText(string html) =>
        new HtmlToText().Convert(html).Replace("\r\n", "\n").Trim();
}
