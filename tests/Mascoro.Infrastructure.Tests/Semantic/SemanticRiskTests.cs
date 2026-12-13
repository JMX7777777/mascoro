using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Semantic;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Semantic;

/// <summary>
/// Semantische Risikoanalyse (Masterplan-Abnahme Phase 9 dort / 8 hier): Was bleibt nach dem Schwärzen im Klartext
/// und verrät trotzdem, um wen oder welchen Betreiber es geht?
/// </summary>
[Trait("Category", "Model")]
public sealed class SemanticRiskTests
{
    private static readonly SemanticPrivacyEngine Engine = new();

    private static async Task<List<(PrivacyRiskKind Kind, string Text, string Explanation)>> Risks(string text, params Entity[] entities)
    {
        var risks = await Engine.AssessRisksAsync(new Document(Guid.CreateVersion7(), "/r.txt", text, entities));
        return risks.Select(r => (r.Kind, text[r.StartIndex..r.EndIndex], r.Explanation)).ToList();
    }

    [Fact]
    public async Task Small_towns_are_found_as_places_for_generalising()
    {
        // Phase 19: Vergröbern nimmt nur Orte, die das Modell erkennt.
        (await Risks("Der Elektriker wohnt in Visselhövede und arbeitet in Rotenburg.")).Where(r => r.Kind == PrivacyRiskKind.Location)
            .Select(r => r.Text).Should().Contain("Visselhövede").And.Contain("Rotenburg");
    }

    [Fact]
    public async Task Places_already_protected_are_not_reported_again()
    {
        const string text = "Herr Ahrens wohnt in Visselhövede.";
        var start = text.IndexOf("Visselhövede", StringComparison.Ordinal);
        (await Risks(text, new Entity(EntityType.Address, start, start + 12, "Visselhövede"))).Should().NotContain(r => r.Kind == PrivacyRiskKind.Location);
    }

    [Theory]
    [InlineData("Der Betriebsleiter der Station Nordtor hat die Sperrung angeordnet.", "Betriebsleiter")]
    [InlineData("Laut Hausmeister in der Ahornallee ist der Keller trocken.", "Hausmeister")]
    [InlineData("Die Bürgermeisterin von Lügde wurde informiert.", "Bürgermeisterin")]
    public async Task Role_with_a_place_identifies_a_person_even_without_name(string text, string role)
    {
        (await Risks(text)).Should().Contain(r => r.Kind == PrivacyRiskKind.RoleWithPlace && r.Text.Contains(role));
    }

    [Theory]
    [InlineData("Der Betriebsleiter muss die Sperrung freigeben.")]
    [InlineData("Der Betriebsleiter der Station hat die Sperrung angeordnet.")]   // welche Station? unbekannt
    public async Task Role_without_place_is_no_risk(string text)
    {
        (await Risks(text)).Should().NotContain(r => r.Kind == PrivacyRiskKind.RoleWithPlace);
    }

    [Fact]
    public async Task Role_whose_place_is_already_protected_is_no_risk()
    {
        // Nach dem Schwärzen: „Betriebsleiter der Station ⟦Platzhalter⟧“ verrät niemanden mehr.
        const string text = "Der Betriebsleiter der Station Nordtor hat die Sperrung angeordnet.";
        var place = new Entity(EntityType.StationId, text.IndexOf("Nordtor"), text.IndexOf("Nordtor") + 7, "Nordtor");

        (await Risks(text, place)).Should().NotContain(r => r.Kind == PrivacyRiskKind.RoleWithPlace);
    }

    [Theory]
    [InlineData("Die Kundin ist auf ein Dialysegerät angewiesen, keine Unterbrechung!", "Dialyse")]
    [InlineData("Bewohner im 3. OG ist bettlägerig und pflegebedürftig.", "pflegebedürftig")]
    [InlineData("Herr K. ist Rollstuhlfahrer, Zugang nur über die Rampe.", "Rollstuhl")]
    public async Task Health_details_are_special_categories_under_article_9(string text, string word)
    {
        (await Risks(text)).Should().Contain(r => r.Kind == PrivacyRiskKind.SpecialCategory && r.Text.Contains(word));
    }

    [Fact]
    public async Task Organisation_left_in_clear_text_is_reported()
    {
        // Der Versorgername verrät den KRITIS-Betreiber (threat-model I-05: Betreiberableitung).
        (await Risks("Die Stadtwerke Bad Berleburg melden einen Rohrbruch in der Hauptleitung."))
            .Should().Contain(r => r.Kind == PrivacyRiskKind.Organisation && r.Text.Contains("Berleburg"));
    }

    [Fact]
    public async Task Generic_utility_word_alone_is_no_organisation_risk()
    {
        (await Risks("Die Stadtwerke melden einen Rohrbruch.")).Should().NotContain(r => r.Kind == PrivacyRiskKind.Organisation);
    }

    [Fact]
    public async Task Text_already_protected_by_findings_is_no_risk()
    {
        const string text = "Die Stadtwerke Bad Berleburg melden einen Rohrbruch in der Hauptleitung.";
        var covered = new Entity(EntityType.OperatorId, 4, 28, text[4..28]);

        (await Risks(text)).Should().NotBeEmpty("ohne Schwärzung gibt es hier ein Risiko");
        (await Risks(text, covered)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Der Regler wurde auf 4,2 bar eingestellt und die Dichtheit geprüft.")]
    [InlineData("Die Arbeiten erfolgen gemäß DVGW-Arbeitsblatt G 459-1.")]
    public async Task Technical_text_has_no_risks(string text)
    {
        (await Risks(text)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Station GDRM Nordtor wurde geprüft.", "Nordtor")]
    [InlineData("Die GDRA Nordtor und der SAV wurden gewartet.", "Nordtor")]
    public async Task Dvgw_abbreviations_are_no_places(string text, string protectedName)
    {
        // Gefunden beim Angriffstest (Phase 9): Das Modell kennt Fachkürzel nicht und hielt „GDRM“ für einen Ort.
        var name = new Entity(EntityType.StationId, text.IndexOf(protectedName), text.IndexOf(protectedName) + protectedName.Length, protectedName);

        (await Risks(text, name)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Überweisung auf IBAN: Platzhalter bitte.")]
    [InlineData("Steuer-ID: Platzhalter, Konto folgt.")]
    [InlineData("Marktlokation MaLo-ID: Platzhalter")]
    [InlineData("Koordinaten UTM Platzhalter am Schieber.")]
    [InlineData("Lage nach Gauß-Krüger Platzhalter.")]
    [InlineData("Der Abschnitt Platzhalter laut GIS.")]
    [InlineData("Betreiber-ID Platzhalter wurde gemeldet.")]
    [InlineData("Das Gateway Platzhalter ist erreichbar.")]
    public async Task Field_labels_next_to_a_placeholder_are_no_organisation_or_place(string text)
    {
        // Gefunden in Phase 10: Im anonymisierten Text liest das Modell „Platzhalter“ und hält die Feldbezeichnung davor
        // für eine Organisation oder einen Ort.
        var start = text.IndexOf("Platzhalter", StringComparison.Ordinal);
        var placeholder = new Entity(EntityType.Unknown, start, start + "Platzhalter".Length, "Platzhalter");

        (await Risks(text, placeholder)).Should().BeEmpty();
    }

    [Fact]
    public async Task Explanations_never_repeat_the_risky_text()
    {
        // Erklärungen landen im Audit-Log — dort darf der Klartext nicht stehen.
        var risks = await Risks("Die Stadtwerke Bad Berleburg: Kundin ist Dialysepatientin.");

        risks.Should().NotBeEmpty();
        risks.Should().OnlyContain(r => !r.Explanation.Contains(r.Text));
    }
}

public sealed class SemanticRiskWithoutModelTests
{
    [Fact]
    public async Task Risk_analysis_refuses_without_model()
    {
        var directory = Directory.CreateTempSubdirectory("mascoro-nomodel-").FullName;
        try
        {
            using var engine = new SemanticPrivacyEngine(new SemanticOptions { ModelDirectory = directory });
            var act = () => engine.AssessRisksAsync(new Document(Guid.CreateVersion7(), "/r.txt", "Stadtwerke Lügde", []));

            await act.Should().ThrowAsync<AnonymizationPipelineException>();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}

/// <summary>Regeln der Risikoanalyse, die das echte Modell selten auslöst — mit festgelegten Modellantworten.</summary>
public sealed class SemanticRiskRuleTests
{
    private static readonly string[] Vocabulary = ["[PAD]", "[UNK]", "[CLS]", "[SEP]", "Die", "Stadtwerke", "Gelsenwasser", "DVGW", "melden", "."];

    private static IReadOnlyList<PrivacyRisk> Analyze(string text)
    {
        var labels = new Dictionary<string, (NerLabel, float)>
        {
            ["Stadtwerke"] = (NerLabel.BOrg, 0.95f), ["Gelsenwasser"] = (NerLabel.BOrg, 0.95f), ["DVGW"] = (NerLabel.BOrg, 0.95f),
        };
        var tagger = new NerTagger(WordPieceTokenizer.FromVocabulary(Vocabulary), new FakeClassifier(Vocabulary, labels));
        return SemanticRiskAnalyzer.Analyze(new Document(Guid.CreateVersion7(), "/r.txt", text, []), tagger, CancellationToken.None);
    }

    [Theory]
    [InlineData("Die Stadtwerke melden.")]
    [InlineData("Die DVGW melden.")]
    public void Generic_words_and_public_bodies_are_no_organisation_risk(string text)
    {
        Analyze(text).Should().BeEmpty();
    }

    [Fact]
    public void Named_utility_is_an_organisation_risk()
    {
        Analyze("Die Gelsenwasser melden.").Should().ContainSingle(r => r.Kind == PrivacyRiskKind.Organisation);
    }
}
