using Mascoro.Application.Anonymization;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;

namespace Mascoro.Presentation.Tests;

/// <summary>Zurückholen (Phase 15c, vorher „Zurückwandeln“): KI-Antwort einfügen → echte Angaben zurück, nebeneinander.</summary>
public sealed class RetrieveViewModelTests
{
    private readonly FakeSession _session = new(new CurrentUser("op.yilmaz", UserRole.Operator), new FakeAuth());
    private readonly FakeDetokenize _useCase = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeTimeProvider _clock = new();
    private readonly RetrieveViewModel _vm;

    public RetrieveViewModelTests()
    {
        _session.AddHistory("Erster Bericht über die Station");
        _session.AddHistory("Zweiter Bericht");
        _vm = new RetrieveViewModel(_session, _useCase, _dialogs, _clock, new ImmediateUiThread());
    }

    [Fact]
    public async Task Pasted_answer_comes_back_with_the_original_values()
    {
        _dialogs.Clipboard = "Antwort an [Person 1 · K7Q2]";
        await _vm.PasteCommand.ExecuteAsync(null);
        _vm.AiAnswer.Should().Be("Antwort an [Person 1 · K7Q2]");

        await _vm.RunCommand.ExecuteAsync(null);

        _vm.Result.Should().Be("Antwort an Petra Wollny");
        _vm.Status.Should().Be("1 Stelle zurückgeholt");
        _vm.HasResult.Should().BeTrue();
        _useCase.Calls.Single().Document.Should().BeNull("ohne Auswahl erkennt das Programm das Dokument selbst");
        await _vm.CopyCommand.ExecuteAsync(null);
        _dialogs.Clipboard.Should().Be("Antwort an Petra Wollny");
        _dialogs.ClipboardSensitive.Should().BeTrue("Originalwerte gehören nicht in den Zwischenablage-Verlauf (Win+V) oder die Cloud-Zwischenablage");
    }

    [Fact]
    public async Task Copied_original_text_is_cleared_from_the_clipboard_after_60_seconds()
    {
        // Entscheidung JMX: Originalwerte bleiben nicht in der Zwischenablage liegen.
        _vm.AiAnswer = "Antwort an [Person 1 · K7Q2]";
        await _vm.RunCommand.ExecuteAsync(null);
        await _vm.CopyCommand.ExecuteAsync(null);
        _vm.CopyNotice.Should().Be("Enthält echte Angaben — die Zwischenablage wird nach 60 Sekunden geleert.");

        _clock.Advance(TimeSpan.FromSeconds(59));
        _dialogs.Clipboard.Should().Be("Antwort an Petra Wollny");
        _clock.Advance(TimeSpan.FromSeconds(1));

        _dialogs.Clipboard.Should().BeNull();
        _vm.CopyNotice.Should().BeNull();
    }

    [Fact]
    public async Task Something_copied_meanwhile_is_left_alone()
    {
        _vm.AiAnswer = "Antwort an [Person 1 · K7Q2]";
        await _vm.RunCommand.ExecuteAsync(null);
        await _vm.CopyCommand.ExecuteAsync(null);

        _dialogs.Clipboard = "etwas anderes";
        _clock.Advance(TimeSpan.FromSeconds(60));

        _dialogs.Clipboard.Should().Be("etwas anderes");
    }

    [Fact]
    public async Task Documents_from_the_history_can_be_chosen()
    {
        await _vm.LoadCommand.ExecuteAsync(null);

        _vm.Documents.Select(d => d.DocumentId).Should().Equal(null, _session.HistoryItems[0].Entry.DocumentId, _session.HistoryItems[1].Entry.DocumentId);
        _vm.Documents[0].Title.Should().Be("Automatisch erkennen");
        _vm.Documents[1].Title.Should().EndWith(" · Zweiter Bericht");
        _vm.SelectedDocument.Should().BeSameAs(_vm.Documents[0]);
        _vm.SelectedDocument = _vm.Documents[2];
        _vm.AiAnswer = "x [Person 1 · K7Q2]";
        await _vm.RunCommand.ExecuteAsync(null);

        _useCase.Calls.Single().Document.Should().Be(_session.HistoryItems[1].Entry.DocumentId);
    }

    [Fact]
    public async Task Viewer_is_refused_without_text()
    {
        var viewer = new RetrieveViewModel(new FakeSession(new CurrentUser("le.ser", UserRole.Viewer), new FakeAuth()), _useCase, _dialogs, _clock, new ImmediateUiThread());
        _useCase.Result = (_, _) => throw new UnauthorizedAccessException("Nur ein Bearbeiter darf echte Angaben zurückholen.");
        viewer.AiAnswer = "x [Person 1 · K7Q2]";

        await viewer.RunCommand.ExecuteAsync(null);

        viewer.Error.Should().Be("Nur ein Bearbeiter darf echte Angaben zurückholen.");
        viewer.Result.Should().BeEmpty();
    }

    [Fact]
    public void Nothing_runs_without_an_answer()
    {
        _vm.RunCommand.CanExecute(null).Should().BeFalse();
        _vm.AiAnswer = "  ";
        _vm.RunCommand.CanExecute(null).Should().BeFalse();
        _vm.AiAnswer = "Text";
        _vm.RunCommand.CanExecute(null).Should().BeTrue();
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "Die KI hat eine Markierung verändert. Mascoro hat sie repariert.")]
    [InlineData(2, "Die KI hat 2 Markierungen verändert. Mascoro hat sie repariert.")]
    public async Task Repaired_marks_are_announced(int repaired, string? notice)
    {
        _useCase.Result = (t, d) => new DetokenizationResult(Guid.Empty, t, 3, Repaired: repaired);
        _vm.AiAnswer = "Antwort";

        await _vm.RunCommand.ExecuteAsync(null);

        _vm.Status.Should().Be("3 Stellen zurückgeholt");
        _vm.RepairNotice.Should().Be(notice);
    }

    [Fact]
    public async Task Answer_and_result_are_shown_side_by_side()
    {
        _useCase.Result = (t, d) => new DetokenizationResult(Guid.Empty, "Antwort an Petra Wollny.", 1)
        {
            Answer = "Antwort an [Person 1 · K7Q2].",
            Originals = new Dictionary<string, string> { ["[Person 1 · K7Q2]"] = "Petra Wollny" },
        };
        _vm.AiAnswer = "Antwort an [person 1 · k7q2].";

        await _vm.RunCommand.ExecuteAsync(null);

        _vm.AnswerSegments.Should().Equal(
            new TextSegment("Antwort an ", null, null), new TextSegment("[Person 1 · K7Q2]", "Person 1", "Petra Wollny"), new TextSegment(".", null, null));
        _vm.ResultSegments.Should().Equal(
            new TextSegment("Antwort an ", null, null), new TextSegment("Petra Wollny", "Person 1", "Petra Wollny"), new TextSegment(".", null, null));
        string.Concat(_vm.ResultSegments.Select(s => s.Text)).Should().Be(_vm.Result);
    }

    public static TheoryData<TokenVerificationException, string> Failures => new()
    {
        { new("x", VerificationFailure.OtherDocument), "Diese Antwort gehört zu einem anderen Dokument." },
        { new("x", VerificationFailure.Unknown, "[Person 9 · K7Q2]"),
            "Die KI hat eine Markierung so verändert, dass Mascoro sie nicht sicher zuordnen kann: „[Person 9 · K7Q2]“. Bitte die KI bitten, die Markierungen unverändert zu lassen." },
        { new("x", VerificationFailure.Damaged, "[Person 1 · K7"),
            "Die KI hat eine Markierung so verändert, dass Mascoro sie nicht sicher zuordnen kann: „[Person 1 · K7“. Bitte die KI bitten, die Markierungen unverändert zu lassen." },
        { new("x", VerificationFailure.Damaged),
            "Die KI hat eine Markierung so verändert, dass Mascoro sie nicht sicher zuordnen kann. Bitte die KI bitten, die Markierungen unverändert zu lassen." },
        { new("x", VerificationFailure.CodesMissing), "Die KI hat die Kennungen entfernt — bitte das Dokument oben auswählen." },
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Errors_are_explained_in_everyday_words(TokenVerificationException failure, string expected)
    {
        _useCase.Result = (_, _) => throw failure;
        _vm.AiAnswer = "x";

        await _vm.RunCommand.ExecuteAsync(null);

        _vm.Error.Should().Be(expected);
        _vm.Error.Should().NotContainAny("Platzhalter", "Token", "Vault");
        _vm.Result.Should().BeEmpty();
        _vm.ResultSegments.Should().BeEmpty();
    }

    [Fact]
    public async Task Answer_without_placeholders_is_reported()
    {
        _useCase.Result = (t, _) => new DetokenizationResult(null, t, 0);
        _vm.AiAnswer = "Allgemeine Antwort";

        await _vm.RunCommand.ExecuteAsync(null);

        _vm.Status.Should().Be("Keine Markierungen gefunden — Text unverändert");
    }

    [Fact]
    public async Task Forged_placeholders_show_the_reason_and_no_text()
    {
        _useCase.Result = (_, _) => throw new TokenVerificationException("Platzhalter oder Vault-Eintrag wurde verändert — Rückwandlung abgebrochen.");
        _vm.AiAnswer = "x";

        await _vm.RunCommand.ExecuteAsync(null);

        _vm.Error.Should().Be("Die KI hat eine Markierung so verändert, dass Mascoro sie nicht sicher zuordnen kann. Bitte die KI bitten, die Markierungen unverändert zu lassen.",
            "die technische Meldung bleibt im Log, auf dem Bildschirm steht Alltagssprache");
        _vm.Result.Should().BeEmpty();
        _vm.CopyCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Result_is_cleared_when_the_answer_changes()
    {
        _vm.AiAnswer = "x [Person 1 · K7Q2]";
        await _vm.RunCommand.ExecuteAsync(null);

        _vm.AiAnswer = "neu";

        _vm.Result.Should().BeEmpty("Originalwerte stehen nicht länger als nötig auf dem Bildschirm");
        _vm.ResultSegments.Should().BeEmpty();
        _vm.AnswerSegments.Should().BeEmpty();
        _vm.HasResult.Should().BeFalse();
    }
}
