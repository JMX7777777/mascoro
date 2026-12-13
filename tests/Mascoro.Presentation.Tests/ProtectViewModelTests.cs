using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using FluentAssertions;

namespace Mascoro.Presentation.Tests;

/// <summary>
/// Schützen in 3 Schritten (Phase 15c, vorher „Anonymisieren“): Datei/Text → Prüfen (Markierungen, grüne oder gelbe Karte) →
/// Teilen. Gesperrter Text kommt nie in den Teilen-Schritt oder die Zwischenablage; „auch schützen“ per Klick.
/// </summary>
[Collection(nameof(Mascoro.Presentation.Tests.Texts.LanguageCollection))]
public sealed class ProtectViewModelTests
{
    private const string Petra = "[Person 1 · K7Q2]";
    private readonly FakeAnonymize _useCase = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly ProtectViewModel _vm;
    private int _retrieveOpened;

    public ProtectViewModelTests()
    {
        var session = new FakeSession(new CurrentUser("op.yilmaz", UserRole.Operator), new FakeAuth());
        _vm = new ProtectViewModel(session, _useCase, _dialogs, _dialogs, () => _retrieveOpened++);
    }

    private static RiskScore Risk(double value) => new(value, []);

    private static AnonymizationReleased Released(string text = $"Prüfer {Petra}", int count = 1) =>
        new(Guid.NewGuid(), Risk(0.012), text, count) { Originals = new Dictionary<string, string> { [Petra] = "Petra Wennekamp" } };

    private async Task Choose(string path = "/d/bericht.docx")
    {
        _dialogs.NextFile = path;
        await _vm.ChooseFileCommand.ExecuteAsync(null);
    }

    // ── Sicherheitsstufe ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Modes_are_normal_strict_highest_and_hidden_by_default()
    {
        _vm.Modes.Select(m => (m.Mode, m.Title)).Should().Equal(
            (ProcessingMode.Standard, "Normal"), (ProcessingMode.Extended, "Streng"), (ProcessingMode.CriticalInfrastructure, "Höchste Sicherheit"));
        _vm.SelectedMode.Mode.Should().Be(ProcessingMode.Standard);
        _vm.ShowMoreOptions.Should().BeFalse("die Stufe steht unter „Weitere Optionen“");
        _vm.ModeSummary.Should().Be("Für die meisten Dokumente: höchstens 10 % Chance, die Person zu erraten.");
        _vm.IsHighest.Should().BeFalse();
    }

    [Fact]
    public void Highest_mode_shows_its_limit_and_cannot_be_cleared_silently()
    {
        _vm.SelectedMode = _vm.Modes[2];
        _vm.SelectedMode = null!;

        _vm.SelectedMode.Mode.Should().Be(ProcessingMode.CriticalInfrastructure);
        _vm.ModeSummary.Should().Be("Für besonders schützenswerte Unterlagen: höchstens 1 % Chance, die Person zu erraten.");
        _vm.IsHighest.Should().BeTrue();
    }

    // ── Schritt 1: Datei oder Text ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void Nothing_runs_without_a_file_or_text()
    {
        _vm.Step.Should().Be(ProtectStep.File);
        _vm.RunCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Markers_follow_the_language_of_the_screen()
    {
        // Phase 16: auf Deutsch „[Geburtsdatum 1 · …]“, auf Englisch „[Birth date 1 · …]“.
        _useCase.Results.Enqueue(_ => Released());
        _useCase.Results.Enqueue(_ => Released());
        try
        {
            await Choose();
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.English);
            await Choose();
        }
        finally
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.German);
        }

        _useCase.Requests.Select(r => r.EnglishMarkers).Should().Equal(false, true);
    }

    [Fact]
    public async Task Choosing_a_file_checks_it_at_once()
    {
        _useCase.Results.Enqueue(_ => Released());

        await Choose();

        _vm.FileName.Should().Be("bericht.docx");
        _useCase.Requests.Single().Should().BeEquivalentTo(new { FilePath = "/d/bericht.docx", Mode = ProcessingMode.Standard, PastedText = (string?)null });
        _vm.Step.Should().Be(ProtectStep.Check);
        _vm.RunCommand.CanExecute(null).Should().BeTrue("mit anderer Stufe neu prüfen");
    }

    [Fact]
    public async Task Cancelling_the_file_dialog_keeps_the_previous_file()
    {
        _useCase.Results.Enqueue(_ => Released());
        await Choose();
        _dialogs.NextFile = null;

        await _vm.ChooseFileCommand.ExecuteAsync(null);

        _vm.FileName.Should().Be("bericht.docx");
        _useCase.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task Pasted_text_is_checked_without_a_file()
    {
        _dialogs.Clipboard = "Prüfer Petra Wennekamp";
        _useCase.Results.Enqueue(_ => Released());

        await _vm.PasteTextCommand.ExecuteAsync(null);

        _useCase.Requests.Single().PastedText.Should().Be("Prüfer Petra Wennekamp");
        _vm.FileName.Should().Be("Eingefügter Text");
        _vm.Step.Should().Be(ProtectStep.Check);
    }

    [Fact]
    public async Task Pasted_text_is_named_in_the_language_of_the_screen()
    {
        _dialogs.Clipboard = "Prüfer Petra Wennekamp";
        _useCase.Results.Enqueue(_ => Released());
        try
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.English);
            await _vm.PasteTextCommand.ExecuteAsync(null);
            _vm.FileName.Should().Be("Pasted text");
        }
        finally
        {
            Localization.Apply(Mascoro.Application.Settings.AppLanguages.German);
        }
    }

    [Fact]
    public async Task Empty_clipboard_does_nothing()
    {
        _dialogs.Clipboard = "   ";

        await _vm.PasteTextCommand.ExecuteAsync(null);

        _useCase.Requests.Should().BeEmpty();
        _vm.Error.Should().Be("In der Zwischenablage ist kein Text.");
    }

    [Fact]
    public async Task Dropped_file_is_checked()
    {
        _useCase.Results.Enqueue(_ => Released());

        await _vm.DropFileAsync("/d/gezogen.pdf");

        _useCase.Requests.Single().FilePath.Should().Be("/d/gezogen.pdf");
        _vm.FileName.Should().Be("gezogen.pdf");
    }

    // ── Schritt 2: Prüfen ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Says_when_new_terms_were_learned()
    {
        // Phase 15d: der Bearbeiter soll wissen, dass Mascoro sich seine Markierungen merkt.
        _useCase.Results.Enqueue(_ => Released() with { LearnedCount = 2 });
        await Choose();

        _vm.LearnedNotice.Should().Be("Mascoro erkennt 2 neue Begriffe künftig von selbst.");

        _useCase.Results.Enqueue(_ => Released());
        await _vm.RunCommand.ExecuteAsync(null);

        _vm.LearnedNotice.Should().BeNull();
    }

    [Fact]
    public async Task Walks_file_check_share()
    {
        _useCase.Results.Enqueue(_ => Released($"Prüfer {Petra} und {Petra}", 3));
        await Choose();

        _vm.IsSafe.Should().BeTrue();
        _vm.IsBlocked.Should().BeFalse();
        _vm.SafeSummary.Should().Be("Sicher zum Teilen · 3 Stellen geschützt");
        _vm.Segments.Where(s => s.Label is not null).Select(s => (s.Label, s.Original)).Should().Equal(("Person 1", "Petra Wennekamp"), ("Person 1", "Petra Wennekamp"));
        string.Concat(_vm.Segments.Select(s => s.Text)).Should().Be($"Prüfer {Petra} und {Petra}");

        _vm.ShareCommand.Execute(null);
        _vm.Step.Should().Be(ProtectStep.Share);
        await _vm.CopyCommand.ExecuteAsync(null);
        _dialogs.Clipboard.Should().Be($"Prüfer {Petra} und {Petra}");
        _dialogs.ClipboardSensitive.Should().BeFalse("der geschützte Text enthält keine Originale");

        _vm.GoToRetrieveCommand.Execute(null);
        _retrieveOpened.Should().Be(1);
    }

    [Fact]
    public async Task Blocked_text_can_never_reach_share_or_clipboard()
    {
        _useCase.Results.Enqueue(_ => new AnonymizationBlocked(Guid.NewGuid(), Risk(0.18), $"Vorschau {Petra} in Bayern", ["Bayern", "185 Anschlüsse"]));
        _useCase.Results.Enqueue(_ => Released("ok", 4));
        await Choose();

        _vm.IsBlocked.Should().BeTrue();
        _vm.IsSafe.Should().BeFalse();
        _vm.Step.Should().Be(ProtectStep.Check);
        _vm.ShareCommand.CanExecute(null).Should().BeFalse();
        _vm.CopyCommand.CanExecute(null).Should().BeFalse();
        _vm.ProtectedText.Should().BeEmpty("gesperrter Text geht nicht hinaus");
        _vm.Segments.Single(s => s.Label is not null).Should().Be(new TextSegment(Petra, "Person 1", null), "die Vorschau zeigt Markierungen, aber keine Originale");
        _vm.RiskText.Should().Be("Wie leicht könnte jemand die Person erraten? Etwa 18,0 % — erlaubt sind höchstens 10 %.");
        _vm.Findings.Select(s => (s.Value, s.IsSelected)).Should().Equal(("Bayern", true), ("185 Anschlüsse", true));

        _vm.Findings[1].IsSelected = false;
        await _vm.RedactAndRunCommand.ExecuteAsync(null);

        _useCase.Requests[1].AdditionalRedactions.Should().Equal("Bayern");
        _vm.IsBlocked.Should().BeFalse();
        _vm.ProtectedText.Should().Be("ok");
        _vm.ShareCommand.CanExecute(null).Should().BeTrue();
    }

    // ── Phase 19: vergröbern (Modus Normal: Vorschlag) ─────────────────────────────────────────────────

    private static AnonymizationReleased WithGeneralizable() => Released() with
    {
        Generalizable =
        [
            new GeneralizationCandidate("Visselhövede", "Kleinstadt in Niedersachsen", EntityType.Place),
            new GeneralizationCandidate("Elektriker", "Handwerksberuf", EntityType.Occupation),
        ],
    };

    [Fact]
    public async Task Details_that_reveal_much_are_offered_for_generalising()
    {
        _useCase.Results.Enqueue(_ => WithGeneralizable());
        await Choose();

        _vm.HasGeneralizeOptions.Should().BeTrue();
        _vm.GeneralizeOptions.Select(o => (o.Original, o.Label, o.IsSelected)).Should().Equal(
            ("Visselhövede", "Kleinstadt in Niedersachsen", true), ("Elektriker", "Handwerksberuf", true));
    }

    [Fact]
    public async Task Generalising_runs_again_with_the_ticked_details()
    {
        _useCase.Results.Enqueue(_ => WithGeneralizable());
        _useCase.Results.Enqueue(_ => Released());
        _useCase.Results.Enqueue(_ => Released());
        await Choose();

        _vm.GeneralizeOptions[1].IsSelected = false;
        await _vm.GeneralizeAndRunCommand.ExecuteAsync(null);

        _useCase.Requests[1].Generalize.Should().Equal("Visselhövede");
        _vm.HasGeneralizeOptions.Should().BeFalse();

        _vm.ExtraRedaction = "Hellweg";
        await _vm.RedactAndRunCommand.ExecuteAsync(null);
        _useCase.Requests[2].Generalize.Should().Equal(["Visselhövede"], "einmal Vergröbertes bleibt vergröbert");
    }

    [Fact]
    public async Task New_document_forgets_generalising()
    {
        _useCase.Results.Enqueue(_ => WithGeneralizable());
        _useCase.Results.Enqueue(_ => Released());
        _useCase.Results.Enqueue(_ => Released());
        await Choose();
        await _vm.GeneralizeAndRunCommand.ExecuteAsync(null);

        _vm.StartOverCommand.Execute(null);
        _vm.GeneralizeOptions.Should().BeEmpty();
        await Choose();

        _useCase.Requests[2].Generalize.Should().BeEmpty();
    }

    [Fact]
    public async Task Findings_explain_why_in_everyday_words()
    {
        _useCase.Results.Enqueue(_ => new AnonymizationBlocked(Guid.NewGuid(), Risk(0.18), "v", ["Jonas", "Hellweg", "Nordtor", "Mieterin", "x"])
        {
            Findings = [new("Jonas", "RE-01"), new("Hellweg", "ST-04"), new("Nordtor", "BT-01"), new("Mieterin", "KX-03"), new("x", "ZZ-99")],
        });
        await Choose();

        _vm.Findings.Select(f => f.Reason).Should().Equal(
            "Ein Name, eine Kontaktangabe oder eine Nummer steht noch im Klartext.",
            "Ein Ort oder eine Adresse verrät, wo es geschehen ist.",
            "Eine Angabe zum Betrieb (Anlage, Messwert, Firma) macht ihn erkennbar.",
            "Der Zusammenhang (Rolle, Gesundheit, Zeitpunkt …) passt nur auf wenige Menschen.",
            "Diese Stelle macht das Dokument noch erkennbar.");
    }

    [Fact]
    public async Task Redactions_are_kept_across_rounds_and_reset_for_a_new_file()
    {
        _useCase.Results.Enqueue(_ => new AnonymizationBlocked(Guid.NewGuid(), Risk(0.18), "v", ["Bayern"]));
        _useCase.Results.Enqueue(_ => new AnonymizationBlocked(Guid.NewGuid(), Risk(0.12), "v", ["Hellweg"]));
        _useCase.Results.Enqueue(_ => Released());
        _useCase.Results.Enqueue(_ => Released());

        await Choose();
        await _vm.RedactAndRunCommand.ExecuteAsync(null);
        await _vm.RedactAndRunCommand.ExecuteAsync(null);
        _useCase.Requests[2].AdditionalRedactions.Should().Equal("Bayern", "Hellweg");

        await Choose("/d/anderes.txt");
        _useCase.Requests[3].AdditionalRedactions.Should().BeEmpty();
    }

    [Fact]
    public async Task Own_marked_value_is_protected_on_recheck()
    {
        _useCase.Results.Enqueue(_ => new AnonymizationBlocked(Guid.NewGuid(), Risk(0.18), "v", []));
        _useCase.Results.Enqueue(_ => Released());
        await Choose();

        _vm.ExtraRedaction = "  Nordtor ";
        _vm.AddRedactionCommand.Execute(null);
        await _vm.RedactAndRunCommand.ExecuteAsync(null);

        _useCase.Requests[1].AdditionalRedactions.Should().Equal("Nordtor");
        _vm.ExtraRedaction.Should().BeEmpty();
    }

    [Fact]
    public async Task Own_marked_value_can_also_be_added_to_a_safe_result()
    {
        // Mascoro hat etwas übersehen, obwohl die Karte grün ist → selbst markieren und neu prüfen.
        _useCase.Results.Enqueue(_ => Released());
        _useCase.Results.Enqueue(_ => Released());
        await Choose();

        _vm.ExtraRedaction = "Nordtor";
        _vm.AddRedactionCommand.Execute(null);
        _vm.RedactAndRunCommand.CanExecute(null).Should().BeTrue();
        await _vm.RedactAndRunCommand.ExecuteAsync(null);

        _useCase.Requests[1].AdditionalRedactions.Should().Equal("Nordtor");
    }

    [Fact]
    public async Task Changing_the_level_after_checking_offers_a_new_check()
    {
        _useCase.Results.Enqueue(_ => Released());
        _useCase.Results.Enqueue(_ => Released());
        await Choose();

        _vm.SelectedMode = _vm.Modes[2];
        await _vm.RunCommand.ExecuteAsync(null);

        _useCase.Requests[1].Mode.Should().Be(ProcessingMode.CriticalInfrastructure);
    }

    [Theory]
    [InlineData(typeof(DocumentProcessingException), "Datei kaputt.", "Datei kaputt.")]
    [InlineData(typeof(UnauthorizedAccessException), "Kein Zugriff.", "Kein Zugriff.")]
    [InlineData(typeof(InvalidOperationException), "C:\\Users\\geheim\\Petra.docx", "Unerwarteter Fehler — Vorgang abgebrochen, nichts weitergegeben.")]
    public async Task Errors_show_a_safe_message_and_no_text(Type type, string message, string expected)
    {
        _useCase.Results.Enqueue(_ => throw (Exception)Activator.CreateInstance(type, message)!);

        await Choose();

        _vm.Error.Should().Be(expected);
        _vm.ProtectedText.Should().BeEmpty();
        _vm.Segments.Should().BeEmpty();
        _vm.IsBusy.Should().BeFalse();
        _vm.Step.Should().Be(ProtectStep.File, "ohne Ergebnis bleibt es bei Schritt 1");
    }

    [Fact]
    public async Task Starting_over_drops_the_originals()
    {
        _useCase.Results.Enqueue(_ => Released());
        await Choose();

        _vm.StartOverCommand.Execute(null);

        _vm.Step.Should().Be(ProtectStep.File);
        _vm.Segments.Should().BeEmpty();
        _vm.ProtectedText.Should().BeEmpty();
        _vm.FileName.Should().BeNull();
        _vm.Findings.Should().BeEmpty();
    }
}
