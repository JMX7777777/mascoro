namespace Mascoro.Core.Domain;

/// <summary>
/// Ergebnis einer Anonymisierungs-Pipeline.
/// Fail-Closed: Bei Fehlern ist <see cref="Document"/> immer <c>null</c>.
/// Erfolgreiche Ergebnisse haben immer ein Document und leere Errors-Liste.
/// </summary>
public sealed record ProcessingResult
{
    /// <summary>Gibt an, ob die Verarbeitung erfolgreich war.</summary>
    public bool IsSuccess { get; }

    /// <summary>Verarbeitetes Dokument — nur gesetzt wenn <see cref="IsSuccess"/> true ist.</summary>
    public Document? Document { get; }

    /// <summary>Fehlermeldungen — niemals Klartextdaten oder personenbezogene Informationen.</summary>
    public IReadOnlyList<string> Errors { get; }

    private ProcessingResult(bool isSuccess, Document? document, IReadOnlyList<string> errors)
    {
        IsSuccess = isSuccess;
        Document = document;
        Errors = errors;
    }

    /// <summary>Erstellt ein erfolgreiches Ergebnis.</summary>
    public static ProcessingResult Success(Document document)
        => new(true, document ?? throw new ArgumentNullException(nameof(document)), Array.Empty<string>());

    /// <summary>Erstellt ein fehlgeschlagenes Ergebnis. Document ist immer null (Fail-Closed).</summary>
    public static ProcessingResult Failure(params string[] errors)
        => new(false, null, errors ?? Array.Empty<string>());
}
