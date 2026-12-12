using System.Text.RegularExpressions;
using Mascoro.Core.Domain;
using Mascoro.Infrastructure.Detection;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Detection;

/// <summary>Regeln des gemeinsamen Ablaufs, geprüft mit einfachen Test-Erkennern.</summary>
public sealed class DetectionPipelineTests
{
    private static Document Doc(string text, params Entity[] entities) =>
        new(Guid.CreateVersion7(), "/test/dokument.txt", text, entities);

    private static Recognizer Marks(EntityType type, string pattern) =>
        new PatternRecognizer(type, new Regex(pattern));

    [Fact]
    public async Task Overlapping_findings_are_resolved_longest_first_so_replacement_never_breaks_text()
    {
        var doc = Doc("Zähler 1234567890 im Keller");

        var result = await DetectionPipeline.RunAsync(doc,
            // „ler 123“ beginnt früher, ist aber kürzer — darf die längere Fundstelle nicht verdrängen.
            [Marks(EntityType.Person, "ler 123"), Marks(EntityType.Phone, "34567"), Marks(EntityType.AssetSerial, @"\d{10}"),
             Marks(EntityType.Credential, "7890 im")],
            CancellationToken.None);

        result.Entities.Should().ContainSingle().Which.Should().Be(new Entity(EntityType.AssetSerial, 7, 17, "1234567890"));
    }

    [Fact]
    public async Task Equally_long_findings_prefer_the_stronger_evidence()
    {
        var result = await DetectionPipeline.RunAsync(Doc("Nr 53420142283"),
            [new PatternRecognizer(EntityType.TaxId, new Regex(@"\d{11}"), strength: 1),
             new PatternRecognizer(EntityType.CustomerNumber, new Regex(@"\d{11}"), strength: 3)],
            CancellationToken.None);

        result.Entities.Should().ContainSingle().Which.Type.Should().Be(EntityType.CustomerNumber);
    }

    [Fact]
    public async Task Earlier_findings_are_only_replaced_by_a_strictly_larger_enclosing_finding()
    {
        var earlier = new Entity(EntityType.Phone, 7, 12, "12345");
        var doc = Doc("Zähler 1234567890 und 99", earlier, new Entity(EntityType.Person, 18, 23, "und 9"));

        var result = await DetectionPipeline.RunAsync(doc,
            [Marks(EntityType.AssetSerial, @"\d{10}"), Marks(EntityType.Credential, "99")], CancellationToken.None);

        result.Entities.Should().Equal(
            new Entity(EntityType.AssetSerial, 7, 17, "1234567890"),   // umschließt die alte Fundstelle → ersetzt
            new Entity(EntityType.Person, 18, 23, "und 9"));           // „99“ überlappt nur teilweise → alte bleibt
    }

    [Theory]
    [InlineData("Prüfung nach G 260 und W 400-1.", "G 260")]
    [InlineData("Rohre nach DIN EN 1555-2 verlegt.", "1555-2")]
    [InlineData("Gemäß § 16 BetrSichV geprüft.", "16")]
    public async Task Public_standard_references_are_never_reported_even_if_a_recognizer_matches(string text, string match)
    {
        var result = await DetectionPipeline.RunAsync(Doc(text), [Marks(EntityType.AssetSerial, Regex.Escape(match))], CancellationToken.None);

        result.Entities.Should().BeEmpty();
    }
}
