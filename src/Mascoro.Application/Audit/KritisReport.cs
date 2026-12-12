using System.Globalization;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;

namespace Mascoro.Application.Audit;

/// <summary>Wie oft ein Angriffsmuster eine Freigabe verhindert hat.</summary>
public sealed record PatternCount(string Pattern, int Count);

/// <summary>Kennzahlen eines Zeitraums — nur Zahlen, keine Namen, keine Inhalte.</summary>
public sealed record KritisFigures(
    int Released,
    IReadOnlyDictionary<ProcessingMode, int> ReleasedByMode,
    int Blocked,
    IReadOnlyDictionary<ProcessingMode, int> BlockedByMode,
    int Rejected,
    int AttackRuns,
    double? AverageRisk,
    double? MaximumRisk,
    IReadOnlyList<PatternCount> BlockingPatterns,
    int Detokenizations,
    int PlaceholdersReturned,
    int ForgedPlaceholders,
    int AccessDenied,
    int SignIns,
    int FailedSignIns,
    int AutoLocks,
    int AccountChanges);

/// <summary>KRITIS-Nachweis für einen Zeitraum.</summary>
public sealed record KritisReport(
    DateTimeOffset From,
    DateTimeOffset To,
    DateTimeOffset CreatedAt,
    int EntriesInPeriod,
    bool ChainIntact,
    AuditAnchor? Anchor,
    AnchorCheck EarlierAnchor,
    KritisFigures Figures);

/// <summary>KRITIS-Bericht erstellen (Phase 12, nur Admin).</summary>
public interface IKritisReportUseCase
{
    /// <param name="earlier">Prüfanker aus dem letzten Bericht (optional).</param>
    Task<KritisReport> CreateAsync(IUserSession session, DateTimeOffset from, DateTimeOffset to, AuditAnchor? earlier,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Zählt die Audit-Einträge eines Zeitraums aus (Details-Format der Abläufe aus Phase 10/11: „Schlüssel=Wert; …“).
/// Das Erstellen wird selbst protokolliert.
/// </summary>
public sealed class KritisReportUseCase(IAuditLogUseCase auditLog, TimeProvider clock) : IKritisReportUseCase
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public async Task<KritisReport> CreateAsync(IUserSession session, DateTimeOffset from, DateTimeOffset to, AuditAnchor? earlier,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        await AuditLogUseCase.RequireAsync(session, UserRole.Admin, "KRITIS-Bericht erstellen", cancellationToken);
        var page = await auditLog.LoadAsync(session, from, to, cancellationToken);
        var check = await auditLog.CheckAnchorAsync(session, earlier, cancellationToken);

        var report = new KritisReport(from, to, clock.GetUtcNow(), page.Entries.Count, page.ChainIntact, page.Anchor, check, Count(page.Entries));
        await session.Audit.AppendAsync(AuditEventType.ComplianceReportCreated, session.User.UserName, null,
            $"Zeitraum={AuditLogUseCase.Iso(from)} bis {AuditLogUseCase.Iso(to)}; Einträge={report.EntriesInPeriod}; Anker={page.Anchor?.Count ?? 0}",
            cancellationToken);
        return report;
    }

    private static KritisFigures Count(IReadOnlyList<AuditEntry> entries)
    {
        Dictionary<ProcessingMode, int> released = Enum.GetValues<ProcessingMode>().ToDictionary(m => m, _ => 0);
        Dictionary<ProcessingMode, int> blocked = Enum.GetValues<ProcessingMode>().ToDictionary(m => m, _ => 0);
        var risks = new List<double>();
        var patterns = new Dictionary<string, int>(StringComparer.Ordinal);
        int placeholders = 0, failedSignIns = 0;

        foreach (var e in entries)
        {
            var details = Parse(e.Details);
            switch (e.EventType)
            {
                case AuditEventType.DocumentProcessed:
                    if (Mode(details) is { } releasedMode)
                        released[releasedMode]++;
                    if (Percent(details) is { } risk)
                        risks.Add(risk);
                    break;
                case AuditEventType.RiskThresholdExceeded:
                    if (Mode(details) is { } blockedMode)
                        blocked[blockedMode]++;
                    foreach (var pattern in Findings(details))
                        patterns[pattern] = patterns.GetValueOrDefault(pattern) + 1;
                    break;
                case AuditEventType.TokenRetrieved:
                    placeholders += Number(details, "Platzhalter");
                    break;
                case AuditEventType.LoginFailed:
                    failedSignIns += Number(details, "Fehlversuche");
                    break;
            }
        }

        int Of(AuditEventType type) => entries.Count(e => e.EventType == type);
        return new KritisFigures(
            released.Values.Sum(), released, blocked.Values.Sum(), blocked,
            Of(AuditEventType.DocumentRejected), Of(AuditEventType.AttackSimulatorRun),
            risks.Count == 0 ? null : risks.Average(), risks.Count == 0 ? null : risks.Max(),
            patterns.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).Select(p => new PatternCount(p.Key, p.Value)).ToList(),
            Of(AuditEventType.TokenRetrieved), placeholders, Of(AuditEventType.TokenVerificationFailed),
            Of(AuditEventType.AccessDenied), Of(AuditEventType.LoginSuccess), failedSignIns, Of(AuditEventType.SessionExpired),
            Of(AuditEventType.UserCreated) + Of(AuditEventType.UserDeleted) + Of(AuditEventType.PasswordChanged));
    }

    private static Dictionary<string, string> Parse(string details)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in details.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var at = part.IndexOf('=', StringComparison.Ordinal);
            if (at > 0)
                result.TryAdd(part[..at], part[(at + 1)..]);
        }
        return result;
    }

    private static ProcessingMode? Mode(Dictionary<string, string> details) =>
        details.TryGetValue("Modus", out var text) && Enum.TryParse<ProcessingMode>(text, out var mode) && Enum.IsDefined(mode) ? mode : null;

    /// <summary>„1,20 %“ (de-DE, evtl. geschütztes Leerzeichen) → 0,012.</summary>
    private static double? Percent(Dictionary<string, string> details)
    {
        if (!details.TryGetValue("Restrisiko", out var text))
            return null;
        var digits = new string(text.Where(c => char.IsDigit(c) || c == ',').ToArray());
        return double.TryParse(digits, NumberStyles.AllowDecimalPoint, German, out var value) ? value / 100 : null;
    }

    private static IEnumerable<string> Findings(Dictionary<string, string> details) =>
        details.TryGetValue("Befunde", out var text) && text != "-"
            ? text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            : [];

    private static int Number(Dictionary<string, string> details, string key) =>
        details.TryGetValue(key, out var text) && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;
}
