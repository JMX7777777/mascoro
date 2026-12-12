namespace Mascoro.Infrastructure.Ocr;

/// <summary>
/// Findet das Tesseract-Programm: eingestellter Pfad → mitgeliefert (Installer, Phase 15f) → Suchpfad (PATH) → übliche Installationsorte je System.
/// Ein eingestellter, aber fehlender Pfad wird nie durch eine andere Installation ersetzt.
/// Relative Einträge im Suchpfad („.“) werden ignoriert — sie würden ein Programm aus dem aktuellen Ordner starten.
/// </summary>
internal static class TesseractLocator
{
    private static string ExecutableName => OperatingSystem.IsWindows() ? "tesseract.exe" : "tesseract";

    public static string? Find(string? configured) =>
        Find(configured, Environment.GetEnvironmentVariable("PATH"), WellKnownLocations(), File.Exists, BundledPath(AppContext.BaseDirectory));

    public static string? Find(string? configured, string? pathVariable, IEnumerable<string> wellKnown, Func<string, bool> exists, string? bundled = null)
    {
        if (configured is not null)
            return Path.IsPathFullyQualified(configured) && exists(configured) ? configured : null;
        if (bundled is not null && exists(bundled))
            return bundled;

        foreach (var directory in (pathVariable ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Path.IsPathFullyQualified(directory))
                continue;
            var candidate = Path.Combine(directory, ExecutableName);
            if (exists(candidate))
                return candidate;
        }

        return wellKnown.FirstOrDefault(exists);
    }

    /// <summary>Mitgeliefertes Tesseract: Ordner „tesseract“ neben dem Programm.</summary>
    public static string BundledPath(string baseDirectory) => Path.Combine(baseDirectory, "tesseract", ExecutableName);

    /// <summary>Sprachdaten: eingestellt → Ordner „tessdata“ neben dem Programm → <c>null</c> (Tesseract sucht selbst).</summary>
    public static string? TessdataFor(string executable, string? configured, Func<string, bool> directoryExists)
    {
        if (configured is not null)
            return configured;
        var next = Path.Combine(Path.GetDirectoryName(executable) ?? "", "tessdata");
        return directoryExists(next) ? next : null;
    }

    public static IReadOnlyList<string> WellKnownLocations()
    {
        if (OperatingSystem.IsWindows())
        {
            return new[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
                }
                .Where(root => !string.IsNullOrEmpty(root))
                .Select(root => Path.Combine(root, "Tesseract-OCR", "tesseract.exe"))
                .Distinct()
                .ToArray();
        }

        return OperatingSystem.IsMacOS()
            ? ["/opt/homebrew/bin/tesseract", "/usr/local/bin/tesseract", "/opt/local/bin/tesseract"]
            : ["/usr/bin/tesseract", "/usr/local/bin/tesseract", "/snap/bin/tesseract"];
    }
}
