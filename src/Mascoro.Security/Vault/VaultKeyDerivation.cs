using System.Security.Cryptography;
using System.Text;
using Sodium;

namespace Mascoro.Security.Vault;

/// <summary>
/// Kostenparameter für Argon2id (libsodium <c>crypto_pwhash</c>, Parallelität fest p=1).
/// </summary>
/// Untergrenzen werden auch bei <c>with</c>-Ausdrücken erzwungen (Prüfung in den init-Accessoren).
/// </summary>
public sealed record Argon2idParameters
{
    /// <summary>Untergrenze Durchläufe (libsodium/Sodium.Core verlangt ≥ 3).</summary>
    public const long MinimumIterations = 3;

    /// <summary>Untergrenze Speicher: OWASP-Minimum für Argon2id (19 MiB).</summary>
    public const int MinimumMemoryBytes = 19 * 1024 * 1024;

    /// <summary>
    /// Obergrenze Durchläufe (Phase 14): Die Werte stehen in der Vault-Datei. Ohne Grenze könnte, wer die Datei verändert, die
    /// Anmeldung lahmlegen (endlos rechnen). 256 ≈ 8× Standard.
    /// </summary>
    public const long MaximumIterations = 256;

    /// <summary>Obergrenze Speicher (Phase 14): 1 GiB — mehr verweigert das System, und libsodium bricht mit „Speicher voll“ ab.</summary>
    public const int MaximumMemoryBytes = 1024 * 1024 * 1024;

    private readonly long _iterations;
    private readonly int _memoryBytes;

    /// <param name="Iterations">Anzahl Durchläufe (t / opslimit), mindestens <see cref="MinimumIterations"/>.</param>
    /// <param name="MemoryBytes">Speicherbedarf in Byte (m / memlimit), mindestens <see cref="MinimumMemoryBytes"/>.</param>
    public Argon2idParameters(long Iterations, int MemoryBytes)
    {
        this.Iterations = Iterations;
        this.MemoryBytes = MemoryBytes;
    }

    /// <summary>Anzahl Durchläufe (t / opslimit).</summary>
    public long Iterations
    {
        get => _iterations;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinimumIterations, nameof(Iterations));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaximumIterations, nameof(Iterations));
            _iterations = value;
        }
    }

    /// <summary>Speicherbedarf in Byte (m / memlimit).</summary>
    public int MemoryBytes
    {
        get => _memoryBytes;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinimumMemoryBytes, nameof(MemoryBytes));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaximumMemoryBytes, nameof(MemoryBytes));
            _memoryBytes = value;
        }
    }

    /// <summary>
    /// Produktionswerte: m = 64 MiB, t = 32, p = 1 (libsodium).
    /// Auf dem Referenz-Laptop (ARM64) ≈ 1 Sekunde pro Ableitung — siehe docs/security-concept.md §3.1.
    /// </summary>
    public static Argon2idParameters Default { get; } = new(Iterations: 32, MemoryBytes: 64 * 1024 * 1024);
}

/// <summary>
/// Schlüsselhierarchie des Vaults (security-concept.md §3.4):
/// Argon2id(Passwort, Salt) → Wrapping-Schlüssel (schützt den zufälligen Master Key, siehe <see cref="VaultKeyManager"/>);
/// HKDF-SHA256(Master Key, Zweck) → Unterschlüssel ("vault-enc", "token-mac", …).
/// </summary>
public static class VaultKeyDerivation
{
    /// <summary>Salt-Länge in Byte (libsodium <c>crypto_pwhash_SALTBYTES</c>).</summary>
    public const int SaltLength = 16;

    /// <summary>Länge aller Schlüssel in Byte (256 Bit).</summary>
    public const int KeyLength = 32;

    /// <summary>Erzeugt ein kryptographisch zufälliges Salt.</summary>
    public static byte[] GenerateSalt() => RandomNumberGenerator.GetBytes(SaltLength);

    /// <summary>Leitet einen 256-Bit-Schlüssel aus Passwort und Salt per Argon2id ab (Wrapping-Schlüssel).</summary>
    public static byte[] DerivePasswordKey(string password, byte[] salt, Argon2idParameters parameters)
    {
        if (string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Passwort darf nicht leer sein.", nameof(password));
        ArgumentNullException.ThrowIfNull(salt);
        if (salt.Length != SaltLength)
            throw new ArgumentException($"Salt muss {SaltLength} Byte lang sein.", nameof(salt));
        ArgumentNullException.ThrowIfNull(parameters);

        var passwordBytes = Encoding.UTF8.GetBytes(password);
        try
        {
            return PasswordHash.ArgonHashBinary(
                passwordBytes, salt, parameters.Iterations, parameters.MemoryBytes, KeyLength,
                PasswordHash.ArgonAlgorithm.Argon_2ID13);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }

    /// <summary>Leitet einen zweckgebundenen Unterschlüssel per HKDF-SHA256 ab (z.B. "vault-enc").</summary>
    public static byte[] DeriveSubKey(byte[] masterKey, string purpose)
    {
        ArgumentNullException.ThrowIfNull(masterKey);
        if (masterKey.Length != KeyLength)
            throw new ArgumentException($"Master Key muss {KeyLength} Byte lang sein.", nameof(masterKey));
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);

        return HKDF.DeriveKey(HashAlgorithmName.SHA256, masterKey, KeyLength, salt: null, info: Encoding.UTF8.GetBytes(purpose));
    }
}
