using System.Globalization;
using Mascoro.Application.Common;
using Mascoro.Application.Repositories;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using Mascoro.Core.Exceptions;
using Mascoro.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mascoro.Presentation;

/// <summary>
/// Sicherung einspielen (Phase 13) — auf der Admin-Seite und vom Anmeldebildschirm aus (wenn der Vault kaputt oder weg ist).
/// Vier-Augen: ein Admin und ein Operator aus der Sicherung geben je ihr Passwort ein.
/// </summary>
public sealed partial class RestoreViewModel(IRecoveryEngine recovery, IFileDialogService files, Action<string> restored, Action? back)
    : ObservableObject
{
    [ObservableProperty] private string? _backupPath;
    [ObservableProperty] private string _adminName = "";
    [ObservableProperty] private string _adminPassword = "";
    [ObservableProperty] private string _operatorName = "";
    [ObservableProperty] private string _operatorPassword = "";
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(RestoreCommand))] private bool _confirmed;
    [ObservableProperty] private string? _message;
    [ObservableProperty] private string? _error;

    /// <summary>Nur vom Anmeldebildschirm aus gibt es „Zurück“.</summary>
    public bool CanGoBack => back is not null;

    [RelayCommand]
    private async Task PickFileAsync()
    {
        if (await files.PickBackupFileAsync() is { } path)
        {
            BackupPath = path;
            Message = Error = null;
        }
    }

    [RelayCommand]
    private Task VerifyAsync() => RunAsync(async (path, admin, op) =>
    {
        var receipt = await recovery.VerifyBackupAsync(path, admin, op);
        Message = "Die Sicherung ist in Ordnung. " + RecoveryViewModel.Describe(receipt);
    });

    [RelayCommand(CanExecute = nameof(Confirmed))]
    private Task RestoreAsync() => RunAsync(async (path, admin, op) =>
    {
        var receipt = await recovery.RestoreAsync(path, admin, op);
        Confirmed = false;
        restored(string.Format(CultureInfo.GetCultureInfo("de-DE"), UiText.Admin_Restored, UserMessages.Date(receipt.StateAt)));
    });

    [RelayCommand]
    private void Back() => back?.Invoke();

    private async Task RunAsync(Func<string, Credential, Credential, Task> action)
    {
        Message = Error = null;
        if (BackupPath is null || string.IsNullOrWhiteSpace(AdminName) || AdminPassword.Length == 0
            || string.IsNullOrWhiteSpace(OperatorName) || OperatorPassword.Length == 0)
        {
            Error = UiText.Restore_Missing;
            return;
        }
        try
        {
            await action(BackupPath, new Credential(AdminName.Trim(), AdminPassword), new Credential(OperatorName.Trim(), OperatorPassword));
        }
        catch (Exception ex) when (ex is MascoroException or UnauthorizedAccessException or IOException or ArgumentException)
        {
            Error = UserMessages.For(ex);
        }
        finally
        {
            AdminPassword = OperatorPassword = "";
        }
    }
}

/// <summary>
/// Seite „Sicherung &amp; Notfall“ (nur Admin, Phase 13): Sicherung erstellen, Sicherung einspielen, Notfallschlüssel,
/// Aufbewahrungsfrist des Verlaufs.
/// </summary>
public sealed partial class RecoveryViewModel : ObservableObject, ILoadablePage
{
    private readonly IUserSession _session;
    private readonly WorkspaceServices _services;

    public RecoveryViewModel(IUserSession session, WorkspaceServices services, Action<string> restored)
    {
        _session = session;
        _services = services;
        Restore = new RestoreViewModel(services.Recovery, services.Files, restored, back: null);
    }

    public RestoreViewModel Restore { get; }

    // Sichern
    [ObservableProperty] private string _backupPassword = "";
    [ObservableProperty] private string? _backupMessage;
    [ObservableProperty] private string? _backupError;

    // Notfallschlüssel
    [ObservableProperty] private string? _keyStatus;
    [ObservableProperty] private string _witnessName = "";
    [ObservableProperty] private string _witnessPassword = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(KeyVisible))] private string? _keyPart1;
    [ObservableProperty] private string? _keyPart2;
    [ObservableProperty] private string _rescueName = "";
    [ObservableProperty] private string _rescuePassword = "";
    [ObservableProperty] private string _rescuePasswordRepeat = "";
    [ObservableProperty] private string _rescuePart1 = "";
    [ObservableProperty] private string _rescuePart2 = "";
    [ObservableProperty] private string? _keyMessage;
    [ObservableProperty] private string? _keyError;

    // Aufbewahrungsfrist
    [ObservableProperty] private decimal? _retentionDays;
    [ObservableProperty] private string? _retentionMessage;
    [ObservableProperty] private string? _retentionError;

    /// <summary>Die beiden Teile stehen nur bis „Beide Teile notiert“ auf dem Bildschirm.</summary>
    public bool KeyVisible => KeyPart1 is not null;

    public static string Describe(BackupReceipt receipt) => string.Format(CultureInfo.GetCultureInfo("de-DE"), UiText.Admin_Receipt,
        UserMessages.Date(receipt.StateAt), receipt.Tokens, receipt.Accounts, receipt.AuditEntries, receipt.HistoryEntries, receipt.Sha256);

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            KeyStatus = await _session.Accounts.GetRecoveryKeyCreatedAsync() is { } created
                ? $"Notfallschlüssel vom {UserMessages.Date(created)} — beide Teile liegen hoffentlich getrennt an sicheren Orten."
                : "Es gibt noch keinen Notfallschlüssel.";
            RetentionDays = await _services.Retention.GetDaysAsync(_session);
        }
        catch (Exception ex) when (ex is MascoroException or UnauthorizedAccessException)
        {
            KeyError = UserMessages.For(ex);
        }
    }

    [RelayCommand]
    private async Task BackupAsync()
    {
        BackupMessage = BackupError = null;
        if (BackupPassword.Length == 0)
        {
            BackupError = "Bitte zur Bestätigung das eigene Passwort eingeben.";
            return;
        }
        try
        {
            var name = $"mascoro-sicherung-{_services.Clock.GetLocalNow():yyyy-MM-dd}.mascoro-backup";
            if (await _services.Files.PickBackupTargetAsync(name) is not { } path)
                return;
            var receipt = await _services.Recovery.CreateBackupAsync(path, new Credential(_session.User.UserName, BackupPassword));
            BackupMessage = "Sicherung erstellt. " + Describe(receipt) +
                            ". Bitte die Datei offline verwahren (USB-Stick im Tresor, nicht im Netz) und die Prüfsumme notieren.";
            if (!receipt.AuditChainIntact)
                BackupError = UiText.Admin_ChainBroken;
        }
        catch (Exception ex) when (ex is MascoroException or UnauthorizedAccessException or IOException or ArgumentException)
        {
            BackupError = UserMessages.For(ex);
        }
        finally
        {
            BackupPassword = "";
        }
    }

    [RelayCommand]
    private async Task CreateKeyAsync()
    {
        KeyMessage = KeyError = null;
        IUserSession? witness = null;
        try
        {
            try
            {
                witness = await _services.Authentication.SignInAsync(WitnessName.Trim(), WitnessPassword);
            }
            catch (MascoroException ex)
            {
                KeyError = UiText.Account_WitnessPrefix + UserMessages.For(ex);
                return;
            }
            var parts = await _session.Accounts.CreateRecoveryKeyAsync(witness);
            (KeyPart1, KeyPart2) = (parts.Part1, parts.Part2);
            await LoadAsync();
        }
        catch (Exception ex) when (ex is MascoroException or UnauthorizedAccessException)
        {
            KeyError = UserMessages.For(ex);
        }
        finally
        {
            witness?.Dispose();
            WitnessPassword = "";
        }
    }

    [RelayCommand]
    private void KeyNoted() => KeyPart1 = KeyPart2 = null;

    [RelayCommand]
    private async Task RescueAsync()
    {
        KeyMessage = KeyError = null;
        if (RescuePassword != RescuePasswordRepeat)
        {
            KeyError = "Die Passwörter stimmen nicht überein.";
            return;
        }
        var name = RescueName.Trim();
        try
        {
            await _session.Accounts.CreateOperatorWithRecoveryKeyAsync(new NewAccount(name, RescuePassword), RescuePart1, RescuePart2);
            KeyMessage = string.Format(CultureInfo.GetCultureInfo("de-DE"), UiText.Admin_RescueDone, name);
            RescueName = "";
        }
        catch (Exception ex) when (ex is MascoroException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            KeyError = ex is InvalidOperationException ? ex.Message : UserMessages.For(ex);
        }
        finally
        {
            RescuePassword = RescuePasswordRepeat = RescuePart1 = RescuePart2 = "";
        }
    }

    [RelayCommand]
    private async Task SaveRetentionAsync()
    {
        RetentionMessage = RetentionError = null;
        if (RetentionDays is not { } value || value != decimal.Truncate(value) || !HistoryRetention.IsValid((int)value))
        {
            RetentionError = $"Bitte zwischen {HistoryRetention.MinimumDays} und {HistoryRetention.MaximumDays} Tagen wählen.";
            return;
        }
        try
        {
            await _services.Retention.SetDaysAsync(_session, (int)value);
            RetentionMessage = $"Der Verlauf wird jetzt {(int)value} Tage aufbewahrt. Ältere Einträge werden bei jeder Anmeldung gelöscht.";
        }
        catch (Exception ex) when (ex is MascoroException or UnauthorizedAccessException or ArgumentException)
        {
            RetentionError = UserMessages.For(ex);
        }
    }
}
