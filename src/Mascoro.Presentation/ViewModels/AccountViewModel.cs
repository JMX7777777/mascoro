using System.Collections.ObjectModel;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mascoro.Presentation;

/// <summary>
/// Konten: der Admin legt an und löscht (neuer Operator nur mit Bestätigung durch einen Operator — Vier-Augen);
/// jede Rolle ändert ihr eigenes Passwort.
/// </summary>
public sealed partial class AccountViewModel(IUserSession session, IAuthenticationService auth) : ObservableObject, ILoadablePage
{
    public bool IsAdmin => session.User.Role == UserRole.Admin;

    /// <summary>Hilfetext oben auf der Seite: Admin verwaltet Konten, alle anderen ändern nur ihr Passwort.</summary>
    public string Help => IsAdmin ? UiText.Help_Account : UiText.Help_OwnAccount;

    public string UserName => session.User.UserName;

    public IReadOnlyList<UserRole> Roles { get; } = [UserRole.Viewer, UserRole.Operator, UserRole.Admin];

    public ObservableCollection<AccountInfo> Accounts { get; } = [];

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(DeleteCommand))] private AccountInfo? _selectedAccount;
    [ObservableProperty] private string _newUserName = "";
    [ObservableProperty] private string _newPassword = "";
    [ObservableProperty] private string _newPasswordRepeat = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NeedsWitness))] private UserRole _newRole = UserRole.Viewer;
    [ObservableProperty] private string _witnessName = "";
    [ObservableProperty] private string _witnessPassword = "";
    [ObservableProperty] private string _currentPassword = "";
    [ObservableProperty] private string _changedPassword = "";
    [ObservableProperty] private string _changedPasswordRepeat = "";
    [ObservableProperty] private string? _message;
    [ObservableProperty] private string? _error;

    /// <summary>Ein neuer Operator braucht die Bestätigung eines vorhandenen Operators (nur er hat den Schlüssel).</summary>
    public bool NeedsWitness => NewRole == UserRole.Operator;

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (!IsAdmin)
            return;
        await RunAsync(async () =>
        {
            var accounts = await session.Accounts.ListAsync();
            Accounts.Clear();
            foreach (var account in accounts)
                Accounts.Add(account);
        }, null);
    }

    [RelayCommand]
    private async Task CreateAsync()
    {
        var name = NewUserName.Trim();
        if (Check(NewPassword, NewPasswordRepeat) is { } problem)
        {
            Error = problem;
            Message = null;
            return;
        }
        IUserSession? witness = null;
        try
        {
            if (NeedsWitness)
            {
                try
                {
                    witness = await auth.SignInAsync(WitnessName.Trim(), WitnessPassword);
                }
                catch (MascoroException ex)
                {
                    Error = UiText.Account_WitnessPrefix + UserMessages.For(ex);
                    Message = null;
                    return;
                }
            }
            var created = await RunAsync(() => session.Accounts.CreateAsync(new NewAccount(name, NewPassword), NewRole, witness),
                $"Konto „{name}“ angelegt.");
            if (created)
            {
                NewUserName = NewPassword = NewPasswordRepeat = "";
                await LoadAsync();
            }
        }
        finally
        {
            witness?.Dispose();
            WitnessPassword = "";
        }
    }

    private bool CanDelete() => SelectedAccount is not null
                                && !string.Equals(SelectedAccount.UserName, session.User.UserName, StringComparison.OrdinalIgnoreCase);

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private async Task DeleteAsync()
    {
        var name = SelectedAccount!.UserName;
        if (await RunAsync(() => session.Accounts.DeleteAsync(name), $"Konto „{name}“ gelöscht."))
            await LoadAsync();
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        if (Check(ChangedPassword, ChangedPasswordRepeat) is { } problem)
        {
            Error = problem;
            Message = null;
            return;
        }
        try
        {
            await RunAsync(() => session.Accounts.ChangeOwnPasswordAsync(CurrentPassword, ChangedPassword), UiText.Account_PasswordChanged);
        }
        finally
        {
            CurrentPassword = ChangedPassword = ChangedPasswordRepeat = "";
        }
    }

    private static string? Check(string password, string repeat) =>
        password != repeat ? UiText.Field_PasswordsDiffer
        : password.Length < NewAccount.MinimumPasswordLength ? string.Format(Localization.Current, UiText.Field_PasswordTooShort, NewAccount.MinimumPasswordLength)
        : null;

    private async Task<bool> RunAsync(Func<Task> action, string? success)
    {
        Error = null;
        try
        {
            await action();
            if (success is not null)
                Message = success;
            return true;
        }
        catch (Exception ex) when (ex is MascoroException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Message = null;
            Error = ex is InvalidOperationException ? ex.Message : UserMessages.For(ex);
            return false;
        }
    }
}
