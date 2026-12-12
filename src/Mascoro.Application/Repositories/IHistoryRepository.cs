using Mascoro.Application.Common;

namespace Mascoro.Application.Repositories;

/// <summary>Ein freigegebenes Dokument im Verlauf — ohne Dateinamen (der kann Namen enthalten).</summary>
/// <param name="Preview">Anfang des anonymisierten Texts (höchstens 120 Zeichen, Leerraum zusammengefasst).</param>
public sealed record HistoryEntry(Guid DocumentId, DateTimeOffset Released, string UserName, ProcessingMode Mode,
    int PlaceholderCount, double Risk, string Preview);

/// <summary>
/// Verlauf der freigegebenen, anonymisierten Texte (Phase 11, Entscheidung JMX). Viewer sehen nur diesen Verlauf;
/// Operatoren wählen daraus das Dokument, zu dem eine KI-Antwort gehört. Enthält nie Originalwerte.
/// </summary>
public interface IHistoryRepository
{
    Task AddAsync(Guid documentId, string userName, ProcessingMode mode, int placeholderCount, double risk, string anonymizedText,
        CancellationToken cancellationToken = default);

    /// <summary>Neueste zuerst.</summary>
    Task<IReadOnlyList<HistoryEntry>> ListAsync(CancellationToken cancellationToken = default);

    Task<string> GetTextAsync(Guid documentId, CancellationToken cancellationToken = default);

    /// <summary>Nimmt einen Eintrag zurück (z. B. wenn die Freigabe nicht protokolliert werden konnte).</summary>
    Task RemoveAsync(Guid documentId, CancellationToken cancellationToken = default);

    /// <summary>Aufbewahrungsfrist in Tagen (Phase 13). Fehlt der Wert oder ist er ungültig: <see cref="HistoryRetention.DefaultDays"/>.</summary>
    Task<int> GetRetentionDaysAsync(CancellationToken cancellationToken = default);

    /// <exception cref="ArgumentOutOfRangeException">Außerhalb von <see cref="HistoryRetention.MinimumDays"/>–<see cref="HistoryRetention.MaximumDays"/>.</exception>
    Task SetRetentionDaysAsync(int days, CancellationToken cancellationToken = default);

    /// <summary>Löscht alle Einträge, die <b>vor</b> <paramref name="cutoff"/> freigegeben wurden (überschreibend). Gibt die Anzahl zurück.</summary>
    Task<int> RemoveReleasedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default);
}

/// <summary>
/// Aufbewahrungsfrist des Verlaufs (Phase 13, DSGVO Art. 5 (1) e — Speicherbegrenzung). Das Audit-Log hat keine Frist:
/// Es ist der Nachweis selbst und wird nie gelöscht.
/// </summary>
public static class HistoryRetention
{
    public const int DefaultDays = 90;
    public const int MinimumDays = 1;
    public const int MaximumDays = 3650;

    public static bool IsValid(int days) => days is >= MinimumDays and <= MaximumDays;
}
