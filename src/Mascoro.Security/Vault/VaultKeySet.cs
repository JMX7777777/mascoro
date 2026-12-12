using System.Security.Cryptography;
using Mascoro.Core.Domain;

namespace Mascoro.Security.Vault;

/// <summary>Was ein Schlüssel ermöglicht. Jede Rolle erhält nur die Schlüssel, die sie braucht (Phase 11).</summary>
public enum VaultCapability
{
    /// <summary>Originalwerte ver- und entschlüsseln (HKDF "vault-enc").</summary>
    Originals = 1,

    /// <summary>Früher: Platzhalter signieren (HKDF "token-mac"). Seit Phase 15b ungenutzt, bleibt im Schlüsselsatz (kein Umbau der Konten).</summary>
    TokenSigning = 2,

    /// <summary>Audit-Einträge signieren und die Kette prüfen (HKDF "audit-mac").</summary>
    AuditSigning = 3,

    /// <summary>Benutzer und Details im Audit-Log ver- und entschlüsseln (HKDF "audit-enc").</summary>
    AuditEncryption = 4,

    /// <summary>Verlauf der freigegebenen, anonymisierten Texte (HKDF "history-enc").</summary>
    History = 5,

    /// <summary>
    /// Nachweis „ist Admin“ (HKDF "account-admin"). Ohne ihn kann niemand ein gültiges Admin-Konto bauen — auch kein
    /// Viewer, der dieselben Audit- und Verlaufsschlüssel besitzt und die Datei bearbeiten kann.
    /// </summary>
    AccountAdministration = 6,

    /// <summary>Phase 15e: Paket-Einstellungen und eigene Begriffe signieren und prüfen (HKDF "config-mac") — Admin und Operator.</summary>
    ConfigSigning = 7,
}

/// <summary>
/// Die Unterschlüssel, die eine Sitzung besitzt. Fehlt einer, scheitert die Operation mit
/// <see cref="UnauthorizedAccessException"/> — die Rollentrennung hängt damit nicht nur an Programmprüfungen.
/// </summary>
internal sealed class VaultKeySet : IDisposable
{
    private static readonly Dictionary<VaultCapability, string> Purposes = new()
    {
        [VaultCapability.Originals] = "vault-enc",
        [VaultCapability.TokenSigning] = "token-mac",
        [VaultCapability.AuditSigning] = "audit-mac",
        [VaultCapability.AuditEncryption] = "audit-enc",
        [VaultCapability.History] = "history-enc",
        [VaultCapability.AccountAdministration] = "account-admin",
        [VaultCapability.ConfigSigning] = "config-mac",
    };

    private readonly Dictionary<VaultCapability, byte[]> _keys;
    private bool _disposed;

    private VaultKeySet(Dictionary<VaultCapability, byte[]> keys) => _keys = keys;

    /// <summary>
    /// Schlüssel, die eine Rolle bekommt. Nur der Operator sieht Originalwerte und setzt Platzhalter;
    /// nur der Admin besitzt den Kontenschlüssel.
    /// </summary>
    public static IReadOnlySet<VaultCapability> CapabilitiesOf(UserRole role) => role switch
    {
        UserRole.Operator => new HashSet<VaultCapability>
        {
            VaultCapability.Originals, VaultCapability.TokenSigning,
            VaultCapability.AuditSigning, VaultCapability.AuditEncryption, VaultCapability.History, VaultCapability.ConfigSigning,
        },
        UserRole.Admin => new HashSet<VaultCapability>
            { VaultCapability.AuditSigning, VaultCapability.AuditEncryption, VaultCapability.History, VaultCapability.AccountAdministration, VaultCapability.ConfigSigning },
        UserRole.Viewer => new HashSet<VaultCapability>
            { VaultCapability.AuditSigning, VaultCapability.AuditEncryption, VaultCapability.History },
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unbekannte Rolle."),
    };

    /// <summary>Alle Unterschlüssel aus einem Master Key (der Master Key selbst wird nicht behalten).</summary>
    public static VaultKeySet FromMasterKey(byte[] masterKey) =>
        new(Purposes.ToDictionary(p => p.Key, p => VaultKeyDerivation.DeriveSubKey(masterKey, p.Value)));

    public IReadOnlySet<VaultCapability> Capabilities
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _keys.Keys.ToHashSet();
        }
    }

    public byte[] Get(VaultCapability capability)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _keys.TryGetValue(capability, out var key)
            ? key
            : throw new UnauthorizedAccessException($"Diese Rolle besitzt keinen Schlüssel für: {Describe(capability)}.");
    }

    /// <summary>Kopie mit genau den Schlüsseln der Rolle; fehlt einer davon hier, wird abgelehnt.</summary>
    public VaultKeySet ForRole(UserRole role) =>
        new(CapabilitiesOf(role).ToDictionary(c => c, c => Get(c).ToArray()));

    /// <summary>Vereinigung zweier Sitzungen (Admin + Operator als Zeuge beim Anlegen eines Operators).</summary>
    public VaultKeySet Union(VaultKeySet other)
    {
        var keys = _keys.ToDictionary(k => k.Key, k => k.Value.ToArray());
        foreach (var capability in other.Capabilities)
            keys.TryAdd(capability, other.Get(capability).ToArray());
        return new VaultKeySet(keys);
    }

    public VaultKeySet Copy() => new(_keys.ToDictionary(k => k.Key, k => k.Value.ToArray()));

    /// <summary>Kodierung: je Schlüssel 1 Byte Kennung + 32 Byte Schlüssel.</summary>
    public byte[] Serialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var result = new byte[_keys.Count * (1 + VaultKeyDerivation.KeyLength)];
        var offset = 0;
        foreach (var (capability, key) in _keys.OrderBy(k => k.Key))
        {
            result[offset++] = (byte)capability;
            key.CopyTo(result, offset);
            offset += key.Length;
        }
        return result;
    }

    public static VaultKeySet Deserialize(byte[] data)
    {
        const int entry = 1 + VaultKeyDerivation.KeyLength;
        if (data.Length == 0 || data.Length % entry != 0)
            throw new Core.Exceptions.VaultException("Schlüsselpaket ist beschädigt.");
        var keys = new Dictionary<VaultCapability, byte[]>();
        for (var offset = 0; offset < data.Length; offset += entry)
        {
            var capability = (VaultCapability)data[offset];
            if (!Enum.IsDefined(capability) || !keys.TryAdd(capability, data.AsSpan(offset + 1, VaultKeyDerivation.KeyLength).ToArray()))
                throw new Core.Exceptions.VaultException("Schlüsselpaket ist beschädigt.");
        }
        return new VaultKeySet(keys);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        foreach (var key in _keys.Values)
            CryptographicOperations.ZeroMemory(key);
        _disposed = true;
    }

    private static string Describe(VaultCapability capability) => capability switch
    {
        VaultCapability.Originals => "Originalwerte",
        VaultCapability.TokenSigning => "Platzhalter-Signatur (seit Phase 15b ungenutzt)",
        VaultCapability.AuditSigning or VaultCapability.AuditEncryption => "Audit-Log",
        VaultCapability.History => "Verlauf",
        VaultCapability.AccountAdministration => "Kontenverwaltung",
        _ => capability.ToString(),
    };
}
