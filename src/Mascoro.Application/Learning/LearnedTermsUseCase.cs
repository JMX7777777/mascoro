using System.Globalization;
using Mascoro.Application.Audit;
using Mascoro.Application.Common;
using Mascoro.Application.Repositories;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;

namespace Mascoro.Application.Learning;

/// <summary>Gelernte Begriffe ansehen, löschen und automatisch vergessen (Phase 15d).</summary>
public interface ILearnedTermsUseCase
{
    /// <summary>Nur Operator (nur er besitzt den Schlüssel).</summary>
    Task<IReadOnlyList<LearnedTerm>> ListAsync(IUserSession session, CancellationToken cancellationToken = default);

    /// <summary>Nur Operator. Wird ohne Wert protokolliert.</summary>
    Task RemoveAsync(IUserSession session, Guid id, CancellationToken cancellationToken = default);

    /// <summary>Vergisst, was <see cref="LearnedTermsUseCase.ForgetAfterDays"/> Tage keinen Treffer hatte (läuft bei jeder Anmeldung, alle Rollen).</summary>
    Task<int> ForgetUnseenAsync(IUserSession session, CancellationToken cancellationToken = default);
}

/// <summary>
/// DSGVO Art. 5 (1) e (Speicherbegrenzung): gelernte Werte sind oft Namen. Was ein Jahr lang in keinem Dokument mehr vorkam,
/// wird vergessen (*Claudes Wahl*, Spec §5.3). Audit-Log nur mit Anzahl und Grund, nie mit dem Wert.
/// </summary>
public sealed class LearnedTermsUseCase(TimeProvider clock) : ILearnedTermsUseCase
{
    public const int ForgetAfterDays = 365;

    public async Task<IReadOnlyList<LearnedTerm>> ListAsync(IUserSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        await AuditLogUseCase.RequireAsync(session, UserRole.Operator, "Gelernte Begriffe ansehen", cancellationToken);
        return await session.LearnedTerms.ListAsync(cancellationToken);
    }

    public async Task RemoveAsync(IUserSession session, Guid id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        await AuditLogUseCase.RequireAsync(session, UserRole.Operator, "Gelernten Begriff löschen", cancellationToken);
        if (await session.LearnedTerms.RemoveAsync(id, cancellationToken))
            await session.Audit.AppendAsync(AuditEventType.TermForgotten, session.User.UserName, null, "Anzahl=1; Grund=gelöscht", cancellationToken);
    }

    public async Task<int> ForgetUnseenAsync(IUserSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        var removed = await session.LearnedTerms.RemoveUnseenBeforeAsync(clock.GetUtcNow().AddDays(-ForgetAfterDays), cancellationToken);
        if (removed > 0)
        {
            await session.Audit.AppendAsync(AuditEventType.TermForgotten, session.User.UserName, null,
                string.Create(CultureInfo.InvariantCulture, $"Anzahl={removed}; Grund={ForgetAfterDays} Tage ohne Treffer"), cancellationToken);
        }
        return removed;
    }
}
