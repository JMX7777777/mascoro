namespace Mascoro.Core.Domain;

/// <summary>
/// Erstellter Platzhalter im Format <see cref="PlaceholderFormat"/>, z. B. <c>[Person 1 · K7Q2]</c> (seit Phase 15b).
/// Die Bindung an Dokument und Typ sichert der Tresor (Verschlüsselung mit Zusatzdaten).
/// </summary>
/// <param name="Value">Token-String im Mascoro-Format.</param>
/// <param name="DocumentId">ID des Quelldokuments (für De-Tokenisierung).</param>
/// <param name="EntityType">Typ der anonymisierten Entität.</param>
public sealed record Token(
    string Value,
    Guid DocumentId,
    EntityType EntityType)
{
    public string Value { get; } = !string.IsNullOrWhiteSpace(Value)
        ? Value
        : throw new ArgumentException("Token.Value darf nicht leer sein.", nameof(Value));
    public Guid DocumentId { get; } = DocumentId != Guid.Empty ? DocumentId : throw new ArgumentException("DocumentId darf nicht Guid.Empty sein.", nameof(DocumentId));
    public EntityType EntityType { get; } = EntityType;

    /// <summary>Validiert syntaktisch, ob der Token-String das Mascoro-Format erfüllt.</summary>
    public bool HasValidFormat()
    {
        return PlaceholderFormat.TryParse(Value, out _, out _, out _);
    }
}
