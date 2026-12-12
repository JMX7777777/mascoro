using System.Globalization;
using System.Text;
using Mascoro.Application.Common;

namespace Mascoro.Application.Audit;

/// <summary>
/// KRITIS-Bericht als eigenständige HTML-Datei: öffnet in jedem Browser (Windows, macOS, Linux) und lässt sich dort als PDF
/// drucken. Enthält nur Kennzahlen — keine Namen, keine Inhalte, keine Dateinamen.
/// </summary>
public static class KritisReportHtml
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public static string Render(KritisReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var f = report.Figures;
        var html = new StringBuilder();
        html.Append("""
            <!DOCTYPE html>
            <html lang="de"><head><meta charset="utf-8"><title>Mascoro – KRITIS-Nachweis</title>
            <style>
            body{font-family:system-ui,-apple-system,"Segoe UI",Roboto,sans-serif;max-width:860px;margin:32px auto;color:#1b1b1b;line-height:1.45}
            h1{font-size:1.7em;margin-bottom:0}h2{font-size:1.2em;margin-top:2em;border-bottom:1px solid #ccc}
            table{border-collapse:collapse;width:100%}td,th{border:1px solid #ccc;padding:6px 10px;text-align:left}td:nth-child(2){text-align:right;width:28%}
            .ok{background:#dff6dd;padding:10px;border-radius:6px}.warn{background:#fde7e9;padding:10px;border-radius:6px;font-weight:600}
            code{font-size:.85em;word-break:break-all}.small{color:#555;font-size:.9em}
            </style></head><body>
            """);
        html.Append("<h1>KRITIS-Nachweis – AI Privacy Gateway (Mascoro)</h1>");
        html.Append(CultureInfo.InvariantCulture, $"<p>Zeitraum: <b>{E(Date(report.From))} bis {E(Date(report.To))}</b> · erstellt am {E(Date(report.CreatedAt))} · {report.EntriesInPeriod} Audit-Einträge im Zeitraum</p>");
        html.Append("<p class=\"small\">Dieser Bericht enthält nur Kennzahlen aus dem fälschungssicheren Audit-Log – keine personenbezogenen Daten, keine Dokumentinhalte und keine Dateinamen.</p>");

        html.Append("<h2>Integrität</h2>");
        html.Append(report.ChainIntact
            ? "<p class=\"ok\">Audit-Kette: intakt (jeder Eintrag signiert und mit seinem Vorgänger verkettet).</p>"
            : "<p class=\"warn\">Achtung: Die Audit-Kette ist beschädigt – Einträge wurden verändert, entfernt oder eingefügt. Bitte Vorfall prüfen.</p>");
        html.Append(report.EarlierAnchor switch
        {
            AnchorCheck.Confirmed => "<p class=\"ok\">Prüfanker des letzten Berichts: bestätigt – seitdem wurde nichts abgeschnitten oder zurückgesetzt.</p>",
            AnchorCheck.Mismatch => "<p class=\"warn\">Achtung: Der Prüfanker des letzten Berichts passt nicht – Einträge wurden abgeschnitten, umgeschrieben oder eine alte Sicherung eingespielt.</p>",
            _ => "<p class=\"small\">Prüfanker des letzten Berichts: nicht angegeben.</p>",
        });
        html.Append(report.Anchor is null
            ? "<p>Prüfanker: (Audit-Log leer)</p>"
            : $"<p>Prüfanker dieses Berichts (bitte mit dem Bericht ablegen und beim nächsten Bericht angeben):<br><code>{E(report.Anchor.ToString())}</code></p>");

        html.Append("<h2>Dokumente</h2><table>");
        Row(html, "Freigegebene Dokumente", f.Released);
        Row(html, "&nbsp;&nbsp;davon Modus Standard (≤ 10 % Restrisiko)", f.ReleasedByMode[ProcessingMode.Standard], raw: true);
        Row(html, "&nbsp;&nbsp;davon Modus Erweitert (≤ 5 %)", f.ReleasedByMode[ProcessingMode.Extended], raw: true);
        Row(html, "&nbsp;&nbsp;davon Modus Kritische Infrastruktur (≤ 1 %)", f.ReleasedByMode[ProcessingMode.CriticalInfrastructure], raw: true);
        Row(html, "Gesperrte Dokumente (Restrisiko zu hoch)", f.Blocked);
        Row(html, "&nbsp;&nbsp;davon Modus Kritische Infrastruktur", f.BlockedByMode[ProcessingMode.CriticalInfrastructure], raw: true);
        Row(html, "Abgelehnte Vorgänge (Fehler oder Abbruch, Fail-Closed)", f.Rejected);
        Row(html, "Durchgeführte Angriffstests", f.AttackRuns);
        Row(html, "Mittleres Restrisiko der Freigaben", Percent(f.AverageRisk));
        Row(html, "Höchstes Restrisiko einer Freigabe", Percent(f.MaximumRisk));
        html.Append("</table>");

        html.Append("<h2>Angriffsmuster, die eine Freigabe verhindert haben</h2>");
        if (f.BlockingPatterns.Count == 0)
        {
            html.Append("<p>Keine.</p>");
        }
        else
        {
            html.Append("<table><tr><th>Muster</th><th>Anzahl</th></tr>");
            foreach (var p in f.BlockingPatterns)
                Row(html, p.Pattern, p.Count);
            html.Append("</table>");
        }

        html.Append("<h2>Zurückwandeln (nur Rolle Operator)</h2><table>");
        Row(html, "Zurückgewandelte KI-Antworten", f.Detokenizations);
        Row(html, "Zurückgewandelte Platzhalter", f.PlaceholdersReturned);
        Row(html, "Abgewiesene gefälschte oder beschädigte Platzhalter", f.ForgedPlaceholders);
        html.Append("</table>");

        html.Append("<h2>Zugriff</h2><table>");
        Row(html, "Anmeldungen", f.SignIns);
        Row(html, "Fehlgeschlagene Anmeldeversuche", f.FailedSignIns);
        Row(html, "Verweigerte Zugriffe (Rolle nicht berechtigt)", f.AccessDenied);
        Row(html, "Automatische Sperren nach 15 Minuten", f.AutoLocks);
        Row(html, "Kontenänderungen (angelegt, gelöscht, Passwort)", f.AccountChanges);
        html.Append("</table>");

        html.Append("<p class=\"small\">Grundlage: Audit-Log von Mascoro (HMAC-SHA256-verkettet, Inhalte AES-256-GCM-verschlüsselt). ");
        html.Append("Unterlage zur Nachweisführung, z. B. für § 8a BSIG und Art. 5 Abs. 2 / Art. 32 DSGVO – ersetzt keine rechtliche Prüfung.</p>");
        html.Append("</body></html>\n");
        return html.ToString();
    }

    private static void Row(StringBuilder html, string label, int value, bool raw = false) =>
        Row(html, label, value.ToString(German), raw);

    private static void Row(StringBuilder html, string label, string value, bool raw = false) =>
        html.Append("<tr><td>").Append(raw ? label : E(label)).Append("</td><td>").Append(E(value)).Append("</td></tr>");

    private static string Percent(double? value) => value is { } v ? (v * 100).ToString("0.00", German) + " %" : "–";

    private static string Date(DateTimeOffset value) =>
        value == DateTimeOffset.MinValue ? "Beginn" : value == DateTimeOffset.MaxValue ? "heute"
        : value.ToLocalTime().ToString("dd.MM.yyyy HH:mm", German);

    /// <summary>Nur die HTML-Sonderzeichen ersetzen (WebUtility.HtmlEncode macht auch Umlaute zu Zahlen-Codes).</summary>
    private static string E(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal).Replace("\"", "&quot;", StringComparison.Ordinal)
        .Replace("'", "&#39;", StringComparison.Ordinal);
}
