using FluentAssertions;
using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Core.Domain;

namespace Mascoro.Core.Tests.Application;

/// <summary>
/// Phase 19 (Entscheidung JMX, Modell C): Ort, Datum und Beruf werden vergröbert — automatisch in Streng und Höchste Stufe,
/// im Modus Normal als Vorschlag, den der Benutzer anhakt.
/// </summary>
public sealed class GeneralizeTests
{
    private const string Path = "/daten/schaden.txt";
    private const string Text = "Der Elektriker aus Visselhövede meldete am 14.03.2026 einen Schaden. Danach Essen kochen.";

    private readonly PipelineFakes _f = new();

    public GeneralizeTests()
    {
        _f.Files[Path] = Text;
        _f.Places.Add("Visselhövede");
    }

    private async Task<AnonymizationReleased> Run(ProcessingMode mode, IReadOnlyList<string>? generalize = null, bool english = false) =>
        (AnonymizationReleased)await new AnonymizeDocumentUseCase(_f, _f, _f, _f, _f, _f).ExecuteAsync(
            new AnonymizationRequest(Path, mode) { Generalize = generalize ?? [], EnglishMarkers = english }, _f);

    [Fact]
    public async Task Strict_mode_generalises_on_its_own()
    {
        var released = await Run(ProcessingMode.Extended);

        released.AnonymizedText.Should().Contain("[Handwerksberuf 1 · ").And.Contain("[Kleinstadt in Niedersachsen 1 · ")
            .And.Contain("[Tag im März 2026 1 · ").And.Contain("Essen kochen")
            .And.NotContain("Elektriker").And.NotContain("Visselhövede").And.NotContain("14.03.2026");
        released.Generalizable.Should().BeEmpty();
    }

    [Fact]
    public async Task Highest_level_keeps_only_the_year() =>
        (await Run(ProcessingMode.CriticalInfrastructure)).AnonymizedText.Should().Contain("[Tag im Jahr 2026 1 · ");

    [Fact]
    public async Task Normal_mode_only_suggests()
    {
        var released = await Run(ProcessingMode.Standard);

        released.AnonymizedText.Should().Contain("Elektriker").And.Contain("Visselhövede").And.Contain("14.03.2026");
        released.Generalizable.Should().BeEquivalentTo(
        [
            new GeneralizationCandidate("Elektriker", "Handwerksberuf", EntityType.Occupation),
            new GeneralizationCandidate("Visselhövede", "Kleinstadt in Niedersachsen", EntityType.Place),
            new GeneralizationCandidate("14.03.2026", "Tag im März 2026", EntityType.EventDate),
        ]);
    }

    [Fact]
    public async Task Normal_mode_generalises_what_was_ticked()
    {
        var released = await Run(ProcessingMode.Standard, generalize: ["Visselhövede"]);

        released.AnonymizedText.Should().Contain("[Kleinstadt in Niedersachsen 1 · ").And.NotContain("Visselhövede").And.Contain("Elektriker");
        released.Generalizable.Select(g => g.Original).Should().BeEquivalentTo("Elektriker", "14.03.2026");
    }

    [Fact]
    public async Task English_markers_are_english() =>
        (await Run(ProcessingMode.Extended, english: true)).AnonymizedText.Should().Contain("[Small town in Lower Saxony 1 · ")
            .And.Contain("[Skilled trade 1 · ").And.Contain("[Day in March 2026 1 · ");

    [Fact]
    public async Task Count_is_logged_without_content()
    {
        await Run(ProcessingMode.Extended);

        var details = _f.Audit.Last().Details;
        details.Should().Contain("Vergröbert=3").And.NotContain("Visselhövede").And.NotContain("Elektriker");
    }

    [Fact]
    public async Task Already_protected_values_are_never_offered()
    {
        // „Bäcker“ ist hier ein Nachname und schon als Person geschützt — er darf nicht als Beruf auf dem Bildschirm auftauchen.
        _f.Files[Path] = "Herr Jonas Bäcker aus Visselhövede rief an.";
        _f.Persons.Add("Jonas Bäcker");

        var released = await Run(ProcessingMode.Standard);

        released.Generalizable.Select(g => g.Original).Should().Equal("Visselhövede");
    }

    [Fact]
    public async Task Every_occurrence_of_a_generalised_place_is_replaced()
    {
        _f.Files[Path] = "Visselhövede ist klein. Die Feuerwehr Visselhövede kam.";
        _f.OnlyFirstPlace = true;

        (await Run(ProcessingMode.Extended)).AnonymizedText.Should().NotContain("Visselhövede");
    }
}
