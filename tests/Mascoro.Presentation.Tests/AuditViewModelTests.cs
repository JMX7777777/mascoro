using Mascoro.Application.Audit;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;

namespace Mascoro.Presentation.Tests;

/// <summary>Phase 12 — Audit-Seite: Zeitraum wählen, Einträge lesen, CSV exportieren, KRITIS-Bericht speichern (nur Admin).</summary>
public sealed class AuditViewModelTests
{
    private readonly FakeAuth _auth = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeAuditLog _audit = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero));

    private AuditViewModel Page(UserRole role = UserRole.Admin) =>
        new(new FakeSession(new CurrentUser("admin.krause", role), _auth), _audit, _audit, _dialogs, _clock);

    private static DateTimeOffset LocalMidnight(DateTime day) => new(day.Date, TimeZoneInfo.Local.GetUtcOffset(day.Date));

    private static AuditEntry Entry(AuditEventType type, string user, string details) =>
        new(Guid.NewGuid(), new DateTimeOffset(2026, 12, 4, 9, 30, 0, TimeSpan.Zero), type, user, null, details, null, "h");

    [Fact]
    public void Default_period_is_the_last_30_days_including_today()
    {
        var page = Page();

        var today = _clock.GetLocalNow().Date;
        page.ToDate.Should().Be(today);
        page.FromDate.Should().Be(today.AddDays(-30));
    }

    [Fact]
    public async Task Loading_asks_for_whole_local_days()
    {
        var page = Page();
        page.FromDate = new DateTime(2026, 11, 1);
        page.ToDate = new DateTime(2026, 11, 30);

        await page.LoadCommand.ExecuteAsync(null);

        _audit.Loads[^1].From.Should().Be(LocalMidnight(new DateTime(2026, 11, 1)));
        _audit.Loads[^1].To.Should().Be(LocalMidnight(new DateTime(2026, 12, 1)).AddTicks(-1));
    }

    [Fact]
    public async Task Entries_are_shown_newest_first_with_german_event_names()
    {
        _audit.Entries.Add(Entry(AuditEventType.LoginSuccess, "op.yilmaz", "Rolle=Operator"));
        _audit.Entries.Add(Entry(AuditEventType.TokenRetrieved, "op.yilmaz", "Platzhalter=3"));
        var page = Page();

        await page.LoadCommand.ExecuteAsync(null);

        page.Entries.Select(e => e.Event).Should().Equal("Zurückgeholt", "Anmeldung");
        page.Entries[0].Details.Should().Be("Markierung=3");
        page.Entries[0].User.Should().Be("op.yilmaz");
        page.IsEmpty.Should().BeFalse();
    }

    [Theory]
    [InlineData(true, "Audit-Kette intakt – kein Eintrag verändert, entfernt oder eingefügt.")]
    [InlineData(false, "Achtung: Audit-Kette beschädigt! Einträge wurden verändert, entfernt oder eingefügt.")]
    public async Task Chain_state_is_shown(bool intact, string expected)
    {
        _audit.ChainIntact = intact;
        var page = Page();

        await page.LoadCommand.ExecuteAsync(null);

        page.ChainStatus.Should().Be(expected);
        page.ChainIntact.Should().Be(intact);
    }

    [Fact]
    public async Task An_empty_period_says_so()
    {
        var page = Page();

        await page.LoadCommand.ExecuteAsync(null);

        page.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public async Task Reversed_period_is_refused_without_asking()
    {
        var page = Page();
        page.FromDate = new DateTime(2026, 12, 2);
        page.ToDate = new DateTime(2026, 12, 1);

        await page.LoadCommand.ExecuteAsync(null);

        page.Error.Should().Be("Der Zeitraum beginnt nach seinem Ende.");
        _audit.Loads.Should().BeEmpty();
    }

    [Fact]
    public async Task Refusal_shows_the_message()
    {
        _audit.Failure = new UnauthorizedAccessException("Diese Rolle darf nicht: Audit-Log lesen.");
        var page = Page();

        await page.LoadCommand.ExecuteAsync(null);

        page.Error.Should().Be("Diese Rolle darf nicht: Audit-Log lesen.");
    }

    [Fact]
    public async Task Csv_export_is_saved_under_a_dated_name()
    {
        var page = Page();

        await page.ExportCsvCommand.ExecuteAsync(null);

        _dialogs.Saved.Should().ContainSingle().Which.SuggestedName.Should().Be("mascoro-audit-2026-11-05-bis-2026-12-05.csv");
        page.Notice.Should().Be("Protokoll gespeichert. Die Datei enthält Benutzernamen – nur intern weitergeben.");
    }

    [Fact]
    public async Task Cancelled_save_reports_nothing()
    {
        _dialogs.AcceptSave = false;
        var page = Page();

        await page.ExportCsvCommand.ExecuteAsync(null);

        page.Notice.Should().BeNull();
    }

    // ── KRITIS-Bericht ──────────────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(UserRole.Admin, true)]
    [InlineData(UserRole.Operator, false)]
    public void Only_admins_see_the_report(UserRole role, bool visible)
    {
        Page(role).CanCreateReport.Should().Be(visible);
    }

    [Fact]
    public async Task Report_is_saved_as_html_and_the_new_anchor_is_shown()
    {
        var page = Page();

        await page.CreateReportCommand.ExecuteAsync(null);

        var saved = _dialogs.Saved.Should().ContainSingle().Subject;
        saved.SuggestedName.Should().Be("mascoro-kritis-bericht-2026-11-05-bis-2026-12-05.html");
        saved.Content.Should().StartWith("<!DOCTYPE html>");
        page.NewAnchor.Should().Be(_audit.Anchor!.ToString());
        page.Notice.Should().Be("KRITIS-Bericht gespeichert. Prüfanker bitte mit dem Bericht ablegen und beim nächsten Bericht angeben.");
        _audit.Reports[^1].Earlier.Should().BeNull();
    }

    [Theory]
    [InlineData(AnchorCheck.Confirmed, "Prüfanker des letzten Berichts bestätigt – seitdem wurde nichts abgeschnitten.")]
    [InlineData(AnchorCheck.Mismatch, "Achtung: Der Prüfanker des letzten Berichts passt nicht! Einträge wurden abgeschnitten, umgeschrieben oder eine alte Sicherung eingespielt.")]
    public async Task Earlier_anchor_is_passed_on_and_its_result_shown(AnchorCheck check, string expected)
    {
        _audit.EarlierCheck = check;
        var page = Page();
        page.EarlierAnchor = "  MASCORO-ANKER-1-3-" + new string('b', 64) + " ";

        await page.CreateReportCommand.ExecuteAsync(null);

        _audit.Reports[^1].Earlier.Should().Be(new AuditAnchor(3, new string('b', 64)));
        page.AnchorStatus.Should().Be(expected);
        page.AnchorMismatch.Should().Be(check == AnchorCheck.Mismatch);
    }

    [Fact]
    public async Task Unreadable_earlier_anchor_stops_the_report()
    {
        var page = Page();
        page.EarlierAnchor = "MASCORO-ANKER-kaputt";

        await page.CreateReportCommand.ExecuteAsync(null);

        page.Error.Should().Be("Der Prüfanker ist nicht lesbar. Bitte genau so einfügen, wie er im letzten Bericht steht.");
        _audit.Reports.Should().BeEmpty();
        _dialogs.Saved.Should().BeEmpty();
    }
}
