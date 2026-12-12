using FluentAssertions;
using Microsoft.Data.Sqlite;
using Mascoro.Application.Common;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Vault;

namespace Mascoro.Security.Tests.Vault;

/// <summary>Phase 15b — jeder Platzhalter-Code gehört zu genau einem Dokument des Tresors.</summary>
public sealed class VaultDocumentCodeTests : IDisposable
{
    private const string Password = "Gasdruckregel-Anlage#2026";
    private static readonly Argon2idParameters Cheap = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-code-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;

    public VaultDocumentCodeTests()
    {
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "vault.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private static (Token, string)[] Entries(Guid document, string code) =>
    [
        (new Token($"[Person 1 · {code}]", document, EntityType.Person), "Erika Wennekamp"),
        (new Token($"[E-Mail 1 · {code}]", document, EntityType.Email), "erika@example.de"),
    ];

    [Fact]
    public async Task Stored_tokens_register_their_document_code()
    {
        using var vault = SqliteVaultRepository.Create(_path, Password, Cheap);
        var doc = Guid.CreateVersion7();

        await vault.StoreTokensAsync(Entries(doc, "K7Q2"));

        (await vault.FindDocumentByCodeAsync("K7Q2")).Should().Be(doc);
        (await vault.IsDocumentCodeTakenAsync("K7Q2")).Should().BeTrue();
    }

    [Fact]
    public async Task Unknown_code_is_not_found()
    {
        using var vault = SqliteVaultRepository.Create(_path, Password, Cheap);
        await vault.StoreTokensAsync(Entries(Guid.CreateVersion7(), "K7Q2"));

        (await vault.FindDocumentByCodeAsync("ZZZZ")).Should().BeNull();
        (await vault.IsDocumentCodeTakenAsync("ZZZZ")).Should().BeFalse();
    }

    [Fact]
    public async Task A_code_cannot_belong_to_two_documents()
    {
        using var vault = SqliteVaultRepository.Create(_path, Password, Cheap);
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        await vault.StoreTokensAsync(Entries(first, "K7Q2"));
        var other = new[] { (new Token("[Telefon 1 · K7Q2]", second, EntityType.Phone), "0171 2345678") };

        await FluentActions.Awaiting(() => vault.StoreTokensAsync(other)).Should().ThrowAsync<VaultException>();

        (await vault.RetrieveTokenAsync("[Telefon 1 · K7Q2]")).Should().BeNull("alles oder nichts");
        (await vault.FindDocumentByCodeAsync("K7Q2")).Should().Be(first);
    }

    [Fact]
    public async Task One_document_cannot_mix_codes_in_one_store()
    {
        using var vault = SqliteVaultRepository.Create(_path, Password, Cheap);
        var doc = Guid.CreateVersion7();
        var mixed = new[]
        {
            (new Token("[Person 1 · K7Q2]", doc, EntityType.Person), "Erika Wennekamp"),
            (new Token("[Person 2 · ABCD]", Guid.CreateVersion7(), EntityType.Person), "Max Muster"),
        };

        await FluentActions.Awaiting(() => vault.StoreTokensAsync(mixed)).Should().ThrowAsync<VaultException>();
        (await vault.GetTokenCountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Deleting_a_document_removes_its_tokens_and_code()
    {
        using var vault = SqliteVaultRepository.Create(_path, Password, Cheap);
        var doc = Guid.CreateVersion7();
        var keep = Guid.CreateVersion7();
        await vault.StoreTokensAsync(Entries(doc, "K7Q2"));
        await vault.StoreTokensAsync(Entries(keep, "ABCD"));

        await vault.DeleteDocumentAsync(doc);

        (await vault.RetrieveTokenAsync("[Person 1 · K7Q2]")).Should().BeNull();
        (await vault.IsDocumentCodeTakenAsync("K7Q2")).Should().BeFalse();
        (await vault.FindDocumentByCodeAsync("ABCD")).Should().Be(keep);
        (await vault.GetTokenCountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Codes_survive_reopening()
    {
        var doc = Guid.CreateVersion7();
        using (var vault = SqliteVaultRepository.Create(_path, Password, Cheap))
            await vault.StoreTokensAsync(Entries(doc, "K7Q2"));

        using var reopened = SqliteVaultRepository.Open(_path, Password);
        (await reopened.FindDocumentByCodeAsync("K7Q2")).Should().Be(doc);
    }

    [Theory]
    [InlineData("PV::01924e3c-7a9a-7000-9b2f-123456789abc::AAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("Person 1")]
    [InlineData("[Person 1 · K7Q2] ")]
    public async Task Only_placeholders_in_the_current_format_are_stored(string value)
    {
        // Was nicht im Format A ist, kann nie zurückgewandelt werden — der Tresor nimmt es gar nicht erst an.
        using var vault = SqliteVaultRepository.Create(_path, Password, Cheap);

        await FluentActions.Awaiting(() => vault.StoreTokensAsync([(new Token(value, Guid.CreateVersion7(), EntityType.Person), "Erika")]))
            .Should().ThrowAsync<VaultException>();
        (await vault.GetTokenCountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Document_codes_need_the_originals_key()
    {
        VaultAccounts.SetUp(_path, new NewAccount("admin.krause", "Admin#Passwort26"), new NewAccount("op.yilmaz", "Operator#Passwort26"), Cheap);
        using var admin = await VaultAccounts.SignInAsync(_path, "admin.krause", "Admin#Passwort26");

        await FluentActions.Awaiting(() => admin.Vault.FindDocumentByCodeAsync("K7Q2")).Should().ThrowAsync<UnauthorizedAccessException>();
        await FluentActions.Awaiting(() => admin.Vault.IsDocumentCodeTakenAsync("K7Q2")).Should().ThrowAsync<UnauthorizedAccessException>();
        await FluentActions.Awaiting(() => admin.Vault.DeleteDocumentAsync(Guid.CreateVersion7())).Should().ThrowAsync<UnauthorizedAccessException>();
    }
}
