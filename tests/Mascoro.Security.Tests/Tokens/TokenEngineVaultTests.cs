using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Tokens;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Tests.Tokens;

/// <summary>TokenEngine mit dem echten, verschlüsselten SQLite-Vault (Zuordnung und Integrität über die Verschlüsselung des Tresors).</summary>
public sealed class TokenEngineVaultTests : IDisposable
{
    private const string Password = "Gasdruckregel-Anlage#2026";
    private static readonly Argon2idParameters Cheap = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-token-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;

    public TokenEngineVaultTests()
    {
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "vault.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private static Document Report()
    {
        const string text = "Kundin Erika Wennekamp, IBAN DE89 3704 0044 0532 0130 00";
        return new Document(Guid.CreateVersion7(), "/test/brief.txt", text,
        [
            new Entity(EntityType.Person, 7, 22, "Erika Wennekamp"),
            new Entity(EntityType.Iban, 29, 56, "DE89 3704 0044 0532 0130 00"),
        ]);
    }

    [Fact]
    public async Task Placeholders_survive_closing_and_reopening_the_vault()
    {
        var doc = Report();
        string anonymized;
        using (var vault = SqliteVaultRepository.Create(_path, Password, Cheap))
            anonymized = (await new TokenEngine(vault).TokenizeAsync(doc)).AnonymizedDocument.RawText;

        using var reopened = SqliteVaultRepository.Open(_path, Password);
        var restored = await new TokenEngine(reopened).DetokenizeAsync(anonymized, doc.Id, UserRole.Operator);

        restored.Should().Be(doc.RawText);
        anonymized.Should().MatchRegex(@"^Kundin \[Person 1 · [0-9A-Z]{4}\], IBAN \[IBAN 1 · [0-9A-Z]{4}\]$");
    }

    [Fact]
    public async Task Placeholders_of_one_vault_are_not_accepted_by_another_vault()
    {
        var doc = Report();
        string anonymized;
        using (var vault = SqliteVaultRepository.Create(_path, Password, Cheap))
            anonymized = (await new TokenEngine(vault).TokenizeAsync(doc)).AnonymizedDocument.RawText;

        using var other = SqliteVaultRepository.Create(Path.Combine(_dir, "other.db"), Password, Cheap);

        var act = () => new TokenEngine(other).DetokenizeAsync(anonymized, doc.Id, UserRole.Operator);

        await act.Should().ThrowAsync<TokenVerificationException>();
    }

    [Fact]
    public async Task Swapped_vault_entry_is_detected()
    {
        // Angreifer mit Zugriff auf die Datei vertauscht die verschlüsselten Werte → die Zusatzdaten (Platzhalter, Dokument, Typ) passen nicht mehr.
        var doc = Report();
        string anonymized;
        using (var vault = SqliteVaultRepository.Create(_path, Password, Cheap))
            anonymized = (await new TokenEngine(vault).TokenizeAsync(doc)).AnonymizedDocument.RawText;
        using (var connection = new SqliteConnection($"Data Source={_path};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE tokens SET encrypted_value = (SELECT encrypted_value FROM tokens t WHERE t.token_value <> tokens.token_value);
                """;
            command.ExecuteNonQuery().Should().Be(2);
        }

        using var reopened = SqliteVaultRepository.Open(_path, Password);
        var act = () => new TokenEngine(reopened).DetokenizeAsync(anonymized, doc.Id, UserRole.Operator);

        await act.Should().ThrowAsync<TokenVerificationException>();
    }

    [Fact]
    public async Task Changed_placeholders_are_repaired_from_the_real_vault()
    {
        var doc = Report();
        using var vault = SqliteVaultRepository.Create(_path, Password, Cheap);
        var engine = new TokenEngine(vault);
        var (_, tokens) = await engine.TokenizeAsync(doc);
        var answer = $"Name: {tokens[0].Value.ToLowerInvariant()}, IBAN: {tokens[1].Value.Replace(" · ", " - ", StringComparison.Ordinal)} bitte.";

        var repaired = await engine.RepairPlaceholdersAsync(answer);

        repaired.Repaired.Should().Be(2);
        (await engine.DetokenizeAsync(repaired.Text, doc.Id, UserRole.Operator))
            .Should().Be("Name: Erika Wennekamp, IBAN: DE89 3704 0044 0532 0130 00 bitte.");
    }

    [Fact]
    public async Task Codeless_placeholders_are_repaired_with_the_chosen_document()
    {
        var doc = Report();
        using var vault = SqliteVaultRepository.Create(_path, Password, Cheap);
        var engine = new TokenEngine(vault);
        await engine.TokenizeAsync(doc);

        var repaired = await engine.RepairPlaceholdersAsync("[Person 1] zahlt per [IBAN 1].", doc.Id);

        (await engine.DetokenizeAsync(repaired.Text, doc.Id, UserRole.Operator))
            .Should().Be("Erika Wennekamp zahlt per DE89 3704 0044 0532 0130 00.");
    }

    [Fact]
    public async Task Without_the_originals_key_the_vault_does_not_even_say_whether_a_code_exists()
    {
        VaultAccounts.SetUp(_path, new Mascoro.Application.Common.NewAccount("admin.krause", "Admin#Passwort26"),
            new Mascoro.Application.Common.NewAccount("op.yilmaz", "Operator#Passwort26"), Cheap);
        using var admin = await VaultAccounts.SignInAsync(_path, "admin.krause", "Admin#Passwort26");

        await FluentActions.Awaiting(() => admin.Vault.FindDocumentByCodeAsync("K7Q2"))
            .Should().ThrowAsync<UnauthorizedAccessException>();
    }
}
