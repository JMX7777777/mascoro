using Mascoro.Core.Exceptions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Vault;

/// <summary>
/// Backup und Wiederherstellung des Vaults (Threat D-01: Vault-Korruption).
/// <list type="bullet">
/// <item>Ein Backup ist eine konsistente Kopie über die SQLite-Online-Backup-API. Die Werte darin sind
///       weiterhin AES-256-GCM-verschlüsselt, das Backup lässt sich nur mit dem Vault-Passwort öffnen.</item>
/// <item>Fail-Closed: Jede Kopie wird zuerst unter einem temporären Namen geschrieben und mit Passwort +
///       Integritätsprüfung verifiziert. Erst danach erhält sie ihren endgültigen Namen bzw. ersetzt den Vault.
///       Bei jedem Fehler bleiben vorhandene Dateien unverändert und temporäre Dateien werden entfernt.</item>
/// <item>Bestehende Backups werden nie überschrieben. Beim Wiederherstellen bleibt der ersetzte Vault als
///       <c>&lt;vault&gt;.pre-restore</c> erhalten.</item>
/// </list>
/// </summary>
public static class VaultBackup
{
    /// <summary>Endung der Sicherheitskopie, die beim Wiederherstellen vom ersetzten Vault angelegt wird.</summary>
    public const string PreRestoreSuffix = ".pre-restore";

    /// <summary>Erstellt ein geprüftes Backup des Vaults.</summary>
    /// <exception cref="VaultException">Vault fehlt, Zieldatei existiert, falsches Passwort oder Prüfung fehlgeschlagen.</exception>
    public static async Task CreateAsync(string vaultPath, string backupPath, string password, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(vaultPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);

        if (!File.Exists(vaultPath))
            throw new VaultException("Backup nicht möglich: Vault-Datei existiert nicht.");
        if (File.Exists(backupPath))
            throw new VaultException("Backup nicht möglich: Zieldatei existiert bereits und wird nicht überschrieben.");

        var tempPath = TempPathNextTo(backupPath);
        try
        {
            using (var source = OpenConnection(vaultPath, SqliteOpenMode.ReadOnly))
            using (var destination = OpenConnection(tempPath, SqliteOpenMode.ReadWriteCreate))
            {
                source.BackupDatabase(destination);
            }

            await VerifyAsync(tempPath, password, cancellationToken);
            File.Move(tempPath, backupPath, overwrite: false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            DeleteQuietly(tempPath);
            throw Wrap(ex, "Backup fehlgeschlagen.");
        }
    }

    /// <summary>Ersetzt den Vault durch ein geprüftes Backup. Funktioniert auch, wenn die Vault-Datei verloren ist.</summary>
    /// <exception cref="VaultException">Backup fehlt, falsches Passwort oder Backup manipuliert/beschädigt.</exception>
    public static async Task RestoreAsync(string backupPath, string vaultPath, string password, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(vaultPath);

        if (!File.Exists(backupPath))
            throw new VaultException("Wiederherstellung nicht möglich: Backup-Datei existiert nicht.");

        // Geprüft wird die Kopie, die tatsächlich eingesetzt wird — nicht das Original (kein Prüf-/Nutzungs-Versatz).
        var tempPath = TempPathNextTo(vaultPath);
        try
        {
            File.Copy(backupPath, tempPath);
            await VerifyAsync(tempPath, password, cancellationToken);

            if (File.Exists(vaultPath))
                File.Replace(tempPath, vaultPath, vaultPath + PreRestoreSuffix);
            else
                File.Move(tempPath, vaultPath);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            DeleteQuietly(tempPath);
            throw Wrap(ex, "Wiederherstellung fehlgeschlagen; der bestehende Vault ist unverändert.");
        }
    }

    // ── intern ───────────────────────────────────────────────────────────────

    private static async Task VerifyAsync(string path, string password, CancellationToken cancellationToken)
    {
        using var vault = SqliteVaultRepository.Open(path, password);
        if (!await vault.VerifyIntegrityAsync(cancellationToken))
            throw new VaultException("Integritätsprüfung fehlgeschlagen (Einträge manipuliert oder beschädigt).");
    }

    internal static SqliteConnection OpenConnection(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    internal static string TempPathNextTo(string path) =>
        Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(path))!,
            $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");

    internal static void DeleteQuietly(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { /* Aufräumen darf den eigentlichen Fehler nicht überdecken */ }
        catch (UnauthorizedAccessException) { }
    }

    private static VaultException Wrap(Exception ex, string message) =>
        ex as VaultException ?? new VaultException(message, ex);
}
