namespace Mascoro.Infrastructure.Files.Isolation;

/// <summary>
/// Grenzen für den abgeschotteten Leser (Phase 18). Werte ≤ 0 werden abgelehnt, damit keine Grenze versehentlich abgeschaltet wird.
/// </summary>
public sealed class ReaderLimits
{
    private readonly TimeSpan _timeout = TimeSpan.FromMinutes(2);
    private readonly long _memoryLimitBytes = 1024L * 1024 * 1024;
    private readonly long _maxResponseBytes = 512L * 1024 * 1024;

    /// <summary>So lange darf das Lesen einer Datei dauern (Standard 2 Minuten); danach wird der Leser beendet.</summary>
    public TimeSpan Timeout
    {
        get => _timeout;
        init => _timeout = value > TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(Timeout), value, "Grenzwert muss größer als 0 sein.");
    }

    /// <summary>Obergrenze des verwalteten Speichers im Leser (Standard 1 GiB, über <c>DOTNET_GCHeapHardLimit</c>).</summary>
    public long MemoryLimitBytes
    {
        get => _memoryLimitBytes;
        init => _memoryLimitBytes = Positive(value);
    }

    /// <summary>Höchstgröße der Antwort (Standard 512 MiB) — mehr wird nicht gelesen.</summary>
    public long MaxResponseBytes
    {
        get => _maxResponseBytes;
        init => _maxResponseBytes = Positive(value);
    }

    private static long Positive(long value, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        value > 0 ? value : throw new ArgumentOutOfRangeException(name, value, "Grenzwert muss größer als 0 sein.");
}
