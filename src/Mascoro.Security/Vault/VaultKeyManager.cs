using System.Security.Cryptography;
using System.Text;
using Mascoro.Core.Exceptions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Vault;

/// <summary>
/// Schlüsselverwaltung nach dem Wrapping-Prinzip (security-concept.md §3.4).
/// <list type="bullet">
/// <item>Master Key: 256 Bit, zufällig beim Anlegen erzeugt, ändert sich nie. Aus ihm werden per HKDF
///       die Unterschlüssel abgeleitet ("vault-enc", später "token-mac", "audit-mac", …).</item>
/// <item>Wrapping-Schlüssel: Argon2id(Passwort, Salt). Er verschlüsselt nur den Master Key
///       (AES-256-GCM, Tabelle <c>meta</c>, Eintrag <c>wrapped_master_key</c>).</item>
/// <item>Passwortwechsel = Master Key neu verpacken. Einträge werden nicht angefasst.</item>
/// </list>
/// </summary>
public static class VaultKeyManager
{
    private const string SaltKey = "kdf_salt";
    private const string IterationsKey = "kdf_iterations";
    private const string MemoryKey = "kdf_memory_bytes";
    private const string WrappedMasterKey = "wrapped_master_key";
    private static readonly byte[] WrappedMasterKeyAad = Encoding.UTF8.GetBytes("meta:" + WrappedMasterKey);

    /// <summary>
    /// Wechselt das Vault-Passwort (und optional die Argon2id-Kosten). Atomar: Entweder ist danach
    /// nur das neue Passwort gültig, oder der Vault ist unverändert.
    /// </summary>
    /// <param name="newParameters">Neue Argon2id-Kosten; ohne Angabe bleiben die bisherigen.</param>
    /// <exception cref="VaultException">Vault fehlt oder aktuelles Passwort ist falsch.</exception>
    public static async Task ChangePasswordAsync(
        string vaultPath, string currentPassword, string newPassword,
        Argon2idParameters? newParameters = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(vaultPath);
        if (string.IsNullOrWhiteSpace(newPassword))
            throw new ArgumentException("Neues Passwort darf nicht leer sein.", nameof(newPassword));
        if (!File.Exists(vaultPath))
            throw new VaultException("Passwortwechsel nicht möglich: Vault-Datei existiert nicht.");

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = vaultPath, Mode = SqliteOpenMode.ReadWrite, Pooling = false,
        }.ToString();

        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        var masterKey = UnlockMasterKey(connection, currentPassword);
        try
        {
            var parameters = newParameters ?? ReadParameters(connection);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            WriteWrappedMasterKey(connection, transaction, masterKey, newPassword, parameters, upsert: true);
            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(masterKey);
        }
    }

    /// <summary>Erzeugt einen neuen zufälligen Master Key und legt ihn passwortgeschützt in <c>meta</c> ab.</summary>
    internal static byte[] InitializeMasterKey(
        SqliteConnection connection, SqliteTransaction transaction, string password, Argon2idParameters parameters)
    {
        var masterKey = RandomNumberGenerator.GetBytes(VaultKeyDerivation.KeyLength);
        try
        {
            WriteWrappedMasterKey(connection, transaction, masterKey, password, parameters, upsert: false);
            return masterKey;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(masterKey);
            throw;
        }
    }

    /// <summary>Entpackt den Master Key mit dem Passwort.</summary>
    /// <exception cref="VaultException">Falsches Passwort, manipulierte Schlüsseldaten oder kein gültiger Vault.</exception>
    internal static byte[] UnlockMasterKey(SqliteConnection connection, string password)
    {
        byte[] salt, wrapped;
        Argon2idParameters parameters;
        try
        {
            salt = VaultMeta.Read(connection, SaltKey);
            parameters = ReadParameters(connection);
            wrapped = VaultMeta.Read(connection, WrappedMasterKey);
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException or ArgumentException)
        {
            throw new VaultException("Datei ist kein gültiger Mascoro-Vault.", ex);
        }

        var wrappingKey = VaultKeyDerivation.DerivePasswordKey(password, salt, parameters);
        try
        {
            return VaultEncryption.Decrypt(wrapped, wrappingKey, WrappedMasterKeyAad);
        }
        catch (VaultException)
        {
            throw new VaultException("Vault konnte nicht geöffnet werden (falsches Passwort oder beschädigter Vault).");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(wrappingKey);
        }
    }

    private static Argon2idParameters ReadParameters(SqliteConnection connection) =>
        new(BitConverter.ToInt64(VaultMeta.Read(connection, IterationsKey)),
            BitConverter.ToInt32(VaultMeta.Read(connection, MemoryKey)));

    private static void WriteWrappedMasterKey(
        SqliteConnection connection, SqliteTransaction transaction, byte[] masterKey,
        string password, Argon2idParameters parameters, bool upsert)
    {
        var salt = VaultKeyDerivation.GenerateSalt();
        var wrappingKey = VaultKeyDerivation.DerivePasswordKey(password, salt, parameters);
        try
        {
            var wrapped = VaultEncryption.Encrypt(masterKey, wrappingKey, WrappedMasterKeyAad);
            VaultMeta.Write(connection, transaction, SaltKey, salt, upsert);
            VaultMeta.Write(connection, transaction, IterationsKey, BitConverter.GetBytes(parameters.Iterations), upsert);
            VaultMeta.Write(connection, transaction, MemoryKey, BitConverter.GetBytes(parameters.MemoryBytes), upsert);
            VaultMeta.Write(connection, transaction, WrappedMasterKey, wrapped, upsert);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(wrappingKey);
        }
    }
}

/// <summary>Zugriff auf die Schlüssel/Wert-Tabelle <c>meta</c> des Vaults.</summary>
internal static class VaultMeta
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA2100", Justification = "Phase 14 geprüft: nur feste SQL-Bausteine aus dieser Klasse, Benutzereingaben ausschließlich als Parameter.")]
    public static void Write(SqliteConnection connection, SqliteTransaction transaction, string key, byte[] value, bool upsert)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = upsert
            ? "INSERT INTO meta (key, value) VALUES ($key, $value) ON CONFLICT(key) DO UPDATE SET value = excluded.value;"
            : "INSERT INTO meta (key, value) VALUES ($key, $value);";
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }

    public static byte[] Read(SqliteConnection connection, string key)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM meta WHERE key = $key;";
        command.Parameters.AddWithValue("$key", key);
        return command.ExecuteScalar() as byte[]
            ?? throw new InvalidOperationException($"Meta-Eintrag '{key}' fehlt.");
    }
}
