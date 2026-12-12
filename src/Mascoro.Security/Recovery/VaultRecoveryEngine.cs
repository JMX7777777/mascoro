using System.Globalization;
using System.Security.Cryptography;
using Mascoro.Application.Common;
using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Sessions;
using Mascoro.Security.Vault;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Recovery;

/// <summary>
/// Sicherung + Vier-Augen-Wiederherstellung des Konten-Vaults (Phase 13). Siehe <see cref="IRecoveryEngine"/>.
/// <list type="bullet">
/// <item>Sichern: SQLite-Online-Backup in eine temporäre Datei neben dem Ziel, dort mit dem Admin-Konto geöffnet und geprüft
///       (Konten, Audit-Kette, Verlauf), erst dann unter dem endgültigen Namen. Originalwerte kann der Admin nicht prüfen — er besitzt
///       den Schlüssel nicht; das geschieht beim Prüfen/Einspielen durch den Operator.</item>
/// <item>Einspielen: Kopie neben den Vault, beide Personen melden sich <b>an der Kopie</b> an (die Passwörter der Sicherung zählen),
///       alles wird geprüft — auch jeder Originalwert —, beide Personen werden in der Kopie protokolliert, dann ersetzt die Kopie
///       den Vault in einem Schritt.</item>
/// </list>
/// </summary>
public sealed class VaultRecoveryEngine(VaultLocation location, TimeProvider? clock = null) : IRecoveryEngine
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public async Task<BackupReceipt> CreateBackupAsync(string backupPath, Credential admin, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        ArgumentNullException.ThrowIfNull(admin);
        if (!File.Exists(location.Path))
            throw new VaultException("Sicherung nicht möglich: Es gibt noch keinen Vault.");
        if (File.Exists(backupPath))
            throw new VaultException("Sicherung nicht möglich: Die Zieldatei existiert bereits und wird nicht überschrieben.");

        using var access = await VaultAccounts.AuthenticateAsync(location.Path, admin.UserName, admin.Password, _clock, cancellationToken);
        if (access.Role != UserRole.Admin)
        {
            await LogAsync(access, AuditEventType.AccessDenied, $"Aktion=Sicherung erstellen; Rolle={access.Role}", cancellationToken);
            throw new UnauthorizedAccessException("Eine Sicherung darf nur ein Admin erstellen.");
        }

        var temp = VaultBackup.TempPathNextTo(backupPath);
        BackupReceipt receipt;
        try
        {
            using (var source = VaultBackup.OpenConnection(location.Path, SqliteOpenMode.ReadOnly))
            using (var destination = VaultBackup.OpenConnection(temp, SqliteOpenMode.ReadWriteCreate))
                source.BackupDatabase(destination);

            using (var copy = await OpenCopyAsync(temp, admin, "Admin", cancellationToken))
                receipt = await InspectAsync(copy, originals: null, cancellationToken);
            receipt = receipt with { Sha256 = await HashAsync(temp, cancellationToken) };

            File.Move(temp, backupPath, overwrite: false);
            RestrictToOwner(backupPath);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            VaultBackup.DeleteQuietly(temp);
            throw ex as VaultException ?? new VaultException("Sicherung fehlgeschlagen.", ex);
        }
        catch
        {
            VaultBackup.DeleteQuietly(temp);
            throw;
        }

        await LogAsync(access, AuditEventType.VaultBackupCreated,
            $"Token={receipt.Tokens}; Konten={receipt.Accounts}; SHA-256={receipt.Sha256[..16]}", cancellationToken);
        return receipt;
    }

    public async Task<BackupReceipt> VerifyBackupAsync(string backupPath, Credential admin, Credential @operator,
        CancellationToken cancellationToken = default)
    {
        var (receipt, temp) = await PrepareAsync(backupPath, admin, @operator, onVerified: null, cancellationToken);
        VaultBackup.DeleteQuietly(temp);
        return receipt;
    }

    public async Task<BackupReceipt> RestoreAsync(string backupPath, Credential admin, Credential @operator,
        CancellationToken cancellationToken = default)
    {
        var (receipt, temp) = await PrepareAsync(backupPath, admin, @operator, async (a, o, r) =>
        {
            var details = string.Create(CultureInfo.InvariantCulture,
                $"Stand={r.StateAt.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}; SHA-256={r.Sha256[..16]}");
            await LogAsync(a, AuditEventType.VaultRestored, $"Rolle=Admin; {details}", cancellationToken);
            await LogAsync(o, AuditEventType.VaultRestored, $"Rolle=Operator (Vier-Augen); {details}", cancellationToken);
        }, cancellationToken);

        try
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(location.Path))
                File.Replace(temp, location.Path, $"{location.Path}.pre-restore-{_clock.GetUtcNow():yyyyMMdd-HHmmssfff}");
            else
                File.Move(temp, location.Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            VaultBackup.DeleteQuietly(temp);
            throw new VaultException("Wiederherstellung fehlgeschlagen; der bestehende Vault ist unverändert.", ex);
        }
        return receipt;
    }

    // ── intern ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Kopie neben den Vault, Vier-Augen-Anmeldung an der Kopie, vollständige Prüfung. Bei jedem Fehler wird die Kopie entfernt.</summary>
    private async Task<(BackupReceipt Receipt, string Temp)> PrepareAsync(string backupPath, Credential admin, Credential @operator,
        Func<VaultAccess, VaultAccess, BackupReceipt, Task>? onVerified, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        ArgumentNullException.ThrowIfNull(admin);
        ArgumentNullException.ThrowIfNull(@operator);
        if (!File.Exists(backupPath))
            throw new VaultException("Die Sicherungsdatei existiert nicht.");
        if (string.Equals(admin.UserName.Trim(), @operator.UserName.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Vier-Augen-Prinzip: Es braucht zwei verschiedene Personen.");

        var folder = Path.GetDirectoryName(Path.GetFullPath(location.Path))!;
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(folder);
        else
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var temp = VaultBackup.TempPathNextTo(location.Path);
        try
        {
            File.Copy(backupPath, temp);
            RestrictToOwner(temp);
            BackupReceipt receipt;
            using (var a = await OpenCopyAsync(temp, admin, "Admin", cancellationToken))
            using (var o = await OpenCopyAsync(temp, @operator, "Operator", cancellationToken))
            {
                if (a.Role != UserRole.Admin || o.Role != UserRole.Operator)
                    throw new UnauthorizedAccessException("Vier-Augen-Prinzip: Es braucht einen Admin und einen Operator aus der Sicherung.");

                receipt = await InspectAsync(a, o, cancellationToken);
                receipt = receipt with { Sha256 = await HashAsync(backupPath, cancellationToken) };
                if (onVerified is not null)
                    await onVerified(a, o, receipt);
            }
            SqliteConnection.ClearAllPools();
            return (receipt, temp);
        }
        catch
        {
            SqliteConnection.ClearAllPools();
            VaultBackup.DeleteQuietly(temp);
            throw;
        }
    }

    private async Task<VaultAccess> OpenCopyAsync(string path, Credential person, string slot, CancellationToken cancellationToken)
    {
        try
        {
            return await VaultAccounts.AuthenticateAsync(path, person.UserName, person.Password, _clock, cancellationToken);
        }
        catch (VaultException ex)
        {
            throw new VaultException($"{slot}-Anmeldung an der Sicherung fehlgeschlagen: {ex.Message}", ex);
        }
    }

    /// <summary>Prüft alles, was die Schlüssel erlauben. <paramref name="originals"/> = Operator-Zugang für die Originalwerte.</summary>
    private static async Task<BackupReceipt> InspectAsync(VaultAccess admin, VaultAccess? originals, CancellationToken cancellationToken)
    {
        if (originals is not null && !await originals.Vault.VerifyIntegrityAsync(cancellationToken))
            throw new VaultException("Die Sicherung ist beschädigt oder wurde manipuliert (Originalwerte).");

        using var log = admin.CreateAuditLog();
        var intact = await log.VerifyChainIntegrityAsync(cancellationToken);
        var entries = await log.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, cancellationToken);
        // Jeder Vault beginnt mit „Vault eingerichtet“: Ein leeres Log ist nie echt, auch wenn eine leere Kette „unversehrt“ wäre.
        intact &= entries.Count > 0;
        if (originals is not null && !intact)
            throw new VaultException("Die Sicherung ist beschädigt oder wurde manipuliert (Audit-Log).");
        var history = await admin.CreateHistory().ListAsync(cancellationToken);   // entschlüsselt jeden Eintrag
        var accounts = await admin.ListAccountsAsync(cancellationToken);

        return new BackupReceipt(entries.Count == 0 ? DateTimeOffset.MinValue : entries[^1].Timestamp, "",
            await admin.Vault.GetTokenCountAsync(cancellationToken), accounts.Count, entries.Count, history.Count, intact);
    }

    private static async Task<string> HashAsync(string path, CancellationToken cancellationToken)
    {
        SqliteConnection.ClearAllPools();
        await using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken));
    }

    private static async Task LogAsync(VaultAccess access, AuditEventType type, string details, CancellationToken cancellationToken)
    {
        using var log = access.CreateAuditLog();
        await log.AppendAsync(type, access.UserName, null, details, cancellationToken);
    }

    /// <summary>Unter Linux/macOS: nur der Besitzer darf die Datei lesen (wie der Vault selbst).</summary>
    private static void RestrictToOwner(string path)
    {
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }
}
