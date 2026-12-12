using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Mascoro.Application.Extensions;

/// <summary>
/// DI-Registrierung für den Application-Layer.
/// Registriert: Use-Cases, Dienste, aber KEINE Infrastruktur-Implementierungen.
/// Infrastructure-Implementierungen werden in Mascoro.Infrastructure.Extensions registriert.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registriert alle Application-Layer-Dienste.
    /// Muss vor <c>AddMascoroInfrastructure()</c> aufgerufen werden.
    /// </summary>
    public static IServiceCollection AddMascoroApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Phase 10: vollständige Pipeline. Die Engines registrieren AddMascoroInfrastructure() und AddMascoroSecurity();
        // Vault, Platzhalter und Audit-Log kommen erst nach dem Entsperren und werden pro Aufruf übergeben (IUserSession, seit Phase 11).
        services.TryAddSingleton<Anonymization.AnonymizeDocumentUseCase>();
        services.TryAddSingleton<Anonymization.DetokenizeUseCase>();
        services.TryAddSingleton<Anonymization.IAnonymizeDocumentUseCase>(sp => sp.GetRequiredService<Anonymization.AnonymizeDocumentUseCase>());
        services.TryAddSingleton<Anonymization.IDetokenizeUseCase>(sp => sp.GetRequiredService<Anonymization.DetokenizeUseCase>());

        // Phase 12: Audit-Log lesen/exportieren + KRITIS-Bericht.
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<Audit.IAuditLogUseCase, Audit.AuditLogUseCase>();
        services.TryAddSingleton<Audit.IKritisReportUseCase, Audit.KritisReportUseCase>();

        // Phase 13: Aufbewahrungsfrist des Verlaufs.
        services.TryAddSingleton<History.IHistoryRetentionUseCase, History.HistoryRetentionUseCase>();

        // Phase 15d: gelernte Begriffe.
        services.TryAddSingleton<Learning.ILearnedTermsUseCase, Learning.LearnedTermsUseCase>();

        // Phase 15e: Branchenpakete und eigene Begriffe.
        services.TryAddSingleton<Packages.IDetectionSettingsUseCase, Packages.DetectionSettingsUseCase>();

        return services;
    }
}
