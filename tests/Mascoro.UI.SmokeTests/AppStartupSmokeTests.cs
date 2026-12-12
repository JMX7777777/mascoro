using System.Diagnostics;
using FluentAssertions;

namespace Mascoro.UI.SmokeTests;

/// <summary>
/// RED: Abnahmekriterium Masterplan-Phase 1 — „Anwendung startet fehlerfrei“.
/// Baut Mascoro.UI (Avalonia), startet die echte App und prüft, dass sie stabil läuft;
/// unter Windows zusätzlich, dass das Hauptfenster erscheint. Braucht eine grafische Sitzung.
/// Dauert beim ersten Lauf etwas länger (Build). Filter: <c>--filter Category=Smoke</c>.
/// </summary>
[Trait("Category", "Smoke")]
public sealed class AppStartupSmokeTests : IDisposable
{
    private static readonly TimeSpan WindowTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan SurvivalTime = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(5);

    private readonly string _outputDir = Path.Combine(Path.GetTempPath(), "mascoro-ui-smoke", Guid.NewGuid().ToString("N"));
    private Process? _app;

    public void Dispose()
    {
        if (_app is { HasExited: false })
        {
            _app.Kill(entireProcessTree: true);
            _app.WaitForExit(10_000);
        }
        _app?.Dispose();
        try { Directory.Delete(_outputDir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public async Task App_starts_shows_its_main_window_and_keeps_running()
    {
        var exe = await BuildAppAsync();

        _app = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = _outputDir })!;

        if (OperatingSystem.IsWindows())
        {
            // Unter Windows lässt sich das Fenster über das Betriebssystem prüfen.
            var stopwatch = Stopwatch.StartNew();
            while (_app.MainWindowHandle == IntPtr.Zero && !_app.HasExited && stopwatch.Elapsed < WindowTimeout)
            {
                await Task.Delay(250);
                _app.Refresh();
            }

            _app.HasExited.Should().BeFalse($"die App darf beim Start nicht abstürzen (Exitcode {(_app.HasExited ? _app.ExitCode : 0)})");
            _app.MainWindowHandle.Should().NotBe(IntPtr.Zero, "innerhalb von {0} s muss ein Hauptfenster erscheinen", WindowTimeout.TotalSeconds);
            _app.MainWindowTitle.Should().StartWith("Mascoro");
        }
        // Inhalt und Titel des Fensters prüfen die Headless-Tests (Mascoro.UI.Tests) auf jedem System;
        // hier zählt, dass die echte App startet und stabil läuft.

        await Task.Delay(SurvivalTime);
        _app.Refresh();
        _app.HasExited.Should().BeFalse("die App muss nach dem Start stabil weiterlaufen");
    }

    private async Task<string> BuildAppAsync()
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
        foreach (var arg in new[] { "build", project, "-c", "Debug", "-o", _outputDir, "-nologo", "-v", "q",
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
        var exe = Path.Combine(_outputDir, OperatingSystem.IsWindows() ? "Mascoro.UI.exe" : "Mascoro.UI");
        File.Exists(exe).Should().BeTrue("der Build muss eine startbare Mascoro.UI-Programmdatei erzeugen");
        return exe;
    }

    private static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Mascoro.sln")))
                return dir.FullName;
        }
        throw new InvalidOperationException("Mascoro.sln nicht gefunden.");
    }
}
