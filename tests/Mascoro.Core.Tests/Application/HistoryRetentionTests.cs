using Mascoro.Application.Common;
using Mascoro.Application.History;
using Mascoro.Application.Repositories;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;

namespace Mascoro.Core.Tests.Application;

/// <summary>
/// Phase 13 — Aufbewahrungsfrist des Verlaufs (Entscheidung: Standard 90 Tage, Admin stellt ein, Löschen wird protokolliert).
/// </summary>
public sealed class HistoryRetentionTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly PipelineFakes _f = new();
    private readonly FakeTimeProvider _clock = new(Start);
    private readonly HistoryRetentionUseCase _useCase;

    public HistoryRetentionTests() => _useCase = new HistoryRetentionUseCase(_clock);

    private void Released(Guid id, DateTimeOffset at)
    {
        _f.Now = at;
        _f.AddAsync(id, "op.yilmaz", ProcessingMode.Standard, 1, 0, "Text").GetAwaiter().GetResult();
        _f.Now = null;
    }

    private PipelineFakes As(UserRole role)
    {
        _f.User = new CurrentUser(role == UserRole.Admin ? "admin.krause" : "jemand", role);
        return _f;
    }

    [Fact]
    public async Task Entries_older_than_the_retention_are_removed_and_this_is_logged()
    {
        var old = Guid.CreateVersion7();
        var young = Guid.CreateVersion7();
        Released(old, Start);
        Released(young, Start.AddDays(5));
        _clock.Advance(TimeSpan.FromDays(91));

        (await _useCase.PurgeExpiredAsync(As(UserRole.Viewer))).Should().Be(1);

        _f.HistoryEntries.Select(h => h.Id).Should().Equal(young);
        _f.Cutoffs.Should().Equal(_clock.GetUtcNow().AddDays(-90));
        _f.Audit[^1].Should().BeEquivalentTo(new { EventType = AuditEventType.HistoryPurged, UserId = "jemand", DocumentId = (Guid?)null });
        _f.Audit[^1].Details.Should().Be("Einträge=1; Frist=90 Tage");
    }

    [Fact]
    public async Task Nothing_to_remove_is_not_logged()
    {
        Released(Guid.CreateVersion7(), Start);

        (await _useCase.PurgeExpiredAsync(As(UserRole.Operator))).Should().Be(0);

        _f.Audit.Should().NotContain(a => a.EventType == AuditEventType.HistoryPurged);
    }

    [Fact]
    public async Task The_configured_retention_is_used()
    {
        _f.RetentionDays = 7;
        Released(Guid.CreateVersion7(), Start);
        _clock.Advance(TimeSpan.FromDays(8));

        (await _useCase.PurgeExpiredAsync(As(UserRole.Admin))).Should().Be(1);
        _f.Audit[^1].Details.Should().Be("Einträge=1; Frist=7 Tage");
    }

    [Fact]
    public async Task Admin_changes_the_retention_it_is_logged_and_applied_at_once()
    {
        Released(Guid.CreateVersion7(), Start);
        _clock.Advance(TimeSpan.FromDays(40));

        await _useCase.SetDaysAsync(As(UserRole.Admin), 30);

        _f.RetentionDays.Should().Be(30);
        _f.HistoryEntries.Should().BeEmpty();
        _f.Audit.Select(a => (a.EventType, a.Details)).Should().Equal(
            (AuditEventType.ConfigurationChanged, "Verlauf-Frist=30 Tage (vorher 90)"),
            (AuditEventType.HistoryPurged, "Einträge=1; Frist=30 Tage"));
    }

    [Theory]
    [InlineData(UserRole.Operator)]
    [InlineData(UserRole.Viewer)]
    public async Task Only_admins_change_the_retention(UserRole role)
    {
        await FluentActions.Awaiting(() => _useCase.SetDaysAsync(As(role), 30)).Should().ThrowAsync<UnauthorizedAccessException>();

        _f.RetentionDays.Should().Be(HistoryRetention.DefaultDays);
        _f.Audit[^1].Should().BeEquivalentTo(new { EventType = AuditEventType.AccessDenied, Details = $"Aktion=Verlauf-Frist ändern; Rolle={role}" });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3651)]
    public async Task Invalid_retention_is_refused_without_a_log_entry(int days)
    {
        await FluentActions.Awaiting(() => _useCase.SetDaysAsync(As(UserRole.Admin), days)).Should().ThrowAsync<ArgumentOutOfRangeException>();

        _f.Audit.Should().BeEmpty();
    }

    [Fact]
    public async Task Everyone_may_read_the_retention()
    {
        _f.RetentionDays = 14;

        (await _useCase.GetDaysAsync(As(UserRole.Viewer))).Should().Be(14);
    }
}
