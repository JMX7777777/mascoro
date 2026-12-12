using System.Globalization;
using Mascoro.Application.Common;
using Mascoro.Core.Exceptions;

namespace Mascoro.Presentation;

/// <summary>Texte für die Oberfläche.</summary>
internal static class UserMessages
{
    /// <summary>
    /// Meldung für den Bildschirm. Mascoro-Fehler und Berechtigungsfehler sind garantiert ohne personenbezogene Daten;
    /// alles andere könnte Pfade oder Inhalte enthalten und wird darum nicht gezeigt.
    /// </summary>
    public static string For(Exception ex) => ex switch
    {
        MascoroException or UnauthorizedAccessException => Shown(ex.Message),
        ArgumentException argument => Shown(argument.Message.Split(" (Parameter", 2)[0]),
        _ => UiText.Error_Unexpected,
    };

    /// <summary>Phase 16: Auf Englisch die Übersetzung der Kern-Meldung; fehlt sie, bleibt der Grund lesbar statt verschwiegen.</summary>
    private static string Shown(string message) =>
        Localization.Current.TwoLetterISOLanguageName == "en" ? CoreMessages.ToEnglish(message) ?? Everyday(message) : Everyday(message);

    /// <summary>
    /// Phase 15c: Fachwörter der Kern-Meldungen (für Log und Tests technisch) → Alltagssprache. Längere Wendungen zuerst, damit
    /// Artikel und Endungen stimmen („Unbekannter Platzhalter“ → „Unbekannte Markierung“).
    /// </summary>
    private static readonly (string Technical, string Everyday)[] Words =
    [
        ("Mascoro-Vault", "Mascoro-Speicher"), ("Vault konnte", "Der Speicher konnte"), ("Vault-Datei", "Speicherdatei"),
        ("Vault-Eintrag", "Speichereintrag"), ("Vault", "Speicher"),
        ("Operator-Konto", "Bearbeiter-Konto"), ("Operator", "Bearbeiter"),
        ("Unbekannter Platzhalter", "Unbekannte Markierung"), ("Beschädigter Platzhalter", "Beschädigte Markierung"),
        ("Platzhalter-Code", "Markierungs-Code"), ("Platzhalter-Format", "Markierungs-Format"), ("Platzhalter-Zuordnungen", "Markierungen"),
        ("Platzhalter eines", "Markierungen eines"), ("keine Platzhalter", "keine Markierungen"), ("darf Platzhalter", "darf Markierungen"),
        ("Platzhalter", "Markierung"),
        ("Tokenisierung", "Schützen"), ("Token existiert", "Eintrag existiert"), ("Token", "Eintrag"),
        ("Rückwandlung", "Zurückholen"), ("zurückverwandeln", "zurückholen"), ("zurückwandeln", "zurückholen"),
        ("Anonymisierung", "Schützen"), ("anonymisieren", "schützen"), ("Restrisiko", "Erkennbarkeit"),
    ];

    internal static string Everyday(string message) =>
        Words.Aggregate(message, (text, word) => text.Replace(word.Technical, word.Everyday, StringComparison.Ordinal));

    /// <summary>Rolle in Alltagssprache („Operator“ ist ein Fachwort und heißt auf dem Bildschirm „Bearbeiter“).</summary>
    public static string RoleTitle(Mascoro.Core.Domain.UserRole role) => role switch
    {
        Mascoro.Core.Domain.UserRole.Admin => UiText.Role_Admin,
        Mascoro.Core.Domain.UserRole.Operator => UiText.Role_Operator,
        _ => UiText.Role_Viewer,
    };

    public static string Percent(double value) => (value * 100).ToString("0.0", Localization.Current) + " %";

    public static string ModeTitle(ProcessingMode mode) => mode switch
    {
        ProcessingMode.Standard => UiText.Mode_Normal,
        ProcessingMode.Extended => UiText.Mode_Strict,
        ProcessingMode.CriticalInfrastructure => UiText.Mode_Highest,
        _ => mode.ToString(),
    };

    /// <summary>Ereignis auf Deutsch (Audit-Ansicht).</summary>
    public static string EventTitle(AuditEventType type) =>
        UiText.ResourceManager.GetString($"Event_{type}", UiText.Culture) ?? type.ToString();

    /// <summary>Datum mit Uhrzeit — deutsch „12.12.2026 14:30“, englisch „12 Dec 2026 14:30“ (eindeutig in jedem Land).</summary>
    public static string Date(DateTimeOffset value) =>
        value.ToLocalTime().ToString(Localization.Current.TwoLetterISOLanguageName == "de" ? "dd.MM.yyyy HH:mm" : "d MMM yyyy HH:mm", Localization.Current);
}
