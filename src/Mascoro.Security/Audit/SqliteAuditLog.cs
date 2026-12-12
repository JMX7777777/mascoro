using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Mascoro.Application.Common;
using Mascoro.Application.Repositories;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Vault;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Audit;

/// <summary>
/// Audit-Log in der Vault-Datei (security-concept §3.3).
/// <list type="bullet">
/// <item>Nur anhängen: Datenbank-Trigger verbieten UPDATE/DELETE.</item>
/// <item>Jeder Eintrag: laufende Nummer, Zeit (UTC, nie rückwärts), Ereignis, Dokument-ID, Vorgänger-Hash —
///       signiert mit HMAC-SHA256 und HKDF(Master Key, "audit-mac"). Wer die Datei hat, aber nicht das Passwort,
///       kann Einträge nicht unbemerkt ändern, entfernen, einfügen oder vertauschen.</item>
/// <item>Benutzer und Details verschlüsselt (AES-256-GCM, HKDF(Master Key, "audit-enc")).</item>
/// </list>
/// Grenze: Das Abschneiden der <b>neuesten</b> Einträge erkennt die Kette allein nicht (Bericht Phase 10, R3).
/// </summary>
public sealed class SqliteAuditLog : IAuditRepository, IDisposable
{
    private const string Version = "mascoro-audit-v1";

    private readonly string _connectionString;
    private readonly byte[] _macKey;
    private readonly byte[] _encKey;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _appendGate = new(1, 1);
    private bool _disposed;
    private readonly bool _requireEntries;

    /// <param name="requireEntries">
    /// Konten-Vault (Phase 14): beginnt immer mit „Vault eingerichtet“ — ein leeres Log heißt dort, dass jemand alles gelöscht hat.
    /// </param>
    internal SqliteAuditLog(string connectionString, byte[] macKey, byte[] encKey, TimeProvider clock, bool requireEntries = false)
    {
        _requireEntries = requireEntries;
        _connectionString = connectionString;
        _macKey = macKey.ToArray();
        _encKey = encKey.ToArray();
        _clock = clock;
        EnsureSchema();
    }

    public async Task<AuditEntry> AppendAsync(AuditEventType eventType, string userId, Guid? documentId, string details,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("Ein Audit-Eintrag braucht einen Benutzer.", nameof(userId));
        if (!Enum.IsDefined(eventType))
            throw new ArgumentOutOfRangeException(nameof(eventType), eventType, "Unbekanntes Ereignis.");
        ArgumentNullException.ThrowIfNull(details);

        await _appendGate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            // BEGIN IMMEDIATE: auch ein zweiter Prozess kann nicht gleichzeitig an dieselbe Stelle der Kette schreiben.
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

            long previousSeq = 0;
            long previousTicks = 0;
            string? previousHash = null;
            await using (var last = connection.CreateCommand())
            {
                last.Transaction = transaction;
                last.CommandText = "SELECT seq, timestamp, hash FROM audit ORDER BY seq DESC LIMIT 1;";
                await using var reader = await last.ExecuteReaderAsync(cancellationToken);
                if (await reader.ReadAsync(cancellationToken))
                {
                    // Phase 14: Ist der letzte Eintrag unlesbar (Plattenfehler, Manipulation), wird nicht an Datenmüll weitergekettet.
                    try
                    {
                        previousSeq = reader.GetInt64(0);
                        previousTicks = reader.GetInt64(1);
                        previousHash = reader.GetString(2);
                    }
                    catch (Exception ex) when (ex is InvalidCastException or InvalidOperationException or FormatException)
                    {
                        throw new Core.Exceptions.VaultException("Das Audit-Log ist beschädigt. Bitte eine Sicherung einspielen.");
                    }
                }
            }

            var seq = previousSeq + 1;
            var timestamp = new DateTimeOffset(Math.Max(_clock.GetUtcNow().UtcTicks, previousTicks), TimeSpan.Zero);
            var id = Guid.CreateVersion7(timestamp);
            var hash = Sign(seq, id, timestamp, eventType, documentId, previousHash, userId, details);
            var payload = VaultEncryption.Encrypt(EncodePayload(userId, details), _encKey, PayloadAad(seq, id));

            await using (var insert = connection.CreateCommand())
            {
                insert.Transaction = transaction;
                insert.CommandText = """
                    INSERT INTO audit (seq, id, timestamp, event_type, document_id, payload, previous_hash, hash)
                    VALUES ($seq, $id, $ts, $type, $doc, $payload, $prev, $hash);
                    """;
                insert.Parameters.AddWithValue("$seq", seq);
                insert.Parameters.AddWithValue("$id", id.ToString("D"));
                insert.Parameters.AddWithValue("$ts", timestamp.UtcTicks);
                insert.Parameters.AddWithValue("$type", (int)eventType);
                insert.Parameters.AddWithValue("$doc", (object?)documentId?.ToString("D") ?? DBNull.Value);
                insert.Parameters.AddWithValue("$payload", payload);
                insert.Parameters.AddWithValue("$prev", (object?)previousHash ?? DBNull.Value);
                insert.Parameters.AddWithValue("$hash", hash);
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return new AuditEntry(id, timestamp, eventType, userId, documentId, details, previousHash, hash);
        }
        finally
        {
            _appendGate.Release();
        }
    }

    public Task<IReadOnlyList<AuditEntry>> GetEntriesForDocumentAsync(Guid documentId, CancellationToken cancellationToken = default) =>
        ReadAsync("WHERE document_id = $doc", c => c.Parameters.AddWithValue("$doc", documentId.ToString("D")), cancellationToken);

    public Task<IReadOnlyList<AuditEntry>> GetEntriesForPeriodAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default) =>
        ReadAsync("WHERE timestamp BETWEEN $from AND $to", c =>
        {
            c.Parameters.AddWithValue("$from", from.UtcTicks);
            c.Parameters.AddWithValue("$to", to.UtcTicks);
        }, cancellationToken);

    public async Task<bool> VerifyChainIntegrityAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT seq, id, timestamp, event_type, document_id, payload, previous_hash, hash FROM audit ORDER BY seq;";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        long previousTicks = 0;
        string? previousHash = null;
        while (await reader.ReadAsync(cancellationToken))
        {
            // Laufende Nummer steckt in der Signatur; Lücken/Vertauschungen fallen über den Vorgänger-Hash auf.
            if (!TryReadRow(reader, out var row) || row.Entry.PreviousHash != previousHash
                || row.Entry.Timestamp.UtcTicks < previousTicks)
                return false;

            var expected = Sign(row.Seq, row.Entry.Id, row.Entry.Timestamp, row.Entry.EventType, row.Entry.DocumentId,
                row.Entry.PreviousHash, row.Entry.UserId, row.Entry.Details);
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(row.Entry.Hash)))
                return false;

            previousTicks = row.Entry.Timestamp.UtcTicks;
            previousHash = row.Entry.Hash;
        }
        return previousHash is not null || !_requireEntries;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        CryptographicOperations.ZeroMemory(_macKey);
        CryptographicOperations.ZeroMemory(_encKey);
        _disposed = true;
    }

    // ── intern ───────────────────────────────────────────────────────────────

    private void EnsureSchema()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS audit (
                seq           INTEGER PRIMARY KEY,
                id            TEXT    NOT NULL,
                timestamp     INTEGER NOT NULL,
                event_type    INTEGER NOT NULL,
                document_id   TEXT,
                payload       BLOB    NOT NULL,
                previous_hash TEXT,
                hash          TEXT    NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_audit_document ON audit (document_id);
            CREATE INDEX IF NOT EXISTS ix_audit_time ON audit (timestamp);
            CREATE TRIGGER IF NOT EXISTS audit_no_update BEFORE UPDATE ON audit
                BEGIN SELECT RAISE(ABORT, 'Audit-Log ist unveraenderlich'); END;
            CREATE TRIGGER IF NOT EXISTS audit_no_delete BEFORE DELETE ON audit
                BEGIN SELECT RAISE(ABORT, 'Audit-Log ist unveraenderlich'); END;
            """;
        command.ExecuteNonQuery();
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA2100", Justification = "Phase 14 geprüft: nur feste SQL-Bausteine aus dieser Klasse, Benutzereingaben ausschließlich als Parameter.")]
    private async Task<IReadOnlyList<AuditEntry>> ReadAsync(string where, Action<SqliteCommand> bind, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT seq, id, timestamp, event_type, document_id, payload, previous_hash, hash FROM audit {where} ORDER BY seq;";
        bind(command);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var entries = new List<AuditEntry>();
        while (await reader.ReadAsync(cancellationToken))
        {
            if (!TryReadRow(reader, out var row))
                throw new VaultException("Ein Audit-Eintrag ist beschädigt oder wurde manipuliert.");
            entries.Add(row.Entry);
        }
        return entries;
    }

    private bool TryReadRow(SqliteDataReader reader, out (long Seq, AuditEntry Entry) row)
    {
        row = default;
        try
        {
            var seq = reader.GetInt64(0);
            var id = Guid.Parse(reader.GetString(1));
            var timestamp = new DateTimeOffset(reader.GetInt64(2), TimeSpan.Zero);
            var eventType = (AuditEventType)reader.GetInt32(3);
            Guid? documentId = reader.IsDBNull(4) ? null : Guid.Parse(reader.GetString(4));
            var plaintext = VaultEncryption.Decrypt((byte[])reader[5], _encKey, PayloadAad(seq, id));
            var (userId, details) = DecodePayload(plaintext);
            var previousHash = reader.IsDBNull(6) ? null : reader.GetString(6);
            row = (seq, new AuditEntry(id, timestamp, eventType, userId, documentId, details, previousHash, reader.GetString(7)));
            return true;
        }
        catch (Exception ex) when (ex is VaultException or FormatException or ArgumentException or InvalidCastException)
        {
            return false;
        }
    }

    /// <summary>Eindeutige Kodierung aller Felder (Längenpräfix vor freien Texten), dann HMAC-SHA256.</summary>
    private string Sign(long seq, Guid id, DateTimeOffset timestamp, AuditEventType eventType, Guid? documentId,
        string? previousHash, string userId, string details)
    {
        var canonical = string.Create(CultureInfo.InvariantCulture,
            $"{Version}|{seq}|{id:D}|{timestamp.UtcTicks}|{(int)eventType}|{documentId?.ToString("D") ?? "-"}|{previousHash ?? "-"}|{userId.Length}:{userId}|{details.Length}:{details}");
        return Convert.ToHexStringLower(HMACSHA256.HashData(_macKey, Encoding.UTF8.GetBytes(canonical)));
    }

    private static byte[] PayloadAad(long seq, Guid id) => Encoding.UTF8.GetBytes($"{Version}|{seq}|{id:D}");

    private static byte[] EncodePayload(string userId, string details) =>
        Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{userId.Length}:{userId}{details}"));

    private static (string UserId, string Details) DecodePayload(byte[] plaintext)
    {
        var text = Encoding.UTF8.GetString(plaintext);
        var colon = text.IndexOf(':', StringComparison.Ordinal);
        var length = int.Parse(text.AsSpan(0, colon), NumberStyles.None, CultureInfo.InvariantCulture);
        return (text.Substring(colon + 1, length), text[(colon + 1 + length)..]);
    }
}
