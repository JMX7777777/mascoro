using FluentAssertions;
using Mascoro.Application.Generalization;
using Xunit;

namespace Mascoro.Integration.Tests.Generalization;

/// <summary>Phase 21: Haustiernamen werden ersetzt, das Tierwort bleibt („unser Kater [Haustier 1 · K7Q2]“).</summary>
public sealed class PetsTests
{
    private static IReadOnlyList<string> Names(string text, bool english = false) =>
        Pets.Find(text, english).Select(p => text[p.Start..p.End]).ToList();

    [Theory]
    [InlineData("Unser Kater Moritz schläft.", "Moritz")]
    [InlineData("Meine Hündin Luna ist krank.", "Luna")]
    [InlineData("Wir reiten auf unserem Pferd Sternchen.", "Sternchen")]
    [InlineData("Sein Wellensittich Hansi pfeift.", "Hansi")]
    [InlineData("Mein Hund heißt Bello.", "Bello")]
    [InlineData("Ein Hund namens Rex lief weg.", "Rex")]
    [InlineData("Unser alter Schäferhund Arko hinkt.", "Arko")]
    [InlineData("Mein Hund Sir Henry bellt.", "Sir Henry")]
    [InlineData("Ich gab meinem Hund Bello Futter.", "Bello")]
    public void German_pet_names_are_found(string text, string name) =>
        Names(text).Should().Equal(name);

    [Theory]
    [InlineData("My dog Max is ill.", "Max")]
    [InlineData("Our cat is called Luna.", "Luna")]
    [InlineData("A horse named Storm won.", "Storm")]
    [InlineData("My old dog Rex sleeps.", "Rex")]
    public void English_pet_names_are_found(string text, string name) =>
        Names(text, english: true).Should().Equal(name);

    [Theory]
    [InlineData("Der Hund bellt.")]
    [InlineData("Den Hund Sie kennen ja.")]
    [InlineData("Unser Hund Der Nachbar kam.")]
    [InlineData("Das war unser Hund. Bello kam später.")]
    [InlineData("Der Hundehalter Meier kam.")]
    [InlineData("Wir geben dem Hund Futter.")]
    [InlineData("Ich gebe unserem Hund Futter.")]
    [InlineData("Er führt den Hund Gassi.")]
    [InlineData("Sie sah, wie das Pferd Heu fraß.")]
    [InlineData("Sie gab dem Hund Knochen.")]
    public void Without_a_clear_name_nothing_is_found(string text) =>
        Names(text).Should().BeEmpty();

    [Theory]
    [InlineData("The dog barks.")]
    [InlineData("My dog. Max came later.")]
    [InlineData("I walk my dog every day.")]
    public void English_without_a_clear_name_nothing_is_found(string text) =>
        Names(text, english: true).Should().BeEmpty();

    [Fact]
    public void The_label_is_pet_in_both_languages()
    {
        Pets.Find("Unser Kater Moritz", english: false).Single().Label.Should().Be("Haustier");
        Pets.Find("Unser Kater Moritz", english: true).Single().Label.Should().Be("Pet");
    }
}
