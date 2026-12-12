using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Tests.Vault;

/// <summary>
/// RED: Schlüsselverwaltung nach dem Wrapping-Prinzip (security-concept.md §3.4).
/// Der Master Key ist zufällig und bleibt fest; das Passwort schützt ihn nur (Wrapping-Schlüssel per Argon2id).
/// Ein Passwortwechsel verschlüsselt daher nur den Master Key neu — nie die Einträge.
/// </summary>
public sealed class VaultKeyManagerTests : IDisposable
{
    private const string OldPassword = "altes-Passwort#2026";
    private const string NewPassword = "neues-Passwort#2027";
    private static readonly Argon2idParameters Cheap = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-vault-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;

    public VaultKeyManagerTests()
    {
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "vault.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private static Token NewToken() =>
        new(TestCodes.Placeholder(EntityType.Address), Guid.NewGuid(), EntityType.Address);

    private async Task<Token> CreateVaultWithAsync(string originalValue)
    {
        var token = NewToken();
        using var vault = SqliteVaultRepository.Create(_path, OldPassword, Cheap);
        await vault.StoreTokenAsync(token, originalValue);
        return token;
    }

    private async Task<string?> ReadAsync(Token token, string password)
    {
        using var vault = SqliteVaultRepository.Open(_path, password);
        return (await vault.RetrieveTokenAsync(token.Value))?.OriginalValue;
    }

    private byte[] QueryBlob(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={_path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (byte[])command.ExecuteScalar()!;
    }

    [Fact]
    public async Task After_password_change_vault_opens_with_new_password_and_keeps_data()
    {
        var token = await CreateVaultWithAsync("Hauptstraße 1, 12345 Musterstadt");

        await VaultKeyManager.ChangePasswordAsync(_path, OldPassword, NewPassword);

        (await ReadAsync(token, NewPassword)).Should().Be("Hauptstraße 1, 12345 Musterstadt");
    }

    [Fact]
    public async Task After_password_change_old_password_is_rejected()
    {
        await CreateVaultWithAsync("Wert");

        await VaultKeyManager.ChangePasswordAsync(_path, OldPassword, NewPassword);

        var act = () => SqliteVaultRepository.Open(_path, OldPassword);
        act.Should().Throw<VaultException>();
    }

    [Fact]
    public async Task Password_change_does_not_re_encrypt_entries()
    {
        var token = await CreateVaultWithAsync("Wert");
        var sql = $"SELECT encrypted_value FROM tokens WHERE token_value = '{token.Value}';";
        var before = QueryBlob(sql);

        await VaultKeyManager.ChangePasswordAsync(_path, OldPassword, NewPassword);

        QueryBlob(sql).Should().Equal(before, "nur der Master Key wird neu verpackt (Wrapping-Prinzip)");
    }

    [Fact]
    public async Task Password_change_uses_a_fresh_salt()
    {
        await CreateVaultWithAsync("Wert");
        const string sql = "SELECT value FROM meta WHERE key = 'kdf_salt';";
        var before = QueryBlob(sql);

        await VaultKeyManager.ChangePasswordAsync(_path, OldPassword, NewPassword);

        QueryBlob(sql).Should().NotEqual(before);
    }

    [Fact]
    public async Task Password_change_can_raise_argon2id_cost()
    {
        var token = await CreateVaultWithAsync("Wert");
        var stronger = Cheap with { Iterations = 5, MemoryBytes = 20 * 1024 * 1024 };

        await VaultKeyManager.ChangePasswordAsync(_path, OldPassword, NewPassword, stronger);

        BitConverter.ToInt64(QueryBlob("SELECT value FROM meta WHERE key = 'kdf_iterations';")).Should().Be(5);
        BitConverter.ToInt32(QueryBlob("SELECT value FROM meta WHERE key = 'kdf_memory_bytes';")).Should().Be(20 * 1024 * 1024);
        (await ReadAsync(token, NewPassword)).Should().Be("Wert");
    }

    [Fact]
    public async Task Password_change_without_new_parameters_keeps_existing_cost()
    {
        await CreateVaultWithAsync("Wert");

        await VaultKeyManager.ChangePasswordAsync(_path, OldPassword, NewPassword);

        BitConverter.ToInt64(QueryBlob("SELECT value FROM meta WHERE key = 'kdf_iterations';")).Should().Be(3);
        BitConverter.ToInt32(QueryBlob("SELECT value FROM meta WHERE key = 'kdf_memory_bytes';")).Should().Be(19 * 1024 * 1024);
    }

    [Fact]
    public async Task Wrong_current_password_is_rejected_and_vault_stays_unchanged()
    {
        var token = await CreateVaultWithAsync("Wert");
        var bytesBefore = await File.ReadAllBytesAsync(_path);

        var act = () => VaultKeyManager.ChangePasswordAsync(_path, "geraten", NewPassword);

        await act.Should().ThrowAsync<VaultException>();
        (await File.ReadAllBytesAsync(_path)).Should().Equal(bytesBefore);
        (await ReadAsync(token, OldPassword)).Should().Be("Wert");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_new_password_is_rejected_and_vault_stays_unchanged(string newPassword)
    {
        await CreateVaultWithAsync("Wert");
        var bytesBefore = await File.ReadAllBytesAsync(_path);

        var act = () => VaultKeyManager.ChangePasswordAsync(_path, OldPassword, newPassword);

        await act.Should().ThrowAsync<ArgumentException>();
        (await File.ReadAllBytesAsync(_path)).Should().Equal(bytesBefore);
    }

    [Fact]
    public async Task Changing_password_of_missing_vault_fails_and_creates_nothing()
    {
        var act = () => VaultKeyManager.ChangePasswordAsync(_path, OldPassword, NewPassword);

        await act.Should().ThrowAsync<VaultException>();
        File.Exists(_path).Should().BeFalse();
    }
}
