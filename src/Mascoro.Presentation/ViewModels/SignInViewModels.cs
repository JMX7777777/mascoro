using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Exceptions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mascoro.Presentation;

/// <summary>Erster Start: ersten Admin und ersten Operator anlegen.</summary>
public sealed partial class SetUpViewModel(IAuthenticationService auth, Action done, Action? openRestore = null) : ObservableObject
{
    /// <summary>Vault verloren? Statt neu einzurichten eine Sicherung einspielen.</summary>
    [RelayCommand]
    private void OpenRestore() => openRestore?.Invoke();

    /// <summary>Phase 15e: Schritt „Branche“ der Einführung — die Wahl wird beim Einrichten signiert gespeichert.</summary>
    public IndustryViewModel Industry { get; } = new();

    [ObservableProperty] private string _adminName = "";
    [ObservableProperty] private string _adminPassword = "";
    [ObservableProperty] private string _adminPasswordRepeat = "";
    [ObservableProperty] private string _operatorName = "";
    [ObservableProperty] private string _operatorPassword = "";
    [ObservableProperty] private string _operatorPasswordRepeat = "";
    [ObservableProperty] private string? _error;

    [RelayCommand]
    private async Task SetUpAsync()
    {
        Error = Validate();
        if (Error is not null)
            return;
        try
        {
            await auth.SetUpAsync(new NewAccount(AdminName.Trim(), AdminPassword), new NewAccount(OperatorName.Trim(), OperatorPassword), Industry.SelectedIds);
        }
        catch (Exception ex) when (ex is ArgumentException or MascoroException or IOException or UnauthorizedAccessException)
        {
            Error = UserMessages.For(ex);
            return;
        }
        AdminPassword = AdminPasswordRepeat = OperatorPassword = OperatorPasswordRepeat = "";
        done();
    }

    private string? Validate()
    {
        if (string.IsNullOrWhiteSpace(AdminName) || string.IsNullOrWhiteSpace(OperatorName))
            return "Bitte beide Benutzernamen eingeben.";
        if (string.Equals(AdminName.Trim(), OperatorName.Trim(), StringComparison.OrdinalIgnoreCase))
            return "Admin und Operator brauchen verschiedene Namen.";
        if (AdminPassword != AdminPasswordRepeat || OperatorPassword != OperatorPasswordRepeat)
            return "Die Passwörter stimmen nicht überein.";
        if (AdminPassword.Length < NewAccount.MinimumPasswordLength || OperatorPassword.Length < NewAccount.MinimumPasswordLength)
            return $"Passwörter brauchen mindestens {NewAccount.MinimumPasswordLength} Zeichen.";
        return null;
    }
}

/// <summary>Anmelden mit eigenem Namen und Passwort.</summary>
public sealed partial class SignInViewModel(IAuthenticationService auth, Action<IUserSession> signedIn, Action? openRestore = null) : ObservableObject
{
    /// <summary>Vault beschädigt? Eine Sicherung einspielen (Vier-Augen).</summary>
    [RelayCommand]
    private void OpenRestore() => openRestore?.Invoke();

    [ObservableProperty] private string _userName = "";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _notice;

    [RelayCommand]
    private async Task SignInAsync()
    {
        Error = null;
        if (string.IsNullOrWhiteSpace(UserName) || Password.Length == 0)
        {
            Error = "Bitte Benutzername und Passwort eingeben.";
            return;
        }
        IUserSession session;
        try
        {
            session = await auth.SignInAsync(UserName.Trim(), Password);
        }
        catch (Exception ex) when (ex is MascoroException or IOException or UnauthorizedAccessException)
        {
            Error = UserMessages.For(ex);
            return;
        }
        finally
        {
            Password = "";
        }
        signedIn(session);
    }
}
