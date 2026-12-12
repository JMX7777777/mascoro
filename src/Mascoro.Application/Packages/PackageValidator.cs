using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Mascoro.Application.Packages;

/// <summary>
/// Prüft Pakete aus fremder Hand (Phase 15e) — bevor irgendetwas davon wirkt. Fehler als <see cref="ArgumentException"/> mit
/// Alltagstext (die Oberfläche zeigt ihn direkt).
/// <list type="bullet">
/// <item>Datei ≤ 1 MB, ≤ 500 Muster.</item>
/// <item>Bezeichnung passt in die Markierung: 1–2 Wörter aus Buchstaben/Bindestrich, ≤ 30 Zeichen.</item>
/// <item>Muster nur in linear auswertbarer Form (<see cref="RegexOptions.NonBacktracking"/>: keine Rückverweise, keine
///       Vor-/Rückschau) → präparierte Muster können Mascoro nicht lahmlegen. Ein Muster darf nicht „nichts“ treffen.</item>
/// <item>Wörter ≥ 3 Zeichen; „nie schützen“ nur Kürzel aus 1–10 Buchstaben.</item>
/// </list>
/// </summary>
public static partial class PackageValidator
{
    public const int MaximumBytes = 1024 * 1024;
    public const int MaximumPatterns = 500;
    public const int MinimumWordLength = 3;
    private const int MaximumLabelLength = 30;

    /// <summary>Optionen für jedes Paket-Muster: linear, unabhängig von der Spracheinstellung.</summary>
    public const RegexOptions PatternOptions = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant;

    public static DetectionPackage Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (Encoding.UTF8.GetByteCount(json) > MaximumBytes)
            throw new ArgumentException("Die Paketdatei ist zu groß (höchstens 1 MB).");
        PackageDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(json, PackageJson.Default.PackageDto);
        }
        catch (JsonException)
        {
            throw new ArgumentException("Das ist keine gültige Paketdatei.");
        }
        if (dto is null)
            throw new ArgumentException("Das ist keine gültige Paketdatei.");

        var package = new DetectionPackage(dto.Id ?? "", dto.Name ?? "", dto.Version ?? "", dto.Description ?? "",
            (dto.Entries ?? []).Select(ToEntry).ToList(), dto.NeverRedact ?? []);
        Validate(package, allowBuiltInId: false);
        return package;
    }

    public static string Serialize(DetectionPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return JsonSerializer.Serialize(ToDto(package), PackageJson.Default.PackageDto);
    }

    internal static PackageDto ToDto(DetectionPackage package) => new(package.Id, package.Name, package.Version, package.Description,
        package.Entries.Select(e => (EntryDto?)ToDto(e)).ToList(), package.NeverRedact.ToList());

    internal static EntryDto ToDto(PackageEntry e) =>
        new(e.Label, e.Kind == PackageEntryKind.Pattern ? "pattern" : "words", e.Values.ToList(), e.Pattern, e.Hints.ToList());

    internal static PackageEntry ToEntry(EntryDto? dto)
    {
        if (dto is null)
            throw new ArgumentException("Das ist keine gültige Paketdatei.");
        var kind = dto.Kind switch
        {
            "words" => PackageEntryKind.Words,
            "pattern" => PackageEntryKind.Pattern,
            _ => throw new ArgumentException("Ein Eintrag hat eine unbekannte Art (erlaubt: „words“ oder „pattern“)."),
        };
        return new PackageEntry(dto.Label ?? "", kind, dto.Values ?? [], dto.Pattern, dto.Hints ?? []);
    }

    /// <summary>Prüft ein Paket (auch mitgelieferte, dann mit <paramref name="allowBuiltInId"/>).</summary>
    public static void Validate(DetectionPackage package, bool allowBuiltInId)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (!IdShape().IsMatch(package.Id) || (!allowBuiltInId && BuiltInPackages.IsBuiltIn(package.Id)))
            throw new ArgumentException("Die Kennung des Pakets muss aus Kleinbuchstaben, Ziffern und Bindestrichen bestehen und darf kein mitgeliefertes Paket sein.");
        if (string.IsNullOrWhiteSpace(package.Name) || package.Name.Length > 60)
            throw new ArgumentException("Das Paket braucht einen Namen (höchstens 60 Zeichen).");
        if (package.Version.Length > 20 || package.Description.Length > 500)
            throw new ArgumentException("Version oder Beschreibung des Pakets sind zu lang.");
        if (package.Entries.Count(e => e.Kind == PackageEntryKind.Pattern) > MaximumPatterns)
            throw new ArgumentException($"Ein Paket darf höchstens {MaximumPatterns} Muster enthalten.");
        foreach (var entry in package.Entries)
            ValidateEntry(entry);
        foreach (var abbreviation in package.NeverRedact)
        {
            if (!AbbreviationShape().IsMatch(abbreviation ?? ""))
                throw new ArgumentException("„Nie schützen“ erlaubt nur Kürzel aus 1 bis 10 Buchstaben (z. B. „DIN“).");
        }
    }

    /// <summary>Prüft einen einzelnen Eintrag (auch eigene Begriffe aus dem Bildschirm).</summary>
    public static void ValidateEntry(PackageEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.Label.Length > MaximumLabelLength || !LabelShape().IsMatch(entry.Label))
            throw new ArgumentException("Die Bezeichnung muss aus ein oder zwei Wörtern aus Buchstaben bestehen (höchstens 30 Zeichen), z. B. „Aktenzeichen“.");
        if (entry.Hints.Any(h => string.IsNullOrWhiteSpace(h) || h.Length > 40))
            throw new ArgumentException("Hinweiswörter dürfen nicht leer und höchstens 40 Zeichen lang sein.");
        switch (entry.Kind)
        {
            case PackageEntryKind.Words:
                if (entry.Values.Count == 0 || entry.Values.Any(v => (v ?? "").Trim().Length < MinimumWordLength))
                    throw new ArgumentException($"Jedes Wort muss mindestens {MinimumWordLength} Zeichen haben.");
                break;
            case PackageEntryKind.Pattern:
                CompilePattern(entry.Pattern);
                break;
            default:
                throw new ArgumentException("Ein Eintrag hat eine unbekannte Art.");
        }
    }

    /// <summary>Übersetzt ein Muster linear; ungeeignete Muster → <see cref="ArgumentException"/>.</summary>
    public static Regex CompilePattern(string? pattern, TimeSpan? timeout = null)
    {
        if (string.IsNullOrWhiteSpace(pattern) || pattern.Length > 1000)
            throw new ArgumentException("Das Muster fehlt oder ist zu lang (höchstens 1000 Zeichen).");
        Regex regex;
        try
        {
            regex = new Regex(pattern, PatternOptions, timeout ?? Regex.InfiniteMatchTimeout);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            throw new ArgumentException("Das Muster ist ungültig oder zu kompliziert (Rückverweise und Vor-/Rückschau sind nicht erlaubt).");
        }
        if (regex.Match("").Success)
            throw new ArgumentException("Das Muster trifft auch leeren Text — es muss mindestens ein Zeichen verlangen.");
        return regex;
    }

    [GeneratedRegex(@"^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    private static partial Regex IdShape();

    [GeneratedRegex(@"^\p{L}[\p{L}-]*(?: \p{L}[\p{L}-]*)?$")]
    private static partial Regex LabelShape();

    [GeneratedRegex(@"^\p{L}{1,10}$")]
    private static partial Regex AbbreviationShape();

    internal sealed record PackageDto(string? Id, string? Name, string? Version, string? Description, List<EntryDto?>? Entries, List<string>? NeverRedact);

    internal sealed record EntryDto(string? Label, string? Kind, List<string>? Values, string? Pattern, List<string>? Hints);

    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, MaxDepth = 16)]
    [JsonSerializable(typeof(PackageDto))]
    [JsonSerializable(typeof(SettingsDto))]
    internal sealed partial class PackageJson : JsonSerializerContext;

    internal sealed record SettingsDto(List<string>? Enabled, List<PackageDto?>? Imported, List<EntryDto?>? OwnTerms);

    /// <summary>Einstellungen als JSON (für den signierten Speicher im Vault).</summary>
    public static string SerializeSettings(DetectionSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return JsonSerializer.Serialize(new SettingsDto(settings.EnabledPackages.ToList(),
            settings.ImportedPackages.Select(p => (PackageDto?)ToDto(p)).ToList(),
            settings.OwnTerms.Select(e => (EntryDto?)ToDto(e)).ToList()), PackageJson.Default.SettingsDto);
    }

    /// <summary>Liest Einstellungen und prüft sie wie ein eingespieltes Paket (auch signierte Daten werden geprüft).</summary>
    public static DetectionSettings ParseSettings(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        SettingsDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(json, PackageJson.Default.SettingsDto);
        }
        catch (JsonException)
        {
            throw new ArgumentException("Die gespeicherten Einstellungen der Erkennung sind beschädigt.");
        }
        if (dto is null)
            throw new ArgumentException("Die gespeicherten Einstellungen der Erkennung sind beschädigt.");
        var imported = (dto.Imported ?? []).Select(p => p is null
            ? throw new ArgumentException("Die gespeicherten Einstellungen der Erkennung sind beschädigt.")
            : new DetectionPackage(p.Id ?? "", p.Name ?? "", p.Version ?? "", p.Description ?? "", (p.Entries ?? []).Select(ToEntry).ToList(), p.NeverRedact ?? [])).ToList();
        var settings = new DetectionSettings(dto.Enabled ?? [], imported, (dto.OwnTerms ?? []).Select(ToEntry).ToList());
        ValidateSettings(settings);
        return settings;
    }

    /// <summary>Eingeschaltet werden kann nur, was es gibt; eingespielte Pakete und eigene Begriffe müssen gültig sein.</summary>
    public static void ValidateSettings(DetectionSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        foreach (var package in settings.ImportedPackages)
            Validate(package, allowBuiltInId: false);
        if (settings.ImportedPackages.GroupBy(p => p.Id).Any(g => g.Count() > 1))
            throw new ArgumentException("Ein Paket mit dieser Kennung gibt es schon.");
        foreach (var id in settings.EnabledPackages)
        {
            if (!settings.AllPackages.Any(p => p.Id == id))
                throw new ArgumentException("Ein unbekanntes Paket kann nicht eingeschaltet werden.");
        }
        foreach (var entry in settings.OwnTerms)
            ValidateEntry(entry);
        if (settings.OwnTerms.Count(e => e.Kind == PackageEntryKind.Pattern) > MaximumPatterns)
            throw new ArgumentException($"Es sind höchstens {MaximumPatterns} eigene Muster erlaubt.");
    }
}
