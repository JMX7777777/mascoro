using Mascoro.Application.Repositories;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;

namespace Mascoro.Security.Tests.Tokens;

/// <summary>Einfacher Vault-Ersatz für schnelle Tests (der echte Vault wird in TokenEngineVaultTests geprüft).</summary>
internal sealed class InMemoryVault : IVaultRepository
{
    public Dictionary<string, (Token Token, string OriginalValue)> Entries { get; } = new(StringComparer.Ordinal);

    /// <summary>Ab dem n-ten Speicheraufruf (1-basiert) schlägt das Speichern fehl.</summary>
    public int? FailOnStore { get; set; }

    public int StoreCalls { get; private set; }
    public int RetrieveCalls { get; private set; }

    public Task StoreTokenAsync(Token token, string originalValue, CancellationToken cancellationToken = default)
    {
        StoreCalls++;
        if (StoreCalls >= FailOnStore)
            throw new VaultException("Speicher voll.");
        if (!Entries.TryAdd(token.Value, (token, originalValue)))
            throw new VaultException("Token existiert bereits.");
        return Task.CompletedTask;
    }

    /// <summary>Alles oder nichts — wie der echte Vault.</summary>
    public Task StoreTokensAsync(IReadOnlyList<(Token Token, string OriginalValue)> entries, CancellationToken cancellationToken = default)
    {
        StoreCalls++;
        if (StoreCalls >= FailOnStore || entries.Any(e => Entries.ContainsKey(e.Token.Value)))
            throw new VaultException("Speichern fehlgeschlagen.");
        foreach (var e in entries)
        {
            Entries.Add(e.Token.Value, e);
            if (PlaceholderFormat.TryParse(e.Token.Value, out _, out _, out var code))
                Codes[code] = e.Token.DocumentId;
        }
        return Task.CompletedTask;
    }

    public Task<(Token Token, string OriginalValue)?> RetrieveTokenAsync(string tokenValue, CancellationToken cancellationToken = default)
    {
        if (Locked)
            throw new UnauthorizedAccessException("Kein Schlüssel für Originalwerte.");
        RetrieveCalls++;
        return Task.FromResult(Entries.TryGetValue(tokenValue, out var e) ? e : ((Token, string)?)null);
    }

    public Task DeleteTokenAsync(string tokenValue, CancellationToken cancellationToken = default)
    {
        Entries.Remove(tokenValue);
        return Task.CompletedTask;
    }

    public Task<bool> VerifyIntegrityAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    /// <summary>Wie ein Vault ohne Schlüssel für Originalwerte (Admin/Viewer).</summary>
    public bool Locked { get; set; }

    public Task<string?> FindDocumentCodeAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        if (Locked)
            throw new UnauthorizedAccessException("Kein Schlüssel für Originalwerte.");
        return Task.FromResult(Codes.Where(c => c.Value == documentId).Select(c => c.Key).FirstOrDefault());
    }

    public Dictionary<string, Guid> Codes { get; } = new(StringComparer.Ordinal);

    /// <summary>Codes, die als vergeben gemeldet werden, obwohl sie nicht in <see cref="Codes"/> stehen.</summary>
    public HashSet<string> TakenCodes { get; } = new(StringComparer.Ordinal);

    public Task<bool> IsDocumentCodeTakenAsync(string code, CancellationToken cancellationToken = default)
    {
        if (Locked)
            throw new UnauthorizedAccessException("Kein Schlüssel für Originalwerte.");
        return Task.FromResult(TakenCodes.Contains(code) || Codes.ContainsKey(code));
    }

    public Task<Guid?> FindDocumentByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        if (Locked)
            throw new UnauthorizedAccessException("Kein Schlüssel für Originalwerte.");
        return Task.FromResult(Codes.TryGetValue(code, out var id) ? id : (Guid?)null);
    }

    public Task DeleteDocumentAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        foreach (var key in Entries.Where(e => e.Value.Token.DocumentId == documentId).Select(e => e.Key).ToList())
            Entries.Remove(key);
        foreach (var code in Codes.Where(c => c.Value == documentId).Select(c => c.Key).ToList())
            Codes.Remove(code);
        return Task.CompletedTask;
    }

    public Task<long> GetTokenCountAsync(CancellationToken cancellationToken = default) => Task.FromResult((long)Entries.Count);
}
