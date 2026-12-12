using Mascoro.Application.Audit;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using FluentAssertions;

namespace Mascoro.Core.Tests.Application;

/// <summary>
/// Phase 12 — Audit-Log lesen: Admin sieht alles, Operator nur die eigenen Einträge, Viewer nichts (security-concept §7).
/// Export als CSV (nur intern, mit Namen) wird selbst protokolliert.
/// </summary>
public sealed class AuditLogUseCaseTests
{
    private static readonly DateTimeOffset Day1 = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private readonly PipelineFakes _f = new();
    private readonly AuditLogUseCase _useCase = new();

    public AuditLogUseCaseTests()
    {
        Log(Day1, AuditEventType.LoginSuccess, "op.yilmaz", "Rolle=Operator");
        Log(Day1.AddHours(1), AuditEventType.DocumentProcessed, "op.yilmaz", "Modus=Standard; Restrisiko=0,00 %");
        Log(Day1.AddDays(1), AuditEventType.LoginSuccess, "admin.krause", "Rolle=Admin");
        Log(Day1.AddDays(2), AuditEventType.TokenRetrieved, "op.schulte", "Platzhalter=3");
        _f.Now = null;
    }

    private void Log(DateTimeOffset at, AuditEventType type, string user, string details)
    {
        _f.Now = at;
        _f.AppendAsync(type, user, null, details).GetAwaiter().GetResult();
    }

    private PipelineFakes As(string user, UserRole role)
    {
        _f.User = new CurrentUser(user, role);
        return _f;
    }

    [Fact]
    public async Task Admin_sees_all_entries_of_the_period_oldest_first()
    {
        var page = await _useCase.LoadAsync(As("admin.krause", UserRole.Admin), Day1, Day1.AddDays(1).AddHours(1));

        page.Entries.Select(e => e.UserId).Should().Equal("op.yilmaz", "op.yilmaz", "admin.krause");
        page.ChainIntact.Should().BeTrue();
    }

    [Fact]
    public async Task Operator_sees_only_their_own_entries()
    {
        var page = await _useCase.LoadAsync(As("op.yilmaz", UserRole.Operator), DateTimeOffset.MinValue, DateTimeOffset.MaxValue);

        page.Entries.Should().HaveCount(2).And.OnlyContain(e => e.UserId == "op.yilmaz");
    }

    [Fact]
    public async Task Viewer_is_refused_and_this_is_logged()
    {
        await FluentActions.Awaiting(() => _useCase.LoadAsync(As("leser.berg", UserRole.Viewer), DateTimeOffset.MinValue, DateTimeOffset.MaxValue))
            .Should().ThrowAsync<UnauthorizedAccessException>();

        _f.Audit[^1].Should().BeEquivalentTo(new { EventType = AuditEventType.AccessDenied, UserId = "leser.berg", Details = "Aktion=Audit-Log lesen; Rolle=Viewer" });
    }

    [Fact]
    public async Task A_broken_chain_is_reported()
    {
        _f.ChainIntact = false;

        (await _useCase.LoadAsync(As("admin.krause", UserRole.Admin), DateTimeOffset.MinValue, DateTimeOffset.MaxValue)).ChainIntact.Should().BeFalse();
    }

    [Fact]
    public async Task Period_must_not_be_reversed()
    {
        await FluentActions.Awaiting(() => _useCase.LoadAsync(As("admin.krause", UserRole.Admin), Day1.AddDays(1), Day1))
            .Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Csv_export_has_one_line_per_entry_and_is_logged()
    {
        var csv = await _useCase.ExportCsvAsync(As("admin.krause", UserRole.Admin), Day1, Day1.AddHours(2));

        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        lines[0].Should().Be("Zeitpunkt (UTC);Ereignis;Benutzer;Dokument;Details;Hash");
        lines.Should().HaveCount(3);
        lines[2].Should().StartWith("2026-12-01T09:00:00Z;DocumentProcessed;op.yilmaz;;\"Modus=Standard; Restrisiko=0,00 %\";");
        _f.Audit[^1].Should().BeEquivalentTo(new { EventType = AuditEventType.AuditExported, UserId = "admin.krause" });
        _f.Audit[^1].Details.Should().Be("Einträge=2; Zeitraum=2026-12-01T08:00:00Z bis 2026-12-01T10:00:00Z");
    }

    [Fact]
    public async Task Csv_cells_cannot_smuggle_spreadsheet_formulas()
    {
        // CSV-Injection: Tabellenprogramme führen Zellen, die mit = + - @ beginnen, als Formel aus.
        Log(Day1.AddDays(3), AuditEventType.LoginSuccess, "=HYPERLINK(\"http://x\")", "@SUMME(1;2)");

        var csv = await _useCase.ExportCsvAsync(As("admin.krause", UserRole.Admin), Day1.AddDays(3), Day1.AddDays(3));

        csv.Should().Contain(";\"'=HYPERLINK(\"\"http://x\"\")\";").And.Contain(";\"'@SUMME(1;2)\";");
    }

    [Fact]
    public async Task Operator_exports_only_their_own_entries()
    {
        var csv = await _useCase.ExportCsvAsync(As("op.schulte", UserRole.Operator), DateTimeOffset.MinValue, DateTimeOffset.MaxValue);

        csv.Should().Contain("op.schulte").And.NotContain("op.yilmaz").And.NotContain("admin.krause");
    }

    // ── Prüfanker ───────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Anchor_names_the_number_and_the_last_entry_of_the_whole_log()
    {
        var page = await _useCase.LoadAsync(As("admin.krause", UserRole.Admin), Day1, Day1);

        page.Anchor.Should().Be(new AuditAnchor(4, _f.Audit[3].Hash));
        page.Anchor!.ToString().Should().Be($"MASCORO-ANKER-1-4-{_f.Audit[3].Hash}");
    }

    [Theory]
    [InlineData("MASCORO-ANKER-1-4-0000000000000000000000000000000000000000000000000000000000000003", true)]
    [InlineData(" MASCORO-ANKER-1-2-0000000000000000000000000000000000000000000000000000000000000001 ", true)]
    [InlineData("MASCORO-ANKER-1-0-x", false)]
    [InlineData("MASCORO-ANKER-1-0-0000000000000000000000000000000000000000000000000000000000000003", false)]
    [InlineData("MASCORO-ANKER-2-4-0000000000000000000000000000000000000000000000000000000000000003", false)]
    [InlineData("irgendwas", false)]
    public void Anchors_can_be_read_back(string text, bool valid)
    {
        AuditAnchor.TryParse(text, out var anchor).Should().Be(valid);
        if (valid)
            anchor!.LastHash.Should().HaveLength(64);
    }

    [Fact]
    public async Task An_earlier_anchor_is_confirmed_while_the_log_only_grew()
    {
        var earlier = (await _useCase.LoadAsync(As("admin.krause", UserRole.Admin), Day1, Day1)).Anchor;
        Log(Day1.AddDays(5), AuditEventType.LoginSuccess, "admin.krause", "Rolle=Admin");

        (await _useCase.CheckAnchorAsync(_f, earlier)).Should().Be(AnchorCheck.Confirmed);
    }

    [Fact]
    public async Task Cut_off_entries_are_detected_by_the_earlier_anchor()
    {
        var earlier = (await _useCase.LoadAsync(As("admin.krause", UserRole.Admin), Day1, Day1)).Anchor;
        _f.Audit.RemoveAt(3);   // jemand schneidet den neuesten Eintrag ab (oder spielt eine alte Sicherung ein)

        (await _useCase.CheckAnchorAsync(_f, earlier)).Should().Be(AnchorCheck.Mismatch);
    }

    [Fact]
    public async Task A_rewritten_history_is_detected_by_the_earlier_anchor()
    {
        var earlier = (await _useCase.LoadAsync(As("admin.krause", UserRole.Admin), Day1, Day1)).Anchor;
        var old = _f.Audit[3];
        _f.Audit[3] = new AuditEntry(old.Id, old.Timestamp, old.EventType, old.UserId, old.DocumentId, "anders", old.PreviousHash, new string('f', 64));

        (await _useCase.CheckAnchorAsync(_f, earlier)).Should().Be(AnchorCheck.Mismatch);
    }

    [Theory]
    [InlineData(UserRole.Operator)]
    [InlineData(UserRole.Viewer)]
    public async Task Only_admins_check_anchors(UserRole role)
    {
        await FluentActions.Awaiting(() => _useCase.CheckAnchorAsync(As("jemand", role), new AuditAnchor(1, new string('0', 64))))
            .Should().ThrowAsync<UnauthorizedAccessException>();

        _f.Audit[^1].Details.Should().Be($"Aktion=Prüfanker prüfen; Rolle={role}");
    }

    [Fact]
    public async Task Anchor_longer_than_the_log_is_a_mismatch()
    {
        (await _useCase.CheckAnchorAsync(As("admin.krause", UserRole.Admin), new AuditAnchor(99, _f.Audit[^1].Hash))).Should().Be(AnchorCheck.Mismatch);
    }

    [Fact]
    public async Task Without_an_earlier_anchor_nothing_is_checked()
    {
        (await _useCase.CheckAnchorAsync(As("admin.krause", UserRole.Admin), null)).Should().Be(AnchorCheck.NotGiven);
    }

    [Fact]
    public async Task Empty_log_has_no_anchor()
    {
        var empty = new PipelineFakes { User = new CurrentUser("admin.krause", UserRole.Admin) };

        (await _useCase.LoadAsync(empty, DateTimeOffset.MinValue, DateTimeOffset.MaxValue)).Anchor.Should().BeNull();
    }

    /// <summary>Robustheitsprobe: beliebige Eingaben (eingefügt aus Zwischenablage, Datei) werfen nie, sondern werden abgelehnt.</summary>
    [Fact]
    public void Anchor_parser_survives_random_input()
    {
        var random = new Random(12);
        const string alphabet = "Mascoro-NKER0123456789abcdefABCDEF \t\n\u00a0\u200b-:;\"<>&";
        for (var i = 0; i < 20_000; i++)
        {
            var text = new string(Enumerable.Range(0, random.Next(0, 120)).Select(_ => alphabet[random.Next(alphabet.Length)]).ToArray());
            if (random.Next(3) == 0)
                text = "MASCORO-ANKER-1-" + text;
            FluentActions.Invoking(() => AuditAnchor.TryParse(text, out _)).Should().NotThrow();
        }
        AuditAnchor.TryParse("MASCORO-ANKER-1-99999999999999999999-" + new string('a', 64), out _).Should().BeFalse("Zahl zu groß");
        AuditAnchor.TryParse(null, out _).Should().BeFalse();
    }
}
