using Mascoro.Application.Sessions;

namespace Mascoro.Application.Anonymization;

/// <summary>Dokument anonymisieren (Pipeline, Phase 10). Schnittstelle, damit die Oberfläche ohne echte Engines testbar ist.</summary>
public interface IAnonymizeDocumentUseCase
{
    Task<AnonymizationResult> ExecuteAsync(AnonymizationRequest request, IUserSession session, CancellationToken cancellationToken = default);
}

/// <summary>KI-Antwort zurückwandeln (Phase 11).</summary>
public interface IDetokenizeUseCase
{
    /// <param name="documentId"><c>null</c> = Dokument am ersten Platzhalter erkennen.</param>
    Task<DetokenizationResult> ExecuteAsync(string aiAnswer, Guid? documentId, IUserSession session, CancellationToken cancellationToken = default);
}
