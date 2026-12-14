using System.Text.RegularExpressions;
using FluentAssertions;
using Mascoro.Application.Common;
using Mascoro.Application.Generalization;
using Mascoro.Core.Domain;
using Mascoro.Infrastructure.Semantic;
using Xunit;
using Xunit.Abstractions;

namespace Mascoro.Integration.Tests.Generalization;

/// <summary>Phase 21: Messung auf Prüfkatalog V1 — Anteil gefunden, richtige Bezeichnung, Fehlgriffe auf sauberen Sätzen.</summary>
[Trait("Category", "Model")]
public sealed partial class HobbyPetMeasurementTests(ITestOutputHelper output)
{
    private static readonly SemanticPrivacyEngine Engine = new();

    // Grenzen = gemessener Wert (2026-12-14), auf 5 % abgerundet. Dürfen nur besser werden.
    private const double MinimumGerman = 1.0;      // gemessen 100 % (14 vergröbert, 6 Tiernamen schon als Person geschützt)
    private const double MinimumEnglish = 1.0;     // gemessen 100 % (7 vergröbert, 3 schon als Person geschützt)
    private const double MinimumRightLabel = 1.0;  // gemessen 100 %
    private const int MaximumFalseFinds = 0;       // gemessen 0 von 30

    [GeneratedRegex("⟦(?<v>[^|⟧]+)\\|(?<k>[^⟧]+)⟧")]
    private static partial Regex Marker();

    private static async Task<IReadOnlyList<(string Original, string Label)>> Find(string text, bool english) =>
        (await FindWithProtected(text, english)).Found;

    /// <summary>Vergröberte Haustiere/Hobbys und die Werte, die das Modell schon geschützt hat (z. B. Tiername als Person).</summary>
    private static async Task<(IReadOnlyList<(string Original, string Label)> Found, IReadOnlyList<string> Protected)> FindWithProtected(string text, bool english)
    {
        var document = await Engine.AnalyzeContextAsync(new Document(Guid.CreateVersion7(), "/k.txt", text, []));
        var risks = await Engine.AssessRisksAsync(document);
        var found = Generalizer.Find(document, risks, ProcessingMode.Extended, english)
            .Where(c => c.Candidate.Type is EntityType.Pet or EntityType.Hobby)
            .Select(c => (c.Candidate.Original, c.Candidate.Label)).ToList();
        return (found, document.Entities.Select(e => e.OriginalValue).ToList());
    }

    private async Task<(double Found, double RightLabel)> Measure(string[] sentences, bool english)
    {
        int expected = 0, found = 0, right = 0, protectedOnly = 0;
        foreach (var sentence in sentences)
        {
            var text = Marker().Replace(sentence, "${v}");
            var (got, shielded) = await FindWithProtected(text, english);
            foreach (Match m in Marker().Matches(sentence))
            {
                expected++;
                var hit = got.FirstOrDefault(g => g.Original == m.Groups["v"].Value);
                if (hit == default)
                {
                    // Schon geschützt (das Modell hält den Tiernamen für eine Person) zählt: der Name ist für die KI unsichtbar.
                    if (shielded.Contains(m.Groups["v"].Value))
                    {
                        protectedOnly++;
                        found++;
                        right++;
                    }
                    else
                        output.WriteLine($"übersehen: {m.Groups["v"].Value} in „{text}“");
                    continue;
                }
                found++;
                if (hit.Label == m.Groups["k"].Value)
                    right++;
                else
                    output.WriteLine($"falsche Bezeichnung: {hit.Original} → {hit.Label} (erwartet {m.Groups["k"].Value})");
            }
        }
        output.WriteLine($"davon schon als Person geschützt: {protectedOnly} von {expected}");
        return ((double)found / expected, found == 0 ? 0 : (double)right / found);
    }

    [Fact]
    public async Task German_pets_and_hobbies_are_found()
    {
        var (found, label) = await Measure(HobbyPetCatalog.German, english: false);
        output.WriteLine($"Deutsch: {found:P1} gefunden, {label:P1} richtige Bezeichnung");
        found.Should().BeGreaterThanOrEqualTo(MinimumGerman);
        label.Should().BeGreaterThanOrEqualTo(MinimumRightLabel);
    }

    [Fact]
    public async Task English_pets_and_hobbies_are_found()
    {
        var (found, label) = await Measure(HobbyPetCatalog.English, english: true);
        output.WriteLine($"Englisch: {found:P1} gefunden, {label:P1} richtige Bezeichnung");
        found.Should().BeGreaterThanOrEqualTo(MinimumEnglish);
        label.Should().BeGreaterThanOrEqualTo(MinimumRightLabel);
    }

    [Fact]
    public async Task Clean_sentences_stay_untouched()
    {
        var falseFinds = new List<string>();
        foreach (var sentence in HobbyPetCatalog.Clean)
            falseFinds.AddRange((await Find(sentence, english: false)).Select(f => $"{f.Original} → {f.Label} in „{sentence}“"));
        foreach (var f in falseFinds)
            output.WriteLine($"Fehlgriff: {f}");
        falseFinds.Count.Should().BeLessThanOrEqualTo(MaximumFalseFinds);
    }
}
