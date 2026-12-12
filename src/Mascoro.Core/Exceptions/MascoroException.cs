namespace Mascoro.Core.Exceptions;

/// <summary>
/// Basis-Exception für alle Mascoro-spezifischen Fehler.
/// Garantiert: Keine personenbezogenen Daten in Message oder InnerException.Message.
/// </summary>
public abstract class MascoroException : Exception
{
    protected MascoroException(string message) : base(message) { }
    protected MascoroException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Ausgelöst wenn die Anonymisierungs-Pipeline fehlschlägt (Fail-Closed Prinzip).
/// Nach dieser Exception: Kein Dokument wird weitergegeben.
/// </summary>
public sealed class AnonymizationPipelineException : MascoroException
{
    public AnonymizationPipelineException(string message) : base(message) { }
    public AnonymizationPipelineException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>
/// Ausgelöst wenn der Vault nicht geöffnet werden kann (falsches Passwort / korrumpiert).
/// </summary>
public sealed class VaultException : MascoroException
{
    public VaultException(string message) : base(message) { }
    public VaultException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>Warum eine Rückwandlung abgebrochen wurde (Phase 15c) — die Oberfläche erklärt jede Art in Alltagssprache.</summary>
public enum VerificationFailure
{
    /// <summary>Beschädigter Platzhalter oder veränderter Tresor-Eintrag.</summary>
    Damaged,

    /// <summary>Platzhalter im richtigen Format, aber nicht im Tresor (erfunden oder verändert).</summary>
    Unknown,

    /// <summary>Platzhalter gehört zu einem anderen Dokument.</summary>
    OtherDocument,

    /// <summary>Die KI hat die Kennungen entfernt ([Person 1]) und kein Dokument ist gewählt.</summary>
    CodesMissing,
}

/// <summary>
/// Ausgelöst wenn ein Token nicht im Vault gefunden oder verifiziert werden kann. <see cref="Message"/> bleibt technisch (Log, Tests);
/// <see cref="Kind"/> und <see cref="Excerpt"/> (die betroffene Stelle der KI-Antwort, nie ein Original) sind für die Oberfläche.
/// </summary>
public sealed class TokenVerificationException : MascoroException
{
    public TokenVerificationException(string message, VerificationFailure kind = VerificationFailure.Damaged, string? excerpt = null) : base(message)
    {
        Kind = kind;
        Excerpt = excerpt;
    }

    public TokenVerificationException(string message, Exception inner) : base(message, inner) { }

    public VerificationFailure Kind { get; }

    public string? Excerpt { get; }
}

/// <summary>
/// Ausgelöst wenn der AttackSimulator ein inakzeptables Risiko erkennt (KRITIS-Schwellenwert überschritten).
/// </summary>
public sealed class RiskThresholdExceededException : MascoroException
{
    public double ActualScore { get; }
    public double RequiredThreshold { get; }

    public RiskThresholdExceededException(double actualScore, double requiredThreshold)
        : base($"Restrisiko {actualScore:P1} überschreitet das zulässige Restrisiko {requiredThreshold:P1}. Verarbeitung abgebrochen.")
    {
        ActualScore = actualScore;
        RequiredThreshold = requiredThreshold;
    }
}

/// <summary>
/// Ausgelöst wenn eine DSGVO-Policy-Verletzung erkannt wird.
/// </summary>
public sealed class DsgvoPolicyViolationException : MascoroException
{
    public DsgvoPolicyViolationException(string message) : base(message) { }
    public DsgvoPolicyViolationException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>
/// Ausgelöst wenn eine DVGW-Regelwerk-Verletzung erkannt wird (G/W/GW-spezifisch).
/// </summary>
public sealed class DvgwRuleViolationException : MascoroException
{
    public string RuleCode { get; }

    public DvgwRuleViolationException(string ruleCode, string message)
        : base($"[{ruleCode}] {message}")
    {
        RuleCode = ruleCode;
    }
}

/// <summary>
/// Ausgelöst wenn eine Datei nicht gelesen oder bereinigt werden kann (FileEngine, MetaSanitizer).
/// Die Meldung nennt nur Format und Grund — niemals Dateipfad oder Inhalt (Pfade enthalten oft Namen).
/// Bewusst ohne InnerException: deren Meldungen enthalten häufig den Pfad.
/// </summary>
public sealed class DocumentProcessingException : MascoroException
{
    public DocumentProcessingException(string message) : base(message) { }
}
