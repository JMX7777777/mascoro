using Mascoro.Application.Extensions;
using Mascoro.Core.Engines;
using Mascoro.Infrastructure.Detection;
using Mascoro.Infrastructure.Files;
using Mascoro.Infrastructure.Extensions;
using Mascoro.Infrastructure.Logging;
using Mascoro.Security.Extensions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Mascoro.Integration.Tests;

/// <summary>
/// RED: Integration-Test für vollständiges DI-Wiring.
/// Prüft, dass alle drei Extension-Methoden zusammenarbeiten.
/// validateOnBuild: true stellt sicher, dass keine ungelösten Abhängigkeiten existieren.
/// </summary>
public class DiContainerTests
{
    [Fact]
    public void AddMascoroApplication_registers_without_error()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        var act = () => services.AddMascoroApplication();

        act.Should().NotThrow();
    }

    [Fact]
    public void AddMascoroInfrastructure_registers_SecureLogger()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();

        var provider = services.BuildServiceProvider(validateScopes: true);

        // SecureLogger<T> muss über generischen ILogger<T> auflösbar sein
        var logger = provider.GetService<ILogger<DiContainerTests>>();
        logger.Should().NotBeNull();
    }

    [Fact]
    public void AddMascoroSecurity_registers_without_error()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();

        var act = () => services.AddMascoroSecurity();

        act.Should().NotThrow();
    }

    [Fact]
    public void Full_DI_stack_builds_without_missing_dependencies()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();

        // validateOnBuild: true löst InvalidOperationException aus wenn Services fehlen
        var act = () => services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        act.Should().NotThrow("Alle DI-Abhängigkeiten müssen vollständig registriert sein");
    }

    [Fact]
    public void No_in_process_file_engine_is_registered()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();

        // Kein Rückfall: Das Lesen im Hauptprogramm darf nirgends als Dienst eingetragen sein.
        services.Should().NotContain(d => d.ImplementationType == typeof(FileEngine) || d.ServiceType == typeof(FileEngine));
        services.Should().ContainSingle(d => d.ServiceType == typeof(Mascoro.Infrastructure.Files.Isolation.IsolatedReader));
    }

    [Fact]
    public void File_engine_and_meta_sanitizer_are_registered_as_singletons()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        provider.GetRequiredService<IFileEngine>().Should().BeOfType<Mascoro.Infrastructure.Files.Isolation.IsolatedFileEngine>(
                "Phase 18: Dateien werden nur im abgeschotteten Leser gelesen")
            .And.BeSameAs(provider.GetRequiredService<IFileEngine>());
        provider.GetRequiredService<IMetaSanitizer>().Should().BeOfType<MetaSanitizer>()
            .And.BeSameAs(provider.GetRequiredService<IMetaSanitizer>());
        provider.GetRequiredService<FileEngineOptions>().Should().NotBeNull();
    }

    [Fact]
    public void Dsgvo_and_dvgw_engines_are_registered_as_singletons()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        provider.GetRequiredService<IDsgvoEngine>().Should().BeOfType<DsgvoEngine>()
            .And.BeSameAs(provider.GetRequiredService<IDsgvoEngine>());
        provider.GetRequiredService<IDvgwEngine>().Should().BeOfType<DvgwEngine>()
            .And.BeSameAs(provider.GetRequiredService<IDvgwEngine>());
    }

    [Fact]
    public void Ocr_engine_is_registered_as_singleton_with_shared_options()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        provider.GetRequiredService<IOcrEngine>().Should().BeOfType<Mascoro.Infrastructure.Ocr.TesseractOcrEngine>()
            .And.BeSameAs(provider.GetRequiredService<IOcrEngine>());
        provider.GetRequiredService<Mascoro.Infrastructure.Ocr.OcrOptions>().Language.Should().Be("deu");
    }

    [Fact]
    public void Anonymisation_pipeline_is_registered_with_all_engines()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        provider.GetRequiredService<Mascoro.Application.Anonymization.AnonymizeDocumentUseCase>()
            .Should().BeSameAs(provider.GetRequiredService<Mascoro.Application.Anonymization.AnonymizeDocumentUseCase>());
    }

    [Fact]
    public void Sign_in_and_return_are_registered_with_the_vault_in_the_app_data_folder()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        provider.GetRequiredService<Mascoro.Application.Anonymization.IDetokenizeUseCase>().Should().BeOfType<Mascoro.Application.Anonymization.DetokenizeUseCase>();
        provider.GetRequiredService<Mascoro.Application.Anonymization.IAnonymizeDocumentUseCase>()
            .Should().BeSameAs(provider.GetRequiredService<Mascoro.Application.Anonymization.AnonymizeDocumentUseCase>());
        provider.GetRequiredService<Mascoro.Application.Sessions.IAuthenticationService>().Should()
            .BeOfType<Mascoro.Security.Sessions.VaultAuthenticationService>()
            .And.BeSameAs(provider.GetRequiredService<Mascoro.Application.Sessions.IAuthenticationService>());
        provider.GetRequiredService<Mascoro.Security.Sessions.VaultLocation>().Should().Be(Mascoro.Security.Sessions.VaultLocation.Default());
    }

    [Fact]
    public void Audit_view_and_kritis_report_are_registered()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        provider.GetRequiredService<Mascoro.Application.Audit.IAuditLogUseCase>().Should().BeOfType<Mascoro.Application.Audit.AuditLogUseCase>();
        provider.GetRequiredService<Mascoro.Application.Audit.IKritisReportUseCase>().Should().BeOfType<Mascoro.Application.Audit.KritisReportUseCase>()
            .And.BeSameAs(provider.GetRequiredService<Mascoro.Application.Audit.IKritisReportUseCase>());
    }

    [Fact]
    public void Recovery_and_history_retention_are_registered()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        provider.GetRequiredService<Mascoro.Core.Engines.IRecoveryEngine>().Should().BeOfType<Mascoro.Security.Recovery.VaultRecoveryEngine>();
        provider.GetRequiredService<Mascoro.Application.History.IHistoryRetentionUseCase>().Should().BeOfType<Mascoro.Application.History.HistoryRetentionUseCase>();
    }

    [Fact]
    public void Attack_simulator_is_registered_with_the_real_detection_engines()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        var simulator = provider.GetRequiredService<IAttackSimulator>();
        simulator.Should().BeOfType<Mascoro.Security.Attacks.AttackSimulator>().And.BeSameAs(provider.GetRequiredService<IAttackSimulator>());
        simulator.AttackPatternCount.Should().BeGreaterThanOrEqualTo(20);
    }

    [Fact]
    public async Task Semantic_engine_is_registered_as_singleton_and_disposed_with_the_container()
    {
        // Das Modell (≈ 180 MB) soll nur einmal geladen und beim Beenden freigegeben werden.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();

        ISemanticPrivacyEngine engine;
        using (var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }))
        {
            engine = provider.GetRequiredService<ISemanticPrivacyEngine>();
            engine.Should().BeOfType<Mascoro.Infrastructure.Semantic.SemanticPrivacyEngine>()
                .And.BeSameAs(provider.GetRequiredService<ISemanticPrivacyEngine>());
        }

        var act = () => engine.AssessRisksAsync(new Mascoro.Core.Domain.Document(Guid.CreateVersion7(), "/x.txt", "Text", []));
        await act.Should().ThrowAsync<ObjectDisposedException>();
    }
}
