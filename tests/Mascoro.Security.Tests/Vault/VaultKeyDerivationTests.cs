using System.Security.Cryptography;
using System.Text;
using Mascoro.Security.Vault;
using FluentAssertions;

namespace Mascoro.Security.Tests.Vault;

/// <summary>
/// RED: Argon2id-Schlüsselableitung (Passwort → Master Key) und HKDF-Unterschlüssel (Ebene 1a ff.).
/// Tests nutzen bewusst minimale Argon2id-Kosten, damit die Suite schnell bleibt;
/// die Produktionswerte stehen in <see cref="Argon2idParameters.Default"/>.
/// </summary>
public class VaultKeyDerivationTests
{
    private static readonly Argon2idParameters Cheap = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);

    private static byte[] FixedSalt(byte fill) => Enumerable.Repeat(fill, VaultKeyDerivation.SaltLength).ToArray();

    [Fact]
    public void GenerateSalt_returns_16_random_bytes()
    {
        var a = VaultKeyDerivation.GenerateSalt();
        var b = VaultKeyDerivation.GenerateSalt();

        a.Should().HaveCount(16);
        b.Should().HaveCount(16);
        a.Should().NotEqual(b);
    }

    [Fact]
    public void DerivePasswordKey_is_deterministic_and_256_bit()
    {
        var k1 = VaultKeyDerivation.DerivePasswordKey("korrekt pferd batterie", FixedSalt(1), Cheap);
        var k2 = VaultKeyDerivation.DerivePasswordKey("korrekt pferd batterie", FixedSalt(1), Cheap);

        k1.Should().HaveCount(32);
        k1.Should().Equal(k2);
    }

    [Fact]
    public void DerivePasswordKey_changes_with_password()
    {
        var k1 = VaultKeyDerivation.DerivePasswordKey("passwort-A", FixedSalt(1), Cheap);
        var k2 = VaultKeyDerivation.DerivePasswordKey("passwort-B", FixedSalt(1), Cheap);

        k1.Should().NotEqual(k2);
    }

    [Fact]
    public void DerivePasswordKey_changes_with_salt()
    {
        var k1 = VaultKeyDerivation.DerivePasswordKey("passwort", FixedSalt(1), Cheap);
        var k2 = VaultKeyDerivation.DerivePasswordKey("passwort", FixedSalt(2), Cheap);

        k1.Should().NotEqual(k2);
    }

    [Fact]
    public void DerivePasswordKey_changes_with_cost_parameters()
    {
        var k1 = VaultKeyDerivation.DerivePasswordKey("passwort", FixedSalt(1), Cheap);
        var k2 = VaultKeyDerivation.DerivePasswordKey("passwort", FixedSalt(1), Cheap with { Iterations = 4 });

        k1.Should().NotEqual(k2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void DerivePasswordKey_rejects_empty_password(string password)
    {
        var act = () => VaultKeyDerivation.DerivePasswordKey(password, FixedSalt(1), Cheap);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(32)]
    public void DerivePasswordKey_rejects_salt_with_wrong_length(int length)
    {
        var act = () => VaultKeyDerivation.DerivePasswordKey("passwort", new byte[length], Cheap);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(2, 19 * 1024 * 1024)]   // zu wenige Durchläufe
    [InlineData(3, 19 * 1024 * 1024 - 1)] // knapp zu wenig Speicher
    [InlineData(3, 8 * 1024)]            // Spielzeug-Kosten
    public void Argon2id_parameters_below_OWASP_minimum_are_rejected(long iterations, int memoryBytes)
    {
        var act = () => new Argon2idParameters(iterations, memoryBytes);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Argon2id_minimum_cannot_be_bypassed_with_a_with_expression()
    {
        var valid = new Argon2idParameters(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);

        var act = () => valid with { Iterations = 1 };

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(257, 64 * 1024 * 1024)]              // Phase 14: mehr als 256 Durchläufe → Anmeldung ließe sich lahmlegen
    [InlineData(32, 1024 * 1024 * 1024 + 1)]         // mehr als 1 GiB Speicher → Absturz mangels Speicher
    [InlineData(long.MaxValue, 64 * 1024 * 1024)]
    public void Argon2id_parameters_above_the_maximum_are_rejected(long iterations, int memoryBytes)
    {
        var act = () => new Argon2idParameters(iterations, memoryBytes);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Argon2id_parameters_at_the_maximum_are_accepted()
    {
        var act = () => new Argon2idParameters(Iterations: 256, MemoryBytes: 1024 * 1024 * 1024);

        act.Should().NotThrow();
        Argon2idParameters.Default.Iterations.Should().BeLessThanOrEqualTo(Argon2idParameters.MaximumIterations);
    }

    [Fact]
    public void Argon2id_parameters_at_the_minimum_are_accepted()
    {
        var act = () => new Argon2idParameters(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);

        act.Should().NotThrow();
    }

    [Fact]
    public void DeriveSubKey_is_HKDF_SHA256_with_purpose_as_info()
    {
        var master = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();

        var sub = VaultKeyDerivation.DeriveSubKey(master, "vault-enc");

        // Gegenprobe mit der unabhängigen BCL-Implementierung von RFC 5869
        var expected = HKDF.DeriveKey(HashAlgorithmName.SHA256, master, 32, salt: null, info: Encoding.UTF8.GetBytes("vault-enc"));
        sub.Should().Equal(expected);
    }

    [Fact]
    public void DeriveSubKey_gives_independent_keys_per_purpose()
    {
        var master = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();

        var enc = VaultKeyDerivation.DeriveSubKey(master, "vault-enc");
        var mac = VaultKeyDerivation.DeriveSubKey(master, "token-mac");

        enc.Should().NotEqual(mac);
        enc.Should().NotEqual(master);
    }

    [Fact]
    public void DeriveSubKey_rejects_master_key_with_wrong_length()
    {
        var act = () => VaultKeyDerivation.DeriveSubKey(new byte[16], "vault-enc");

        act.Should().Throw<ArgumentException>();
    }
}
