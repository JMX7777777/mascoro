namespace Mascoro.Infrastructure.Semantic;

/// <summary>Einstellungen der KI-Erkennung.</summary>
public sealed class SemanticOptions
{
    private readonly string? _modelDirectory;
    private readonly float _personThreshold = 0.70f;
    private readonly float _singleWordPersonThreshold = 0.95f;

    /// <summary>Ordner mit den Modelldateien; <c>null</c> = App-Datenordner des Benutzers. Nur absolute Pfade
    /// (ein relativer Pfad hinge vom aktuellen Ordner ab — dort könnte ein fremdes Modell liegen).</summary>
    public string? ModelDirectory
    {
        get => _modelDirectory;
        init => _modelDirectory = value is null || Path.IsPathFullyQualified(value)
            ? value
            : throw new ArgumentException("Der Modellordner muss ein vollständiger Pfad sein.", nameof(value));
    }

    /// <summary>Mindest-Sicherheit des Modells (0–1), ab der ein mehrteiliger Name („Anna Brazek“) als Person gilt.</summary>
    public float PersonThreshold
    {
        get => _personThreshold;
        init => _personThreshold = Probability(value);
    }

    /// <summary>Mindest-Sicherheit für ein einzelnes Wort („Lisa“) — höher, weil großgeschriebene Hauptwörter am
    /// Satzanfang („Rohrbruch“) sonst als Name gelten.</summary>
    public float SingleWordPersonThreshold
    {
        get => _singleWordPersonThreshold;
        init => _singleWordPersonThreshold = Probability(value);
    }

    private static float Probability(float value, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        value is > 0f and <= 1f ? value : throw new ArgumentOutOfRangeException(name);
}
