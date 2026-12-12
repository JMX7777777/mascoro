namespace Mascoro.Application.Packages;

/// <summary>
/// Mitgelieferte Pakete (Phase 15e). „Gas &amp; Wasser“ schaltet die bisherigen Erkenner für Betriebsdaten ein (Stationen, Druckwerte,
/// Leckraten …, mit Prüfsummen — darum Code, nicht JSON). „Kanzlei“ und „Praxis“ sind Vorlagen und zunächst aus.
/// </summary>
public static class BuiltInPackages
{
    public const string GasWaterId = "gas-wasser";
    public const string OwnTermsId = "eigene-begriffe";

    /// <summary>Kennung der eingebauten Erkenner von „Gas &amp; Wasser“.</summary>
    public const string GasWaterRecognizers = "gas-wasser";

    public static DetectionPackage GasWater { get; } = new(GasWaterId, "Gas & Wasser", "1.0",
        "Betriebsdaten von Versorgern: Stationen, Netzabschnitte, Druckwerte, Leckraten, Koordinaten, Seriennummern, Flurstücke, Prüfdaten.",
        [], [], GasWaterRecognizers);

    // Gerichtliche Aktenzeichen: „2 O 123/24“, „12 Js 4567/23“, „5 C 88/25“.
    public static DetectionPackage LawFirm { get; } = new("kanzlei", "Kanzlei", "1.0",
        "Vorlage: gerichtliche Aktenzeichen wie „2 O 123/24“.",
        [PackageEntry.ForPattern("Aktenzeichen", @"\b\d{1,3} ?[A-Z][A-Za-z]{0,3} ?\d{1,6}/\d{2}\b") with { EnglishLabel = "Case number" }], []);

    // Krankenversichertennummer: ein Großbuchstabe + 9 Ziffern („A123456789“).
    public static DetectionPackage Practice { get; } = new("praxis", "Praxis", "1.0",
        "Vorlage: Krankenversichertennummern wie „A123456789“.",
        [PackageEntry.ForPattern("Versichertennummer", @"\b[A-Z]\d{9}\b") with { EnglishLabel = "Health-insurance number" }], []);

    public static IReadOnlyList<DetectionPackage> All { get; } = [GasWater, LawFirm, Practice];

    public static bool IsBuiltIn(string id) => id == OwnTermsId || All.Any(p => p.Id == id);
}
