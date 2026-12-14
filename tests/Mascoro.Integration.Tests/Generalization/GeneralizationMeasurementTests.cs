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

/// <summary>Phase 19: Messung auf Prüfkatalog V1 — Anteil vergröbert, Fehlgriffe auf sauberen Sätzen, Zusatzzeit.</summary>
[Trait("Category", "Model")]
public sealed partial class GeneralizationMeasurementTests(ITestOutputHelper output)
{
    private static readonly SemanticPrivacyEngine Engine = new();

    // Untergrenzen/Obergrenzen = gemessener Wert (2026-12-13), auf 5 % abgerundet bzw. aufgerundet. Dürfen nur besser werden.
    private const double MinimumGerman = 0.90;   // gemessen 93,9 %
    private const double MinimumEnglish = 0.95;  // gemessen 100 %
    private const int MaximumFalseFinds = 0;     // gemessen 0 von 40

    [GeneratedRegex("⟦(?<v>[^⟧]+)⟧")]
    private static partial Regex Marker();

    private static async Task<IReadOnlyList<string>> Generalised(string text, bool english)
    {
        var document = await Engine.AnalyzeContextAsync(new Document(Guid.CreateVersion7(), "/k.txt", text, []));
        var risks = await Engine.AssessRisksAsync(document);
        return Generalizer.Find(document, risks, ProcessingMode.Extended, english).Select(c => c.Candidate.Original).ToList();
    }

    private async Task<double> Recall(string[] sentences, bool english)
    {
        int expected = 0, found = 0;
        foreach (var sentence in sentences)
        {
            var values = Marker().Matches(sentence).Select(m => m.Groups["v"].Value).ToList();
            var text = Marker().Replace(sentence, "${v}");
            var got = await Generalised(text, english);
            expected += values.Count;
            found += values.Count(got.Contains);
            foreach (var miss in values.Where(v => !got.Contains(v)))
                output.WriteLine($"übersehen: {miss} in „{text}“");
        }
        return (double)found / expected;
    }

    [Fact]
    public async Task German_details_are_generalised()
    {
        var recall = await Recall(GeneralizationCatalog.German, english: false);
        output.WriteLine($"Deutsch: {recall:P1}");
        recall.Should().BeGreaterThanOrEqualTo(MinimumGerman);
    }

    [Fact]
    public async Task English_details_are_generalised()
    {
        var recall = await Recall(GeneralizationCatalog.English, english: true);
        output.WriteLine($"Englisch: {recall:P1}");
        recall.Should().BeGreaterThanOrEqualTo(MinimumEnglish);
    }

    [Fact]
    public async Task Clean_sentences_stay_untouched()
    {
        var falseFinds = new List<string>();
        foreach (var sentence in GeneralizationCatalog.Clean)
            falseFinds.AddRange((await Generalised(sentence, english: false)).Select(f => $"{f} in „{sentence}“"));
        foreach (var f in falseFinds)
            output.WriteLine($"Fehlgriff: {f}");
        falseFinds.Count.Should().BeLessThanOrEqualTo(MaximumFalseFinds);
    }

    [Fact]
    public async Task Generalising_adds_little_time()
    {
        var text = string.Concat(Enumerable.Repeat(string.Join(" ", GeneralizationCatalog.German.Select(s => Marker().Replace(s, "${v}"))), 12));
        var warm = await Engine.AnalyzeContextAsync(new Document(Guid.CreateVersion7(), "/w.txt", "Aufwärmen im Klinikum Celle", []));
        // Ortsliste und Art-Wörter einmal laden (geschieht im Programm einmal je Start, nicht je Dokument)
        Generalizer.Find(warm, await Engine.AssessRisksAsync(warm), ProcessingMode.Extended, english: false);

        var watch = Stopwatch.StartNew();
        var document = await Engine.AnalyzeContextAsync(new Document(Guid.CreateVersion7(), "/z.txt", text, []));
        var detection = watch.Elapsed;
        watch.Restart();
        var risks = await Engine.AssessRisksAsync(document);
        Generalizer.Find(document, risks, ProcessingMode.Extended, english: false);
        var extra = watch.Elapsed;

        output.WriteLine($"{text.Length:N0} Zeichen: Erkennung {detection.TotalMilliseconds:F0} ms, Vergröbern {extra.TotalMilliseconds:F0} ms ({extra / detection:P1})");
        (extra / detection).Should().BeLessThan(0.05, "Vergröbern darf Mascoro nicht merklich langsamer machen (gemessen 1,3 %, mit Organisationen 3,2 %, mit Haustieren und Hobbys 1,6 %)");
    }
}
