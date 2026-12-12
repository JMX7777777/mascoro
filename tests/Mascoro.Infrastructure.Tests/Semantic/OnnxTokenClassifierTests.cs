using Mascoro.Infrastructure.Semantic;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Semantic;

[Trait("Category", "Model")]
public sealed class OnnxTokenClassifierTests
{
    [Fact]
    public void Returns_one_probability_distribution_per_input_piece()
    {
        using var classifier = new OnnxTokenClassifier(Path.Combine(ModelFixture.Directory, NerModelFiles.ModelFile));
        var tokenizer = WordPieceTokenizer.Load(Path.Combine(ModelFixture.Directory, NerModelFiles.VocabularyFile));
        var ids = new List<int> { tokenizer.ClsId };
        ids.AddRange(tokenizer.Tokenize("Anna Schmidt wohnt in Köln.").Select(p => p.Id));
        ids.Add(tokenizer.SepId);

        var output = classifier.Classify(ids, CancellationToken.None);

        classifier.MaxSequenceLength.Should().Be(512);
        output.Should().HaveCount(ids.Count);
        output.Should().OnlyContain(p => p.Length == NerLabels.Count && Math.Abs(p.Sum() - 1f) < 1e-3);
        ((NerLabel)Array.IndexOf(output[1], output[1].Max())).Should().Be(NerLabel.BPer);
    }

    [Fact]
    public void Too_long_input_is_rejected()
    {
        using var classifier = new OnnxTokenClassifier(Path.Combine(ModelFixture.Directory, NerModelFiles.ModelFile));

        var act = () => classifier.Classify(Enumerable.Repeat(100, 513).ToList(), CancellationToken.None);

        act.Should().Throw<ArgumentException>();
    }
}
