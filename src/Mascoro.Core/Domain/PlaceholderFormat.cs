using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Mascoro.Core.Domain;

/// <summary>
/// Phase 15b — was die KI anstelle eines Originalwerts sieht: <c>[Person 1 · K7Q2]</c> (Entscheidung JMX 2026-12-05, Format A).
/// <list type="bullet">
/// <item>Bezeichnung: verständlich für Mensch und KI (bessere Antworten als ein langer Code).</item>
/// <item>Nummer: pro Dokument und Bezeichnung in Reihenfolge des ersten Vorkommens.</item>
/// <item>Code: 4 Zeichen Crockford-Base32, zufällig, pro Tresor eindeutig → findet das Dokument und verhindert Verwechslungen.</item>
/// </list>
/// Eine Signatur steht nicht mehr im Text; die Bindung an Dokument und Typ sichert die Verschlüsselung im Tresor (Zusatzdaten),
/// und zurückgewandelt wird nur, was exakt im Tresor steht (nie raten).
/// </summary>
public static class PlaceholderFormat
{
    /// <summary>Crockford-Base32 ohne I, L, O, U (nicht verwechselbar mit 1/0, keine zufälligen Wörter).</summary>
    public const string CodeAlphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    public const int CodeLength = 4;
    public const string Separator = " · ";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    private static readonly Dictionary<EntityType, string> Labels = new()
    {
        [EntityType.Person] = "Person",
        [EntityType.Email] = "E-Mail",
        [EntityType.Phone] = "Telefon",
        [EntityType.Address] = "Adresse",
        [EntityType.Iban] = "IBAN",
        [EntityType.TaxId] = "Steuer-ID",
        [EntityType.SocialSecurity] = "SV-Nummer",
        [EntityType.DateOfBirth] = "Geburtsdatum",
        [EntityType.IpAddress] = "IP-Adresse",
        [EntityType.Credential] = "Zugangsdaten",
        [EntityType.CustomerNumber] = "Kundennummer",
        [EntityType.Place] = "Ort",
        [EntityType.EventDate] = "Datum",
        [EntityType.Occupation] = "Beruf",
        [EntityType.Organisation] = "Organisation",
        [EntityType.Pet] = "Haustier",
        [EntityType.Hobby] = "Hobby",
        [EntityType.StationId] = "Station",
        [EntityType.NetworkSegment] = "Netzabschnitt",
        [EntityType.PressureValue] = "Druckwert",
        [EntityType.LeakRate] = "Leckrate",
        [EntityType.GeoCoordinate] = "Koordinate",
        [EntityType.AssetSerial] = "Seriennummer",
        [EntityType.OperatorId] = "Betreiber-ID",
        [EntityType.CadastralRef] = "Flurstück",
        [EntityType.SafetyClass] = "Sicherheitsklasse",
        [EntityType.InspectionDate] = "Prüfdatum",
        [EntityType.Unknown] = "Geschützte Stelle",
    };

    /// <summary>Phase 16: Bezeichnungen der englischen Oberfläche (je 1–2 Wörter, eindeutig, ohne Fachwort „Operator“).</summary>
    private static readonly Dictionary<EntityType, string> EnglishLabels = new()
    {
        [EntityType.Person] = "Person",
        [EntityType.Email] = "Email",
        [EntityType.Phone] = "Phone",
        [EntityType.Address] = "Address",
        [EntityType.Iban] = "IBAN",
        [EntityType.TaxId] = "Tax-ID",
        [EntityType.SocialSecurity] = "Insurance number",
        [EntityType.DateOfBirth] = "Birth date",
        [EntityType.IpAddress] = "IP-address",
        [EntityType.Credential] = "Credentials",
        [EntityType.CustomerNumber] = "Customer number",
        [EntityType.Place] = "Place",
        [EntityType.EventDate] = "Date",
        [EntityType.Occupation] = "Occupation",
        [EntityType.Organisation] = "Organisation",
        [EntityType.Pet] = "Pet",
        [EntityType.Hobby] = "Hobby",
        [EntityType.StationId] = "Station",
        [EntityType.NetworkSegment] = "Network section",
        [EntityType.PressureValue] = "Pressure value",
        [EntityType.LeakRate] = "Leak rate",
        [EntityType.GeoCoordinate] = "Coordinate",
        [EntityType.AssetSerial] = "Serial number",
        [EntityType.OperatorId] = "Utility-ID",
        [EntityType.CadastralRef] = "Land parcel",
        [EntityType.SafetyClass] = "Safety class",
        [EntityType.InspectionDate] = "Inspection date",
        [EntityType.Unknown] = "Protected item",
    };

    private static readonly Dictionary<string, EntityType> TypesByLabel =
        Labels.Concat(EnglishLabels).GroupBy(l => l.Value, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Key, StringComparer.OrdinalIgnoreCase);

    /// <summary>Alle Bezeichnungen beider Sprachen (für die tolerante Erkennung veränderter Platzhalter).</summary>
    public static IReadOnlyCollection<string> AllLabels => TypesByLabel.Keys;

    /// <summary>Typ zu einer festen Bezeichnung (deutsch oder englisch, Groß/klein egal); <c>null</c> bei Paket-Bezeichnungen.</summary>
    public static EntityType? TypeOfLabel(string label) => TypesByLabel.TryGetValue(label, out var type) ? type : null;

    /// <summary>Genau das Format; Gruppen <c>label</c>, <c>number</c>, <c>code</c>. Die Klammern grenzen selbst ab — auch „Herr[Person 1 · K7Q2]“ zählt.</summary>
    public static Regex Canonical { get; } = new(
        @"\[(?<label>\p{L}[\p{L}-]*(?: (?:\p{L}[\p{L}-]*|[12][0-9]{3})){0,4}) (?<number>[1-9][0-9]{0,4}) · (?<code>[0-9A-HJKMNP-TV-Z]{4})\]",
        RegexOptions.CultureInvariant, Timeout);

    public static string Label(EntityType type) => Label(type, english: false);

    /// <summary>Bezeichnung eines Typs in der Sprache der Oberfläche (Phase 16).</summary>
    public static string Label(EntityType type, bool english) =>
        (english ? EnglishLabels : Labels).TryGetValue(type, out var label)
            ? label
            : throw new ArgumentOutOfRangeException(nameof(type), type, "Keine Bezeichnung.");

    public static string Create(string label, int number, string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, 99_999);
        ArgumentNullException.ThrowIfNull(code);
        if (code.Length != CodeLength || !code.All(CodeAlphabet.Contains))
            throw new ArgumentException("Ungültiger Code.", nameof(code));
        return $"[{label} {number}{Separator}{code}]";
    }

    /// <summary>Ist <paramref name="text"/> genau ein Platzhalter (nichts davor oder danach)?</summary>
    public static bool TryParse(string text, out string label, out int number, out string code)
    {
        ArgumentNullException.ThrowIfNull(text);
        var match = Canonical.Match(text);
        if (match.Success && match.Index == 0 && match.Length == text.Length)
        {
            label = match.Groups["label"].Value;
            number = int.Parse(match.Groups["number"].Value, System.Globalization.CultureInfo.InvariantCulture);
            code = match.Groups["code"].Value;
            return true;
        }
        label = code = "";
        number = 0;
        return false;
    }

    /// <summary>Neuer zufälliger Code (Kryptographie-Zufall; ob er im Tresor frei ist, prüft der Aufrufer).</summary>
    public static string NewCode() =>
        string.Create(CodeLength, 0, static (span, _) =>
        {
            for (var i = 0; i < span.Length; i++)
                span[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
        });
}
