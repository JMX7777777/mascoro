namespace Mascoro.Core.Domain;

/// <summary>Art eines Restrisikos, das nach dem Schwärzen im Klartext bleibt.</summary>
public enum PrivacyRiskKind
{
    /// <summary>Rolle mit Ortsbezug („der Betriebsleiter der Station Nordtor“) — meint genau eine Person, auch ohne Namen.</summary>
    RoleWithPlace = 1,

    /// <summary>Besondere Kategorie nach Art. 9 DSGVO (z. B. Gesundheit: „Dialysegerät“, „pflegebedürftig“).</summary>
    SpecialCategory = 2,

    /// <summary>Organisation im Klartext — kann den KRITIS-Betreiber verraten (threat-model I-05).</summary>
    Organisation = 3,

    /// <summary>Ortsangabe im Klartext — grenzt Personen/Anlagen ein.</summary>
    Location = 4,
}

/// <summary>
/// Ergebnis der semantischen Risikoanalyse: eine Textstelle, die trotz Schwärzung Rückschlüsse erlaubt.
/// <paramref name="Explanation"/> ist für Benutzer und Audit-Log gedacht und enthält nie den Text selbst.
/// </summary>
public sealed record PrivacyRisk(PrivacyRiskKind Kind, int StartIndex, int EndIndex, string Explanation)
{
    public int StartIndex { get; } = StartIndex >= 0 ? StartIndex : throw new ArgumentException("StartIndex darf nicht negativ sein.", nameof(StartIndex));
    public int EndIndex { get; } = EndIndex > StartIndex ? EndIndex : throw new ArgumentException("EndIndex muss größer als StartIndex sein.", nameof(EndIndex));
    public string Explanation { get; } = !string.IsNullOrWhiteSpace(Explanation)
        ? Explanation
        : throw new ArgumentException("Erklärung darf nicht leer sein.", nameof(Explanation));
}
