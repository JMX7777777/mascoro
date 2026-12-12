using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Mascoro.Application.Common;
using Mascoro.Application.Learning;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Xunit;

namespace Mascoro.Core.Tests.Application.Learning;

/// <summary>
/// Phase 15d: Gelernte Begriffe ansehen und löschen (nur Bearbeiter) und automatisch vergessen nach 365 Tagen ohne Treffer
/// (DSGVO Art. 5 (1) e, Speicherbegrenzung) — protokolliert nur mit Anzahl.
/// </summary>
public sealed class LearnedTermsUseCaseTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly FakeTimeProvider _clock = new(Start);
    private readonly PipelineFakes _f = new();
    private readonly LearnedTermsUseCase _useCase;

    public LearnedTermsUseCaseTests() => _useCase = new LearnedTermsUseCase(_clock);

    private void Seen(string value, DateTimeOffset lastSeen) =>
        _f.Learned.Terms.Add(new(Guid.CreateVersion7(), value, EntityType.Unknown, lastSeen, lastSeen));

    private PipelineFakes As(UserRole role)
    {
        _f.User = new CurrentUser(role == UserRole.Operator ? "op.yilmaz" : "jemand", role);
        _f.Learned.Allowed = role == UserRole.Operator;
        return _f;
    }

    [Fact]
    public async Task ForgetUnseen_removes_after_365_days_and_audits_count()
    {
        Seen("Hellweg", Start);
        Seen("Linde", Start.AddDays(10));
        _clock.Advance(TimeSpan.FromDays(366));

        (await _useCase.ForgetUnseenAsync(As(UserRole.Admin))).Should().Be(1);

        _f.Learned.Terms.Select(t => t.Value).Should().Equal("Linde");
        var entry = _f.Audit.Should().ContainSingle(a => a.EventType == AuditEventType.TermForgotten).Subject;
        entry.Details.Should().Be("Anzahl=1; Grund=365 Tage ohne Treffer");
    }

    [Fact]
    public async Task ForgetUnseen_without_expired_terms_logs_nothing()
    {
        Seen("Hellweg", Start);
        _clock.Advance(TimeSpan.FromDays(364));

        (await _useCase.ForgetUnseenAsync(As(UserRole.Operator))).Should().Be(0);

        _f.Audit.Should().BeEmpty();
    }

    [Fact]
    public async Task Operator_lists_terms()
    {
        Seen("Hellweg", Start);

        (await _useCase.ListAsync(As(UserRole.Operator))).Select(t => t.Value).Should().Equal("Hellweg");
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Viewer)]
    public async Task Only_operator_lists_and_removes(UserRole role)
    {
        Seen("Hellweg", Start);
        var id = _f.Learned.Terms[0].Id;
        var session = As(role);

        await FluentActions.Awaiting(() => _useCase.ListAsync(session)).Should().ThrowAsync<UnauthorizedAccessException>();
        await FluentActions.Awaiting(() => _useCase.RemoveAsync(session, id)).Should().ThrowAsync<UnauthorizedAccessException>();

        _f.Learned.Terms.Should().HaveCount(1);
        _f.Audit.Where(a => a.EventType == AuditEventType.AccessDenied).Should().HaveCount(2);
    }

    [Fact]
    public async Task Remove_audits_TermForgotten_without_value()
    {
        Seen("Hellweg", Start);

        await _useCase.RemoveAsync(As(UserRole.Operator), _f.Learned.Terms[0].Id);

        _f.Learned.Terms.Should().BeEmpty();
        var entry = _f.Audit.Should().ContainSingle(a => a.EventType == AuditEventType.TermForgotten).Subject;
        entry.Details.Should().Be("Anzahl=1; Grund=gelöscht");
        entry.UserId.Should().Be("op.yilmaz");
    }

    [Fact]
    public async Task Removing_an_unknown_term_logs_nothing()
    {
        await _useCase.RemoveAsync(As(UserRole.Operator), Guid.CreateVersion7());

        _f.Audit.Should().BeEmpty();
    }
}
