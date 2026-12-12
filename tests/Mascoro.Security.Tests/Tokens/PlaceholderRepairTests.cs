using System.Text.RegularExpressions;
using System.Diagnostics;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Tokens;
using FluentAssertions;
using Xunit.Abstractions;

namespace Mascoro.Security.Tests.Tokens;

/// <summary>
/// Phase 13, seit Phase 15b für das Format A (<c>[Person 1 · K7Q2]</c>) — Masterplan „Recovery Engine: Wenn Tokens fehlen …“.
/// KIs, Markdown und Kopieren verändern Platzhalter (Klammern, Trennzeichen, Leerraum, Großschreibung, fehlender Code …). Die
/// Reparatur stellt sie wieder her — aber nur, wenn der Platzhalter genau so im Tresor steht. Nie wird geraten: Was nicht
/// sicher passt, bleibt beschädigt und wird abgewiesen (fail-closed).
/// <para>Der Katalog unten wurde vor der Umsetzung festgelegt und wird nie an sie angepasst.</para>
/// </summary>
public sealed class PlaceholderRepairTests(ITestOutputHelper output)
{
    private readonly InMemoryVault _vault = new();
    private TokenEngine Engine => new(_vault);

    private async Task<(Guid DocumentId, string Token)> NewToken(string value = "Petra Wennekamp")
    {
        var text = $"Prüfer {value}";
        var doc = new Document(Guid.CreateVersion7(), "x.txt", text, [new Entity(EntityType.Person, 7, text.Length, value)]);
        var (_, tokens) = await Engine.TokenizeAsync(doc);
        return (doc.Id, tokens[0].Value);
    }

    private static string Code(string token) => token[^5..^1];
    private static string Inner(string token) => token[1..^1];   // ohne Klammern

    /// <summary>Unabhängiger Katalog: was KIs, Markdown-Darstellung und Kopieren erfahrungsgemäß mit Platzhaltern machen.</summary>
    public static readonly (string Name, bool InformationKept, Func<string, string> Change)[] Catalog =
    [
        ("Klammern weg", true, t => Inner(t)),
        ("Bindestrich statt Punkt", true, t => t.Replace(" · ", " - ", StringComparison.Ordinal)),
        ("Leerzeichen weg (Person1·K7Q2)", true, t => t.Replace(" ", "", StringComparison.Ordinal)),
        ("Code klein", true, t => t[..^5] + Code(t).ToLowerInvariant() + "]"),
        ("Bezeichnung groß", true, t => t.ToUpperInvariant()),
        ("Breite Zeichen", true, t => string.Concat(t.Select(c => c is >= '!' and <= '~' ? (char)(c + 0xFEE0) : c))),
        ("Null-Breite-Leerzeichen eingestreut", true, t => string.Concat(t.Chunk(3).Select(c => new string(c) + "​"))),
        ("Zeilenumbruch nach dem Punkt", true, t => t.Replace(" · ", " ·\n", StringComparison.Ordinal)),
        ("In Backticks", true, t => $"`{t}`"),
        ("Fett (**…**)", true, t => $"**{t}**"),
        ("Markdown-Escape \\[…\\]", true, t => $"\\[{Inner(t)}\\]"),
        ("Runde Klammern", true, t => $"({Inner(t)})"),
        ("Code fehlt, anderer Platzhalter mit Code in der Antwort", true, t => t[..^7] + "]"),
        ("In Anführungszeichen mit Punkt", true, t => $"„{t}“."),
        ("Bezeichnung übersetzt (Persona)", false, t => t.Replace("Person", "Persona", StringComparison.Ordinal)),
        ("Bezeichnung gebeugt (Personen)", false, t => t.Replace("Person", "Personen", StringComparison.Ordinal)),
        ("Nummer weg", false, t => t.Replace(" 1 ", " ", StringComparison.Ordinal)),
        ("Code verstümmelt", false, t => t[..^3] + "]"),
    ];

    /// <summary>Was bei diesen Katalog-Fällen um den Platzhalter steht und darum auch um den Wert stehen bleibt.</summary>
    private static readonly Dictionary<string, (string Before, string After)> Around = new()
    {
        ["In Backticks"] = ("`", "`"),
        ["Fett (**…**)"] = ("**", "**"),
        ["In Anführungszeichen mit Punkt"] = ("„", "“."),
        ["Null-Breite-Leerzeichen eingestreut"] = ("", "​"),   // das letzte steht hinter dem Platzhalter
    };

    private async Task<bool> Recover(string mangled, Guid documentId, string anchor, string name)
    {
        // Ein unveränderter zweiter Platzhalter desselben Dokuments steht mit in der Antwort (nötig, wenn der Code fehlt).
        var answer = $"Bitte prüfe {mangled} und melde dich bei {anchor}.";
        var (before, after) = Around.GetValueOrDefault(name, ("", ""));
        var expected = $"Bitte prüfe {before}Petra Wennekamp{after} und melde dich bei Jonas Berg.";
        var repaired = await Engine.RepairPlaceholdersAsync(answer);
        try
        {
            var text = await Engine.DetokenizeAsync(repaired.Text, documentId, UserRole.Operator);
            // Geliefert wird nur das exakt richtige Original — sonst ist die Reparatur gefährlich.
            text.Should().Be(expected, $"„{name}“: eine Reparatur darf nie einen falschen Wert liefern");
            return true;
        }
        catch (TokenVerificationException)
        {
            return false;
        }
    }

    private async Task<(Guid Doc, string Petra, string Jonas)> TwoPeople()
    {
        const string text = "Prüfer Petra Wennekamp, Kollege Jonas Berg";
        var doc = new Document(Guid.CreateVersion7(), "x.txt", text,
            [new Entity(EntityType.Person, 7, 22, "Petra Wennekamp"), new Entity(EntityType.Person, 32, 42, "Jonas Berg")]);
        var (_, tokens) = await Engine.TokenizeAsync(doc);
        return (doc.Id, tokens[0].Value, tokens[1].Value);
    }

    [Fact]
    public async Task Recovery_rate_on_the_catalog()
    {
        const int documents = 20;
        var samples = new List<(Guid, string, string)>();
        for (var i = 0; i < documents; i++)
            samples.Add(await TwoPeople());

        int total = 0, recovered = 0;
        foreach (var (name, kept, change) in Catalog)
        {
            var ok = 0;
            foreach (var (doc, petra, jonas) in samples)
                ok += await Recover(change(petra), doc, jonas, name) ? 1 : 0;
            output.WriteLine($"{ok * 100.0 / documents,6:0.0} %  {name}");
            total += documents;
            recovered += ok;
            ok.Should().Be(kept ? documents : 0, kept ? $"„{name}“ lässt alle nötigen Angaben übrig" : $"„{name}“ darf nie repariert werden");
        }

        output.WriteLine($"Gesamt: {recovered * 100.0 / total:0.0} % (alle Fälle mit erhaltener Information: 100 %)");
    }

    [Fact]
    public async Task English_markers_are_repaired_like_german_ones()
    {
        // Phase 16: Auf der englischen Oberfläche heißen Markierungen englisch („[Birth date 1 · K7Q2]“).
        var text = "Born 01.02.1980";
        var doc = new Document(Guid.CreateVersion7(), "x.txt", text,
            [new Entity(EntityType.DateOfBirth, 5, text.Length, "01.02.1980") { Label = PlaceholderFormat.Label(EntityType.DateOfBirth, english: true) }]);
        var (_, tokens) = await Engine.TokenizeAsync(doc);
        var token = tokens[0].Value;
        token.Should().StartWith("[Birth date 1 · ");

        foreach (var changed in new[] { Inner(token), token.Replace(" · ", " - ", StringComparison.Ordinal), token.ToLowerInvariant() })
            (await Engine.RepairPlaceholdersAsync($"See {changed}.")).Text.Should().Be($"See {token}.", changed);
    }

    [Fact]
    public async Task Valid_text_is_left_alone()
    {
        var (_, token) = await NewToken();
        var answer = $"Alles gut: {token}.";

        (await Engine.RepairPlaceholdersAsync(answer)).Should().Be(new PlaceholderRepair(answer, 0));
    }

    [Fact]
    public async Task Repairs_are_counted()
    {
        var (_, a) = await NewToken();
        var (_, b) = await NewToken("Jonas Berg");

        var result = await Engine.RepairPlaceholdersAsync($"{a.ToUpperInvariant()} und {Inner(b)} und {a}");

        result.Repaired.Should().Be(2);
        result.Text.Should().Be($"{a} und {b} und {a}");
    }

    [Fact]
    public async Task Nothing_is_guessed_when_several_codes_are_present()
    {
        var (_, a) = await NewToken();
        var (_, b) = await NewToken("Jonas Berg");

        var result = await Engine.RepairPlaceholdersAsync($"{a} und {b} und [Person 1]");

        result.Repaired.Should().Be(0);
        result.CodesMissing.Should().BeTrue();
    }

    [Fact]
    public async Task A_known_label_with_an_unknown_number_is_not_repaired()
    {
        var (_, token) = await NewToken();
        var changed = $"person 7 · {Code(token).ToLowerInvariant()}";

        (await Engine.RepairPlaceholdersAsync(changed)).Repaired.Should().Be(0);
    }

    [Fact]
    public async Task Codeless_placeholder_uses_the_given_document()
    {
        var (doc, token) = await NewToken();

        var result = await Engine.RepairPlaceholdersAsync("Bitte an [Person 1].", doc);

        result.Should().Be(new PlaceholderRepair($"Bitte an {token}.", 1));
    }

    [Fact]
    public async Task Codeless_placeholder_without_document_reports_missing_codes()
    {
        await NewToken();

        var result = await Engine.RepairPlaceholdersAsync("Bitte an [Person 1].");

        result.Should().Be(new PlaceholderRepair("Bitte an [Person 1].", 0, CodesMissing: true));
    }

    [Fact]
    public async Task A_repaired_placeholder_of_another_document_is_still_refused()
    {
        var (_, foreign) = await NewToken();
        var (ownDocument, _) = await NewToken();

        var repaired = await Engine.RepairPlaceholdersAsync(foreign.ToUpperInvariant());

        await FluentActions.Awaiting(() => Engine.DetokenizeAsync(repaired.Text, ownDocument, UserRole.Operator))
            .Should().ThrowAsync<TokenVerificationException>();
    }

    [Fact]
    public async Task Translated_label_is_refused_with_a_clear_message()
    {
        var (doc, token) = await NewToken();
        var answer = $"Bitte an {token.Replace("Person", "Persona", StringComparison.Ordinal)}.";

        var repaired = await Engine.RepairPlaceholdersAsync(answer);
        var error = (await FluentActions.Awaiting(() => Engine.DetokenizeAsync(repaired.Text, doc, UserRole.Operator))
            .Should().ThrowAsync<TokenVerificationException>()).Which;

        error.Message.Should().Contain("Persona 1").And.NotContain("Wennekamp");
    }

    [Fact]
    public async Task Only_operators_may_repair()
    {
        // Die Reparatur schaut im Tresor nach — das darf nur, wer Originalwerte sehen darf (prüft der echte Tresor per Schlüssel).
        var (_, token) = await NewToken();
        _vault.Locked = true;

        await FluentActions.Awaiting(() => Engine.RepairPlaceholdersAsync(token.ToUpperInvariant()))
            .Should().ThrowAsync<UnauthorizedAccessException>();
    }

    /// <summary>Robustheit: beliebige Eingaben werfen nie und bleiben linear schnell (kein ReDoS).</summary>
    [Fact]
    public async Task Random_and_hostile_input_never_throws_and_stays_fast()
    {
        var (_, token) = await NewToken();
        var random = new Random(13);
        const string alphabet = "[]()·•-|Person0123456789K7Q2 \n​­Geschützte Stelle";
        for (var i = 0; i < 5_000; i++)
        {
            var text = new string(Enumerable.Range(0, random.Next(0, 160)).Select(_ => alphabet[random.Next(alphabet.Length)]).ToArray());
            if (random.Next(4) == 0)
                text += token[..random.Next(token.Length)];
            await FluentActions.Awaiting(() => Engine.RepairPlaceholdersAsync(text)).Should().NotThrowAsync();
        }

        var hostile = new string(Enumerable.Range(0, 2_000_000).Select(_ => alphabet[random.Next(alphabet.Length)]).ToArray());
        var watch = Stopwatch.StartNew();
        await Engine.RepairPlaceholdersAsync(hostile);
        await FluentActions.Awaiting(() => Engine.DetokenizeAsync(hostile, Guid.CreateVersion7(), UserRole.Operator))
            .Should().NotThrowAsync<RegexMatchTimeoutException>();
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5));
    }
}
