namespace Mascoro.Core.Domain;

/// <summary>Ergebnis der Platzhalter-Reparatur: der Text (veränderte Platzhalter ersetzt) und wie viele repariert wurden.</summary>
/// <param name="CodesMissing">Phase 15b: Es gibt Platzhalter ohne Code (<c>[Person 1]</c>), und das Dokument war nicht bestimmbar —
/// die Oberfläche bittet dann, das Dokument auszuwählen.</param>
public sealed record PlaceholderRepair(string Text, int Repaired, bool CodesMissing = false);
