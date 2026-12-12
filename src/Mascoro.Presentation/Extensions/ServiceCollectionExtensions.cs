using Mascoro.Presentation.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Mascoro.Presentation.Extensions;

/// <summary>
/// DI-Registrierung für die Presentation-Schicht (ViewModels).
/// Muss nach <c>AddMascoroSecurity()</c> aufgerufen werden. Die Oberfläche registriert Datei-Auswahl, Zwischenablage und
/// Oberflächen-Thread <b>vorher</b>; ohne Oberfläche greifen einfache Ersatz-Dienste.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMascoroPresentation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IFileDialogService, NoFileDialog>();
        services.TryAddSingleton<IClipboardService, MemoryClipboard>();
        services.TryAddSingleton<IUiThread, ImmediateUiThread>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<Theming.IThemeService, Theming.MemoryThemeService>();
        services.TryAddSingleton<ILanguageService, MemoryLanguageService>();

        // Genau ein Hauptfenster → eine App-Wurzel (Anmeldung, Sitzung, automatische Sperre).
        services.AddSingleton<AppViewModel>();

        return services;
    }
}
