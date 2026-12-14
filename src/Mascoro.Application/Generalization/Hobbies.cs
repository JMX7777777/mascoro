namespace Mascoro.Application.Generalization;

/// <summary>
/// Phase 21: eigene, handgeschriebene Liste seltener Hobbys mit Gruppe („Falknerei“ → „Tierhobby“). Häufige Hobbys (≥ 1 % der
/// Bevölkerung ≈ 800 000 Menschen — dann gibt es selbst in einer Kleinstadt rund 100 davon) verraten niemanden und stehen
/// nicht in der Liste; die ausdrücklich geprüften stehen mit Beleg in <see cref="Common"/>. Nur Tätigkeiten, keine Personenwörter
/// („Imkerei“, nicht „Imker“ — das ist ein Beruf). Deutsch nur in der Schreibweise der Liste (Substantiv groß), Englisch Groß/klein egal,
/// nur ganze Wörter. Mehrdeutige Wörter fehlen bewusst: „Schach“ („in Schach halten“), „Polo“ (Auto), englisch „bridge“, „fencing“ (Zaun), „caving“ (einstürzen),
/// „curling“ (Lockenstab), „rowing“ (Streit), „harp“, „Rugby“ (Stadt).
/// </summary>
internal static class Hobbies
{
    /// <summary>Ab so vielen Ausübenden gilt ein Hobby als häufig (1 % von rund 84 Mio.).</summary>
    internal const int CommonThreshold = 800_000;

    private static readonly (string German, string English)[] Groups =
    [
        ("Sporthobby", "Sports hobby"),
        ("Tierhobby", "Animal hobby"),
        ("Handwerkshobby", "Craft hobby"),
        ("Musikhobby", "Music hobby"),
        ("Sammelhobby", "Collecting hobby"),
        ("Naturhobby", "Nature hobby"),
        ("Technikhobby", "Tech hobby"),
        ("Kunsthobby", "Art hobby"),
        ("Spielhobby", "Game hobby"),
    ];

    // Je Gruppe: deutsche Wörter | englische Wörter (mehrteilige mit Leerzeichen, durch „|“ getrennt).
    private static readonly (string German, string English)[] Lists =
    [
        ("Bogenschießen|Fechten|Rudern|Segelfliegen|Fallschirmspringen|Gleitschirmfliegen|Drachenfliegen|Kanupolo|Curling|Lacrosse|" +
         "Kitesurfen|Apnoetauchen|Orientierungslauf|Triathlon|Kendo|Aikido|Biathlon|Skispringen|Sportschießen|Unterwasserrugby",
         "archery|skydiving|paragliding|hang gliding|lacrosse|kitesurfing|freediving|orienteering|" +
         "triathlon|kendo|aikido|biathlon|ski jumping"),
        ("Falknerei|Imkerei|Taubenzucht|Brieftaubenzucht|Kaninchenzucht|Geflügelzucht|Aquaristik|Terraristik|Vogelzucht|Hundezucht|Pferdezucht",
         "falconry|beekeeping|pigeon racing|pigeon fancying|fishkeeping|dog breeding|horse breeding"),
        ("Drechseln|Schmieden|Klöppeln|Glasblasen|Töpfern|Holzschnitzen|Buchbinden|Korbflechten|Weben|Goldschmieden|Lederhandwerk",
         "woodturning|blacksmithing|lacemaking|glassblowing|pottery|woodcarving|bookbinding|basket weaving|leatherworking"),
        ("Dudelsack|Didgeridoo|Alphorn|Theremin|Harfe|Fagott|Oboe|Tuba|Drehleier|Zither|Hackbrett",
         "bagpipes|didgeridoo|alphorn|theremin|bassoon|oboe|tuba|hurdy-gurdy|zither"),
        ("Philatelie|Numismatik|Briefmarkensammeln|Münzsammeln|Briefmarkensammlung|Münzsammlung|Mineraliensammlung",
         "philately|numismatics|stamp collecting|coin collecting"),
        ("Höhlenforschung|Vogelbeobachtung|Bonsai|Orchideenzucht|Sternbeobachtung|Fossiliensuche",
         "spelunking|birdwatching|birding|bonsai|stargazing|fossil hunting"),
        ("Amateurfunk|Modellflug|Modellbau|Modelleisenbahn|Funkamateur",
         "ham radio|amateur radio|model railway|model railroad|model aircraft"),
        ("Kalligrafie|Kalligraphie|Bildhauerei|Aquarellmalerei|Origami|Scherenschnitt|Seidenmalerei|Glasmalerei",
         "calligraphy|sculpting|origami|watercolour painting|watercolor painting"),
        ("Speedcubing|Cosplay|Zauberkunst|Tabletop|Liverollenspiel",
         "speedcubing|cosplay|larping|stage magic"),
    ];

    /// <summary>
    /// Geprüfte häufige Hobbys mit Beleg (Vereinsmitglieder sind eine Untergrenze der Ausübenden). Stehen nie in der Liste.
    /// </summary>
    internal static IReadOnlyList<(string Word, int People, string Source)> Common { get; } =
    [
        ("Fußball", 7_707_207, "DOSB Bestandserhebung 2024 (Stand 1.1.2024), Deutscher Fußball-Bund"),
        ("Turnen", 5_063_572, "DOSB Bestandserhebung 2024 (Stand 1.1.2024), Deutscher Turner-Bund"),
        ("Tennis", 1_491_386, "DOSB Bestandserhebung 2024 (Stand 1.1.2024), Deutscher Tennis Bund"),
    ];

    private static readonly Dictionary<string, (int Group, bool English)> ByWord = Build();
    private static readonly int LongestWordCount = ByWord.Keys.Max(k => k.Count(c => c == ' ') + 1);

    /// <summary>Alle Einträge der Liste (beide Sprachen).</summary>
    internal static IReadOnlyCollection<string> Words => ByWord.Keys;

    /// <summary>Alle Gruppen-Bezeichnungen einer Sprache.</summary>
    internal static IReadOnlyList<string> AllLabels(bool english) => Groups.Select(g => english ? g.English : g.German).ToList();

    /// <summary>Fundstellen in Textreihenfolge mit Hobby-Gruppe als Bezeichnung.</summary>
    public static IReadOnlyList<(int Start, int End, string Label)> Find(string text, bool english)
    {
        ArgumentNullException.ThrowIfNull(text);
        var words = SplitWords(text);
        var found = new List<(int Start, int End, string Label)>();
        for (var i = 0; i < words.Count; i++)
        {
            for (var n = Math.Min(LongestWordCount, words.Count - i); n >= 1; n--)
            {
                if (!Joined(text, words, i, n))
                    continue;
                var (start, end) = (words[i].Start, words[i + n - 1].End);
                var candidate = text[start..end];
                if (!ByWord.TryGetValue(candidate, out var entry) || (!entry.English && !GermanExact.Contains(candidate)))
                    continue;   // deutsch: nur in Schreibweise der Liste
                var (german, englishLabel) = Groups[entry.Group];
                found.Add((start, end, english ? englishLabel : german));
                i += n - 1;
                break;
            }
        }
        return found;
    }

    private static readonly HashSet<string> GermanExact = new(Lists.SelectMany(l => l.German.Split('|')), StringComparer.Ordinal);

    private static Dictionary<string, (int Group, bool English)> Build()
    {
        var map = new Dictionary<string, (int Group, bool English)>(StringComparer.OrdinalIgnoreCase);
        for (var g = 0; g < Lists.Length; g++)
        {
            foreach (var word in Lists[g].German.Split('|'))
                map.Add(word, (g, false));
            foreach (var word in Lists[g].English.Split('|'))
                map[word] = (g, true);   // gleiches Wort in beiden Sprachen („Curling“, „Origami“): Groß/klein egal
        }
        return map;
    }

    private static bool Joined(string text, List<(int Start, int End)> words, int i, int n)
    {
        for (var k = i; k < i + n - 1; k++)
        {
            if (words[k + 1].Start != words[k].End + 1 || text[words[k].End] != ' ')
                return false;
        }
        return true;
    }

    private static List<(int Start, int End)> SplitWords(string text)
    {
        var words = new List<(int Start, int End)>();
        var start = -1;
        for (var i = 0; i <= text.Length; i++)
        {
            var inWord = i < text.Length && (char.IsLetter(text[i]) || (text[i] == '-' && start >= 0));
            if (inWord && start < 0)
                start = i;
            else if (!inWord && start >= 0)
            {
                words.Add((start, i));
                start = -1;
            }
        }
        return words;
    }
}
