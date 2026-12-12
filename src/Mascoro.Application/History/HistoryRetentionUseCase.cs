using System.Globalization;
using Mascoro.Application.Audit;
using Mascoro.Application.Common;
using Mascoro.Application.Repositories;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;

namespace Mascoro.Application.History;

/// <summary>Aufbewahrungsfrist des Verlaufs: lesen (alle), ändern (nur Admin), abgelaufene Einträge löschen.</summary>
public interface IHistoryRetentionUseCase
{
    Task<int> GetDaysAsync(IUserSession session, CancellationToken cancellationToken = default);

    /// <summary>Nur Admin. Wird protokolliert und gilt sofort (abgelaufene Einträge werden gleich gelöscht).</summary>
    Task SetDaysAsync(IUserSession session, int days, CancellationToken cancellationToken = default);

    /// <summary>Löscht, was älter als die Frist ist (läuft bei jeder Anmeldung). Gibt die Anzahl zurück.</summary>
    Task<int> PurgeExpiredAsync(IUserSession session, CancellationToken cancellationToken = default);
}

/// <summary>
/// Phase 13 (Entscheidung: Standard 90 Tage, DSGVO Art. 5 (1) e). Der Verlauf enthält anonymisierte Texte mit möglichem
/// Restrisiko — darum nicht unbegrenzt. Jede Löschung steht im Audit-Log (Anzahl + Frist, nie Inhalte).
/// </summary>
public sealed class HistoryRetentionUseCase(TimeProvider clock) : IHistoryRetentionUseCase
{
    public Task<int> GetDaysAsync(IUserSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.History.GetRetentionDaysAsync(cancellationToken);
    }

    public async Task SetDaysAsync(IUserSession session, int days, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!HistoryRetention.IsValid(days))
            throw new ArgumentOutOfRangeException(nameof(days), days,
                $"Die Frist muss zwischen {HistoryRetention.MinimumDays} und {HistoryRetention.MaximumDays} Tagen liegen.");
        await AuditLogUseCase.RequireAsync(session, UserRole.Admin, "Verlauf-Frist ändern", cancellationToken);

        var before = await session.History.GetRetentionDaysAsync(cancellationToken);
        await session.History.SetRetentionDaysAsync(days, cancellationToken);
        await session.Audit.AppendAsync(AuditEventType.ConfigurationChanged, session.User.UserName, null,
            string.Create(CultureInfo.InvariantCulture, $"Verlauf-Frist={days} Tage (vorher {before})"), cancellationToken);
        await PurgeExpiredAsync(session, cancellationToken);
    }

    public async Task<int> PurgeExpiredAsync(IUserSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        var days = await session.History.GetRetentionDaysAsync(cancellationToken);
        var removed = await session.History.RemoveReleasedBeforeAsync(clock.GetUtcNow().AddDays(-days), cancellationToken);
        if (removed > 0)
        {
            await session.Audit.AppendAsync(AuditEventType.HistoryPurged, session.User.UserName, null,
                string.Create(CultureInfo.InvariantCulture, $"Einträge={removed}; Frist={days} Tage"), cancellationToken);
        }
        return removed;
    }
}
