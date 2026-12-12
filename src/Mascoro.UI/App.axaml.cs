using Mascoro.Application.Extensions;
using Mascoro.Infrastructure.Extensions;
using Mascoro.Presentation;
using Mascoro.Presentation.Extensions;
using Mascoro.Presentation.Services;
using Mascoro.Security.Extensions;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;

namespace Mascoro.UI;

/// <summary>
/// Einstiegspunkt der Desktop-App (Windows, macOS, Linux). Baut den DI-Container in der vorgeschriebenen
/// Reihenfolge (CLAUDE.md „DI-Reihenfolge“) und öffnet das Hauptfenster.
/// </summary>
public partial class App : Avalonia.Application
{
    private ServiceProvider? _services;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        // Grundausstattung: Jede Ansicht findet ihre Pinsel, auch ohne geladenen Stil (z. B. in Fenstertests).
        Theming.ThemeService.Write(this, Mascoro.Presentation.Theming.Palettes.Light);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _services = BuildServices();
            // Gespeicherten Stil und gespeicherte Sprache anwenden, bevor das Fenster erscheint.
            _services.GetRequiredService<Mascoro.Presentation.Theming.IThemeService>();
            _services.GetRequiredService<ILanguageService>();
            desktop.MainWindow = new MainWindow { DataContext = _services.GetRequiredService<AppViewModel>() };
            desktop.Exit += (_, _) => _services.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// ValidateOnBuild: Fehlt eine Abhängigkeit, scheitert die App sofort beim Start (Fail-Closed)
    /// statt später mitten in der Verarbeitung.
    /// </summary>
    private ServiceProvider BuildServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();
        // Echte Datei-Auswahl/Zwischenablage — vor AddMascoroPresentation, das sonst Ersatz-Dienste einträgt.
        var ui = new AvaloniaUiServices();
        services.AddSingleton<IFileDialogService>(ui);
        services.AddSingleton<IClipboardService>(ui);
        services.AddSingleton<IUiThread>(ui);
        services.AddSingleton<Mascoro.Presentation.Theming.IThemeService>(sp =>
            new Theming.ThemeService(sp.GetRequiredService<Mascoro.Application.Settings.IAppSettingsStore>(), this));
        // Phase 16: Sprache — „Automatisch“ folgt der Sprache des Betriebssystems (vor dem ersten Umschalten gemerkt).
        var systemLanguage = System.Globalization.CultureInfo.CurrentUICulture;
        services.AddSingleton<ILanguageService>(sp =>
            new LanguageService(sp.GetRequiredService<Mascoro.Application.Settings.IAppSettingsStore>(), systemLanguage));
        services.AddMascoroPresentation();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
}
