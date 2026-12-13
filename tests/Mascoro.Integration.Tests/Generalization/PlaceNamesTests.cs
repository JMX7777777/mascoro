using FluentAssertions;
using Mascoro.Application.Generalization;
using Xunit;

namespace Mascoro.Integration.Tests.Generalization;

/// <summary>Phase 19: Orte werden grob benannt — Größenklasse und Bundesland, aber nie so genau, dass nur ein Ort übrig bleibt.</summary>
public sealed class PlaceNamesTests
{
    [Theory]
    [InlineData("Visselhövede", "Kleinstadt in Niedersachsen")]
    [InlineData("München", "Großstadt in Bayern")]
    [InlineData("Hof", "Mittelstadt in Bayern")]          // ein Weiler gleichen Namens in Rheinland-Pfalz zählt nicht
    [InlineData("Essen", "Großstadt in Nordrhein-Westfalen")]
    [InlineData(" visselhövede ", "Kleinstadt in Niedersachsen")]
    public void Places_get_size_and_state(string place, string expected) =>
        PlaceNames.Describe(place, english: false).Should().Be(expected);

    [Fact]
    public void English_labels_are_english() =>
        PlaceNames.Describe("Visselhövede", english: true).Should().Be("Small town in Lower Saxony");

    [Fact]
    public void Rare_combination_gets_coarser()
    {
        // Das Saarland hat nur eine Großstadt — „Großstadt im Saarland“ wäre Saarbrücken.
        PlaceNames.Describe("Saarbrücken", english: false).Should().Be("Großstadt in Deutschland");
    }

    [Theory]
    [InlineData("Hamburg")]
    [InlineData("Berlin")]
    public void City_states_are_never_named(string place) =>
        PlaceNames.Describe(place, english: false).Should().Be("Großstadt in Deutschland");

    [Theory]
    [InlineData("Altdorf")]     // in Bayern und Baden-Württemberg ähnlich groß
    [InlineData("Atlantis")]
    [InlineData("")]
    public void Unclear_places_are_only_a_place(string place)
    {
        PlaceNames.Describe(place, english: false).Should().Be("Ort");
        PlaceNames.Describe(place, english: true).Should().Be("Place");
    }

    [Fact]
    public void Every_label_covers_at_least_five_places() =>
        PlaceNames.SmallestLabelSize().Should().BeGreaterThanOrEqualTo(PlaceNames.MinimumPlacesPerLabel);

    [Fact]
    public void Villages_are_rural_communities() =>
        PlaceNames.Describe("Adelheidsdorf", english: false).Should().Be("Landgemeinde in Niedersachsen");
}
