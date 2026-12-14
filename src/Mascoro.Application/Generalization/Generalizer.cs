using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Core.Domain;

namespace Mascoro.Application.Generalization;

/// <summary>
/// Phase 19–21: sammelt, was sich vergröbern lässt — Organisationen, Haustiernamen, Orte (nur vom Modell erkannte), tagesgenaue Daten, Berufe, seltene Hobbys — und macht daraus
/// Entitäten mit grober Bezeichnung. Schon Geschütztes wird nie angefasst. Vorrang bei Überlappung: Organisation, Haustier, Ort, Datum, Beruf, Hobby.
/// </summary>
internal static class Generalizer
{
    public static IReadOnlyList<(GeneralizationCandidate Candidate, int Start, int End)> Find(
        Document document, IEnumerable<PrivacyRisk> risks, ProcessingMode mode, bool english)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(risks);
        var text = document.RawText;
        var found = new List<(GeneralizationCandidate Candidate, int Start, int End)>();

        void Add(int start, int end, string label, EntityType type)
        {
            if (end <= start || document.Entities.Any(e => start < e.EndIndex && e.StartIndex < end) || found.Any(f => start < f.End && f.Start < end))
                return;
            found.Add((new GeneralizationCandidate(text[start..end], label, type), start, end));
        }

        var all = risks.ToList();
        // Phase 20: Organisationen vor Orten — der Ort im Namen („Stadtwerke Celle“) wird mit dem Namen vergröbert.
        foreach (var organisation in all.Where(r => r.Kind == PrivacyRiskKind.Organisation))
        {
            var (start, end) = Trim(text, organisation.StartIndex, Math.Min(organisation.EndIndex, text.Length));
            Add(start, end, Organisations.Describe(text[start..end], english), EntityType.Organisation);
        }
        foreach (var (start, end) in OrganisationFinder.Find(text, all))
            Add(start, end, Organisations.Describe(text[start..end], english), EntityType.Organisation);
        // Phase 21: Haustier vor Ort — hält das Modell „Bello“ für einen Ort, gewinnt das klare Muster „Hund + Name“.
        foreach (var pet in Pets.Find(text, english))
            Add(pet.Start, pet.End, pet.Label, EntityType.Pet);
        foreach (var place in all.Where(r => r.Kind == PrivacyRiskKind.Location))
        {
            var (start, end) = Trim(text, place.StartIndex, Math.Min(place.EndIndex, text.Length));
            Add(start, end, PlaceNames.Describe(text[start..end], english), EntityType.Place);
        }
        foreach (var date in DateFinder.Find(text, yearOnly: mode == ProcessingMode.CriticalInfrastructure, english))
            Add(date.Start, date.End, date.Label, EntityType.EventDate);
        foreach (var job in Occupations.Find(text, english))
            Add(job.Start, job.End, job.Label, EntityType.Occupation);
        foreach (var hobby in Hobbies.Find(text, english))
            Add(hobby.Start, hobby.End, hobby.Label, EntityType.Hobby);

        return found.OrderBy(f => f.Start).ToList();
    }

    /// <summary>Entitäten für die gewählten Angaben — an jeder Stelle, an der derselbe Wert als ganzes Wort steht.</summary>
    public static Document Apply(Document document, IEnumerable<GeneralizationCandidate> chosen)
    {
        ArgumentNullException.ThrowIfNull(document);
        var text = document.RawText;
        var entities = document.Entities.ToList();
        foreach (var candidate in chosen.DistinctBy(c => c.Original).OrderByDescending(c => c.Original.Length))
        {
            var value = candidate.Original;
            for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + 1, StringComparison.Ordinal))
            {
                var end = i + value.Length;
                if (!WholeWord(text, i, end) || entities.Any(e => i < e.EndIndex && e.StartIndex < end))
                    continue;
                entities.Add(new Entity(candidate.Type, i, end, value) { Label = candidate.Label });
            }
        }
        return new Document(document.Id, document.FilePath, document.RawText, entities.OrderBy(e => e.StartIndex).ToList());
    }

    private static bool WholeWord(string text, int start, int end) =>
        (start == 0 || !char.IsLetterOrDigit(text[start - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end]));

    private static (int Start, int End) Trim(string text, int start, int end)
    {
        while (start < end && !char.IsLetterOrDigit(text[start]))
            start++;
        while (end > start && !char.IsLetterOrDigit(text[end - 1]))
            end--;
        return (start, end);
    }
}
