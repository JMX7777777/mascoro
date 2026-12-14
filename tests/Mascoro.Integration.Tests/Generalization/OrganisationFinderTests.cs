using FluentAssertions;
using Mascoro.Application.Generalization;
using Mascoro.Core.Domain;
using Xunit;

namespace Mascoro.Integration.Tests.Generalization;

/// <summary>Phase 20: „Art-Wort + Ort“ ist eine Organisation, auch wenn das Modell nur den Ort sieht („Klinikum Lüneburg“).</summary>
public sealed class OrganisationFinderTests
{
    private static IEnumerable<string> Find(string text, params string[] places) =>
        OrganisationFinder.Find(text, places.Select(p => new PrivacyRisk(PrivacyRiskKind.Location, text.IndexOf(p, StringComparison.Ordinal),
            text.IndexOf(p, StringComparison.Ordinal) + p.Length, "Ort"))).Select(f => text[f.Start..f.End]);

    [Fact]
    public void Kind_word_before_a_known_place_is_an_organisation() =>
        Find("Der Wasserverband Peine meldet einen Rohrbruch.").Should().Equal("Wasserverband Peine");

    [Fact]
    public void Kind_word_before_a_place_the_model_found_is_an_organisation() =>
        Find("Er liegt im Klinikum Lüneburg.", "Lüneburg").Should().Equal("Klinikum Lüneburg");

    [Fact]
    public void Place_the_model_found_before_an_english_kind_word_is_an_organisation() =>
        Find("The bag was found at Manchester Airport.", "Manchester").Should().Equal("Manchester Airport");

    [Theory]
    [InlineData("Er wohnt in der Stadt Celle.")]          // Stadt = Ort, keine Behörde
    [InlineData("Ich gehe morgen zur Bank.")]
    [InlineData("Das Wasser war klar und kalt.")]
    [InlineData("Die Schule beginnt um acht Uhr.")]
    [InlineData("Wir fahren nach Markt Indersdorf.")]   // „Markt“ gehört zum Ortsnamen
    [InlineData("Wir waren in der Schule. Celle ist schön.")]   // Satzende trennt
    public void Ordinary_sentences_have_no_organisation(string text) =>
        Find(text).Should().BeEmpty();
}
