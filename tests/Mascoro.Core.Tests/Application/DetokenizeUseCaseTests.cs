using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using FluentAssertions;

namespace Mascoro.Core.Tests.Application;

/// <summary>
/// Phase 11 — KI-Antwort zurückwandeln: nur Operatoren, jede Rückwandlung im Audit-Log (ohne Inhalte),
/// manipulierte oder fremde Platzhalter → Abbruch und Eintrag.
/// </summary>
public sealed class DetokenizeUseCaseTests
{
    private readonly PipelineFakes _f = new();
    private readonly Guid _document;
    private readonly string _anonymised;

    public DetokenizeUseCaseTests()
    {
        _f.Files["/d/bericht.txt"] = "Prüfer Jonas Wennekamp an Station Nordtor.";
        _f.Persons.Add("Jonas Wennekamp");
        _f.Stations.Add("Nordtor");
        var released = (AnonymizationReleased)new AnonymizeDocumentUseCase(_f, _f, _f, _f, _f, _f)
            .ExecuteAsync(new AnonymizationRequest("/d/bericht.txt", ProcessingMode.Standard), _f).GetAwaiter().GetResult();
        _document = released.DocumentId;
        _anonymised = released.AnonymizedText;
        _f.Audit.Clear();
        _f.Calls.Clear();
    }

    private Task<DetokenizationResult> Run(string text, Guid? document = null) => new DetokenizeUseCase().ExecuteAsync(text, document, _f);

    [Fact]
    public async Task Operator_gets_the_ai_answer_back_with_the_original_values()
    {
        var result = await Run("Zusammenfassung: " + _anonymised, _document);

        result.Text.Should().Be("Zusammenfassung: Prüfer Jonas Wennekamp an Station Nordtor.");
        result.DocumentId.Should().Be(_document);
        result.PlaceholderCount.Should().Be(2);
    }

    [Fact]
    public async Task Result_carries_the_repaired_answer_and_its_originals_for_the_side_by_side_view()
    {
        var result = await Run("Zusammenfassung: " + _anonymised, _document);

        result.Answer.Should().Be("Zusammenfassung: " + _anonymised, "links steht die (reparierte) Antwort");
        var rebuilt = result.Originals.Aggregate(result.Answer, (text, pair) => text.Replace(pair.Key, pair.Value, StringComparison.Ordinal));
        rebuilt.Should().Be(result.Text);
        result.Originals.Should().HaveCount(2);
    }

    [Fact]
    public async Task Document_is_found_from_the_placeholders_if_not_given()
    {
        var result = await Run(_anonymised);

        result.DocumentId.Should().Be(_document);
        _f.DetokenizedFor.Should().Equal(_document);
    }

    [Fact]
    public async Task Every_return_is_logged_without_content()
    {
        await Run(_anonymised);

        var entry = _f.Audit.Should().ContainSingle().Subject;
        entry.Should().BeEquivalentTo(new { EventType = AuditEventType.TokenRetrieved, DocumentId = (Guid?)_document, UserId = "operator-1" });
        entry.Details.Should().Be("Platzhalter=2");
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Viewer)]
    public async Task Other_roles_are_refused_and_logged(UserRole role)
    {
        _f.User = new CurrentUser("jemand", role);

        await FluentActions.Awaiting(() => Run(_anonymised, _document)).Should().ThrowAsync<UnauthorizedAccessException>();

        _f.Calls.Should().NotContain("detokenize");
        _f.Audit.Should().ContainSingle().Which.Details.Should().Be($"Aktion=Zurückwandeln; Rolle={role}");
        _f.Audit[0].EventType.Should().Be(AuditEventType.AccessDenied);
    }

    [Fact]
    public async Task Forged_placeholder_aborts_and_is_logged()
    {
        var forged = _anonymised + " [Person 9 · ZZZZ]";

        await FluentActions.Awaiting(() => Run(forged, _document)).Should().ThrowAsync<TokenVerificationException>();

        _f.Audit.Should().ContainSingle().Which.EventType.Should().Be(AuditEventType.TokenVerificationFailed);
    }

    [Fact]
    public async Task Unknown_placeholder_without_document_is_refused()
    {
        await FluentActions.Awaiting(() => Run("Text [Person 1 · ZZZZ]"))
            .Should().ThrowAsync<TokenVerificationException>();

        _f.Audit.Should().ContainSingle().Which.EventType.Should().Be(AuditEventType.TokenVerificationFailed);
    }

    [Fact]
    public async Task Damaged_placeholder_without_document_keeps_kind_and_excerpt()
    {
        _f.NextDetokenizeError = new TokenVerificationException("Beschädigter Platzhalter", VerificationFailure.Damaged, "[Person 1 · K7");
        var error = (await FluentActions.Awaiting(() => Run("Antwort mit [Person 1 · K7"))
            .Should().ThrowAsync<TokenVerificationException>()).Which;

        error.Kind.Should().Be(VerificationFailure.Damaged);
        error.Excerpt.Should().Be("[Person 1 · K7");
    }

    [Theory]
    [InlineData("Antwort mit [Person 1 · K7")]
    [InlineData("Antwort mit [Person · K7Q2]")]
    public async Task Damaged_placeholders_without_document_are_refused(string answer)
    {
        await FluentActions.Awaiting(() => Run(answer)).Should().ThrowAsync<TokenVerificationException>();

        _f.Audit.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { EventType = AuditEventType.TokenVerificationFailed, Details = "Grund=beschädigte Platzhalter" });
    }

    [Fact]
    public async Task Answer_without_placeholders_comes_back_unchanged()
    {
        var result = await Run("Die KI hat nur allgemein geantwortet.");

        result.Should().BeEquivalentTo(new
        {
            DocumentId = (Guid?)null, Text = "Die KI hat nur allgemein geantwortet.", PlaceholderCount = 0, Repaired = 0,
            Answer = "Die KI hat nur allgemein geantwortet.", Originals = new Dictionary<string, string>(),
        });
    }

    [Fact]
    public async Task No_text_without_audit_entry()
    {
        _f.FailingAudit.Add(AuditEventType.TokenRetrieved);

        await FluentActions.Awaiting(() => Run(_anonymised)).Should().ThrowAsync<VaultException>();
    }

    // ── Phase 15b: Platzhalter ohne Code ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Answer_without_codes_asks_for_the_document()
    {
        var error = (await FluentActions.Awaiting(() => Run("[Person 1] war an [Station 1]."))
            .Should().ThrowAsync<TokenVerificationException>()).Which;

        error.Message.Should().Be("Die KI hat die Kennungen entfernt — bitte das Dokument auswählen.");
        error.Kind.Should().Be(VerificationFailure.CodesMissing);
        _f.Audit.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { EventType = AuditEventType.TokenVerificationFailed, Details = "Grund=Kennungen fehlen" });
    }

    [Fact]
    public async Task Answer_without_codes_works_when_the_document_is_given()
    {
        var result = await Run("[Person 1] war an [Station 1].", _document);

        result.Text.Should().Be("Jonas Wennekamp war an Nordtor.");
        result.PlaceholderCount.Should().Be(2);
    }

    [Fact]
    public async Task Document_is_found_from_the_code()
    {
        _f.FindDocumentCalls.Clear();

        await Run(_anonymised);

        _f.FindDocumentCalls.Should().ContainSingle().Which.Should().MatchRegex("^[0-9A-Z]{4}$");
    }

    // ── Phase 13: von der KI veränderte Platzhalter ─────────────────────────────────────────────────────

    [Fact]
    public async Task Placeholders_changed_by_the_ai_are_repaired_first()
    {
        var result = await Run("Antwort: " + _anonymised.ToUpperInvariant().Replace("PRÜFER", "Prüfer", StringComparison.Ordinal));

        result.DocumentId.Should().Be(_document, "das Dokument wird erst nach der Reparatur erkannt");
        result.Text.Should().Be("Antwort: Prüfer Jonas Wennekamp AN STATION Nordtor.");
        result.Repaired.Should().Be(2);
        _f.Audit.Should().ContainSingle().Which.Details.Should().Be("Platzhalter=2; Repariert=2");
    }

    [Fact]
    public async Task Without_repairs_the_log_entry_stays_as_before()
    {
        await Run(_anonymised);

        _f.Audit.Should().ContainSingle().Which.Details.Should().Be("Platzhalter=2");
    }

    [Fact]
    public async Task Other_roles_are_refused_before_anything_is_looked_up()
    {
        _f.User = new CurrentUser("admin.krause", UserRole.Admin);

        await FluentActions.Awaiting(() => Run(_anonymised.ToUpperInvariant())).Should().ThrowAsync<UnauthorizedAccessException>();

        _f.Calls.Should().NotContain("repair");
    }
}
