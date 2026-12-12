using Mascoro.Application.Packages;
using Mascoro.Application.Repositories;

namespace Mascoro.Core.Tests.Application.Packages;

/// <summary>Paket-Einstellungen im Speicher; Rollen über <see cref="Allowed"/>, Prüfung wie der echte Speicher.</summary>
internal sealed class FakeDetectionSettings : IDetectionSettingsRepository
{
    public DetectionSettings Current { get; set; } = new([BuiltInPackages.GasWaterId], [], []);

    public bool Allowed { get; set; } = true;

    public int Saves { get; private set; }

    public Task<DetectionSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        Require();
        return Task.FromResult(Current);
    }

    public Task SaveAsync(DetectionSettings settings, CancellationToken cancellationToken = default)
    {
        Require();
        PackageValidator.ValidateSettings(settings);
        Current = settings;
        Saves++;
        return Task.CompletedTask;
    }

    private void Require()
    {
        if (!Allowed)
            throw new UnauthorizedAccessException("Diese Rolle besitzt keinen Schlüssel (Test).");
    }
}
