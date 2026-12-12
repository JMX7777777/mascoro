using System.Security.Cryptography;
using System.Text;
using Mascoro.Application.Packages;
using Mascoro.Application.Repositories;
using Mascoro.Core.Exceptions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Packages;

/// <summary>
/// Paket-Einstellungen und eigene Begriffe (Phase 15e) in der Vault-Tabelle <c>meta</c>: <c>detection_config</c> (JSON) und
/// <c>detection_config_mac</c> = HMAC-SHA256(config-mac, Version | JSON). Die Einrichtung schreibt immer einen Eintrag — fehlt er
/// später oder stimmt die Signatur nicht, wurde die Datei verändert (Fail-Closed). Nicht verschlüsselt: Pakete und eigene Begriffe
/// sind Branchenwissen, keine Personendaten; geschützt ist ihre Unversehrtheit.
/// </summary>
/// <remarks>Grenze: Eine ältere, gültig signierte Fassung zurückzuspielen erkennt die Signatur nicht (wie bei jeder Sicherung).</remarks>
public sealed class SqliteDetectionSettings : IDetectionSettingsRepository
{
    private const string Version = "mascoro-config-v1";
    private const string ConfigKey = "detection_config";
    private const string MacKey = "detection_config_mac";
    private readonly string _connectionString;
    private readonly Func<byte[]> _key;

    /// <param name="key">Liefert „config-mac“; wirft <see cref="UnauthorizedAccessException"/>, wenn die Rolle ihn nicht hat.</param>
    internal SqliteDetectionSettings(string connectionString, Func<byte[]> key)
    {
        _connectionString = connectionString;
        _key = key;
    }

    public async Task<DetectionSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        var key = _key();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var json = await ReadAsync(connection, ConfigKey, cancellationToken);
        var mac = await ReadAsync(connection, MacKey, cancellationToken);
        if (json is null || mac is null)
            throw new VaultException("Die Einstellungen der Erkennung fehlen — die Vault-Datei wurde verändert. Bitte eine Sicherung einspielen.");
        byte[] stored;
        try
        {
            stored = Convert.FromHexString(mac);
        }
        catch (FormatException)
        {
            throw new VaultException("Die Einstellungen der Erkennung wurden verändert. Bitte eine Sicherung einspielen.");
        }
        if (!CryptographicOperations.FixedTimeEquals(stored, Sign(key, json)))
            throw new VaultException("Die Einstellungen der Erkennung wurden verändert. Bitte eine Sicherung einspielen.");
        try
        {
            return PackageValidator.ParseSettings(json);
        }
        catch (ArgumentException)
        {
            throw new VaultException("Die Einstellungen der Erkennung sind beschädigt. Bitte eine Sicherung einspielen.");
        }
    }

    public async Task SaveAsync(DetectionSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var key = _key();
        PackageValidator.ValidateSettings(settings);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        Write(connection, transaction, key, settings);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Schreibt Einstellungen samt Signatur (auch von der Einrichtung genutzt, in deren Transaktion).</summary>
    internal static void Write(SqliteConnection connection, SqliteTransaction transaction, byte[] key, DetectionSettings settings)
    {
        PackageValidator.ValidateSettings(settings);
        var json = PackageValidator.SerializeSettings(settings);
        foreach (var (name, value) in new[] { (ConfigKey, json), (MacKey, Convert.ToHexStringLower(Sign(key, json))) })
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "INSERT INTO meta (key, value) VALUES ($key, $value) ON CONFLICT(key) DO UPDATE SET value = excluded.value;";
            command.Parameters.AddWithValue("$key", name);
            command.Parameters.AddWithValue("$value", value);
            command.ExecuteNonQuery();
        }
    }

    private static byte[] Sign(byte[] key, string json) => HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{Version}|{json}"));

    private static async Task<string?> ReadAsync(SqliteConnection connection, string name, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM meta WHERE key = $key;";
        command.Parameters.AddWithValue("$key", name);
        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }
}
