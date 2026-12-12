namespace Mascoro.Core.Domain;

/// <summary>Name + Passwort einer Person, die eine Aktion bestätigt (z. B. Vier-Augen bei der Wiederherstellung).</summary>
public sealed record Credential(string UserName, string Password)
{
    /// <summary>Nie das Passwort ausgeben — auch nicht in Logs oder Fehlermeldungen.</summary>
    public override string ToString() => $"Credential {{ UserName = {UserName} }}";
}

/// <summary>
/// Beleg einer geprüften Sicherung.
/// </summary>
/// <param name="StateAt">Stand der Sicherung: Zeitpunkt des letzten Audit-Eintrags darin.</param>
/// <param name="Sha256">Prüfsumme der Sicherungsdatei (zum Notieren und späteren Vergleichen).</param>
/// <param name="AuditChainIntact">Ist die Audit-Kette in der Sicherung unversehrt?</param>
public sealed record BackupReceipt(DateTimeOffset StateAt, string Sha256, long Tokens, int Accounts, long AuditEntries, int HistoryEntries,
    bool AuditChainIntact);
