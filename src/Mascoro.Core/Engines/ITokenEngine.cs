using Mascoro.Core.Domain;

namespace Mascoro.Core.Engines;

/// <summary>
/// Erstellt und verwaltet lesbare Platzhalter im Format <see cref="PlaceholderFormat"/> (<c>[Person 1 · K7Q2]</c>, seit Phase 15b).
/// Platzhalter sind dokumentgebunden; Zuordnung und Integrität sichert der verschlüsselte Tresor.
/// De-Tokenisierung erfordert autorisierten Vault-Zugriff (RBAC).
/// </summary>
public interface ITokenEngine
{
    /// <summary>
    /// Erstellt Tokens für alle erkannten Entitäten und ersetzt sie im Text.
    /// </summary>
    /// <param name="document">Dokument mit erkannten Entitäten.</param>
    /// <param name="cancellationToken">Abbruch-Token.</param>
    /// <returns>Anonymisiertes Dokument (RawText mit Token-Platzhaltern) + erstellte Tokens.</returns>
    Task<(Document AnonymizedDocument, IReadOnlyList<Token> Tokens)> TokenizeAsync(
        Document document,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stellt Originaldaten aus Token-Platzhaltern wieder her (erfordert Vault-Zugriff).
    /// Fail-Closed: Ein unbekannter, beschädigter, manipulierter oder dokumentfremder Platzhalter bricht ab —
    /// es wird nie ein halb zurückverwandelter Text geliefert.
    /// </summary>
    /// <param name="anonymizedText">Text mit Mascoro-Token-Platzhaltern (z. B. die KI-Antwort).</param>
    /// <param name="documentId">Dokument, zu dem der Text gehört. Platzhalter anderer Dokumente werden abgelehnt.</param>
    /// <param name="requesterRole">RBAC-Rolle des Anfragenden — nur <see cref="UserRole.Operator"/> ist berechtigt.</param>
    /// <param name="cancellationToken">Abbruch-Token.</param>
    /// <returns>Originaltext mit wiederhergestellten Daten.</returns>
    Task<string> DetokenizeAsync(
        string anonymizedText,
        Guid documentId,
        UserRole requesterRole,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Repariert Platzhalter, die eine KI, Markdown oder das Kopieren verändert hat (Klammern, Trennzeichen, Leerraum,
    /// Groß-/Kleinschreibung, fehlender Code) — Phase 13, seit Phase 15b für das Format A. Ersetzt wird nur durch einen
    /// Platzhalter, der <b>genau so</b> im Tresor steht; es wird nie geraten. Dokument prüft danach <see cref="DetokenizeAsync"/>.
    /// Braucht Tresor-Zugriff (nur Operator).
    /// </summary>
    /// <param name="documentId">Dokument, falls bekannt — für Platzhalter, denen die KI den Code genommen hat (<c>[Person 1]</c>).</param>
    Task<PlaceholderRepair> RepairPlaceholdersAsync(string text, Guid? documentId = null, CancellationToken cancellationToken = default);
}
