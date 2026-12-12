using System.Text;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Vault;
using FluentAssertions;

namespace Mascoro.Security.Tests.Vault;

/// <summary>
/// RED: AES-256-GCM (.NET/Betriebssystem-Krypto, plattformunabhängig) für einzelne Vault-Einträge.
/// Format: Nonce (12 Byte) || Chiffrat || Auth-Tag (16 Byte).
/// Jede Manipulation (Chiffrat, Schlüssel, zugeordnete Daten) muss als <see cref="VaultException"/> auffliegen.
/// </summary>
public class VaultEncryptionTests
{
    private static readonly byte[] Key = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
    private static readonly byte[] Aad = Encoding.UTF8.GetBytes("PV::token-1|doc-1|Email");
    private static readonly byte[] Secret = Encoding.UTF8.GetBytes("max.mustermann@stadtwerke.de");

    [Fact]
    public void Decrypt_matches_the_official_AES_256_GCM_test_vector()
    {
        // GCM-Spezifikation (McGrew/Viega), Testfall 14: Schlüssel, Nonce und Klartext jeweils nur Nullen.
        // Belegt: echtes Standard-AES-256-GCM, unabhängig von Bibliothek und Betriebssystem.
        var ciphertext = Convert.FromHexString("cea7403d4d606b6e074ec5d3baf39d18");
        var tag = Convert.FromHexString("d0d1c8a799996bf0265b98b5d48ab919");
        var sealedData = new byte[12].Concat(ciphertext).Concat(tag).ToArray();

        VaultEncryption.Decrypt(sealedData, new byte[32], Array.Empty<byte>()).Should().Equal(new byte[16]);
    }

    [Fact]
    public void Encrypt_then_Decrypt_returns_original_plaintext()
    {
        var sealedData = VaultEncryption.Encrypt(Secret, Key, Aad);

        VaultEncryption.Decrypt(sealedData, Key, Aad).Should().Equal(Secret);
    }

    [Fact]
    public void Encrypt_output_is_nonce_plus_ciphertext_plus_tag_and_hides_plaintext()
    {
        var sealedData = VaultEncryption.Encrypt(Secret, Key, Aad);

        sealedData.Should().HaveCount(12 + Secret.Length + 16);
        Encoding.UTF8.GetString(sealedData).Should().NotContain("mustermann");
    }

    [Fact]
    public void Encrypt_uses_fresh_nonce_each_time()
    {
        var a = VaultEncryption.Encrypt(Secret, Key, Aad);
        var b = VaultEncryption.Encrypt(Secret, Key, Aad);

        a.Take(12).Should().NotEqual(b.Take(12));
        a.Should().NotEqual(b);
    }

    [Fact]
    public void Decrypt_detects_tampered_ciphertext()
    {
        var sealedData = VaultEncryption.Encrypt(Secret, Key, Aad);
        sealedData[15] ^= 0x01;

        var act = () => VaultEncryption.Decrypt(sealedData, Key, Aad);

        act.Should().Throw<VaultException>();
    }

    [Fact]
    public void Decrypt_detects_tampered_nonce()
    {
        var sealedData = VaultEncryption.Encrypt(Secret, Key, Aad);
        sealedData[0] ^= 0x01;

        var act = () => VaultEncryption.Decrypt(sealedData, Key, Aad);

        act.Should().Throw<VaultException>();
    }

    [Fact]
    public void Decrypt_fails_with_wrong_key()
    {
        var sealedData = VaultEncryption.Encrypt(Secret, Key, Aad);
        var otherKey = Enumerable.Repeat((byte)7, 32).ToArray();

        var act = () => VaultEncryption.Decrypt(sealedData, otherKey, Aad);

        act.Should().Throw<VaultException>();
    }

    [Fact]
    public void Decrypt_fails_when_associated_data_differs()
    {
        var sealedData = VaultEncryption.Encrypt(Secret, Key, Aad);
        var otherAad = Encoding.UTF8.GetBytes("PV::token-2|doc-1|Email");

        var act = () => VaultEncryption.Decrypt(sealedData, Key, otherAad);

        act.Should().Throw<VaultException>();
    }

    [Fact]
    public void Decrypt_rejects_input_shorter_than_nonce_plus_tag()
    {
        var act = () => VaultEncryption.Decrypt(new byte[27], Key, Aad);

        act.Should().Throw<VaultException>();
    }

    [Fact]
    public void VaultException_does_not_leak_plaintext()
    {
        var sealedData = VaultEncryption.Encrypt(Secret, Key, Aad);
        sealedData[20] ^= 0xFF;

        var act = () => VaultEncryption.Decrypt(sealedData, Key, Aad);

        act.Should().Throw<VaultException>().Which.ToString().Should().NotContain("mustermann");
    }

    [Theory]
    [InlineData(16)]
    [InlineData(31)]
    [InlineData(33)]
    public void Encrypt_rejects_key_that_is_not_256_bit(int keyLength)
    {
        var act = () => VaultEncryption.Encrypt(Secret, new byte[keyLength], Aad);

        act.Should().Throw<ArgumentException>();
    }
}
