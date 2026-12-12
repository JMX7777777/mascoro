using Mascoro.Application.Common;

namespace Mascoro.Application.Repositories;

/// <summary>
/// Append-Only Audit-Log Repository mit Kettenintegrität.
/// Bewusst: Kein Update, kein Delete — Audit-Logs sind unveränderlich (KRITIS §8a BSIG).
/// Jeder Eintrag ist signiert und mit dem vorherigen verkettet (tamper-evident, nicht tamper-proof).
/// Seit Phase 10 berechnet der Speicher Kette, Zeitstempel und Signatur selbst; Aufrufer liefern nur den Inhalt.
/// </summary>
public interface IAuditRepository
{
    /// <summary>
    /// Hängt einen Eintrag an und gibt ihn mit Zeitstempel, Vorgänger-Hash und Signatur zurück.
    /// <paramref name="details"/> darf niemals personenbezogene Klartextdaten enthalten.
    /// </summary>
    Task<AuditEntry> AppendAsync(
        AuditEventType eventType,
        string userId,
        Guid? documentId,
        string details,
        CancellationToken cancellationToken = default);

    /// <summary>Gibt Einträge für ein bestimmtes Dokument zurück (für De-Tokenisierungs-Protokoll).</summary>
    Task<IReadOnlyList<AuditEntry>> GetEntriesForDocumentAsync(
        Guid documentId,
        CancellationToken cancellationToken = default);

    /// <summary>Gibt Einträge für einen Zeitraum zurück (für KRITIS-Auditbericht), älteste zuerst.</summary>
    Task<IReadOnlyList<AuditEntry>> GetEntriesForPeriodAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default);

    /// <summary>Prüft Hash-Kettenintegrität und Signaturen (kein Eintrag verändert, entfernt, eingefügt oder vertauscht).</summary>
    Task<bool> VerifyChainIntegrityAsync(CancellationToken cancellationToken = default);
}
