using Microsoft.ML.OnnxRuntime;

namespace Mascoro.Infrastructure.Semantic;

/// <summary>
/// Das Erkennungsmodell über ONNX Runtime (CPU, alle Systeme). Läuft im App-Prozess: Das Modell ist per Prüfsumme
/// festgenagelt (<see cref="NerModelFiles"/>), die Eingabe sind nur Vokabel-Nummern — kein Dateiformat, das ein Angreifer
/// gestalten könnte. Threadsicher (ONNX Runtime erlaubt parallele Aufrufe derselben Sitzung).
/// </summary>
internal sealed class OnnxTokenClassifier : ITokenClassifier, IDisposable
{
    private static readonly string[] OutputNames = ["logits"];
    private readonly InferenceSession _session;

    public OnnxTokenClassifier(string modelPath)
    {
        using var options = new SessionOptions
        {
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 8),
        };
        _session = new InferenceSession(modelPath, options);
    }

    public int MaxSequenceLength => 512;

    public float[][] Classify(IReadOnlyList<int> inputIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inputIds);
        if (inputIds.Count is 0 || inputIds.Count > MaxSequenceLength)
            throw new ArgumentException($"Das Modell verarbeitet 1–{MaxSequenceLength} Stücke auf einmal.", nameof(inputIds));

        var length = inputIds.Count;
        var ids = inputIds.Select(i => (long)i).ToArray();
        var mask = Enumerable.Repeat(1L, length).ToArray();
        var types = new long[length];
        long[] shape = [1, length];

        using var idsValue = OrtValue.CreateTensorValueFromMemory(ids, shape);
        using var maskValue = OrtValue.CreateTensorValueFromMemory(mask, shape);
        using var typesValue = OrtValue.CreateTensorValueFromMemory(types, shape);
        using var runOptions = new RunOptions();
        using var registration = cancellationToken.Register(() => runOptions.Terminate = true);

        try
        {
            using var results = _session.Run(
                runOptions, ["input_ids", "attention_mask", "token_type_ids"], [idsValue, maskValue, typesValue], OutputNames);
            var logits = results[0].GetTensorDataAsSpan<float>();
            var output = new float[length][];
            for (var i = 0; i < length; i++)
                output[i] = Softmax(logits.Slice(i * NerLabels.Count, NerLabels.Count));
            return output;
        }
        catch (OnnxRuntimeException) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
    }

    private static float[] Softmax(ReadOnlySpan<float> logits)
    {
        var max = float.NegativeInfinity;
        foreach (var l in logits)
            max = Math.Max(max, l);
        var result = new float[logits.Length];
        var sum = 0f;
        for (var i = 0; i < logits.Length; i++)
            sum += result[i] = MathF.Exp(logits[i] - max);
        for (var i = 0; i < result.Length; i++)
            result[i] /= sum;
        return result;
    }

    public void Dispose() => _session.Dispose();
}
