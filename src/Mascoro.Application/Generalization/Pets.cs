namespace Mascoro.Application.Generalization;

/// <summary>
/// Phase 21: findet Namen von Haustieren. Ein Name zählt nur mit klarem Zeichen davor: besitzanzeigendes Wort + Tierwort
/// („unser Kater Moritz“, „my dog Max“) oder Tierwort + Nennwort („Hund namens Rex“, „cat called Luna“). Mit Artikel allein
/// („dem Hund Futter“, „den Hund Gassi“) ist ein großes Wort im Deutschen meist ein Hauptwort — darum dann nichts.
/// Ersetzt wird nur der Name (1–2 großgeschriebene Wörter); das Tierwort bleibt.
/// </summary>
internal static class Pets
{
    private static readonly HashSet<string> GermanAnimals = new(
        ("Hund Hündin Welpe Rüde Katze Kater Kätzchen Pferd Stute Hengst Wallach Pony Fohlen Kaninchen Hase Meerschweinchen Hamster " +
         "Wellensittich Papagei Kanarienvogel Vogel Schildkröte Esel Ziege Schaf Huhn Hahn Frettchen Ratte Maus Schlange Leguan " +
         "Dackel Pudel Mops Labrador Terrier Collie Husky Kuh").Split(' '), StringComparer.Ordinal);

    // Zusammensetzungen: „Schäferhund“, „Familienhund“, „Hauskatze“, „Reitpferd“.
    private static readonly string[] GermanAnimalEndings = ["hund", "hündin", "katze", "kater", "pferd"];

    private static readonly HashSet<string> EnglishAnimals = new(
        ("dog puppy cat kitten kitty horse pony mare stallion foal rabbit bunny hamster parrot budgie canary bird tortoise turtle goat " +
         "donkey ferret rat mouse snake lizard gerbil labrador terrier poodle spaniel collie retriever").Split(' '), StringComparer.OrdinalIgnoreCase);

    private static readonly string[] GermanPossessiveStems = ["mein", "dein", "sein", "ihr", "unser", "euer", "eur"];
    private static readonly HashSet<string> GermanEndings = ["", "e", "er", "em", "en", "es"];
    private static readonly HashSet<string> EnglishPossessives = new(["my", "our", "your", "his", "her", "their"], StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> GermanNaming = new(["heißt", "hieß", "namens", "genannt"], StringComparer.Ordinal);
    private static readonly HashSet<string> EnglishNaming = new(["named", "called"], StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> EnglishLinking = new(["is", "was"], StringComparer.OrdinalIgnoreCase);

    // Großgeschriebene Wörter, die kein Name sind: Funktionswörter und Hauptwörter, die oft hinter einem Tierwort stehen.
    private static readonly HashSet<string> NotNames = new(
        ("Sie Ihr Ihnen Ihre Er Es Ich Wir Du Der Die Das Den Dem Des Ein Eine Und Oder Aber Am Im Beim Vom Zum Zur Auch Noch Nur " +
         "Futter Gassi Wasser Leckerli Heu Stroh Medikamente Tabletten Spritze Impfung Halsband Leine Auslauf Zeit Ruhe Bescheid " +
         "Angst Hunger Durst Schmerzen Fieber Probleme Freude Spaß Hilfe Besuch Platz Bewegung Pflege Liebe " +
         "The A An And Or But I He She It We They You").Split(' '), StringComparer.Ordinal);

    /// <summary>Fundstellen (nur der Name) in Textreihenfolge, Bezeichnung „Haustier“ / „Pet“.</summary>
    public static IReadOnlyList<(int Start, int End, string Label)> Find(string text, bool english)
    {
        ArgumentNullException.ThrowIfNull(text);
        var words = Words(text);
        var label = english ? "Pet" : "Haustier";
        var found = new List<(int Start, int End, string Label)>();
        for (var i = 0; i < words.Count; i++)
        {
            if (!IsAnimal(words[i].Value))
                continue;
            var possessive = HasPossessiveBefore(text, words, i);
            var next = i + 1;
            var named = false;
            if (next < words.Count && Adjacent(text, words, i) && EnglishLinking.Contains(words[next].Value)
                && next + 1 < words.Count && EnglishNaming.Contains(words[next + 1].Value) && Adjacent(text, words, next))
                next++;
            if (next < words.Count && Adjacent(text, words, next - 1) && IsNaming(words[next].Value))
            {
                named = true;
                next++;
            }
            if (!(possessive || named) || next >= words.Count || !Adjacent(text, words, next - 1) || !IsName(words[next].Value))
                continue;
            var end = words[next].End;
            if (next + 1 < words.Count && Adjacent(text, words, next) && IsName(words[next + 1].Value))
                end = words[next + 1].End;
            found.Add((words[next].Start, end, label));
            i = next;
        }
        return found;
    }

    private static bool IsAnimal(string word) =>
        GermanAnimals.Contains(word) || EnglishAnimals.Contains(word)
        || (char.IsUpper(word[0]) && GermanAnimalEndings.Any(e => word.Length > e.Length + 2 && word.EndsWith(e, StringComparison.Ordinal)));

    private static bool IsNaming(string word) => GermanNaming.Contains(word) || EnglishNaming.Contains(word);

    private static bool IsName(string word) =>
        word.Length >= 2 && char.IsUpper(word[0]) && !NotNames.Contains(word) && !IsAnimal(word) && !IsPossessive(word);

    private static bool IsPossessive(string word)
    {
        if (EnglishPossessives.Contains(word))
            return true;
        var lower = word.ToLowerInvariant();
        return GermanPossessiveStems.Any(s => lower.StartsWith(s, StringComparison.Ordinal) && GermanEndings.Contains(lower[s.Length..]));
    }

    /// <summary>Besitzwort direkt vor dem Tier oder mit einem Eigenschaftswort dazwischen („unser alter Hund“).</summary>
    private static bool HasPossessiveBefore(string text, List<(int Start, int End, string Value)> words, int i)
    {
        if (i >= 1 && Adjacent(text, words, i - 1) && IsPossessive(words[i - 1].Value))
            return true;
        return i >= 2 && Adjacent(text, words, i - 1) && Adjacent(text, words, i - 2)
            && char.IsLower(words[i - 1].Value[0]) && IsPossessive(words[i - 2].Value);
    }

    /// <summary>Wort i und i+1 stehen nur durch Leerraum getrennt im selben Satz.</summary>
    private static bool Adjacent(string text, List<(int Start, int End, string Value)> words, int i) =>
        i + 1 < words.Count && words[i + 1].Start - words[i].End <= 2 && string.IsNullOrWhiteSpace(text[words[i].End..words[i + 1].Start]);

    private static List<(int Start, int End, string Value)> Words(string text)
    {
        var words = new List<(int Start, int End, string Value)>();
        var start = -1;
        for (var i = 0; i <= text.Length; i++)
        {
            var inWord = i < text.Length && (char.IsLetter(text[i]) || (text[i] == '-' && start >= 0));
            if (inWord && start < 0)
                start = i;
            else if (!inWord && start >= 0)
            {
                words.Add((start, i, text[start..i]));
                start = -1;
            }
        }
        return words;
    }
}
