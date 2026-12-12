using FluentAssertions;
using Mascoro.Application.Common;
using Mascoro.Application.Learning;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;

namespace Mascoro.Presentation.Tests;

/// <summary>Phase 15d — Einstellungen → Gelernte Begriffe: Liste ansehen, einzeln löschen (nur Bearbeiter).</summary>
public sealed class LearnedTermsViewModelTests
{
    private static readonly DateTimeOffset Day = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeSession _session = new(new CurrentUser("op.yilmaz", UserRole.Operator), new FakeAuth());

    private LearnedTermsViewModel Page() => new(_session, new LearnedTermsUseCase(TimeProvider.System));

    private void Learned(string value) => _session.Learned.Terms.Add(new(Guid.CreateVersion7(), value, EntityType.Unknown, Day, Day.AddDays(3)));

    [Fact]
    public async Task Load_shows_terms_with_dates()
    {
        Learned("Hellweg");
        var page = Page();

        await page.LoadCommand.ExecuteAsync(null);

        var row = page.Terms.Should().ContainSingle().Subject;
        row.Value.Should().Be("Hellweg");
        row.Learned.Should().Be(UserMessages.Date(Day));
        row.LastSeen.Should().Be(UserMessages.Date(Day.AddDays(3)));
        page.IsEmpty.Should().BeFalse();
    }

    [Fact]
    public async Task Empty_list_says_so()
    {
        var page = Page();

        await page.LoadCommand.ExecuteAsync(null);

        page.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public async Task Delete_removes_selected_term_and_reloads()
    {
        Learned("Hellweg");
        Learned("Linde");
        var page = Page();
        await page.LoadCommand.ExecuteAsync(null);
        page.Selected = page.Terms.Single(t => t.Value == "Linde");

        await page.DeleteCommand.ExecuteAsync(null);

        page.Terms.Select(t => t.Value).Should().Equal("Hellweg");
        _session.AuditEntries.Should().ContainSingle(a => a.EventType == AuditEventType.TermForgotten);
        page.Message.Should().Be(UiText.Learned_Deleted);
    }

    [Fact]
    public void Delete_needs_a_selection()
    {
        Page().DeleteCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Errors_are_shown_as_safe_message()
    {
        _session.Learned.Allowed = false;
        var page = Page();

        await page.LoadCommand.ExecuteAsync(null);

        page.Error.Should().NotBeNullOrEmpty();
        page.Terms.Should().BeEmpty();
    }
}
