using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using FluentAssertions;

namespace Mascoro.Presentation.Tests;

/// <summary>Konten: Admin verwaltet; neuer Operator nur mit Operator als Zeugen; jeder ändert sein Passwort.</summary>
public sealed class AccountViewModelTests
{
    private readonly FakeAuth _auth = new();
    private readonly FakeSession _admin;

    public AccountViewModelTests()
    {
        _auth.Accounts["admin.krause"] = ("Admin#Passwort26", UserRole.Admin);
        _auth.Accounts["op.yilmaz"] = ("Operator#Passwort26", UserRole.Operator);
        _admin = new FakeSession(new CurrentUser("admin.krause", UserRole.Admin), _auth);
    }

    private async Task<AccountViewModel> AdminView()
    {
        var vm = new AccountViewModel(_admin, _auth);
        await vm.LoadCommand.ExecuteAsync(null);
        return vm;
    }

    [Fact]
    public async Task Admin_sees_all_accounts()
    {
        var vm = await AdminView();

        vm.IsAdmin.Should().BeTrue();
        vm.Accounts.Select(a => (a.UserName, a.Role)).Should().BeEquivalentTo([("admin.krause", UserRole.Admin), ("op.yilmaz", UserRole.Operator)]);
    }

    [Fact]
    public async Task Admin_creates_a_viewer()
    {
        var vm = await AdminView();
        vm.NewUserName = "leser.berg";
        vm.NewPassword = vm.NewPasswordRepeat = "Viewer#Passwort26";
        vm.NewRole = UserRole.Viewer;

        await vm.CreateCommand.ExecuteAsync(null);

        _admin.Created.Single().Should().Be((new NewAccount("leser.berg", "Viewer#Passwort26"), UserRole.Viewer, (IUserSession?)null));
        vm.Accounts.Should().Contain(a => a.UserName == "leser.berg");
        vm.NewPassword.Should().BeEmpty();
        vm.Message.Should().Be("Konto „leser.berg“ angelegt.");
    }

    [Fact]
    public async Task New_operator_needs_an_operator_to_confirm_with_name_and_password()
    {
        var vm = await AdminView();
        vm.NewUserName = "op.schulte";
        vm.NewPassword = vm.NewPasswordRepeat = "Operator2#Pass26";
        vm.NewRole = UserRole.Operator;
        vm.NeedsWitness.Should().BeTrue();

        vm.WitnessName = "op.yilmaz";
        vm.WitnessPassword = "Operator#Passwort26";
        await vm.CreateCommand.ExecuteAsync(null);

        var created = _admin.Created.Single();
        created.Witness!.User.UserName.Should().Be("op.yilmaz");
        ((FakeSession)created.Witness).Disposed.Should().BeTrue("die Zeugen-Sitzung wird sofort wieder geschlossen");
        vm.WitnessPassword.Should().BeEmpty();
    }

    [Fact]
    public async Task Wrong_witness_password_creates_nothing()
    {
        var vm = await AdminView();
        vm.NewUserName = "op.schulte";
        vm.NewPassword = vm.NewPasswordRepeat = "Operator2#Pass26";
        vm.NewRole = UserRole.Operator;
        vm.WitnessName = "op.yilmaz";
        vm.WitnessPassword = "falsch";

        await vm.CreateCommand.ExecuteAsync(null);

        _admin.Created.Should().BeEmpty();
        vm.Error.Should().Be("Bestätigung durch Bearbeiter: Benutzername oder Passwort falsch.");
    }

    [Fact]
    public async Task Password_repeat_must_match()
    {
        var vm = await AdminView();
        vm.NewUserName = "leser.berg";
        vm.NewPassword = "Viewer#Passwort26";
        vm.NewPasswordRepeat = "Viewer#Passwort27";

        await vm.CreateCommand.ExecuteAsync(null);

        _admin.Created.Should().BeEmpty();
        vm.Error.Should().Contain("stimmen nicht überein");
    }

    [Fact]
    public async Task Admin_deletes_the_selected_account_but_not_their_own()
    {
        var vm = await AdminView();
        vm.SelectedAccount = vm.Accounts.Single(a => a.UserName == "admin.krause");
        vm.DeleteCommand.CanExecute(null).Should().BeFalse();

        vm.SelectedAccount = vm.Accounts.Single(a => a.UserName == "op.yilmaz");
        await vm.DeleteCommand.ExecuteAsync(null);

        _admin.Deleted.Should().Equal("op.yilmaz");
        vm.Accounts.Should().NotContain(a => a.UserName == "op.yilmaz");
    }

    [Fact]
    public async Task Everyone_changes_their_own_password()
    {
        var viewer = new FakeSession(new CurrentUser("op.yilmaz", UserRole.Operator), _auth);
        var vm = new AccountViewModel(viewer, _auth);
        await vm.LoadCommand.ExecuteAsync(null);
        vm.IsAdmin.Should().BeFalse();
        vm.Accounts.Should().BeEmpty();

        vm.CurrentPassword = "Operator#Passwort26";
        vm.ChangedPassword = vm.ChangedPasswordRepeat = "Neues#Passwort2026";
        await vm.ChangePasswordCommand.ExecuteAsync(null);

        viewer.PasswordChanges.Should().Equal(("Operator#Passwort26", "Neues#Passwort2026"));
        vm.Message.Should().Be("Passwort geändert.");
        vm.CurrentPassword.Should().BeEmpty();
        vm.ChangedPassword.Should().BeEmpty();
    }
}
