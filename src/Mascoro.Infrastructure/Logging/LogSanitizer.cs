using System.Text.RegularExpressions;

namespace Mascoro.Infrastructure.Logging;

/// <summary>
/// Bereinigt Log-Strings von personenbezogenen Daten (PII).
/// Schützt vor unbeabsichtigtem Datenleck durch Log-Ausgaben.
/// Alle Regex sind compiled und thread-safe (GeneratedRegex).
/// </summary>
public static partial class LogSanitizer
{
    // ── Regex-Definitionen (GeneratedRegex für Performance) ─────────────────

    /// <summary>E-Mail-Adressen (RFC 5321 vereinfacht, deckt 99%+ der Praxisfälle ab).</summary>
    [GeneratedRegex(
        @"[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    /// <summary>IBANs: DE (22 Zeichen), AT (20), CH (21), NL (18) — häufigste in DACH-Raum.</summary>
    [GeneratedRegex(
        @"\b(?:DE|AT|CH|NL|FR|GB)[0-9]{2}[A-Z0-9]{11,27}\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant)]
    private static partial Regex IbanRegex();

    /// <summary>Telefonnummern: Internationales Format (+49...) und deutsches Format (0.../030...).</summary>
    [GeneratedRegex(
        @"(?:\+49|0049|0)\s?(?:\(?[\d\s\/\-]{3,6}\)?\s?)?[\d\s\/\-]{5,12}(?=\s|$|[,.])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant)]
    private static partial Regex PhoneRegex();

    /// <summary>Mascoro-Platzhalter im Format A (<c>[Person 1 · K7Q2]</c>, Phase 15b).</summary>
    private static Regex MascoroTokenRegex() => Core.Domain.PlaceholderFormat.Canonical;

    // ── Öffentliche API ──────────────────────────────────────────────────────

    /// <summary>
    /// Ersetzt alle erkannten PII-Muster im Log-String durch Platzhalter.
    /// Reihenfolge: Mascoro-Token → IBAN → E-Mail → Telefon (spezifisch → allgemein).
    /// </summary>
    /// <param name="message">Zu bereinigender Log-String.</param>
    /// <returns>Bereinigter String. Bei null: leerer String.</returns>
    public static string Sanitize(string? message)
    {
        if (string.IsNullOrEmpty(message))
            return string.Empty;

        // Reihenfolge wichtig: Spezifischste Muster zuerst
        var sanitized = MascoroTokenRegex().Replace(message, "[TOKEN_REDACTED]");
        sanitized = IbanRegex().Replace(sanitized, "[IBAN_REDACTED]");
        sanitized = EmailRegex().Replace(sanitized, "[EMAIL_REDACTED]");
        sanitized = PhoneRegex().Replace(sanitized, "[PHONE_REDACTED]");

        return sanitized;
    }
}
