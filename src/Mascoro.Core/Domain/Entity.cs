namespace Mascoro.Core.Domain;

/// <summary>
/// Erkannte datenschutzrelevante Entität innerhalb eines Dokuments.
/// Immutables Record — Wert-Gleichheit über alle Properties.
/// </summary>
/// <param name="Type">Klassifizierung der Entität (DSGVO oder DVGW).</param>
/// <param name="StartIndex">Zeichenposition Anfang (inklusive) im Originaltext.</param>
/// <param name="EndIndex">Zeichenposition Ende (exklusive) im Originaltext.</param>
/// <param name="OriginalValue">Originalwert aus dem Text — wird NIE in Logs geschrieben.</param>
public sealed record Entity(
    EntityType Type,
    int StartIndex,
    int EndIndex,
    string OriginalValue)
{
    // Validierung im Primary Constructor via init-Logik
    public EntityType Type { get; } = Type;
    public int StartIndex { get; } = StartIndex >= 0 ? StartIndex : throw new ArgumentException("StartIndex darf nicht negativ sein.", nameof(StartIndex));
    public int EndIndex { get; } = EndIndex > StartIndex
        ? EndIndex
        : throw new ArgumentException($"EndIndex ({EndIndex}) muss größer als StartIndex ({StartIndex}) sein.", nameof(EndIndex));
    public string OriginalValue { get; } = !string.IsNullOrEmpty(OriginalValue)
        ? OriginalValue
        : throw new ArgumentException("OriginalValue darf nicht leer sein.", nameof(OriginalValue));

    /// <summary>
    /// Phase 15e: Bezeichnung aus einem Branchenpaket („Aktenzeichen“) — ersetzt im Platzhalter die Bezeichnung des Typs.
    /// <c>null</c> = Bezeichnung des Typs (<see cref="PlaceholderFormat.Label"/>).
    /// </summary>
    public string? Label { get; init; }
}
