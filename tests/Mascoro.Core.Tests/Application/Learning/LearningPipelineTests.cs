using FluentAssertions;
using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Core.Domain;
using Xunit;

namespace Mascoro.Core.Tests.Application.Learning;

/// <summary>
/// Phase 15d: Was der Bearbeiter zusätzlich schützt, merkt sich Mascoro beim Freigeben — und schützt es künftig von selbst.
/// Nur stärker, nie schwächer: bei Sperre wird nichts gelernt; scheitert das Lernen, gibt es keinen Text (Fail-Closed).
/// </summary>
public sealed class LearningPipelineTests
{
    private const string Report = "/daten/bericht.txt";
    private const string Next = "/daten/naechster.txt";
    private readonly PipelineFakes _f = new();

    public LearningPipelineTests()
    {
        _f.Files[Report] = "Leck am Hellweg, Zufahrt gesperrt.";
        _f.Files[Next] = "Neues Leck am hellweg. Des Hellwegs Zufahrt.";
    }

    private Task<AnonymizationResult> Run(string path, params string[] redact) =>
        new AnonymizeDocumentUseCase(_f, _f, _f, _f, _f, _f)
            .ExecuteAsync(new AnonymizationRequest(path, ProcessingMode.CriticalInfrastructure) { AdditionalRedactions = redact }, _f);

    [Fact]
    public async Task Learned_term_is_protected_in_next_document()
    {
        await Run(Report, "Hellweg");

        var next = (AnonymizationReleased)await Run(Next);

        next.AnonymizedText.Should().NotContainEquivalentOf("hellweg");
        next.LearnedCount.Should().Be(0, "nichts Neues markiert");
    }

    [Fact]
    public async Task Additional_redactions_are_learned_on_release()
    {
        var released = (AnonymizationReleased)await Run(Report, "Hellweg", "Zufahrt");

        released.LearnedCount.Should().Be(2);
        _f.Learned.Terms.Select(t => t.Value).Should().BeEquivalentTo("Hellweg", "Zufahrt");
        _f.Learned.Terms.Should().OnlyContain(t => t.Type == EntityType.Unknown);
    }

    [Fact]
    public async Task Nothing_is_learned_when_blocked()
    {
        _f.Attackable.Add(("Hellweg", "ST-01", 0.5));

        (await Run(Report, "Zufahrt")).Should().BeOfType<AnonymizationBlocked>();

        _f.Learned.Terms.Should().BeEmpty();
        _f.Audit.Should().NotContain(a => a.EventType == AuditEventType.TermLearned);
    }

    [Fact]
    public async Task Learning_is_audited_with_count_only()
    {
        await Run(Report, "Hellweg");

        var entry = _f.Audit.Should().ContainSingle(a => a.EventType == AuditEventType.TermLearned).Subject;
        entry.Details.Should().Be("Anzahl=1").And.NotContain("Hellweg");
    }

    [Fact]
    public async Task Already_known_terms_are_not_audited_again()
    {
        await Run(Report, "Hellweg");
        await Run(Report, "Hellweg");

        _f.Audit.Count(a => a.EventType == AuditEventType.TermLearned).Should().Be(1);
    }

    [Fact]
    public async Task Hits_update_last_seen()
    {
        var old = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await _f.Learned.AddAsync(["Hellweg", "Gasthof"], EntityType.Unknown);
        for (var i = 0; i < _f.Learned.Terms.Count; i++)
            _f.Learned.Terms[i] = _f.Learned.Terms[i] with { LastSeen = old };
        var before = _f.Learned.Terms.ToDictionary(t => t.Value, t => t.LastSeen);

        await Run(Next);

        _f.Learned.Terms.Single(t => t.Value == "Hellweg").LastSeen.Should().BeAfter(before["Hellweg"]);
        _f.Learned.Terms.Single(t => t.Value == "Gasthof").LastSeen.Should().Be(before["Gasthof"]);
    }

    [Fact]
    public async Task Failure_while_learning_returns_no_text_and_removes_history()
    {
        _f.Learned.FailOnWrite = true;

        await FluentActions.Awaiting(() => Run(Report, "Hellweg")).Should().ThrowAsync<IOException>();

        _f.HistoryEntries.Should().BeEmpty();
        _f.Originals.Should().BeEmpty("ohne Freigabe bleibt keine Zuordnung im Tresor");
    }
}
