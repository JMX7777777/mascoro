using System.Text;
using Mascoro.Core.Domain;
using Mascoro.Infrastructure.Detection;
using Mascoro.Infrastructure.Semantic;
using Mascoro.Infrastructure.Tests.Semantic;
using FluentAssertions;
using Xunit.Abstractions;

namespace Mascoro.Infrastructure.Tests.Detection;

/// <summary>
/// Abnahmetests laut Masterplan: DSGVO-Engine ≥ 95 % Erkennungsrate, DVGW-Testkatalog erfolgreich.
/// Gemessen wird wie in der Pipeline: erst DSGVO-, dann DVGW-Erkennung auf demselben Dokument.
/// Treffer = eine Fundstelle gleichen Typs deckt den markierten Wert vollständig ab.
/// Fehlalarm = Fundstelle, die keinen markierten Wert berührt.
/// </summary>
public sealed class CatalogTests(ITestOutputHelper output)
{
    private static readonly EntityType[] DvgwTypes =
    [
        EntityType.StationId, EntityType.NetworkSegment, EntityType.PressureValue, EntityType.LeakRate,
        EntityType.GeoCoordinate, EntityType.AssetSerial, EntityType.OperatorId, EntityType.CadastralRef,
        EntityType.SafetyClass, EntityType.InspectionDate,
    ];

    [Fact]
    public async Task Dsgvo_catalogue_reaches_at_least_95_percent_recall_overall_and_90_percent_per_type()
    {
        var result = await Evaluate(DsgvoCatalog.Samples);

        Report(result);
        result.RecallFor(t => !DvgwTypes.Contains(t)).Should().BeGreaterThanOrEqualTo(0.95, result.Misses());
        foreach (var type in result.TypesExpected.Where(t => !DvgwTypes.Contains(t)))
            result.RecallFor(t => t == type).Should().BeGreaterThanOrEqualTo(0.90, $"Typ {type}: {result.Misses()}");
    }

    [Fact]
    public async Task Dvgw_catalogue_reaches_at_least_95_percent_recall_overall_and_90_percent_per_type()
    {
        var result = await Evaluate(DvgwCatalog.Samples);

        Report(result);
        result.RecallFor(DvgwTypes.Contains).Should().BeGreaterThanOrEqualTo(0.95, result.Misses());
        foreach (var type in result.TypesExpected.Where(DvgwTypes.Contains))
            result.RecallFor(t => t == type).Should().BeGreaterThanOrEqualTo(0.90, $"Typ {type}: {result.Misses()}");
    }

    [Fact]
    public async Task Detections_are_at_least_95_percent_precise_across_both_catalogues_and_negatives()
    {
        var result = await Evaluate([
            .. DsgvoCatalog.Samples, .. DvgwCatalog.Samples, .. DsgvoCatalog.Negatives, .. DvgwCatalog.Negatives]);

        Report(result);
        result.Precision.Should().BeGreaterThanOrEqualTo(0.95, result.FalseAlarms());
    }

    [Fact]
    public async Task Holdout_catalogue_written_after_the_rules_is_measured_honestly()
    {
        var result = await Evaluate(HoldoutCatalog.Samples);

        Report(result);
        result.RecallFor(_ => true).Should().BeGreaterThanOrEqualTo(HoldoutBaseline, result.Misses());
        result.Precision.Should().BeGreaterThanOrEqualTo(0.95, result.FalseAlarms());
    }

    /// <summary>
    /// Gemessener Stand Prüfkatalog 2 (2026-12-04): 31 von 44 = 70,5 % — darf nur steigen (Schutz gegen
    /// Verschlechterung). Bewusst NICHT 95 %: Die Lücken sind im Phasenbericht dokumentiert (Phase 8 soll sie schließen).
    /// </summary>
    private const double HoldoutBaseline = 0.70;

    [Fact]
    public async Task Ruleset_references_are_recognised_but_never_anonymised()
    {
        var engine = new DvgwEngine();
        foreach (var (text, references) in DvgwCatalog.RulesetSamples)
        {
            engine.FindRulesetReferences(text).Should().Equal(references, text);

            var doc = await DetectAll(text);
            doc.Entities.Should().BeEmpty($"Regelwerksverweise sind öffentlich und für die KI nötig: „{text}“");
        }
    }

    // ── Mit KI-Erkennung (Phase 8): Regeln, dann Modell — wie später in der Pipeline ───────────────────────────

    /// <summary>Gemessen 2026-12-04 — dürfen nur steigen. Ohne KI: Prüfkatalog 2 = 70,5 %, Prüfkatalog 3 siehe Bericht.</summary>
    private const double HoldoutWithAiBaseline = 0.75;
    private const double SemanticCatalogueWithAiBaseline = 0.90;

    private static readonly Lazy<SemanticPrivacyEngine> Semantic = new(() => new SemanticPrivacyEngine());

    [Fact]
    [Trait("Category", "Model")]
    public async Task With_ai_names_without_keywords_are_found()
    {
        var rulesOnly = await Evaluate(SemanticCatalog.Samples);
        var result = await Evaluate(SemanticCatalog.Samples, withAi: true);

        output.WriteLine($"Prüfkatalog 3 nur Regeln: {rulesOnly.RecallFor(_ => true):P1}");
        Report(result);
        result.RecallFor(_ => true).Should().BeGreaterThanOrEqualTo(SemanticCatalogueWithAiBaseline, result.Misses());
        result.RecallFor(_ => true).Should().BeGreaterThan(rulesOnly.RecallFor(_ => true));
    }

    [Fact]
    [Trait("Category", "Model")]
    public async Task With_ai_the_holdout_catalogue_improves()
    {
        var result = await Evaluate(HoldoutCatalog.Samples, withAi: true);

        Report(result);
        result.RecallFor(_ => true).Should().BeGreaterThanOrEqualTo(HoldoutWithAiBaseline, result.Misses());
        result.Precision.Should().BeGreaterThanOrEqualTo(0.95, result.FalseAlarms());
    }

    [Fact]
    [Trait("Category", "Model")]
    public async Task With_ai_all_catalogues_stay_precise_and_no_type_gets_worse()
    {
        string[] samples = [.. DsgvoCatalog.Samples, .. DvgwCatalog.Samples, .. DsgvoCatalog.Negatives, .. DvgwCatalog.Negatives];
        var rulesOnly = await Evaluate(samples);
        var all = await Evaluate(samples, withAi: true);

        Report(all);
        foreach (var type in rulesOnly.TypesExpected)
            all.RecallFor(t => t == type).Should().BeGreaterThanOrEqualTo(rulesOnly.RecallFor(t => t == type), $"die KI darf keine {type}-Fundstelle verdrängen");
        all.Precision.Should().BeGreaterThanOrEqualTo(0.95, all.FalseAlarms());
    }

    [Fact]
    [Trait("Category", "Model")]
    public async Task With_ai_terms_and_units_named_after_people_are_not_people()
    {
        foreach (var text in SemanticCatalog.Negatives)
        {
            var doc = await DetectAll(text, withAi: true);
            doc.Entities.Should().NotContain(e => e.Type == EntityType.Person, text);
        }
    }

    // ── Phase 17: englische Texte ────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Ausgangsmessung 2026-12-12 vor den englischen Regeln: E1 nur Regeln 34,6 %, mit KI 48,7 %; E2 nur Regeln 24,3 %, mit KI 40,5 %.
    /// E2 wird nie zum Verbessern genutzt — sein Wert darf nur steigen.
    /// </summary>
    private const double EnglishHoldoutBaseline = 0.97; // nach den englischen Regeln (Phase 17): 36 von 37 = 97,3 % mit KI, 89,2 % nur Regeln

    [Fact]
    public async Task English_catalogue_reaches_at_least_90_percent_with_rules_alone()
    {
        var result = await Evaluate(EnglishCatalog.Samples);

        Report(result);
        result.RecallFor(_ => true).Should().BeGreaterThanOrEqualTo(0.90, result.Misses());
    }

    [Fact]
    [Trait("Category", "Model")]
    public async Task English_catalogue_reaches_at_least_95_percent_overall_and_90_percent_per_type()
    {
        var result = await Evaluate(EnglishCatalog.Samples, withAi: true);

        Report(result);
        result.RecallFor(_ => true).Should().BeGreaterThanOrEqualTo(0.95, result.Misses());
        foreach (var type in result.TypesExpected)
            result.RecallFor(t => t == type).Should().BeGreaterThanOrEqualTo(0.90, $"Typ {type}: {result.Misses()}");
    }

    [Fact]
    [Trait("Category", "Model")]
    public async Task English_detections_are_at_least_95_percent_precise()
    {
        var result = await Evaluate([.. EnglishCatalog.Samples, .. EnglishCatalog.Negatives], withAi: true);

        Report(result);
        result.Precision.Should().BeGreaterThanOrEqualTo(0.95, result.FalseAlarms());
    }

    [Fact]
    [Trait("Category", "Model")]
    public async Task English_holdout_catalogue_is_measured_honestly()
    {
        var rulesOnly = await Evaluate(EnglishHoldoutCatalog.Samples);
        var result = await Evaluate(EnglishHoldoutCatalog.Samples, withAi: true);

        output.WriteLine($"Prüfkatalog E2 nur Regeln: {rulesOnly.RecallFor(_ => true):P1}");
        Report(result);
        result.RecallFor(_ => true).Should().BeGreaterThanOrEqualTo(EnglishHoldoutBaseline, result.Misses());
        result.Precision.Should().BeGreaterThanOrEqualTo(0.95, result.FalseAlarms());
    }

    private static async Task<Document> DetectAll(string text, bool withAi = false)
    {
        var doc = new Document(Guid.CreateVersion7(), "/katalog/test.txt", text, []);
        doc = await new DsgvoEngine().DetectEntitiesAsync(doc);
        doc = await new DvgwEngine().DetectDvgwEntitiesAsync(doc);
        return withAi ? await Semantic.Value.AnalyzeContextAsync(doc) : doc;
    }

    private static async Task<Evaluation> Evaluate(IEnumerable<string> samples, bool withAi = false)
    {
        var evaluation = new Evaluation();
        foreach (var sample in samples)
        {
            var annotated = AnnotatedText.Parse(sample);
            var doc = await DetectAll(annotated.Text, withAi);
            evaluation.Add(annotated, doc.Entities);
        }
        return evaluation;
    }

    private void Report(Evaluation result)
    {
        foreach (var line in result.Summary())
            output.WriteLine(line);
    }

    private sealed class Evaluation
    {
        private readonly List<(ExpectedEntity Expected, bool Found, string Text)> _expected = [];
        private readonly List<(Entity Entity, string Text)> _falseAlarms = [];
        private int _detected;

        public IEnumerable<EntityType> TypesExpected => _expected.Select(e => e.Expected.Type).Distinct();

        public double Precision => _detected == 0 ? 1 : 1 - (double)_falseAlarms.Count / _detected;

        public void Add(AnnotatedText annotated, IReadOnlyList<Entity> found)
        {
            foreach (var expected in annotated.Expected)
            {
                var hit = found.Any(f => f.Type == expected.Type && f.StartIndex <= expected.Start && f.EndIndex >= expected.End);
                _expected.Add((expected, hit, annotated.Text));
            }

            _detected += found.Count;
            foreach (var f in found.Where(f => !annotated.Expected.Any(e => f.StartIndex < e.End && e.Start < f.EndIndex)))
                _falseAlarms.Add((f, annotated.Text));
        }

        public double RecallFor(Func<EntityType, bool> filter)
        {
            var relevant = _expected.Where(e => filter(e.Expected.Type)).ToList();
            return relevant.Count == 0 ? 1 : (double)relevant.Count(e => e.Found) / relevant.Count;
        }

        public string Misses()
        {
            var sb = new StringBuilder("nicht erkannt: ");
            foreach (var (e, _, text) in _expected.Where(e => !e.Found))
                sb.Append($"[{e.Type}: „{e.Value}“ in „{text}“] ");
            return sb.ToString();
        }

        public string FalseAlarms()
        {
            var sb = new StringBuilder("Fehlalarme: ");
            foreach (var (f, text) in _falseAlarms)
                sb.Append($"[{f.Type}: „{f.OriginalValue}“ in „{text}“] ");
            return sb.ToString();
        }

        public IEnumerable<string> Summary()
        {
            foreach (var group in _expected.GroupBy(e => e.Expected.Type).OrderBy(g => g.Key))
                yield return $"{group.Key,-16} {group.Count(e => e.Found),3}/{group.Count(),3}";
            yield return $"Fundstellen {_detected}, Fehlalarme {_falseAlarms.Count}, Präzision {Precision:P1}";
            yield return Misses();
            yield return FalseAlarms();
        }
    }
}
