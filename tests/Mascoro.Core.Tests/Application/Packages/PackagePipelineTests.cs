using FluentAssertions;
using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Application.Packages;
using Mascoro.Core.Exceptions;
using Xunit;

namespace Mascoro.Core.Tests.Application.Packages;

/// <summary>
/// Phase 15e: Der Schützen-Ablauf nutzt die Paket-Einstellungen aus dem Vault. Grundschutz immer; Gas &amp; Wasser nur, wenn an;
/// Paket-Einträge und eigene Begriffe mit ihrer Bezeichnung.
/// </summary>
public sealed class PackagePipelineTests
{
    private const string Report = "/daten/bericht.txt";
    private readonly PipelineFakes _f = new();

    public PackagePipelineTests()
    {
        _f.Files[Report] = "Prüfer Jonas Wennekamp an Station Nordtor, Akte 2 O 123/24, Projekt Sonnenhof.";
        _f.Persons.Add("Jonas Wennekamp");
        _f.Stations.Add("Nordtor");
    }

    private async Task<AnonymizationReleased> Run() =>
        (AnonymizationReleased)await new AnonymizeDocumentUseCase(_f, _f, _f, _f, _f, _f)
            .ExecuteAsync(new AnonymizationRequest(Report, ProcessingMode.Standard), _f);

    [Fact]
    public async Task Gas_and_water_recognizers_run_only_when_the_package_is_on()
    {
        _f.Detection.Current = DetectionSettings.Empty;

        var released = await Run();

        _f.Calls.Should().NotContain("dvgw");
        released.AnonymizedText.Should().Contain("Nordtor").And.NotContain("Wennekamp", "der Grundschutz gilt immer");
    }

    [Fact]
    public async Task Package_entries_and_own_terms_are_protected_with_their_label()
    {
        _f.Detection.Current = new DetectionSettings(["kanzlei"], [], [PackageEntry.Words("Projekt", "Sonnenhof")]);

        var released = await Run();

        released.AnonymizedText.Should().MatchRegex(@"Akte \[Aktenzeichen 1 · [0-9A-Z]{4}\], Projekt \[Projekt 1 · [0-9A-Z]{4}\]\.");
    }

    [Fact]
    public async Task English_screen_uses_the_english_package_label()
    {
        _f.Detection.Current = new DetectionSettings(["kanzlei"], [], [PackageEntry.Words("Projekt", "Sonnenhof")]);

        var released = (AnonymizationReleased)await new AnonymizeDocumentUseCase(_f, _f, _f, _f, _f, _f)
            .ExecuteAsync(new AnonymizationRequest(Report, ProcessingMode.Standard) { EnglishMarkers = true }, _f);

        released.AnonymizedText.Should().Contain("Akte [Case number 1 · ").And.Contain("Projekt [Projekt 1 · ", "eigene Begriffe heißen, wie man sie genannt hat");
    }

    [Fact]
    public async Task Changed_settings_abort_without_text()
    {
        _f.Detection.Allowed = false;   // steht für jeden Fehler beim Laden (z. B. falsche Signatur)

        await FluentActions.Awaiting(Run).Should().ThrowAsync<UnauthorizedAccessException>();

        _f.HistoryEntries.Should().BeEmpty();
        _f.Audit.Should().Contain(a => a.EventType == AuditEventType.DocumentRejected);
    }
}
