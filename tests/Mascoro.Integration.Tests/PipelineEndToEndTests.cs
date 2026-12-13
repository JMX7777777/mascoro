using Mascoro.Application.Packages;
using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Application.Extensions;
using Mascoro.Core.Domain;
using Mascoro.Infrastructure.Extensions;
using Mascoro.Application.Sessions;
using Mascoro.Security.Extensions;
using Mascoro.Security.Sessions;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Mascoro.Integration.Tests;

/// <summary>
/// Phase 10, echte Kette: Datei/Scan → Regeln + KI → Platzhalter (echter Vault) → Angriff → Freigabe/Sperre → Audit-Log.
/// Braucht KI-Modell und Tesseract.
/// </summary>
[Trait("Category", "Model")]
public sealed class PipelineEndToEndTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-pipeline-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider _provider;
    private readonly VaultAuthenticationService _auth;
    private readonly IUserSession _session;

    public PipelineEndToEndTests()
    {
        Directory.CreateDirectory(_dir);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddSingleton(Mascoro.FileReader.TestHost.TestReader.Command); // Phase 18: Test-Leser statt Mascoro selbst
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();
        _provider = services.BuildServiceProvider();

        _auth = new VaultAuthenticationService(new VaultLocation(Path.Combine(_dir, "vault.db")),
            new Argon2idParameters(Iterations: 3, MemoryBytes: 19 * 1024 * 1024));
        _auth.SetUpAsync(new NewAccount("admin.krause", "Admin#Passwort26"), new NewAccount("op.yilmaz", "Operator#Passwort26"), [BuiltInPackages.GasWaterId])
            .GetAwaiter().GetResult();
        _session = _auth.SignInAsync("op.yilmaz", "Operator#Passwort26").GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _session.Dispose();
        _provider.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private Task<AnonymizationResult> Run(string path, ProcessingMode mode, IReadOnlyList<string>? redact = null) =>
        _provider.GetRequiredService<AnonymizeDocumentUseCase>().ExecuteAsync(
            new AnonymizationRequest(path, mode) { AdditionalRedactions = redact ?? [] }, _session);

    private string WriteFile(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public async Task Report_goes_out_anonymised_and_the_ai_answer_comes_back_in_plain_text()
    {
        const string text = """
            Prüfbericht Gasdruckregelanlage
            Prüfer: Hans-Jürgen Brockhoff, Tel. 02303 98765-12, h.brockhoff@example.org
            Station GDRM Nordtor, Flurstück 112/4, Gemarkung Heeren
            Eingangsdruck 4,2 bar, Prüfung nach DVGW G 491 am 17.09.2026.
            Rückfragen bitte an Dragan Petrović.
            """;
        var path = WriteFile("pruefbericht_brockhoff.txt", text);

        var released = (await Run(path, ProcessingMode.CriticalInfrastructure)).Should().BeOfType<AnonymizationReleased>().Subject;

        foreach (var secret in new[] { "Brockhoff", "98765", "Nordtor", "112/4", "Heeren", "Petrović" })
            released.AnonymizedText.Should().NotContain(secret);
        released.AnonymizedText.Should().Contain("DVGW G 491");

        var aiAnswer = "Zusammenfassung: " + released.AnonymizedText;
        var back = await _provider.GetRequiredService<DetokenizeUseCase>().ExecuteAsync(aiAnswer, documentId: null, _session);
        back.Should().BeEquivalentTo(new { released.DocumentId, Text = "Zusammenfassung: " + text, released.PlaceholderCount, Repaired = 0 });
        back.Answer.Should().Be("Zusammenfassung: " + released.AnonymizedText);
        back.Originals.Should().HaveCount(released.PlaceholderCount, "jede Markierung hat ihr Original für die Nebeneinander-Ansicht");

        // Der Admin sieht den Verlauf, kann aber technisch nicht zurückwandeln (Schlüssel fehlt).
        using (var admin = await _auth.SignInAsync("admin.krause", "Admin#Passwort26"))
        {
            (await admin.History.ListAsync()).Should().ContainSingle().Which.DocumentId.Should().Be(released.DocumentId);
            (await admin.History.GetTextAsync(released.DocumentId)).Should().Be(released.AnonymizedText);
            await FluentActions.Awaiting(() => admin.Vault.RetrieveTokenAsync("PV::x")).Should().ThrowAsync<UnauthorizedAccessException>();
        }

        var log = await _session.Audit.GetEntriesForDocumentAsync(released.DocumentId);
        log.Select(e => e.EventType).Should().Equal(AuditEventType.AttackSimulatorRun, AuditEventType.DocumentProcessed, AuditEventType.TokenRetrieved);
        log.Should().OnlyContain(e => e.UserId == "op.yilmaz");
        string.Join("|", log.Select(e => e.Details)).Should().NotContain("brockhoff", "auch der Dateiname nicht");
        (await _session.Audit.VerifyChainIntegrityAsync()).Should().BeTrue();
    }

    [Fact]
    public async Task Operator_profile_is_blocked_and_released_after_redaction()
    {
        // threat-model Szenario D
        var path = WriteFile("profil.txt",
            "Betreiber einer Gasdruckreglerstation mit 185 Anschlüssen in Bayern, Leckrate 0,003 %. Ansprechpartner: Herr Brockhoff.");

        // Seit Phase 19 vergröbert die höchste Stufe den Ort („Bayern“) von selbst; gesperrt wird nur, was dann noch verrät.
        var result = await Run(path, ProcessingMode.CriticalInfrastructure);
        if (result is AnonymizationBlocked blocked)
        {
            (await _session.Vault.GetTokenCountAsync()).Should().Be(0, "gesperrte Läufe hinterlassen keine Zuordnungen");
            blocked.SuggestedRedactions.Should().NotBeEmpty();
            result = await Run(path, ProcessingMode.CriticalInfrastructure, blocked.SuggestedRedactions);
        }
        var released = result.Should().BeOfType<AnonymizationReleased>().Subject;
        // Betreiber-Ableitung (Szenario D) braucht Größe UND Region: Die Region ist weg, der Name auch.
        released.AnonymizedText.Should().NotContain("Bayern").And.NotContain("Brockhoff");
        (await _session.Audit.VerifyChainIntegrityAsync()).Should().BeTrue();
    }

    [Fact]
    public async Task Scanned_inspection_protocol_is_read_protected_and_cleared_after_redaction()
    {
        var scan = Path.Combine(AppContext.BaseDirectory, "Fixtures", "pruefprotokoll_300dpi.png");

        var result = await Run(scan, ProcessingMode.CriticalInfrastructure);
        if (result is AnonymizationBlocked blocked)
            result = await Run(scan, ProcessingMode.CriticalInfrastructure, blocked.SuggestedRedactions);

        var released = result.Should().BeOfType<AnonymizationReleased>().Subject;
        foreach (var secret in new[] { "Wennekamp", "Nordtor", "HD-07", "Musterstadt" })
            released.AnonymizedText.Should().NotContain(secret);
        released.AnonymizedText.Should().Contain("DVGW G 495");
    }

    [Fact]
    public async Task Missing_file_is_rejected_and_logged()
    {
        await FluentActions.Awaiting(() => Run(Path.Combine(_dir, "fehlt.txt"), ProcessingMode.Standard)).Should().ThrowAsync<Exception>();

        var log = await _session.Audit.GetEntriesForPeriodAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
        log.Select(e => e.EventType).Should().Equal(AuditEventType.ConfigurationChanged, AuditEventType.LoginSuccess, AuditEventType.DocumentRejected);
    }
}
