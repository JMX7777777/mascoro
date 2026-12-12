using Mascoro.Application.Common;
using Mascoro.Application.Repositories;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using Mascoro.Security.Vault;

namespace Mascoro.Security.Sessions;

/// <summary>Wo der Vault liegt. Standard: App-Datenordner des Benutzers (alle Systeme).</summary>
public sealed record VaultLocation(string Path)
{
    public static VaultLocation Default() => new(System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "Mascoro", "vault", "vault.db"));
}

/// <summary>
/// Einrichten + Anmelden über den Konten-Vault (Phase 11). Nach jeder Anmeldung löscht er abgelaufene Verlaufseinträge
/// (Aufbewahrungsfrist, Phase 13) und vergisst gelernte Begriffe ohne Treffer seit 365 Tagen (Phase 15d) — so greifen die
/// Fristen, ohne dass ein Dienst im Hintergrund laufen muss.
/// </summary>
/// <param name="clock">Nur für Tests: Uhr (Standard: Systemzeit).</param>
public sealed class VaultAuthenticationService(VaultLocation location, Argon2idParameters? kdf = null, TimeProvider? clock = null) : IAuthenticationService
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public bool IsSetUp => File.Exists(location.Path);

    public Task SetUpAsync(NewAccount admin, NewAccount @operator, IReadOnlyCollection<string>? packages = null, CancellationToken cancellationToken = default)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(location.Path))!;
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(folder);
        else
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        VaultAccounts.SetUp(location.Path, admin, @operator, kdf, packages);
        return Task.CompletedTask;
    }

    public async Task<IUserSession> SignInAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        var access = await VaultAccounts.SignInAsync(location.Path, userName, password, _clock, cancellationToken);
        UserSession? session = null;
        try
        {
            session = new UserSession(access, _clock);
            await new Application.History.HistoryRetentionUseCase(_clock).PurgeExpiredAsync(session, cancellationToken);
            await new Application.Learning.LearnedTermsUseCase(_clock).ForgetUnseenAsync(session, cancellationToken);
            return session;
        }
        catch (Exception ex)
        {
            if (session is not null)
                session.Dispose();
            else
                access.Dispose();
            // Phase 14: beschädigte Datei (Verlauf, Audit-Log) verständlich melden statt mit einer Datenbank-Ausnahme abzustürzen.
            if (ex is Microsoft.Data.Sqlite.SqliteException { SqliteErrorCode: 1 or 11 or 26 })   // 1 = beschädigter Bauplan (Phase 15b gefunden)
                throw new Core.Exceptions.VaultException("Die Vault-Datei ist beschädigt. Bitte eine Sicherung einspielen (Anmeldebildschirm → „Aus Sicherung wiederherstellen“).", ex);
            throw;
        }
    }
}

/// <summary>Sitzung über einer <see cref="VaultAccess"/>: Dienste nur mit den Schlüsseln der Rolle.</summary>
internal sealed class UserSession : IUserSession, IAccountAdministration
{
    private readonly VaultAccess _access;
    private readonly Audit.SqliteAuditLog _audit;
    private readonly History.SqliteHistory _history;
    private readonly Learning.SqliteLearnedTerms _learned;
    private readonly Packages.SqliteDetectionSettings _detection;
    private Tokens.TokenEngine? _tokens;
    private bool _disposed;

    public UserSession(VaultAccess access, TimeProvider? clock = null)
    {
        _access = access;
        _audit = access.CreateAuditLog(clock);
        _history = access.CreateHistory(clock);
        _learned = access.CreateLearnedTerms(clock);
        _detection = access.CreateDetectionSettings();
        User = new CurrentUser(access.UserName, access.Role);
    }

    public CurrentUser User { get; }
    public int FailedAttemptsSinceLastSignIn => _access.FailedAttemptsSinceLastSignIn;

    public ITokenEngine Tokens
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            // Nur wer den Schlüssel für Originalwerte hat (Operator), bekommt die TokenEngine — Admin und Viewer nicht.
            if (!_access.Capabilities.Contains(Mascoro.Security.Vault.VaultCapability.Originals))
                throw new UnauthorizedAccessException("Diese Rolle darf keine Platzhalter setzen oder zurückwandeln.");
            return _tokens ??= new Tokens.TokenEngine(_access.Vault);
        }
    }

    public IVaultRepository Vault => Alive(_access.Vault);
    public IAuditRepository Audit => Alive(_audit);
    public IHistoryRepository History => Alive(_history);
    public ILearnedTermsRepository LearnedTerms => Alive(_learned);
    public IDetectionSettingsRepository DetectionSettings => Alive(_detection);
    public IAccountAdministration Accounts => Alive(this);

    public Task<IReadOnlyList<AccountInfo>> ListAsync(CancellationToken cancellationToken = default) => _access.ListAccountsAsync(cancellationToken);

    public Task CreateAsync(NewAccount account, UserRole role, IUserSession? witness = null, CancellationToken cancellationToken = default) =>
        _access.CreateAccountAsync(account, role, (witness as UserSession)?._access, cancellationToken);

    public Task DeleteAsync(string userName, CancellationToken cancellationToken = default) => _access.DeleteAccountAsync(userName, cancellationToken);

    public Task ChangeOwnPasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken = default) =>
        _access.ChangePasswordAsync(currentPassword, newPassword, cancellationToken);

    public Task<RecoveryKeyParts> CreateRecoveryKeyAsync(IUserSession witness, CancellationToken cancellationToken = default) =>
        _access.CreateRecoveryKeyAsync((witness as UserSession)?._access
            ?? throw new UnauthorizedAccessException("Den Notfallschlüssel kann ein Admin nur zusammen mit einem angemeldeten Operator erstellen."),
            cancellationToken);

    public Task<DateTimeOffset?> GetRecoveryKeyCreatedAsync(CancellationToken cancellationToken = default) =>
        _access.GetRecoveryKeyCreatedAsync(cancellationToken);

    public Task CreateOperatorWithRecoveryKeyAsync(NewAccount account, string part1, string part2, CancellationToken cancellationToken = default) =>
        _access.CreateOperatorWithRecoveryKeyAsync(account, part1, part2, cancellationToken);

    public void Dispose()
    {
        if (_disposed)
            return;
        _audit.Dispose();
        _access.Dispose();
        _disposed = true;
    }

    private T Alive<T>(T value)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return value;
    }
}
