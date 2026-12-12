namespace Mascoro.Core.Domain;

/// <summary>
/// Fundstelle eines Angriffstreffers im angegriffenen (anonymisierten) Text — Grundlage für das Nachschwärzen.
/// Enthält bewusst nur Muster und Position, keinen Text.
/// </summary>
public sealed record RiskLocation(string PatternId, int StartIndex, int EndIndex)
{
    public string PatternId { get; } = !string.IsNullOrWhiteSpace(PatternId)
        ? PatternId
        : throw new ArgumentException("PatternId darf nicht leer sein.", nameof(PatternId));

    public int StartIndex { get; } = StartIndex >= 0
        ? StartIndex
        : throw new ArgumentOutOfRangeException(nameof(StartIndex), StartIndex, "StartIndex darf nicht negativ sein.");

    public int EndIndex { get; } = EndIndex > StartIndex
        ? EndIndex
        : throw new ArgumentOutOfRangeException(nameof(EndIndex), EndIndex, "EndIndex muss größer als StartIndex sein.");
}
