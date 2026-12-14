namespace Mascoro.Application.Generalization;

/// <summary>
/// Phase 20: Belege, dass es in einem Land mindestens 5 Organisationen einer seltenen Art gibt. „*“ = alle Flächenländer — belegt am
/// kleinsten Flächenland (Saarland). Fehlt ein Beleg, nennt Mascoro das Land nicht. Öffentlich bekannte Einrichtungen, Stand 2026-12.
/// </summary>
internal static class OrganisationCounts
{
    public const string AllAreaStates = "*";

    public static IReadOnlyList<(string Kind, string State, string[] Examples)> Evidence { get; } =
    [
        ("Energieversorger", AllAreaStates, ["Stadtwerke Saarbrücken", "Stadtwerke Saarlouis", "Stadtwerke Völklingen", "Stadtwerke Homburg",
            "Stadtwerke St. Ingbert", "Stadtwerke Dillingen", "Stadtwerke Merzig", "KEW Neunkirchen"]),
        ("Wasserversorger", AllAreaStates, ["Stadtwerke Saarbrücken", "Stadtwerke Saarlouis", "Stadtwerke Völklingen", "Kreiswasserwerk Neunkirchen",
            "Wasserversorgung Ostsaar", "Stadtwerke Homburg"]),
        ("Krankenhaus", AllAreaStates, ["Universitätsklinikum des Saarlandes", "Klinikum Saarbrücken", "CaritasKlinikum Saarbrücken",
            "SHG-Kliniken Völklingen", "Diakonie Klinikum Neunkirchen", "Knappschaftsklinikum Saar", "Marienhaus Klinikum Saarlouis"]),
        ("Hochschule", AllAreaStates, ["Universität des Saarlandes", "htw saar", "Hochschule der Bildenden Künste Saar", "Hochschule für Musik Saar",
            "Deutsche Hochschule für Prävention und Gesundheitsmanagement", "Fachhochschule für Verwaltung des Saarlandes"]),
        ("Verkehrsbetrieb", AllAreaStates, ["Saarbahn", "KVS Saarlouis", "Neunkircher Verkehrs-GmbH", "Völklinger Verkehrsbetriebe", "Saar-Pfalz-Bus"]),
        ("Flughafen", "07", ["Düsseldorf", "Köln/Bonn", "Dortmund", "Münster/Osnabrück", "Paderborn/Lippstadt", "Weeze"]),
        ("Hafen", "06", ["Emden", "Wilhelmshaven", "Cuxhaven", "Brake", "Nordenham", "Stade"]),
        ("Hafen", "10", ["Kiel", "Lübeck", "Puttgarden", "Brunsbüttel", "Husum"]),
        ("Hafen", "12", ["Rostock", "Wismar", "Stralsund", "Sassnitz-Mukran", "Greifswald-Ladebow"]),
        ("Hafen", "07", ["Duisburg", "Dortmund", "Köln", "Neuss", "Düsseldorf"]),
        ("Hafen", "01", ["Mannheim", "Karlsruhe", "Stuttgart", "Heilbronn", "Kehl"]),
        ("Hafen", "08", ["Ludwigshafen", "Mainz", "Koblenz", "Andernach", "Wörth"]),
        ("Hafen", "02", ["Regensburg", "Nürnberg", "Aschaffenburg", "Passau", "Würzburg"]),
        ("Hafen", "05", ["Frankfurt am Main", "Hanau", "Offenbach am Main", "Wiesbaden", "Gernsheim"]),
    ];

    private static readonly Dictionary<string, string> Sources = new(StringComparer.Ordinal)
    {
        ["Energieversorger"] = "Bundesnetzagentur, Monitoringbericht 2025: rund 850 Stromverteilnetzbetreiber; Beispiele Saarland",
        ["Wasserversorger"] = "Statistisches Bundesamt, öffentliche Wasserversorgung: mehrere tausend Unternehmen; Beispiele Saarland",
        ["Krankenhaus"] = "Statistisches Bundesamt, Grunddaten der Krankenhäuser 2023: 1.874 Krankenhäuser; Beispiele Saarland",
        ["Hochschule"] = "Statistisches Bundesamt, Wintersemester 2024/25: 681 Hochschulen; Beispiele Saarland",
        ["Verkehrsbetrieb"] = "Verkehrsunternehmen im Saarländischen Verkehrsverbund",
        ["Flughafen"] = "Verkehrsflughäfen (Arbeitsgemeinschaft Deutscher Verkehrsflughäfen); nur NRW hat mindestens 5",
        ["Hafen"] = "See- und Binnenhäfen nach Land",
    };

    /// <summary>Darf eine seltene Art mit diesem Land genannt werden?</summary>
    public static bool Allows(string kind, string state) =>
        Evidence.Any(e => e.Kind == kind && (e.State == state || e.State == AllAreaStates) && e.Examples.Distinct().Count() >= PlaceNames.MinimumPlacesPerLabel);

    public static string? Source(string kind) => Sources.GetValueOrDefault(kind);
}
