using System.Diagnostics;
using Mascoro.Core.Domain;
using Mascoro.Infrastructure.Detection;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Detection;

/// <summary>Verhalten der Erkennung jenseits der Trefferquote: Verträge, Tarnversuche, Grenzen, Fail-Closed.</summary>
public sealed class DetectionEngineTests
{
    private static Document Doc(string text, params Entity[] entities) =>
        new(Guid.CreateVersion7(), "/test/dokument.txt", text, entities);

    private static async Task<Document> Both(Document doc) =>
        await new DvgwEngine().DetectDvgwEntitiesAsync(await new DsgvoEngine().DetectEntitiesAsync(doc));

    [Fact]
    public async Task Document_identity_and_text_are_kept_and_entities_point_exactly_at_the_text()
    {
        var doc = Doc("Prüfer Hans Müller, Tel. 0231 9876-543, Betriebsdruck 4 bar, IBAN DE89 3704 0044 0532 0130 00.");

        var result = await Both(doc);

        result.Id.Should().Be(doc.Id);
        result.FilePath.Should().Be(doc.FilePath);
        result.RawText.Should().BeSameAs(doc.RawText);
        result.Entities.Should().NotBeEmpty();
        result.Entities.Should().BeInAscendingOrder(e => e.StartIndex);
        result.Entities.Should().OnlyContain(e => doc.RawText.Substring(e.StartIndex, e.EndIndex - e.StartIndex) == e.OriginalValue);
        result.Entities.Zip(result.Entities.Skip(1)).Should().OnlyContain(p => p.First.EndIndex <= p.Second.StartIndex,
            "überlappende Fundstellen würden beim Ersetzen Text zerstören");
    }

    [Fact]
    public async Task Entities_found_earlier_are_kept()
    {
        var earlier = new Entity(EntityType.Person, 0, 4, "Kurt");
        var doc = Doc("Kurt prüfte die Anlage bei 4 bar.", earlier);

        var result = await Both(doc);

        result.Entities.Should().Contain(earlier);
        result.Entities.Should().Contain(e => e.Type == EntityType.PressureValue);
    }

    [Fact]
    public async Task Invalid_IBAN_checksum_is_not_reported_as_IBAN()
    {
        var result = await new DsgvoEngine().DetectEntitiesAsync(Doc("Konto DE89 3704 0044 0532 0130 01 prüfen."));

        result.Entities.Should().NotContain(e => e.Type == EntityType.Iban);
    }

    [Theory]
    [InlineData("Der Druck wird in Pascal angegeben.", null)]
    [InlineData("Ansprechpartner: Herr Pascal Brehm", "Pascal Brehm")]
    public async Task Pascal_counts_as_a_name_only_with_further_evidence(string text, string? expected)
    {
        // Gefunden mit Prüfkatalog 3 (Phase 8): Vorname und Druckeinheit zugleich — wie „Frank“ nur mit Anrede/Nachname.
        var result = await new DsgvoEngine().DetectEntitiesAsync(Doc(text));

        var persons = result.Entities.Where(e => e.Type == EntityType.Person).Select(e => e.OriginalValue);
        if (expected is null)
            persons.Should().BeEmpty();
        else
            persons.Should().Contain(v => v.Contains(expected));
    }

    [Theory]
    [InlineData("IBAN DES89 3704 0044 0532 0130 00 bis zum 31.01.2027.", "DES89 3704 0044 0532 0130 00")] // echter Tesseract-Lesefehler
    [InlineData("IBAN: DE89 37O4 0044 0532 0l30 00", "DE89 37O4 0044 0532 0l30 00")]                    // O statt 0, l statt 1
    [InlineData("Bankverbindung DE89370400440532013001.", "DE89370400440532013001")]                       // falsche Prüfziffer
    public async Task Labelled_IBAN_is_protected_even_when_a_scan_misread_one_character(string text, string expected)
    {
        // Ein einziges falsch gelesenes Zeichen zerstört die Prüfsumme — die IBAN darf trotzdem nicht durchrutschen.
        var result = await new DsgvoEngine().DetectEntitiesAsync(Doc(text));

        result.Entities.Should().Contain(e => e.Type == EntityType.Iban && e.OriginalValue == expected);
    }

    [Theory]
    [InlineData("Die IBAN-Prüfung wurde bestanden.")]
    [InlineData("IBAN folgt per Post.")]
    [InlineData("IBAN DE89 fehlt noch.")]
    public async Task Iban_label_without_an_account_number_is_not_a_finding(string text)
    {
        var result = await new DsgvoEngine().DetectEntitiesAsync(Doc(text));

        result.Entities.Should().NotContain(e => e.Type == EntityType.Iban);
    }

    [Fact]
    public async Task Name_found_once_is_also_found_where_it_appears_alone_later()
    {
        // „Wennekamp“ steht in keiner Namensliste — nur die Folgeerwähnung kann den zweiten Treffer liefern.
        var text = "Frau Petra Wennekamp leitete die Begehung. Wennekamp bestätigte das Ergebnis.";

        var result = await new DsgvoEngine().DetectEntitiesAsync(Doc(text));

        result.Entities.Where(e => e.Type == EntityType.Person).Select(e => e.OriginalValue)
            .Should().Contain(v => v.Contains("Petra Wennekamp")).And.Contain("Wennekamp");
        result.Entities.Count(e => e.Type == EntityType.Person).Should().Be(2);
    }

    [Theory]
    [InlineData("max​.mueller@firma.de", EntityType.Email)]         // unsichtbares Leerzeichen
    [InlineData("h.mueller@stadt­werke.de", EntityType.Email)]      // weiches Trennzeichen
    [InlineData("Tel. 0231 9876 543", EntityType.Phone)]       // geschütztes Leerzeichen
    [InlineData("IBAN DE89 3704 0044 0532 0130 00", EntityType.Iban)]
    [InlineData("Herr Hans‍ Müller", EntityType.Person)]
    public async Task Invisible_characters_do_not_hide_personal_data(string text, EntityType type)
    {
        var result = await new DsgvoEngine().DetectEntitiesAsync(Doc(text));

        var found = result.Entities.Should().Contain(e => e.Type == type).Which;
        text[found.StartIndex..found.EndIndex].Should().Be(found.OriginalValue,
            "die Position zeigt auf den Originaltext inklusive der unsichtbaren Zeichen");
    }

    [Fact]
    public async Task Full_width_or_lookalike_at_sign_does_not_hide_an_email()
    {
        var result = await new DsgvoEngine().DetectEntitiesAsync(Doc("Kontakt: hans.mueller＠stadtwerke.de"));

        result.Entities.Should().Contain(e => e.Type == EntityType.Email);
    }

    [Fact]
    public async Task Cancellation_is_honoured()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var dsgvo = () => new DsgvoEngine().DetectEntitiesAsync(Doc("Hans Müller"), cts.Token);
        var dvgw = () => new DvgwEngine().DetectDvgwEntitiesAsync(Doc("4 bar"), cts.Token);

        await dsgvo.Should().ThrowAsync<OperationCanceledException>();
        await dvgw.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Null_document_is_rejected()
    {
        await ((Func<Task>)(() => new DsgvoEngine().DetectEntitiesAsync(null!))).Should().ThrowAsync<ArgumentNullException>();
        await ((Func<Task>)(() => new DvgwEngine().DetectDvgwEntitiesAsync(null!))).Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task Large_documents_are_processed_in_reasonable_time()
    {
        // ~2 MB realistischer Text (ca. 600 Seiten) — Schutz vor Überlastung (threat-model D-02).
        var block = string.Join("\n", DsgvoCatalog.Samples.Concat(DvgwCatalog.Samples).Select(s => AnnotatedText.Parse(s).Text));
        var text = string.Concat(Enumerable.Repeat(block + "\n", 2_000_000 / block.Length + 1));
        var sw = Stopwatch.StartNew();

        var result = await Both(Doc(text));

        sw.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(60));
        result.Entities.Count.Should().BeGreaterThan(1000);
    }

    [Theory]
    [InlineData('a')]
    [InlineData('@')]
    [InlineData('1')]
    [InlineData('.')]
    [InlineData(' ')]
    public async Task Pathological_input_does_not_hang(char c)
    {
        // Präparierte Eingaben gegen langsame Muster („ReDoS“): 200 000 gleiche Zeichen.
        var text = "Herr " + new string(c, 200_000) + "@x.de";
        var sw = Stopwatch.StartNew();

        await Both(Doc(text));

        sw.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void Ruleset_version_is_reported_for_the_audit_log()
    {
        new DvgwEngine().ActiveRulesetVersion.Should().NotBeNullOrWhiteSpace().And.Contain("DVGW");
    }

    [Fact]
    public async Task Customer_number_is_a_category_of_its_own()
    {
        var result = await new DsgvoEngine().DetectEntitiesAsync(Doc("Kundennummer: 100234567"));

        result.Entities.Should().ContainSingle(e => e.Type == EntityType.CustomerNumber && e.OriginalValue == "100234567");
    }

    [Theory]
    [InlineData("Termin am 03.02.2025 vor Ort.")]
    [InlineData("Stand: 01.10.2026")]
    [InlineData("vom 09.12.25")]
    public async Task Dates_with_leading_zero_are_not_phone_numbers(string text)
    {
        // libphonenumber hält „03.02.2025“ für eine gültige Berliner Nummer (0302 …).
        var result = await new DsgvoEngine().DetectEntitiesAsync(Doc(text));

        result.Entities.Should().NotContain(e => e.Type == EntityType.Phone);
    }

    [Fact]
    public async Task Salutation_abbreviations_in_lists_are_not_names_themselves()
    {
        var text = "Teilnehmer: Hr. Pfeiffer, Fr. Dr. Sandmann und Herr Albers";

        var result = await new DsgvoEngine().DetectEntitiesAsync(Doc(text));

        var names = result.Entities.Where(e => e.Type == EntityType.Person).Select(e => e.OriginalValue).ToList();
        names.Should().Contain("Pfeiffer").And.Contain(n => n.Contains("Sandmann")).And.Contain(n => n.Contains("Albers"));
        names.Should().NotContain(n => n == "Hr" || n == "Fr" || n.StartsWith("Hr") || n.StartsWith("Fr."));
    }
}
