using Mascoro.Core.Domain;

namespace Mascoro.Application.Anonymization;

/// <summary>Ergebnis der Pipeline: entweder freigegeben oder gesperrt. Fehler werden als Ausnahme gemeldet (Fail-Closed).</summary>
public abstract record AnonymizationResult(Guid DocumentId, RiskScore Risk);

/// <summary>Freigegeben: Der Text darf an die externe KI. Die Zuordnungen liegen im Vault.</summary>
public sealed record AnonymizationReleased(Guid DocumentId, RiskScore Risk, string AnonymizedText, int PlaceholderCount)
    : AnonymizationResult(DocumentId, Risk)
{
    /// <summary>
    /// Phase 15c: Platzhalter → Originalwert, nur für den Prüfen-Schritt auf dem Bildschirm des Operators (Maus über der
    /// Markierung). Nie protokollieren, nie weitergeben; die Oberfläche verwirft sie beim Abmelden.
    /// </summary>
    public IReadOnlyDictionary<string, string> Originals { get; init; } = new Dictionary<string, string>();

    /// <summary>Phase 15d: so viele zusätzlich markierte Werte wurden neu gelernt (werden künftig von selbst erkannt).</summary>
    public int LearnedCount { get; init; }

    /// <summary>Phase 19, Modus Normal: Angaben, die vergröbert werden könnten (Vorschlag zum Anhaken; Originale nur für den Bildschirm).</summary>
    public IReadOnlyList<GeneralizationCandidate> Generalizable { get; init; } = [];
}

/// <summary>Phase 19: eine genaue Angabe und ihre grobe Bezeichnung („Visselhövede“ → „Kleinstadt in Niedersachsen“).</summary>
public sealed record GeneralizationCandidate(string Original, string Label, EntityType Type);

/// <summary>Phase 15c: ein Fund des Angriffstests, der das Dokument noch erkennbar macht, mit der Kennung seines Musters (z. B. „ST-04“).</summary>
public sealed record BlockedFinding(string Value, string PatternId);

/// <summary>
/// Gesperrt: Restrisiko über der Grenze des Modus. Es gibt <b>keinen</b> freigegebenen Text und keine Zuordnungen im Vault.
/// <see cref="Preview"/> zeigt dem Bediener lokal, was der Angriff gefunden hat (nie an die KI senden!);
/// <see cref="SuggestedRedactions"/> kann er als <see cref="AnonymizationRequest.AdditionalRedactions"/> nachschwärzen lassen.
/// </summary>
public sealed record AnonymizationBlocked(Guid DocumentId, RiskScore Risk, string Preview, IReadOnlyList<string> SuggestedRedactions)
    : AnonymizationResult(DocumentId, Risk)
{
    /// <summary>Phase 15c: dieselben Vorschläge mit Muster-Kennung, damit die Oberfläche verständlich begründen kann.</summary>
    public IReadOnlyList<BlockedFinding> Findings { get; init; } = [];

    /// <summary>Phase 19, Modus Normal: Angaben, die vergröbert werden könnten.</summary>
    public IReadOnlyList<GeneralizationCandidate> Generalizable { get; init; } = [];
}
