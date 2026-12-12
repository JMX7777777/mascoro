namespace Mascoro.Application.Common;

/// <summary>
/// Verarbeitungsmodus der Anonymisierungs-Pipeline.
/// Bestimmt Schwellenwert und ob AttackSimulator obligatorisch ist.
/// </summary>
public enum ProcessingMode
{
    /// <summary>Standard: 90% Anonymisierungsgarantie. AttackSimulator optional.</summary>
    Standard = 0,

    /// <summary>Erweitert: 95% Anonymisierungsgarantie. AttackSimulator optional.</summary>
    Extended = 1,

    /// <summary>KRITIS: 99% Anonymisierungsgarantie. AttackSimulator PFLICHT (§8a BSIG).</summary>
    CriticalInfrastructure = 2
}

/// <summary>
/// Extension-Methoden für ProcessingMode.
/// </summary>
public static class ProcessingModeExtensions
{
    /// <summary>Gibt den Mindest-Anonymisierungsgrad für den Modus zurück.</summary>
    public static double GetAnonymizationThreshold(this ProcessingMode mode) => mode switch
    {
        ProcessingMode.Standard => 0.90,
        ProcessingMode.Extended => 0.95,
        ProcessingMode.CriticalInfrastructure => 0.99,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null)
    };

    /// <summary>Gibt an, ob der AttackSimulator für diesen Modus obligatorisch ist.</summary>
    public static bool RequiresAttackSimulator(this ProcessingMode mode)
        => mode == ProcessingMode.CriticalInfrastructure;
}
