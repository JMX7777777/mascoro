using FluentAssertions;
using Mascoro.Application.Common;
using Mascoro.Application.Packages;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Xunit;

namespace Mascoro.Core.Tests.Application.Packages;

/// <summary>
/// Phase 15e — wer darf was: Pakete an/aus und einspielen nur Admin; eigene Begriffe Admin und Bearbeiter; Leser nichts.
/// Jede Änderung steht im Protokoll, ohne die Begriffe selbst.
/// </summary>
public sealed class DetectionSettingsUseCaseTests
{
    private const string Imported = """
        { "id": "steuerbuero", "name": "Steuerbüro", "version": "1.2", "description": "",
          "entries": [ { "label": "Mandant", "kind": "pattern", "pattern": "M-\\d{6}" } ], "neverRedact": [] }
        """;

    private readonly PipelineFakes _f = new();
    private readonly DetectionSettingsUseCase _useCase = new();

    private PipelineFakes As(UserRole role)
    {
        _f.User = new CurrentUser(role switch { UserRole.Admin => "admin.krause", UserRole.Operator => "op.yilmaz", _ => "leser.a" }, role);
        _f.Detection.Allowed = role != UserRole.Viewer;
        _f.Detection.Current = DetectionSettings.Empty;
        return _f;
    }

    [Fact]
    public async Task Admin_switches_packages_and_it_is_logged()
    {
        var admin = As(UserRole.Admin);

        await _useCase.SetPackageEnabledAsync(admin, "kanzlei", true);
        await _useCase.SetPackageEnabledAsync(admin, "kanzlei", false);
        await _useCase.SetPackageEnabledAsync(admin, "gas-wasser", true);

        _f.Detection.Current.EnabledPackages.Should().Equal("gas-wasser");
        _f.Audit.Where(a => a.EventType == AuditEventType.ConfigurationChanged).Select(a => a.Details)
            .Should().Equal("Paket=kanzlei; an", "Paket=kanzlei; aus", "Paket=gas-wasser; an");
    }

    [Fact]
    public async Task Admin_imports_a_package_which_is_switched_on()
    {
        var admin = As(UserRole.Admin);

        await _useCase.ImportAsync(admin, Imported);

        _f.Detection.Current.ImportedPackages.Should().ContainSingle(p => p.Id == "steuerbuero");
        _f.Detection.Current.EnabledPackages.Should().Contain("steuerbuero");
        _f.Audit.Should().Contain(a => a.Details == "Paket=steuerbuero; eingespielt; Version=1.2");
    }

    [Fact]
    public async Task Importing_again_replaces_the_older_version()
    {
        var admin = As(UserRole.Admin);
        await _useCase.ImportAsync(admin, Imported);

        await _useCase.ImportAsync(admin, Imported.Replace("1.2", "1.3", StringComparison.Ordinal));

        _f.Detection.Current.ImportedPackages.Should().ContainSingle().Which.Version.Should().Be("1.3");
        _f.Detection.Current.EnabledPackages.Should().ContainSingle(id => id == "steuerbuero");
    }

    [Theory]
    [InlineData(UserRole.Operator)]
    [InlineData(UserRole.Viewer)]
    public async Task Only_admin_switches_and_imports(UserRole role)
    {
        var session = As(role);

        await FluentActions.Awaiting(() => _useCase.SetPackageEnabledAsync(session, "kanzlei", true)).Should().ThrowAsync<UnauthorizedAccessException>();
        await FluentActions.Awaiting(() => _useCase.ImportAsync(session, Imported)).Should().ThrowAsync<UnauthorizedAccessException>();

        _f.Detection.Saves.Should().Be(0);
        _f.Audit.Count(a => a.EventType == AuditEventType.AccessDenied).Should().Be(2);
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Operator)]
    public async Task Admin_and_operator_edit_own_terms_without_values_in_the_log(UserRole role)
    {
        var session = As(role);

        await _useCase.AddOwnTermAsync(session, PackageEntry.Words("Projekt", "Sonnenhof"));
        await _useCase.AddOwnTermAsync(session, PackageEntry.ForPattern("Auftrag", @"AU-\d{5}"));
        await _useCase.RemoveOwnTermAsync(session, 0);

        _f.Detection.Current.OwnTerms.Should().ContainSingle().Which.Label.Should().Be("Auftrag");
        var details = _f.Audit.Where(a => a.EventType == AuditEventType.ConfigurationChanged).Select(a => a.Details).ToList();
        details.Should().Equal("Eigene Begriffe: +1 Wortliste", "Eigene Begriffe: +1 Muster", "Eigene Begriffe: -1");
        details.Should().NotContain(d => d.Contains("Sonnenhof") || d.Contains("AU-"));
    }

    [Fact]
    public async Task Viewer_cannot_read_or_edit()
    {
        var viewer = As(UserRole.Viewer);

        await FluentActions.Awaiting(() => _useCase.GetAsync(viewer)).Should().ThrowAsync<UnauthorizedAccessException>();
        await FluentActions.Awaiting(() => _useCase.AddOwnTermAsync(viewer, PackageEntry.Words("Projekt", "Sonnenhof"))).Should().ThrowAsync<UnauthorizedAccessException>();
        _f.Audit.Count(a => a.EventType == AuditEventType.AccessDenied).Should().Be(2);
    }

    [Fact]
    public async Task Invalid_own_term_is_rejected_and_nothing_is_saved()
    {
        var session = As(UserRole.Operator);

        await FluentActions.Awaiting(() => _useCase.AddOwnTermAsync(session, PackageEntry.ForPattern("Auftrag", @"\d*")))
            .Should().ThrowAsync<ArgumentException>();

        _f.Detection.Saves.Should().Be(0);
        _f.Audit.Should().BeEmpty();
    }

    [Fact]
    public async Task Unknown_package_cannot_be_switched_on()
    {
        await FluentActions.Awaiting(() => _useCase.SetPackageEnabledAsync(As(UserRole.Admin), "gibt-es-nicht", true))
            .Should().ThrowAsync<ArgumentException>();
    }
}
