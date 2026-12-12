using System.Globalization;
using Mascoro.Presentation;
using FluentAssertions;
using FluentIcons.Common;

namespace Mascoro.UI.Tests;

/// <summary>
/// RED: Jeder Bereich bekommt ein eigenes Symbol aus der mitgelieferten Symbolschrift (FluentIcons),
/// damit die Navigation auf Windows, macOS und Linux gleich aussieht.
/// </summary>
public class SectionIconConverterTests
{
    private static object? Convert(object? value) =>
        SectionIconConverter.Instance.Convert(value, typeof(Symbol), null, CultureInfo.InvariantCulture);

    [Fact]
    public void Every_section_gets_its_own_symbol()
    {
        var symbols = Enum.GetValues<AppSection>().Select(section => Convert(section)).ToList();

        symbols.Should().AllBeOfType<Symbol>();
        symbols.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Unknown_values_get_no_symbol_instead_of_crashing()
    {
        Convert("kein Bereich").Should().BeNull();
        Convert(null).Should().BeNull();
    }
}
