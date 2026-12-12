using Mascoro.Infrastructure.Semantic;

namespace Mascoro.Infrastructure.Tests.Semantic;

/// <summary>Unechtes Modell: Label je Vokabel fest vorgegeben — prüft nur die Logik drumherum.</summary>
internal sealed class FakeClassifier(string[] vocabulary, Dictionary<string, (NerLabel Label, float Score)> labels, int maxLength = 512) : ITokenClassifier
{
    public List<int> WindowLengths { get; } = [];
    public int MaxSequenceLength => maxLength;

    public float[][] Classify(IReadOnlyList<int> inputIds, CancellationToken cancellationToken)
    {
        WindowLengths.Add(inputIds.Count);
        return inputIds.Select(id =>
        {
            var probabilities = new float[NerLabels.Count];
            var (label, score) = labels.TryGetValue(vocabulary[id], out var l) ? l : (NerLabel.O, 0.99f);
            probabilities[(int)label] = score;
            probabilities[label == NerLabel.O ? 1 : 0] = 1 - score;
            return probabilities;
        }).ToArray();
    }
}

