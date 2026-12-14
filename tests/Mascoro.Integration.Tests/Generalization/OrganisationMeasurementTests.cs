using System.Diagnostics;
using System.Text.RegularExpressions;
using FluentAssertions;
using Mascoro.Application.Common;
using Mascoro.Application.Generalization;
using Mascoro.Core.Domain;
using Mascoro.Infrastructure.Semantic;
using Xunit;
using Xunit.Abstractions;

namespace Mascoro.Integration.Tests.Generalization;

/// <summary>Phase 20: Messung auf Prüfkatalog V1 — Anteil vergröbert, richtige Art, Fehlgriffe auf sauberen Sätzen.</summary>
[Trait("Category", "Model")]
public sealed partial class OrganisationMeasurementTests(ITestOutputHelper output)
{
    private static readonly SemanticPrivacyEngine Engine = new();

    // Grenzen = gemessener Wert (2026-12-14), auf 5 % abgerundet. Dürfen nur besser werden.
    private const double MinimumGerman = 0.80;     // gemessen 83,3 % (vor Ergänzung „Art-Wort + Ort“: 66,7 %)
    private const double MinimumEnglish = 0.80;    // gemessen 80 %
    private const double MinimumRightKind = 0.95;  // gemessen 100 %
    private const int MaximumFalseFinds = 0;       // gemessen 0 von 30

    [GeneratedRegex("⟦(?<v>[^|⟧]+)\\|(?<k>[^⟧]+)⟧")]
    private static partial Regex Marker();

    private static async Task<IReadOnlyList<(string Original, string Label)>> Organisations(string text, bool english)
    {
        var document = await Engine.AnalyzeContextAsync(new Document(Guid.CreateVersion7(), "/k.txt", text, []));
        var risks = await Engine.AssessRisksAsync(document);
        return Generalizer.Find(document, risks, ProcessingMode.Extended, english)
            .Where(c => c.Candidate.Type == EntityType.Organisation)
            .Select(c => (c.Candidate.Original, c.Candidate.Label)).ToList();
    }

    private async Task<(double Found, double RightKind)> Measure(string[] sentences)
    {
        int expected = 0, found = 0, right = 0;
        foreach (var sentence in sentences)
        {
            var text = Marker().Replace(sentence, "${v}");
            var got = await Organisations(text, english: false);
            foreach (Match m in Marker().Matches(sentence))
            {
                expected++;
                var name = m.Groups["v"].Value;
                var hit = got.FirstOrDefault(g => g.Original.Contains(name, StringComparison.Ordinal) || name.Contains(g.Original, StringComparison.Ordinal));
                if (hit == default)
                {
                    output.WriteLine($"übersehen: {name} in „{text}“");
                    continue;
                }
                found++;
                if (hit.Label.StartsWith(m.Groups["k"].Value, StringComparison.Ordinal))
                    right++;
                else
                    output.WriteLine($"falsche Art: {hit.Original} → {hit.Label} (erwartet {m.Groups["k"].Value})");
            }
        }
        return ((double)found / expected, found == 0 ? 0 : (double)right / found);
    }

    [Fact]
    public async Task German_organisations_are_generalised()
    {
        var (found, kind) = await Measure(OrganisationCatalog.German);
        output.WriteLine($"Deutsch: {found:P1} gefunden, {kind:P1} richtige Art");
        found.Should().BeGreaterThanOrEqualTo(MinimumGerman);
        kind.Should().BeGreaterThanOrEqualTo(MinimumRightKind);
    }

    [Fact]
    public async Task English_organisations_are_generalised()
    {
        var (found, kind) = await Measure(OrganisationCatalog.English);
        output.WriteLine($"Englisch: {found:P1} gefunden, {kind:P1} richtige Art");
        found.Should().BeGreaterThanOrEqualTo(MinimumEnglish);
        kind.Should().BeGreaterThanOrEqualTo(MinimumRightKind);
    }

    [Fact]
    public async Task Clean_sentences_stay_untouched()
    {
        var falseFinds = new List<string>();
        foreach (var sentence in OrganisationCatalog.Clean)
            falseFinds.AddRange((await Organisations(sentence, english: false)).Select(f => $"{f.Original} → {f.Label} in „{sentence}“"));
        foreach (var f in falseFinds)
            output.WriteLine($"Fehlgriff: {f}");
        falseFinds.Count.Should().BeLessThanOrEqualTo(MaximumFalseFinds);
    }

    [Fact]
    public void Describing_is_fast()
    {
        var names = OrganisationCatalog.German.Concat(OrganisationCatalog.English).SelectMany(s => Marker().Matches(s).Select(m => m.Groups["v"].Value)).ToList();
        Mascoro.Application.Generalization.Organisations.Describe("Stadtwerke Celle", english: false);
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 100; i++)
            foreach (var name in names)
                Mascoro.Application.Generalization.Organisations.Describe(name, english: false);
        var each = watch.Elapsed.TotalMilliseconds / (100.0 * names.Count);
        output.WriteLine($"{each:F3} ms je Name");
        each.Should().BeLessThan(1, "Benennen darf neben der KI nicht ins Gewicht fallen");
    }
}
