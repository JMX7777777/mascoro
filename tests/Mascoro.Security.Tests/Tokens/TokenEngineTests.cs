using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Tokens;
using FluentAssertions;

namespace Mascoro.Security.Tests.Tokens;

/// <summary>
/// TokenEngine: ersetzt Fundstellen durch lesbare, dokumentgebundene Platzhalter (<c>[Person 1 · K7Q2]</c>, Phase 15b) und wandelt
/// KI-Antworten zurück. Abnahme Masterplan Phase 6: „Manipulationsprüfung erfolgreich“ (seit 15b: nur was exakt im Tresor steht).
/// </summary>
public sealed class TokenEngineTests
{
    private readonly InMemoryVault _vault = new();
    private readonly TokenEngine _engine;

    public TokenEngineTests() => _engine = new TokenEngine(_vault);

    private static string CodeOf(Token token) => PlaceholderFormat.TryParse(token.Value, out _, out _, out var code) ? code : "";

    /// <summary>Dokument mit Fundstellen; jede Angabe wird ab der vorigen Fundstelle im Text gesucht.</summary>
    private static Document Doc(string text, params (EntityType Type, string Value)[] findings)
    {
        var entities = new List<Entity>();
        var from = 0;
        foreach (var (type, value) in findings)
        {
            var start = text.IndexOf(value, from, StringComparison.Ordinal);
            start.Should().BeGreaterThanOrEqualTo(0, $"„{value}“ muss im Testtext stehen");
            entities.Add(new Entity(type, start, start + value.Length, value));
            from = start + value.Length;
        }
        return new Document(Guid.CreateVersion7(), "/test/bericht.txt", text, entities);
    }

    private static readonly Document Report = Doc(
        "Prüfer Petra Wennekamp (petra.w@stadtwerke-test.de) maß 4,2 bar an Station GDRM Nordtor.",
        (EntityType.Person, "Petra Wennekamp"), (EntityType.Email, "petra.w@stadtwerke-test.de"),
        (EntityType.PressureValue, "4,2 bar"), (EntityType.StationId, "GDRM Nordtor"));

    // ── Tokenisieren ─────────────────────────────────────────────────────────

    private static Document WithPackageLabels()
    {
        const string text = "Akte 2 O 123/24 und 5 C 88/25, Mandant Petra Wennekamp, erneut 2 O 123/24.";
        Entity At(string value, EntityType type, string? label = null) =>
            new(type, text.IndexOf(value, StringComparison.Ordinal), text.IndexOf(value, StringComparison.Ordinal) + value.Length, value) { Label = label };
        return new Document(Guid.CreateVersion7(), "/test/akte.txt", text,
            [At("2 O 123/24", EntityType.Unknown, "Aktenzeichen"), At("5 C 88/25", EntityType.Unknown, "Aktenzeichen"), At("Petra Wennekamp", EntityType.Person)]);
    }

    [Fact]
    public async Task Package_labels_name_the_placeholder_and_are_numbered_per_label()
    {
        // Phase 15e: Markierungen zeigen die Bezeichnung des Pakets („Aktenzeichen 1“).
        var (anonymized, tokens) = await _engine.TokenizeAsync(WithPackageLabels());
        var code = CodeOf(tokens[0]);

        tokens.Select(t => t.Value).Should().Equal($"[Aktenzeichen 1 · {code}]", $"[Aktenzeichen 2 · {code}]", $"[Person 1 · {code}]");
        anonymized.RawText.Should().Be($"Akte [Aktenzeichen 1 · {code}] und [Aktenzeichen 2 · {code}], Mandant [Person 1 · {code}], erneut [Aktenzeichen 1 · {code}].");
    }

    [Fact]
    public async Task Long_labels_round_trip()
    {
        // Phase 19: „[Kleinstadt in Niedersachsen 1 · …]“ und „[Tag im März 2026 1 · …]“ kommen zurück wie jede Markierung.
        const string text = "Unfall in Visselhövede am 14.03.2026.";
        Entity At(string value, string label) =>
            new(EntityType.Unknown, text.IndexOf(value, StringComparison.Ordinal), text.IndexOf(value, StringComparison.Ordinal) + value.Length, value) { Label = label };
        var document = new Document(Guid.CreateVersion7(), "/test/unfall.txt", text,
            [At("Visselhövede", "Kleinstadt in Niedersachsen"), At("14.03.2026", "Tag im März 2026")]);

        var (anonymized, tokens) = await _engine.TokenizeAsync(document);
        var back = await _engine.DetokenizeAsync("Antwort: " + anonymized.RawText, document.Id, UserRole.Operator);

        tokens.Select(t => t.Value).Should().Equal($"[Kleinstadt in Niedersachsen 1 · {CodeOf(tokens[0])}]", $"[Tag im März 2026 1 · {CodeOf(tokens[0])}]");
        back.Should().Be("Antwort: " + text);
    }

    [Fact]
    public async Task Changed_long_label_is_never_guessed()
    {
        // Schreibt die KI „In“ statt „in“, wird nichts geraten: Das Zurückholen bricht ab.
        const string text = "Wohnhaft in Visselhövede.";
        var document = new Document(Guid.CreateVersion7(), "/test/ort.txt", text,
            [new(EntityType.Unknown, 12, 24, "Visselhövede") { Label = "Kleinstadt in Niedersachsen" }]);
        var (_, tokens) = await _engine.TokenizeAsync(document);

        var act = () => _engine.DetokenizeAsync($"Siehe [Kleinstadt In Niedersachsen 1 · {CodeOf(tokens[0])}].", document.Id, UserRole.Operator);

        await act.Should().ThrowAsync<TokenVerificationException>();
    }

    [Fact]
    public async Task Placeholders_with_package_labels_are_turned_back()
    {
        var document = WithPackageLabels();
        var (anonymized, _) = await _engine.TokenizeAsync(document);

        var back = await _engine.DetokenizeAsync("Antwort: " + anonymized.RawText, document.Id, UserRole.Operator);

        back.Should().Be("Antwort: " + document.RawText);
    }

    [Fact]
    public async Task Document_code_inside_a_longer_word_does_not_abort()
    {
        // Nur ein frei stehender Code verrät eine veränderte Markierung — „AB{Code}9“ ist z. B. eine Seriennummer.
        var document = WithPackageLabels();
        var (_, tokens) = await _engine.TokenizeAsync(document);
        var code = CodeOf(tokens[0]);

        var plain = await _engine.DetokenizeAsync($"Gerät AB{code}9 und X{code} sowie {code}Y, dazu {tokens[0].Value}.", document.Id, UserRole.Operator);

        plain.Should().Contain($"AB{code}9").And.Contain($"X{code}").And.Contain($"{code}Y");
    }

    [Fact]
    public async Task Changed_placeholder_with_package_label_is_not_left_silently()
    {
        // Eigene Bezeichnungen kennt die tolerante Suche nicht. Verändert die KI sie („-“ statt „·“), darf die Stelle nicht still
        // im Text bleiben: Der Code des Dokuments außerhalb einer Markierung verrät sie.
        var document = WithPackageLabels();
        var (_, tokens) = await _engine.TokenizeAsync(document);
        var code = CodeOf(tokens[0]);

        var act = () => _engine.DetokenizeAsync($"Siehe [Aktenzeichen 1 - {code}] und {tokens[2].Value}.", document.Id, UserRole.Operator);

        (await act.Should().ThrowAsync<TokenVerificationException>()).Which.Kind.Should().Be(VerificationFailure.Damaged);
    }

    [Fact]
    public async Task Unknown_exact_placeholder_with_package_label_is_rejected()
    {
        var document = WithPackageLabels();
        var (_, tokens) = await _engine.TokenizeAsync(document);
        var code = CodeOf(tokens[0]);

        var act = () => _engine.DetokenizeAsync($"Siehe [Aktenzeichen 9 · {code}].", document.Id, UserRole.Operator);

        await act.Should().ThrowAsync<TokenVerificationException>();
    }

    [Fact]
    public async Task Every_finding_is_replaced_by_a_readable_placeholder_and_no_original_remains()
    {
        var (anonymized, tokens) = await _engine.TokenizeAsync(Report);
        var code = CodeOf(tokens[0]);

        tokens.Should().HaveCount(4);
        tokens.Select(t => t.Value).Should().Equal(
            $"[Person 1 · {code}]", $"[E-Mail 1 · {code}]", $"[Druckwert 1 · {code}]", $"[Station 1 · {code}]");
        tokens.Should().OnlyContain(t => t.DocumentId == Report.Id);
        tokens.Select(t => t.EntityType).Should().Equal(
            EntityType.Person, EntityType.Email, EntityType.PressureValue, EntityType.StationId);
        anonymized.RawText.Should().Be(
            $"Prüfer {tokens[0].Value} ({tokens[1].Value}) maß {tokens[2].Value} an Station {tokens[3].Value}.");
        foreach (var e in Report.Entities)
            anonymized.RawText.Should().NotContain(e.OriginalValue);
    }

    [Fact]
    public async Task Anonymized_document_keeps_id_and_path_but_carries_no_original_values()
    {
        var (anonymized, _) = await _engine.TokenizeAsync(Report);

        anonymized.Id.Should().Be(Report.Id);
        anonymized.FilePath.Should().Be(Report.FilePath);
        anonymized.Entities.Should().BeEmpty("die Fundstellen enthalten Klartext und dürfen das Gerät nicht verlassen");
    }

    [Fact]
    public async Task Every_mapping_is_stored_in_the_vault_before_the_text_is_returned()
    {
        var (_, tokens) = await _engine.TokenizeAsync(Report);

        _vault.Entries.Should().HaveCount(4);
        _vault.Entries[tokens[0].Value].OriginalValue.Should().Be("Petra Wennekamp");
        _vault.Entries[tokens[0].Value].Token.Should().Be(tokens[0]);
    }

    [Fact]
    public async Task Numbers_count_per_label_in_order_of_appearance()
    {
        var doc = Doc("Petra Wennekamp schrieb an Jonas Berg (jonas@example.de), Kopie an Petra Wennekamp.",
            (EntityType.Person, "Petra Wennekamp"), (EntityType.Person, "Jonas Berg"), (EntityType.Email, "jonas@example.de"));

        var (anonymized, tokens) = await _engine.TokenizeAsync(doc);
        var code = CodeOf(tokens[0]);

        anonymized.RawText.Should().Be(
            $"[Person 1 · {code}] schrieb an [Person 2 · {code}] ([E-Mail 1 · {code}]), Kopie an [Person 1 · {code}].");
    }

    [Fact]
    public async Task A_taken_code_is_never_reused()
    {
        _vault.TakenCodes.UnionWith(["AAAA", "BBBB", "CCCC"]);
        var codes = new Queue<string>(["AAAA", "BBBB", "CCCC", "DDDD"]);
        var engine = new TokenEngine(_vault, codes.Dequeue);

        var (_, tokens) = await engine.TokenizeAsync(Report);

        tokens.Should().OnlyContain(t => CodeOf(t) == "DDDD");
        _vault.Codes.Should().ContainKey("DDDD");
    }

    [Fact]
    public async Task Gives_up_after_100_taken_codes()
    {
        _vault.TakenCodes.Add("AAAA");
        var calls = 0;
        var engine = new TokenEngine(_vault, () => { calls++; return "AAAA"; });

        await FluentActions.Awaiting(() => engine.TokenizeAsync(Report)).Should().ThrowAsync<AnonymizationPipelineException>();

        calls.Should().Be(100);
        _vault.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task Same_value_in_one_document_gets_the_same_placeholder_but_not_across_documents()
    {
        var text = "Frau Wennekamp prüfte. Wennekamp unterschrieb.";
        var first = Doc(text, (EntityType.Person, "Wennekamp"), (EntityType.Person, "Wennekamp"));
        var second = Doc(text, (EntityType.Person, "Wennekamp"), (EntityType.Person, "Wennekamp"));

        var (a, tokensA) = await _engine.TokenizeAsync(first);
        var (_, tokensB) = await _engine.TokenizeAsync(second);

        tokensA.Should().ContainSingle("gleiche Person → gleicher Platzhalter, damit die KI sie als eine erkennt");
        a.RawText.Should().Be($"Frau {tokensA[0].Value} prüfte. {tokensA[0].Value} unterschrieb.");
        tokensB.Single().Value.Should().NotBe(tokensA[0].Value, "Dokumente dürfen nicht verknüpfbar sein");
    }

    [Fact]
    public async Task Same_text_with_a_different_type_gets_its_own_placeholder()
    {
        var doc = Doc("Station Hagen, Prüfer Hagen", (EntityType.StationId, "Hagen"), (EntityType.Person, "Hagen"));

        var (_, tokens) = await _engine.TokenizeAsync(doc);

        tokens.Should().HaveCount(2);
    }

    [Fact]
    public async Task Further_undetected_occurrences_of_a_detected_value_are_replaced_too()
    {
        // Die Erkennung fand nur die erste Erwähnung — die zweite darf trotzdem nicht im Klartext hinausgehen.
        var doc = Doc("Herr Wennekamp meldete Gasgeruch. Rückruf an Wennekamp erfolgt.", (EntityType.Person, "Wennekamp"));

        var (anonymized, tokens) = await _engine.TokenizeAsync(doc);

        anonymized.RawText.Should().Be($"Herr {tokens[0].Value} meldete Gasgeruch. Rückruf an {tokens[0].Value} erfolgt.");
    }

    [Fact]
    public async Task Further_occurrences_are_only_replaced_as_whole_words_and_not_for_very_short_values()
    {
        var doc = Doc("Landwirt Bauer, Bauernhof 7, Flur 4, Haus 4b, 4 Zähler", (EntityType.Person, "Bauer"), (EntityType.CadastralRef, "4"));

        var (anonymized, tokens) = await _engine.TokenizeAsync(doc);

        anonymized.RawText.Should().Be($"Landwirt {tokens[0].Value}, Bauernhof 7, Flur {tokens[1].Value}, Haus 4b, 4 Zähler");
    }

    [Fact]
    public async Task Document_without_findings_is_returned_unchanged()
    {
        var doc = Doc("Die Anlage arbeitet störungsfrei.");

        var (anonymized, tokens) = await _engine.TokenizeAsync(doc);

        anonymized.RawText.Should().Be(doc.RawText);
        tokens.Should().BeEmpty();
    }

    [Fact]
    public async Task Large_document_with_many_findings_is_processed_in_reasonable_time()
    {
        // ≈ 2 MB Text, 2.000 verschiedene Namen, jeder kommt 3-mal vor (nur das erste Vorkommen ist erkannt).
        var text = new System.Text.StringBuilder();
        var entities = new List<Entity>();
        for (var round = 0; round < 3; round++)
        {
            for (var i = 0; i < 2000; i++)
            {
                var name = $"Kundin{i:D5}";
                if (round == 0)
                    entities.Add(new Entity(EntityType.Person, text.Length, text.Length + name.Length, name));
                text.Append(name).Append(" meldete eine Störung im Versorgungsgebiet. ").Append('x', 290).Append(Environment.NewLine);
            }
        }
        var doc = new Document(Guid.CreateVersion7(), "/test/gross.txt", text.ToString(), entities);
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var (anonymized, tokens) = await _engine.TokenizeAsync(doc);
        var restored = await _engine.DetokenizeAsync(anonymized.RawText, doc.Id, UserRole.Operator);

        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(20));
        tokens.Should().HaveCount(2000);
        anonymized.RawText.Should().NotContain("Kundin0");
        restored.Should().Be(doc.RawText);
    }

    public static TheoryData<string, string> HostileAnswers => new()
    {
        { "200.000 Platzhalter-Anfänge", string.Concat(Enumerable.Repeat("[Person 1 · ", 200_000)) },
        { "Klammer mit 2 Mio. Leerzeichen", "[" + new string(' ', 2_000_000) + "Person 1 · K7Q2]" },
        { "Platzhalter ohne Ende", string.Concat(Enumerable.Repeat("[Person 1 · K7", 100_000)) },
        { "200.000 erfundene Platzhalter", string.Concat(Enumerable.Repeat("[Person 1 · K7Q2] ", 200_000)) },
    };

    [Theory]
    [MemberData(nameof(HostileAnswers))]
    public async Task Hostile_ai_answers_are_handled_quickly_and_cleanly(string name, string answer)
    {
        // Phase 14 (Token-Manipulation, D-02): Die KI-Antwort kommt von außen. Sie darf das Zurückwandeln nicht lahmlegen und keine
        // Zeitüberschreitung oder andere Ausnahme auslösen — erlaubt sind nur saubere Ablehnung oder unveränderter Text.
        var watch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            var result = await _engine.DetokenizeAsync(answer, Guid.CreateVersion7(), UserRole.Operator);
            result.Should().Be(answer, name);
        }
        catch (TokenVerificationException)
        {
        }

        // Allein ≈ 1 s. 20 s statt 5 s: unter Last (alle Testprojekte parallel, WSL) wurden 5 s einmal überschritten (v1.0.1).
        // Gefangen werden soll quadratischer Aufwand — der bräuchte bei 200.000 Platzhaltern Minuten.
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(20), name);
    }

    // ── Fail-Closed beim Tokenisieren ────────────────────────────────────────

    [Fact]
    public async Task All_mappings_are_stored_in_one_all_or_nothing_step()
    {
        await _engine.TokenizeAsync(Report);

        _vault.StoreCalls.Should().Be(1);
    }

    [Fact]
    public async Task Vault_failure_aborts_without_leaving_mappings_behind()
    {
        _vault.FailOnStore = 1;

        var act = () => _engine.TokenizeAsync(Report);

        (await act.Should().ThrowAsync<AnonymizationPipelineException>())
            .Which.Message.Should().NotContain("Wennekamp").And.NotContain("petra.w");
        _vault.Entries.Should().BeEmpty("kein halber Vorgang darf Zuordnungen zurücklassen");
    }

    public static TheoryData<string, Entity[]> InconsistentFindings => new()
    {
        { "Wert passt nicht",       [new Entity(EntityType.Person, 0, 5, "Meier")] },
        { "über das Textende",      [new Entity(EntityType.Person, 20, 40, "x")] },
        { "überlappend",            [new Entity(EntityType.Person, 0, 10, "Hans Mülle"), new Entity(EntityType.Person, 5, 14, "Müller ru")] },
    };

    [Theory]
    [MemberData(nameof(InconsistentFindings))]
    public async Task Inconsistent_findings_abort_instead_of_producing_a_broken_text(string reason, Entity[] entities)
    {
        var doc = new Document(Guid.CreateVersion7(), "/test/x.txt", "Hans Müller ruft an.", entities);

        var act = () => _engine.TokenizeAsync(doc);

        await act.Should().ThrowAsync<AnonymizationPipelineException>(reason);
        _vault.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task Source_text_that_already_contains_placeholders_is_rejected()
    {
        // Sonst könnte ein präpariertes Dokument fremde Platzhalter einschleusen.
        foreach (var injected in new[] { "[Person 1 · ABCD]", "Person 1 · abcd", "[Persona 1 · ABCD]" })
        {
            var doc = Doc($"Siehe {injected} und Herrn Wennekamp", (EntityType.Person, "Wennekamp"));

            await FluentActions.Awaiting(() => _engine.TokenizeAsync(doc)).Should().ThrowAsync<AnonymizationPipelineException>(injected);
        }
    }

    [Fact]
    public async Task Ordinary_brackets_in_the_source_text_are_fine()
    {
        var doc = Doc("Laut [Quelle 3 · Seite 4] und [1] meldete Herr Wennekamp [siehe Anhang], Verlust 0,08 m³/(h·km).", (EntityType.Person, "Wennekamp"));

        var (anonymized, _) = await _engine.TokenizeAsync(doc);

        anonymized.RawText.Should().StartWith("Laut [Quelle 3 · Seite 4] und [1] meldete Herr [Person 1 · ");
    }

    [Fact]
    public async Task Tokenize_honours_cancellation()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var act = () => _engine.TokenizeAsync(Report, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _vault.Entries.Should().BeEmpty();
    }

    // ── Zurückwandeln ────────────────────────────────────────────────────────

    [Fact]
    public async Task Operator_gets_the_original_text_back()
    {
        var (anonymized, _) = await _engine.TokenizeAsync(Report);

        var restored = await _engine.DetokenizeAsync(anonymized.RawText, Report.Id, UserRole.Operator);

        restored.Should().Be(Report.RawText);
    }

    [Fact]
    public async Task Placeholders_inside_a_rewritten_ai_answer_are_restored()
    {
        var (_, tokens) = await _engine.TokenizeAsync(Report);
        var answer = $"Zusammenfassung: {tokens[0].Value} hat an {tokens[3].Value} {tokens[2].Value} gemessen. Rückfrage an {tokens[1].Value}.";

        var restored = await _engine.DetokenizeAsync(answer, Report.Id, UserRole.Operator);

        restored.Should().Be("Zusammenfassung: Petra Wennekamp hat an GDRM Nordtor 4,2 bar gemessen. Rückfrage an petra.w@stadtwerke-test.de.");
    }

    [Fact]
    public async Task Text_without_placeholders_is_returned_unchanged()
    {
        var restored = await _engine.DetokenizeAsync("Alles in Ordnung.", Guid.CreateVersion7(), UserRole.Operator);

        restored.Should().Be("Alles in Ordnung.");
    }

    [Theory]
    [InlineData(UserRole.Viewer)]
    [InlineData(UserRole.Admin)]
    [InlineData((UserRole)99)]
    public async Task Only_the_operator_may_restore_originals(UserRole role)
    {
        var (anonymized, _) = await _engine.TokenizeAsync(Report);
        var callsBefore = _vault.RetrieveCalls;

        var act = () => _engine.DetokenizeAsync(anonymized.RawText, Report.Id, role);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        _vault.RetrieveCalls.Should().Be(callsBefore, "ohne Berechtigung wird der Vault gar nicht erst gelesen");
    }

    [Fact]
    public async Task Placeholder_from_another_document_is_rejected()
    {
        var (anonymized, _) = await _engine.TokenizeAsync(Report);

        var act = () => _engine.DetokenizeAsync(anonymized.RawText, Guid.CreateVersion7(), UserRole.Operator);

        await act.Should().ThrowAsync<TokenVerificationException>();
    }

    [Fact]
    public async Task Forged_placeholder_with_a_real_code_is_rejected()
    {
        // Der Code stimmt, aber „Person 9“ gibt es in diesem Dokument nicht — nie raten.
        var (anonymized, tokens) = await _engine.TokenizeAsync(Report);
        var forged = $"[Person 9 · {CodeOf(tokens[0])}]";

        var act = () => _engine.DetokenizeAsync(anonymized.RawText + " " + forged, Report.Id, UserRole.Operator);

        await act.Should().ThrowAsync<TokenVerificationException>();
    }

    public enum FailureCase { OtherDocument, UnknownCode, Truncated }

    [Theory]
    [InlineData(FailureCase.OtherDocument, VerificationFailure.OtherDocument)]
    [InlineData(FailureCase.UnknownCode, VerificationFailure.Unknown)]
    [InlineData(FailureCase.Truncated, VerificationFailure.Damaged)]
    public async Task Failures_name_their_kind(FailureCase failure, VerificationFailure expected)
    {
        var (anonymized, tokens) = await _engine.TokenizeAsync(Report);
        var (text, document, excerpt) = failure switch
        {
            FailureCase.OtherDocument => (anonymized.RawText, Guid.CreateVersion7(), (string?)null),
            FailureCase.UnknownCode => ("Bitte an [Person 1 · ZZZZ] senden.", Report.Id, "[Person 1 · ZZZZ]"),
            _ => ($"Ergebnis: [Person 1 · K7", Report.Id, "[Person 1 · K7"),
        };

        var error = (await FluentActions.Awaiting(() => _engine.DetokenizeAsync(text, document, UserRole.Operator))
            .Should().ThrowAsync<TokenVerificationException>()).Which;

        error.Kind.Should().Be(expected);
        error.Excerpt.Should().Be(excerpt);
        (error.Excerpt ?? "").Should().NotContain("Petra", "der Ausschnitt zeigt nie ein Original");
    }

    [Fact]
    public async Task Forged_placeholder_that_is_not_in_the_vault_is_rejected()
    {
        var act = () => _engine.DetokenizeAsync("Bitte an [Person 1 · ZZZZ] senden.", Guid.CreateVersion7(), UserRole.Operator);

        await act.Should().ThrowAsync<TokenVerificationException>();
    }

    [Theory]
    [InlineData("[Person 1 · K7")]          // abgeschnitten
    [InlineData("[person 1 · k7q2]")]       // verändert, aber nicht repariert
    [InlineData("[Person 1 - K7Q2]")]
    [InlineData("Person 1 · K7Q2")]
    [InlineData("[Person 1]")]              // Code entfernt
    [InlineData("[Persona 1 · K7Q2]")]      // Bezeichnung übersetzt
    [InlineData("[Person · K7Q2]")]         // Nummer fehlt
    public async Task Damaged_placeholders_abort_instead_of_silently_staying_in_the_text(string damaged)
    {
        var act = () => _engine.DetokenizeAsync($"Ergebnis: {damaged} ok", Guid.CreateVersion7(), UserRole.Operator);

        await act.Should().ThrowAsync<TokenVerificationException>();
    }

    [Theory]
    [InlineData("Siehe [Abschnitt 2].")]
    [InlineData("Quelle: [1]")]
    [InlineData("Laut [Quelle 3 · Seite 4] gilt das.")]
    [InlineData("Details [siehe Anhang].")]
    [InlineData("Person 1 sagt, Person 2 geht.")]
    [InlineData("Preis 5 · 10")]
    [InlineData("Mo · Di · Mi")]
    [InlineData("Wasserverluste 0,08 m³/(h·km).")]   // Einheit aus dem Messkatalog (Phase 15b gefunden)
    [InlineData("Leistung (kW·h) und (A · B)")]
    public async Task Ordinary_bracket_text_is_left_alone(string text)
    {
        (await _engine.DetokenizeAsync(text, Guid.CreateVersion7(), UserRole.Operator)).Should().Be(text);
    }

    [Fact]
    public async Task Error_messages_never_contain_original_values()
    {
        var (anonymized, tokens) = await _engine.TokenizeAsync(Report);

        foreach (var act in new Func<Task<string>>[]
                 {
                     () => _engine.DetokenizeAsync(anonymized.RawText, Guid.CreateVersion7(), UserRole.Operator),
                     () => _engine.DetokenizeAsync(anonymized.RawText + $" [Persona 1 · {CodeOf(tokens[0])}]", Report.Id, UserRole.Operator),
                     () => _engine.DetokenizeAsync(anonymized.RawText + $" [Person 1 · {CodeOf(tokens[0])}", Report.Id, UserRole.Operator),
                 })
        {
            var error = (await FluentActions.Awaiting(act).Should().ThrowAsync<TokenVerificationException>()).Which;
            error.ToString().Should().NotContain("Wennekamp").And.NotContain("petra.w").And.NotContain("4,2 bar").And.NotContain("Nordtor");
        }
    }

    [Fact]
    public async Task Null_arguments_are_rejected()
    {
        await FluentActions.Invoking(() => _engine.TokenizeAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Invoking(() => _engine.DetokenizeAsync(null!, Guid.CreateVersion7(), UserRole.Operator))
            .Should().ThrowAsync<ArgumentNullException>();
    }
}
