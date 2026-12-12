namespace Mascoro.Infrastructure.Detection;

/// <summary>
/// Prüfziffern-Verfahren. Sie unterscheiden echte Kennungen von zufälligen Zahlenfolgen
/// (weniger Fehlalarme) — erkannt wird bei passendem Stichwort trotzdem auch eine Nummer mit Tippfehler.
/// </summary>
internal static class Checksums
{
    // IBAN-Längen nach ISO 13616 (SEPA-Raum und häufige Partnerländer).
    private static readonly Dictionary<string, int> IbanLengths = new(StringComparer.Ordinal)
    {
        ["AD"] = 24, ["AE"] = 23, ["AL"] = 28, ["AT"] = 20, ["AZ"] = 28, ["BA"] = 20, ["BE"] = 16, ["BG"] = 22,
        ["BH"] = 22, ["BR"] = 29, ["CH"] = 21, ["CR"] = 22, ["CY"] = 28, ["CZ"] = 24, ["DE"] = 22, ["DK"] = 18,
        ["DO"] = 28, ["EE"] = 20, ["EG"] = 29, ["ES"] = 24, ["FI"] = 18, ["FO"] = 18, ["FR"] = 27, ["GB"] = 22,
        ["GE"] = 22, ["GI"] = 23, ["GL"] = 18, ["GR"] = 27, ["GT"] = 28, ["HR"] = 21, ["HU"] = 28, ["IE"] = 22,
        ["IL"] = 23, ["IS"] = 26, ["IT"] = 27, ["JO"] = 30, ["KW"] = 30, ["KZ"] = 20, ["LB"] = 28, ["LI"] = 21,
        ["LT"] = 20, ["LU"] = 20, ["LV"] = 21, ["MC"] = 27, ["MD"] = 24, ["ME"] = 22, ["MK"] = 19, ["MR"] = 27,
        ["MT"] = 31, ["MU"] = 30, ["NL"] = 18, ["NO"] = 15, ["PK"] = 24, ["PL"] = 28, ["PS"] = 29, ["PT"] = 25,
        ["QA"] = 29, ["RO"] = 24, ["RS"] = 22, ["SA"] = 24, ["SE"] = 24, ["SI"] = 19, ["SK"] = 24, ["SM"] = 27,
        ["TN"] = 24, ["TR"] = 26, ["UA"] = 29, ["VA"] = 22, ["VG"] = 24, ["XK"] = 20,
    };

    /// <summary>IBAN: Länderlänge + Modulo 97 (ISO 7064). Leerzeichen sind erlaubt.</summary>
    public static bool IsValidIban(string value)
    {
        var iban = Compact(value).ToUpperInvariant();
        if (iban.Length < 15 || !IbanLengths.TryGetValue(iban[..2], out var length) || iban.Length != length)
            return false;
        if (!char.IsAsciiDigit(iban[2]) || !char.IsAsciiDigit(iban[3]) || !iban.All(char.IsAsciiLetterOrDigit))
            return false;

        var remainder = 0;
        foreach (var c in iban[4..] + iban[..4])
        {
            var digits = char.IsAsciiDigit(c) ? c - '0' : c - 'A' + 10;
            remainder = digits < 10 ? (remainder * 10 + digits) % 97 : (remainder * 100 + digits) % 97;
        }
        return remainder == 1;
    }

    /// <summary>
    /// Steuerliche Identifikationsnummer (§ 139b AO): 11 Ziffern, erste ≠ 0, in den ersten 10 Ziffern kommt
    /// genau eine Ziffer zwei- oder dreimal vor, Prüfziffer nach ISO 7064 MOD 11,10.
    /// </summary>
    public static bool IsValidGermanTaxId(string value)
    {
        var id = Compact(value);
        if (id.Length != 11 || !id.All(char.IsAsciiDigit) || id[0] == '0')
            return false;

        var repeated = id[..10].GroupBy(c => c).Select(g => g.Count()).Where(n => n > 1).ToList();
        if (repeated is not [2 or 3])
            return false;

        var product = 10;
        foreach (var c in id[..10])
        {
            var sum = (c - '0' + product) % 10;
            if (sum == 0)
                sum = 10;
            product = sum * 2 % 11;
        }
        var check = 11 - product;
        return (check == 10 ? 0 : check) == id[10] - '0';
    }

    /// <summary>
    /// Rentenversicherungsnummer: Bereich (2) + Geburtsdatum TTMMJJ (6) + Buchstabe + Seriennummer (2) + Prüfziffer.
    /// Buchstabe → zweistellige Position im Alphabet; Gewichte 2,1,2,5,7,1,2,1,2,1,2,1; Quersummen addieren, mod 10.
    /// </summary>
    public static bool IsValidPensionInsuranceNumber(string value)
    {
        var n = Compact(value).ToUpperInvariant();
        if (n.Length != 12 || !n[..8].All(char.IsAsciiDigit) || !char.IsAsciiLetterUpper(n[8]) || !n[9..].All(char.IsAsciiDigit))
            return false;

        var day = int.Parse(n.AsSpan(2, 2));
        var month = int.Parse(n.AsSpan(4, 2));
        if (day is < 1 or > 31 + 50 || month is < 1 or > 12)
            return false;

        var digits = n[..8] + (n[8] - 'A' + 1).ToString("00") + n[9..11];
        int[] weights = [2, 1, 2, 5, 7, 1, 2, 1, 2, 1, 2, 1];
        var total = 0;
        for (var i = 0; i < 12; i++)
        {
            var p = (digits[i] - '0') * weights[i];
            total += p / 10 + p % 10;
        }
        return total % 10 == n[11] - '0';
    }

    /// <summary>Marktlokations-ID (BDEW): 11 Ziffern, erste ≠ 0, Prüfziffer = 10 − (ungerade + 2·gerade) mod 10.</summary>
    public static bool IsValidMarketLocationId(string value)
    {
        var id = Compact(value);
        if (id.Length != 11 || !id.All(char.IsAsciiDigit) || id[0] == '0')
            return false;

        int odd = 0, even = 0;
        for (var i = 0; i < 10; i++)
        {
            if (i % 2 == 0)
                odd += id[i] - '0';
            else
                even += id[i] - '0';
        }
        return (10 - (odd + 2 * even) % 10) % 10 == id[10] - '0';
    }

    /// <summary>GLN / BDEW- / DVGW-Codenummer (13 Stellen, EAN-13-Prüfziffer).</summary>
    public static bool IsValidGln(string value)
    {
        var code = Compact(value);
        if (code.Length != 13 || !code.All(char.IsAsciiDigit))
            return false;

        var sum = 0;
        for (var i = 0; i < 12; i++)
            sum += (code[i] - '0') * (i % 2 == 0 ? 1 : 3);
        return (10 - sum % 10) % 10 == code[12] - '0';
    }

    private static string Compact(string value) =>
        string.Concat((value ?? string.Empty).Where(c => !char.IsWhiteSpace(c)));
}
