using FluentAssertions;
using Mascoro.Application.Generalization;
using Xunit;

namespace Mascoro.Integration.Tests.Generalization;

/// <summary>Phase 19: tagesgenaue Daten werden zu Monat + Jahr (Höchste Stufe: nur Jahr).</summary>
public sealed class DateFinderTests
{
    private static IReadOnlyList<(string Value, string Label)> Find(string text, bool yearOnly = false, bool english = false) =>
        DateFinder.Find(text, yearOnly, english).Select(d => (text[d.Start..d.End], d.Label)).ToList();

    [Theory]
    [InlineData("Unfall am 14.03.2026 gemeldet.", "14.03.2026")]
    [InlineData("Unfall am 4.3.2026.", "4.3.2026")]
    [InlineData("Unfall am 14. März 2026.", "14. März 2026")]
    [InlineData("Unfall am 2026-03-14.", "2026-03-14")]
    [InlineData("Accident on 14 March 2026.", "14 March 2026")]
    [InlineData("Accident on 14th March 2026.", "14th March 2026")]
    [InlineData("Accident on March 14, 2026.", "March 14, 2026")]
    [InlineData("Accident on 14/03/2026.", "14/03/2026")]
    public void Day_precise_dates_become_month_and_year(string text, string value) =>
        Find(text).Should().Equal((value, "Tag im März 2026"));

    [Fact]
    public void English_labels_are_english() =>
        Find("am 14.03.2026", english: true).Should().Equal(("14.03.2026", "Day in March 2026"));

    [Fact]
    public void Highest_level_keeps_only_the_year()
    {
        Find("am 14.03.2026", yearOnly: true).Should().Equal(("14.03.2026", "Tag im Jahr 2026"));
        Find("am 14.03.2026", yearOnly: true, english: true).Should().Equal(("14.03.2026", "Day in 2026"));
    }

    [Fact]
    public void Slash_dates_with_unclear_month_keep_only_the_year() =>
        Find("on 03/04/2026").Should().Equal(("03/04/2026", "Tag im Jahr 2026"));

    [Theory]
    [InlineData("Im März 2026 begann der Bau.")]
    [InlineData("Seit 2026 im Dienst.")]
    [InlineData("Nach DIN 1988-300:2012-05 geprüft.")]
    [InlineData("Arbeitsblatt G 459-1 (2019-03).")]
    [InlineData("Am 31.02.2026 nichts.")]
    [InlineData("Um 14.30 Uhr.")]
    [InlineData("Version 114.03.20261")]
    [InlineData("Am 14.03.26 (zweistelliges Jahr).")]
    public void Other_things_are_left_alone(string text) => Find(text).Should().BeEmpty();

    [Fact]
    public void Several_dates_are_found_in_order() =>
        Find("Vom 01.02.2026 bis 15.04.2026.").Select(d => d.Label).Should().Equal("Tag im Februar 2026", "Tag im April 2026");
}
