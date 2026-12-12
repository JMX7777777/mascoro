using Mascoro.Core.Domain;

namespace Mascoro.Core.Engines;

/// <summary>
/// Sicherung und Wiederherstellung des Vaults (Phase 13; DVGW G 1000 / threat-model D-01: Vault-Korruption).
/// <list type="bullet">
/// <item>Eine Sicherung ist <b>eine</b> Datei — Air-Gap-fähig: auf einen USB-Stick oder ein Offline-Medium legen. Alle Werte darin bleiben
///       verschlüsselt; öffnen lässt sie sich nur mit den Passwörtern der Konten, die es zum Zeitpunkt der Sicherung gab.</item>
/// <item>Sichern darf ein Admin (Passwort zur Bestätigung erneut eingeben). Einspielen nur mit <b>Vier-Augen</b>: ein Admin <b>und</b>
///       ein Operator aus der Sicherung, zwei verschiedene Personen. Der Operator ist nötig, weil nur er die Originalwerte prüfen kann.</item>
/// <item>Fail-Closed: Geprüft wird die Kopie, die eingesetzt wird. Ist etwas falsch, bleibt der bestehende Vault unverändert.</item>
/// </list>
/// Die Personen bestätigen sich selbst mit Passwort — die Rollen werden nicht vom Aufrufer behauptet, sondern aus den Konten gelesen.
/// </summary>
public interface IRecoveryEngine
{
    /// <summary>Erstellt eine geprüfte Sicherung. Bestehende Dateien werden nie überschrieben.</summary>
    /// <exception cref="UnauthorizedAccessException">Die Person ist kein Admin.</exception>
    /// <exception cref="Exceptions.VaultException">Passwort falsch, Ziel existiert, Prüfung fehlgeschlagen.</exception>
    Task<BackupReceipt> CreateBackupAsync(string backupPath, Credential admin, CancellationToken cancellationToken = default);

    /// <summary>Prüft eine Sicherung vollständig (auch die Originalwerte), ohne etwas zu verändern.</summary>
    Task<BackupReceipt> VerifyBackupAsync(string backupPath, Credential admin, Credential @operator, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ersetzt den Vault durch die geprüfte Sicherung (funktioniert auch, wenn die Vault-Datei verloren ist). Der ersetzte Vault bleibt
    /// als <c>&lt;vault&gt;.pre-restore-&lt;Zeit&gt;</c> erhalten. Alles nach dem Stand der Sicherung ist danach nicht mehr im Vault.
    /// </summary>
    Task<BackupReceipt> RestoreAsync(string backupPath, Credential admin, Credential @operator, CancellationToken cancellationToken = default);
}
