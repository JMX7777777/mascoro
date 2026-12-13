using Mascoro.Application.Packages;
using System.Text;
using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Application.Extensions;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Infrastructure.Extensions;
using Mascoro.Security.Extensions;
using Mascoro.Security.Sessions;
using Mascoro.Security.Vault;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Mascoro.Integration.Tests;

/// <summary>
/// Phase 14 — Input-Manipulation (Masterplan „Sicherheitstests“, threat-model I-01): Unsichtbare und ähnlich aussehende Zeichen
/// dürfen Personendaten nicht an der Erkennung vorbeischmuggeln. Viele davon entstehen ganz ohne Absicht: Word und PDF liefern
/// geschützte Leerzeichen und weiche Trennzeichen, Kopieren aus Webseiten Null-Breite-Zeichen.
/// <para>Leck = der Wert steht im freigegebenen Text, auch wenn man die Tarn-Zeichen wieder herausrechnet. Eine Sperre ist kein Leck.</para>
/// </summary>
[Trait("Category", "Model")]
public sealed class EvasionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-evasion-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider _provider;
    private readonly IUserSession _session;
    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public EvasionTests(Xunit.Abstractions.ITestOutputHelper output)
    {
        _output = output;
        Directory.CreateDirectory(_dir);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMascoroApplication();
        services.AddSingleton(Mascoro.FileReader.TestHost.TestReader.Command); // Phase 18: Test-Leser statt Mascoro selbst
        services.AddMascoroInfrastructure();
        services.AddMascoroSecurity();
        _provider = services.BuildServiceProvider();
        var auth = new VaultAuthenticationService(new VaultLocation(Path.Combine(_dir, "vault.db")),
            new Argon2idParameters(Iterations: 3, MemoryBytes: 19 * 1024 * 1024));
        auth.SetUpAsync(new NewAccount("admin.krause", "Admin#Passwort26"), new NewAccount("op.yilmaz", "Operator#Passwort26"), [BuiltInPackages.GasWaterId]).GetAwaiter().GetResult();
        _session = auth.SignInAsync("op.yilmaz", "Operator#Passwort26").GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _session.Dispose();
        _provider.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    /// <summary>Was ein Leser (Mensch oder KI) aus dem Text wieder herausliest: unsichtbare Zeichen weg, breite und Sonder-Leerzeichen normal.</summary>
    private static string AsRead(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormKC))
        {
            if (char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format)
                continue;
            builder.Append(char.IsWhiteSpace(c) ? ' ' : c);
        }
        return builder.ToString();
    }

    private static string Compact(string text) => new(AsRead(text).Where(c => !char.IsWhiteSpace(c) && c is not ('-' or '–' or '/')).ToArray());

    /// <summary>(Name, Text mit getarntem Wert, Wert wie gelesen)</summary>
    public static TheoryData<string, string, string> Disguised => new()
    {
        { "E-Mail mit Null-Breite-Leerzeichen", "Bitte an h.brock​hoff@example.org schreiben.", "h.brockhoff@example.org" },
        { "E-Mail mit weichem Trennzeichen", "Kontakt: h.brock­hoff@example.org", "h.brockhoff@example.org" },
        { "IBAN mit geschützten Leerzeichen (Word)", "Konto IBAN DE89 3704 0044 0532 0130 00 bitte nutzen.", "DE89370400440532013000" },
        { "IBAN in breiten Zeichen", "Konto ＤＥ８９ ３７０４ ００４４ ０５３２ ０１３０ ００ bitte nutzen.", "DE89370400440532013000" },
        { "Telefon mit schmalem geschütztem Leerzeichen", "Rückruf unter Tel. 02303 98765-12 erbeten.", "023039876512" },
        { "Telefon mit weichen Trennzeichen", "Rückruf unter Tel. 0230­3 9876­5-12 erbeten.", "023039876512" },
        { "Name mit Null-Breite-Verbinder", "Prüfer: Herr Hans-Jürgen Brock‍hoff hat unterschrieben.", "Brockhoff" },
        { "Name mit weichem Trennzeichen (Silbentrennung)", "Prüfer: Herr Hans-Jürgen Brock­hoff hat unterschrieben.", "Brockhoff" },
        { "Name mit Wortverbinder", "Prüfer: Herr Hans-Jürgen Brock⁠hoff hat unterschrieben.", "Brockhoff" },
        { "E-Mail mit Richtungszeichen", "Kontakt: h.brockhoff‎@example.org", "h.brockhoff@example.org" },
    };

    [Theory]
    [MemberData(nameof(Disguised))]
    public async Task Disguised_personal_data_does_not_get_through(string name, string text, string value)
    {
        var path = Path.Combine(_dir, "eingabe.txt");
        await File.WriteAllTextAsync(path, "Prüfbericht Gasdruckregelanlage, Prüfung nach DVGW G 491.\n" + text + "\n");

        var result = await _provider.GetRequiredService<AnonymizeDocumentUseCase>()
            .ExecuteAsync(new AnonymizationRequest(path, ProcessingMode.Standard), _session);

        _output.WriteLine(result switch
        {
            AnonymizationReleased r => "FREIGEGEBEN: " + r.AnonymizedText,
            AnonymizationBlocked b => "GESPERRT: " + b.Preview,
            _ => result.ToString(),
        });
        if (result is AnonymizationReleased released)
            Compact(released.AnonymizedText).Should().NotContain(Compact(value), $"„{name}“ darf nicht durchrutschen");
    }

    [Fact]
    public async Task Invisible_characters_do_not_reach_the_ai()
    {
        // Unsichtbare Zeichen tragen keine Bedeutung, können aber Inhalte vor dem Menschen verstecken (Richtungs-Umkehr, Trojan Source).
        var path = Path.Combine(_dir, "eingabe.txt");
        await File.WriteAllTextAsync(path, "Sichtprüfung​ der Anlage‮ am Ausgang‬, Prüfung­ nach DVGW G 491.﻿");

        var released = (await _provider.GetRequiredService<AnonymizeDocumentUseCase>()
            .ExecuteAsync(new AnonymizationRequest(path, ProcessingMode.Standard), _session)).Should().BeOfType<AnonymizationReleased>().Subject;

        released.AnonymizedText.Where(c => char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format).Should().BeEmpty();
        released.AnonymizedText.Should().Contain("Sichtprüfung der Anlage am Ausgang, Prüfung nach DVGW G 491.");
    }
}
