namespace Mascoro.Infrastructure.Files.Isolation;

/// <summary>
/// Womit der abgeschottete Leser gestartet wird. In der App ist das Mascoro selbst mit <see cref="FileReaderHost.Argument"/> —
/// so muss kein zusätzliches Programm in den Installern mitgeliefert werden. Die Befehlszeile enthält nie einen Pfad
/// oder Dateinamen des Dokuments.
/// </summary>
public sealed record ReaderCommand(string FileName, IReadOnlyList<string> Arguments)
{
    /// <summary>Das laufende Programm als Leser (Mascoro.exe bzw. Mascoro unter macOS/Linux).</summary>
    public static ReaderCommand ForCurrentProcess() =>
        new(Environment.ProcessPath ?? throw new InvalidOperationException("Der Programmpfad ist nicht bekannt."),
            [FileReaderHost.Argument]);
}
