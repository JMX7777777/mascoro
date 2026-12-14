using FluentAssertions;
using Mascoro.Application.Generalization;
using Mascoro.Core.Domain;
using Xunit;

namespace Mascoro.Integration.Tests.Generalization;

/// <summary>Phase 21: seltene Hobbys werden zur Gruppe („Falknerei“ → „Tierhobby“), häufige bleiben stehen.</summary>
public sealed class HobbiesTests
{
    private static IReadOnlyList<(string Value, string Label)> Find(string text, bool english = false) =>
        Hobbies.Find(text, english).Select(h => (text[h.Start..h.End], h.Label)).ToList();

    [Theory]
    [InlineData("Sein Hobby ist die Falknerei.", "Falknerei", "Tierhobby")]
    [InlineData("Sie macht Bogenschießen im Verein.", "Bogenschießen", "Sporthobby")]
    [InlineData("Die Imkerei kostet viel Zeit.", "Imkerei", "Tierhobby")]
    [InlineData("Er spielt Dudelsack.", "Dudelsack", "Musikhobby")]
    [InlineData("Seit Jahren betreibt er Amateurfunk.", "Amateurfunk", "Technikhobby")]
    public void Rare_german_hobbies_become_groups(string text, string value, string label) =>
        Find(text).Should().Equal((value, label));

    [Theory]
    [InlineData("His hobby is falconry.", "falconry", "Animal hobby")]
    [InlineData("She does Archery on weekends.", "Archery", "Sports hobby")]
    [InlineData("He loves stamp collecting.", "stamp collecting", "Collecting hobby")]
    [InlineData("They play lacrosse in winter.", "lacrosse", "Sports hobby")]
    public void Rare_english_hobbies_become_groups(string text, string value, string label) =>
        Find(text, english: true).Should().Equal((value, label));

    [Fact]
    public void German_word_on_english_screen_gets_english_label() =>
        Find("Sein Hobby ist die Falknerei.", english: true).Should().Equal(("Falknerei", "Animal hobby"));

    [Theory]
    [InlineData("Am Samstag spielt er Fußball.")]
    [InlineData("Beim Lesen und Wandern entspannt sie.")]
    [InlineData("Wir halten ihn in Schach.")]
    [InlineData("Der Imker kam vorbei.")]
    [InlineData("Die falknerei war geschlossen.")]
    [InlineData("Turnen und Tennis am Wochenende.")]
    public void Common_hobbies_and_traps_stay(string text) =>
        Find(text).Should().BeEmpty();

    [Theory]
    [InlineData("The fencing around the garden is broken.")]
    [InlineData("The old roof is caving in.")]
    [InlineData("She used a curling iron.")]
    [InlineData("He wore a polo shirt while rowing with his wife.")]
    [InlineData("The train to Rugby was late.")]
    [InlineData("Er fährt einen Polo.")]
    public void Everyday_words_that_look_like_hobbies_stay(string text) =>
        Find(text, english: true).Should().BeEmpty();

    [Fact]
    public void Every_group_gives_a_canonical_label()
    {
        foreach (var english in new[] { false, true })
            foreach (var label in Hobbies.AllLabels(english))
                PlaceholderFormat.Canonical.IsMatch(PlaceholderFormat.Create(label, 1, "K7Q2")).Should().BeTrue(label);
        Hobbies.AllLabels(english: true).Should().HaveCount(9).And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void No_hobby_is_an_occupation_or_common()
    {
        var jobs = Occupations.Entries.Select(e => e.Word).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var common = Hobbies.Common.Select(c => c.Word).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var word in Hobbies.Words)
        {
            jobs.Should().NotContain(word);
            common.Should().NotContain(word);
        }
        Hobbies.Words.Should().HaveCountGreaterThan(60);
    }

    [Fact]
    public void Every_common_hobby_has_a_source_with_at_least_one_percent()
    {
        Hobbies.Common.Should().NotBeEmpty();
        foreach (var (word, people, source) in Hobbies.Common)
        {
            people.Should().BeGreaterThanOrEqualTo(Hobbies.CommonThreshold, word);
            source.Should().NotBeNullOrWhiteSpace(word);
        }
        Hobbies.CommonThreshold.Should().Be(800_000);
    }
}
