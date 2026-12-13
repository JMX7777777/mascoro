using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Semantic;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Semantic;

/// <summary>Verhalten der KI-Erkennung mit dem echten Modell (Kategorie „Model“: braucht scripts/download-models).</summary>
[Trait("Category", "Model")]
public sealed class SemanticPrivacyEngineTests
{
    /// <summary>Ein Exemplar für alle Tests — das Laden des Modells dauert.</summary>
    private static readonly SemanticPrivacyEngine Engine = new();

    private static Document Doc(string text, params Entity[] entities) => new(Guid.CreateVersion7(), "/test.txt", text, entities);

    private static async Task<List<(EntityType Type, string Value)>> Analyze(string text, params Entity[] entities) =>
        (await Engine.AnalyzeContextAsync(Doc(text, entities))).Entities.Select(e => (e.Type, e.OriginalValue)).ToList();

    [Fact]
    public async Task Disposing_during_an_analysis_lets_it_finish_instead_of_freeing_the_model_under_it()
    {
        // Beim Beenden des Programms gibt der Container die KI frei — womöglich, während eine Analyse noch rechnet.
        // Die native Sitzung darf dann erst nach der letzten Rechnung freigegeben werden, sonst stürzt der Prozess ab.
        var engine = new SemanticPrivacyEngine();
        await engine.AnalyzeContextAsync(Doc("Kazimierz Wróblewski"));   // Modell laden
        var text = string.Join(" ", Enumerable.Repeat("Gestern hat Kazimierz Wróblewski die Anlage abgenommen.", 120));

        var running = engine.AnalyzeContextAsync(Doc(text));
        await Task.Delay(30);
        engine.Dispose();
        var result = await running;

        result.Entities.Should().Contain(e => e.OriginalValue == "Kazimierz Wróblewski");
        var later = () => engine.AnalyzeContextAsync(Doc("Kazimierz Wróblewski"));
        await later.Should().ThrowAsync<ObjectDisposedException>("nach dem Freigeben beginnt keine neue Analyse");
    }

    [Theory]
    [InlineData("Gestern hat Kazimierz Wróblewski die Anlage abgenommen.", "Kazimierz Wróblewski")]
    [InlineData("Das Protokoll wurde von Annegret Schulze-Bremer gegengezeichnet.", "Annegret Schulze-Bremer")]
    [InlineData("Wie mit Oluwaseun Adeyemi besprochen, verschieben wir den Termin.", "Oluwaseun Adeyemi")]
    public async Task Names_without_any_keyword_are_found(string text, string name)
    {
        // Genau das schaffen die Regeln aus Phase 5 nicht: Name ohne „Herr“, „Kunde:“ o. Ä. und nicht im Namensverzeichnis.
        (await Analyze(text)).Should().Contain((EntityType.Person, name));
    }

    [Theory]
    [InlineData("Der Regler wurde auf 4,2 bar eingestellt und die Station anschließend geprüft.")]
    [InlineData("Bitte prüfen Sie die Dichtheit der Hausanschlussleitung vor der Inbetriebnahme.")]
    [InlineData("Die Arbeiten erfolgen gemäß DVGW-Arbeitsblatt G 459-1 und G 600.")]
    public async Task Technical_text_without_people_stays_untouched(string text)
    {
        (await Analyze(text)).Should().NotContain(e => e.Type == EntityType.Person);
    }

    [Fact]
    public async Task Findings_of_the_rules_are_kept_and_only_extended()
    {
        const string text = "Rückruf an Petra Wennekamp, Telefon 0251 1234567.";
        var phone = new Entity(EntityType.Phone, text.IndexOf("0251"), text.IndexOf("0251") + 12, "0251 1234567");
        var surname = new Entity(EntityType.Person, text.IndexOf("Wennekamp"), text.IndexOf("Wennekamp") + 9, "Wennekamp");

        var result = await Analyze(text, phone, surname);

        result.Should().Contain((EntityType.Phone, "0251 1234567"));
        result.Should().Contain((EntityType.Person, "Petra Wennekamp"), "die längere Fundstelle schützt mehr");
        result.Should().NotContain((EntityType.Person, "Wennekamp"));
    }

    [Fact]
    public async Task Name_far_beyond_the_model_window_is_still_found()
    {
        var filler = string.Concat(Enumerable.Repeat("Die Station wurde gemäß Prüfplan kontrolliert und dokumentiert. ", 120));
        var text = filler + "Verantwortlich: Kazimierz Wróblewski." + filler;

        (await Analyze(text)).Should().Contain((EntityType.Person, "Kazimierz Wróblewski"));
    }

    [Fact]
    public async Task Twenty_pages_are_analysed_within_a_minute()
    {
        // ≈ 20 Seiten Betriebsbericht (≈ 60.000 Zeichen) — auch ein langsamer Bürorechner muss das schaffen.
        var page = string.Concat(Enumerable.Range(0, 30).Select(i =>
            $"Am {i + 1}. Tag prüfte Kazimierz Wróblewski die Station Nordtor; der Eingangsdruck lag bei 4,{i % 10} bar. "));
        var text = string.Concat(Enumerable.Repeat(page, 20));
        await Analyze("Aufwärmen");

        // Eine Seite als Maßstab dieses Rechners (Mittelwert aus drei Läufen). Je Lauf ein anderer Text: denselben Text
        // rechnet das Modell seit Phase 19 nur einmal.
        var onePage = TimeSpan.Zero;
        for (var i = 0; i < 3; i++)
            onePage += await Measure(page + new string('.', i + 1));
        onePage /= 3;

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = await Analyze(text);
        watch.Stop();

        var ratio = watch.Elapsed / onePage;
        Console.WriteLine($"KI-Erkennung {text.Length:N0} Zeichen: {watch.Elapsed.TotalSeconds:F1} s, eine Seite {onePage.TotalSeconds:F2} s, Faktor {ratio:F1}");
        result.Count(e => e.Type == EntityType.Person).Should().Be(600);

        // Unabhängig von der Rechnergeschwindigkeit: 20 Seiten dauern etwa 20-mal so lange wie eine — wächst die Zeit
        // stärker als die Textlänge, wird ein langes Dokument unbenutzbar.
        ratio.Should().BeLessThan(MaximumTwentyPageFactor, "die Rechenzeit muss mit der Textlänge gleichmäßig wachsen");

        // Die Zusage „auf einem Bürorechner unter einer Minute“ gilt auf einem eigenen Rechner. Gemeinsam genutzte
        // Testrechner (GitHub Actions) sind zeitweise mehrfach langsamer (Mac 2026-12-13: 68 s, sonst ≈ 20 s) — dort nur Hängen ausschließen.
        var sharedRunner = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";
        watch.Elapsed.Should().BeLessThan(sharedRunner ? TimeSpan.FromMinutes(5) : TimeSpan.FromMinutes(1));
    }

    /// <summary>20 Seiten dürfen höchstens so viel länger dauern als eine (Faktor ≈ 20 bei gleichmäßigem Wachstum, gemessen 22,6; Spielraum für schwankende Last — quadratisches Wachstum gäbe ≈ 400).</summary>
    private const double MaximumTwentyPageFactor = 60;

    private static async Task<TimeSpan> Measure(string text)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        await Analyze(text);
        return watch.Elapsed;
    }

    [Fact]
    public void Model_version_names_model_and_checksum_for_the_audit_log()
    {
        Engine.ModelVersion.Should().Contain("ner-hrl").And.Contain("5b6513984");
        Engine.IsAvailable.Should().BeTrue();
    }

    [Fact]
    public async Task Cancelled_analysis_throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => Engine.AnalyzeContextAsync(Doc("Kazimierz Wróblewski"), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}

/// <summary>Fail-Closed ohne (gültiges) Modell — läuft auch ohne heruntergeladenes Modell.</summary>
public sealed class SemanticPrivacyEngineWithoutModelTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mascoro-nomodel-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static Document Doc() => new(Guid.CreateVersion7(), "/test.txt", "Kazimierz Wróblewski", []);

    [Fact]
    public async Task Missing_model_is_reported_and_analysis_refuses_instead_of_silently_skipping()
    {
        using var engine = new SemanticPrivacyEngine(new SemanticOptions { ModelDirectory = _directory });

        engine.IsAvailable.Should().BeFalse();
        var act = () => engine.AnalyzeContextAsync(Doc());
        await act.Should().ThrowAsync<AnonymizationPipelineException>().WithMessage("*nicht installiert*");
    }

    [Fact]
    public async Task Tampered_model_is_refused()
    {
        foreach (var (name, _) in NerModelFiles.Manifest)
            await File.WriteAllTextAsync(Path.Combine(_directory, name), "untergeschoben");
        using var engine = new SemanticPrivacyEngine(new SemanticOptions { ModelDirectory = _directory });

        var act = () => engine.AnalyzeContextAsync(Doc());

        await act.Should().ThrowAsync<AnonymizationPipelineException>().WithMessage("*verändert*");
    }

    [Fact]
    public void Options_reject_relative_model_folder_and_nonsensical_thresholds()
    {
        ((Action)(() => _ = new SemanticOptions { ModelDirectory = "models" })).Should().Throw<ArgumentException>();
        ((Action)(() => _ = new SemanticOptions { PersonThreshold = 0f })).Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => _ = new SemanticOptions { PersonThreshold = 1.1f })).Should().Throw<ArgumentOutOfRangeException>();
    }
}
