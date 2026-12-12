using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mascoro.Application.Repositories;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Vault;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Learning;

/// <summary>
/// Gelernte Werte (Phase 15d) in der Vault-Datei, Tabelle <c>learned_terms</c>. Wert und Typ sind mit dem Schlüssel der
/// Originalwerte („vault-enc“) verschlüsselt — nur Operatoren können sie lesen oder schreiben. Kennung und „gelernt am“ sind
/// mitauthentifiziert (vertauschte Zeilen fallen auf). „Zuletzt gesehen“ liegt offen (nur ein Datum), damit das Vergessen nach
/// 365 Tagen bei jeder Anmeldung läuft, auch ohne Schlüssel.
/// </summary>
public sealed partial class SqliteLearnedTerms : ILearnedTermsRepository
{
    private const string Version = "mascoro-learned-v1";
    private readonly string _connectionString;
    private readonly Func<byte[]> _key;
    private readonly TimeProvider _clock;

    /// <param name="key">Liefert den Schlüssel der Originalwerte; wirft <see cref="UnauthorizedAccessException"/>, wenn die Rolle ihn nicht hat.</param>
    internal SqliteLearnedTerms(string connectionString, Func<byte[]> key, TimeProvider? clock = null)
    {
        _connectionString = connectionString;
        _key = key;
        _clock = clock ?? TimeProvider.System;
        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS learned_terms (
                id        TEXT    PRIMARY KEY,
                learned   INTEGER NOT NULL,
                last_seen INTEGER NOT NULL,
                payload   BLOB    NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_learned_terms_last_seen ON learned_terms (last_seen);
            """;
        command.ExecuteNonQuery();
    }

    public async Task<IReadOnlyList<LearnedTerm>> ListAsync(CancellationToken cancellationToken = default)
    {
        var key = _key();
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, learned, last_seen, payload FROM learned_terms ORDER BY learned DESC, id DESC;";
        var terms = new List<LearnedTerm>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var id = Guid.Parse(reader.GetString(0), CultureInfo.InvariantCulture);
            var learned = reader.GetInt64(1);
            var plaintext = VaultEncryption.Decrypt((byte[])reader[3], key, Aad(id, learned));
            LearnedTermPayload payload;
            try
            {
                payload = JsonSerializer.Deserialize(plaintext, LearnedTermJson.Default.LearnedTermPayload)
                    ?? throw new VaultException("Gelernter Begriff ist beschädigt.");
            }
            catch (JsonException)
            {
                throw new VaultException("Gelernter Begriff ist beschädigt oder wurde manipuliert.");
            }
            finally
            {
                Array.Clear(plaintext);
            }
            terms.Add(new LearnedTerm(id, payload.Value, (EntityType)payload.Type,
                new DateTimeOffset(learned, TimeSpan.Zero), new DateTimeOffset(reader.GetInt64(2), TimeSpan.Zero)));
        }
        return terms;
    }

    public async Task<int> AddAsync(IReadOnlyCollection<string> values, EntityType type, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        var key = _key();
        var existing = await ListAsync(cancellationToken);
        var known = new HashSet<string>(existing.Select(t => t.Value), StringComparer.OrdinalIgnoreCase);
        var fresh = values.Select(v => v?.Trim() ?? "")
            .Where(v => v.Length is >= ILearnedTermsRepository.MinimumLength and <= ILearnedTermsRepository.MaximumLength && known.Add(v))
            .Take(Math.Max(0, ILearnedTermsRepository.MaximumCount - existing.Count))
            .ToList();
        if (fresh.Count == 0)
            return 0;

        var now = _clock.GetUtcNow().UtcTicks;
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        foreach (var value in fresh)
        {
            var id = Guid.CreateVersion7();
            var payload = JsonSerializer.SerializeToUtf8Bytes(new LearnedTermPayload(value, (int)type), LearnedTermJson.Default.LearnedTermPayload);
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "INSERT INTO learned_terms (id, learned, last_seen, payload) VALUES ($id, $learned, $learned, $payload);";
            command.Parameters.AddWithValue("$id", id.ToString("D"));
            command.Parameters.AddWithValue("$learned", now);
            command.Parameters.AddWithValue("$payload", VaultEncryption.Encrypt(payload, key, Aad(id, now)));
            Array.Clear(payload);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return fresh.Count;
    }

    public async Task TouchAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0)
            return;
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        foreach (var id in ids.Distinct())
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "UPDATE learned_terms SET last_seen = $now WHERE id = $id;";
            command.Parameters.AddWithValue("$now", _clock.GetUtcNow().UtcTicks);
            command.Parameters.AddWithValue("$id", id.ToString("D"));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _key();   // Löschen einzelner Werte nur, wer sie auch sehen darf
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM learned_terms WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<int> RemoveUnseenBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM learned_terms WHERE last_seen < $cutoff;";
        command.Parameters.AddWithValue("$cutoff", cutoff.UtcTicks);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA secure_delete = ON;";   // DSGVO Art. 17: Gelöschtes wird überschrieben
        await pragma.ExecuteNonQueryAsync(cancellationToken);
        return connection;
    }

    private static byte[] Aad(Guid id, long learned) =>
        Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{Version}|{id:D}|{learned}"));

    internal sealed record LearnedTermPayload(string Value, int Type);

    [JsonSerializable(typeof(LearnedTermPayload))]
    internal sealed partial class LearnedTermJson : JsonSerializerContext;
}
