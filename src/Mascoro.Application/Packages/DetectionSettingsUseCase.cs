using System.Globalization;
using Mascoro.Application.Audit;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;

namespace Mascoro.Application.Packages;

/// <summary>Branchenpakete und eigene Begriffe verwalten (Phase 15e).</summary>
public interface IDetectionSettingsUseCase
{
    /// <summary>Admin und Operator.</summary>
    Task<DetectionSettings> GetAsync(IUserSession session, CancellationToken cancellationToken = default);

    /// <summary>Nur Admin.</summary>
    Task SetPackageEnabledAsync(IUserSession session, string packageId, bool enabled, CancellationToken cancellationToken = default);

    /// <summary>Nur Admin: Paket aus einer Datei einspielen (geprüft, danach eingeschaltet; gleiche Kennung ersetzt die alte Fassung).</summary>
    Task<DetectionPackage> ImportAsync(IUserSession session, string json, CancellationToken cancellationToken = default);

    /// <summary>Admin und Operator.</summary>
    Task AddOwnTermAsync(IUserSession session, PackageEntry entry, CancellationToken cancellationToken = default);

    /// <summary>Admin und Operator.</summary>
    Task RemoveOwnTermAsync(IUserSession session, int index, CancellationToken cancellationToken = default);
}

/// <summary>
/// Rechte (Spec §5.4): Pakete an/aus und einspielen nur Admin; eigene Begriffe Admin und Operator (*Claudes Wahl*: Bearbeiter kennen
/// die Branchenbegriffe am besten); Leser nichts. Jede Änderung → Audit <see cref="AuditEventType.ConfigurationChanged"/>, nur mit
/// Paketkennung bzw. Anzahl, nie mit Wörtern oder Mustern.
/// </summary>
public sealed class DetectionSettingsUseCase : IDetectionSettingsUseCase
{
    public async Task<DetectionSettings> GetAsync(IUserSession session, CancellationToken cancellationToken = default)
    {
        await RequireEditorAsync(session, "Erkennung ansehen", cancellationToken);
        return await session.DetectionSettings.LoadAsync(cancellationToken);
    }

    public async Task SetPackageEnabledAsync(IUserSession session, string packageId, bool enabled, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        await AuditLogUseCase.RequireAsync(session, UserRole.Admin, "Branchenpaket schalten", cancellationToken);
        var settings = await session.DetectionSettings.LoadAsync(cancellationToken);
        if (!settings.AllPackages.Any(p => p.Id == packageId))
            throw new ArgumentException("Dieses Paket gibt es nicht.");
        var enabledPackages = settings.EnabledPackages.Where(id => id != packageId).ToList();
        if (enabled)
            enabledPackages.Add(packageId);
        await SaveAsync(session, settings with { EnabledPackages = enabledPackages }, $"Paket={packageId}; {(enabled ? "an" : "aus")}", cancellationToken);
    }

    public async Task<DetectionPackage> ImportAsync(IUserSession session, string json, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        await AuditLogUseCase.RequireAsync(session, UserRole.Admin, "Branchenpaket einspielen", cancellationToken);
        var package = PackageValidator.Parse(json);
        var settings = await session.DetectionSettings.LoadAsync(cancellationToken);
        var updated = settings with
        {
            ImportedPackages = [.. settings.ImportedPackages.Where(p => p.Id != package.Id), package],
            EnabledPackages = [.. settings.EnabledPackages.Where(id => id != package.Id), package.Id],
        };
        await SaveAsync(session, updated, $"Paket={package.Id}; eingespielt; Version={package.Version}", cancellationToken);
        return package;
    }

    public async Task AddOwnTermAsync(IUserSession session, PackageEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await RequireEditorAsync(session, "Eigene Begriffe ändern", cancellationToken);
        PackageValidator.ValidateEntry(entry);
        var settings = await session.DetectionSettings.LoadAsync(cancellationToken);
        await SaveAsync(session, settings with { OwnTerms = [.. settings.OwnTerms, entry] },
            $"Eigene Begriffe: +1 {(entry.Kind == PackageEntryKind.Pattern ? "Muster" : "Wortliste")}", cancellationToken);
    }

    public async Task RemoveOwnTermAsync(IUserSession session, int index, CancellationToken cancellationToken = default)
    {
        await RequireEditorAsync(session, "Eigene Begriffe ändern", cancellationToken);
        var settings = await session.DetectionSettings.LoadAsync(cancellationToken);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, settings.OwnTerms.Count);
        await SaveAsync(session, settings with { OwnTerms = settings.OwnTerms.Where((_, i) => i != index).ToList() }, "Eigene Begriffe: -1", cancellationToken);
    }

    private static async Task SaveAsync(IUserSession session, DetectionSettings settings, string details, CancellationToken cancellationToken)
    {
        await session.DetectionSettings.SaveAsync(settings, cancellationToken);
        await session.Audit.AppendAsync(AuditEventType.ConfigurationChanged, session.User.UserName, null, details, cancellationToken);
    }

    private static async Task RequireEditorAsync(IUserSession session, string action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.User.Role is UserRole.Admin or UserRole.Operator)
            return;
        await session.Audit.AppendAsync(AuditEventType.AccessDenied, session.User.UserName, null,
            string.Create(CultureInfo.InvariantCulture, $"Aktion={action}; Rolle={session.User.Role}"), cancellationToken);
        throw new UnauthorizedAccessException($"Diese Rolle darf nicht: {action}.");
    }
}
