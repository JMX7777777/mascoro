using Mascoro.Core.Engines;
using Mascoro.Infrastructure.Detection;
using Mascoro.Infrastructure.Files;
using Mascoro.Infrastructure.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Mascoro.Infrastructure.Extensions;

/// <summary>
/// DI-Registrierung für den Infrastructure-Layer.
/// Registriert: Logging-Dekoratoren, Datei-Lesen und Metadaten-Bereinigung (Phase 4), DSGVO-/DVGW-Erkennung (Phase 5).
/// Muss nach <c>AddMascoroApplication()</c> aufgerufen werden.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registriert alle Infrastructure-Dienste.
    /// Ersetzt Standard-ILogger durch <see cref="SecureLogger{T}"/> (PII-Filter).
    /// </summary>
    public static IServiceCollection AddMascoroInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // SecureLogger<T> als Dekorator über den Standard-ILogger<T>
        // Erfordert, dass AddLogging() bereits aufgerufen wurde.
        services.TryAddSingleton(typeof(ILogger<>), typeof(SecureLogger<>));

        // Phase 4: Dateien lesen + Metadaten entfernen (zustandslos → Singleton). Grenzen gegen präparierte Dateien.
        services.TryAddSingleton(new FileEngineOptions());
        // Phase 18: gelesen wird nur im abgeschotteten Leser (Mascoro startet sich dafür selbst) — kein Rückfall aufs Hauptprogramm.
        services.TryAddSingleton(new Files.Isolation.ReaderLimits());
        services.TryAddSingleton(_ => Files.Isolation.ReaderCommand.ForCurrentProcess());
        services.TryAddSingleton(sp => new Files.Isolation.IsolatedReader(
            sp.GetRequiredService<Files.Isolation.ReaderCommand>(), sp.GetRequiredService<Files.Isolation.ReaderLimits>()));
        services.TryAddSingleton<IFileEngine>(sp => new Files.Isolation.IsolatedFileEngine(
            sp.GetRequiredService<Files.Isolation.IsolatedReader>(), sp.GetRequiredService<FileEngineOptions>()));
        services.TryAddSingleton<IMetaSanitizer>(sp => new MetaSanitizer(sp.GetRequiredService<FileEngineOptions>()));
        services.TryAddSingleton(new Ocr.OcrOptions());
        services.TryAddSingleton<IOcrEngine>(sp => new Ocr.TesseractOcrEngine(
            sp.GetRequiredService<Ocr.OcrOptions>(), sp.GetRequiredService<Files.Isolation.IsolatedReader>()));
        // KI-Erkennung (Phase 8): Modell wird beim ersten Aufruf geprüft und geladen, beim Beenden freigegeben.
        services.TryAddSingleton(new Semantic.SemanticOptions());
        services.TryAddSingleton<ISemanticPrivacyEngine>(sp => new Semantic.SemanticPrivacyEngine(sp.GetRequiredService<Semantic.SemanticOptions>()));

        // Phase 5: Erkennung personenbezogener Daten und DVGW-Betriebsdaten (zustandslos → Singleton).
        services.TryAddSingleton<IDsgvoEngine, DsgvoEngine>();
        services.TryAddSingleton<IDvgwEngine, DvgwEngine>();

        // Phase 15c: Geräte-Einstellungen (Stil), schon vor der Anmeldung lesbar.
        services.TryAddSingleton<Mascoro.Application.Settings.IAppSettingsStore>(_ => new Settings.JsonAppSettingsStore());

        // Repositories werden in Phase 2 registriert:
        // services.AddSingleton<IVaultRepository, SqliteVaultRepository>();
        // services.AddSingleton<IAuditRepository, SqliteAuditRepository>();
        // services.AddSingleton<IPolicyRepository, SqlitePolicyRepository>();

        return services;
    }
}
