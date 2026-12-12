using Mascoro.Application.Common;
using Mascoro.Application.Packages;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Packages;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Tests.Packages;

/// <summary>
/// Phase 15e: Paket-Einstellungen und eigene Begriffe liegen im Vault, signiert mit „config-mac“ (nur Admin + Bearbeiter).
/// Wer die Datei bearbeitet (z. B. ein Leser), kann Pakete nicht still abschalten — Fail-Closed.
/// </summary>
public sealed class DetectionSettingsTests : IDisposable
{
    private static readonly Argon2idParameters FastKdf = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);
    private static readonly NewAccount Admin = new("admin.krause", "Admin#Passwort26");
    private static readonly NewAccount Operator = new("op.yilmaz", "Operator#Passwort26");
    private static readonly NewAccount Viewer = new("leser.a", "Viewer#Passwort26");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-config-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private readonly List<IDisposable> _open = [];

    public DetectionSettingsTests()
    {
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "vault.db");
    }

    public void Dispose()
    {
        foreach (var d in _open)
            d.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private async Task<SqliteDetectionSettings> Settings(NewAccount account)
    {
        var access = await VaultAccounts.SignInAsync(_path, account.UserName, account.Password);
        _open.Add(access);
        return access.CreateDetectionSettings();
    }

    private void Sql(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={_path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    [Fact]
    public async Task Setup_stores_the_chosen_packages()
    {
        VaultAccounts.SetUp(_path, Admin, Operator, FastKdf, ["kanzlei"]);

        (await (await Settings(Operator)).LoadAsync()).EnabledPackages.Should().Equal("kanzlei");
    }

    [Fact]
    public async Task Setup_without_choice_has_only_basic_protection()
    {
        VaultAccounts.SetUp(_path, Admin, Operator, FastKdf);

        (await (await Settings(Admin)).LoadAsync()).Should().BeEquivalentTo(DetectionSettings.Empty);
    }

    [Fact]
    public void Setup_rejects_unknown_packages()
    {
        var act = () => VaultAccounts.SetUp(_path, Admin, Operator, FastKdf, ["gibt-es-nicht"]);

        act.Should().Throw<ArgumentException>();
        File.Exists(_path).Should().BeFalse();
    }

    [Fact]
    public async Task Admin_saves_and_operator_reads_everything()
    {
        VaultAccounts.SetUp(_path, Admin, Operator, FastKdf);
        var imported = new DetectionPackage("steuerbuero", "Steuerbüro", "1.0", "", [PackageEntry.ForPattern("Mandant", @"M-\d{6}", "Mandant")], ["AO"]);
        var settings = new DetectionSettings(["gas-wasser", "steuerbuero"], [imported], [PackageEntry.Words("Projekt", "Sonnenhof")]);

        await (await Settings(Admin)).SaveAsync(settings);

        (await (await Settings(Operator)).LoadAsync()).Should().BeEquivalentTo(settings);
    }

    [Fact]
    public async Task Changed_settings_are_detected()
    {
        VaultAccounts.SetUp(_path, Admin, Operator, FastKdf, ["gas-wasser"]);
        Sql("UPDATE meta SET value = replace(value, 'gas-wasser', 'kanzlei') WHERE key = 'detection_config';");

        var act = async () => await (await Settings(Operator)).LoadAsync();

        await act.Should().ThrowAsync<VaultException>().WithMessage("*verändert*");
    }

    [Fact]
    public async Task Missing_settings_are_detected()
    {
        VaultAccounts.SetUp(_path, Admin, Operator, FastKdf, ["gas-wasser"]);
        Sql("DELETE FROM meta WHERE key LIKE 'detection_config%';");

        var act = async () => await (await Settings(Operator)).LoadAsync();

        await act.Should().ThrowAsync<VaultException>();
    }

    [Fact]
    public async Task Missing_signature_alone_is_detected()
    {
        VaultAccounts.SetUp(_path, Admin, Operator, FastKdf, ["gas-wasser"]);
        Sql("DELETE FROM meta WHERE key = 'detection_config_mac';");

        var act = async () => await (await Settings(Operator)).LoadAsync();

        (await act.Should().ThrowAsync<VaultException>()).Which.Message.Should().Contain("verändert");
    }

    [Fact]
    public async Task Viewer_cannot_read_or_save()
    {
        VaultAccounts.SetUp(_path, Admin, Operator, FastKdf);
        using (var admin = await VaultAccounts.SignInAsync(_path, Admin.UserName, Admin.Password))
            await admin.CreateAccountAsync(Viewer, UserRole.Viewer);
        var viewer = await Settings(Viewer);

        await ((Func<Task>)(() => viewer.LoadAsync())).Should().ThrowAsync<UnauthorizedAccessException>();
        await ((Func<Task>)(() => viewer.SaveAsync(DetectionSettings.Empty))).Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public void Only_admin_and_operator_hold_the_config_key()
    {
        VaultKeySet.CapabilitiesOf(UserRole.Admin).Should().Contain(VaultCapability.ConfigSigning);
        VaultKeySet.CapabilitiesOf(UserRole.Operator).Should().Contain(VaultCapability.ConfigSigning);
        VaultKeySet.CapabilitiesOf(UserRole.Viewer).Should().NotContain(VaultCapability.ConfigSigning);
    }
}
