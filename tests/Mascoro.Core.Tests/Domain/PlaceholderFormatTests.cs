using FluentAssertions;
using Mascoro.Core.Domain;

namespace Mascoro.Core.Tests.Domain;

/// <summary>Phase 15b — lesbares Platzhalter-Format A: <c>[Person 1 · K7Q2]</c> (Entscheidung JMX 2026-12-05).</summary>
public sealed class PlaceholderFormatTests
{
    [Fact]
    public void Create_writes_the_exact_format() =>
        PlaceholderFormat.Create("Person", 1, "K7Q2").Should().Be("[Person 1 · K7Q2]");

    [Theory]
    [InlineData("[Tag im März 2026 1 · K7Q2]", "Tag im März 2026", 1)]
    [InlineData("[Small town in Lower Saxony 2 · K7Q2]", "Small town in Lower Saxony", 2)]
    [InlineData("[Kleinstadt in Mecklenburg-Vorpommern 1 · K7Q2]", "Kleinstadt in Mecklenburg-Vorpommern", 1)]
    public void Long_labels_with_year_are_canonical(string text, string label, int number)
    {
        // Phase 19: Vergröberte Angaben tragen die grobe Beschreibung in der Bezeichnung.
        PlaceholderFormat.TryParse(text, out var l, out var n, out var c).Should().BeTrue();
        (l, n, c).Should().Be((label, number, "K7Q2"));
    }

    [Theory]
    [InlineData("[a b c d e f 1 · K7Q2]")]
    [InlineData("[2026 1 · K7Q2]")]
    [InlineData("[Tag im 26 1 · K7Q2]")]
    public void Labels_have_at_most_five_words_and_start_with_a_letter(string text) =>
        PlaceholderFormat.TryParse(text, out _, out _, out _).Should().BeFalse();

    [Fact]
    public void Every_entity_type_has_a_label()
    {
        foreach (var type in Enum.GetValues<EntityType>())
            PlaceholderFormat.Label(type).Should().NotBeNullOrWhiteSpace(type.ToString());

        PlaceholderFormat.Label(EntityType.Email).Should().Be("E-Mail");
        PlaceholderFormat.Label(EntityType.Unknown).Should().Be("Geschützte Stelle");
        PlaceholderFormat.Label(EntityType.CadastralRef).Should().Be("Flurstück");
        PlaceholderFormat.Label(EntityType.SocialSecurity).Should().Be("SV-Nummer");
        PlaceholderFormat.Label(EntityType.Organisation).Should().Be("Organisation");
        PlaceholderFormat.Label(EntityType.Pet).Should().Be("Haustier");
        PlaceholderFormat.Label(EntityType.Hobby).Should().Be("Hobby");
    }

    [Fact]
    public void Every_entity_type_has_an_english_label_too()
    {
        // Phase 16: Auf der englischen Oberfläche heißen die Markierungen englisch; beide Sprachen werden beim Zurückholen erkannt.
        foreach (var type in Enum.GetValues<EntityType>())
        {
            var english = PlaceholderFormat.Label(type, english: true);
            english.Should().NotMatchRegex("[äöüÄÖÜß]", type.ToString());
            PlaceholderFormat.Canonical.IsMatch(PlaceholderFormat.Create(english, 3, "K7Q2")).Should().BeTrue(type.ToString());
            PlaceholderFormat.AllLabels.Should().Contain(english).And.Contain(PlaceholderFormat.Label(type));
        }

        PlaceholderFormat.Label(EntityType.DateOfBirth, english: true).Should().Be("Birth date");
        PlaceholderFormat.Label(EntityType.Unknown, english: true).Should().Be("Protected item");
        PlaceholderFormat.Label(EntityType.Email, english: true).Should().Be("Email", "ohne Bindestrich wie im Englischen üblich");
        PlaceholderFormat.Label(EntityType.Phone, english: true).Should().Be("Phone");
        PlaceholderFormat.Label(EntityType.Person, english: true).Should().Be("Person");
        PlaceholderFormat.Label(EntityType.Phone, english: false).Should().Be("Telefon");
        PlaceholderFormat.Label(EntityType.Organisation, english: true).Should().Be("Organisation");
        PlaceholderFormat.Label(EntityType.Pet, english: true).Should().Be("Pet");
        PlaceholderFormat.Label(EntityType.Hobby, english: true).Should().Be("Hobby");
        Enum.GetValues<EntityType>().Select(t => PlaceholderFormat.Label(t, english: true)).Should().OnlyHaveUniqueItems();
        Enum.GetValues<EntityType>().Select(t => PlaceholderFormat.Label(t, english: true))
            .Should().NotContain(l => l.Contains("operator", StringComparison.OrdinalIgnoreCase), "Fachwort auf dem Bildschirm");
    }

    [Fact]
    public void A_label_names_the_same_type_in_both_languages()
    {
        foreach (var type in Enum.GetValues<EntityType>())
        {
            PlaceholderFormat.TypeOfLabel(PlaceholderFormat.Label(type)).Should().Be(type);
            PlaceholderFormat.TypeOfLabel(PlaceholderFormat.Label(type, english: true)).Should().Be(type);
        }
        PlaceholderFormat.TypeOfLabel("Aktenzeichen").Should().BeNull("Paket-Bezeichnungen haben keinen festen Typ");
    }

    [Fact]
    public void Labels_are_unique() =>
        Enum.GetValues<EntityType>().Select(PlaceholderFormat.Label).Should().OnlyHaveUniqueItems();

    [Fact]
    public void Every_label_is_matched_by_the_canonical_pattern()
    {
        foreach (var type in Enum.GetValues<EntityType>())
            PlaceholderFormat.Canonical.IsMatch(PlaceholderFormat.Create(PlaceholderFormat.Label(type), 3, "K7Q2")).Should().BeTrue(type.ToString());
    }

    [Theory]
    [InlineData("[Person 1 · K7Q2]", true)]
    [InlineData("[Geschützte Stelle 12 · 0ABZ]", true)]
    [InlineData("Text [E-Mail 99999 · ZZZZ].", true)]
    [InlineData("[Person 01 · K7Q2]", false)]
    [InlineData("[Person 100000 · K7Q2]", false)]
    [InlineData("[Person 1 · K7QI]", false)]
    [InlineData("[Person 1 · k7q2]", false)]
    [InlineData("[Person 1 - K7Q2]", false)]
    [InlineData("[Person 1 · K7Q]", false)]
    [InlineData("[Person 1 · K7Q2A]", false)]
    [InlineData("Herr[Person 1 · K7Q2]", true)]   // die Klammer grenzt ab (KI klebt manchmal an)
    [InlineData("[Person 0 · K7Q2]", false)]
    public void Canonical_matches_only_the_exact_format(string text, bool expected) =>
        PlaceholderFormat.Canonical.IsMatch(text).Should().Be(expected);

    [Fact]
    public void TryParse_returns_the_parts()
    {
        PlaceholderFormat.TryParse("[Geschützte Stelle 12 · 0ABZ]", out var label, out var number, out var code).Should().BeTrue();

        label.Should().Be("Geschützte Stelle");
        number.Should().Be(12);
        code.Should().Be("0ABZ");
        PlaceholderFormat.TryParse("[Person 1 · K7Q2] und mehr", out _, out _, out _).Should().BeFalse("nur ein ganzer Platzhalter");
    }

    [Fact]
    public void NewCode_uses_only_the_alphabet()
    {
        var codes = Enumerable.Range(0, 1000).Select(_ => PlaceholderFormat.NewCode()).ToList();

        codes.Should().OnlyContain(c => c.Length == PlaceholderFormat.CodeLength && c.All(PlaceholderFormat.CodeAlphabet.Contains));
        codes.Distinct().Count().Should().BeGreaterThanOrEqualTo(990);
        PlaceholderFormat.CodeAlphabet.Should().Be("0123456789ABCDEFGHJKMNPQRSTVWXYZ");
    }

    [Fact]
    public void Token_HasValidFormat_uses_the_new_format()
    {
        new Token("[Person 1 · K7Q2]", Guid.NewGuid(), EntityType.Person).HasValidFormat().Should().BeTrue();
        new Token("PV::01924e3c-7a9a-7000-9b2f-123456789abc::AAAAAAAAAAAAAAAAAAAAAA", Guid.NewGuid(), EntityType.Person)
            .HasValidFormat().Should().BeFalse();
    }
}
