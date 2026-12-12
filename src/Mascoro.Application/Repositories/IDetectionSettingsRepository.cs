using Mascoro.Application.Packages;

namespace Mascoro.Application.Repositories;

/// <summary>
/// Paket-Einstellungen und eigene Begriffe (Phase 15e) im Vault, signiert mit „config-mac“ (nur Admin und Operator besitzen ihn).
/// Fehlt die Signatur oder stimmt sie nicht → <see cref="Core.Exceptions.VaultException"/> (Manipulation, Fail-Closed).
/// Ohne Schlüssel (Viewer) → <see cref="UnauthorizedAccessException"/>.
/// </summary>
public interface IDetectionSettingsRepository
{
    Task<DetectionSettings> LoadAsync(CancellationToken cancellationToken = default);

    /// <exception cref="ArgumentException">Ungültige Einstellungen (unbekanntes Paket, ungültiger Eintrag).</exception>
    Task SaveAsync(DetectionSettings settings, CancellationToken cancellationToken = default);
}
