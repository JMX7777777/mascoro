using Mascoro.UI;
using Mascoro.UI.Tests;
using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace Mascoro.UI.Tests;

/// <summary>Startet die echte Mascoro-App-Klasse, aber ohne Bildschirm (Headless). Mit Skia, damit Bilder (Symbole, Bildschirmfotos) wirklich gezeichnet werden.</summary>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
