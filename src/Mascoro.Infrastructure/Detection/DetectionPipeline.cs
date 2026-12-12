using System.Text.RegularExpressions;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;

namespace Mascoro.Infrastructure.Detection;

/// <summary>
/// Gemeinsamer Ablauf beider Erkennungs-Engines:
/// bereinigte Sicht → Erkenner → geschützte Fachverweise ausnehmen → auf Originaltext umrechnen → zusammenführen.
/// Zusammenführen: Überlappungen sind verboten (sonst würde das spätere Ersetzen Text zerstören).
/// Neue Fundstellen werden nach Länge, dann Stärke eingereiht — die längere/stärkere gewinnt. Frühere Fundstellen
/// (z. B. der DSGVO-Engine) bleiben erhalten — außer eine neue Fundstelle umschließt sie vollständig und ist länger
/// (dann wird mehr Text geschützt, nie weniger).
/// </summary>
internal static class DetectionPipeline
{
    /// <summary>Zeitlimit je Mustersuche — Schutz vor präparierten Texten, die Muster extrem verlangsamen (ReDoS).</summary>
    internal static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    public static Task<Document> RunAsync(
        Document document, IReadOnlyList<Recognizer> recognizers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() => Run(document, recognizers, cancellationToken), cancellationToken);
    }

    private static Document Run(Document document, IReadOnlyList<Recognizer> recognizers, CancellationToken cancellationToken)
    {
        try
        {
            var view = TextView.Create(document.RawText);
            var isProtected = new bool[view.Text.Length];
            foreach (var (start, end) in ReferenceSpans.Find(view.Text))
                Array.Fill(isProtected, true, start, end - start);

            var candidates = new List<Candidate>();
            foreach (var recognizer in recognizers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                candidates.AddRange(recognizer.Find(view.Text, cancellationToken)
                    .Where(c => c.Length > 0 && !isProtected.AsSpan(c.Start, c.Length).Contains(true)));
            }

            cancellationToken.ThrowIfCancellationRequested();
            var found = candidates
                .OrderByDescending(c => c.Length).ThenByDescending(c => c.Strength).ThenBy(c => c.Start)
                .Select(c =>
                {
                    var (start, end) = view.ToOriginal(c.Start, c.End);
                    return new Entity(c.Type, start, end, document.RawText[start..end]);
                });

            return new Document(document.Id, document.FilePath, document.RawText, Merge(document.Entities, found, document.RawText.Length));
        }
        catch (RegexMatchTimeoutException)
        {
            // Bewusst ohne InnerException: RegexMatchTimeoutException.Input enthält den Dokumenttext.
            throw new AnonymizationPipelineException(
                "Die Erkennung wurde wegen Zeitüberschreitung abgebrochen (möglicherweise präparierter Text).");
        }
    }

    private static List<Entity> Merge(IReadOnlyList<Entity> existing, IEnumerable<Entity> found, int textLength)
    {
        var entities = new List<Entity?>(existing);
        var owner = new int[textLength];
        Array.Fill(owner, -1);
        for (var i = 0; i < entities.Count; i++)
            Claim(owner, entities[i]!, i);

        // Belegungsliste je Zeichen statt paarweiser Vergleiche: bleibt auch bei großen Dokumenten linear.
        foreach (var entity in found)
        {
            var overlapping = new HashSet<int>();
            foreach (var o in owner.AsSpan(entity.StartIndex, entity.EndIndex - entity.StartIndex))
            {
                if (o >= 0)
                    overlapping.Add(o);
            }

            var replaces = overlapping.Count > 0 && overlapping.All(i =>
                entity.StartIndex <= entities[i]!.StartIndex && entity.EndIndex >= entities[i]!.EndIndex
                && entity.EndIndex - entity.StartIndex > entities[i]!.EndIndex - entities[i]!.StartIndex);
            if (overlapping.Count > 0 && !replaces)
                continue;

            foreach (var i in overlapping)
                entities[i] = null;
            entities.Add(entity);
            Claim(owner, entity, entities.Count - 1);
        }

        var result = entities.OfType<Entity>().ToList();
        result.Sort((a, b) => a.StartIndex != b.StartIndex ? a.StartIndex.CompareTo(b.StartIndex) : a.EndIndex.CompareTo(b.EndIndex));
        return result;
    }

    private static void Claim(int[] owner, Entity entity, int index)
    {
        var start = Math.Clamp(entity.StartIndex, 0, owner.Length);
        var end = Math.Clamp(entity.EndIndex, start, owner.Length);
        Array.Fill(owner, index, start, end - start);
    }
}
