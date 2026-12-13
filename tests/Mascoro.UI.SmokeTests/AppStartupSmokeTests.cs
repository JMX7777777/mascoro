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

    private Task<string> BuildAppAsync() => AppBuild.BuildAsync(_outputDir);
}
