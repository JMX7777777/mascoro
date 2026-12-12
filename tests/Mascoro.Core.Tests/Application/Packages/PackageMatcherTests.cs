using FluentAssertions;
using Mascoro.Application.Packages;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Xunit;

namespace Mascoro.Core.Tests.Application.Packages;

/// <summary>Phase 15e: Paket-Einträge finden — Wörter und Muster, mit Bezeichnung, Hinweiswörtern, „nie schützen“ und Zeitlimit.</summary>
public sealed class PackageMatcherTests
{
    private static Document Doc(string text, params Entity[] entities) => new(Guid.CreateVersion7(), "x.txt", text, entities);

    private static DetectionPackage Package(params PackageEntry[] entries) => new("test", "Test", "1", "", entries, []);

    private static IEnumerable<(string Value, string? Label)> Found(Document result) =>
        result.Entities.Select(e => (result.RawText[e.StartIndex..e.EndIndex], e.Label));

    [Fact]
    public void Default_time_limit_leaves_room_for_the_first_run_on_a_busy_computer()
    {
        // Phase 15f, gefunden unter Linux: Beim ersten Treffer baut .NET den Automaten des Musters auf. Auf einem ausgelasteten
        // Rechner dauerte das mehr als 100 ms → „zu kompliziert“, Schützen bricht grundlos ab. NonBacktracking ist ohnehin linear;
        // das Zeitlimit ist nur die zweite Sicherung.
        PackageMatcher.DefaultPatternTimeout.Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Words_are_found_with_their_label()
    {
        var result = PackageMatcher.Apply(Doc("Projekt sonnenhof startet. Sonnenhofs Dach."), [Package(PackageEntry.Words("Projekt", "Sonnenhof"))]);

        Found(result).Should().Equal(("sonnenhof", "Projekt"), ("Sonnenhofs", "Projekt"));
        result.Entities.Should().OnlyContain(e => e.Type == EntityType.Unknown);
    }

    [Fact]
    public void Patterns_are_found_with_their_label()
    {
        var result = PackageMatcher.Apply(Doc("Akte 2 O 123/24 und 5 C 88/25."), [BuiltInPackages.LawFirm]);

        Found(result).Should().Equal(("2 O 123/24", "Aktenzeichen"), ("5 C 88/25", "Aktenzeichen"));
    }

    [Fact]
    public void Built_in_labels_are_english_when_asked()
    {
        // Phase 16: mitgelieferte Pakete bringen eine englische Bezeichnung mit; eingespielte Pakete heißen, wie sie heißen.
        var result = PackageMatcher.Apply(Doc("Akte 2 O 123/24, Nr. A123456789, Mandant M-123456."),
            [BuiltInPackages.LawFirm, BuiltInPackages.Practice, Package(PackageEntry.ForPattern("Mandant", @"M-\d{6}"))], english: true);

        Found(result).Should().Contain(("2 O 123/24", "Case number")).And.Contain(("A123456789", "Health-insurance number"))
            .And.Contain(("M-123456", "Mandant"));
        BuiltInPackages.All.SelectMany(p => p.Entries).Should().OnlyContain(e => e.EnglishLabel != null);
    }

    [Fact]
    public void Hints_are_required_when_given()
    {
        var package = Package(PackageEntry.ForPattern("Mandant", @"M-\d{6}", "Mandant"));

        var result = PackageMatcher.Apply(Doc("Mandant: M-123456. Artikel M-654321 ist ein Ersatzteil."), [package]);

        Found(result).Should().Equal(("M-123456", "Mandant"));
    }

    [Fact]
    public void Existing_findings_are_never_cut()
    {
        const string text = "Petra M-123456 Wennekamp";
        var person = new Entity(EntityType.Person, 0, text.Length, text);

        var result = PackageMatcher.Apply(Doc(text, person), [Package(PackageEntry.ForPattern("Mandant", @"M-\d{6}"))]);

        result.Entities.Should().Equal(person);
    }

    [Fact]
    public void Never_redact_keeps_abbreviation_with_number_but_only_for_package_matches()
    {
        // „G 491“ ist ein Regelwerk; ohne Nummer gilt das Kürzel nichts. Grundschutz (Person) bleibt unberührt.
        const string text = "Nach G 491 prüfen. Kennung G-4711. Prüfer G 491 Huber.";
        var person = new Entity(EntityType.Person, text.IndexOf("Huber", StringComparison.Ordinal), text.Length - 1, "Huber");
        var package = new DetectionPackage("test", "Test", "1", "", [PackageEntry.ForPattern("Kennung", @"G[ -]\d{3,4}")], ["G"]);

        var result = PackageMatcher.Apply(Doc(text, person), [package]);

        Found(result).Should().Equal(("G-4711", "Kennung"), ("Huber", null));
    }

    [Fact]
    public void Never_redact_also_spares_words()
    {
        var package = new DetectionPackage("test", "Test", "1", "", [PackageEntry.Words("Norm", "DIN 1988")], ["DIN"]);

        PackageMatcher.Apply(Doc("Gemäß DIN 1988 gebaut."), [package]).Entities.Should().BeEmpty();
    }

    [Fact]
    public void Several_packages_work_together()
    {
        var result = PackageMatcher.Apply(Doc("A123456789 in Akte 2 O 123/24"), [BuiltInPackages.LawFirm, BuiltInPackages.Practice]);

        Found(result).Should().BeEquivalentTo([("A123456789", "Versichertennummer"), ("2 O 123/24", "Aktenzeichen")]);
    }

    [Fact]
    public void Too_slow_pattern_aborts_with_package_name()
    {
        // Unter NonBacktracking linear — die Grenze wird hier künstlich klein gesetzt, damit der Abbruchweg geprüft ist.
        var package = new DetectionPackage("langsam", "Langsames Paket", "1", "", [PackageEntry.ForPattern("Nummer", @"(\d+\s?)+X")], []);
        var text = string.Concat(Enumerable.Repeat("1 2 3 4 5 6 7 8 9 ", 200_000));

        var act = () => PackageMatcher.Apply(Doc(text), [package], TimeSpan.FromTicks(1));

        act.Should().Throw<AnonymizationPipelineException>().WithMessage("*„Langsames Paket“ ist zu kompliziert*");
    }

    [Fact]
    public void Without_packages_document_is_unchanged()
    {
        var doc = Doc("nichts");

        PackageMatcher.Apply(doc, []).Should().BeSameAs(doc);
    }
}
