using System.Globalization;
using System.IO.Compression;

namespace Mascoro.Application.Generalization;

/// <summary>
/// Phase 19: benennt einen deutschen Ort grob — Größenklasse (BBSR) und Bundesland, z. B. „Kleinstadt in Niedersachsen“.
/// Die eingebettete Liste (GeoNames, CC BY 4.0, erzeugt von <c>scripts/make-places.py</c>) dient nur zum Benennen, nie zum Finden.
/// Jede Bezeichnung deckt mindestens <see cref="MinimumPlacesPerLabel"/> Orte ab; sonst wird sie gröber. Stadtstaaten werden nie genannt
/// (dort meint das Land die Stadt). Unbekannte oder mehrdeutige Namen → „Ort“ (kein Raten).
/// </summary>
public static class PlaceNames
{
    /// <summary>So viele Orte muss eine Bezeichnung mindestens abdecken.</summary>
    public const int MinimumPlacesPerLabel = 5;

    /// <summary>Ein gleichnamiger Ort zählt nicht, wenn der größte mindestens so viel mal größer ist (Stadt gegen Weiler).</summary>
    private const int DominanceFactor = 20;

    private enum SizeClass { Rural, SmallTown, MidTown, City }

    private static readonly string[] CityStates = ["03", "04", "16"];

    private static readonly Dictionary<string, (string German, string English)> States = new(StringComparer.Ordinal)
    {
        ["01"] = ("Baden-Württemberg", "Baden-Württemberg"),
        ["02"] = ("Bayern", "Bavaria"),
        ["03"] = ("Bremen", "Bremen"),
        ["04"] = ("Hamburg", "Hamburg"),
        ["05"] = ("Hessen", "Hesse"),
        ["06"] = ("Niedersachsen", "Lower Saxony"),
        ["07"] = ("Nordrhein-Westfalen", "North Rhine-Westphalia"),
        ["08"] = ("Rheinland-Pfalz", "Rhineland-Palatinate"),
        ["09"] = ("Saarland", "Saarland"),
        ["10"] = ("Schleswig-Holstein", "Schleswig-Holstein"),
        ["11"] = ("Brandenburg", "Brandenburg"),
        ["12"] = ("Mecklenburg-Vorpommern", "Mecklenburg-Western Pomerania"),
        ["13"] = ("Sachsen", "Saxony"),
        ["14"] = ("Sachsen-Anhalt", "Saxony-Anhalt"),
        ["15"] = ("Thüringen", "Thuringia"),
        ["16"] = ("Berlin", "Berlin"),
    };

    private sealed record Place(string State, SizeClass Size);

    private sealed record Data(Dictionary<string, Place?> ByName, Dictionary<(SizeClass, string), int> Counts);

    private static readonly Lazy<Data> Loaded = new(Load, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Grobe Bezeichnung für <paramref name="place"/>; „Ort“/„Place“, wenn unbekannt oder mehrdeutig.</summary>
    public static string Describe(string place, bool english)
    {
        ArgumentNullException.ThrowIfNull(place);
        var data = Loaded.Value;
        if (!data.ByName.TryGetValue(place.Trim(), out var found) || found is null)
            return english ? "Place" : "Ort";

        var size = SizeName(found.Size, english);
        if (!CityStates.Contains(found.State) && data.Counts[(found.Size, found.State)] >= MinimumPlacesPerLabel)
        {
            var (german, englishState) = States[found.State];
            return english ? $"{size} in {englishState}" : $"{size} in {german}";
        }
        if (data.Counts.Where(c => c.Key.Item1 == found.Size).Sum(c => c.Value) >= MinimumPlacesPerLabel)
            return english ? $"{size} in Germany" : $"{size} in Deutschland";
        return english ? "Place in Germany" : "Ort in Deutschland";
    }

    /// <summary>Ländercode („06“) eines eindeutigen Orts; <c>null</c>, wenn unbekannt oder mehrdeutig. Phase 20.</summary>
    internal static string? StateOf(string place)
    {
        ArgumentNullException.ThrowIfNull(place);
        return Loaded.Value.ByName.TryGetValue(place.Trim(), out var found) ? found?.State : null;
    }

    /// <summary>Steht der Name in der Ortsliste (auch mehrdeutig)?</summary>
    internal static bool IsKnown(string place) => Loaded.Value.ByName.ContainsKey(place.Trim());

    /// <summary>Deutscher bzw. englischer Name eines Landes; Stadtstaaten → <c>null</c> (würden die Stadt verraten).</summary>
    internal static string? StateName(string code, bool english) =>
        CityStates.Contains(code) || !States.TryGetValue(code, out var names) ? null : english ? names.English : names.German;

    /// <summary>Alle Flächenländer (ohne Stadtstaaten).</summary>
    internal static IEnumerable<string> AreaStates => States.Keys.Where(k => !CityStates.Contains(k));

    /// <summary>Für Tests: die kleinste Zahl von Orten hinter einer Bezeichnung „Klasse in Land“, die tatsächlich vergeben wird.</summary>
    internal static int SmallestLabelSize() =>
        Loaded.Value.Counts.Where(c => !CityStates.Contains(c.Key.Item2) && c.Value >= MinimumPlacesPerLabel).Min(c => c.Value);

    private static string SizeName(SizeClass size, bool english) => (size, english) switch
    {
        (SizeClass.City, false) => "Großstadt",
        (SizeClass.MidTown, false) => "Mittelstadt",
        (SizeClass.SmallTown, false) => "Kleinstadt",
        (SizeClass.Rural, false) => "Landgemeinde",
        (SizeClass.City, true) => "City",
        (SizeClass.MidTown, true) => "Mid-sized town",
        (SizeClass.SmallTown, true) => "Small town",
        _ => "Village",
    };

    private static SizeClass Classify(int population) => population switch
    {
        >= 100_000 => SizeClass.City,
        >= 20_000 => SizeClass.MidTown,
        >= 5_000 => SizeClass.SmallTown,
        _ => SizeClass.Rural,
    };

    private static Data Load()
    {
        var rows = new Dictionary<string, List<(string State, int Population)>>(StringComparer.OrdinalIgnoreCase);
        using (var stream = typeof(PlaceNames).Assembly.GetManifestResourceStream("Mascoro.Application.Generalization.places-de.tsv.gz")
            ?? throw new InvalidOperationException("Ortsliste fehlt im Programm."))
        using (var gzip = new GZipStream(stream, CompressionMode.Decompress))
        using (var reader = new StreamReader(gzip))
        {
            while (reader.ReadLine() is { } line)
            {
                var cols = line.Split('\t');
                if (cols.Length != 3 || !States.ContainsKey(cols[1]))
                    continue;
                if (!rows.TryGetValue(cols[0], out var list))
                    rows[cols[0]] = list = [];
                list.Add((cols[1], int.Parse(cols[2], CultureInfo.InvariantCulture)));
            }
        }

        var byName = new Dictionary<string, Place?>(StringComparer.OrdinalIgnoreCase);
        var counts = new Dictionary<(SizeClass, string), int>();
        foreach (var size in Enum.GetValues<SizeClass>())
            foreach (var state in States.Keys)
                counts[(size, state)] = 0;
        foreach (var (name, list) in rows)
        {
            foreach (var (state, population) in list)
                counts[(Classify(population), state)]++;
            var ordered = list.OrderByDescending(p => p.Population).ToList();
            var largest = ordered[0];
            var clear = ordered.Skip(1).All(p => p.State == largest.State && Classify(p.Population) == Classify(largest.Population)
                                                 || (long)p.Population * DominanceFactor <= largest.Population);
            byName[name] = clear ? new Place(largest.State, Classify(largest.Population)) : null;
        }
        return new Data(byName, counts);
    }
}
