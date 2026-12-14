using FluentAssertions;
using Mascoro.Application.Generalization;
using Mascoro.Core.Domain;
using Xunit;

namespace Mascoro.Integration.Tests.Generalization;

/// <summary>Phase 20: Organisationen werden zu „Art (+ Bundesland)“ — das Land nur, wenn es dort mindestens 5 dieser Art gibt.</summary>
public sealed class OrganisationsTests
{
    [Theory]
    [InlineData("Stadtwerke Celle", "Energieversorger in Niedersachsen")]
    [InlineData("Klinikum Lüneburg", "Krankenhaus in Niedersachsen")]
    [InlineData("Elektro Hansen GmbH", "Handwerksbetrieb")]
    [InlineData("Bäckerei Krüger Visselhövede", "Handwerksbetrieb in Niedersachsen")]
    [InlineData("Sparkasse Göttingen", "Bank in Niedersachsen")]
    [InlineData("Wasserverband Peine", "Wasserversorger in Niedersachsen")]
    [InlineData("Universitätsklinikum Göttingen", "Krankenhaus in Niedersachsen")]
    [InlineData("Fachhochschule Bielefeld", "Hochschule in Nordrhein-Westfalen")]
    [InlineData("Grundschule am Wall", "Schule")]
    [InlineData("TSV Visselhövede", "Verein in Niedersachsen")]
    [InlineData("Landratsamt Bad Tölz", "Behörde in Bayern")]
    [InlineData("Flughafen Düsseldorf", "Flughafen in Nordrhein-Westfalen")]
    [InlineData("Hansen Logistik GmbH", "Unternehmen")]
    public void Organisations_get_kind_and_state(string name, string expected) =>
        Organisations.Describe(name, english: false).Should().Be(expected);

    [Theory]
    [InlineData("Flughafen Saarbrücken", "Flughafen in Deutschland")]   // ein Flughafen im Saarland
    [InlineData("Stadtwerke Bremen", "Energieversorger in Deutschland")] // Stadtstaat
    [InlineData("Klinikum Hamburg-Eppendorf", "Krankenhaus")]           // kein eindeutiger Ort, Stadtstaat ohnehin nie
    public void Rare_or_city_state_organisations_lose_their_state(string name, string expected) =>
        Organisations.Describe(name, english: false).Should().Be(expected);

    [Fact]
    public void Unknown_kind_is_just_an_organisation() =>
        Organisations.Describe("Hansen & Partner", english: false).Should().Be("Organisation");

    [Fact]
    public void Surname_like_words_are_not_kinds() =>
        Organisations.Describe("Bauer & Söhne", english: false).Should().Be("Organisation", "„Bauer“ ist ein Nachname, kein „Bau“");

    [Fact]
    public void Place_names_are_never_kind_words() =>
        Organisations.Describe("Krüger GmbH Ludwigshafen", english: false).Should().Be("Unternehmen in Rheinland-Pfalz", "„Ludwigshafen“ ist kein Hafen");

    [Theory]
    [InlineData("Stadtwerke Celle", "Energy supplier in Lower Saxony")]
    [InlineData("Celle Municipal Utilities", "Energy supplier in Lower Saxony")]
    [InlineData("Hansen & Partner", "Organisation")]
    [InlineData("Hansen Logistics Ltd", "Company")]
    public void English_labels_are_english(string name, string expected) =>
        Organisations.Describe(name, english: true).Should().Be(expected);

    [Fact]
    public void Every_label_is_a_valid_marker()
    {
        foreach (var english in new[] { false, true })
            foreach (var label in Organisations.AllLabels(english))
                PlaceholderFormat.Canonical.IsMatch($"[{label} 1 · K7Q2]").Should().BeTrue(label);
    }

    [Fact]
    public void Rare_kinds_name_a_state_only_with_five_known_examples()
    {
        foreach (var (kind, state, examples) in OrganisationCounts.Evidence)
        {
            examples.Distinct().Count().Should().BeGreaterThanOrEqualTo(5, $"{kind} in {state}");
            OrganisationCounts.Source(kind).Should().NotBeNullOrWhiteSpace(kind);
        }
    }

    [Fact]
    public void States_come_only_from_clear_places()
    {
        PlaceNames.StateOf("Celle").Should().Be("06");
        PlaceNames.StateOf("Atlantis").Should().BeNull();
    }
}
