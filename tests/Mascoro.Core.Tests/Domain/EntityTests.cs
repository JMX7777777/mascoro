using Mascoro.Core.Domain;
using FluentAssertions;

namespace Mascoro.Core.Tests.Domain;

/// <summary>
/// RED: Tests schreiben BEVOR die Domain-Modelle existieren.
/// Erwartet: Compilefehler / Testfehler weil Typen noch fehlen.
/// </summary>
public class EntityTests
{
    [Fact]
    public void Entity_stores_all_properties()
    {
        var entity = new Entity(EntityType.Person, StartIndex: 10, EndIndex: 25, OriginalValue: "Max Mustermann");

        entity.Type.Should().Be(EntityType.Person);
        entity.StartIndex.Should().Be(10);
        entity.EndIndex.Should().Be(25);
        entity.OriginalValue.Should().Be("Max Mustermann");
    }

    [Fact]
    public void Entity_is_value_equal_when_all_properties_match()
    {
        var a = new Entity(EntityType.Email, 0, 20, "test@example.com");
        var b = new Entity(EntityType.Email, 0, 20, "test@example.com");

        a.Should().Be(b); // record structural equality
    }

    [Fact]
    public void Entity_EndIndex_must_be_greater_than_StartIndex()
    {
        var act = () => new Entity(EntityType.Person, StartIndex: 10, EndIndex: 5, OriginalValue: "X");

        act.Should().Throw<ArgumentException>()
            .WithMessage("*EndIndex*");
    }

    [Fact]
    public void Entity_OriginalValue_must_not_be_empty()
    {
        var act = () => new Entity(EntityType.Person, 0, 1, "");

        act.Should().Throw<ArgumentException>()
            .WithMessage("*OriginalValue*");
    }
}

public class DocumentTests
{
    [Fact]
    public void Document_stores_all_properties()
    {
        var id = Guid.NewGuid();
        var entities = new List<Entity> { new(EntityType.Person, 0, 5, "Klaus") };
        var doc = new Document(id, FilePath: "/tmp/test.txt", RawText: "Klaus arbeitet hier.", Entities: entities);

        doc.Id.Should().Be(id);
        doc.FilePath.Should().Be("/tmp/test.txt");
        doc.RawText.Should().Be("Klaus arbeitet hier.");
        doc.Entities.Should().HaveCount(1);
    }

    [Fact]
    public void Document_FilePath_must_not_be_empty()
    {
        var act = () => new Document(Guid.NewGuid(), "", "text", Array.Empty<Entity>());

        act.Should().Throw<ArgumentException>().WithMessage("*FilePath*");
    }

    [Fact]
    public void Document_RawText_must_not_be_empty()
    {
        var act = () => new Document(Guid.NewGuid(), "/tmp/x", "", Array.Empty<Entity>());

        act.Should().Throw<ArgumentException>().WithMessage("*RawText*");
    }
}

public class TokenTests
{
    [Fact]
    public void Token_carries_a_readable_placeholder_document_and_type()
    {
        var docId = Guid.NewGuid();
        var token = new Token(Value: "[Person 1 · K7Q2]", DocumentId: docId, EntityType: EntityType.Person);

        token.DocumentId.Should().Be(docId);
        token.EntityType.Should().Be(EntityType.Person);
        token.HasValidFormat().Should().BeTrue();
    }
}

public class ProcessingResultTests
{
    [Fact]
    public void ProcessingResult_success_has_document_and_no_errors()
    {
        var doc = new Document(Guid.NewGuid(), "/tmp/x", "text", Array.Empty<Entity>());
        var result = ProcessingResult.Success(doc);

        result.IsSuccess.Should().BeTrue();
        result.Document.Should().Be(doc);
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void ProcessingResult_failure_has_no_document_and_has_errors()
    {
        var result = ProcessingResult.Failure("Engine-Fehler: Tokenisierung fehlgeschlagen");

        result.IsSuccess.Should().BeFalse();
        result.Document.Should().BeNull();
        result.Errors.Should().ContainSingle();
    }

    [Fact]
    public void ProcessingResult_failure_with_multiple_errors()
    {
        var result = ProcessingResult.Failure("Fehler 1", "Fehler 2");

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().HaveCount(2);
    }
}

public class RiskScoreTests
{
    [Fact]
    public void RiskScore_stores_value_and_findings()
    {
        var score = new RiskScore(Value: 0.85, Findings: new[] { "Personenname gefunden", "IBAN gefunden" });

        score.Value.Should().Be(0.85);
        score.Findings.Should().HaveCount(2);
    }

    [Fact]
    public void RiskScore_value_must_be_between_0_and_1()
    {
        var act = () => new RiskScore(1.5, Array.Empty<string>());

        act.Should().Throw<ArgumentOutOfRangeException>().WithMessage("*Value*");
    }

    [Fact]
    public void RiskScore_CriticalInfrastructureThreshold_is_099()
    {
        RiskScore.CriticalInfrastructureThreshold.Should().Be(0.99);
    }

    // Entscheidung JMX 2026-12-04: Value = Risiko (0 = kein Risiko). Die Modus-Schwellen 90/95/99 % sind
    // Schutzgarantien → zulässiges Restrisiko 10 / 5 / 1 %.
    [Theory]
    [InlineData(0.00, RiskScore.StandardThreshold, true)]
    [InlineData(0.10, RiskScore.StandardThreshold, true)]
    [InlineData(0.11, RiskScore.StandardThreshold, false)]
    [InlineData(0.05, RiskScore.ExtendedThreshold, true)]
    [InlineData(0.06, RiskScore.ExtendedThreshold, false)]
    [InlineData(0.01, RiskScore.CriticalInfrastructureThreshold, true)]
    [InlineData(0.02, RiskScore.CriticalInfrastructureThreshold, false)]
    [InlineData(0.95, RiskScore.StandardThreshold, false)]   // Klartextname → in keinem Modus zulässig
    public void Low_risk_is_acceptable_high_risk_is_not(double risk, double modeThreshold, bool acceptable)
    {
        new RiskScore(risk, []).IsAcceptableForMode(modeThreshold).Should().Be(acceptable);
    }

    [Theory]
    [InlineData(0.01, false)]
    [InlineData(0.02, true)]
    public void Critical_infrastructure_blocks_more_than_one_percent_risk(double risk, bool exceeds)
    {
        new RiskScore(risk, []).ExceedsCriticalInfrastructureThreshold.Should().Be(exceeds);
    }

    [Fact]
    public void Risk_locations_point_into_the_attacked_text()
    {
        var score = new RiskScore(0.95, ["RE-01 …"]) { Locations = [new RiskLocation("RE-01", 4, 10)] };

        score.Locations.Should().ContainSingle().Which.Should().Be(new RiskLocation("RE-01", 4, 10));
        new RiskScore(0, []).Locations.Should().BeEmpty();
    }

    [Theory]
    [InlineData("", 0, 1)]
    [InlineData("RE-01", -1, 1)]
    [InlineData("RE-01", 5, 5)]
    public void Invalid_risk_location_is_rejected(string pattern, int start, int end)
    {
        var act = () => new RiskLocation(pattern, start, end);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Unacceptable_risk_stops_processing_with_scores_in_the_message()
    {
        var act = () => new RiskScore(0.3, ["RE-01"]).EnsureAcceptableForMode(RiskScore.ExtendedThreshold);

        act.Should().Throw<Mascoro.Core.Exceptions.RiskThresholdExceededException>()
            .Which.Should().Match<Mascoro.Core.Exceptions.RiskThresholdExceededException>(e => e.ActualScore == 0.3 && Math.Abs(e.RequiredThreshold - 0.05) < 1e-9);
        new RiskScore(0.04, []).Invoking(s => s.EnsureAcceptableForMode(RiskScore.ExtendedThreshold)).Should().NotThrow();
    }
}
