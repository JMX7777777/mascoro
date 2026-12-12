using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Mascoro.Core.Exceptions;
using Microsoft.Data.Sqlite;

namespace Mascoro.Security.Vault;

/// <summary>
/// Notfallschlüssel (Phase 13). Ein zufälliger 256-Bit-Schlüssel R verschlüsselt die Operator-Schlüssel (Tabelle <c>recovery_key</c>).
/// R selbst wird nie gespeichert, sondern in zwei Teile zerlegt: Teil 1 = Zufall A, Teil 2 = R XOR A. Jeder Teil allein ist
/// reiner Zufall und verrät nichts über R; erst beide zusammen ergeben R (Vier-Augen). Jeder Teil trägt 2 Byte Prüfsumme gegen
/// Tippfehler und wird in Base32 (A–Z, 2–7: keine verwechselbaren 0/O, 1/I) in Gruppen à 5 Zeichen geschrieben.
/// </summary>
internal static class RecoveryKey
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int KeyLength = 32;
    private const int ChecksumLength = 2;
    private const int PartChars = 55;   // (32 + 2) Byte = 272 Bit → 55 Zeichen à 5 Bit

    /// <summary>Neuer Schlüssel: (R, Teil 1, Teil 2). Der Aufrufer überschreibt R nach Gebrauch.</summary>
    public static (byte[] Key, string Part1, string Part2) Create()
    {
        var key = RandomNumberGenerator.GetBytes(KeyLength);
        var a = RandomNumberGenerator.GetBytes(KeyLength);
        var b = Xor(key, a);
        try
        {
            return (key, Format(a), Format(b));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(a);
            CryptographicOperations.ZeroMemory(b);
        }
    }

    /// <summary>Setzt R aus beiden Teilen zusammen.</summary>
    /// <exception cref="ArgumentException">Ein Teil ist unlesbar oder falsch abgetippt (Prüfsumme).</exception>
    public static byte[] Combine(string part1, string part2)
    {
        var a = Parse(part1, "Teil 1");
        var b = Parse(part2, "Teil 2");
        try
        {
            return Xor(a, b);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(a);
            CryptographicOperations.ZeroMemory(b);
        }
    }

    public static void EnsureTable(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS recovery_key (
                id      INTEGER PRIMARY KEY CHECK (id = 1),
                created INTEGER NOT NULL,
                wrapped BLOB    NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }

    public static void Store(SqliteConnection connection, byte[] key, byte[] operatorKeys, DateTimeOffset created)
    {
        EnsureTable(connection);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO recovery_key (id, created, wrapped) VALUES (1, $created, $wrapped)
            ON CONFLICT(id) DO UPDATE SET created = excluded.created, wrapped = excluded.wrapped;
            """;
        command.Parameters.AddWithValue("$created", created.UtcTicks);
        command.Parameters.AddWithValue("$wrapped", VaultEncryption.Encrypt(operatorKeys, key, Aad(created.UtcTicks)));
        command.ExecuteNonQuery();
    }

    public static DateTimeOffset? Created(SqliteConnection connection)
    {
        EnsureTable(connection);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT created FROM recovery_key WHERE id = 1;";
        return command.ExecuteScalar() is long ticks ? new DateTimeOffset(ticks, TimeSpan.Zero) : null;
    }

    /// <summary>Entschlüsselt die Operator-Schlüssel. <see cref="VaultException"/>, wenn es keinen Schlüssel gibt oder er nicht passt.</summary>
    public static byte[] Open(SqliteConnection connection, byte[] key)
    {
        EnsureTable(connection);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT created, wrapped FROM recovery_key WHERE id = 1;";
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new VaultException("Es wurde noch kein Notfallschlüssel erstellt.");
        try
        {
            return VaultEncryption.Decrypt((byte[])reader[1], key, Aad(reader.GetInt64(0)));
        }
        catch (VaultException)
        {
            throw new VaultException("Der Notfallschlüssel passt nicht (alte oder fremde Teile, oder die Datei wurde verändert).");
        }
    }

    // ── Teile ────────────────────────────────────────────────────────────────────────────────────────────

    private static string Format(byte[] part)
    {
        var data = new byte[KeyLength + ChecksumLength];
        part.CopyTo(data, 0);
        Checksum(part).CopyTo(data, KeyLength);
        var text = new StringBuilder(PartChars + 10);
        int buffer = 0, bits = 0, written = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }
        if (bits > 0)
            Append(Alphabet[(buffer << (5 - bits)) & 31]);
        CryptographicOperations.ZeroMemory(data);
        return text.ToString();

        void Append(char c)
        {
            if (written > 0 && written % 5 == 0)
                text.Append('-');
            text.Append(c);
            written++;
        }
    }

    private static byte[] Parse(string text, string name)
    {
        ArgumentNullException.ThrowIfNull(text);
        var chars = text.Where(c => !char.IsWhiteSpace(c) && c != '-').Select(char.ToUpperInvariant).ToArray();
        if (chars.Length != PartChars || chars.Any(c => !Alphabet.Contains(c, StringComparison.Ordinal)))
            throw new ArgumentException($"{name} ist unvollständig oder enthält falsche Zeichen ({PartChars} Zeichen A–Z und 2–7).", name);

        var data = new byte[KeyLength + ChecksumLength];
        int buffer = 0, bits = 0, index = 0;
        foreach (var c in chars)
        {
            buffer = (buffer << 5) | Alphabet.IndexOf(c, StringComparison.Ordinal);
            bits += 5;
            if (bits >= 8)
            {
                if (index < data.Length)
                    data[index++] = (byte)(buffer >> (bits - 8));
                bits -= 8;
            }
        }
        var part = data[..KeyLength];
        var ok = (buffer & ((1 << bits) - 1)) == 0 && CryptographicOperations.FixedTimeEquals(Checksum(part), data.AsSpan(KeyLength));
        CryptographicOperations.ZeroMemory(data);
        if (!ok)
        {
            CryptographicOperations.ZeroMemory(part);
            throw new ArgumentException($"{name} ist falsch abgetippt (Prüfsumme stimmt nicht). Bitte Zeichen für Zeichen vergleichen.", name);
        }
        return part;
    }

    private static byte[] Checksum(byte[] part) =>
        SHA256.HashData([.. "mascoro-recovery-part-v1"u8, .. part])[..ChecksumLength];

    private static byte[] Xor(byte[] x, byte[] y)
    {
        var result = new byte[KeyLength];
        for (var i = 0; i < KeyLength; i++)
            result[i] = (byte)(x[i] ^ y[i]);
        return result;
    }

    private static byte[] Aad(long createdTicks) =>
        Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"mascoro-recovery-v1|{createdTicks}"));
}
