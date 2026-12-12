namespace Mascoro.Application.Packages;

/// <summary>Art eines Paket-Eintrags: feste Wörter oder ein Muster.</summary>
public enum PackageEntryKind
{
    Words,
    Pattern,
}

/// <summary>
/// Ein Eintrag eines Pakets (Phase 15e): was geschützt wird und wie es in der Markierung heißt („[Aktenzeichen 1 · K7Q2]“).
/// </summary>
/// <param name="Label">Bezeichnung in der Markierung — 1–2 Wörter aus Buchstaben/Bindestrich.</param>
/// <param name="Values">Bei <see cref="PackageEntryKind.Words"/>: die Wörter (ganzes Wort, Groß/klein egal).</param>
/// <param name="Pattern">Bei <see cref="PackageEntryKind.Pattern"/>: regulärer Ausdruck (nur linear auswertbare Formen).</param>
/// <param name="Hints">Optional: Ein Muster-Treffer zählt nur, wenn kurz davor eines dieser Wörter steht.</param>
public sealed record PackageEntry(string Label, PackageEntryKind Kind, IReadOnlyList<string> Values, string? Pattern, IReadOnlyList<string> Hints)
{
    /// <summary>Phase 16: Bezeichnung für die englische Oberfläche (nur mitgelieferte Pakete; sonst gilt <see cref="Label"/>).</summary>
    public string? EnglishLabel { get; init; }

    public static PackageEntry Words(string label, params string[] values) => new(label, PackageEntryKind.Words, values, null, []);

    public static PackageEntry ForPattern(string label, string pattern, params string[] hints) => new(label, PackageEntryKind.Pattern, [], pattern, hints);
}

/// <summary>
/// Ein Branchenpaket (Phase 15e): Wortlisten und Muster, die zusätzlich zum Grundschutz erkannt werden. Pakete können nur
/// hinzufügen. <paramref name="NeverRedact"/> sind ausschließlich Regelwerks-Kürzel; sie wirken nur vor einer Nummer („G 491“)
/// und nur auf Treffer von Paketen — nie auf Personen, E-Mails o. ä.
/// </summary>
/// <param name="Recognizers">Eingebaute Code-Erkenner, die das Paket einschaltet (nur mitgelieferte Pakete, z. B. „gas-wasser“).</param>
public sealed record DetectionPackage(string Id, string Name, string Version, string Description, IReadOnlyList<PackageEntry> Entries,
    IReadOnlyList<string> NeverRedact, string? Recognizers = null);

/// <summary>Welche Pakete an sind, eingespielte Pakete und die eigenen Begriffe — im Vault signiert gespeichert.</summary>
public sealed record DetectionSettings(IReadOnlyList<string> EnabledPackages, IReadOnlyList<DetectionPackage> ImportedPackages, IReadOnlyList<PackageEntry> OwnTerms)
{
    public static DetectionSettings Empty { get; } = new([], [], []);

    /// <summary>Alle bekannten Pakete: mitgelieferte, dann eingespielte.</summary>
    public IReadOnlyList<DetectionPackage> AllPackages => [.. BuiltInPackages.All, .. ImportedPackages];

    /// <summary>Was gerade wirkt: eingeschaltete Pakete plus „Eigene Begriffe“ (immer an).</summary>
    public IReadOnlyList<DetectionPackage> ActivePackages =>
    [
        .. AllPackages.Where(p => EnabledPackages.Contains(p.Id, StringComparer.Ordinal)),
        new(BuiltInPackages.OwnTermsId, "Eigene Begriffe", "1", "", OwnTerms, []),
    ];

    public bool IsEnabled(string recognizers) =>
        ActivePackages.Any(p => string.Equals(p.Recognizers, recognizers, StringComparison.Ordinal));
}
