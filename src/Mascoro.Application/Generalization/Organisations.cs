namespace Mascoro.Application.Generalization;

/// <summary>
/// Phase 20: grobe Bezeichnung für einen Organisationsnamen — Art (aus Schlüsselwörtern im Namen) und, wenn ein eindeutiger deutscher
/// Ort im Namen steht, das Bundesland. Seltene Arten nennen das Land nur mit Beleg für mindestens 5 (<see cref="OrganisationCounts"/>);
/// Stadtstaaten nie. Unbekannte Art → „Unternehmen“ (Rechtsform im Namen) oder „Organisation“. Rät nie.
/// </summary>
internal static class Organisations
{
    private enum Match { Exact, Prefix, Suffix, Any }

    private sealed record Kind(string German, string English, bool Rare, (string Word, Match How)[] Keywords);

    private static (string, Match)[] K(string words, Match how) =>
        words.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => (w, how)).ToArray();

    // Reihenfolge = Vorrang: „Universitätsklinikum“ ist ein Krankenhaus, „Fachhochschule“ keine Schule, „Kreissparkasse“ keine Behörde.
    private static readonly Kind[] Kinds =
    [
        new("Krankenhaus", "Hospital", true, [.. K("klinikum klinik kliniken krankenhaus hospital uniklinik infirmary", Match.Any), .. K("spital", Match.Suffix)]),
        new("Pflegeeinrichtung", "Care home", false, [.. K("pflege seniorenheim altenheim seniorenzentrum seniorenresidenz nursing", Match.Any)]),
        new("Hochschule", "University", true, [.. K("hochschule universität university polytechnic", Match.Any), .. K("uni", Match.Exact)]),
        new("Kindertagesstätte", "Nursery", false, [.. K("kindergarten kindertagesstätte nursery preschool", Match.Any), .. K("kita hort", Match.Exact), .. K("krippe", Match.Suffix)]),
        new("Schule", "School", false, [.. K("schule gymnasium schulzentrum school", Match.Any), .. K("academy", Match.Exact)]),
        new("Wasserversorger", "Water supplier", true, [.. K("wasser water", Match.Any)]),
        new("Energieversorger", "Energy supplier", true,
            [.. K("stadtwerk gemeindewerk energie gaswerk elektrizitätswerk utilities energy electricity", Match.Any), .. K("netz netze strom power gas", Match.Exact)]),
        new("Bank", "Bank", false, [.. K("bank sparkasse", Match.Any)]),
        new("Versicherung", "Insurer", false, [.. K("versicherung krankenkasse insurance insurer", Match.Any), .. K("aok barmer", Match.Exact)]),
        new("Flughafen", "Airport", true, [.. K("flughafen airport flugplatz", Match.Any)]),
        new("Hafen", "Port", true, [.. K("hafen harbour harbor", Match.Any), .. K("port", Match.Exact)]),
        new("Verkehrsbetrieb", "Transport company", true,
            [.. K("verkehrsbetrieb verkehrsgesellschaft nahverkehr transport", Match.Any), .. K("verkehrs", Match.Prefix), .. K("bahn", Match.Suffix), .. K("bus buses rail transit", Match.Exact)]),
        new("Arztpraxis", "Medical practice", false, [.. K("praxis arztpraxis zahnarzt", Match.Any), .. K("ärzte", Match.Suffix), .. K("mvz surgery practice medical", Match.Exact)]),
        new("Handwerksbetrieb", "Trade business", false,
            [.. K("sanitär heizung bäckerei backstube metzgerei fleischerei tischlerei schreinerei dachdecker dachdeckerei zimmerei schlosserei glaserei gartenbau haustechnik installation bauunternehmen baugeschäft friseur frisör handwerk plumbing plumbers bakery builders roofing joinery carpentry electricians", Match.Any),
             .. K("elektro maler", Match.Prefix), .. K("bau kfz electrical", Match.Exact)]),
        new("Geschäft", "Shop", false,
            [.. K("supermarkt apotheke autohaus boutique buchhandlung drogerie kaufhaus shop pharmacy supermarket", Match.Any),
             .. K("markt laden handel", Match.Suffix), .. K("getränke", Match.Prefix), .. K("store stores market", Match.Exact)]),
        new("Behörde", "Public authority", false,
            [.. K("stadtverwaltung gemeindeverwaltung rathaus ministerium jobcenter landkreis bezirksregierung regierungspräsidium council ministry", Match.Any),
             .. K("amt verwaltung", Match.Suffix), .. K("gemeinde stadt kreis department authority borough", Match.Exact)]),
        new("Verein", "Association", false,
            [.. K("verein stiftung club association society foundation charity", Match.Any), .. K("verband", Match.Suffix),
             .. K("e.v. ev sv tsv fc vfb vfl", Match.Exact)]),
    ];

    private static readonly HashSet<string> LegalForms = new(StringComparer.OrdinalIgnoreCase)
    {
        "gmbh", "ag", "kg", "ohg", "gbr", "ug", "mbh", "se", "kgaa", "ltd", "ltd.", "inc", "inc.", "plc", "llc", "co", "co.", "corp", "corp.",
    };

    private static readonly Kind Company = new("Unternehmen", "Company", false, []);
    private static readonly Kind Unknown = new("Organisation", "Organisation", false, []);

    private static readonly char[] Separators = [' ', '\t', '\n', '\r', '-', '/', '&', '+'];
    private static readonly char[] Spaces = [' ', '\t', '\n', '\r'];

    /// <summary>Grobe Bezeichnung für <paramref name="name"/>, höchstens 5 Wörter.</summary>
    public static string Describe(string name, bool english)
    {
        ArgumentNullException.ThrowIfNull(name);
        var (kind, keywordWords) = KindOf(name);
        var state = StateIn(name, keywordWords);
        var label = english ? kind.English : kind.German;
        if (state is null)
            return label;

        var stateName = PlaceNames.StateName(state, english);
        if (stateName is null || (kind.Rare && !OrganisationCounts.Allows(kind.German, state)))
            return english ? $"{label} in Germany" : $"{label} in Deutschland";
        return $"{label} in {stateName}";
    }

    /// <summary>Allgemeine Wörter, die vor einem Ortsnamen keine Organisation anzeigen („Stadt Celle“, „Markt Indersdorf“).</summary>
    private static readonly HashSet<string> NotBeforePlaces = new(StringComparer.OrdinalIgnoreCase) { "stadt", "gemeinde", "kreis", "landkreis", "markt", "amt" };

    /// <summary>Ist <paramref name="word"/> ein Art-Wort („Klinikum“, „Airport“), das zusammen mit einem Ort eine Organisation bildet?</summary>
    internal static bool IsKindWord(string word)
    {
        var clean = Clean(word);
        if (clean.Length < 2 || NotBeforePlaces.Contains(clean))
            return false;
        var lower = clean.ToLowerInvariant();
        return Kinds.Any(k => k.Keywords.Any(kw => Matches(clean, lower, kw.Word, kw.How)));
    }

    /// <summary>Für Tests: jede Bezeichnung, die <see cref="Describe"/> vergeben kann.</summary>
    internal static IEnumerable<string> AllLabels(bool english)
    {
        var states = PlaceNames.AreaStates.Select(s => PlaceNames.StateName(s, english)!).Append(english ? "Germany" : "Deutschland").ToList();
        foreach (var kind in Kinds.Append(Company).Append(Unknown))
        {
            var label = english ? kind.English : kind.German;
            yield return label;
            foreach (var state in states)
                yield return $"{label} in {state}";
        }
    }

    private static (Kind Kind, HashSet<string> KeywordWords) KindOf(string name)
    {
        var words = name.Split(Separators, StringSplitOptions.RemoveEmptyEntries).Select(Clean).Where(w => w.Length > 0).ToList();
        foreach (var kind in Kinds)
        {
            var hits = words.Where(w => kind.Keywords.Any(k => Matches(w, w.ToLowerInvariant(), k.Word, k.How))).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (hits.Count > 0)
                return (kind, hits);
        }
        return (words.Any(LegalForms.Contains) ? Company : Unknown, []);
    }

    private static bool Matches(string word, string lower, string keyword, Match how)
    {
        if (lower == keyword || lower.TrimEnd('.') == keyword.TrimEnd('.'))
            return true;
        if (how == Match.Exact || lower.Length <= keyword.Length)
            return false;
        var compound = how switch
        {
            Match.Prefix => lower.StartsWith(keyword, StringComparison.Ordinal),
            Match.Suffix => lower.EndsWith(keyword, StringComparison.Ordinal),
            _ => lower.StartsWith(keyword, StringComparison.Ordinal) || lower.EndsWith(keyword, StringComparison.Ordinal),
        };
        // Ein Ortsname ist nie eine Art („Neumarkt“ ist kein Geschäft).
        return compound && PlaceNames.StateOf(word) is null;
    }

    /// <summary>Land des ersten eindeutigen Orts im Namen — längste Wortfolge zuerst, Art-Wörter zählen nicht als Ort.</summary>
    private static string? StateIn(string name, HashSet<string> keywordWords)
    {
        var words = name.Split(Spaces, StringSplitOptions.RemoveEmptyEntries).Select(Clean).Where(w => w.Length > 0).ToList();
        for (var length = Math.Min(3, words.Count); length >= 1; length--)
            for (var i = 0; i + length <= words.Count; i++)
            {
                if (length == 1 && keywordWords.Contains(words[i]))
                    continue;
                var state = PlaceNames.StateOf(string.Join(' ', words.Skip(i).Take(length)));
                if (state is not null)
                    return state;
            }
        return null;
    }

    private static string Clean(string word) => word.Trim(',', ';', ':', '(', ')', '"', '\'', '„', '“', '”', '‚', '‘', '’');
}
