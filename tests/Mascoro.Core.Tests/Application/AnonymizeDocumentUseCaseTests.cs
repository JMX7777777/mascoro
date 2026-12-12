using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using FluentAssertions;

namespace Mascoro.Core.Tests.Application;

/// <summary>
/// Phase 10 — die vollständige Pipeline: Datei/Scan → Erkennung (Regeln + KI, in jedem Modus alles) → Platzhalter →
/// Angriffstest → Freigabe oder Sperre (mit Nachschwärzen) — und jeder Schritt im Audit-Log, nie mit Klartext.
/// </summary>
public sealed class AnonymizeDocumentUseCaseTests
{
    private const string Report = "/daten/Bericht_Wennekamp.txt";
    private const string ReportText = "Prüfer Jonas Wennekamp an Station Nordtor. Leck am Hellweg, Hellweg gesperrt.";

    private readonly PipelineFakes _f = new();

    public AnonymizeDocumentUseCaseTests()
    {
        _f.Files[Report] = ReportText;
        _f.Persons.Add("Jonas Wennekamp");
        _f.Stations.Add("Nordtor");
    }

    private AnonymizeDocumentUseCase UseCase() => new(_f, _f, _f, _f, _f, _f);
    private PipelineFakes Session() => _f;

    private Task<AnonymizationResult> Run(ProcessingMode mode = ProcessingMode.CriticalInfrastructure, string path = Report,
        IReadOnlyList<string>? redact = null, CancellationToken ct = default) =>
        UseCase().ExecuteAsync(new AnonymizationRequest(path, mode) { AdditionalRedactions = redact ?? [] }, Session(), ct);

    // ── Freigabe ────────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Clean_result_is_released_as_text_with_placeholders()
    {
        var result = await Run();

        var released = result.Should().BeOfType<AnonymizationReleased>().Subject;
        released.AnonymizedText.Should().NotContain("Wennekamp").And.NotContain("Nordtor").And.MatchRegex(@"\[Person 1 · [0-9A-Z]{4}\]");
        released.PlaceholderCount.Should().Be(2);
        released.Risk.Value.Should().Be(0);
        _f.Calls.Should().Equal("file", "dsgvo", "dvgw", "semantic", "tokenize", "attack");
    }

    [Theory]
    [InlineData(ProcessingMode.Standard)]
    [InlineData(ProcessingMode.Extended)]
    [InlineData(ProcessingMode.CriticalInfrastructure)]
    public async Task Every_mode_protects_everything(ProcessingMode mode)
    {
        // Entscheidung JMX (Phase 10): Modi unterscheiden sich nur im erlaubten Restrisiko, nicht in der Schutztiefe.
        var released = (AnonymizationReleased)await Run(mode);

        released.AnonymizedText.Should().NotContain("Nordtor", "DVGW-Betriebsdaten werden auch im Standard-Modus geschützt");
        _f.Calls.Should().Contain(["dvgw", "semantic", "attack"]);
    }

    [Fact]
    public async Task Ai_sees_what_the_rules_already_found()
    {
        await Run();

        _f.SemanticInput.Should().ContainSingle().Which.Entities.Select(e => e.OriginalValue).Should().Contain(["Jonas Wennekamp", "Nordtor"]);
    }

    [Fact]
    public async Task Release_is_logged_without_any_plain_text()
    {
        var released = (AnonymizationReleased)await Run();

        _f.Audit.Select(a => a.EventType).Should().Equal(AuditEventType.AttackSimulatorRun, AuditEventType.DocumentProcessed);
        _f.Audit.Should().OnlyContain(a => a.DocumentId == released.DocumentId && a.UserId == "operator-1");
        var processed = _f.Audit.Last().Details;
        processed.Should().Contain("Modus=CriticalInfrastructure").And.Contain("Platzhalter=2").And.Contain("sha256:");
        string.Join("|", _f.Audit.Select(a => a.Details)).Should()
            .NotContain("Wennekamp", "auch der Dateiname kann Namen enthalten").And.NotContain("Nordtor").And.NotContain("Hellweg");
    }

    // ── Sperre ──────────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Too_risky_result_is_blocked_and_its_placeholders_are_removed_from_the_vault()
    {
        _f.Attackable.Add(("Hellweg", "ST-04", 0.03));

        var result = await Run(ProcessingMode.CriticalInfrastructure);

        var blocked = result.Should().BeOfType<AnonymizationBlocked>().Subject;
        blocked.Risk.Value.Should().Be(0.03);
        _f.Originals.Should().BeEmpty("ohne Freigabe bleibt keine Zuordnung im Tresor");
        _f.DeletedDocuments.Should().ContainSingle("Zuordnungen und Code des Dokuments werden in einem Schritt gelöscht");
        _f.Audit.Select(a => a.EventType).Should().Equal(AuditEventType.AttackSimulatorRun, AuditEventType.RiskThresholdExceeded);
        _f.Audit.Last().Details.Should().Contain("ST-04").And.NotContain("Hellweg");
    }

    [Fact]
    public async Task The_same_small_risk_is_fine_in_standard_mode()
    {
        _f.Attackable.Add(("Hellweg", "ST-04", 0.03));

        (await Run(ProcessingMode.Standard)).Should().BeOfType<AnonymizationReleased>();
        _f.DeletedDocuments.Should().BeEmpty();
    }

    [Fact]
    public async Task Blocked_result_suggests_what_to_redact_but_not_the_whole_document()
    {
        _f.Attackable.Add(("Hellweg", "ST-04", 0.03));
        _f.CombinationRisk = true;   // KX-05 umfasst den ganzen Text — den kann man nicht schwärzen

        var blocked = (AnonymizationBlocked)await Run();

        blocked.SuggestedRedactions.Should().Equal("Hellweg");
        blocked.Preview.Should().Contain("Hellweg").And.NotContain("Wennekamp");
    }

    [Fact]
    public async Task Blocked_result_carries_no_originals_and_names_the_pattern()
    {
        _f.Attackable.Add(("Hellweg", "ST-04", 0.03));

        var blocked = (AnonymizationBlocked)await Run();

        blocked.Findings.Should().Equal(new BlockedFinding("Hellweg", "ST-04"));
    }

    // ── Phase 15c: Prüfen-Schritt und „Text einfügen“ ─────────────────────────────────────────────────────

    [Fact]
    public async Task Released_result_carries_the_originals()
    {
        var released = (AnonymizationReleased)await Run();

        released.Originals.Should().HaveCount(2);
        released.Originals.Values.Should().BeEquivalentTo(["Jonas Wennekamp", "Nordtor"]);
        released.Originals.Keys.Should().OnlyContain(k => released.AnonymizedText.Contains(k, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Pasted_text_is_protected_without_touching_the_disk()
    {
        _f.Files.Clear();

        var result = await UseCase().ExecuteAsync(AnonymizationRequest.FromText("Prüfer Jonas\u200B Wennekamp an Station Nordtor.", ProcessingMode.Standard), Session());

        var released = result.Should().BeOfType<AnonymizationReleased>().Subject;
        released.AnonymizedText.Should().NotContain("Wennekamp").And.NotContain("Nordtor");
        _f.Calls.Should().NotContain("file", "eingefügter Text wird nie als Datei gelesen oder geschrieben").And.NotContain("ocr");
        _f.Audit.Last().Details.Should().Contain("Format=eingefügt");
    }

    [Fact]
    public async Task Pasted_text_without_content_is_refused()
    {
        await FluentActions.Awaiting(() => UseCase().ExecuteAsync(AnonymizationRequest.FromText("  \n \u200B ", ProcessingMode.Standard), Session()))
            .Should().ThrowAsync<DocumentProcessingException>();
    }

    // ── Nachschwärzen (Entscheidung JMX) ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Redacting_the_suggestions_releases_the_document()
    {
        _f.Attackable.Add(("Hellweg", "ST-04", 0.03));
        var blocked = (AnonymizationBlocked)await Run();

        var result = await Run(redact: blocked.SuggestedRedactions);

        var released = result.Should().BeOfType<AnonymizationReleased>().Subject;
        released.AnonymizedText.Should().NotContain("Hellweg", "jedes Vorkommen wird ersetzt");
        released.PlaceholderCount.Should().Be(3, "zweimal „Hellweg“ ist ein Platzhalter (Phase 15b: die Attrappe fasst gleiche Werte zusammen wie die echte Engine)");
        _f.Audit.Last().Details.Should().Contain("Nachgeschwärzt=2");
    }

    [Fact]
    public async Task Redaction_also_covers_the_value_inside_longer_words()
    {
        // „Hellwegstraße“ verrät dasselbe wie „Hellweg“.
        _f.Files[Report] = "Leck am Hellweg, Zufahrt über die Hellwegstraße.";

        var released = (AnonymizationReleased)await Run(redact: ["Hellweg"]);

        released.AnonymizedText.Should().NotContain("Hellweg");
    }

    [Fact]
    public async Task Redaction_never_splits_what_the_detection_already_protects()
    {
        // „Nordtor“ ist schon als Station geschützt — eine Nachschwärzung von „Nord“ darf die Fundstelle nicht zerschneiden.
        var released = (AnonymizationReleased)await Run(redact: ["Nord"]);

        released.PlaceholderCount.Should().Be(2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_redaction_is_rejected(string value)
    {
        await FluentActions.Awaiting(() => Run(redact: [value])).Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task English_markers_are_used_when_asked()
    {
        // Phase 16: Die englische Oberfläche schützt mit englischen Bezeichnungen — auch nachgeschützte Stellen.
        var request = new AnonymizationRequest(Report, ProcessingMode.CriticalInfrastructure) { EnglishMarkers = true, AdditionalRedactions = ["Hellweg"] };

        var released = (AnonymizationReleased)await UseCase().ExecuteAsync(request, Session(), default);

        released.AnonymizedText.Should().MatchRegex(@"\[Person 1 · [0-9A-Z]{4}\]").And.Contain("[Station 1 · ");
        if (ReportText.Contains("Prüfprotokoll", StringComparison.Ordinal))
            released.AnonymizedText.Should().Contain("[Protected item 1 · ").And.NotContain("Geschützte Stelle");
    }

    [Fact]
    public async Task German_markers_stay_the_default()
    {
        var released = (AnonymizationReleased)await Run(redact: ["Prüfprotokoll"]);

        if (ReportText.Contains("Prüfprotokoll", StringComparison.Ordinal))
            released.AnonymizedText.Should().Contain("[Geschützte Stelle 1 · ");
    }

    // ── Eingang: Datei, Scan, nicht unterstützt ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Image_is_read_by_text_recognition()
    {
        _f.Scans["/scan/foto.png"] = "Prüfer Jonas Wennekamp vor Ort.";

        var released = (AnonymizationReleased)await Run(path: "/scan/foto.png");

        released.AnonymizedText.Should().StartWith("Prüfer [Person 1 · ");
        _f.Calls.Should().StartWith(["ocr", "dsgvo"]);
    }

    [Fact]
    public async Task Pdf_without_text_layer_is_read_by_text_recognition()
    {
        _f.Files["/scan/bericht.pdf"] = "  \n ";
        _f.Scans["/scan/bericht.pdf"] = "Station Nordtor geprüft.";

        var released = (AnonymizationReleased)await Run(path: "/scan/bericht.pdf");

        _f.Calls.Should().StartWith(["file", "ocr"]);
        released.AnonymizedText.Should().NotContain("Nordtor");
    }

    [Fact]
    public async Task Unsupported_format_is_rejected_and_logged()
    {
        await FluentActions.Awaiting(() => Run(path: "/daten/plan.dwg")).Should().ThrowAsync<DocumentProcessingException>();

        _f.Audit.Should().ContainSingle().Which.EventType.Should().Be(AuditEventType.DocumentRejected);
    }

    [Fact]
    public async Task Document_without_text_is_rejected()
    {
        _f.Files[Report] = " \n\t ";

        await FluentActions.Awaiting(() => Run()).Should().ThrowAsync<DocumentProcessingException>();
    }

    [Fact]
    public async Task Invisible_control_characters_are_removed_before_anything_else()
    {
        // Phase 14 — Richtungs-Umkehr (U+202E) & Co. ließen den Menschen anderes sehen, als die KI liest (Trojan Source);
        // weiche Trennzeichen und Null-Breite-Zeichen tragen keine Bedeutung. Entfernt wird VOR der Erkennung, damit Positionen stimmen.
        _f.Files[Report] = "Prüfer Jonas Wenne­kamp an Station Nord​tor.‮ Leck am Hellweg‬.﻿";

        var released = (await Run()).Should().BeOfType<AnonymizationReleased>().Subject;

        released.AnonymizedText.Should().NotContain("Wennekamp").And.NotContain("Nordtor").And.EndWith(" Leck am Hellweg.");
        released.AnonymizedText.Should().NotContainAny("­", "​", "‮", "‬", "﻿");
    }

    // ── Fail-Closed ─────────────────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("file")]
    [InlineData("dsgvo")]
    [InlineData("dvgw")]
    [InlineData("semantic")]
    [InlineData("tokenize")]
    [InlineData("attack")]
    public async Task Any_failing_step_aborts_without_output_and_leaves_no_placeholders(string step)
    {
        _f.FailAt = step;

        await FluentActions.Awaiting(() => Run()).Should().ThrowAsync<AnonymizationPipelineException>();

        _f.Originals.Should().BeEmpty("ohne Freigabe bleibt keine Zuordnung im Tresor");
        var rejected = _f.Audit.Should().ContainSingle(a => a.EventType == AuditEventType.DocumentRejected).Subject;
        rejected.Details.Should().Contain("AnonymizationPipelineException").And.NotContain("ausgefallen", "Fehlermeldungen kommen nicht ins Audit");
    }

    [Fact]
    public async Task No_text_is_released_if_the_release_cannot_be_logged()
    {
        _f.FailingAudit.Add(AuditEventType.DocumentProcessed);

        await FluentActions.Awaiting(() => Run()).Should().ThrowAsync<VaultException>();

        _f.Originals.Should().BeEmpty("ohne Freigabe bleibt keine Zuordnung im Tresor");
    }

    [Fact]
    public async Task Cancellation_aborts_and_cleans_up()
    {
        using var cts = new CancellationTokenSource();
        _f.CancelAt = cts;
        _f.CancelStep = "attack";

        await FluentActions.Awaiting(() => Run(ct: cts.Token)).Should().ThrowAsync<OperationCanceledException>();

        _f.StoredTokens.Should().NotBeEmpty();
        _f.Originals.Should().BeEmpty("ohne Freigabe bleibt keine Zuordnung im Tresor");
        _f.Audit.Should().ContainSingle(a => a.EventType == AuditEventType.DocumentRejected).Which.Details.Should().Contain("abgebrochen");
    }

    [Theory]
    [InlineData("", ProcessingMode.Standard)]
    [InlineData(Report, (ProcessingMode)7)]
    public async Task Invalid_request_is_rejected(string path, ProcessingMode mode)
    {
        var act = () => UseCase().ExecuteAsync(new AnonymizationRequest(path, mode), Session());

        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ── Rollen + Verlauf (Phase 11) ─────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Viewer)]
    public async Task Only_operators_may_anonymise(UserRole role)
    {
        _f.User = new Mascoro.Application.Sessions.CurrentUser("jemand", role);

        await FluentActions.Awaiting(() => Run()).Should().ThrowAsync<UnauthorizedAccessException>();

        _f.Calls.Should().BeEmpty("ohne Berechtigung wird die Datei nicht einmal gelesen");
        _f.Audit.Should().ContainSingle().Which.Should().BeEquivalentTo(new { EventType = AuditEventType.AccessDenied, UserId = "jemand" });
        _f.Audit[0].Details.Should().Be($"Aktion=Anonymisieren; Rolle={role}");
    }

    [Fact]
    public async Task Release_is_kept_in_the_history_with_the_signed_in_user()
    {
        _f.User = new Mascoro.Application.Sessions.CurrentUser("op.yilmaz", UserRole.Operator);

        var released = (AnonymizationReleased)await Run(ProcessingMode.Extended);

        _f.HistoryEntries.Should().ContainSingle().Which.Should().Be(
            (released.DocumentId, "op.yilmaz", ProcessingMode.Extended, 2, 0.0, released.AnonymizedText));
        _f.Audit.Should().OnlyContain(a => a.UserId == "op.yilmaz");
    }

    [Fact]
    public async Task Blocked_documents_do_not_enter_the_history()
    {
        _f.Attackable.Add(("Hellweg", "ST-04", 0.03));

        await Run();

        _f.HistoryEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task History_entry_is_taken_back_if_the_release_cannot_be_logged()
    {
        _f.FailingAudit.Add(AuditEventType.DocumentProcessed);

        await FluentActions.Awaiting(() => Run()).Should().ThrowAsync<VaultException>();

        _f.HistoryEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task No_release_without_history_entry()
    {
        _f.FailHistory = true;

        await FluentActions.Awaiting(() => Run()).Should().ThrowAsync<VaultException>();

        _f.Originals.Should().BeEmpty("ohne Freigabe bleibt keine Zuordnung im Tresor");
        _f.Audit.Select(a => a.EventType).Should().NotContain(AuditEventType.DocumentProcessed);
    }
}
