namespace Mascoro.Infrastructure.Semantic;

/// <summary>Bedeutung der 9 Modell-Ausgänge (Reihenfolge laut config.json des Modells, per Prüfsumme festgenagelt).</summary>
internal enum NerLabel { O = 0, BDate, IDate, BPer, IPer, BOrg, IOrg, BLoc, ILoc }

internal static class NerLabels
{
    public const int Count = 9;

    public static (NerKind Kind, bool IsBeginning)? Describe(NerLabel label) => label switch
    {
        NerLabel.BPer => (NerKind.Person, true),
        NerLabel.IPer => (NerKind.Person, false),
        NerLabel.BOrg => (NerKind.Organisation, true),
        NerLabel.IOrg => (NerKind.Organisation, false),
        NerLabel.BLoc => (NerKind.Location, true),
        NerLabel.ILoc => (NerKind.Location, false),
        NerLabel.BDate => (NerKind.Date, true),
        NerLabel.IDate => (NerKind.Date, false),
        _ => null,
    };
}

internal enum NerKind { Person, Organisation, Location, Date }

/// <summary>Vom Modell erkannte Stelle im Originaltext; <paramref name="Score"/> = mittlere Sicherheit der Wörter (0–1).</summary>
internal readonly record struct NerSpan(NerKind Kind, int Start, int End, float Score);

/// <summary>Das eigentliche Modell: Wahrscheinlichkeiten je Eingabestück (inkl. [CLS]/[SEP]). Muss threadsicher sein.</summary>
internal interface ITokenClassifier
{
    int MaxSequenceLength { get; }
    float[][] Classify(IReadOnlyList<int> inputIds, CancellationToken cancellationToken);
}

/// <summary>
/// Text → Stücke → Modell (in überlappenden Fenstern, weil das Modell höchstens 512 Stücke sieht) → Wörter → Fundstellen.
/// Je Stück zählt das Fenster, in dem es am weitesten vom Rand entfernt liegt (dort hat das Modell den meisten Kontext).
/// Ein Wort bekommt das Label seines ersten Stücks; aufeinanderfolgende Wörter derselben Art bilden eine Fundstelle.
/// </summary>
internal sealed class NerTagger(WordPieceTokenizer tokenizer, ITokenClassifier classifier, TimeProvider? time = null)
{
    /// <summary>So lange bleibt der zuletzt gerechnete Text im Speicher — genug für einen Lauf, danach wird er vergessen.</summary>
    private static readonly TimeSpan Remember = TimeSpan.FromSeconds(30);

    private readonly Lock _forgetGate = new();
    private ITimer? _forget;

    /// <summary>Für Tests: liegt noch ein Text im Speicher?</summary>
    internal bool HasRememberedText => Volatile.Read(ref _last) is not null;

    /// <summary>Phase 19: Vorhersagen zum zuletzt gerechneten Text — Erkennung, Risikoanalyse und Vergröbern lesen denselben Text.</summary>
    private sealed record Last(string Text, IReadOnlyList<WordPiece> Pieces, float[][] Predictions);

    private Last? _last;

    public IReadOnlyList<NerSpan> Find(string text, float threshold, CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _last) is { } last && string.Equals(last.Text, text, StringComparison.Ordinal))
            return Aggregate(last.Pieces, last.Predictions, threshold);

        var pieces = tokenizer.Tokenize(text);
        if (pieces.Count == 0)
            return [];

        var predictions = Predict(pieces, cancellationToken);
        Volatile.Write(ref _last, new Last(text, pieces, predictions));
        lock (_forgetGate)
        {
            _forget?.Dispose();
            _forget = (time ?? TimeProvider.System).CreateTimer(_ => Volatile.Write(ref _last, null), null, Remember, Timeout.InfiniteTimeSpan);
        }
        return Aggregate(pieces, predictions, threshold);
    }

    private float[][] Predict(IReadOnlyList<WordPiece> pieces, CancellationToken cancellationToken)
    {
        var windowLength = classifier.MaxSequenceLength - 2;   // Platz für [CLS] und [SEP]
        var overlap = Math.Min(128, windowLength / 4);
        var stride = Math.Max(1, windowLength - overlap);

        var best = new float[pieces.Count][];
        var centrality = new int[pieces.Count];
        Array.Fill(centrality, -1);

        for (var start = 0; ; start += stride)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var length = Math.Min(windowLength, pieces.Count - start);
            var ids = new List<int>(length + 2) { tokenizer.ClsId };
            for (var i = start; i < start + length; i++)
                ids.Add(pieces[i].Id);
            ids.Add(tokenizer.SepId);

            var output = classifier.Classify(ids, cancellationToken);
            for (var k = 0; k < length; k++)
            {
                var c = Math.Min(k, length - 1 - k);
                if (c > centrality[start + k])
                {
                    centrality[start + k] = c;
                    best[start + k] = output[k + 1];
                }
            }

            if (start + length >= pieces.Count)
                return best;
        }
    }

    private static List<NerSpan> Aggregate(IReadOnlyList<WordPiece> pieces, float[][] predictions, float threshold)
    {
        var spans = new List<NerSpan>();
        NerKind? kind = null;
        int start = 0, end = 0;
        var scores = new List<float>();

        void Close()
        {
            if (kind is { } k && scores.Average() >= threshold)
                spans.Add(new NerSpan(k, start, end, scores.Average()));
            kind = null;
            scores.Clear();
        }

        for (var i = 0; i < pieces.Count; i++)
        {
            if (pieces[i].IsContinuation)
                continue;
            var wordEnd = pieces[i].End;
            for (var j = i + 1; j < pieces.Count && pieces[j].IsContinuation; j++)
                wordEnd = pieces[j].End;

            var probabilities = predictions[i];
            var label = (NerLabel)Array.IndexOf(probabilities, probabilities.Max());
            var described = NerLabels.Describe(label);
            if (described is not { } d)
            {
                Close();
                continue;
            }

            if (d.IsBeginning || kind != d.Kind)
            {
                Close();
                kind = d.Kind;
                start = pieces[i].Start;
            }
            end = wordEnd;
            scores.Add(probabilities[(int)label]);
        }
        Close();
        return spans;
    }
}
