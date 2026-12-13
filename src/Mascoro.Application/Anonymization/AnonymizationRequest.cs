using Mascoro.Application.Common;

namespace Mascoro.Application.Anonymization;

/// <summary>Auftrag an die Pipeline.</summary>
/// <param name="FilePath">Zu verarbeitende Datei (Dokument oder Scan).</param>
/// <param name="Mode">Sicherheitsmodus — bestimmt das zulässige Restrisiko (10 / 5 / 1 %).</param>
/// <remarks>Wer verarbeitet, kommt seit Phase 11 aus der Anmeldung (<see cref="Sessions.IUserSession"/>), nicht aus dem Auftrag.</remarks>
public sealed record AnonymizationRequest(string FilePath, ProcessingMode Mode)
{
    /// <summary>
    /// Nachschwärzen (Entscheidung JMX, Phase 10): Werte, die zusätzlich überall im Text durch Platzhalter ersetzt werden —
    /// typischerweise <see cref="AnonymizationBlocked.SuggestedRedactions"/> einer vorherigen Sperre.
    /// </summary>
    public IReadOnlyList<string> AdditionalRedactions { get; init; } = [];

    /// <summary>
    /// Phase 19, Modus Normal: Originale aus <see cref="AnonymizationReleased.Generalizable"/>, die der Benutzer vergröbern lässt.
    /// In Streng und Höchste Stufe vergröbert Mascoro alles von selbst.
    /// </summary>
    public IReadOnlyList<string> Generalize { get; init; } = [];

    /// <summary>
    /// Phase 15c „Text einfügen“: der Text selbst statt einer Datei. Er wird nie auf die Platte geschrieben;
    /// <see cref="FilePath"/> ist dann nur eine Anzeige-Bezeichnung.
    /// </summary>
    public string? PastedText { get; init; }

    /// <summary>Phase 16: Markierungen mit englischen Bezeichnungen („[Birth date 1 · K7Q2]“) — für die englische Oberfläche.</summary>
    public bool EnglishMarkers { get; init; }

    /// <summary>Bezeichnung eingefügter Texte (statt eines Dateinamens).</summary>
    public const string PastedTextName = "Eingefügter Text";

    /// <summary>Auftrag für eingefügten Text (Phase 15c).</summary>
    public static AnonymizationRequest FromText(string text, ProcessingMode mode)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new AnonymizationRequest(PastedTextName, mode) { PastedText = text };
    }
}
