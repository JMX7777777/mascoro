using System.Text;
using FluentAssertions;
using Mascoro.Application.Packages;
using Xunit;

namespace Mascoro.Core.Tests.Application.Packages;

/// <summary>Phase 15e: Pakete aus fremder Hand werden streng geprüft — sie dürfen Mascoro weder lahmlegen noch den Schutz aufweichen.</summary>
public sealed class PackageValidatorTests
{
    private const string Valid = """
        {
          "id": "steuerbuero",
          "name": "Steuerbüro",
          "version": "1.0",
          "description": "Mandantennummern",
          "entries": [
            { "label": "Mandant", "kind": "pattern", "pattern": "M-\\d{6}", "hints": ["Mandant"] },
            { "label": "Projekt", "kind": "words", "values": ["Sonnenhof", "Blaue Lagune"] }
          ],
          "neverRedact": ["AO"]
        }
        """;

    private static string With(string from, string to) => Valid.Replace(from, to, StringComparison.Ordinal);

    private static Action Parse(string json) => () => PackageValidator.Parse(json);

    [Fact]
    public void Valid_package_is_read()
    {
        var package = PackageValidator.Parse(Valid);

        package.Id.Should().Be("steuerbuero");
        package.Name.Should().Be("Steuerbüro");
        package.Entries.Should().HaveCount(2);
        package.Entries[0].Should().BeEquivalentTo(new { Label = "Mandant", Kind = PackageEntryKind.Pattern, Pattern = @"M-\d{6}" });
        package.Entries[0].Hints.Should().Equal("Mandant");
        package.Entries[1].Values.Should().Equal("Sonnenhof", "Blaue Lagune");
        package.NeverRedact.Should().Equal("AO");
    }

    [Fact]
    public void Broken_json_is_rejected_with_a_plain_message()
    {
        Parse("{ nicht json").Should().Throw<ArgumentException>().WithMessage("*keine gültige Paketdatei*");
    }

    [Fact]
    public void Too_large_file_is_rejected()
    {
        var huge = With("\"Sonnenhof\"", "\"" + new string('x', PackageValidator.MaximumBytes) + "\"");

        Parse(huge).Should().Throw<ArgumentException>().WithMessage("*zu groß*");
    }

    [Fact]
    public void Too_many_patterns_are_rejected()
    {
        var entries = string.Join(",", Enumerable.Range(0, PackageValidator.MaximumPatterns + 1)
            .Select(i => $$"""{ "label": "Nummer", "kind": "pattern", "pattern": "N{{i}}-\\d{4}" }"""));
        var json = $$"""{ "id": "viele", "name": "Viele", "version": "1", "description": "", "entries": [{{entries}}], "neverRedact": [] }""";

        Parse(json).Should().Throw<ArgumentException>().WithMessage("*höchstens 500 Muster*");
    }

    [Theory]
    [InlineData("Mandant 2")]          // Ziffer
    [InlineData("Ein langer Name")]    // drei Wörter
    [InlineData("")]
    [InlineData("Mandant]")]
    [InlineData("Sehr-sehr-sehr-lange-Bezeichnung")]
    public void Labels_must_fit_the_marking_format(string label)
    {
        Parse(With("\"label\": \"Mandant\"", $"\"label\": \"{label}\"")).Should().Throw<ArgumentException>().WithMessage("*Bezeichnung*");
    }

    [Theory]
    [InlineData(@"(a+)+\\1")]   // Rückverweis: nicht linear auswertbar
    [InlineData(@"(?<=M)\\d+")] // Rückschau: nicht linear auswertbar
    [InlineData(@"[")]           // kaputt
    public void Patterns_must_be_linear_and_valid(string pattern)
    {
        Parse(With(@"M-\\d{6}", pattern)).Should().Throw<ArgumentException>().WithMessage("*Muster*");
    }

    [Fact]
    public void Patterns_that_match_empty_text_are_rejected()
    {
        Parse(With(@"M-\\d{6}", @"\\d*")).Should().Throw<ArgumentException>().WithMessage("*leer*");
    }

    [Fact]
    public void Short_words_are_rejected()
    {
        Parse(With("\"Sonnenhof\"", "\"Xy\"")).Should().Throw<ArgumentException>().WithMessage("*mindestens 3 Zeichen*");
    }

    [Theory]
    [InlineData("A1")]
    [InlineData("Herr Müller")]
    [InlineData("ABCDEFGHIJK")]
    public void Never_redact_only_allows_short_abbreviations(string abbreviation)
    {
        Parse(With("\"AO\"", $"\"{abbreviation}\"")).Should().Throw<ArgumentException>().WithMessage("*Kürzel*");
    }

    [Theory]
    [InlineData("Steuer Büro")]
    [InlineData("gas-wasser")]       // eingebaut
    [InlineData("eigene-begriffe")]  // eingebaut
    public void Ids_must_be_simple_and_not_built_in(string id)
    {
        Parse(With("\"id\": \"steuerbuero\"", $"\"id\": \"{id}\"")).Should().Throw<ArgumentException>().WithMessage("*Kennung*");
    }

    [Fact]
    public void Built_in_packages_pass_their_own_rules()
    {
        foreach (var package in BuiltInPackages.All)
            PackageValidator.Validate(package, allowBuiltInId: true);
        BuiltInPackages.All.Select(p => p.Id).Should().Equal("gas-wasser", "kanzlei", "praxis");
    }

    [Fact]
    public void Serialize_and_parse_round_trip()
    {
        var package = PackageValidator.Parse(Valid);

        PackageValidator.Parse(PackageValidator.Serialize(package)).Should().BeEquivalentTo(package);
        Encoding.UTF8.GetByteCount(PackageValidator.Serialize(package)).Should().BeLessThan(PackageValidator.MaximumBytes);
    }
}
