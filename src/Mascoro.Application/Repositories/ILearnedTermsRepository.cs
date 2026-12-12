using Mascoro.Core.Domain;

namespace Mascoro.Application.Repositories;

/// <summary>Ein gelernter Wert (Phase 15d) — nur für Operatoren lesbar.</summary>
/// <param name="LastSeen">Letzter Treffer (anfangs = <paramref name="Learned"/>); 365 Tage ohne Treffer → vergessen.</param>
public sealed record LearnedTerm(Guid Id, string Value, EntityType Type, DateTimeOffset Learned, DateTimeOffset LastSeen);

/// <summary>
/// Selbstlernend (Phase 15d): Werte, die der Operator beim Schützen zusätzlich markiert hat, werden beim Freigeben gemerkt und
/// künftig automatisch erkannt. Nur hinzufügen — es gibt keine Ausnahmeliste. Werte sind mit dem Schlüssel der Originalwerte
/// verschlüsselt; ohne ihn (Admin, Viewer) scheitert Lesen und Schreiben mit <see cref="UnauthorizedAccessException"/>.
/// </summary>
public interface ILearnedTermsRepository
{
    /// <summary>Kürzeste Länge eines lernbaren Werts (nach Trim).</summary>
    const int MinimumLength = 3;

    /// <summary>Längster lernbarer Wert — längere sind keine Namen/Begriffe, sondern ganze Sätze.</summary>
    const int MaximumLength = 200;

    /// <summary>Höchstens so viele Begriffe (Spec §8: die Liste darf nicht geflutet werden). Darüber merkt Mascoro sich nichts Neues —
    /// nie schwächer als vorher, und das Freigeben läuft trotzdem.</summary>
    const int MaximumCount = 10_000;

    /// <summary>Alle gelernten Werte, zuletzt gelernte zuerst.</summary>
    Task<IReadOnlyList<LearnedTerm>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Merkt neue Werte; zu kurze, zu lange und schon bekannte (Groß/klein egal) werden übergangen, ab
    /// <see cref="MaximumCount"/> Einträgen keine mehr. Gibt die Anzahl neuer zurück.</summary>
    Task<int> AddAsync(IReadOnlyCollection<string> values, EntityType type, CancellationToken cancellationToken = default);

    /// <summary>Setzt „zuletzt gesehen“ auf jetzt.</summary>
    Task TouchAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>Löscht einen Wert. <c>false</c> = gab es nicht.</summary>
    Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Vergisst alles, was seit <paramref name="cutoff"/> nicht mehr gesehen wurde — braucht keinen Schlüssel.</summary>
    Task<int> RemoveUnseenBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default);
}
