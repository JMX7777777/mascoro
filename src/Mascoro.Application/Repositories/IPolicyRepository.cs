using Mascoro.Application.Common;

namespace Mascoro.Application.Repositories;

/// <summary>
/// Repository für DSGVO/DVGW-Compliance-Richtlinien und Erkennungsregeln.
/// Enthält: Regex-Patterns für DSGVO-Erkennung, DVGW-Regelwerk-Versionen,
/// erlaubte Dateitypen, Schwellenwerte pro Betreiber-Konfiguration.
/// </summary>
public interface IPolicyRepository
{
    /// <summary>Gibt den aktiven Verarbeitungsmodus für die aktuelle Konfiguration zurück.</summary>
    Task<ProcessingMode> GetActiveProcessingModeAsync(CancellationToken cancellationToken = default);

    /// <summary>Gibt die Regex-Patterns für DSGVO-Erkennung zurück (z.B. IBAN-Pattern für Deutschland).</summary>
    Task<IReadOnlyDictionary<string, string>> GetDsgvoRegexPatternsAsync(CancellationToken cancellationToken = default);

    /// <summary>Gibt die DVGW-Regelwerk-Konfiguration zurück (aktive Regelwerke pro Betreiber).</summary>
    Task<IReadOnlyList<string>> GetActiveDvgwRulesetsAsync(CancellationToken cancellationToken = default);

    /// <summary>Gibt die erlaubten Dateierweiterungen für die Verarbeitung zurück.</summary>
    Task<IReadOnlyList<string>> GetAllowedFileExtensionsAsync(CancellationToken cancellationToken = default);
}
