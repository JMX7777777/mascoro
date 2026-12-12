using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;

namespace Mascoro.Application.Anonymization;

/// <summary>Ergebnis der Rückwandlung. <paramref name="DocumentId"/> ist <c>null</c>, wenn die Antwort keine Platzhalter enthielt.</summary>
/// <param name="Repaired">Wie viele Platzhalter die KI verändert hatte und vorher repariert wurden (Phase 13).</param>
public sealed record DetokenizationResult(Guid? DocumentId, string Text, int PlaceholderCount, int Repaired = 0)
{
    /// <summary>Die (reparierte) KI-Antwort mit Platzhaltern — links in der Nebeneinander-Ansicht (Phase 15c).</summary>
    public string Answer { get; init; } = "";

    /// <summary>Platzhalter → Original, nur für den Bildschirm des Bearbeiters; nie im Log.</summary>
    public IReadOnlyDictionary<string, string> Originals { get; init; } = new Dictionary<string, string>();
}

/// <summary>
/// KI-Antwort zurückwandeln (Phase 11): Platzhalter → Originalwerte, nur für Operatoren.
/// Das Dokument wird — falls nicht angegeben — am Code des ersten Platzhalters erkannt (<c>[Person 1 · K7Q2]</c> → K7Q2);
/// alle anderen müssen zum selben Dokument gehören und genau so im Tresor stehen (prüft die TokenEngine). Jede Rückwandlung und jeder Fehlversuch steht im Audit-Log,
/// nur mit Anzahl, nie mit Inhalt. Ohne Audit-Eintrag kein Text.
/// Seit Phase 13 werden von der KI veränderte Platzhalter zuerst repariert (<see cref="Core.Engines.ITokenEngine.RepairPlaceholdersAsync"/>).
/// </summary>
public sealed class DetokenizeUseCase : IDetokenizeUseCase
{
    public async Task<DetokenizationResult> ExecuteAsync(string aiAnswer, Guid? documentId, IUserSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(aiAnswer);
        ArgumentNullException.ThrowIfNull(session);
        var user = session.User.UserName;
        if (session.User.Role != UserRole.Operator)
        {
            await session.Audit.AppendAsync(AuditEventType.AccessDenied, user, documentId, $"Aktion=Zurückwandeln; Rolle={session.User.Role}", cancellationToken);
            throw new UnauthorizedAccessException("Nur ein Operator darf KI-Antworten zurückwandeln.");
        }

        var repair = await session.Tokens.RepairPlaceholdersAsync(aiAnswer, documentId, cancellationToken);
        aiAnswer = repair.Text;
        var placeholders = PlaceholderFormat.Canonical.Matches(aiAnswer).Select(m => m.Value).Distinct(StringComparer.Ordinal).ToList();
        if (placeholders.Count == 0 && documentId is null)
        {
            // Phase 15b: Die KI hat alle Codes entfernt ([Person 1]) — ohne Dokument nie raten, sondern fragen.
            if (repair.CodesMissing)
                await FailAsync(session, "Kennungen fehlen", new TokenVerificationException(
                    "Die KI hat die Kennungen entfernt — bitte das Dokument auswählen.", VerificationFailure.CodesMissing));
            try
            {
                // Kein gültiger Platzhalter: Die Engine prüft nur noch auf Reste ([Person 1 · K7, [Persona 1 · K7Q2]) — das leere
                // Dokument passt zu keinem Eintrag, ein Originalwert kann darum nie eingesetzt werden.
                await session.Tokens.DetokenizeAsync(aiAnswer, Guid.Empty, session.User.Role, cancellationToken);
            }
            catch (TokenVerificationException ex)
            {
                await FailAsync(session, "beschädigte Platzhalter", new TokenVerificationException(
                    "Der Text enthält beschädigte Platzhalter — Rückwandlung abgebrochen.", ex.Kind, ex.Excerpt));
            }
            return new DetokenizationResult(null, aiAnswer, 0) { Answer = aiAnswer };
        }

        try
        {
            var document = documentId;
            if (document is null && PlaceholderFormat.TryParse(placeholders[0], out _, out _, out var code))
                document = await session.Vault.FindDocumentByCodeAsync(code, cancellationToken);
            if (document is not { } id)
                throw new TokenVerificationException("Unbekannter Platzhalter — Rückwandlung abgebrochen.", VerificationFailure.Unknown, placeholders[0]);

            var text = await session.Tokens.DetokenizeAsync(aiAnswer, id, session.User.Role, cancellationToken);
            var details = repair.Repaired == 0 ? $"Platzhalter={placeholders.Count}" : $"Platzhalter={placeholders.Count}; Repariert={repair.Repaired}";
            await session.Audit.AppendAsync(AuditEventType.TokenRetrieved, user, id, details, cancellationToken);
            var originals = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var placeholder in placeholders)
            {
                if (await session.Vault.RetrieveTokenAsync(placeholder, cancellationToken) is { } entry)
                    originals[placeholder] = entry.OriginalValue;
            }
            return new DetokenizationResult(id, text, placeholders.Count, repair.Repaired) { Answer = aiAnswer, Originals = originals };
        }
        catch (TokenVerificationException)
        {
            await session.Audit.AppendAsync(AuditEventType.TokenVerificationFailed, user, documentId, "Grund=ungültiger Platzhalter", CancellationToken.None);
            throw;
        }
    }

    private static async Task FailAsync(IUserSession session, string reason, TokenVerificationException error)
    {
        await session.Audit.AppendAsync(AuditEventType.TokenVerificationFailed, session.User.UserName, null, $"Grund={reason}", CancellationToken.None);
        throw error;
    }
}
