using System.Globalization;
using System.Text.RegularExpressions;

namespace Mascoro.Presentation;

/// <summary>
/// Phase 16: Protokoll-Details bleiben deutsch gespeichert („Schlüssel=Wert; …“ — der KRITIS-Bericht liest sie so, und ein Nachweis
/// ändert sich nie). Für die englische Oberfläche werden Schlüssel und feste Werte nur bei der Anzeige übersetzt; Unbekanntes bleibt.
/// </summary>
internal static partial class AuditDetails
{
    private static readonly Dictionary<string, string> Keys = new(StringComparer.Ordinal)
    {
        ["Rolle"] = "Role", ["Grund"] = "Reason", ["Aktion"] = "Action", ["Version"] = "Version", ["Restrisiko"] = "Recognisability",
        ["Platzhalter"] = "Markers", ["Einträge"] = "Entries", ["Befunde"] = "Findings", ["Anzahl"] = "Count", ["Zeitraum"] = "Period",
        ["Teile"] = "Parts", ["Paket"] = "Package", ["Modus"] = "Level", ["Konten"] = "Accounts", ["Verlauf-Frist"] = "History period",
        ["Token"] = "Markers", ["Stand"] = "As of", ["Schlüssel"] = "Key", ["Repariert"] = "Repaired", ["Nachgeschwärzt"] = "Protected in addition", ["Vergröbert"] = "Generalised",
        ["Muster"] = "Patterns", ["Konto"] = "Account", ["Grenze"] = "Limit", ["Frist"] = "Period", ["Format"] = "Format",
        ["Fehlversuche"] = "Failed attempts", ["Fehler"] = "Error", ["Dokumenthash"] = "Document hash", ["Anker"] = "Anchor",
    };

    private static readonly Dictionary<string, string> Values = new(StringComparer.Ordinal)
    {
        ["abgemeldet"] = "signed out", ["15 Minuten ohne Eingabe"] = "15 minutes without input", ["abgebrochen"] = "stopped",
        ["ungültiger Platzhalter"] = "invalid marker", ["gelöscht"] = "deleted", ["Fehler"] = "error",
        ["Anonymisieren"] = "protect", ["Zurückwandeln"] = "get back", ["Sicherung erstellen"] = "create a backup",
        ["Operator"] = "Editor", ["Viewer"] = "Read only", ["Operator (Vier-Augen)"] = "Editor (four eyes)",
        ["Vault eingerichtet"] = "Set up", ["an"] = "on", ["aus"] = "off", ["eingespielt"] = "added",
        ["Standard"] = "Normal", ["Extended"] = "Strict", ["CriticalInfrastructure"] = "Highest",
        ["Eigene Begriffe: +1 Muster"] = "Own terms: +1 pattern", ["Eigene Begriffe: +1 Wortliste"] = "Own terms: +1 word list",
        ["Eigene Begriffe: -1"] = "Own terms: -1",
    };

    [GeneratedRegex(@"^(\d+) Tage$")]
    private static partial Regex Days();

    [GeneratedRegex(@"^(\d+) Tage ohne Treffer$")]
    private static partial Regex DaysWithoutMatch();

    [GeneratedRegex(@"^(\d+) Tage \(vorher (\d+)\)$")]
    private static partial Regex DaysBefore();

    [GeneratedRegex(@"^(\S+) bis (\S+)$")]
    private static partial Regex Range();

    public static string ToEnglish(string details)
    {
        ArgumentNullException.ThrowIfNull(details);
        return string.Join("; ", details.Split("; ").Select(part =>
        {
            var at = part.IndexOf('=', StringComparison.Ordinal);
            if (at <= 0)
                return Value(part);
            var key = part[..at];
            return Keys.TryGetValue(key, out var english) ? $"{english}={Value(part[(at + 1)..])}" : part;
        }));
    }

    private static string Value(string value)
    {
        if (Values.TryGetValue(value, out var english) || CoreMessages.EnglishFragments.TryGetValue(value, out english))
            return english;
        if (Days().Match(value) is { Success: true } days)
            return string.Create(CultureInfo.InvariantCulture, $"{days.Groups[1].Value} days");
        if (DaysWithoutMatch().Match(value) is { Success: true } without)
            return string.Create(CultureInfo.InvariantCulture, $"{without.Groups[1].Value} days without a match");
        if (DaysBefore().Match(value) is { Success: true } before)
            return string.Create(CultureInfo.InvariantCulture, $"{before.Groups[1].Value} days (before {before.Groups[2].Value})");
        if (Range().Match(value) is { Success: true } range)
            return string.Create(CultureInfo.InvariantCulture, $"{range.Groups[1].Value} to {range.Groups[2].Value}");
        return value;
    }
}
