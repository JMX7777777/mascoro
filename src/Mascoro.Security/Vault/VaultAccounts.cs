using System.Security.Cryptography;
using System.Text;
using Mascoro.Application.Common;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Vault;

/// <summary>
/// Konten-Vault (Phase 11, Entscheidung JMX: eigene Konten mit Schlüssel-Trennung).
/// <list type="bullet">
/// <item>Beim Einrichten entsteht ein zufälliger Master Key; aus ihm werden die Unterschlüssel abgeleitet, dann wird er
///       vergessen — er liegt nirgends gespeichert.</item>
/// <item>Jedes Konto speichert nur die Unterschlüssel seiner Rolle, verschlüsselt mit Argon2id(eigenes Passwort).
///       Name und Rolle sind mitauthentifiziert: Rolle umschreiben oder Pakete tauschen sperrt das Konto aus.</item>
/// <item>Nur Operatoren besitzen den Schlüssel für Originalwerte; einen neuen Operator kann der Admin darum nur mit einem
///       angemeldeten Operator als Zeugen anlegen (Vier-Augen).</item>
/// </list>
/// </summary>
public static class VaultAccounts
{
    /// <summary>Richtet einen neuen Vault mit dem ersten Admin und dem ersten Operator ein. Überschreibt nie eine Datei.</summary>
    /// <param name="packages">Phase 15e: eingeschaltete Branchenpakete (nur mitgelieferte Kennungen). Es wird immer eine signierte
    /// Konfiguration geschrieben — so fällt später auf, wenn jemand sie löscht.</param>
    public static void SetUp(string databasePath, NewAccount admin, NewAccount @operator, Argon2idParameters? parameters = null,
        IReadOnlyCollection<string>? packages = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(admin);
        ArgumentNullException.ThrowIfNull(@operator);
        AccountStore.Validate(admin);
        AccountStore.Validate(@operator);
        if (string.Equals(admin.UserName, @operator.UserName, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Admin und Operator brauchen verschiedene Namen.", nameof(@operator));
        if (File.Exists(databasePath))
            throw new VaultException("Vault kann nicht eingerichtet werden: Am Pfad existiert bereits eine Datei.");
        var detection = new Application.Packages.DetectionSettings((packages ?? []).Distinct(StringComparer.Ordinal).ToList(), [], []);

        var kdf = parameters ?? Argon2idParameters.Default;
        try
        {
            var connectionString = SqliteVaultRepository.BuildConnectionString(databasePath, SqliteOpenMode.ReadWriteCreate);
            using var keys = SqliteVaultRepository.DeriveKeysAndForget(RandomNumberGenerator.GetBytes(VaultKeyDerivation.KeyLength));
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                using var transaction = connection.BeginTransaction();
                SqliteVaultRepository.CreateSchema(connection, transaction);
                AccountStore.CreateTable(connection, transaction);
                AccountStore.Insert(connection, transaction, admin, UserRole.Admin, keys, kdf);
                AccountStore.Insert(connection, transaction, @operator, UserRole.Operator, keys, kdf);
                Packages.SqliteDetectionSettings.Write(connection, transaction, keys.Get(VaultCapability.ConfigSigning), detection);
                transaction.Commit();
            }

            using var log = new Audit.SqliteAuditLog(connectionString, keys.Get(VaultCapability.AuditSigning),
                keys.Get(VaultCapability.AuditEncryption), TimeProvider.System);
            log.AppendAsync(AuditEventType.ConfigurationChanged, admin.UserName, null, "Vault eingerichtet; Konten=2").GetAwaiter().GetResult();
        }
        catch
        {
            // Fail-Closed: keine halb eingerichtete Datei zurücklassen.
            SqliteConnection.ClearAllPools();
            File.Delete(databasePath);
            throw;
        }
    }

    /// <summary>Ab so vielen Fehlversuchen in Folge muss man warten (Entscheidung JMX, Phase 11).</summary>
    public const int FailuresBeforeWaiting = 5;

    /// <summary>Längste Wartezeit.</summary>
    public static TimeSpan MaximumWait { get; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Anmelden. Falsches Passwort und unbekannter Name ergeben dieselbe Meldung und (ungefähr) dieselbe Rechenzeit.
    /// Fehlversuche werden gezählt und bei der nächsten Anmeldung gemeldet und protokolliert. Ab dem
    /// <see cref="FailuresBeforeWaiting"/>. Fehlversuch in Folge wächst eine Wartezeit (30 s, 1 min, 2 min … höchstens 15 min);
    /// während der Wartezeit wird das Passwort gar nicht erst geprüft.
    /// </summary>
    /// <param name="clock">Nur für Tests: Uhr (Standard: Systemzeit).</param>
    public static Task<VaultAccess> SignInAsync(string databasePath, string userName, string password, TimeProvider? clock = null,
        CancellationToken cancellationToken = default) =>
        SignInCoreAsync(databasePath, userName, password, clock, logSignIn: true, cancellationToken);

    /// <summary>
    /// Wie <see cref="SignInAsync"/> (gleiche Prüfung, gleiche Wartezeit nach Fehlversuchen), aber ohne Eintrag „Anmeldung“ — für
    /// Bestätigungen mit Passwort (Sicherung) und für die Prüfung einer Sicherungsdatei (Phase 13).
    /// </summary>
    internal static Task<VaultAccess> AuthenticateAsync(string databasePath, string userName, string password, TimeProvider? clock,
        CancellationToken cancellationToken) =>
        SignInCoreAsync(databasePath, userName, password, clock, logSignIn: false, cancellationToken);

    private static async Task<VaultAccess> SignInCoreAsync(string databasePath, string userName, string password, TimeProvider? clock,
        bool logSignIn, CancellationToken cancellationToken)
    {
        try
        {
            return await SignInUncheckedAsync(databasePath, userName, password, clock, logSignIn, cancellationToken);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 1 or 11 or 26)   // SQLITE_ERROR (beschädigter Bauplan, Phase 15b), SQLITE_CORRUPT, SQLITE_NOTADB
        {
            // Phase 14: Plattenfehler oder Manipulation — verständlich melden statt die Oberfläche mit einer Datenbank-Ausnahme abstürzen lassen.
            throw new VaultException("Die Vault-Datei ist beschädigt. Bitte eine Sicherung einspielen (Anmeldebildschirm → „Aus Sicherung wiederherstellen“).", ex);
        }
    }

    private static async Task<VaultAccess> SignInUncheckedAsync(string databasePath, string userName, string password, TimeProvider? clock,
        bool logSignIn, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(userName);
        ArgumentNullException.ThrowIfNull(password);
        if (!File.Exists(databasePath))
            throw new VaultException("Vault-Datei existiert nicht.");

        var connectionString = SqliteVaultRepository.BuildConnectionString(databasePath, SqliteOpenMode.ReadWrite);
        VaultKeySet? keys;
        AccountStore.Row? row;
        int failedBefore;
        await using (var connection = new SqliteConnection(connectionString))
        {
            await connection.OpenAsync(cancellationToken);
            var now = (clock ?? TimeProvider.System).GetUtcNow();
            row = AccountStore.Read(connection, userName);
            if (row is not null && row.WaitUntil > now)
                throw new VaultException($"Zu viele Fehlversuche. Nächster Versuch in {Describe(row.WaitUntil - now)} möglich.");
            keys = row is null ? AccountStore.SpendEqualTime(connection, password) : AccountStore.Unwrap(row, password);
            if (keys is null)
            {
                if (row is not null)
                    AccountStore.CountFailure(connection, row.UserName, row.FailedAttempts + 1, WaitAfter(row.FailedAttempts + 1, now));
                throw new VaultException("Benutzername oder Passwort falsch.");
            }
            failedBefore = row!.FailedAttempts;
            AccountStore.ResetFailures(connection, row.UserName);
        }

        var access = new VaultAccess(connectionString, row.UserName, row.Role, keys, failedBefore);
        if (!logSignIn)
            return access;
        try
        {
            using var log = access.CreateAuditLog();
            if (failedBefore > 0)
                await log.AppendAsync(AuditEventType.LoginFailed, row.UserName, null, $"Fehlversuche={failedBefore}", cancellationToken);
            await log.AppendAsync(AuditEventType.LoginSuccess, row.UserName, null, $"Rolle={row.Role}", cancellationToken);
            return access;
        }
        catch
        {
            access.Dispose();
            throw;
        }
    }

    /// <summary>Bis wann nach dem n-ten Fehlversuch in Folge gewartet werden muss.</summary>
    private static DateTimeOffset WaitAfter(int failures, DateTimeOffset now)
    {
        if (failures < FailuresBeforeWaiting)
            return DateTimeOffset.MinValue;
        var seconds = 30.0 * Math.Pow(2, Math.Min(failures - FailuresBeforeWaiting, 10));
        return now + TimeSpan.FromSeconds(Math.Min(seconds, MaximumWait.TotalSeconds));
    }

    private static string Describe(TimeSpan wait)
    {
        var seconds = (int)Math.Ceiling(wait.TotalSeconds);
        if (seconds < 60)
            return seconds == 1 ? "1 Sekunde" : $"{seconds} Sekunden";
        var minutes = (int)Math.Ceiling(seconds / 60.0);
        return minutes == 1 ? "1 Minute" : $"{minutes} Minuten";
    }
}

/// <summary>
/// Eine angemeldete Sitzung: Name, Rolle und nur die Schlüssel dieser Rolle. Abmelden = <see cref="Dispose"/>
/// (Schlüssel werden überschrieben).
/// </summary>
public sealed class VaultAccess : IDisposable
{
    private readonly string _connectionString;
    private readonly VaultKeySet _keys;
    private readonly SqliteVaultRepository _vault;
    private bool _disposed;

    internal VaultAccess(string connectionString, string userName, UserRole role, VaultKeySet keys, int failedAttempts)
    {
        _connectionString = connectionString;
        UserName = userName;
        Role = role;
        _keys = keys;
        _vault = new SqliteVaultRepository(connectionString, keys.Copy());
        FailedAttemptsSinceLastSignIn = failedAttempts;
    }

    public string UserName { get; }
    public UserRole Role { get; }

    /// <summary>Fehlgeschlagene Anmeldeversuche für dieses Konto seit der letzten erfolgreichen Anmeldung.</summary>
    public int FailedAttemptsSinceLastSignIn { get; }

    public IReadOnlySet<VaultCapability> Capabilities => _keys.Capabilities;

    /// <summary>Token-Zuordnungen. Ohne Schlüssel „Originalwerte“ scheitert Lesen und Speichern.</summary>
    public SqliteVaultRepository Vault
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _vault;
        }
    }


    public Audit.SqliteAuditLog CreateAuditLog(TimeProvider? clock = null) => Vault.CreateAuditLog(clock, requireEntries: true);

    /// <param name="clock">Nur für Tests: Uhr (Standard: Systemzeit).</param>
    public History.SqliteHistory CreateHistory(TimeProvider? clock = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new History.SqliteHistory(_connectionString, _keys.Get(VaultCapability.History), clock);
    }

    /// <summary>Paket-Einstellungen (Phase 15e): „config-mac“ wird erst beim Zugriff verlangt.</summary>
    public Packages.SqliteDetectionSettings CreateDetectionSettings()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new Packages.SqliteDetectionSettings(_connectionString, () => _keys.Get(VaultCapability.ConfigSigning));
    }

    /// <summary>Gelernte Werte (Phase 15d): Schlüssel der Originalwerte wird erst beim Zugriff verlangt — Vergessen geht ohne.</summary>
    public Learning.SqliteLearnedTerms CreateLearnedTerms(TimeProvider? clock = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new Learning.SqliteLearnedTerms(_connectionString, () => _keys.Get(VaultCapability.Originals), clock);
    }

    // ── Kontenverwaltung (nur Admin) ────────────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<AccountInfo>> ListAccountsAsync(CancellationToken cancellationToken = default)
    {
        await RequireAdminAsync("Konten anzeigen", cancellationToken);
        await using var connection = await OpenAsync(cancellationToken);
        return AccountStore.List(connection);
    }

    /// <summary>
    /// Legt ein Konto an. Für einen <see cref="UserRole.Operator"/> muss ein angemeldeter Operator als
    /// <paramref name="witness"/> dabei sein — nur er besitzt den Schlüssel für Originalwerte.
    /// </summary>
    public async Task CreateAccountAsync(NewAccount account, UserRole role, VaultAccess? witness = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role), role, "Unbekannte Rolle.");
        await RequireAdminAsync("Konto anlegen", cancellationToken);
        AccountStore.Validate(account);
        if (role == UserRole.Operator && (witness is null || witness._disposed || witness.Role != UserRole.Operator
                                          || witness._connectionString != _connectionString))
        {
            await LogAsync(AuditEventType.AccessDenied, "Aktion=Operator anlegen ohne Operator-Zeugen", cancellationToken);
            throw new UnauthorizedAccessException("Ein neues Operator-Konto braucht einen angemeldeten Operator als Zeugen.");
        }

        using var available = witness is null ? _keys.Copy() : _keys.Union(witness._keys);
        await using (var connection = await OpenAsync(cancellationToken))
        {
            if (AccountStore.Read(connection, account.UserName) is not null)
                throw new InvalidOperationException("Ein Konto mit diesem Namen gibt es bereits.");
            using var transaction = connection.BeginTransaction();
            AccountStore.Insert(connection, transaction, account, role, available, ReadKdf(connection));
            transaction.Commit();
        }
        await LogAsync(AuditEventType.UserCreated, $"Rolle={role}", cancellationToken);
    }

    /// <summary>Löscht ein Konto (überschreibt sein Schlüsselpaket). Der letzte Admin und der letzte Operator bleiben.</summary>
    public async Task DeleteAccountAsync(string userName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        await RequireAdminAsync("Konto löschen", cancellationToken);
        UserRole role;
        await using (var connection = await OpenAsync(cancellationToken))
        {
            var row = AccountStore.Read(connection, userName) ?? throw new InvalidOperationException("Dieses Konto gibt es nicht.");
            if (row.Role != UserRole.Viewer && AccountStore.CountRole(connection, row.Role) <= 1)
                throw new InvalidOperationException(row.Role == UserRole.Operator
                    ? "Der letzte Operator kann nicht gelöscht werden — sonst wären alle Originalwerte verloren."
                    : "Der letzte Admin kann nicht gelöscht werden.");
            AccountStore.Delete(connection, row.UserName);
            role = row.Role;
        }
        await LogAsync(AuditEventType.UserDeleted, $"Rolle={role}", cancellationToken);
    }

    /// <summary>Eigenes Passwort ändern (aktuelles Passwort nötig).</summary>
    public async Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(currentPassword);
        AccountStore.Validate(new NewAccount(UserName, newPassword));
        await using (var connection = await OpenAsync(cancellationToken))
        {
            var row = AccountStore.Read(connection, UserName) ?? throw new VaultException("Konto existiert nicht mehr.");
            using var check = AccountStore.Unwrap(row, currentPassword) ?? throw new VaultException("Das aktuelle Passwort ist falsch.");
            using var transaction = connection.BeginTransaction();
            AccountStore.Delete(connection, row.UserName, transaction);
            AccountStore.Insert(connection, transaction, new NewAccount(row.UserName, newPassword), row.Role, check, ReadKdf(connection, row), row.Created);
            transaction.Commit();
        }
        await LogAsync(AuditEventType.PasswordChanged, "", cancellationToken);
    }

    // ── Notfallschlüssel (Phase 13) ─────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Erzeugt einen neuen Notfallschlüssel (ein älterer wird damit wertlos). Nur ein Admin mit einem angemeldeten Operator als
    /// Zeugen — nur der Operator besitzt die Schlüssel, die der Notfallschlüssel schützt. Beide werden protokolliert.
    /// </summary>
    public async Task<RecoveryKeyParts> CreateRecoveryKeyAsync(VaultAccess witness, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(witness);
        await RequireAdminAsync("Notfallschlüssel erstellen", cancellationToken);
        if (witness._disposed || witness.Role != UserRole.Operator || witness._connectionString != _connectionString)
        {
            await LogAsync(AuditEventType.AccessDenied, "Aktion=Notfallschlüssel ohne Operator-Zeugen", cancellationToken);
            throw new UnauthorizedAccessException("Den Notfallschlüssel kann ein Admin nur zusammen mit einem angemeldeten Operator erstellen.");
        }

        var (key, part1, part2) = RecoveryKey.Create();
        using var operatorKeys = witness._keys.ForRole(UserRole.Operator);
        var plain = operatorKeys.Serialize();
        try
        {
            await using var connection = await OpenAsync(cancellationToken);
            RecoveryKey.Store(connection, key, plain, DateTimeOffset.UtcNow);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plain);
        }
        await LogAsync(AuditEventType.RecoveryKeyCreated, "Teile=2; Rolle=Admin", cancellationToken);
        await witness.LogAsync(AuditEventType.RecoveryKeyCreated, "Teile=2; Rolle=Operator (Vier-Augen)", cancellationToken);
        return new RecoveryKeyParts(part1, part2);
    }

    /// <summary>Wann der aktuelle Notfallschlüssel erstellt wurde (<c>null</c> = keiner).</summary>
    public async Task<DateTimeOffset?> GetRecoveryKeyCreatedAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await using var connection = await OpenAsync(cancellationToken);
        return RecoveryKey.Created(connection);
    }

    /// <summary>
    /// Notfall: Ein Admin legt mit beiden Teilen des Notfallschlüssels ein neues Operator-Konto an — auch wenn kein Operator mehr
    /// sein Passwort weiß.
    /// </summary>
    /// <exception cref="ArgumentException">Ein Teil ist falsch abgetippt.</exception>
    /// <exception cref="VaultException">Kein oder nicht passender Notfallschlüssel.</exception>
    public async Task CreateOperatorWithRecoveryKeyAsync(NewAccount account, string part1, string part2, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        await RequireAdminAsync("Operator mit Notfallschlüssel anlegen", cancellationToken);
        AccountStore.Validate(account);
        var key = RecoveryKey.Combine(part1, part2);
        await using (var connection = await OpenAsync(cancellationToken))
        {
            byte[] plain;
            try
            {
                plain = RecoveryKey.Open(connection, key);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(key);
            }

            VaultKeySet recovered;
            try
            {
                recovered = VaultKeySet.Deserialize(plain);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plain);
            }
            using (recovered)
            {
                if (!recovered.Capabilities.SetEquals(VaultKeySet.CapabilitiesOf(UserRole.Operator)))
                    throw new VaultException("Der Notfallschlüssel ist beschädigt.");
                if (AccountStore.Read(connection, account.UserName) is not null)
                    throw new InvalidOperationException("Ein Konto mit diesem Namen gibt es bereits.");
                using var available = _keys.Union(recovered);
                using var transaction = connection.BeginTransaction();
                AccountStore.Insert(connection, transaction, account, UserRole.Operator, available, ReadKdf(connection));
                transaction.Commit();
            }
        }
        await LogAsync(AuditEventType.RecoveryKeyUsed, "Neues Konto=Operator", cancellationToken);
        await LogAsync(AuditEventType.UserCreated, "Rolle=Operator", cancellationToken);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _vault.Dispose();
        _keys.Dispose();
        _disposed = true;
    }

    // ── intern ───────────────────────────────────────────────────────────────────────────────────────────

    private async Task RequireAdminAsync(string action, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Role == UserRole.Admin)   // Admin-Konten ohne Kontenschlüssel lässt schon die Anmeldung nicht zu
            return;
        await LogAsync(AuditEventType.AccessDenied, $"Aktion={action}; Rolle={Role}", cancellationToken);
        throw new UnauthorizedAccessException("Nur ein Admin darf Konten verwalten.");
    }

    private async Task LogAsync(AuditEventType type, string details, CancellationToken cancellationToken)
    {
        using var log = CreateAuditLog();
        await log.AppendAsync(type, UserName, null, details, cancellationToken);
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

    /// <summary>Neue Konten bekommen dieselben Argon2id-Kosten wie die bestehenden.</summary>
    private static Argon2idParameters ReadKdf(SqliteConnection connection, AccountStore.Row? row = null) =>
        (row ?? AccountStore.AnyRow(connection))!.Kdf;
}

/// <summary>Tabelle <c>accounts</c>.</summary>
internal static class AccountStore
{
    internal sealed record Row(string UserName, UserRole Role, byte[] Salt, Argon2idParameters Kdf, byte[] WrappedKeys, DateTimeOffset Created,
        int FailedAttempts, DateTimeOffset WaitUntil);

    public static void Validate(NewAccount account)
    {
        var name = account.UserName;
        if (string.IsNullOrWhiteSpace(name) || name.Length > 64 || name.Trim() != name || name.Any(char.IsControl))
            throw new ArgumentException("Der Benutzername muss 1–64 Zeichen haben, ohne Leerzeichen am Rand.", nameof(account));
        if (account.Password is null || account.Password.Length < NewAccount.MinimumPasswordLength)
            throw new ArgumentException($"Das Passwort muss mindestens {NewAccount.MinimumPasswordLength} Zeichen haben.", nameof(account));
    }

    public static void CreateTable(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE accounts (
                user_name       TEXT    PRIMARY KEY COLLATE NOCASE,
                role            INTEGER NOT NULL,
                salt            BLOB    NOT NULL,
                iterations      INTEGER NOT NULL,
                memory_bytes    INTEGER NOT NULL,
                wrapped_keys    BLOB    NOT NULL,
                created         INTEGER NOT NULL,
                failed_attempts INTEGER NOT NULL DEFAULT 0,
                wait_until      INTEGER NOT NULL DEFAULT 0
            );
            """;
        command.ExecuteNonQuery();
    }

    public static void Insert(SqliteConnection connection, SqliteTransaction transaction, NewAccount account, UserRole role,
        VaultKeySet available, Argon2idParameters kdf, DateTimeOffset? created = null)
    {
        using var roleKeys = available.ForRole(role);
        var salt = VaultKeyDerivation.GenerateSalt();
        var wrappingKey = VaultKeyDerivation.DerivePasswordKey(account.Password, salt, kdf);
        var plain = roleKeys.Serialize();
        try
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO accounts (user_name, role, salt, iterations, memory_bytes, wrapped_keys, created)
                VALUES ($name, $role, $salt, $iterations, $memory, $wrapped, $created);
                """;
            command.Parameters.AddWithValue("$name", account.UserName);
            command.Parameters.AddWithValue("$role", (int)role);
            command.Parameters.AddWithValue("$salt", salt);
            command.Parameters.AddWithValue("$iterations", kdf.Iterations);
            command.Parameters.AddWithValue("$memory", kdf.MemoryBytes);
            command.Parameters.AddWithValue("$wrapped", VaultEncryption.Encrypt(plain, wrappingKey, Aad(account.UserName, role)));
            command.Parameters.AddWithValue("$created", (created ?? DateTimeOffset.UtcNow).UtcTicks);
            command.ExecuteNonQuery();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(wrappingKey);
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public static Row? Read(SqliteConnection connection, string userName) =>
        Query(connection, "WHERE user_name = $name", c => c.Parameters.AddWithValue("$name", userName)).FirstOrDefault();

    public static Row? AnyRow(SqliteConnection connection) => Query(connection, "", _ => { }).FirstOrDefault();

    public static IReadOnlyList<AccountInfo> List(SqliteConnection connection) =>
        Query(connection, "", _ => { }).Select(r => new AccountInfo(r.UserName, r.Role, r.Created)).ToList();

    public static int CountRole(SqliteConnection connection, UserRole role)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM accounts WHERE role = $role;";
        command.Parameters.AddWithValue("$role", (int)role);
        return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    public static void Delete(SqliteConnection connection, string userName, SqliteTransaction? transaction = null) =>
        Execute(connection, "DELETE FROM accounts WHERE user_name = $name;", userName, transaction);

    public static void CountFailure(SqliteConnection connection, string userName, int failures, DateTimeOffset waitUntil)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE accounts SET failed_attempts = $failures, wait_until = $until WHERE user_name = $name;";
        command.Parameters.AddWithValue("$failures", failures);
        command.Parameters.AddWithValue("$until", waitUntil.UtcTicks);
        command.Parameters.AddWithValue("$name", userName);
        command.ExecuteNonQuery();
    }

    public static void ResetFailures(SqliteConnection connection, string userName) =>
        Execute(connection, "UPDATE accounts SET failed_attempts = 0 WHERE user_name = $name;", userName);

    /// <summary>Entpackt die Schlüssel; <c>null</c> bei falschem Passwort oder manipulierter Zeile.</summary>
    public static VaultKeySet? Unwrap(Row row, string password)
    {
        var wrappingKey = VaultKeyDerivation.DerivePasswordKey(password, row.Salt, row.Kdf);
        try
        {
            var plain = VaultEncryption.Decrypt(row.WrappedKeys, wrappingKey, Aad(row.UserName, row.Role));
            try
            {
                var keys = VaultKeySet.Deserialize(plain);
                if (keys.Capabilities.SetEquals(VaultKeySet.CapabilitiesOf(row.Role)))
                    return keys;
                keys.Dispose();
                return null;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plain);
            }
        }
        catch (VaultException)
        {
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(wrappingKey);
        }
    }

    /// <summary>Unbekannter Name: trotzdem einmal Argon2id rechnen, damit die Antwortzeit nichts verrät.</summary>
    public static VaultKeySet? SpendEqualTime(SqliteConnection connection, string password)
    {
        var kdf = AnyRow(connection)?.Kdf ?? Argon2idParameters.Default;
        CryptographicOperations.ZeroMemory(VaultKeyDerivation.DerivePasswordKey(password, VaultKeyDerivation.GenerateSalt(), kdf));
        return null;
    }

    private static byte[] Aad(string userName, UserRole role) =>
        Encoding.UTF8.GetBytes($"mascoro-account-v1|{userName.ToLowerInvariant()}|{(int)role}");

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA2100", Justification = "Phase 14 geprüft: nur feste SQL-Bausteine aus dieser Klasse, Benutzereingaben ausschließlich als Parameter.")]
    private static IEnumerable<Row> Query(SqliteConnection connection, string where, Action<SqliteCommand> bind)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT user_name, role, salt, iterations, memory_bytes, wrapped_keys, created, failed_attempts, wait_until FROM accounts {where} ORDER BY created, user_name;";
        bind(command);
        List<Row> rows = [];
        try
        {
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                // Phase 14: Salz und Schlüsselpaket vorab prüfen — eine veränderte Datei ergibt „beschädigt“, nie eine fremde Ausnahme.
                if (reader.IsDBNull(2) || ((byte[])reader[2]).Length != VaultKeyDerivation.SaltLength || reader.IsDBNull(5) || ((byte[])reader[5]).Length == 0)
                    throw new ArgumentException("Konto beschädigt.");
                rows.Add(new Row(reader.GetString(0), (UserRole)reader.GetInt32(1), (byte[])reader[2],
                    new Argon2idParameters(reader.GetInt64(3), reader.GetInt32(4)), (byte[])reader[5],
                    new DateTimeOffset(reader.GetInt64(6), TimeSpan.Zero), reader.GetInt32(7), new DateTimeOffset(reader.GetInt64(8), TimeSpan.Zero)));
            }
        }
        catch (SqliteException ex)
        {
            throw new VaultException("Datei ist kein Mascoro-Vault mit Benutzerkonten.", ex);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidCastException or OverflowException or InvalidOperationException or FormatException)
        {
            // Werte, die so nie geschrieben werden: NULL, falscher Typ, zu groß, außerhalb der Argon2id-Grenzen (Phase 14).
            throw new VaultException("Ein Konto ist beschädigt oder wurde manipuliert.");
        }
        return rows;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA2100", Justification = "Phase 14 geprüft: nur feste SQL-Bausteine aus dieser Klasse, Benutzereingaben ausschließlich als Parameter.")]
    private static void Execute(SqliteConnection connection, string sql, string userName, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.AddWithValue("$name", userName);
        command.ExecuteNonQuery();
    }
}
