using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Security.Attacks;
using Mascoro.Security.Tokens;
using FluentAssertions;

namespace Mascoro.Security.Tests.Attacks;

/// <summary>
/// Red-Team (Masterplan „Attack Simulator“): Das System greift seine eigene Anonymisierung an —
/// Reidentifikation, Kontext, Standort, Betreiber. Abnahme: Risikoscore wird berechnet.
/// </summary>
public sealed class AttackSimulatorTests
{
    private const string Token1 = "[Person 1 · K7Q2]";
    private const string Token2 = "[Leckrate 1 · K7Q2]";

    private static Document Doc(string text) => new(Guid.CreateVersion7(), "/anonym.txt", text, []);

    private static async Task<RiskScore> Simulate(string text, Action<FakeEngines>? setup = null)
    {
        var engines = new FakeEngines();
        setup?.Invoke(engines);
        return await new AttackSimulator(engines, engines, engines).SimulateAsync(Doc(text));
    }

    private static IEnumerable<string> PatternIds(RiskScore score) => score.Findings.Select(f => f.Split(' ')[0]);

    [Fact]
    public async Task Exact_placeholder_with_package_label_counts_as_protected()
    {
        // Phase 15e: Pakete bringen eigene Bezeichnungen („Aktenzeichen“). Exakt so erzeugt nur Mascoro sie — Dokumente, die schon
        // Platzhalter enthalten, weist das Schützen vorher ab.
        PatternIds(await Simulate("Akte [Aktenzeichen 1 · K7Q2] geprüft.")).Should().NotContain("RE-08");
    }

    // ── Katalog der Angriffsmuster ──────────────────────────────────────────────────────────────────────

    [Fact]
    public void At_least_20_attack_patterns_cover_all_four_masterplan_categories()
    {
        var patterns = AttackSimulator.Patterns;

        patterns.Should().HaveCountGreaterThanOrEqualTo(20);
        new AttackSimulator(new FakeEngines(), new FakeEngines(), new FakeEngines()).AttackPatternCount.Should().Be(patterns.Count);
        patterns.Select(p => p.Id).Should().OnlyHaveUniqueItems();
        patterns.Select(p => p.Category).Distinct().Should().BeEquivalentTo(Enum.GetValues<AttackCategory>());
        patterns.Should().OnlyContain(p => p.Weight > 0 && p.Weight <= 1);
        // Jedes Muster prüft eine Bedrohung aus docs/threat-model.md.
        patterns.Should().OnlyContain(p => new[] { "I-01", "I-05", "I-06", "T-02" }.Contains(p.Stride));
    }

    // ── Score ───────────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Cleanly_anonymised_document_has_no_risk()
    {
        var score = await Simulate($"Prüfer {Token1} maß an Station {Token2} den Eingangsdruck gemäß DVGW G 260.");

        score.Value.Should().Be(0);
        score.Findings.Should().BeEmpty();
        score.IsAcceptableForMode(RiskScore.CriticalInfrastructureThreshold).Should().BeTrue();
    }

    [Fact]
    public async Task Overlooked_name_makes_the_document_unacceptable_in_every_mode()
    {
        var score = await Simulate($"Prüfer {Token1}, Rückfragen an Petra Wollny.", e => e.Rules.Add((EntityType.Person, "Petra Wollny")));

        score.Value.Should().BeGreaterThanOrEqualTo(0.9);
        PatternIds(score).Should().Contain("RE-01");
        score.IsAcceptableForMode(RiskScore.StandardThreshold).Should().BeFalse();
    }

    [Fact]
    public async Task Findings_never_contain_the_leaked_text()
    {
        // Befunde landen im Audit-Log und in der Oberfläche — dort darf der übersehene Wert nicht stehen.
        var score = await Simulate("Rückfragen an Petra Wollny, petra@stadtwerke-luegde.de", e =>
        {
            e.Rules.Add((EntityType.Person, "Petra Wollny"));
            e.Rules.Add((EntityType.Email, "petra@stadtwerke-luegde.de"));
        });

        score.Findings.Should().NotBeEmpty().And.OnlyContain(f => !f.Contains("Wollny") && !f.Contains("luegde"));
    }

    [Fact]
    public async Task Each_finding_has_a_machine_readable_location_for_redaction()
    {
        // Für das Nachschwärzen (Phase 10): Wo genau im angegriffenen Text steht der Treffer?
        const string text = "Rückfragen an Petra Wollny an der B 51.";
        var score = await Simulate(text, e => e.Rules.Add((EntityType.Person, "Petra Wollny")));

        score.Locations.Should().HaveCount(score.Findings.Count);
        score.Locations.Select(l => (l.PatternId, text[l.StartIndex..l.EndIndex]))
            .Should().BeEquivalentTo([("RE-01", "Petra Wollny"), ("ST-05", "B 51")]);
    }

    [Fact]
    public async Task Several_findings_add_up_but_never_exceed_one()
    {
        var one = await Simulate("an der B 51", null);
        var two = await Simulate("an der B 51 und der A 1", null);

        two.Value.Should().BeGreaterThan(one.Value);
        two.Value.Should().BeApproximately(1 - (1 - one.Value) * (1 - one.Value), 1e-4);
        two.Value.Should().BeLessThanOrEqualTo(1);
    }

    // ── Engines: was die Erkennung im fertigen Dokument noch findet ─────────────────────────────────────

    [Theory]
    [InlineData(EntityType.Person, "RE-01")]
    [InlineData(EntityType.Phone, "RE-03")]
    [InlineData(EntityType.Iban, "RE-04")]
    [InlineData(EntityType.CustomerNumber, "RE-05")]
    [InlineData(EntityType.DateOfBirth, "RE-06")]
    [InlineData(EntityType.GeoCoordinate, "ST-01")]
    [InlineData(EntityType.Address, "ST-02")]
    [InlineData(EntityType.CadastralRef, "ST-03")]
    [InlineData(EntityType.StationId, "BT-01")]
    [InlineData(EntityType.OperatorId, "BT-02")]
    [InlineData(EntityType.PressureValue, "BT-03")]
    public async Task Leftover_detections_are_attributed_to_their_attack_pattern(EntityType type, string pattern)
    {
        PatternIds(await Simulate("Wert: XYZ-123 bleibt stehen.", e => e.Rules.Add((type, "XYZ-123")))).Should().Contain(pattern);
    }

    [Fact]
    public async Task Names_only_the_ai_finds_are_a_separate_attack()
    {
        PatternIds(await Simulate("Gestern war Kazimierz Wróblewski da.", e => e.AiPersons.Add("Kazimierz Wróblewski"))).Should().Contain("RE-02");
    }

    [Theory]
    [InlineData(PrivacyRiskKind.RoleWithPlace, "KX-01")]
    [InlineData(PrivacyRiskKind.SpecialCategory, "KX-02")]
    [InlineData(PrivacyRiskKind.Location, "ST-04")]
    [InlineData(PrivacyRiskKind.Organisation, "BT-04")]
    public async Task Semantic_risks_become_attacks(PrivacyRiskKind kind, string pattern)
    {
        PatternIds(await Simulate("Hinweis: Musterwort im Text.", e => e.Risks.Add((kind, "Musterwort")))).Should().Contain(pattern);
    }

    [Fact]
    public async Task Detections_inside_placeholders_are_ignored()
    {
        // Platzhalter enthalten Ziffern und Buchstaben — Treffer darin sind kein Leck.
        var inside = Token1.Substring(1, 10);

        (await Simulate($"Prüfer {Token1}.", e => e.Rules.Add((EntityType.Phone, inside)))).Value.Should().Be(0);
    }

    [Fact]
    public async Task Engines_see_the_placeholders_as_already_protected()
    {
        var engines = new FakeEngines();

        await new AttackSimulator(engines, engines, engines).SimulateAsync(Doc($"Prüfer {Token1} und {Token2}."));

        // Regel-Engines sehen den Platzhalter, die KI das Wort „Platzhalter“ — geschützt ist die Stelle für alle.
        engines.Seen.Should().NotBeEmpty().And.OnlyContain(d => d.Entities.Count(e => e.Type == EntityType.Unknown) == 2);
        engines.Seen.Except(engines.SemanticSeen).Should().NotBeEmpty()
            .And.OnlyContain(d => d.Entities.Count(e => e.OriginalValue.StartsWith('[')) == 2);
    }

    [Fact]
    public async Task Ai_reads_placeholders_as_a_plain_word_with_unchanged_positions()
    {
        // Gefunden in Phase 10: Zeichensalat „PV::01a2…“ (damaliges Format) verwirrt das Modell — es hielt das Nachbarwort „Leckrate“ für eine Organisation.
        var engines = new FakeEngines();
        var text = $"Ansprechpartner: Herr {Token1}, Leckrate {Token2}.";

        await new AttackSimulator(engines, engines, engines).SimulateAsync(Doc(text));

        engines.SemanticSeen.Should().HaveCount(2).And.OnlyContain(d =>
            d.RawText.Length == text.Length && !d.RawText.Contains("Mascoro") && d.RawText.Contains("Herr Platzhalter ")
            && d.Entities.All(e => d.RawText.Substring(e.StartIndex, e.EndIndex - e.StartIndex) == e.OriginalValue));
    }

    [Fact]
    public async Task Readable_placeholders_do_not_raise_the_risk()
    {
        // Phase 15b: Bezeichnung + Nummer + Code sind lesbar — sie dürfen weder als Name, Ziffernfolge noch als Rest zählen.
        var risk = await Simulate($"Prüfer {Token1} meldet an [Station 3 · K7Q2] mit [Druckwert 12 · K7Q2] und [Geschützte Stelle 2 · K7Q2].");

        risk.Value.Should().Be(0);
        risk.IsAcceptableForMode(RiskScore.CriticalInfrastructureThreshold).Should().BeTrue("auch im strengsten Modus");
    }

    // ── Eigene Angriffe (Muster, die keine Erkennungs-Engine abdeckt) ───────────────────────────────────

    [Theory]
    [InlineData("Mail an max [at] stadtwerke-luegde [punkt] de", "RE-07")]
    [InlineData("Antwort an m.mustermann (at) gwv-sued.de bitte", "RE-07")]
    [InlineData("Siehe [Person 1 · K7 (beschädigt)", "RE-08")]
    [InlineData("Siehe [Persona 1 · K7Q].", "RE-08")]   // seit 15e: exakt „[Persona 1 · K7Q2]“ wäre eine Paket-Bezeichnung
    [InlineData("Siehe person 1 · k7q2.", "RE-08")]
    [InlineData("Konto 1234 5678 9012 3456 belasten", "RE-09")]
    [InlineData("Sie ist die einzige Mieterin im Haus.", "KX-03")]
    [InlineData("Gasgeruch gemeldet um 14:37 Uhr.", "KX-04")]
    [InlineData("Sperrandrohung wegen Zahlungsrückstand.", "KX-06")]
    [InlineData("Leck an der B 51 Richtung Norden.", "ST-05")]
    [InlineData("Schaden bei Leitungs-km 12,4 festgestellt.", "ST-06")]
    [InlineData("Infos unter www.stadtwerke-luegde.de abrufbar.", "BT-05")]
    [InlineData("Wir versorgen 185 Hausanschlüsse in Bayern.", "BT-06")]
    [InlineData("Betreiber einer Gasdruckreglerstation mit 185 Anschlüssen in Bayern", "BT-06")]   // threat-model Szenario D
    [InlineData("Netz mit 12.000 Einwohnern im Landkreis", "BT-06")]
    public async Task Own_attacks_find_what_the_detection_engines_do_not_look_for(string text, string pattern)
    {
        PatternIds(await Simulate(text)).Should().Contain(pattern);
    }

    [Theory]
    [InlineData("Arbeiten gemäß DVGW G 260 und W 400-1.")]               // Regelwerke sind öffentlich
    [InlineData("Weitere Infos unter www.dvgw.de.")]                     // öffentliche Stelle
    [InlineData("Termin am Montag um 14 Uhr.")]                          // keine minutengenaue Zeit
    [InlineData("Wir versorgen 185 Hausanschlüsse.")]                    // Größe ohne Region verrät niemanden
    [InlineData("Der Druck betrug 4 bar, der Durchmesser DN 150.")]
    [InlineData("Der einzige Unterschied ist die Dichtung.")]            // „einzige“ ohne Person
    public async Task Harmless_text_is_no_attack_success(string text)
    {
        (await Simulate(text)).Findings.Should().BeEmpty();
    }

    [Fact]
    public async Task Several_harmless_details_together_are_a_combination_risk()
    {
        // Wie Postleitzahl + Geburtsdatum + Geschlecht: einzeln harmlos, zusammen eindeutig.
        var score = await Simulate("Die 81 Jahre alte Witwe meldete um 14:37 Uhr Gasgeruch an der B 51.");

        PatternIds(score).Should().Contain("KX-05");
    }

    [Fact]
    public async Task Two_harmless_details_are_no_combination_yet()
    {
        PatternIds(await Simulate("Die 81 Jahre alte Frau rief um 14:37 Uhr an.")).Should().NotContain("KX-05");
    }

    [Fact]
    public async Task Name_found_by_rules_and_ai_counts_once()
    {
        var score = await Simulate("Rückfragen an Petra Wollny.", e =>
        {
            e.Rules.Add((EntityType.Person, "Petra Wollny"));
            e.AiPersons.Add("Petra Wollny");
        });

        PatternIds(score).Should().Equal("RE-01");
    }

    [Fact]
    public async Task One_leaked_value_with_two_labels_counts_once()
    {
        // Regeln melden denselben Wert als Station UND Netzabschnitt — es ist trotzdem nur ein Leck.
        var score = await Simulate("Leitung NORD-7 undicht.", e =>
        {
            e.Rules.Add((EntityType.StationId, "NORD-7"));
            e.Rules.Add((EntityType.NetworkSegment, "NORD-7"));
        });

        score.Findings.Should().ContainSingle();
        score.Value.Should().Be(AttackSimulator.Patterns.Single(p => p.Id == "BT-01").Weight);
    }

    [Fact]
    public async Task Detected_number_is_not_counted_again_as_digit_run()
    {
        var score = await Simulate("IBAN DE89 3704 0044 0532 0130 00 bitte.", e => e.Rules.Add((EntityType.Iban, "DE89 3704 0044 0532 0130 00")));

        PatternIds(score).Should().Equal("RE-04");
    }

    // ── Fail-Closed ─────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Failing_engine_aborts_instead_of_reporting_a_too_low_risk()
    {
        var act = () => Simulate("Text", e => e.Failure = new AnonymizationPipelineException("Modell fehlt"));

        await act.Should().ThrowAsync<AnonymizationPipelineException>();
    }

    [Fact]
    public async Task Cancellation_is_honoured()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var engines = new FakeEngines();

        var act = () => new AttackSimulator(engines, engines, engines).SimulateAsync(Doc("Text"), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
