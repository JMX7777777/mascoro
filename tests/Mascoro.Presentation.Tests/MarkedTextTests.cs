using System.Diagnostics;
using System.Text;
using FluentAssertions;

namespace Mascoro.Presentation.Tests;

/// <summary>Phase 15c — der Prüfen-Schritt färbt Markierungen ein und zeigt beim Überfahren das Original.</summary>
public sealed class MarkedTextTests
{
    private static readonly Dictionary<string, string> Originals = new()
    {
        ["[Person 1 · K7Q2]"] = "Petra Wennekamp",
        ["[IBAN 1 · K7Q2]"] = "DE89 3704 0044 0532 0130 00",
    };

    [Fact]
    public void Placeholders_become_marks_with_label_and_original()
    {
        var segments = MarkedText.Split("Prüfer [Person 1 · K7Q2] zahlt auf [IBAN 1 · K7Q2].", Originals);

        segments.Should().Equal(
            new TextSegment("Prüfer ", null, null),
            new TextSegment("[Person 1 · K7Q2]", "Person 1", "Petra Wennekamp"),
            new TextSegment(" zahlt auf ", null, null),
            new TextSegment("[IBAN 1 · K7Q2]", "IBAN 1", "DE89 3704 0044 0532 0130 00"),
            new TextSegment(".", null, null));
    }

    [Fact]
    public void Only_known_placeholders_are_marked()
    {
        var segments = MarkedText.Split("Siehe [Seite 1 · ANHG] und [Person 2 · K7Q2].", Originals);

        segments.Should().ContainSingle().Which.Label.Should().BeNull();
    }

    [Fact]
    public void Without_originals_every_placeholder_is_marked_but_shows_nothing()
    {
        // Gesperrte Vorschau: die Zuordnungen sind schon wieder gelöscht.
        var segments = MarkedText.Split("Prüfer [Person 1 · K7Q2] in Bayern", originals: null);

        segments.Should().Contain(new TextSegment("[Person 1 · K7Q2]", "Person 1", null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ohne Markierung")]
    [InlineData("[Person 1 · K7Q2]")]
    [InlineData("[Person 1 · K7Q2][IBAN 1 · K7Q2]")]
    public void Segments_join_back_to_the_text(string text) =>
        string.Concat(MarkedText.Split(text, Originals).Select(s => s.Text)).Should().Be(text);

    [Fact]
    public void Segments_of_a_long_text_are_built_quickly()
    {
        var builder = new StringBuilder();
        while (builder.Length < 1_000_000)
            builder.Append("Viel Text ohne Bedeutung, dann [Person 1 · K7Q2] und weiter. ");
        var text = builder.ToString();
        var watch = Stopwatch.StartNew();

        var segments = MarkedText.Split(text, Originals);

        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
        segments.Count(s => s.Label is not null).Should().BeGreaterThan(10_000);
    }
}
