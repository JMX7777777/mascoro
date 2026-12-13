using Avalonia;
using Mascoro.Infrastructure.Files.Isolation;

namespace Mascoro.UI;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Phase 18: Mascoro startet sich selbst als abgeschotteten Datei-Leser — ohne Oberfläche, bevor Avalonia startet.
        if (args is [FileReaderHost.Argument])
            return FileReaderHost.Run(Console.OpenStandardInput(), Console.OpenStandardOutput());

        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont();
}
