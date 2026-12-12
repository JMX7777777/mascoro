using System.Security.Cryptography;
using Mascoro.Core.Exceptions;

namespace Mascoro.Security.Vault;

/// <summary>
/// AES-256-GCM für einzelne Vault-Einträge über die Krypto des Betriebssystems
/// (<see cref="AesGcm"/>: Windows CNG, Linux OpenSSL, macOS Apple-Krypto).
/// Bewusst nicht libsodium: dessen AES-GCM ist je nach Build/Gerät nicht verfügbar (z. B. Linux-ARM64),
/// Mascoro muss aber auf allen Systemen laufen (Entscheidung JMX, 2026-12-04, Phase 4).
/// Ausgabeformat: Nonce (12 Byte, zufällig pro Aufruf) || Chiffrat || Auth-Tag (16 Byte).
/// Die zugeordneten Daten (AAD) binden den Eintrag an seinen Kontext (Token, Dokument, Typ):
/// vertauschte oder umetikettierte Zeilen lassen sich nicht entschlüsseln.
/// </summary>
public static class VaultEncryption
{
    public const int NonceLength = 12;
    public const int TagLength = 16;

    public static byte[] Encrypt(byte[] plaintext, byte[] key, byte[] associatedData)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        ArgumentNullException.ThrowIfNull(associatedData);
        ValidateKey(key);
        EnsureAvailable();

        var result = new byte[NonceLength + plaintext.Length + TagLength];
        var nonce = result.AsSpan(0, NonceLength);
        var ciphertext = result.AsSpan(NonceLength, plaintext.Length);
        var tag = result.AsSpan(NonceLength + plaintext.Length, TagLength);

        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(key, TagLength);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, associatedData);
        return result;
    }

    public static byte[] Decrypt(byte[] sealedData, byte[] key, byte[] associatedData)
    {
        ArgumentNullException.ThrowIfNull(sealedData);
        ArgumentNullException.ThrowIfNull(associatedData);
        ValidateKey(key);
        EnsureAvailable();

        if (sealedData.Length < NonceLength + TagLength)
            throw new VaultException("Vault-Eintrag ist beschädigt (zu kurz).");

        var cipherLength = sealedData.Length - NonceLength - TagLength;
        var nonce = sealedData.AsSpan(0, NonceLength);
        var ciphertext = sealedData.AsSpan(NonceLength, cipherLength);
        var tag = sealedData.AsSpan(NonceLength + cipherLength, TagLength);
        var plaintext = new byte[cipherLength];

        try
        {
            using var aes = new AesGcm(key, TagLength);
            aes.Decrypt(nonce, ciphertext, tag, plaintext, associatedData);
            return plaintext;
        }
        catch (CryptographicException)
        {
            // Bewusst ohne InnerException-Details: nur die Tatsache, dass die Prüfung fehlschlug.
            CryptographicOperations.ZeroMemory(plaintext);
            throw new VaultException("Vault-Eintrag konnte nicht authentifiziert werden (manipuliert oder falscher Schlüssel).");
        }
    }

    private static void ValidateKey(byte[] key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length != VaultKeyDerivation.KeyLength)
            throw new ArgumentException($"Schlüssel muss {VaultKeyDerivation.KeyLength} Byte lang sein.", nameof(key));
    }

    private static void EnsureAvailable()
    {
        // Fail-Closed: ohne AES-GCM keine Verschlüsselung — niemals unverschlüsselt weitermachen.
        if (!AesGcm.IsSupported)
            throw new VaultException("AES-256-GCM wird auf diesem System nicht unterstützt.");
    }
}
