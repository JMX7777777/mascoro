using Mascoro.Core.Domain;
using Mascoro.Infrastructure.Detection;
using Mascoro.Security.Tokens;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Integration.Tests;

/// <summary>Erkennung (Phase 5) → Platzhalter (Phase 6) → KI-Antwort zurückwandeln, mit echtem Vault.</summary>
public sealed class DetectAndTokenizeTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-e2e-tests", Guid.NewGuid().ToString("N"));

    public DetectAndTokenizeTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task Detected_values_leave_the_device_only_as_placeholders_and_come_back_intact()
    {
        const string text = """
            Störungsmeldung vom 12.03.2026
            Melder: Herr Jonas Wennekamp, Tel. 0201 1234567, jonas.wennekamp@example.org
            An der Station GDRM Nordtor wurde ein Eingangsdruck von 4,2 bar gemessen (Grenzwert nach DVGW G 491).
            Wennekamp bittet um Rückruf.
            """;
        var document = new Document(Guid.CreateVersion7(), "/test/meldung.txt", text, []);

        var detected = await new DvgwEngine().DetectDvgwEntitiesAsync(await new DsgvoEngine().DetectEntitiesAsync(document));
        detected.Entities.Should().NotBeEmpty();

        using var vault = SqliteVaultRepository.Create(Path.Combine(_dir, "vault.db"), "Leitstelle#2026",
            new Argon2idParameters(Iterations: 3, MemoryBytes: 19 * 1024 * 1024));
        var engine = new TokenEngine(vault);

        var (anonymized, tokens) = await engine.TokenizeAsync(detected);

        foreach (var entity in detected.Entities)
            anonymized.RawText.Should().NotContain(entity.OriginalValue);
        anonymized.RawText.Should().Contain("DVGW G 491", "öffentliche Regelwerke bleiben für die KI lesbar");
        tokens.Select(t => t.Value).Should().OnlyHaveUniqueItems();

        // Die „KI“ gibt den Text umformuliert zurück — die Platzhalter bleiben erhalten.
        var aiAnswer = "Zusammenfassung:\n" + anonymized.RawText.Replace("Störungsmeldung", "Meldung");
        var restored = await engine.DetokenizeAsync(aiAnswer, document.Id, UserRole.Operator);

        restored.Should().Be("Zusammenfassung:\n" + text.Replace("Störungsmeldung", "Meldung"));
    }
}
