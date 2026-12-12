namespace Mascoro.Core.Domain;

/// <summary>
/// Repräsentiert ein zu verarbeitendes Dokument mit erkannten Entitäten.
/// Nach Erstellung unveränderlich — kein direkter Zugriff auf <see cref="RawText"/> außerhalb der Engine.
/// </summary>
/// <param name="Id">Eindeutige Dokument-ID (UUID).</param>
/// <param name="FilePath">Absoluter Pfad zur Originaldatei.</param>
/// <param name="RawText">Extrahierter Rohtext — enthält personenbezogene Daten, nicht für Logs.</param>
/// <param name="Entities">Erkannte Entitäten, geordnet nach StartIndex.</param>
public sealed record Document(
    Guid Id,
    string FilePath,
    string RawText,
    IReadOnlyList<Entity> Entities)
{
    public Guid Id { get; } = Id != Guid.Empty ? Id : throw new ArgumentException("Id darf nicht Guid.Empty sein.", nameof(Id));
    public string FilePath { get; } = !string.IsNullOrWhiteSpace(FilePath)
        ? FilePath
        : throw new ArgumentException("FilePath darf nicht leer sein.", nameof(FilePath));
    public string RawText { get; } = !string.IsNullOrEmpty(RawText)
        ? RawText
        : throw new ArgumentException("RawText darf nicht leer sein.", nameof(RawText));
    public IReadOnlyList<Entity> Entities { get; } = Entities ?? throw new ArgumentNullException(nameof(Entities));
}
