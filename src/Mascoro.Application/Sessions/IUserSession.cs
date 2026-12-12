using Mascoro.Application.Common;
using Mascoro.Application.Repositories;
using Mascoro.Core.Domain;
using Mascoro.Core.Engines;

namespace Mascoro.Application.Sessions;

/// <summary>Wer angemeldet ist.</summary>
public sealed record CurrentUser(string UserName, UserRole Role);

/// <summary>
/// Eine angemeldete Sitzung (Phase 11): Benutzer, Rolle und die Dienste des entsperrten Vaults — mit genau den Schlüsseln
/// dieser Rolle. Was die Rolle nicht darf, scheitert mit <see cref="UnauthorizedAccessException"/>.
/// Abmelden / automatische Sperre = <see cref="IDisposable.Dispose"/> (Schlüssel werden überschrieben).
/// </summary>
public interface IUserSession : IDisposable
{
    CurrentUser User { get; }

    /// <summary>Fehlgeschlagene Anmeldeversuche seit der letzten erfolgreichen Anmeldung (zur Anzeige).</summary>
    int FailedAttemptsSinceLastSignIn { get; }

    /// <summary>Platzhalter erzeugen/zurückwandeln — nur Operator.</summary>
    ITokenEngine Tokens { get; }

    /// <summary>Token-Zuordnungen — Lesen/Schreiben nur Operator.</summary>
    IVaultRepository Vault { get; }

    IAuditRepository Audit { get; }

    IHistoryRepository History { get; }

    /// <summary>Gelernte Werte (Phase 15d) — Lesen/Schreiben nur Operator, Vergessen alle.</summary>
    ILearnedTermsRepository LearnedTerms { get; }

    /// <summary>Paket-Einstellungen und eigene Begriffe (Phase 15e) — Admin und Operator.</summary>
    IDetectionSettingsRepository DetectionSettings { get; }

    IAccountAdministration Accounts { get; }
}

/// <summary>Kontenverwaltung. Alles außer dem eigenen Passwort nur für Admins.</summary>
public interface IAccountAdministration
{
    Task<IReadOnlyList<AccountInfo>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Für einen Operator muss ein angemeldeter Operator als <paramref name="witness"/> dabei sein (Vier-Augen).</summary>
    Task CreateAsync(NewAccount account, UserRole role, IUserSession? witness = null, CancellationToken cancellationToken = default);

    Task DeleteAsync(string userName, CancellationToken cancellationToken = default);

    Task ChangeOwnPasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken = default);

    /// <summary>Notfallschlüssel erzeugen (Phase 13): nur Admin, mit angemeldetem Operator als <paramref name="witness"/>.</summary>
    Task<RecoveryKeyParts> CreateRecoveryKeyAsync(IUserSession witness, CancellationToken cancellationToken = default);

    /// <summary>Wann der aktuelle Notfallschlüssel erstellt wurde; <c>null</c> = es gibt keinen.</summary>
    Task<DateTimeOffset?> GetRecoveryKeyCreatedAsync(CancellationToken cancellationToken = default);

    /// <summary>Notfall: neues Operator-Konto mit beiden Teilen des Notfallschlüssels (nur Admin).</summary>
    Task CreateOperatorWithRecoveryKeyAsync(NewAccount account, string part1, string part2, CancellationToken cancellationToken = default);
}

/// <summary>Einrichten und Anmelden.</summary>
public interface IAuthenticationService
{
    /// <summary>Gibt es schon einen Vault? Sonst zeigt die App die Ersteinrichtung.</summary>
    bool IsSetUp { get; }

    /// <summary>Erster Start: Vault mit erstem Admin und erstem Operator anlegen.</summary>
    /// <param name="packages">Phase 15e: in der Einführung gewählte Branchenpakete (Kennungen); der Grundschutz gilt immer.</param>
    Task SetUpAsync(NewAccount admin, NewAccount @operator, IReadOnlyCollection<string>? packages = null, CancellationToken cancellationToken = default);

    /// <exception cref="Core.Exceptions.VaultException">Name oder Passwort falsch.</exception>
    Task<IUserSession> SignInAsync(string userName, string password, CancellationToken cancellationToken = default);
}
