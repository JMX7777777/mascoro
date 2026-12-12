using System.Security.Cryptography;
using System.Text;
using Mascoro.Application.Repositories;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Vault;

/// <summary>
/// Token-Vault in einer lokalen SQLite-Datei.
/// <list type="bullet">
/// <item>Originalwerte liegen nur AES-256-GCM-verschlüsselt auf der Platte (eigener Nonce pro Eintrag).</item>
/// <item>Token, Dokument-ID und Entitätstyp sind als AAD mit-authentifiziert: Vertauschen oder Umetikettieren fällt auf.</item>
/// <item>Schlüssel: zufälliger Master Key, passwortgeschützt verwaltet von <see cref="VaultKeyManager"/>;
///       Einträge nutzen HKDF(Master Key, "vault-enc").</item>
/// <item>Der Schlüssel lebt nur im Speicher dieses Objekts und wird bei <see cref="Dispose"/> überschrieben.</item>
/// </list>
/// </summary>
public sealed class SqliteVaultRepository : IVaultRepository, IDisposable
{
    private const int SchemaVersion = 1;

    private readonly string _connectionString;
    private readonly VaultKeySet _keys;
    private bool _disposed;

    /// <param name="keys">Schlüssel der Sitzung — gehen in den Besitz dieses Objekts über.</param>
    internal SqliteVaultRepository(string connectionString, VaultKeySet keys)
    {
        _connectionString = connectionString;
        _keys = keys;
    }

    /// <summary>Welche Schlüssel diese Sitzung besitzt (Rollentrennung, Phase 11).</summary>
    public IReadOnlySet<VaultCapability> Capabilities => _keys.Capabilities;

    /// <summary>
    /// Audit-Log in derselben Datei (Tabelle <c>audit</c>): signiert mit HKDF(Master Key, "audit-mac"), Benutzer und Details
    /// verschlüsselt mit HKDF(Master Key, "audit-enc"). Der Aufrufer muss es freigeben.
    /// </summary>
    /// <param name="clock">Nur für Tests: Uhr (Standard: Systemzeit).</param>
    /// <param name="requireEntries">Konten-Vault: ein leeres Log gilt als manipuliert (Phase 14).</param>
    public Audit.SqliteAuditLog CreateAuditLog(TimeProvider? clock = null, bool requireEntries = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new Audit.SqliteAuditLog(_connectionString, _keys.Get(VaultCapability.AuditSigning), _keys.Get(VaultCapability.AuditEncryption),
            clock ?? TimeProvider.System, requireEntries);
    }

    /// <summary>
    /// Legt einen Vault mit <b>einem</b> Master-Passwort an (alle Schlüssel, keine Rollen) — nur noch für Tests und
    /// Werkzeuge. Die App richtet Vaults mit Konten ein: <see cref="VaultAccounts.SetUp"/>.
    /// Eine vorhandene Datei wird nie überschrieben.
    /// </summary>
    /// <param name="databasePath">Pfad der neuen Vault-Datei.</param>
    /// <param name="password">Benutzerpasswort.</param>
    /// <param name="parameters">Argon2id-Kosten (Standard: <see cref="Argon2idParameters.Default"/>).</param>
    /// <exception cref="VaultException">Am Pfad existiert bereits eine Datei.</exception>
    internal static SqliteVaultRepository Create(string databasePath, string password, Argon2idParameters? parameters = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        if (string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Passwort darf nicht leer sein.", nameof(password));
        if (File.Exists(databasePath))
            throw new VaultException("Vault kann nicht angelegt werden: Am Pfad existiert bereits eine Datei.");

        var connectionString = BuildConnectionString(databasePath, SqliteOpenMode.ReadWriteCreate);
        try
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var keys = CreateVault(connection, password, parameters ?? Argon2idParameters.Default);
            return new SqliteVaultRepository(BuildConnectionString(databasePath, SqliteOpenMode.ReadWrite), keys);
        }
        catch
        {
            // Fail-Closed: Keine halb angelegte Datei zurücklassen, die später als "beschädigter Vault" auftaucht.
            File.Delete(databasePath);
            throw;
        }
    }

    /// <summary>Öffnet einen Vault mit Master-Passwort (nur Tests/Werkzeuge; Konten-Vaults haben keins). Legt nie eine Datei an.</summary>
    /// <param name="databasePath">Pfad zur Vault-Datei.</param>
    /// <param name="password">Benutzerpasswort.</param>
    /// <exception cref="VaultException">Datei fehlt, falsches Passwort oder Datei ist kein gültiger Vault.</exception>
    internal static SqliteVaultRepository Open(string databasePath, string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        if (string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Passwort darf nicht leer sein.", nameof(password));
        if (!File.Exists(databasePath))
            throw new VaultException("Vault-Datei existiert nicht.");

        var connectionString = BuildConnectionString(databasePath, SqliteOpenMode.ReadWrite);
        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        return new SqliteVaultRepository(connectionString, UnlockVault(connection, password));
    }

    internal static string BuildConnectionString(string databasePath, SqliteOpenMode mode) =>
        new SqliteConnectionStringBuilder { DataSource = databasePath, Mode = mode, Pooling = false }.ToString();

    public Task StoreTokenAsync(Token token, string originalValue, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(token);
        ArgumentNullException.ThrowIfNull(originalValue);
        return StoreTokensAsync([(token, originalValue)], cancellationToken);
    }

    /// <summary>
    /// Speichert mehrere Zuordnungen in einer Transaktion: alles oder nichts (auch bei Absturz mitten im Vorgang).
    /// </summary>
    public async Task StoreTokensAsync(IReadOnlyList<(Token Token, string OriginalValue)> entries, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count == 0)
            return;

        var registration = DocumentCode(entries);
        var rows = new List<(Token Token, byte[] Encrypted)>(entries.Count);
        foreach (var (token, originalValue) in entries)
        {
            ArgumentNullException.ThrowIfNull(token);
            ArgumentNullException.ThrowIfNull(originalValue);
            var plaintext = Encoding.UTF8.GetBytes(originalValue);
            try
            {
                rows.Add((token, VaultEncryption.Encrypt(plaintext, _keys.Get(VaultCapability.Originals), BuildAad(token.Value, token.DocumentId, token.EntityType))));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plaintext);
            }
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO tokens (token_value, document_id, entity_type, encrypted_value)
            VALUES ($token, $document, $type, $value);
            """;
        var tokenParameter = command.Parameters.Add("$token", SqliteType.Text);
        var documentParameter = command.Parameters.Add("$document", SqliteType.Text);
        var typeParameter = command.Parameters.Add("$type", SqliteType.Integer);
        var valueParameter = command.Parameters.Add("$value", SqliteType.Blob);

        try
        {
            foreach (var (token, encrypted) in rows)
            {
                tokenParameter.Value = token.Value;
                documentParameter.Value = token.DocumentId.ToString("D");
                typeParameter.Value = (int)token.EntityType;
                valueParameter.Value = encrypted;
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            if (registration is var (code, documentId))
                await RegisterCodeAsync(connection, transaction, code, documentId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19) // SQLITE_CONSTRAINT
        {
            throw new VaultException("Token existiert bereits im Vault; vorhandene Zuordnung wird nicht überschrieben.");
        }
    }

    public async Task<(Token Token, string OriginalValue)?> RetrieveTokenAsync(string tokenValue, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(tokenValue);
        _keys.Get(VaultCapability.Originals);   // ohne Schlüssel gar nicht erst nachsehen, ob es den Platzhalter gibt

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT token_value, document_id, entity_type, encrypted_value
            FROM tokens WHERE token_value = $token;
            """;
        command.Parameters.AddWithValue("$token", tokenValue);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return DecryptRow(reader);
    }

    public async Task DeleteTokenAsync(string tokenValue, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(tokenValue);

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM tokens WHERE token_value = $token;";
        command.Parameters.AddWithValue("$token", tokenValue);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<bool> VerifyIntegrityAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _keys.Get(VaultCapability.Originals);

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT token_value, document_id, entity_type, encrypted_value FROM tokens;";

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            try
            {
                DecryptRow(reader);
            }
            catch (TokenVerificationException)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Code und Dokument der Platzhalter eines Speicheraufrufs. Nur Platzhalter im Format A werden angenommen (alles andere wäre nie
    /// zurückwandelbar), und alle müssen denselben Code und dasselbe Dokument haben — sonst wäre Code → Dokument nicht eindeutig.
    /// </summary>
    private static (string Code, Guid DocumentId)? DocumentCode(IReadOnlyList<(Token Token, string OriginalValue)> entries)
    {
        (string Code, Guid DocumentId)? result = null;
        foreach (var (token, _) in entries)
        {
            ArgumentNullException.ThrowIfNull(token);
            if (!PlaceholderFormat.TryParse(token.Value, out _, out _, out var code))
                throw new VaultException("Ungültiges Platzhalter-Format — nichts gespeichert.");
            if (result is { } r && (r.Code != code || r.DocumentId != token.DocumentId))
                throw new VaultException("Platzhalter eines Speichervorgangs gehören zu verschiedenen Dokumenten oder Codes.");
            result = (code, token.DocumentId);
        }
        return result;
    }

    private static async Task RegisterCodeAsync(SqliteConnection connection, SqliteTransaction transaction, string code, Guid documentId, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO documents (code, document_id) VALUES ($code, $document) ON CONFLICT (code) DO NOTHING;
            SELECT document_id FROM documents WHERE code = $code;
            """;
        command.Parameters.AddWithValue("$code", code);
        command.Parameters.AddWithValue("$document", documentId.ToString("D"));
        if (await command.ExecuteScalarAsync(cancellationToken) is not string owner || owner != documentId.ToString("D"))
            throw new VaultException("Der Platzhalter-Code ist bereits einem anderen Dokument zugeordnet.");
    }

    public async Task<bool> IsDocumentCodeTakenAsync(string code, CancellationToken cancellationToken = default) =>
        await FindDocumentByCodeAsync(code, cancellationToken) is not null;

    public async Task<Guid?> FindDocumentByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(code);
        _keys.Get(VaultCapability.Originals);   // wie beim Lesen: ohne Schlüssel nicht einmal nachsehen

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT document_id FROM documents WHERE code = $code;";
        command.Parameters.AddWithValue("$code", code);
        return await command.ExecuteScalarAsync(cancellationToken) is string id ? Guid.ParseExact(id, "D") : null;
    }

    public async Task<string?> FindDocumentCodeAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _keys.Get(VaultCapability.Originals);

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT code FROM documents WHERE document_id = $document LIMIT 1;";
        command.Parameters.AddWithValue("$document", documentId.ToString("D"));
        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    public async Task DeleteDocumentAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _keys.Get(VaultCapability.Originals);

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            DELETE FROM tokens WHERE document_id = $document;
            DELETE FROM documents WHERE document_id = $document;
            """;
        command.Parameters.AddWithValue("$document", documentId.ToString("D"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<long> GetTokenCountAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM tokens;";
        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _keys.Dispose();
        _disposed = true;
    }

    // ── intern ───────────────────────────────────────────────────────────────

    private async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        // DSGVO Art. 17: Gelöschte Inhalte überschreiben statt nur als frei markieren.
        await using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA secure_delete = ON;";
        await pragma.ExecuteNonQueryAsync(cancellationToken);

        return connection;
    }

    private (Token Token, string OriginalValue) DecryptRow(SqliteDataReader reader)
    {
        var tokenValue = reader.GetString(0);
        var documentIdText = reader.GetString(1);
        var entityType = (EntityType)reader.GetInt32(2);
        var encrypted = (byte[])reader[3];

        if (!Guid.TryParse(documentIdText, out var documentId))
            throw new TokenVerificationException("Vault-Eintrag ist beschädigt (Dokument-ID ungültig).");

        byte[] plaintext;
        try
        {
            plaintext = VaultEncryption.Decrypt(encrypted, _keys.Get(VaultCapability.Originals), BuildAad(tokenValue, documentId, entityType));
        }
        catch (VaultException ex)
        {
            throw new TokenVerificationException("Vault-Eintrag konnte nicht verifiziert werden (Manipulation erkannt).", ex);
        }

        try
        {
            return (new Token(tokenValue, documentId, entityType), Encoding.UTF8.GetString(plaintext));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    /// <summary>
    /// Eindeutige Kodierung des Eintragskontexts (längenpräfixiert, damit keine zwei Kontexte gleich kodiert werden).
    /// </summary>
    private static byte[] BuildAad(string tokenValue, Guid documentId, EntityType entityType) =>
        Encoding.UTF8.GetBytes($"mascoro-vault-v{SchemaVersion}|{tokenValue.Length}:{tokenValue}|{documentId:D}|{(int)entityType}");

    private static VaultKeySet CreateVault(SqliteConnection connection, string password, Argon2idParameters parameters)
    {
        using var transaction = connection.BeginTransaction();
        CreateSchema(connection, transaction);
        var masterKey = VaultKeyManager.InitializeMasterKey(connection, transaction, password, parameters);
        transaction.Commit();

        return DeriveKeysAndForget(masterKey);
    }

    /// <summary>Tabellen des Vaults (gemeinsam für Master-Passwort- und Konten-Vaults).</summary>
    internal static void CreateSchema(SqliteConnection connection, SqliteTransaction transaction)
    {
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                CREATE TABLE meta (
                    key   TEXT PRIMARY KEY,
                    value BLOB NOT NULL
                ) WITHOUT ROWID;
                CREATE TABLE tokens (
                    token_value     TEXT PRIMARY KEY,
                    document_id     TEXT NOT NULL,
                    entity_type     INTEGER NOT NULL,
                    encrypted_value BLOB NOT NULL
                );
                CREATE INDEX ix_tokens_document ON tokens (document_id);
                CREATE TABLE documents (
                    code        TEXT PRIMARY KEY,
                    document_id TEXT NOT NULL
                ) WITHOUT ROWID;
                CREATE INDEX ix_documents_document ON documents (document_id);
                """;
            command.ExecuteNonQuery();
        }

        VaultMeta.Write(connection, transaction, "schema_version", BitConverter.GetBytes(SchemaVersion), upsert: false);
    }

    private static VaultKeySet UnlockVault(SqliteConnection connection, string password) =>
        DeriveKeysAndForget(VaultKeyManager.UnlockMasterKey(connection, password));

    /// <summary>Leitet alle Unterschlüssel ab und überschreibt den Master Key sofort.</summary>
    internal static VaultKeySet DeriveKeysAndForget(byte[] masterKey)
    {
        try
        {
            return VaultKeySet.FromMasterKey(masterKey);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(masterKey);
        }
    }
}
