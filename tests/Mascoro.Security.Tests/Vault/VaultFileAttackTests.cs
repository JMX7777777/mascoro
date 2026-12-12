using System.Diagnostics;
using Mascoro.Application.Common;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit.Abstractions;

namespace Mascoro.Security.Tests.Vault;

/// <summary>
/// Phase 14 — Vault-Angriffe mit Dateizugriff (Masterplan „Vault Angriffe“, threat-model T-01/D-01/D-02): Wer die Datei verändert
/// oder wem die Platte Bits kippt, bekommt nie mehr als „Anmeldung klappt“ oder eine saubere <see cref="VaultException"/> —
/// keinen Absturz, keinen Hänger, keine geschwächte Passwort-Ableitung.
/// </summary>
public sealed class VaultFileAttackTests : IDisposable
{
    private static readonly Argon2idParameters FastKdf = new(Iterations: 3, MemoryBytes: 19 * 1024 * 1024);
    private static readonly NewAccount Admin = new("admin.krause", "Admin#Passwort26");
    private static readonly NewAccount Operator = new("op.yilmaz", "Operator#Passwort26");

    private readonly ITestOutputHelper _output;
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-vault-attack-tests", Guid.NewGuid().ToString("N"));
    private readonly string _path;

    public VaultFileAttackTests(ITestOutputHelper output)
    {
        _output = output;
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "vault.db");
        VaultAccounts.SetUp(_path, Admin, Operator, FastKdf);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private void Sql(string sql)
    {
        SqliteConnection.ClearAllPools();
        using var connection = new SqliteConnection($"Data Source={_path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    [Theory]
    [InlineData("iterations = 1")]                      // schneller raten: unter der OWASP-Untergrenze
    [InlineData("memory_bytes = 1024")]
    [InlineData("iterations = 9223372036854775807")]    // Anmeldung lahmlegen: endlos rechnen
    [InlineData("memory_bytes = 1099511627776")]        // 1 TiB Speicher anfordern → Absturz?
    [InlineData("memory_bytes = -1")]
    [InlineData("salt = x'00'")]
    [InlineData("wrapped_keys = x''")]
    public async Task Tampered_password_derivation_parameters_are_refused_quickly(string change)
    {
        Sql($"UPDATE accounts SET {change} WHERE user_name = 'op.yilmaz'");
        var clock = Stopwatch.StartNew();

        await FluentActions.Awaiting(() => VaultAccounts.SignInAsync(_path, Operator.UserName, Operator.Password))
            .Should().ThrowAsync<VaultException>();

        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10), "eine manipulierte Datei darf die Anmeldung nicht lahmlegen");
        // Das andere Konto bleibt nutzbar.
        (await VaultAccounts.SignInAsync(_path, Admin.UserName, Admin.Password)).Dispose();
    }

    [Fact]
    public async Task Random_damage_to_the_file_never_crashes_the_sign_in()
    {
        SqliteConnection.ClearAllPools();
        var original = await File.ReadAllBytesAsync(_path);
        int worked = 0, refused = 0;
        var findings = new List<string>();
        for (var n = 0; n < 500; n++)
        {
            var random = new Random(7_000 + n);
            var damaged = original.ToArray();
            for (var i = 0; i < random.Next(1, 9); i++)
                damaged[random.Next(damaged.Length)] ^= (byte)(1 << random.Next(8));
            SqliteConnection.ClearAllPools();
            await File.WriteAllBytesAsync(_path, damaged);
            try
            {
                // Der echte Einstieg der App: Anmeldedienst (meldet an, löscht abgelaufenen Verlauf, öffnet Audit-Log).
                var auth = new Mascoro.Security.Sessions.VaultAuthenticationService(new Mascoro.Security.Sessions.VaultLocation(_path), FastKdf);
                (await auth.SignInAsync(Operator.UserName, Operator.Password).WaitAsync(TimeSpan.FromSeconds(20))).Dispose();
                worked++;
            }
            catch (VaultException)
            {
                refused++;
            }
            catch (Exception ex)
            {
                findings.Add($"Nr. {n}: {ex.GetType().FullName}: {ex.Message} @ {ex.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("Mascoro."))?.Trim()}");
            }
        }

        _output.WriteLine($"{worked} angemeldet (Schaden traf Unbenutztes), {refused} sauber abgelehnt, {findings.Count} Befunde");
        findings.Should().BeEmpty();
    }
}
