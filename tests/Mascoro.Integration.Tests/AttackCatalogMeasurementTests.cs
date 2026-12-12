using Mascoro.Core.Domain;
using Mascoro.Infrastructure.Detection;
using Mascoro.Infrastructure.Semantic;
using Mascoro.Infrastructure.Tests.Detection;
using Mascoro.Infrastructure.Tests.Semantic;
using Mascoro.Security.Attacks;
using Mascoro.Security.Tokens;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit.Abstractions;

namespace Mascoro.Integration.Tests;

/// <summary>
/// Ehrliche Messung des Angriffstests über die Prüfkataloge 1–3: jeder Text wird anonymisiert und dann angegriffen.
/// Fragen: (1) Wie oft sperrt der Test ein Dokument, in dem nichts durchgerutscht ist (Fehlalarm)?
/// (2) Wie oft bemerkt er, dass doch etwas durchgerutscht ist?
/// </summary>
[Trait("Category", "Model")]
public sealed class AttackCatalogMeasurementTests(ITestOutputHelper output) : IDisposable
{
    private static readonly SemanticPrivacyEngine Semantic = new();
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-attack-measure", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task Attack_on_anonymised_catalogues_blocks_rarely_without_reason()
    {
        Directory.CreateDirectory(_dir);
        using var vault = SqliteVaultRepository.Create(Path.Combine(_dir, "vault.db"), "Leitstelle#2026",
            new Argon2idParameters(Iterations: 3, MemoryBytes: 19 * 1024 * 1024));
        var tokens = new TokenEngine(vault);
        var simulator = new AttackSimulator(new DsgvoEngine(), new DvgwEngine(), Semantic);

        string[] samples = [.. DsgvoCatalog.Samples, .. DvgwCatalog.Samples, .. HoldoutCatalog.Samples, .. SemanticCatalog.Samples,
            .. DsgvoCatalog.Negatives, .. DvgwCatalog.Negatives, .. SemanticCatalog.Negatives];

        int clean = 0, cleanBlockedStandard = 0, cleanBlockedCritical = 0, leaking = 0, leakNoticed = 0;
        foreach (var sample in samples)
        {
            var annotated = AnnotatedText.Parse(sample);
            var document = new Document(Guid.CreateVersion7(), "/katalog.txt", annotated.Text, []);
            var detected = await Semantic.AnalyzeContextAsync(
                await new DvgwEngine().DetectDvgwEntitiesAsync(await new DsgvoEngine().DetectEntitiesAsync(document)));
            var (anonymised, _) = await tokens.TokenizeAsync(detected);
            var score = await simulator.SimulateAsync(anonymised);

            // Durchgerutscht = ein markierter Wert steht noch wörtlich im anonymisierten Text.
            // Platzhalter vorher ausblenden: kurze Werte („12“, „1“) kommen sonst zufällig in Nummer oder Code vor.
            var visible = PlaceholderFormat.Canonical.Replace(anonymised.RawText, "⟨Platzhalter⟩");
            var leaked = annotated.Expected.Where(e => visible.Contains(e.Value, StringComparison.Ordinal)).ToList();
            if (leaked.Count == 0)
            {
                clean++;
                if (!score.IsAcceptableForMode(RiskScore.StandardThreshold)) cleanBlockedStandard++;
                if (!score.IsAcceptableForMode(RiskScore.CriticalInfrastructureThreshold))
                {
                    cleanBlockedCritical++;
                    output.WriteLine($"KRITIS-Sperre ohne Leck ({score.Value:P1}): {string.Join(" | ", score.Findings.Select(f => f.Split(" (")[0]))}");
                }
            }
            else
            {
                leaking++;
                if (score.Value > 0) leakNoticed++;
                output.WriteLine($"{(score.Value > 0 ? "bemerkt " : "UNBEMERKT")} ({score.Value:P1}) Leck {string.Join(", ", leaked.Select(l => l.Type))}");
            }
        }

        output.WriteLine($"Texte ohne Leck: {clean}, davon gesperrt Standard {cleanBlockedStandard}, KRITIS {cleanBlockedCritical}");
        output.WriteLine($"Texte mit Leck: {leaking}, davon bemerkt {leakNoticed}");
        // Gemessen 2026-12-04 (Phase 10, KI liest Platzhalter als Wort): Standard 1/285, KRITIS 8/285 — nur noch echte
        // Hinweise (Ortsnamen, Uhrzeiten, Behörde mit Ort), die das Nachschwärzen löst.
        ((double)cleanBlockedStandard / clean).Should().BeLessThanOrEqualTo(0.01, "Fehlsperren im Standard-Modus machen das Werkzeug unbrauchbar");
        ((double)cleanBlockedCritical / clean).Should().BeLessThanOrEqualTo(0.04);
        // Gemessen 2026-12-04: 3 von 9 Lecks bemerkt (alle Lecks aus Prüfkatalog 2). Der Angriff nutzt dieselben
        // Erkennungs-Engines und erbt deren blinde Flecken (Bericht §5). Nicht auf Katalog 2 abstimmen! Darf nur steigen.
        leakNoticed.Should().BeGreaterThanOrEqualTo(3);
    }
}
