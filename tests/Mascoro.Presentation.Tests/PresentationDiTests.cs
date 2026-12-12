using Mascoro.Application.Extensions;
using Mascoro.Infrastructure.Extensions;
using Mascoro.Presentation;
using Mascoro.Presentation.Extensions;
using Mascoro.Security.Extensions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Mascoro.Presentation.Tests;

/// <summary>
/// RED: Die App baut ihren DI-Container in der Reihenfolge aus CLAUDE.md und hängt die Presentation-Schicht an.
/// </summary>
public class PresentationDiTests
{
    private static ServiceProvider BuildAppContainer()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();
        services.AddMascoroPresentation();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    [Fact]
    public void Full_app_container_resolves_the_app()
    {
        using var provider = BuildAppContainer();

        provider.GetService<AppViewModel>().Should().NotBeNull();
    }

    [Fact]
    public void App_is_a_single_instance_for_the_whole_app()
    {
        // Es gibt genau ein Hauptfenster — Anmeldung und Sperre dürfen nicht je Abruf neu beginnen.
        using var provider = BuildAppContainer();

        provider.GetRequiredService<AppViewModel>().Should().BeSameAs(provider.GetRequiredService<AppViewModel>());
    }
}
