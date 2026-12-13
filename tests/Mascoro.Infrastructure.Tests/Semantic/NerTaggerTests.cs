using Mascoro.Infrastructure.Semantic;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Semantic;

public sealed class NerTaggerTests
{
    private static readonly string[] Vocabulary =
        ["[PAD]", "[UNK]", "[CLS]", "[SEP]", "Herr", "Anna", "Bra", "##zek", "in", "Köln", "prüft", ".", "x", "Stadtwerke"];

    private static NerTagger Tagger(FakeClassifier classifier) => new(WordPieceTokenizer.FromVocabulary(Vocabulary), classifier);

    private static readonly Dictionary<string, (NerLabel, float)> AnnaBrazekInKoeln = new()
    {
        ["Anna"] = (NerLabel.BPer, 0.98f),
        ["Bra"] = (NerLabel.IPer, 0.95f),
        ["##zek"] = (NerLabel.IPer, 0.20f),  // Fortsetzungsstücke zählen nicht — das Wort zählt
        ["Köln"] = (NerLabel.BLoc, 0.90f),
        ["Stadtwerke"] = (NerLabel.BOrg, 0.90f),
    };

    [Fact]
    public void Same_text_is_classified_once()
    {
        // Phase 19: Erkennung, Risikoanalyse und Vergröbern lesen denselben Text — das Modell rechnet ihn nur einmal.
        var classifier = new FakeClassifier(Vocabulary, AnnaBrazekInKoeln);
        var tagger = Tagger(classifier);

        var first = tagger.Find("Herr Anna Brazek prüft in Köln.", 0.5f, CancellationToken.None);
        var second = tagger.Find("Herr Anna Brazek prüft in Köln.", 0.3f, CancellationToken.None);

        classifier.WindowLengths.Should().HaveCount(1);
        second.Should().Equal(first);
    }

    [Fact]
    public void Remembered_text_is_forgotten_after_half_a_minute()
    {
        // Der Text eines Dokuments darf nicht im Speicher liegen bleiben (z. B. nach dem Abmelden).
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        var classifier = new FakeClassifier(Vocabulary, AnnaBrazekInKoeln);
        var tagger = new NerTagger(WordPieceTokenizer.FromVocabulary(Vocabulary), classifier, time);

        tagger.Find("Herr Anna Brazek prüft.", 0.5f, CancellationToken.None);
        time.Advance(TimeSpan.FromSeconds(10));
        tagger.Find("Herr Anna Brazek prüft.", 0.5f, CancellationToken.None);
        classifier.WindowLengths.Should().HaveCount(1, "innerhalb eines Laufs wird nicht doppelt gerechnet");

        time.Advance(TimeSpan.FromSeconds(31));
        tagger.HasRememberedText.Should().BeFalse();
    }

    [Fact]
    public void Different_text_is_classified_again()
    {
        var classifier = new FakeClassifier(Vocabulary, AnnaBrazekInKoeln);
        var tagger = Tagger(classifier);

        tagger.Find("Herr Anna Brazek prüft.", 0.5f, CancellationToken.None);
        tagger.Find("Anna prüft in Köln.", 0.5f, CancellationToken.None);

        classifier.WindowLengths.Should().HaveCount(2);
    }

    [Fact]
    public void Consecutive_words_of_the_same_kind_form_one_finding_including_word_pieces()
    {
        const string text = "Herr Anna Brazek prüft in Köln.";

        var spans = Tagger(new FakeClassifier(Vocabulary, AnnaBrazekInKoeln)).Find(text, 0.5f, CancellationToken.None);

        spans.Select(s => (s.Kind, text[s.Start..s.End])).Should().Equal(
            (NerKind.Person, "Anna Brazek"), (NerKind.Location, "Köln"));
    }

    [Fact]
    public void Continuation_label_without_a_beginning_still_starts_a_finding()
    {
        var labels = new Dictionary<string, (NerLabel, float)> { ["Bra"] = (NerLabel.IPer, 0.9f) };

        var spans = Tagger(new FakeClassifier(Vocabulary, labels)).Find("Herr Brazek prüft", 0.5f, CancellationToken.None);

        spans.Should().ContainSingle().Which.Should().Be(new NerSpan(NerKind.Person, 5, 11, 0.9f));
    }

    [Fact]
    public void A_new_beginning_label_splits_two_adjacent_names()
    {
        var labels = new Dictionary<string, (NerLabel, float)> { ["Anna"] = (NerLabel.BPer, 0.9f), ["Bra"] = (NerLabel.BPer, 0.9f) };

        var spans = Tagger(new FakeClassifier(Vocabulary, labels)).Find("Anna Brazek", 0.5f, CancellationToken.None);

        spans.Should().HaveCount(2);
    }

    [Fact]
    public void Uncertain_findings_below_the_threshold_are_dropped()
    {
        var labels = new Dictionary<string, (NerLabel, float)> { ["Anna"] = (NerLabel.BPer, 0.55f), ["Köln"] = (NerLabel.BLoc, 0.95f) };

        var spans = Tagger(new FakeClassifier(Vocabulary, labels)).Find("Anna in Köln", 0.6f, CancellationToken.None);

        spans.Should().ContainSingle().Which.Kind.Should().Be(NerKind.Location);
    }

    [Fact]
    public void Long_text_is_split_into_overlapping_windows_and_nothing_is_lost()
    {
        // Das Modell sieht höchstens 16 Stücke — ein Name am Ende eines langen Texts muss trotzdem gefunden werden.
        var classifier = new FakeClassifier(Vocabulary, AnnaBrazekInKoeln, maxLength: 16);
        var text = string.Join(" ", Enumerable.Repeat("x", 100)) + " Anna Brazek prüft " + string.Join(" ", Enumerable.Repeat("x", 37)) + " Köln";

        var spans = Tagger(classifier).Find(text, 0.5f, CancellationToken.None);

        classifier.WindowLengths.Should().OnlyContain(n => n <= 16);
        spans.Select(s => text[s.Start..s.End]).Should().Equal("Anna Brazek", "Köln");
    }

    [Fact]
    public void Text_without_words_needs_no_model_call()
    {
        var classifier = new FakeClassifier(Vocabulary, []);

        Tagger(classifier).Find(" \n\t ", 0.5f, CancellationToken.None).Should().BeEmpty();
        classifier.WindowLengths.Should().BeEmpty();
    }

    [Fact]
    public void Cancellation_stops_between_windows()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var act = () => Tagger(new FakeClassifier(Vocabulary, [], maxLength: 16)).Find(string.Join(" ", Enumerable.Repeat("x", 100)), 0.5f, cts.Token);

        act.Should().Throw<OperationCanceledException>();
    }
}
