using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;

namespace Mascoro.Application.Audit;

/// <summary>
/// Prüfanker: Anzahl der Einträge + Hash des letzten Eintrags im <b>ganzen</b> Audit-Log. Steht im KRITIS-Bericht (außerhalb
/// von Mascoro abgelegt). Beim nächsten Mal muss genau dieser Eintrag noch an derselben Stelle stehen — sonst wurde
/// abgeschnitten, umgeschrieben oder eine alte Sicherung eingespielt.
/// </summary>
public sealed partial record AuditAnchor(long Count, string LastHash)
{
    private const string Prefix = "MASCORO-ANKER-1-";

    public override string ToString() => $"{Prefix}{Count.ToString(CultureInfo.InvariantCulture)}-{LastHash}";

    public static bool TryParse(string? text, out AuditAnchor? anchor)
    {
        anchor = null;
        var match = Format().Match(text?.Trim() ?? "");
        if (!match.Success || !long.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count < 1)
            return false;
        anchor = new AuditAnchor(count, match.Groups[2].Value.ToLowerInvariant());
        return true;
    }

    [GeneratedRegex(@"^MASCORO-ANKER-1-(\d{1,18})-([0-9a-fA-F]{64})$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Format();
}

/// <summary>Ergebnis der Anker-Prüfung.</summary>
public enum AnchorCheck
{
    NotGiven,
    Confirmed,
    Mismatch,
}

/// <summary>Audit-Einträge eines Zeitraums (nur die, die der Benutzer sehen darf) + Zustand des ganzen Logs.</summary>
public sealed record AuditLogPage(IReadOnlyList<AuditEntry> Entries, bool ChainIntact, AuditAnchor? Anchor);

/// <summary>Audit-Log lesen + exportieren (Phase 12).</summary>
public interface IAuditLogUseCase
{
    Task<AuditLogPage> LoadAsync(IUserSession session, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default);

    Task<string> ExportCsvAsync(IUserSession session, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default);

    Task<AnchorCheck> CheckAnchorAsync(IUserSession session, AuditAnchor? earlier, CancellationToken cancellationToken = default);
}

/// <summary>
/// Admin: alle Einträge · Operator: nur die eigenen · Viewer: keine (security-concept §7; Ablehnung wird protokolliert).
/// Der CSV-Export ist für den internen Gebrauch (enthält Benutzernamen) und wird selbst protokolliert.
/// </summary>
public sealed class AuditLogUseCase : IAuditLogUseCase
{
    public async Task<AuditLogPage> LoadAsync(IUserSession session, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
    {
        var visible = await VisibleAsync(session, from, to, cancellationToken);
        var all = await session.Audit.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, cancellationToken);
        var intact = await session.Audit.VerifyChainIntegrityAsync(cancellationToken);
        return new AuditLogPage(visible, intact, AnchorOf(all));
    }

    public async Task<string> ExportCsvAsync(IUserSession session, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
    {
        var entries = await VisibleAsync(session, from, to, cancellationToken);
        var csv = new StringBuilder("Zeitpunkt (UTC);Ereignis;Benutzer;Dokument;Details;Hash\r\n");
        foreach (var e in entries)
        {
            csv.Append(Iso(e.Timestamp)).Append(';')
               .Append(e.EventType).Append(';')
               .Append(Cell(e.UserId)).Append(';')
               .Append(e.DocumentId?.ToString("D") ?? "").Append(';')
               .Append(Cell(e.Details)).Append(';')
               .Append(e.Hash).Append("\r\n");
        }
        await session.Audit.AppendAsync(AuditEventType.AuditExported, session.User.UserName, null,
            $"Einträge={entries.Count}; Zeitraum={Iso(from)} bis {Iso(to)}", cancellationToken);
        return csv.ToString();
    }

    public async Task<AnchorCheck> CheckAnchorAsync(IUserSession session, AuditAnchor? earlier, CancellationToken cancellationToken = default)
    {
        await RequireAsync(session, UserRole.Admin, "Prüfanker prüfen", cancellationToken);
        if (earlier is null)
            return AnchorCheck.NotGiven;
        var all = await session.Audit.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, cancellationToken);
        return earlier.Count <= all.Count && string.Equals(all[(int)earlier.Count - 1].Hash, earlier.LastHash, StringComparison.OrdinalIgnoreCase)
            ? AnchorCheck.Confirmed
            : AnchorCheck.Mismatch;
    }

    internal static AuditAnchor? AnchorOf(IReadOnlyList<AuditEntry> all) => all.Count == 0 ? null : new AuditAnchor(all.Count, all[^1].Hash);

    internal static string Iso(DateTimeOffset value) =>
        value == DateTimeOffset.MinValue ? "Anfang" : value == DateTimeOffset.MaxValue ? "Ende"
        : value.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    /// <summary>Nur was die Rolle sehen darf.</summary>
    private static async Task<IReadOnlyList<AuditEntry>> VisibleAsync(IUserSession session, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (from > to)
            throw new ArgumentException("Der Zeitraum beginnt nach seinem Ende.", nameof(from));
        if (session.User.Role == UserRole.Viewer)
            await RequireAsync(session, UserRole.Admin, "Audit-Log lesen", cancellationToken);

        var entries = await session.Audit.GetEntriesForPeriodAsync(from, to, cancellationToken);
        return session.User.Role == UserRole.Admin
            ? entries
            : entries.Where(e => string.Equals(e.UserId, session.User.UserName, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    internal static async Task RequireAsync(IUserSession session, UserRole role, string action, CancellationToken cancellationToken)
    {
        if (session.User.Role == role)
            return;
        await session.Audit.AppendAsync(AuditEventType.AccessDenied, session.User.UserName, null, $"Aktion={action}; Rolle={session.User.Role}", cancellationToken);
        throw new UnauthorizedAccessException($"Diese Rolle darf nicht: {action}.");
    }

    /// <summary>CSV-Zelle: Formel-Anfänge entschärfen (CSV-Injection), bei Bedarf in Anführungszeichen.</summary>
    private static string Cell(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            value = "'" + value;
        return value.IndexOfAny([';', '"', '\r', '\n']) >= 0 ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : value;
    }
}
