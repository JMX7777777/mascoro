namespace Mascoro.Core.Domain;

/// <summary>
/// Risikobewertung eines Dokuments durch den <c>AttackSimulator</c>.
/// Value = 0.0 (kein Risiko) bis 1.0 (maximales Risiko, z. B. Name im Klartext).
/// </summary>
/// <param name="Value">Risikoscore zwischen 0.0 und 1.0 (inklusive).</param>
/// <param name="Findings">Liste der erkannten Risikobefunde — keine personenbezogenen Klartextdaten.</param>
public sealed record RiskScore(
    double Value,
    IReadOnlyList<string> Findings)
{
    /// <summary>KRITIS-Schwellenwert: 99% Anonymisierungsgarantie (Modus CriticalInfrastructure).</summary>
    public const double CriticalInfrastructureThreshold = 0.99;

    /// <summary>Schwellenwert Standard-Modus (90%).</summary>
    public const double StandardThreshold = 0.90;

    /// <summary>Schwellenwert Extended-Modus (95%).</summary>
    public const double ExtendedThreshold = 0.95;

    public double Value { get; } = Value is >= 0.0 and <= 1.0
        ? Value
        : throw new ArgumentOutOfRangeException(nameof(Value), Value, "Value muss zwischen 0.0 und 1.0 liegen.");

    public IReadOnlyList<string> Findings { get; } = Findings ?? Array.Empty<string>();

    /// <summary>Fundstellen der Befunde im angegriffenen Text (gleiche Reihenfolge wie <see cref="Findings"/>).</summary>
    public IReadOnlyList<RiskLocation> Locations { get; init; } = [];

    /// <summary>Gibt an, ob das Risiko den KRITIS-Schwellenwert überschreitet (mehr als 1 % Restrisiko → blockieren).</summary>
    public bool ExceedsCriticalInfrastructureThreshold => !IsAcceptableForMode(CriticalInfrastructureThreshold);

    /// <summary>
    /// Ist das Risiko für den Modus akzeptabel? Die Schwelle ist eine Schutzgarantie (z. B. 0,99 = 99 %), zulässig ist
    /// also ein Restrisiko von höchstens 1 − Schwelle (Entscheidung JMX 2026-12-04; vorher Vergleich verkehrt herum).
    /// </summary>
    public bool IsAcceptableForMode(double modeThreshold) => Value <= AllowedRisk(modeThreshold);

    /// <summary>Fail-Closed: bricht mit <see cref="Exceptions.RiskThresholdExceededException"/> ab, wenn das Risiko zu hoch ist.</summary>
    public void EnsureAcceptableForMode(double modeThreshold)
    {
        if (!IsAcceptableForMode(modeThreshold))
            throw new Exceptions.RiskThresholdExceededException(Value, AllowedRisk(modeThreshold));
    }

    /// <summary>Zulässiges Restrisiko; gerundet, damit 1 − 0,99 nicht an Gleitkomma-Rundung scheitert.</summary>
    private static double AllowedRisk(double modeThreshold) => Math.Round(1.0 - modeThreshold, 9);
}
