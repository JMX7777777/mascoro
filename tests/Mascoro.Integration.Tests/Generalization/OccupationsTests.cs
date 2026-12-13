using FluentAssertions;
using Mascoro.Application.Generalization;
using Xunit;

namespace Mascoro.Integration.Tests.Generalization;

/// <summary>Phase 19: Berufe werden zur Berufsgruppe („Elektriker“ → „Handwerksberuf“).</summary>
public sealed class OccupationsTests
{
    private static IReadOnlyList<(string Value, string Label)> Find(string text, bool english = false) =>
        Occupations.Find(text, english).Select(o => (text[o.Start..o.End], o.Label)).ToList();

    [Theory]
    [InlineData("Der Elektriker kam.", "Elektriker", "Handwerksberuf")]
    [InlineData("Die Elektrikerin kam.", "Elektrikerin", "Handwerksberuf")]
    [InlineData("Unser Betriebsleiter sagt", "Betriebsleiter", "Leitungsfunktion")]
    [InlineData("Die Ärztin rief an.", "Ärztin", "Gesundheitsberuf")]
    [InlineData("The electrician came.", "electrician", "Handwerksberuf")]
    [InlineData("Der Kaufmann zahlte.", "Kaufmann", "Kaufmännischer Beruf")]
    [InlineData("Die Kauffrau zahlte.", "Kauffrau", "Kaufmännischer Beruf")]
    public void Occupations_become_groups(string text, string value, string label) =>
        Find(text).Should().Equal((value, label));

    [Fact]
    public void English_labels_are_english() =>
        Find("Der Elektriker kam.", english: true).Should().Equal(("Elektriker", "Skilled trade"));

    [Theory]
    [InlineData("Die Elektrikerinnung tagte.")]
    [InlineData("elektriker klein geschrieben")]
    [InlineData("Die Leiter stand an der Wand.")]
    [InlineData("Wir kochen Essen.")]
    public void Other_words_are_left_alone(string text) => Find(text).Should().BeEmpty();

    [Fact]
    public void List_is_well_formed()
    {
        var entries = Occupations.Entries;
        entries.Select(e => e.Word).Should().OnlyHaveUniqueItems();
        entries.Should().OnlyContain(e => e.Word.Length >= 4);
        entries.Count.Should().BeGreaterThanOrEqualTo(300);
        entries.GroupBy(e => e.Group).Should().HaveCount(12).And.OnlyContain(g => g.Count() >= 10);
    }
}
