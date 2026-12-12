using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Mascoro.Application.Common;
using Mascoro.Application.Repositories;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Vault;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.History;

/// <summary>
/// Verlauf in der Vault-Datei (Tabelle <c>history</c>). Alles außer Dokument-ID und Zeit ist mit HKDF("history-enc")
/// verschlüsselt; Dokument-ID und Zeit sind mitauthentifiziert, vertauschte Einträge fallen auf.
/// </summary>
public sealed partial class SqliteHistory : IHistoryRepository
{
    private const string Version = "mascoro-history-v1";
    private const int PreviewLength = 120;
    private const string RetentionKey = "history_retention_days";
    private readonly string _connectionString;
    private readonly byte[] _key;
    private readonly TimeProvider _clock;

    internal SqliteHistory(string connectionString, byte[] key, TimeProvider? clock = null)
    {
        _connectionString = connectionString;
        _key = key;   // gehört der Sitzung; wird mit ihr überschrieben
        _clock = clock ?? TimeProvider.System;
        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS history (
                document_id TEXT    PRIMARY KEY,
                released    INTEGER NOT NULL,
                payload     BLOB    NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_history_released ON history (released);
            """;
        command.ExecuteNonQuery();
    }

    public async Task AddAsync(Guid documentId, string userName, ProcessingMode mode, int placeholderCount, double risk, string anonymizedText,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ArgumentNullException.ThrowIfNull(anonymizedText);
        var released = _clock.GetUtcNow();
        var payload = JsonSerializer.SerializeToUtf8Bytes(new Payload(userName, (int)mode, placeholderCount, risk, anonymizedText), PayloadJson.Default.Payload);

        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO history (document_id, released, payload) VALUES ($id, $released, $payload);";
        command.Parameters.AddWithValue("$id", documentId.ToString("D"));
        command.Parameters.AddWithValue("$released", released.UtcTicks);
        command.Parameters.AddWithValue("$payload", VaultEncryption.Encrypt(payload, _key, Aad(documentId, released.UtcTicks)));
        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            throw new InvalidOperationException("Dieses Dokument steht bereits im Verlauf.");
        }
    }

    public async Task<IReadOnlyList<HistoryEntry>> ListAsync(CancellationToken cancellationToken = default)
    {
        var entries = new List<HistoryEntry>();
        foreach (var (id, released, payload) in await ReadAsync("ORDER BY released DESC, document_id DESC", _ => { }, cancellationToken))
        {
            entries.Add(new HistoryEntry(id, new DateTimeOffset(released, TimeSpan.Zero), payload.UserName, (ProcessingMode)payload.Mode,
                payload.PlaceholderCount, payload.Risk, Preview(payload.Text)));
        }
        return entries;
    }

    public async Task<string> GetTextAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        var rows = await ReadAsync("WHERE document_id = $id", c => c.Parameters.AddWithValue("$id", documentId.ToString("D")), cancellationToken);
        return rows.Count == 1 ? rows[0].Payload.Text : throw new InvalidOperationException("Dieses Dokument steht nicht im Verlauf.");
    }

    public async Task RemoveAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM history WHERE document_id = $id;";
        command.Parameters.AddWithValue("$id", documentId.ToString("D"));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int> GetRetentionDaysAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM meta WHERE key = $key;";
        command.Parameters.AddWithValue("$key", RetentionKey);
        // Ein verstellter oder kaputter Wert darf weder alles löschen noch ewig aufbewahren: dann gilt der Standard.
        return await command.ExecuteScalarAsync(cancellationToken) is byte[] { Length: 4 } raw
               && BitConverter.ToInt32(raw) is var days && HistoryRetention.IsValid(days)
            ? days
            : HistoryRetention.DefaultDays;
    }

    public async Task SetRetentionDaysAsync(int days, CancellationToken cancellationToken = default)
    {
        if (!HistoryRetention.IsValid(days))
            throw new ArgumentOutOfRangeException(nameof(days), days,
                $"Die Frist muss zwischen {HistoryRetention.MinimumDays} und {HistoryRetention.MaximumDays} Tagen liegen.");
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO meta (key, value) VALUES ($key, $value) ON CONFLICT(key) DO UPDATE SET value = excluded.value;";
        command.Parameters.AddWithValue("$key", RetentionKey);
        command.Parameters.AddWithValue("$value", BitConverter.GetBytes(days));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int> RemoveReleasedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM history WHERE released < $cutoff;";
        command.Parameters.AddWithValue("$cutoff", cutoff.UtcTicks);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    // ── intern ───────────────────────────────────────────────────────────────────────────────────────────

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA2100", Justification = "Phase 14 geprüft: nur feste SQL-Bausteine aus dieser Klasse, Benutzereingaben ausschließlich als Parameter.")]
    private async Task<List<(Guid Id, long Released, Payload Payload)>> ReadAsync(string clause, Action<SqliteCommand> bind, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT document_id, released, payload FROM history {clause};";
        bind(command);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<(Guid, long, Payload)>();
        while (await reader.ReadAsync(cancellationToken))
        {
            try
            {
                var id = Guid.Parse(reader.GetString(0));
                var released = reader.GetInt64(1);
                var plain = VaultEncryption.Decrypt((byte[])reader[2], _key, Aad(id, released));
                rows.Add((id, released, JsonSerializer.Deserialize(plain, PayloadJson.Default.Payload)
                                        ?? throw new VaultException("Verlaufseintrag ist beschädigt.")));
            }
            catch (Exception ex) when (ex is FormatException or JsonException)
            {
                throw new VaultException("Verlaufseintrag ist beschädigt oder wurde manipuliert.");
            }
        }
        return rows;
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA secure_delete = ON;";
        await pragma.ExecuteNonQueryAsync(cancellationToken);
        return connection;
    }

    private static byte[] Aad(Guid documentId, long released) =>
        Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{Version}|{documentId:D}|{released}"));

    private static string Preview(string text)
    {
        var compact = Whitespace().Replace(text, " ").Trim();
        return compact.Length <= PreviewLength ? compact : compact[..PreviewLength] + "…";
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    internal sealed record Payload(string UserName, int Mode, int PlaceholderCount, double Risk, string Text);

    [JsonSerializable(typeof(Payload))]
    internal sealed partial class PayloadJson : JsonSerializerContext;
}
