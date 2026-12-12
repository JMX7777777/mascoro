using Mascoro.Core.Domain;
using Mascoro.Infrastructure.Detection;
using Mascoro.Infrastructure.Semantic;
using Mascoro.Security.Attacks;
using Mascoro.Security.Tokens;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit.Abstractions;

namespace Mascoro.Integration.Tests;

/// <summary>
/// Red-Team gegen die echte Kette: Regeln → KI → Platzhalter (echter Vault) → Angriff.
/// Braucht das KI-Modell (scripts/download-models).
/// </summary>
[Trait("Category", "Model")]
public sealed class AttackAfterAnonymisationTests(ITestOutputHelper output) : IDisposable
{
    private static readonly SemanticPrivacyEngine Semantic = new();
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-attack-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private static AttackSimulator Simulator() => new(new DsgvoEngine(), new DvgwEngine(), Semantic);

    private async Task<Document> Anonymise(string text)
    {
        Directory.CreateDirectory(_dir);
        var document = new Document(Guid.CreateVersion7(), "/bericht.txt", text, []);
        var detected = await Semantic.AnalyzeContextAsync(
            await new DvgwEngine().DetectDvgwEntitiesAsync(await new DsgvoEngine().DetectEntitiesAsync(document)));

        using var vault = SqliteVaultRepository.Create(Path.Combine(_dir, $"{Guid.NewGuid():N}.db"), "Leitstelle#2026",
            new Argon2idParameters(Iterations: 3, MemoryBytes: 19 * 1024 * 1024));
        var (anonymised, _) = await new TokenEngine(vault).TokenizeAsync(detected);
        return anonymised;
    }

    private void Report(string label, RiskScore score)
    {
        output.WriteLine($"{label}: Restrisiko {score.Value:P2}");
        foreach (var f in score.Findings)
            output.WriteLine("  " + f);
    }

    private const string InspectionReport = """
        Prüfbericht Gasdruckregelanlage
        Prüfer: Hans-Jürgen Brockhoff, Tel. 02303 98765-12, h.brockhoff@example.org
        Station GDRM Nordtor, Flurstück 112/4, Gemarkung Heeren
        Eingangsdruck 4,2 bar, Ausgangsdruck 23 mbar, Prüfung nach DVGW G 491 am 17.09.2026.
        Rückfragen bitte an Dragan Petrović.
        """;

    [Fact]
    public async Task Raw_report_is_attacked_successfully_and_blocked()
    {
        var score = await Simulator().SimulateAsync(new Document(Guid.CreateVersion7(), "/roh.txt", InspectionReport, []));

        Report("Roh", score);
        score.Value.Should().BeGreaterThanOrEqualTo(0.95);
        score.IsAcceptableForMode(RiskScore.StandardThreshold).Should().BeFalse();
    }

    [Fact]
    public async Task Anonymised_report_withstands_the_attack_even_in_critical_infrastructure_mode()
    {
        var anonymised = await Anonymise(InspectionReport);

        var score = await Simulator().SimulateAsync(anonymised);

        Report("Anonymisiert", score);
        score.IsAcceptableForMode(RiskScore.CriticalInfrastructureThreshold).Should().BeTrue(string.Join("; ", score.Findings));
    }

    [Fact]
    public async Task Operator_profile_from_threat_model_scenario_D_is_caught_after_anonymisation()
    {
        // Namen und Adressen sind geschwärzt — trotzdem passen nur wenige Betreiber auf dieses Profil.
        var anonymised = await Anonymise(
            "Betreiber einer Gasdruckreglerstation mit 185 Anschlüssen in Bayern, Leckrate 0,003 %. Ansprechpartner: Herr Brockhoff.");

        var score = await Simulator().SimulateAsync(anonymised);

        Report("Szenario D", score);
        score.Findings.Should().Contain(f => f.StartsWith("BT-06"));
        score.IsAcceptableForMode(RiskScore.CriticalInfrastructureThreshold).Should().BeFalse("im KRITIS-Modus wird das Profil gesperrt");
        anonymised.RawText.Should().NotContain("Brockhoff");
    }
}
