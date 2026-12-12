using System.Text.RegularExpressions;
using Mascoro.Core.Domain;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Detection;

namespace Mascoro.Infrastructure.Semantic;

/// <summary>
/// Sucht Restrisiken im Klartext (nicht durch Fundstellen geschützt). Modell (Organisationen, Orte) + Regeln
/// (Rollen mit Ortsbezug, Gesundheitsangaben). Bewusst vorsichtig formuliert: Ein Risiko ist ein Hinweis für den
/// Benutzer, keine automatische Schwärzung.
/// </summary>
internal static partial class SemanticRiskAnalyzer
{
    /// <summary>Mindest-Sicherheit des Modells für Organisations-/Ortshinweise.</summary>
    private const float ModelThreshold = 0.80f;

    /// <summary>Ortsteil einer Organisation („Stadtwerke“ + „Bad Berleburg“) darf unsicherer sein — der Ort allein
    /// wird erst ab <see cref="ModelThreshold"/> gemeldet.</summary>
    private const float JoinedLocationThreshold = 0.50f;

    /// <summary>Gattungswörter — „die Stadtwerke“ allein verraten niemanden, „Stadtwerke Witten“ schon.</summary>
    private static readonly HashSet<string> GenericOrganisations = new(StringComparer.OrdinalIgnoreCase)
    {
        "Stadtwerke", "Stadtwerk", "Gemeindewerke", "Wasserwerk", "Wasserwerke", "Wasserversorger", "Energieversorger",
        "Netzbetreiber", "Versorger", "Zweckverband", "Wasserverband", "Netzgesellschaft",
    };

    /// <summary>Fachkürzel aus Gas/Wasser, die das (auf Zeitungstexten trainierte) Modell für Orte/Organisationen hält
    /// (gefunden beim Angriffstest Phase 9: „Station GDRM ⟦Name⟧“).</summary>
    private static readonly HashSet<string> TechnicalTerms = new(StringComparer.OrdinalIgnoreCase)
    {
        "GDRM", "GDRMA", "GDRA", "GDR", "GDM", "ODR", "HD", "MD", "ND", "DN", "PN", "MOP", "MOPd", "MOPu", "SAV", "SBV",
        "SAE", "SSV", "KKS", "BHKW", "MSR", "SPS", "LWL", "PE", "PE-HD", "PVC", "GGG", "HA", "HAE", "ZRR", "Station", "Anlage",
        // Feldbezeichnungen vor einem Platzhalter („IBAN: Platzhalter“, gefunden beim Pipeline-Test Phase 10):
        "IBAN", "BIC", "ID", "UTM", "GIS", "Gauß-Krüger", "ETRS89", "WGS84", "Gateway", "SCADA", "SMGW", "IP", "URL", "PLZ",
    };

    /// <summary>Fachbegriff = in der Liste oder eine Kennungs-Bezeichnung („MaLo-ID“, „Steuer-ID“, „Betreiber-ID“).</summary>
    private static bool IsTechnicalTerm(string word) =>
        TechnicalTerms.Contains(word) || word.EndsWith("-ID", StringComparison.OrdinalIgnoreCase);

    /// <summary>Öffentliche Stellen und Regelwerksgeber verraten keinen Betreiber.</summary>
    private static readonly HashSet<string> PublicBodies = new(StringComparer.OrdinalIgnoreCase)
    {
        "DVGW", "DIN", "VDE", "DVS", "BNetzA", "Bundesnetzagentur", "BSI", "Feuerwehr", "Polizei", "THW", "TÜV", "DEKRA",
        "EU", "Bund", "Land",
    };

    private const string RoleExplanation = "Rolle mit Ortsbezug — meint eine bestimmte Person, auch ohne Namen.";
    private const string HealthExplanation = "Gesundheitsangabe — besondere Kategorie personenbezogener Daten (Art. 9 DSGVO).";
    private const string OrganisationExplanation = "Organisation im Klartext — kann den Betreiber oder Arbeitgeber verraten.";
    private const string LocationExplanation = "Ortsangabe im Klartext — grenzt Personen oder Anlagen ein.";

    public static IReadOnlyList<PrivacyRisk> Analyze(Document document, NerTagger tagger, CancellationToken cancellationToken)
    {
        try
        {
            var view = TextView.Create(document.RawText);
            var text = view.Text;
            var covered = new bool[document.RawText.Length];
            foreach (var e in document.Entities)
                Array.Fill(covered, true, e.StartIndex, Math.Min(e.EndIndex, covered.Length) - e.StartIndex);
            var references = ReferenceSpans.Find(text).ToList();

            var risks = new List<PrivacyRisk>();
            bool IsCovered(int start, int end)
            {
                var (s, e) = view.ToOriginal(start, end);
                return e > s && !covered.AsSpan(s, e - s).Contains(false);
            }

            void Add(PrivacyRiskKind kind, int start, int end, string explanation)
            {
                var (s, e) = view.ToOriginal(start, end);
                if (IsCovered(start, end))
                    return;   // vollständig geschützt
                if (references.Any(r => start >= r.Start && end <= r.End))
                    return;   // Regelwerksverweis
                risks.Add(new PrivacyRisk(kind, s, e, explanation));
            }

            var spans = JoinOrganisationsWithPlaces(text, tagger.Find(text, JoinedLocationThreshold, cancellationToken));
            foreach (var modelSpan in spans.Where(s => s.Score >= ModelThreshold))
            {
                if (WithoutTechnicalTerms(text, modelSpan) is not { } span)
                    continue;
                var value = text[span.Start..span.End].Trim();
                if (span.Kind == NerKind.Organisation && !PublicBodies.Contains(value) && !GenericOrganisations.Contains(value))
                    Add(PrivacyRiskKind.Organisation, span.Start, span.End, OrganisationExplanation);
                else if (span.Kind == NerKind.Location)
                    Add(PrivacyRiskKind.Location, span.Start, span.End, LocationExplanation);
            }

            foreach (Match role in Role().Matches(text))
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Ist der Ort schon geschützt („Station ⟦Platzhalter⟧“), meint die Rolle niemand Bestimmten mehr.
                if (PlaceAfter(text, role, spans) is { } place && !IsCovered(place.Start, place.End))
                    Add(PrivacyRiskKind.RoleWithPlace, role.Index, place.End, RoleExplanation);
            }

            foreach (Match health in Health().Matches(text))
                Add(PrivacyRiskKind.SpecialCategory, health.Index, health.Index + health.Length, HealthExplanation);

            return risks.OrderBy(r => r.StartIndex).ThenBy(r => r.Kind).ToList();
        }
        catch (RegexMatchTimeoutException)
        {
            throw new AnonymizationPipelineException("Die Risikoanalyse wurde wegen Zeitüberschreitung abgebrochen (möglicherweise präparierter Text).");
        }
    }

    /// <summary>Fachkürzel am Rand abschneiden („GDRM Nordtor“ → „Nordtor“); <c>null</c>, wenn nichts übrig bleibt.</summary>
    private static NerSpan? WithoutTechnicalTerms(string text, NerSpan span)
    {
        var words = WordRegex().Matches(text[span.Start..span.End]).ToList();
        var first = words.FindIndex(w => !IsTechnicalTerm(w.Value));
        var last = words.FindLastIndex(w => !IsTechnicalTerm(w.Value));
        if (first < 0)
            return null;
        return span with { Start = span.Start + words[first].Index, End = span.Start + words[last].Index + words[last].Length };
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+(?:-[\p{L}\p{N}]+)*", RegexOptions.None, 2000)]
    private static partial Regex WordRegex();

    /// <summary>„Stadtwerke“ (Organisation) + „Bad Berleburg“ (Ort) direkt dahinter = eine Organisation; ihre Sicherheit
    /// ist die der Organisation.</summary>
    private static List<NerSpan> JoinOrganisationsWithPlaces(string text, IReadOnlyList<NerSpan> spans)
    {
        var result = new List<NerSpan>();
        for (var i = 0; i < spans.Count; i++)
        {
            var span = spans[i];
            if (span.Kind == NerKind.Organisation && i + 1 < spans.Count && spans[i + 1].Kind == NerKind.Location
                && string.IsNullOrWhiteSpace(text[span.End..spans[i + 1].Start]))
            {
                result.Add(span with { End = spans[i + 1].End });
                i++;
                continue;
            }
            result.Add(span);
        }
        return result;
    }

    /// <summary>Der Ortsname (ohne „Station“, „von“ …), wenn er im selben Satz kurz nach der Rolle steht; sonst <c>null</c>.</summary>
    private static (int Start, int End)? PlaceAfter(string text, Match role, IReadOnlyList<NerSpan> spans)
    {
        var start = role.Index + role.Length;
        var sentenceEnd = text.IndexOfAny(['.', '!', '?', '\n', ';'], start);
        var limit = Math.Min(sentenceEnd < 0 ? text.Length : sentenceEnd, start + 60);
        if (limit <= start)
            return null;

        var model = spans.FirstOrDefault(s => s.Kind is NerKind.Location or NerKind.Organisation && s.Start >= start && s.End <= limit);
        if (model != default)
            return (model.Start, model.End);

        var window = text[start..limit];
        var place = PlaceWord().Match(window);
        if (!place.Success)
            place = PrepositionAndName().Match(window);
        if (!place.Success)
            return null;
        var name = place.Groups["name"];
        return (start + name.Index, start + name.Index + name.Length);
    }

    /// <summary>Rollen, die an einem Ort meist genau eine Person meinen. Zusammensetzungen wie „Betriebsleiter“,
    /// „Netzmeister“, „Bürgermeisterin“, „Geschäftsführer“ — aber nicht „Leiter“ allein (auch: Steigleiter).</summary>
    [GeneratedRegex(@"\b(?:\p{Lu}\p{Ll}+(?:leiter|meister|führer|vorsteher|wart|beauftragte)|Mieter|Eigentümer|Bewohner|Anwohner|Inhaber|Pächter|Pfarrer|Vorstand|Vorsitzende)(?:in|innen|r)?\b",
        RegexOptions.None, 2000)]
    private static partial Regex Role();

    /// <summary>Ortswort + Name („Station Nordtor“) oder Straßenname („Ahornallee“); „Station“ allein meint keinen Ort.</summary>
    [GeneratedRegex(@"\b(?:Station|Anlage|Wasserwerk|Klärwerk|Pumpwerk|Werk|Gemeinde|Stadt|Ortsteil|Haus)\s+(?<name>\p{Lu}[\p{L}-]*)|(?<name>\b\p{Lu}\p{L}*(?:straße|str\.|allee|weg|platz|gasse|ring|damm|ufer)\b)",
        RegexOptions.None, 2000)]
    private static partial Regex PlaceWord();

    [GeneratedRegex(@"^\s+(?:von|vom|aus|in|im|am|der|des)\s+(?:der\s+|dem\s+|den\s+)?(?!(?:Station|Anlage|Wasserwerk|Klärwerk|Pumpwerk|Werk|Gemeinde|Stadt|Ortsteil|Haus)\b)(?<name>\p{Lu}[\p{L}-]+)", RegexOptions.None, 2000)]
    private static partial Regex PrepositionAndName();

    /// <summary>Gesundheitsangaben, die bei Versorgern vorkommen (Vorrangkunden bei Sperrungen, Zugang zur Wohnung).</summary>
    [GeneratedRegex(@"\b\p{L}*(?:dialyse|beatmung|sauerstoffgerät|sauerstoffversorgung|rollstuhl|pflegebedürftig|pflegegrad|bettlägerig|schwerbehindert|behinderung|demenz|dement|erkrank|krankheit|diagnose|schwanger|chemotherapie|insulin|herzschrittmacher|blind|gehörlos)\p{L}*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
    private static partial Regex Health();
}
