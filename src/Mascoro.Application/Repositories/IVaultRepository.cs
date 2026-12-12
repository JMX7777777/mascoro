using Mascoro.Core.Domain;

namespace Mascoro.Application.Repositories;

/// <summary>
/// Verschlüsseltes Token-Vault-Repository (SQLite + AES-256-GCM, .NET AesGcm).
/// Platzhalter (<c>[Person 1 · K7Q2]</c>) sind dokumentgebunden: jeder Eintrag ist mit Platzhalter, Dokument und Typ als
/// Zusatzdaten verschlüsselt (vertauschte Einträge fallen auf), jeder Code gehört zu genau einem Dokument (seit Phase 15b).
/// Löschen erfordert explizite RBAC-Autorisierung (Admin only).
/// </summary>
public interface IVaultRepository
{
    /// <summary>Speichert einen Token verschlüsselt im Vault.</summary>
    Task StoreTokenAsync(Token token, string originalValue, CancellationToken cancellationToken = default);

    /// <summary>Speichert mehrere Tokens in einem Schritt — alles oder nichts (keine halben Vorgänge im Vault).</summary>
    Task StoreTokensAsync(IReadOnlyList<(Token Token, string OriginalValue)> entries, CancellationToken cancellationToken = default);

    /// <summary>Lädt und entschlüsselt einen Token aus dem Vault. Gibt null zurück wenn nicht gefunden.</summary>
    Task<(Token Token, string OriginalValue)?> RetrieveTokenAsync(
        string tokenValue,
        CancellationToken cancellationToken = default);

    /// <summary>Löscht einen Token (z.B. DSGVO Art. 17 Anfrage). Erfordert Admin-Rolle.</summary>
    Task DeleteTokenAsync(string tokenValue, CancellationToken cancellationToken = default);

    /// <summary>Prüft Vault-Integrität (HMAC aller Einträge). Für KRITIS-Wartungsroutine.</summary>
    Task<bool> VerifyIntegrityAsync(CancellationToken cancellationToken = default);

    /// <summary>Phase 15b: Code der Platzhalter eines Dokuments oder <c>null</c> — für Platzhalter, denen die KI den Code genommen hat.</summary>
    Task<string?> FindDocumentCodeAsync(Guid documentId, CancellationToken cancellationToken = default);

    /// <summary>Anzahl der gespeicherten Tokens (für Monitoring).</summary>
    /// <summary>Phase 15b: Ist der Platzhalter-Code schon an ein Dokument vergeben? Braucht den Schlüssel für Originalwerte.</summary>
    Task<bool> IsDocumentCodeTakenAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Phase 15b: Zu welchem Dokument gehört der Code? <c>null</c>, wenn unbekannt. Braucht den Schlüssel für Originalwerte.</summary>
    Task<Guid?> FindDocumentByCodeAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Phase 15b: Alle Zuordnungen und den Code eines Dokuments löschen (eine Transaktion), z. B. nach einer Sperre.</summary>
    Task DeleteDocumentAsync(Guid documentId, CancellationToken cancellationToken = default);

    Task<long> GetTokenCountAsync(CancellationToken cancellationToken = default);
}
