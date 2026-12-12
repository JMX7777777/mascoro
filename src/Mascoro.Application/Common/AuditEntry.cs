namespace Mascoro.Application.Common;

/// <summary>
/// Unveränderlicher Audit-Log-Eintrag mit Kettenintegrität (Chained Hash).
/// Hash = SHA-256(PreviousHash || EventType || UserId || Timestamp || Details)
/// Garantiert: Keine personenbezogenen Klartextdaten in Details.
/// </summary>
public sealed record AuditEntry(
    Guid Id,
    DateTimeOffset Timestamp,
    AuditEventType EventType,
    string UserId,
    Guid? DocumentId,
    string Details,
    string? PreviousHash,
    string Hash)
{
    public Guid Id { get; } = Id != Guid.Empty ? Id : throw new ArgumentException("Id darf nicht Guid.Empty sein.");
    public string UserId { get; } = !string.IsNullOrWhiteSpace(UserId)
        ? UserId
        : throw new ArgumentException("UserId darf nicht leer sein.", nameof(UserId));
    public string Hash { get; } = !string.IsNullOrWhiteSpace(Hash)
        ? Hash
        : throw new ArgumentException("Hash darf nicht leer sein.", nameof(Hash));
}

/// <summary>
/// Ereignistypen für den Audit-Log.
/// Vollständige Auflistung aller security-relevanten Events.
/// </summary>
public enum AuditEventType
{
    // ── Dokument-Events ───────────────────────────────────────────────────────
    DocumentProcessed       = 1,
    DocumentRejected        = 2,
    DocumentDelivered       = 3,

    // ── Token-Events ──────────────────────────────────────────────────────────
    TokenCreated            = 10,
    TokenRetrieved          = 11,
    TokenDeleted            = 12,
    TokenVerificationFailed = 13,

    // ── Vault-Events ──────────────────────────────────────────────────────────
    VaultOpened             = 20,
    VaultClosed             = 21,
    VaultKeyRotated         = 22,
    VaultBackupCreated      = 23,
    VaultRestored           = 24,
    RecoveryKeyCreated      = 25,
    RecoveryKeyUsed         = 26,

    // ── Zugriffs-Events ───────────────────────────────────────────────────────
    AccessDenied            = 30,
    LoginSuccess            = 31,
    LoginFailed             = 32,
    SessionExpired          = 33,
    UserCreated             = 34,
    UserDeleted             = 35,
    PasswordChanged         = 36,

    // ── Sicherheits-Events ────────────────────────────────────────────────────
    AttackSimulatorRun      = 40,
    RiskThresholdExceeded   = 41,
    PolicyViolation         = 42,
    TamperDetected          = 43,

    // ── System-Events ─────────────────────────────────────────────────────────
    SystemStarted           = 50,
    SystemStopped           = 51,
    ConfigurationChanged    = 52,
    AuditExported           = 53,
    ComplianceReportCreated = 54,
    HistoryPurged           = 55,

    // ── Lernen (Phase 15d) ─────────────────────────────────────────────────────
    TermLearned             = 56,
    TermForgotten           = 57
}
