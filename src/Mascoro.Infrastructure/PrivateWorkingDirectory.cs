namespace Mascoro.Infrastructure;

/// <summary>
/// Eigener Arbeitsordner pro Vorgang für Zwischendateien mit Klartext. Unter Linux/macOS mit Rechten 700 (nur der
/// eigene Benutzer); unter Windows liegt der Temp-Ordner im Benutzerprofil.
/// </summary>
internal static class PrivateWorkingDirectory
{
    /// <param name="root">Nur für Tests: Ort der Arbeitsordner (Standard: System-Temp).</param>
    public static DirectoryInfo Create(string? root)
    {
        if (root is null)
            return Directory.CreateTempSubdirectory("mascoro-");

        var path = Path.Combine(root, "mascoro-" + Guid.NewGuid().ToString("N"));
        return OperatingSystem.IsWindows()
            ? Directory.CreateDirectory(path)
            : Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    public static void TryDelete(DirectoryInfo directory)
    {
        try { directory.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
