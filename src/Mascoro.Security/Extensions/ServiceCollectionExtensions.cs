using Mascoro.Core.Engines;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Mascoro.Security.Extensions;

/// <summary>
/// DI-Registrierung für den Security-Layer.
/// Registriert: Vault-Service, Kryptographie-Provider, AttackSimulator.
/// Muss nach <c>AddMascoroInfrastructure()</c> aufgerufen werden.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registriert alle Security-Dienste.
    /// </summary>
    /// <remarks>
    /// Phase 1: Leer — Implementierungen kommen in Phase 2 (Vault) und Phase 5 (AttackSimulator).
    /// Phase 2 fügt hinzu: VaultService (AES-256-GCM via libsodium), Argon2id-KDF.
    /// Phase 9 fügt hinzu: AttackSimulator (27 Angriffsmuster, Restrisiko-Score).
    /// Phase 11 fügt hinzu: Anmeldedienst (Konten-Vault, Schlüssel je Rolle).
    /// </remarks>
    public static IServiceCollection AddMascoroSecurity(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Vault-Implementierungen werden in Phase 2 registriert:
        // services.AddSingleton<IVaultKeyProvider, Argon2idKeyProvider>();
        // services.AddSingleton<ICryptoProvider, LibsodiumCryptoProvider>();
        //
        // Red-Team (Phase 9): greift das anonymisierte Dokument mit den echten Erkennungs-Engines an.
        // Braucht IDsgvoEngine, IDvgwEngine, ISemanticPrivacyEngine aus AddMascoroInfrastructure().
        services.TryAddSingleton<IAttackSimulator, Attacks.AttackSimulator>();

        // Phase 11: Konten-Vault im App-Datenordner; Sitzungen entstehen erst bei der Anmeldung (Passwort zur Laufzeit).
        services.TryAddSingleton(_ => Sessions.VaultLocation.Default());
        services.TryAddSingleton<Application.Sessions.IAuthenticationService>(sp =>
            new Sessions.VaultAuthenticationService(sp.GetRequiredService<Sessions.VaultLocation>()));

        // Phase 13: Sicherung + Vier-Augen-Wiederherstellung desselben Vaults.
        services.TryAddSingleton<IRecoveryEngine>(sp => new Recovery.VaultRecoveryEngine(sp.GetRequiredService<Sessions.VaultLocation>()));

        return services;
    }
}
