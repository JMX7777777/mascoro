using System.Diagnostics;
using FluentAssertions;

namespace Mascoro.UI.SmokeTests;

/// <summary>Baut die echte App für Tests, die sie als eigenen Prozess starten (Rauchtest, Leser-Test).</summary>
internal static class AppBuild
{
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(5);

    /// <summary>Zwei Builds gleichzeitig schreiben in dieselben obj-Ordner und sperren sich gegenseitig (Rauch- und Leser-Test).</summary>
    private static readonly SemaphoreSlim OneBuildAtATime = new(1, 1);

    /// <summary>Baut Mascoro.UI in <paramref name="outputDir"/> und liefert die Programmdatei.</summary>
    public static async Task<string> BuildAsync(string outputDir)
    {
        await OneBuildAtATime.WaitAsync();
        try
        {
            return await BuildOnceAsync(outputDir);
        }
        finally
        {
            OneBuildAtATime.Release();
        }
    }

    private static async Task<string> BuildOnceAsync(string outputDir)
    {
        var project = Path.Combine(FindRepositoryRoot(), "src", "Mascoro.UI", "Mascoro.UI.csproj");
        var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";

        var build = new ProcessStartInfo(dotnet)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        // Ohne dauerhafte Build-Helfer (Node-Reuse/Build-Server): Diese erben sonst die umgeleitete Ausgabe,
        // halten sie offen, und das Lesen der Ausgabe wartet ewig (beobachtet unter Windows und Linux).
        foreach (var arg in new[] { "build", project, "-c", "Debug", "-o", outputDir, "-nologo", "-v", "q",
                                    "--disable-build-servers", "-nodeReuse:false" })
            build.ArgumentList.Add(arg);
        build.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        build.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";

        using var process = Process.Start(build)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using (var timeout = new CancellationTokenSource(BuildTimeout))
        {
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw new TimeoutException($"Build von Mascoro.UI dauerte länger als {BuildTimeout.TotalMinutes} Minuten.");
            }
        }

        process.ExitCode.Should().Be(0, "Mascoro.UI muss bauen:\n{0}\n{1}", await output, await errors);

        // Windows: Mascoro.UI.exe — macOS/Linux: Mascoro.UI (ohne Endung)
        var exe = Path.Combine(outputDir, OperatingSystem.IsWindows() ? "Mascoro.UI.exe" : "Mascoro.UI");
        File.Exists(exe).Should().BeTrue("der Build muss eine startbare Mascoro.UI-Programmdatei erzeugen");
        return exe;
    }

    public static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Mascoro.sln")))
                return dir.FullName;
        }
        throw new InvalidOperationException("Mascoro.sln nicht gefunden.");
    }
}
