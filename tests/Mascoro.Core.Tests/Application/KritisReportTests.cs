using Mascoro.Application.Anonymization;
using Mascoro.Application.Audit;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;

namespace Mascoro.Core.Tests.Application;

/// <summary>
/// Phase 12 — KRITIS-Bericht: Kennzahlen eines Zeitraums aus dem Audit-Log, ohne Namen und Inhalte, mit Prüfanker.
/// Die Einträge entstehen durch die echten Abläufe (Anonymisieren, Zurückwandeln) — ändert sich deren Format, fällt es hier auf.
/// </summary>
public sealed class KritisReportTests
{
    private static readonly DateTimeOffset Morning = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private readonly PipelineFakes _f = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 5, 7, 30, 0, TimeSpan.Zero));
    private readonly KritisReportUseCase _report;

    public KritisReportTests()
    {
        _report = new KritisReportUseCase(new AuditLogUseCase(), _clock);
        _f.Files["/d/a.txt"] = "Prüfer Jonas Wennekamp, Leitung Hellweg.";
        _f.Files["/d/b.txt"] = "Prüfer Jonas Wennekamp.";
        _f.Persons.Add("Jonas Wennekamp");
        _f.Attackable.Add(("Hellweg", "ST-04", 0.03));
    }

    private async Task<AnonymizationResult?> Anonymize(string path, ProcessingMode mode)
    {
        try
        {
            return await new AnonymizeDocumentUseCase(_f, _f, _f, _f, _f, _f).ExecuteAsync(new AnonymizationRequest(path, mode), _f);
        }
        catch (KeyNotFoundException)
        {
            return null;   // fehlende Datei → abgelehnt + protokolliert
        }
    }

    private async Task Workday()
    {
        _f.Now = Morning;
        await _f.AppendAsync(AuditEventType.LoginFailed, "op.yilmaz", null, "Fehlversuche=3");
        await _f.AppendAsync(AuditEventType.LoginSuccess, "op.yilmaz", null, "Rolle=Operator");
        await Anonymize("/d/a.txt", ProcessingMode.Standard);                                   // frei, 3 %
        var b = (AnonymizationReleased)(await Anonymize("/d/b.txt", ProcessingMode.Standard))!; // frei, 0 %
        await Anonymize("/d/b.txt", ProcessingMode.CriticalInfrastructure);                     // frei, 0 %
        await Anonymize("/d/a.txt", ProcessingMode.CriticalInfrastructure);                     // gesperrt (ST-04)
        await Anonymize("/d/fehlt.txt", ProcessingMode.Standard);                               // abgelehnt
        await new DetokenizeUseCase().ExecuteAsync("Antwort: " + b.AnonymizedText, null, _f);
        await FluentActions.Awaiting(() => new DetokenizeUseCase().ExecuteAsync(
            "[Person 1 · ZZZZ]", null, _f)).Should().ThrowAsync<Mascoro.Core.Exceptions.TokenVerificationException>();
        await _f.AppendAsync(AuditEventType.AccessDenied, "leser.berg", null, "Aktion=Zurückwandeln; Rolle=Viewer");
        await _f.AppendAsync(AuditEventType.SessionExpired, "op.yilmaz", null, "Grund=15 Minuten ohne Eingabe");
        await _f.AppendAsync(AuditEventType.UserCreated, "admin.krause", null, "Rolle=Viewer");
        await _f.AppendAsync(AuditEventType.PasswordChanged, "leser.berg", null, "Konto=eigenes");
        await _f.AppendAsync(AuditEventType.TokenRetrieved, "op.yilmaz", Guid.CreateVersion7(), "Platzhalter=4");
        await _f.AppendAsync(AuditEventType.RiskThresholdExceeded, "op.yilmaz", Guid.CreateVersion7(), "Modus=Extended; Restrisiko=6,00 %; Befunde=-");
        await _f.AppendAsync(AuditEventType.LoginSuccess, "admin.krause", null, "Rolle=Admin");
        _f.Now = null;
        _f.User = new CurrentUser("admin.krause", UserRole.Admin);
    }

    private Task<KritisReport> Create(AuditAnchor? earlier = null) =>
        _report.CreateAsync(_f, Morning.AddHours(-1), Morning.AddHours(1), earlier);

    [Fact]
    public async Task Figures_of_a_working_day()
    {
        await Workday();

        var figures = (await Create()).Figures;

        figures.Released.Should().Be(3);
        figures.ReleasedByMode.Should().BeEquivalentTo(new Dictionary<ProcessingMode, int>
            { [ProcessingMode.Standard] = 2, [ProcessingMode.Extended] = 0, [ProcessingMode.CriticalInfrastructure] = 1 });
        figures.Blocked.Should().Be(2);
        figures.BlockedByMode[ProcessingMode.CriticalInfrastructure].Should().Be(1);
        figures.BlockedByMode[ProcessingMode.Extended].Should().Be(1);
        figures.Rejected.Should().Be(1);
        figures.AttackRuns.Should().Be(4);
        figures.AverageRisk.Should().BeApproximately(0.01, 1e-9);
        figures.MaximumRisk.Should().BeApproximately(0.03, 1e-9);
        figures.BlockingPatterns.Should().Equal(new PatternCount("ST-04", 1));
        figures.Detokenizations.Should().Be(2);
        figures.PlaceholdersReturned.Should().Be(5);   // summiert, nicht gezählt
        figures.ForgedPlaceholders.Should().Be(1);
        figures.AccessDenied.Should().Be(1);
        figures.SignIns.Should().Be(2);
        figures.FailedSignIns.Should().Be(3);
        figures.AutoLocks.Should().Be(1);
        figures.AccountChanges.Should().Be(2);   // angelegt + Passwort geändert
    }

    [Fact]
    public async Task Only_the_period_counts_but_the_anchor_covers_the_whole_log()
    {
        await Workday();
        _f.User = new CurrentUser("op.yilmaz", UserRole.Operator);
        _f.Now = Morning.AddDays(3);
        await Anonymize("/d/b.txt", ProcessingMode.Standard);
        _f.Now = null;
        _f.User = new CurrentUser("admin.krause", UserRole.Admin);

        var before = new AuditAnchor(_f.Audit.Count, _f.Audit[^1].Hash);

        var report = await Create();

        report.Figures.Released.Should().Be(3);
        report.Anchor.Should().Be(before);   // Stand vor dem eigenen Berichts-Eintrag
        report.EntriesInPeriod.Should().Be(_f.Audit.Count(a => a.Timestamp <= Morning.AddHours(1)));
    }

    [Fact]
    public async Task Creating_the_report_is_logged()
    {
        await Workday();

        var report = await Create();

        report.CreatedAt.Should().Be(_clock.GetUtcNow());
        _f.Audit[^1].Should().BeEquivalentTo(new { EventType = AuditEventType.ComplianceReportCreated, UserId = "admin.krause" });
        _f.Audit[^1].Details.Should().Be($"Zeitraum=2026-12-01T07:00:00Z bis 2026-12-01T09:00:00Z; Einträge={report.EntriesInPeriod}; Anker={report.Anchor!.Count}");
    }

    [Fact]
    public async Task Earlier_anchor_is_checked()
    {
        await Workday();
        var first = await Create();

        (await Create(first.Anchor)).EarlierAnchor.Should().Be(AnchorCheck.Confirmed);
        _f.Audit.RemoveRange(_f.Audit.Count - 3, 3);   // beide Berichts-Einträge + der letzte Eintrag vor dem ersten Bericht
        (await Create(first.Anchor)).EarlierAnchor.Should().Be(AnchorCheck.Mismatch);
    }

    [Theory]
    [InlineData(UserRole.Operator)]
    [InlineData(UserRole.Viewer)]
    public async Task Only_admins_create_reports(UserRole role)
    {
        await Workday();
        _f.User = new CurrentUser("jemand", role);

        await FluentActions.Awaiting(() => Create()).Should().ThrowAsync<UnauthorizedAccessException>();

        _f.Audit[^1].Should().BeEquivalentTo(new { EventType = AuditEventType.AccessDenied, Details = $"Aktion=KRITIS-Bericht erstellen; Rolle={role}" });
    }

    // ── Darstellung ────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Html_report_shows_figures_anchor_and_no_names()
    {
        await Workday();
        var report = await Create();

        var html = KritisReportHtml.Render(report);

        html.Should().StartWith("<!DOCTYPE html>");
        html.Should().Contain("KRITIS-Nachweis").And.Contain("01.12.2026").And.Contain("Audit-Kette: intakt");
        html.Should().Contain(report.Anchor!.ToString());
        html.Should().Contain("<td>Freigegebene Dokumente</td><td>3</td>");
        html.Should().Contain("<td>ST-04</td><td>1</td>");
        html.Should().Contain("<td>Höchstes Restrisiko einer Freigabe</td><td>3,00 %</td>");
        foreach (var name in new[] { "op.yilmaz", "admin.krause", "leser.berg", "Wennekamp", "Hellweg", "/d/" })
            html.Should().NotContain(name);
    }

    [Fact]
    public async Task Html_report_warns_about_a_broken_chain_and_a_failed_anchor()
    {
        await Workday();
        var first = await Create();
        _f.Audit.RemoveRange(_f.Audit.Count - 2, 2);   // Berichts-Eintrag + der letzte Eintrag davor
        _f.ChainIntact = false;

        var html = KritisReportHtml.Render(await Create(first.Anchor));

        html.Should().Contain("Audit-Kette ist beschädigt").And.Contain("Der Prüfanker des letzten Berichts passt nicht");
    }

    [Fact]
    public async Task Empty_period_gives_zeros_and_no_risk_values()
    {
        _f.User = new CurrentUser("admin.krause", UserRole.Admin);

        var report = await Create();

        report.Figures.Released.Should().Be(0);
        report.Figures.AverageRisk.Should().BeNull();
        KritisReportHtml.Render(report).Should().Contain("<td>Höchstes Restrisiko einer Freigabe</td><td>–</td>");
    }

    // ── Robustheit ─────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Hostile_or_broken_details_never_break_the_report_and_are_escaped()
    {
        _f.User = new CurrentUser("admin.krause", UserRole.Admin);
        _f.Now = Morning;
        await _f.AppendAsync(AuditEventType.RiskThresholdExceeded, "x", null, "Modus=CriticalInfrastructure; Befunde=<script>alert(1)</script>, A&B");
        await _f.AppendAsync(AuditEventType.DocumentProcessed, "x", null, "Modus=99; Restrisiko=abc %");
        await _f.AppendAsync(AuditEventType.DocumentProcessed, "x", null, "Modus=Standard;;=;Restrisiko=");
        await _f.AppendAsync(AuditEventType.TokenRetrieved, "x", null, "Platzhalter=-5");
        await _f.AppendAsync(AuditEventType.LoginFailed, "x", null, "Fehlversuche=99999999999999");
        var random = new Random(7);
        for (var i = 0; i < 2_000; i++)
        {
            var junk = new string(Enumerable.Range(0, random.Next(0, 60)).Select(_ => "Modus=Befunde,;%Restrisiko Platzhalter0123456789<>&\"'"[random.Next(53)]).ToArray());
            await _f.AppendAsync((AuditEventType)new[] { 1, 11, 32, 41 }[random.Next(4)], "x", null, junk);
        }
        _f.Now = null;

        var report = await Create();
        var html = KritisReportHtml.Render(report);

        report.Figures.BlockingPatterns.Select(p => p.Pattern).Should().Contain("<script>alert(1)</script>");
        html.Should().NotContain("<script>").And.Contain("&lt;script&gt;alert(1)&lt;/script&gt;").And.Contain("A&amp;B");
        report.Figures.PlaceholdersReturned.Should().BeGreaterThanOrEqualTo(0);
        report.Figures.FailedSignIns.Should().BeGreaterThanOrEqualTo(0);
    }
}
