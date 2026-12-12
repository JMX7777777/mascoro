using System.Text;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Tests.Vault;

/// <summary>
/// RED: Backup und Wiederherstellung des Vaults (Threat D-01: Vault-Korruption).
/// Grundsatz: Ein Backup gilt erst als erstellt, wenn es geprüft ist; eine Wiederherstellung
/// ersetzt den Vault nur durch ein geprüftes Backup (Fail-Closed).
/// </summary>
public sealed class VaultBackupTests : IDisposable
{
    private const string Password = "Gasdruckregel-Anlage#2026";
    private static readonly Argon2idParameters Cheap = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-vault-tests", Guid.NewGuid().ToString("N"));
    private readonly string _vaultPath;
    private readonly string _backupPath;

    public VaultBackupTests()
    {
        Directory.CreateDirectory(_dir);
        _vaultPath = Path.Combine(_dir, "vault.db");
        _backupPath = Path.Combine(_dir, "backup", "vault-2026-12-04.mascorobak");
        Directory.CreateDirectory(Path.GetDirectoryName(_backupPath)!);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private static Token NewToken() =>
        new(TestCodes.Placeholder(), Guid.NewGuid(), EntityType.Person);

    private async Task<Token> CreateVaultWithAsync(string originalValue)
    {
        var token = NewToken();
        using var vault = SqliteVaultRepository.Create(_vaultPath, Password, Cheap);
        await vault.StoreTokenAsync(token, originalValue);
        return token;
    }

    private static async Task<string?> ReadAsync(string path, Token token, string password = Password)
    {
        using var vault = SqliteVaultRepository.Open(path, password);
        return (await vault.RetrieveTokenAsync(token.Value))?.OriginalValue;
    }

    private static async Task<long> CountAsync(string path)
    {
        using var vault = SqliteVaultRepository.Open(path, Password);
        return await vault.GetTokenCountAsync();
    }

    private string[] FilesInTestDir() =>
        Directory.GetFiles(_dir, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(_dir, f)).Order().ToArray();

    // ── Backup erstellen ─────────────────────────────────────────────────────

    [Fact]
    public async Task Backup_contains_all_tokens_and_opens_with_the_vault_password()
    {
        var token = await CreateVaultWithAsync("Max Mustermann");

        await VaultBackup.CreateAsync(_vaultPath, _backupPath, Password);

        (await ReadAsync(_backupPath, token)).Should().Be("Max Mustermann");
    }

    [Fact]
    public async Task Backup_is_a_snapshot_unaffected_by_later_changes()
    {
        await CreateVaultWithAsync("vorher");
        await VaultBackup.CreateAsync(_vaultPath, _backupPath, Password);

        using (var vault = SqliteVaultRepository.Open(_vaultPath, Password))
            await vault.StoreTokenAsync(NewToken(), "nachher");

        (await CountAsync(_backupPath)).Should().Be(1);
        (await CountAsync(_vaultPath)).Should().Be(2);
    }

    [Fact]
    public async Task Backup_file_contains_no_plaintext_values()
    {
        await CreateVaultWithAsync("max.mustermann@stadtwerke.de");

        await VaultBackup.CreateAsync(_vaultPath, _backupPath, Password);

        Encoding.UTF8.GetString(await File.ReadAllBytesAsync(_backupPath)).Should().NotContain("mustermann");
    }

    [Fact]
    public async Task Backup_with_wrong_password_is_rejected_and_leaves_no_files_behind()
    {
        await CreateVaultWithAsync("Wert");
        var before = FilesInTestDir();

        var act = () => VaultBackup.CreateAsync(_vaultPath, _backupPath, "falsches-passwort");

        await act.Should().ThrowAsync<VaultException>();
        FilesInTestDir().Should().Equal(before);
    }

    [Fact]
    public async Task Backup_never_overwrites_an_existing_file()
    {
        await CreateVaultWithAsync("Wert");
        await File.WriteAllTextAsync(_backupPath, "älteres Backup");

        var act = () => VaultBackup.CreateAsync(_vaultPath, _backupPath, Password);

        await act.Should().ThrowAsync<VaultException>();
        (await File.ReadAllTextAsync(_backupPath)).Should().Be("älteres Backup");
    }

    [Fact]
    public async Task Backup_of_missing_vault_is_rejected_and_creates_nothing()
    {
        var act = () => VaultBackup.CreateAsync(_vaultPath, _backupPath, Password);

        await act.Should().ThrowAsync<VaultException>();
        FilesInTestDir().Should().BeEmpty();
    }

    // ── Wiederherstellen ─────────────────────────────────────────────────────

    [Fact]
    public async Task Restore_returns_vault_to_the_state_of_the_backup()
    {
        var kept = await CreateVaultWithAsync("bleibt");
        await VaultBackup.CreateAsync(_vaultPath, _backupPath, Password);
        var later = NewToken();
        using (var vault = SqliteVaultRepository.Open(_vaultPath, Password))
            await vault.StoreTokenAsync(later, "kam später");

        await VaultBackup.RestoreAsync(_backupPath, _vaultPath, Password);

        (await ReadAsync(_vaultPath, kept)).Should().Be("bleibt");
        (await ReadAsync(_vaultPath, later)).Should().BeNull();
    }

    [Fact]
    public async Task Restore_keeps_the_replaced_vault_as_pre_restore_copy()
    {
        await CreateVaultWithAsync("alt");
        await VaultBackup.CreateAsync(_vaultPath, _backupPath, Password);
        var later = NewToken();
        using (var vault = SqliteVaultRepository.Open(_vaultPath, Password))
            await vault.StoreTokenAsync(later, "nur im ersetzten Vault");

        await VaultBackup.RestoreAsync(_backupPath, _vaultPath, Password);

        (await ReadAsync(_vaultPath + ".pre-restore", later)).Should().Be("nur im ersetzten Vault");
    }

    [Fact]
    public async Task Restore_works_when_the_vault_file_was_lost()
    {
        var token = await CreateVaultWithAsync("gerettet");
        await VaultBackup.CreateAsync(_vaultPath, _backupPath, Password);
        File.Delete(_vaultPath);

        await VaultBackup.RestoreAsync(_backupPath, _vaultPath, Password);

        (await ReadAsync(_vaultPath, token)).Should().Be("gerettet");
    }

    [Fact]
    public async Task Restore_does_not_consume_the_backup()
    {
        var token = await CreateVaultWithAsync("Wert");
        await VaultBackup.CreateAsync(_vaultPath, _backupPath, Password);

        await VaultBackup.RestoreAsync(_backupPath, _vaultPath, Password);

        (await ReadAsync(_backupPath, token)).Should().Be("Wert");
    }

    [Fact]
    public async Task Restore_from_tampered_backup_fails_and_leaves_vault_untouched()
    {
        var a = await CreateVaultWithAsync("A");
        var b = NewToken();
        using (var vault = SqliteVaultRepository.Open(_vaultPath, Password))
            await vault.StoreTokenAsync(b, "B");
        await VaultBackup.CreateAsync(_vaultPath, _backupPath, Password);
        using (var connection = new SqliteConnection($"Data Source={_backupPath};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = $"""
                UPDATE tokens SET encrypted_value =
                  (SELECT encrypted_value FROM tokens WHERE token_value = '{b.Value}')
                WHERE token_value = '{a.Value}';
                """;
            command.ExecuteNonQuery();
        }
        var vaultBytesBefore = await File.ReadAllBytesAsync(_vaultPath);
        var filesBefore = FilesInTestDir();

        var act = () => VaultBackup.RestoreAsync(_backupPath, _vaultPath, Password);

        await act.Should().ThrowAsync<VaultException>();
        (await File.ReadAllBytesAsync(_vaultPath)).Should().Equal(vaultBytesBefore);
        FilesInTestDir().Should().Equal(filesBefore);
    }

    [Fact]
    public async Task Restore_with_wrong_password_fails_and_leaves_vault_untouched()
    {
        await CreateVaultWithAsync("Wert");
        await VaultBackup.CreateAsync(_vaultPath, _backupPath, Password);
        var vaultBytesBefore = await File.ReadAllBytesAsync(_vaultPath);
        var filesBefore = FilesInTestDir();

        var act = () => VaultBackup.RestoreAsync(_backupPath, _vaultPath, "falsches-passwort");

        await act.Should().ThrowAsync<VaultException>();
        (await File.ReadAllBytesAsync(_vaultPath)).Should().Equal(vaultBytesBefore);
        FilesInTestDir().Should().Equal(filesBefore);
    }

    [Fact]
    public async Task Restore_from_missing_backup_fails_and_creates_nothing()
    {
        var act = () => VaultBackup.RestoreAsync(_backupPath, _vaultPath, Password);

        await act.Should().ThrowAsync<VaultException>();
        FilesInTestDir().Should().BeEmpty();
    }
}
