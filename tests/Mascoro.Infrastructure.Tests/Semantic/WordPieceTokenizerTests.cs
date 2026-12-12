using System.Text.Json;
using Mascoro.Infrastructure.Semantic;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Semantic;

public sealed class WordPieceTokenizerTests
{
    private static readonly string[] TinyVocabulary =
        ["[PAD]", "[UNK]", "[CLS]", "[SEP]", "Herr", "Wenn", "##eka", "##mp", ",", ".", "in", "Mün", "##ster", "A", "(", ")"];

    private static WordPieceTokenizer Tiny() => WordPieceTokenizer.FromVocabulary(TinyVocabulary);

    private static IEnumerable<string> Pieces(string text)
    {
        var tokenizer = Tiny();
        return tokenizer.Tokenize(text).Select(p => TinyVocabulary[p.Id]);
    }

    [Fact]
    public void Words_are_split_into_the_longest_known_pieces()
    {
        Pieces("Herr Wennekamp").Should().Equal("Herr", "Wenn", "##eka", "##mp");
    }

    [Fact]
    public void Punctuation_becomes_its_own_piece()
    {
        Pieces("(Wennekamp),in Münster.").Should().Equal("(", "Wenn", "##eka", "##mp", ")", ",", "in", "Mün", "##ster", ".");
    }

    [Fact]
    public void Word_that_cannot_be_assembled_from_known_pieces_is_unknown_as_a_whole()
    {
        Pieces("Herr Wennekampx in").Should().Equal("Herr", "[UNK]", "in");
    }

    [Fact]
    public void Overlong_word_is_unknown_instead_of_being_split_endlessly()
    {
        Pieces("Herr " + string.Concat(Enumerable.Repeat("Wenn", 26))).Should().Equal("Herr", "[UNK]");
    }

    [Fact]
    public void Positions_point_to_the_original_text_even_after_removed_control_characters()
    {
        const string text = "Herr​ Wenn\u0000ekamp";
        var pieces = Tiny().Tokenize(text);

        pieces.Select(p => text[p.Start..p.End]).Should().Equal("Herr", "Wenn", "eka", "mp");
        pieces.Select(p => p.IsContinuation).Should().Equal(false, false, true, true);
    }

    [Fact]
    public void Special_token_ids_come_from_the_vocabulary()
    {
        var tokenizer = Tiny();

        (tokenizer.PadId, tokenizer.UnknownId, tokenizer.ClsId, tokenizer.SepId).Should().Be((0, 1, 2, 3));
    }

    [Fact]
    public void Vocabulary_without_special_tokens_is_rejected()
    {
        var act = () => WordPieceTokenizer.FromVocabulary(["Herr", "in"]);

        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    [Trait("Category", "Model")]
    public void Matches_the_reference_tokenizer_of_the_model_exactly()
    {
        var tokenizer = WordPieceTokenizer.Load(Path.Combine(ModelFixture.Directory, "vocab.txt"));
        var reference = JsonSerializer.Deserialize<List<ReferenceSample>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Semantic", "tokenizer_reference.json")))!;

        reference.Should().HaveCountGreaterThan(5);
        foreach (var sample in reference)
        {
            var pieces = tokenizer.Tokenize(sample.text);
            pieces.Select(p => p.Id).Should().Equal(sample.ids, sample.text);
            pieces.Select(p => new[] { p.Start, p.End }).Should().BeEquivalentTo(sample.offsets, o => o.WithStrictOrdering(), sample.text);
        }
    }

#pragma warning disable IDE1006 // Namen wie in der JSON-Datei
    private sealed record ReferenceSample(string text, int[] ids, int[][] offsets);
#pragma warning restore IDE1006
}
