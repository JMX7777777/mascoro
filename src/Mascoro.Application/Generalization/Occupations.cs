namespace Mascoro.Application.Generalization;

/// <summary>
/// Phase 19: eigene, handgeschriebene Berufsliste (keine fremde Liste → keine Lizenzfrage). Deutsche Einträge werden nur als
/// Substantiv gefunden (großer Anfangsbuchstabe), weibliche Formen werden gebildet (-in; Ausnahmen ausdrücklich). Englische Einträge
/// sind kleingeschrieben und unabhängig von Groß/klein. Nur ganze Wörter; mehrdeutige Alltagswörter („Leiter“, „Koch“) fehlen bewusst.
/// </summary>
internal static class Occupations
{
    internal sealed record Entry(string Word, int Group, bool English);

    private static readonly (string German, string English)[] Groups =
    [
        ("Handwerksberuf", "Skilled trade"),
        ("Technischer Beruf", "Technical job"),
        ("Gesundheitsberuf", "Healthcare job"),
        ("Pflegeberuf", "Care job"),
        ("Lehrberuf", "Teaching job"),
        ("Rechtsberuf", "Legal job"),
        ("Kaufmännischer Beruf", "Business job"),
        ("Verwaltungsberuf", "Administrative job"),
        ("Sicherheitsberuf", "Security job"),
        ("Leitungsfunktion", "Management role"),
        ("Landwirtschaftlicher Beruf", "Farming job"),
        ("Sozialer Beruf", "Social work job"),
    ];

    // Je Gruppe: deutsche männliche Formen (weibliche werden gebildet) | englische Wörter.
    private static readonly (string German, string English)[] Words =
    [
        ("Elektriker Elektroniker Installateur Klempner Maurer Zimmermann Dachdecker Tischler Schreiner Maler Lackierer Fliesenleger " +
         "Schlosser Schweißer Mechaniker Mechatroniker Bäcker Fleischer Metzger Friseur Glaser Gerüstbauer Heizungsbauer Rohrleitungsbauer " +
         "Anlagenmechaniker Kfz-Mechaniker Elektromeister Brunnenbauer Steinmetz Raumausstatter",
         "electrician plumber bricklayer carpenter joiner roofer painter welder mechanic baker butcher hairdresser glazier tiler locksmith pipefitter"),
        ("Ingenieur Techniker Informatiker Programmierer Softwareentwickler Systemadministrator Netzwerktechniker Elektroingenieur " +
         "Bauingenieur Vermessungsingenieur Chemiker Physiker Laborant Konstrukteur Technischer Zeichner Netzmeister Rohrnetzmeister " +
         "Wassermeister Anlagenführer Prüfingenieur Sachverständiger Gutachter",
         "engineer technician programmer developer surveyor chemist physicist draughtsman draftsman inspector"),
        ("Arzt Zahnarzt Tierarzt Hausarzt Facharzt Chirurg Apotheker Psychotherapeut Psychologe Physiotherapeut Ergotherapeut Logopäde " +
         "Hebamme Sanitäter Notarzt Rettungssanitäter Notfallsanitäter Optiker Hörgeräteakustiker Zahntechniker Heilpraktiker Radiologe",
         "doctor physician surgeon dentist pharmacist psychologist psychotherapist physiotherapist midwife paramedic optician radiologist"),
        ("Krankenpfleger Altenpfleger Pflegefachmann Pflegehelfer Pflegedienstleiter Gesundheitspfleger Kinderkrankenpfleger Pflegekraft " +
         "Betreuungskraft Heimleiter",
         "nurse carer caregiver"),
        ("Lehrer Grundschullehrer Gymnasiallehrer Berufsschullehrer Professor Dozent Ausbilder Erzieher Schulleiter Referendar Tutor " +
         "Trainer Kindergärtner",
         "teacher lecturer instructor headteacher principal"),
        ("Rechtsanwalt Anwalt Notar Richter Staatsanwalt Justiziar Rechtspfleger Gerichtsvollzieher Steuerberater Wirtschaftsprüfer " +
         "Rechtsreferendar Fachanwalt",
         "lawyer solicitor barrister attorney notary prosecutor"),
        ("Kaufmann Einzelhandelskaufmann Industriekaufmann Bankkaufmann Versicherungskaufmann Buchhalter Bilanzbuchhalter Controller " +
         "Verkäufer Vertriebsmitarbeiter Außendienstmitarbeiter Einkäufer Makler Immobilienmakler Unternehmer Händler Kassierer Bankberater",
         "accountant bookkeeper salesman saleswoman cashier broker entrepreneur merchant retailer banker"),
        ("Sachbearbeiter Verwaltungsangestellter Beamter Bürokaufmann Sekretär Assistent Bürgermeister Amtsleiter Disponent " +
         "Personalreferent Referent Schreibkraft Stadtrat Kämmerer",
         "clerk secretary receptionist administrator officer councillor mayor"),
        ("Polizist Polizeibeamter Kommissar Feuerwehrmann Wachmann Sicherheitsmitarbeiter Soldat Offizier Pförtner Detektiv " +
         "Brandmeister Wachleiter Zollbeamter",
         "policeman policewoman firefighter soldier detective constable"),
        ("Betriebsleiter Abteilungsleiter Geschäftsführer Werkleiter Bereichsleiter Teamleiter Gruppenleiter Schichtleiter Vorstand " +
         "Direktor Prokurist Filialleiter Projektleiter Bauleiter Standortleiter Netzleiter Vorarbeiter Werksleiter",
         "manager director supervisor foreman chairman chairwoman executive"),
        ("Landwirt Bauer Gärtner Winzer Förster Forstwirt Fischer Imker Schäfer Tierwirt Melker Agrarwirt Jäger",
         "farmer gardener forester fisherman beekeeper shepherd winemaker"),
        ("Sozialarbeiter Sozialpädagoge Heilerziehungspfleger Jugendbetreuer Seelsorger Pfarrer Pastor Diakon Streetworker " +
         "Familienhelfer Schulsozialarbeiter Bewährungshelfer",
         "chaplain priest vicar counsellor counselor"),
    ];

    private static readonly Dictionary<string, string> Feminine = new(StringComparer.Ordinal)
    {
        ["Arzt"] = "Ärztin", ["Zahnarzt"] = "Zahnärztin", ["Tierarzt"] = "Tierärztin", ["Hausarzt"] = "Hausärztin",
        ["Facharzt"] = "Fachärztin", ["Notarzt"] = "Notärztin", ["Anwalt"] = "Anwältin", ["Rechtsanwalt"] = "Rechtsanwältin",
        ["Fachanwalt"] = "Fachanwältin", ["Staatsanwalt"] = "Staatsanwältin", ["Bauer"] = "Bäuerin",
        ["Kaufmann"] = "Kauffrau", ["Einzelhandelskaufmann"] = "Einzelhandelskauffrau", ["Industriekaufmann"] = "Industriekauffrau",
        ["Bankkaufmann"] = "Bankkauffrau", ["Versicherungskaufmann"] = "Versicherungskauffrau", ["Bürokaufmann"] = "Bürokauffrau",
        ["Feuerwehrmann"] = "Feuerwehrfrau", ["Wachmann"] = "Wachfrau", ["Zimmermann"] = "Zimmerin", ["Pflegefachmann"] = "Pflegefachfrau",
        ["Beamter"] = "Beamtin", ["Polizeibeamter"] = "Polizeibeamtin", ["Zollbeamter"] = "Zollbeamtin",
        ["Verwaltungsangestellter"] = "Verwaltungsangestellte", ["Sachverständiger"] = "Sachverständige",
        ["Psychologe"] = "Psychologin", ["Radiologe"] = "Radiologin", ["Logopäde"] = "Logopädin", ["Sozialpädagoge"] = "Sozialpädagogin",
        ["Chirurg"] = "Chirurgin", ["Hebamme"] = "Entbindungspfleger", ["Pflegekraft"] = "", ["Betreuungskraft"] = "", ["Schreibkraft"] = "",
        ["Vorstand"] = "", ["Technischer Zeichner"] = "Technische Zeichnerin", ["Kindergärtner"] = "Kindergärtnerin", ["Gärtner"] = "Gärtnerin",
        ["Melker"] = "Melkerin", ["Tutor"] = "Tutorin",
    };

    /// <summary>Alle Einträge (Wort, Gruppe, englisch?).</summary>
    internal static IReadOnlyList<Entry> Entries { get; } = Build();

    private static readonly Dictionary<string, Entry> ByWord = Entries.ToDictionary(e => e.Word, StringComparer.OrdinalIgnoreCase);
    private static readonly int LongestWordCount = Entries.Max(e => e.Word.Count(c => c == ' ') + 1);

    /// <summary>Fundstellen in Textreihenfolge mit Berufsgruppe als Bezeichnung.</summary>
    public static IReadOnlyList<(int Start, int End, string Label)> Find(string text, bool english)
    {
        ArgumentNullException.ThrowIfNull(text);
        var words = SplitWords(text);
        var found = new List<(int Start, int End, string Label)>();
        for (var i = 0; i < words.Count; i++)
        {
            for (var n = Math.Min(LongestWordCount, words.Count - i); n >= 1; n--)
            {
                var start = words[i].Start;
                var end = words[i + n - 1].End;
                if (!Joined(text, words, i, n))
                    continue;
                var candidate = text[start..end];
                if (!ByWord.TryGetValue(candidate, out var entry))
                    continue;
                if (!entry.English && !candidate.Equals(entry.Word, StringComparison.Ordinal))
                    continue;   // deutsch: nur in Schreibweise der Liste (Substantiv groß)
                var (german, englishLabel) = Groups[entry.Group];
                found.Add((start, end, english ? englishLabel : german));
                i += n - 1;
                break;
            }
        }
        return found;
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
                words.Add((start, text[i - 1] == '-' ? i - 1 : i));
                start = -1;
            }
        }
        return words;
    }

    private static List<Entry> Build()
    {
        var entries = new List<Entry>();
        for (var g = 0; g < Words.Length; g++)
        {
            foreach (var word in Split(Words[g].German))
            {
                entries.Add(new Entry(word, g, English: false));
                var feminine = Feminine.TryGetValue(word, out var f) ? f : word + "in";
                if (feminine.Length > 0)
                    entries.Add(new Entry(feminine, g, English: false));
            }
            foreach (var word in Words[g].English.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                entries.Add(new Entry(word, g, English: true));
        }
        return entries;
    }

    /// <summary>Deutsche Liste: Leerzeichen trennt Einträge, außer bei bekannten Mehrwort-Berufen.</summary>
    private static IEnumerable<string> Split(string list)
    {
        const string multi = "Technischer Zeichner";
        if (list.Contains(multi, StringComparison.Ordinal))
        {
            yield return multi;
            list = list.Replace(multi, "", StringComparison.Ordinal);
        }
        foreach (var word in list.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            yield return word;
    }
}
