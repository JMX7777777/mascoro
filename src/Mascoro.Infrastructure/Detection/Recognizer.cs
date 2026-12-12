using Mascoro.Core.Domain;

namespace Mascoro.Infrastructure.Detection;

/// <summary>Fundstelle in der bereinigten Sicht (<see cref="TextView.Text"/>).</summary>
/// <param name="Strength">Bei gleich langen, überlappenden Fundstellen gewinnt die stärkere
/// (z. B. „Kundennummer: …“ mit Stichwort vor einer reinen Prüfziffern-Vermutung).</param>
internal readonly record struct Candidate(EntityType Type, int Start, int End, int Strength = 1)
{
    public int Length => End - Start;
}

/// <summary>Ein Erkenner für eine Art von Angaben. Muss zustandslos und threadsicher sein.</summary>
internal abstract class Recognizer
{
    public abstract IEnumerable<Candidate> Find(string text, CancellationToken cancellationToken);
}
