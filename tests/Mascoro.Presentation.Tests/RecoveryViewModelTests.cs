using Mascoro.Application.Common;
using Mascoro.Application.History;
using Mascoro.Application.Repositories;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using FluentAssertions;

namespace Mascoro.Presentation.Tests;

/// <summary>Phase 13 — Seite „Sicherung & Notfall“ (nur Admin) und Wiederherstellen (auch vom Anmeldebildschirm).</summary>
public sealed class RecoveryViewModelTests
{
    private readonly FakeAuth _auth = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeRecovery _recovery = new();
    private readonly FakeSession _admin;
    private readonly List<string> _restored = [];
    private readonly RecoveryViewModel _vm;

    public RecoveryViewModelTests()
    {
        _auth.Accounts["admin.krause"] = ("Admin#Passwort26", UserRole.Admin);
        _auth.Accounts["op.yilmaz"] = ("Operator#Passwort26", UserRole.Operator);
        _admin = new FakeSession(new CurrentUser("admin.krause", UserRole.Admin), _auth);
        var services = new WorkspaceServices(_auth, new FakeAnonymize(), new FakeDetokenize(), new FakeAuditLog(), new FakeAuditLog(),
            _dialogs, _dialogs, TimeProvider.System, new ImmediateUiThread(), _recovery, new HistoryRetentionUseCase(TimeProvider.System), new FakeTheme());
        _vm = new RecoveryViewModel(_admin, services, _restored.Add);
    }

    // ── Sichern ─────────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Backup_asks_for_the_password_again_and_shows_the_checksum()
    {
        _dialogs.NextBackupTarget = "/stick/mascoro.mascoro-backup";
        _vm.BackupPassword = "Admin#Passwort26";

        await _vm.BackupCommand.ExecuteAsync(null);

        _recovery.Backups.Should().Equal(("/stick/mascoro.mascoro-backup", new Credential("admin.krause", "Admin#Passwort26")));
        _dialogs.SuggestedBackupNames.Single().Should().MatchRegex(@"^mascoro-sicherung-\d{4}-\d{2}-\d{2}\.mascoro-backup$");
        _vm.BackupMessage.Should().Contain(new string('c', 64)).And.Contain("offline");
        _vm.BackupPassword.Should().BeEmpty();
        _vm.BackupError.Should().BeNull();
    }

    [Fact]
    public async Task Without_password_nothing_happens()
    {
        await _vm.BackupCommand.ExecuteAsync(null);

        _recovery.Backups.Should().BeEmpty();
        _vm.BackupError.Should().Be("Bitte zur Bestätigung das eigene Passwort eingeben.");
    }

    [Fact]
    public async Task Cancelling_the_save_dialog_creates_nothing()
    {
        _vm.BackupPassword = "Admin#Passwort26";

        await _vm.BackupCommand.ExecuteAsync(null);

        _recovery.Backups.Should().BeEmpty();
        _vm.BackupMessage.Should().BeNull();
    }

    [Fact]
    public async Task A_broken_audit_chain_in_the_backup_is_warned_about()
    {
        _recovery.Receipt = _recovery.Receipt with { AuditChainIntact = false };
        _dialogs.NextBackupTarget = "/stick/x.mascoro-backup";
        _vm.BackupPassword = "Admin#Passwort26";

        await _vm.BackupCommand.ExecuteAsync(null);

        _vm.BackupError.Should().Contain("Protokoll ist schon jetzt beschädigt");
    }

    [Fact]
    public async Task Backup_errors_are_shown()
    {
        _recovery.Failure = new VaultException("Benutzername oder Passwort falsch.");
        _dialogs.NextBackupTarget = "/stick/x.mascoro-backup";
        _vm.BackupPassword = "falsch";

        await _vm.BackupCommand.ExecuteAsync(null);

        _vm.BackupError.Should().Be("Benutzername oder Passwort falsch.");
        _vm.BackupMessage.Should().BeNull();
    }

    // ── Wiederherstellen ────────────────────────────────────────────────────────────────────────────────

    private RestoreViewModel FilledRestore()
    {
        var restore = _vm.Restore;
        _dialogs.NextBackupFile = "/stick/mascoro.mascoro-backup";
        restore.PickFileCommand.Execute(null);
        restore.AdminName = "admin.krause";
        restore.AdminPassword = "Admin#Passwort26";
        restore.OperatorName = "op.yilmaz";
        restore.OperatorPassword = "Operator#Passwort26";
        return restore;
    }

    [Fact]
    public async Task Checking_a_backup_shows_what_is_in_it()
    {
        var restore = FilledRestore();

        await restore.VerifyCommand.ExecuteAsync(null);

        _recovery.Verified.Should().ContainSingle().Which.Should().Be(("/stick/mascoro.mascoro-backup",
            new Credential("admin.krause", "Admin#Passwort26"), new Credential("op.yilmaz", "Operator#Passwort26")));
        restore.Message.Should().Contain("42").And.Contain("3 Konten").And.Contain("01.12.2026");
        restore.AdminPassword.Should().BeEmpty();
        restore.OperatorPassword.Should().BeEmpty();
    }

    [Fact]
    public async Task Restoring_needs_the_confirmation_that_newer_data_is_lost()
    {
        var restore = FilledRestore();

        restore.RestoreCommand.CanExecute(null).Should().BeFalse();
        restore.Confirmed = true;
        restore.RestoreCommand.CanExecute(null).Should().BeTrue();
        await restore.RestoreCommand.ExecuteAsync(null);

        _recovery.Restored.Should().ContainSingle();
        _restored.Should().ContainSingle().Which.Should().Contain("wiederhergestellt").And.Contain("anmelden");
    }

    [Fact]
    public async Task Missing_fields_are_reported_before_anything_runs()
    {
        var restore = _vm.Restore;
        restore.AdminName = "admin.krause";

        await restore.VerifyCommand.ExecuteAsync(null);

        _recovery.Verified.Should().BeEmpty();
        restore.Error.Should().Be("Bitte die Sicherungsdatei wählen und beide Personen (Admin und Bearbeiter) anmelden lassen.");
    }

    [Fact]
    public async Task Four_eyes_violations_are_explained()
    {
        _recovery.Failure = new UnauthorizedAccessException("Vier-Augen-Prinzip: Es braucht zwei verschiedene Personen.");
        var restore = FilledRestore();
        restore.Confirmed = true;

        await restore.RestoreCommand.ExecuteAsync(null);

        restore.Error.Should().Be("Vier-Augen-Prinzip: Es braucht zwei verschiedene Personen.");
        _restored.Should().BeEmpty();
    }

    [Fact]
    public void The_restore_on_the_admin_page_has_no_back_button()
    {
        _vm.Restore.CanGoBack.Should().BeFalse();
        new RestoreViewModel(_recovery, _dialogs, _ => { }, () => { }).CanGoBack.Should().BeTrue();
    }

    // ── Notfallschlüssel ────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Status_shows_whether_a_recovery_key_exists()
    {
        await _vm.LoadCommand.ExecuteAsync(null);
        _vm.KeyStatus.Should().Be("Es gibt noch keinen Notfallschlüssel.");

        _admin.RecoveryKeyCreated = new DateTimeOffset(2026, 12, 5, 9, 30, 0, TimeSpan.Zero);
        await _vm.LoadCommand.ExecuteAsync(null);
        _vm.KeyStatus.Should().StartWith("Notfallschlüssel vom 05.12.2026");
    }

    [Fact]
    public async Task Creating_the_key_needs_an_operator_and_shows_both_parts_once()
    {
        _vm.WitnessName = "op.yilmaz";
        _vm.WitnessPassword = "Operator#Passwort26";

        await _vm.CreateKeyCommand.ExecuteAsync(null);

        _admin.RecoveryKeyWitnesses.Should().ContainSingle().Which.User.UserName.Should().Be("op.yilmaz");
        _auth.Sessions.Single(s => s.User.UserName == "op.yilmaz").Disposed.Should().BeTrue("der Zeuge wird gleich wieder abgemeldet");
        (_vm.KeyPart1, _vm.KeyPart2).Should().Be(("AAAAA-BBBBB", "CCCCC-DDDDD"));
        _vm.KeyVisible.Should().BeTrue();
        _vm.WitnessPassword.Should().BeEmpty();

        _vm.KeyNotedCommand.Execute(null);

        (_vm.KeyPart1, _vm.KeyPart2, _vm.KeyVisible).Should().Be((null, null, false));
    }

    [Fact]
    public async Task A_wrong_witness_password_is_reported()
    {
        _vm.WitnessName = "op.yilmaz";
        _vm.WitnessPassword = "falsch";

        await _vm.CreateKeyCommand.ExecuteAsync(null);

        _vm.KeyError.Should().StartWith("Bestätigung durch Bearbeiter:");
        _vm.KeyVisible.Should().BeFalse();
    }

    [Fact]
    public async Task With_both_parts_a_new_operator_is_created()
    {
        _vm.RescueName = "op.notfall";
        _vm.RescuePassword = _vm.RescuePasswordRepeat = "Notfall#Passwort26";
        _vm.RescuePart1 = "AAAAA-BBBBB";
        _vm.RescuePart2 = "CCCCC-DDDDD";

        await _vm.RescueCommand.ExecuteAsync(null);

        _admin.Rescued.Should().ContainSingle().Which.Account.UserName.Should().Be("op.notfall");
        _vm.KeyMessage.Should().Be("Bearbeiter-Konto „op.notfall“ mit dem Notfallschlüssel angelegt.");
        (_vm.RescuePassword, _vm.RescuePart1, _vm.RescuePart2).Should().Be(("", "", ""));
    }

    [Fact]
    public async Task A_typo_in_a_part_is_explained()
    {
        _vm.RescueName = "op.notfall";
        _vm.RescuePassword = _vm.RescuePasswordRepeat = "Notfall#Passwort26";
        _vm.RescuePart1 = "XXXXX";
        _vm.RescuePart2 = "CCCCC-DDDDD";

        await _vm.RescueCommand.ExecuteAsync(null);

        _vm.KeyError.Should().Be("Teil 1 ist falsch abgetippt (Prüfsumme stimmt nicht).");
    }

    // ── Aufbewahrungsfrist ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Retention_is_loaded_and_can_be_changed()
    {
        _admin.RetentionDays = 90;
        await _vm.LoadCommand.ExecuteAsync(null);
        _vm.RetentionDays.Should().Be(90);

        _vm.RetentionDays = 30;
        await _vm.SaveRetentionCommand.ExecuteAsync(null);

        _admin.RetentionDays.Should().Be(30);
        _vm.RetentionMessage.Should().Be("Der Verlauf wird jetzt 30 Tage aufbewahrt. Ältere Einträge werden bei jeder Anmeldung gelöscht.");
    }

    [Fact]
    public async Task Invalid_retention_is_explained()
    {
        _vm.RetentionDays = 0;

        await _vm.SaveRetentionCommand.ExecuteAsync(null);

        _vm.RetentionError.Should().Be($"Bitte zwischen {HistoryRetention.MinimumDays} und {HistoryRetention.MaximumDays} Tagen wählen.");
    }
}
