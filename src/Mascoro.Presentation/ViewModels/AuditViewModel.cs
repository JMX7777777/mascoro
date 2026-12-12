using System.Collections.ObjectModel;
using System.Globalization;
using Mascoro.Application.Audit;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mascoro.Presentation;

/// <summary>Eine Zeile der Audit-Ansicht.</summary>
public sealed record AuditRow(string Time, string Event, string User, string Details);

/// <summary>
/// Audit-Seite (Phase 12): Admin sieht alle Einträge und erstellt den KRITIS-Bericht; Operator sieht nur die eigenen.
/// Zeitraum = ganze Tage in Ortszeit.
/// </summary>
public sealed partial class AuditViewModel : ObservableObject, ILoadablePage
{
    private readonly IUserSession _session;
    private readonly IAuditLogUseCase _auditLog;
    private readonly IKritisReportUseCase _reports;
    private readonly IFileDialogService _files;

    public AuditViewModel(IUserSession session, IAuditLogUseCase auditLog, IKritisReportUseCase reports, IFileDialogService files, TimeProvider clock)
    {
        _session = session;
        _auditLog = auditLog;
        _reports = reports;
        _files = files;
        var today = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.Local).Date;
        _toDate = today;
        _fromDate = today.AddDays(-30);
    }

    public bool CanCreateReport => _session.User.Role == UserRole.Admin;

    public ObservableCollection<AuditRow> Entries { get; } = [];

    [ObservableProperty] private DateTime? _fromDate;
    [ObservableProperty] private DateTime? _toDate;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private bool _chainIntact = true;
    [ObservableProperty] private string? _chainStatus;
    [ObservableProperty] private string _earlierAnchor = "";
    [ObservableProperty] private string? _newAnchor;
    [ObservableProperty] private string? _anchorStatus;
    [ObservableProperty] private bool _anchorMismatch;
    [ObservableProperty] private string? _notice;
    [ObservableProperty] private string? _error;

    [RelayCommand]
    private Task LoadAsync() => Run(async (from, to) =>
    {
        var page = await _auditLog.LoadAsync(_session, from, to);
        Entries.Clear();
        foreach (var e in page.Entries.Reverse())
            Entries.Add(new AuditRow(UserMessages.Date(e.Timestamp), UserMessages.EventTitle(e.EventType), e.UserId, UserMessages.Everyday(e.Details)));
        IsEmpty = Entries.Count == 0;
        ChainIntact = page.ChainIntact;
        ChainStatus = page.ChainIntact
            ? "Audit-Kette intakt – kein Eintrag verändert, entfernt oder eingefügt."
            : "Achtung: Audit-Kette beschädigt! Einträge wurden verändert, entfernt oder eingefügt.";
    });

    [RelayCommand]
    private Task ExportCsvAsync() => Run(async (from, to) =>
    {
        // UTF-8 mit BOM: Tabellenprogramme erkennen sonst die Umlaute nicht.
        var csv = "﻿" + await _auditLog.ExportCsvAsync(_session, from, to);
        if (await _files.SaveTextAsync($"mascoro-audit-{Name(from, to)}.csv", csv))
            Notice = UiText.Audit_Exported;
    });

    [RelayCommand]
    private Task CreateReportAsync() => Run(async (from, to) =>
    {
        AuditAnchor? earlier = null;
        if (!string.IsNullOrWhiteSpace(EarlierAnchor) && !AuditAnchor.TryParse(EarlierAnchor, out earlier))
        {
            Error = "Der Prüfanker ist nicht lesbar. Bitte genau so einfügen, wie er im letzten Bericht steht.";
            return;
        }

        var report = await _reports.CreateAsync(_session, from, to, earlier);
        NewAnchor = report.Anchor?.ToString();
        AnchorMismatch = report.EarlierAnchor == AnchorCheck.Mismatch;
        AnchorStatus = report.EarlierAnchor switch
        {
            AnchorCheck.Confirmed => "Prüfanker des letzten Berichts bestätigt – seitdem wurde nichts abgeschnitten.",
            AnchorCheck.Mismatch => "Achtung: Der Prüfanker des letzten Berichts passt nicht! Einträge wurden abgeschnitten, umgeschrieben oder eine alte Sicherung eingespielt.",
            _ => null,
        };
        if (await _files.SaveTextAsync($"mascoro-kritis-bericht-{Name(from, to)}.html", KritisReportHtml.Render(report)))
            Notice = UiText.Admin_ReportSaved;
    });

    /// <summary>Zeitraum prüfen, Meldungen zurücksetzen, Fehler nur als sichere Meldung zeigen.</summary>
    private async Task Run(Func<DateTimeOffset, DateTimeOffset, Task> action)
    {
        Error = null;
        Notice = null;
        var fromDay = (FromDate ?? DateTime.Today).Date;
        var toDay = (ToDate ?? DateTime.Today).Date;
        if (fromDay > toDay)
        {
            Error = "Der Zeitraum beginnt nach seinem Ende.";
            return;
        }
        try
        {
            await action(LocalMidnight(fromDay), LocalMidnight(toDay.AddDays(1)).AddTicks(-1));
        }
#pragma warning disable CA1031 // nur sichere Meldung zeigen
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Error = UserMessages.For(ex);
        }
    }

    private static DateTimeOffset LocalMidnight(DateTime day) => new(day, TimeZoneInfo.Local.GetUtcOffset(day));

    private static string Name(DateTimeOffset from, DateTimeOffset to) =>
        $"{from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}-bis-{to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
}
