using Mascoro.Core.Domain;

namespace Mascoro.Core.Engines;

/// <summary>
/// Simuliert Angriffe auf das anonymisierte Dokument (Re-Identifizierungs-Tests).
/// Im Modus <c>CriticalInfrastructure</c> zwingend erforderlich (KRITIS-Vorgabe).
/// Führt mindestens 20 STRIDE-Angriffsmuster durch (aus docs/threat-model.md).
/// Liefert das Restrisiko (0 = keins, 1 = sicher identifizierbar). Die Pipeline bricht per
/// <see cref="RiskScore.EnsureAcceptableForMode"/> ab, wenn es über 1 − Modus-Schwelle liegt (KRITIS: über 1 %).
/// </summary>
public interface IAttackSimulator
{
    /// <summary>
    /// Simuliert Re-Identifizierungsangriffe auf das anonymisierte Dokument.
    /// </summary>
    /// <param name="anonymizedDocument">Das bereits anonymisierte Dokument.</param>
    /// <param name="cancellationToken">Abbruch-Token.</param>
    /// <returns>Risikoscore (0.0–1.0) mit detaillierten Befunden.</returns>
    Task<RiskScore> SimulateAsync(
        Document anonymizedDocument,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Anzahl der durchgeführten Angriffsmuster (STRIDE-Varianten).
    /// Muss mindestens 20 betragen für KRITIS-Konformität.
    /// </summary>
    int AttackPatternCount { get; }
}
