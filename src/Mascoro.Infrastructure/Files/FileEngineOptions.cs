namespace Mascoro.Infrastructure.Files;

/// <summary>
/// Grenzen gegen präparierte oder riesige Dateien (threat-model.md D-02).
/// Werte ≤ 0 werden abgelehnt, damit kein Limit versehentlich abgeschaltet wird.
/// </summary>
public sealed class FileEngineOptions
{
    private readonly long _maxFileSizeBytes = 100L * 1024 * 1024;
    private readonly long _maxUncompressedBytes = 512L * 1024 * 1024;
    private readonly int _maxExtractedCharacters = 20_000_000;

    /// <summary>Maximale Dateigröße auf der Platte (Standard 100 MiB).</summary>
    public long MaxFileSizeBytes
    {
        get => _maxFileSizeBytes;
        init => _maxFileSizeBytes = Positive(value);
    }

    /// <summary>Maximale entpackte Größe von Office-Dateien (ZIP) — Schutz vor „ZIP-Bomben“ (Standard 512 MiB).</summary>
    public long MaxUncompressedBytes
    {
        get => _maxUncompressedBytes;
        init => _maxUncompressedBytes = Positive(value);
    }

    /// <summary>Maximale Länge des extrahierten Texts in Zeichen (Standard 20 Mio.).</summary>
    public int MaxExtractedCharacters
    {
        get => _maxExtractedCharacters;
        init => _maxExtractedCharacters = (int)Positive(value);
    }

    private static long Positive(long value, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        value > 0 ? value : throw new ArgumentOutOfRangeException(name, value, "Grenzwert muss größer als 0 sein.");
}
