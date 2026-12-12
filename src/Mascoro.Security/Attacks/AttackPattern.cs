namespace Mascoro.Security.Attacks;

/// <summary>Angriffsziele laut Masterplan („Attack Simulator“).</summary>
public enum AttackCategory
{
    /// <summary>Wer ist die Person? Übersehene Namen, Kontaktdaten, Nummern.</summary>
    Reidentification,

    /// <summary>Wer ist gemeint, obwohl kein Name dasteht? Rolle + Ort, Gesundheit, Merkmalskombinationen.</summary>
    Context,

    /// <summary>Wo ist es? Koordinaten, Adressen, Flurstücke, Straßennummern.</summary>
    Location,

    /// <summary>Welcher Versorger/KRITIS-Betreiber? Stationen, Domains, Betreiberprofil.</summary>
    Operator,
}

/// <summary>
/// Ein Angriffsmuster des Red-Teams.
/// <paramref name="Stride"/> = geprüfte Bedrohung aus docs/threat-model.md;
/// <paramref name="Weight"/> = Wahrscheinlichkeit (0–1), dass ein einzelner Treffer zur Identifizierung reicht
/// (Experteneinschätzung, siehe docs/phase-reports/attack-simulator-phase-report.md).
/// </summary>
public sealed record AttackPattern(string Id, string Stride, AttackCategory Category, string Title, double Weight);
