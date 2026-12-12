using System.Text;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Tests.Vault;

/// <summary>
/// RED: SQLite-Vault mit Verschlüsselung pro Eintrag (AES-256-GCM) und Argon2id-geschütztem Schlüssel.
/// Jeder Test arbeitet mit einer eigenen Vault-Datei in einem temporären Ordner.
/// </summary>
public sealed class SqliteVaultRepositoryTests : IDisposable
{
    private const string Password = "Gasdruckregel-Anlage#2026";
    private static readonly Argon2idParameters Cheap = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-vault-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;

    public SqliteVaultRepositoryTests()
    {
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "vault.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private SqliteVaultRepository CreateVault(string password = Password) =>
        SqliteVaultRepository.Create(_path, password, Cheap);

    private SqliteVaultRepository OpenVault(string password = Password) =>
        SqliteVaultRepository.Open(_path, password);

    private static Token NewToken(EntityType type = EntityType.Email, Guid? documentId = null) =>
        new(TestCodes.Placeholder(type), documentId ?? Guid.NewGuid(), type);

    private void ExecuteRawSql(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={_path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    // ── Speichern / Laden ────────────────────────────────────────────────────

    [Fact]
    public async Task Stored_token_can_be_retrieved_with_original_value()
    {
        using var vault = CreateVault();
        var token = NewToken(EntityType.Iban);

        await vault.StoreTokenAsync(token, "DE89 3704 0044 0532 0130 00");
        var result = await vault.RetrieveTokenAsync(token.Value);

        result.Should().NotBeNull();
        result!.Value.Token.Should().Be(token);
        result.Value.OriginalValue.Should().Be("DE89 3704 0044 0532 0130 00");
    }

    [Fact]
    public async Task Retrieve_unknown_token_returns_null()
    {
        using var vault = CreateVault();

        var result = await vault.RetrieveTokenAsync("PV::gibt-es-nicht::eA==");

        result.Should().BeNull();
    }

    [Fact]
    public async Task Storing_the_same_token_twice_is_rejected()
    {
        using var vault = CreateVault();
        var token = NewToken();
        await vault.StoreTokenAsync(token, "erster Wert");

        var act = () => vault.StoreTokenAsync(token, "zweiter Wert");

        await act.Should().ThrowAsync<VaultException>();
        (await vault.RetrieveTokenAsync(token.Value))!.Value.OriginalValue.Should().Be("erster Wert");
    }

    [Fact]
    public async Task Token_count_reflects_stored_and_deleted_tokens()
    {
        using var vault = CreateVault();
        var a = NewToken();
        var b = NewToken();

        await vault.StoreTokenAsync(a, "A");
        await vault.StoreTokenAsync(b, "B");
        (await vault.GetTokenCountAsync()).Should().Be(2);

        await vault.DeleteTokenAsync(a.Value);
        (await vault.GetTokenCountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Deleted_token_is_no_longer_retrievable()
    {
        using var vault = CreateVault();
        var token = NewToken();
        await vault.StoreTokenAsync(token, "Max Mustermann");

        await vault.DeleteTokenAsync(token.Value);

        (await vault.RetrieveTokenAsync(token.Value)).Should().BeNull();
    }

    [Fact]
    public async Task Deleted_entry_is_physically_removed_from_the_file()
    {
        // DSGVO Art. 17: Nach dem Löschen darf der (verschlüsselte) Originalwert nicht mehr in der Datei stehen —
        // sonst ließe er sich mit Passwort aus den freien SQLite-Seiten zurückholen.
        using var vault = CreateVault();
        var token = NewToken();
        await vault.StoreTokenAsync(token, "Max Mustermann");
        byte[] ciphertext;
        using (var connection = new SqliteConnection($"Data Source={_path};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT encrypted_value FROM tokens WHERE token_value = '{token.Value}';";
            ciphertext = (byte[])command.ExecuteScalar()!;
        }

        await vault.DeleteTokenAsync(token.Value);

        var file = await File.ReadAllBytesAsync(_path);
        file.AsSpan().IndexOf(ciphertext).Should().Be(-1, "gelöschte Chiffrate müssen überschrieben werden");
        file.AsSpan().IndexOf(Encoding.UTF8.GetBytes(token.Value)).Should().Be(-1, "auch der Token-String darf nicht übrig bleiben");
    }

    [Fact]
    public async Task Several_tokens_are_stored_together()
    {
        using var vault = CreateVault();
        var a = NewToken(EntityType.Person);
        var b = new Token(PlaceholderFormat.Create("E-Mail", 1, a.Value[^5..^1]), a.DocumentId, EntityType.Email);   // derselbe Code

        await vault.StoreTokensAsync([(a, "Jonas Wennekamp"), (b, "jonas@example.org")]);

        (await vault.GetTokenCountAsync()).Should().Be(2);
        (await vault.RetrieveTokenAsync(b.Value))!.Value.OriginalValue.Should().Be("jonas@example.org");
    }

    [Fact]
    public async Task Storing_several_tokens_is_all_or_nothing()
    {
        using var vault = CreateVault();
        var existing = NewToken();
        await vault.StoreTokenAsync(existing, "alt");

        var act = () => vault.StoreTokensAsync([(NewToken(), "eins"), (existing, "doppelt"), (NewToken(), "drei")]);

        await act.Should().ThrowAsync<VaultException>();
        (await vault.GetTokenCountAsync()).Should().Be(1, "kein halber Vorgang darf Zuordnungen zurücklassen");
    }

    [Fact]
    public async Task Storing_an_empty_batch_does_nothing()
    {
        using var vault = CreateVault();

        await vault.StoreTokensAsync([]);

        (await vault.GetTokenCountAsync()).Should().Be(0);
    }

    // ── Passwort / Wiederöffnen ──────────────────────────────────────────────

    [Fact]
    public async Task Reopening_with_correct_password_keeps_data()
    {
        var token = NewToken(EntityType.StationId);
        using (var vault = CreateVault())
            await vault.StoreTokenAsync(token, "DS 3001.A");

        using var reopened = OpenVault();
        var result = await reopened.RetrieveTokenAsync(token.Value);

        result!.Value.OriginalValue.Should().Be("DS 3001.A");
    }

    [Fact]
    public void Reopening_with_wrong_password_throws_VaultException()
    {
        using (CreateVault()) { }

        var act = () => OpenVault("falsches-passwort");

        act.Should().Throw<VaultException>();
    }

    [Fact]
    public void Opening_a_missing_vault_fails_and_creates_no_file()
    {
        // Fail-Closed: Ein Tippfehler im Pfad darf nicht still einen neuen, leeren Vault erzeugen.
        var act = () => OpenVault();

        act.Should().Throw<VaultException>();
        File.Exists(_path).Should().BeFalse();
    }

    [Fact]
    public void Creating_over_an_existing_file_is_refused_and_leaves_it_untouched()
    {
        File.WriteAllBytes(_path, [1, 2, 3, 4]);

        var act = () => CreateVault();

        act.Should().Throw<VaultException>();
        File.ReadAllBytes(_path).Should().Equal(1, 2, 3, 4);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Creating_with_empty_password_is_rejected(string password)
    {
        var act = () => CreateVault(password);

        act.Should().Throw<ArgumentException>();
        File.Exists(_path).Should().BeFalse("ohne gültiges Passwort darf keine Vault-Datei entstehen");
    }

    [Fact]
    public void Opening_a_file_that_is_not_a_vault_throws_VaultException()
    {
        File.WriteAllBytes(_path, Encoding.UTF8.GetBytes("das ist keine SQLite-Datei, sondern Müll"));

        var act = () => OpenVault();

        act.Should().Throw<VaultException>();
    }

    // ── Vertraulichkeit auf der Platte ───────────────────────────────────────

    [Fact]
    public async Task Original_values_and_password_never_appear_in_the_database_file()
    {
        using (var vault = CreateVault())
            await vault.StoreTokenAsync(NewToken(), "max.mustermann@stadtwerke.de");
        SqliteConnection.ClearAllPools();

        var fileContent = Encoding.UTF8.GetString(await File.ReadAllBytesAsync(_path));

        fileContent.Should().NotContain("mustermann");
        fileContent.Should().NotContain(Password);
    }

    // ── Manipulation (Angreifer mit direktem Dateizugriff, Threat T-01) ──────

    [Fact]
    public async Task VerifyIntegrity_is_true_for_untouched_vault()
    {
        using var vault = CreateVault();
        await vault.StoreTokenAsync(NewToken(), "A");
        await vault.StoreTokenAsync(NewToken(), "B");

        (await vault.VerifyIntegrityAsync()).Should().BeTrue();
    }

    [Fact]
    public async Task Swapping_encrypted_values_between_tokens_is_detected()
    {
        using var vault = CreateVault();
        var a = NewToken();
        var b = NewToken();
        await vault.StoreTokenAsync(a, "Wert A");
        await vault.StoreTokenAsync(b, "Wert B");

        ExecuteRawSql($"""
            UPDATE tokens SET encrypted_value =
              (SELECT encrypted_value FROM tokens WHERE token_value = '{b.Value}')
            WHERE token_value = '{a.Value}';
            """);

        var act = () => vault.RetrieveTokenAsync(a.Value);
        await act.Should().ThrowAsync<TokenVerificationException>();
        (await vault.VerifyIntegrityAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Changing_document_id_of_an_entry_is_detected()
    {
        using var vault = CreateVault();
        var token = NewToken();
        await vault.StoreTokenAsync(token, "Wert");

        ExecuteRawSql($"UPDATE tokens SET document_id = '{Guid.NewGuid()}' WHERE token_value = '{token.Value}';");

        (await vault.VerifyIntegrityAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Changing_entity_type_of_an_entry_is_detected()
    {
        using var vault = CreateVault();
        var token = NewToken(EntityType.Email);
        await vault.StoreTokenAsync(token, "Wert");

        ExecuteRawSql($"UPDATE tokens SET entity_type = {(int)EntityType.Person} WHERE token_value = '{token.Value}';");

        (await vault.VerifyIntegrityAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Operations_after_dispose_are_rejected()
    {
        var vault = CreateVault();
        vault.Dispose();

        var act = () => vault.GetTokenCountAsync();

        await act.Should().ThrowAsync<ObjectDisposedException>();
    }
}
