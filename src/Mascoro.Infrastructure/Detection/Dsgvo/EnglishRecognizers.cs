using System.Text.RegularExpressions;
using Mascoro.Core.Domain;
using PhoneNumbers;

namespace Mascoro.Infrastructure.Detection.Dsgvo;

/// <summary>
/// Phase 17 — Erkenner für englische Texte (UK, US, Irland). Ergänzen die deutschen Regeln, ersetzen keine.
/// Wie dort gilt: Stichwort + Wert ist stark, Muster ohne Stichwort nur mit Prüfung (gültiges Präfix, gültige Rufnummer).
/// </summary>
internal static class EnglishRecognizers
{
    // ── Datum (englisch): 12/03/1984 · 3 May 1979 · 14th February 1962 · March 12, 1980 ─────────────────────────
    private const string Months =
        "January|February|March|April|May|June|July|August|September|October|November|December" +
        @"|Jan\.?|Feb\.?|Mar\.?|Apr\.?|Jun\.?|Jul\.?|Aug\.?|Sep\.?|Sept\.?|Oct\.?|Nov\.?|Dec\.?";

    private const string Date =
        @"(?:\d{1,2}/\d{1,2}/(?:\d{4}|\d{2})(?!\d)" +
        @"|\d{1,2}(?:st|nd|rd|th)?\s(?:" + Months + @")\s\d{4}(?!\d)" +
        @"|(?:" + Months + @")\s\d{1,2}(?:st|nd|rd|th)?,?\s\d{4}(?!\d))";

    private static readonly Recognizer DateOfBirth = new PatternRecognizer(EntityType.DateOfBirth, Patterns.Create(
        @"(?<![\p{L}])(?:date\sof\sbirth|DOB|D\.O\.B\.|born(?:\son)?|birth\sdate|birthday)\s*:?\s*(?<value>" + Date + ")",
        RegexOptions.IgnoreCase), strength: 3);

    /// <summary>Alter verrät die Person: „(81 years old)“, „52-year-old“, „aged 67“.</summary>
    private static readonly Recognizer Age = new PatternRecognizer(EntityType.DateOfBirth, Patterns.Create(
        @"(?<![\p{N}])(?<value>\d{1,3})\s?years?\sold(?![\p{L}])" +
        @"|(?<![\p{N}])(?<value>\d{1,3})-years?-old(?![\p{L}])" +
        @"|(?<![\p{L}])aged\s(?<value>\d{1,3})(?![\p{N}])", RegexOptions.IgnoreCase), strength: 2);

    // ── Sozialversicherung ────────────────────────────────────────────────────────────────────────────────────
    /// <summary>UK National Insurance: zwei Buchstaben, sechs Ziffern, A–D. Ohne Stichwort nur mit gültigem Präfix.</summary>
    private const string NiPattern = @"[A-Z]{2}\s?\d{2}\s?\d{2}\s?\d{2}\s?[A-D](?![\p{L}\p{N}])";

    private static readonly Recognizer NiLabelled = Labelled.Create(EntityType.SocialSecurity,
        @"National\sInsurance(?:\snumber|\sno\.?)?|NI\snumber|NI\sno\.?|NINO", value: NiPattern, strength: 3);

    private static readonly Recognizer NiNumber = new PatternRecognizer(EntityType.SocialSecurity,
        Patterns.Create(@"(?<![\p{L}\p{N}])" + NiPattern), m => IsValidNiPrefix(m.Value), 2);

    /// <summary>US Social Security Number 123-45-6789 — nur hinter dem Stichwort (sonst zu viele andere Nummern dieser Form).</summary>
    private static readonly Recognizer SsnLabelled = Labelled.Create(EntityType.SocialSecurity,
        @"Social\sSecurity(?:\snumber|\sno\.?)?|SSN", value: @"\d{3}-\d{2}-\d{4}(?!\d)", strength: 3);

    // ── Steuer ───────────────────────────────────────────────────────────────────────────────────────────────
    private static readonly Recognizer TaxReference = Labelled.Create(EntityType.TaxId,
        @"Unique\sTaxpayer\sReference(?:\s\(UTR\))?|UTR|Tax(?:payer)?\sreference|Tax\sID|EIN|TIN",
        value: @"\d{5}\s?\d{5}(?!\d)|\d{2}-\d{7}(?!\d)|\d{3}-\d{2}-\d{4}(?!\d)", strength: 3);

    private static readonly Recognizer VatNumber = Labelled.Create(EntityType.TaxId,
        @"VAT(?:\sreg(?:istration)?)?(?:\snumber|\sno\.?)?",
        value: @"(?:GB|IE|XI)\s?(?:\d{3}\s?\d{4}\s?\d{2}(?:\s?\d{3})?|\d[A-Z0-9]\d{5}[A-Z]{1,2})(?![\p{L}\p{N}])", strength: 3);

    // ── Kunden-, Konto- und Vorgangsnummern ──────────────────────────────────────────────────────────────────
    private static readonly Recognizer ReferenceLabelled = Labelled.Create(EntityType.CustomerNumber,
        @"Customer\s(?:number|no\.?|ID|reference|ref\.?)|Account\s(?:number|no\.?)|Invoice\s(?:number|no\.?)|Order\s(?:number|no\.?)" +
        @"|(?:Our|Your)\s(?:reference|ref\.?)|Reference(?:\snumber)?|Ref\.?|Policy\s(?:number|no\.?)|Claim\s(?:number|no\.?)" +
        @"|Case\s(?:reference|number|no\.?)|Employee\s(?:ID|number|no\.?)|Staff\s(?:ID|number)|Member(?:ship)?\s(?:number|no\.?)" +
        @"|Meter\s(?:number|serial|no\.?)|Contract\s(?:number|no\.?)|Booking\s(?:reference|number)|Patient\s(?:number|ID)" +
        @"|Sort\scode|Ticket(?:\snumber)?|Tracking\snumber|Payroll\snumber",
        strength: 3);

    // ── Anschriften ──────────────────────────────────────────────────────────────────────────────────────────
    private const string StreetSuffix =
        @"Street|St\.?|Road|Rd\.?|Avenue|Ave\.?|Lane|Ln\.?|Drive|Dr\.?|Way|Close|Place|Pl\.?|Court|Ct\.?|Crescent|Terrace" +
        @"|Gardens|Grove|Square|Sq\.?|Boulevard|Blvd\.?|Row|Hill|Walk|Mews|Parade|Park|Rise|View|Green|Highway|Hwy\.?|Parkway";

    /// <summary>„14 Elm Street“, „221 Baker Road“, „19 Queen's Road“, „1600 Maple Avenue“ — Hausnummer vor dem Straßennamen.</summary>
    private static readonly Recognizer Street = new PatternRecognizer(EntityType.Address, Patterns.Create(
        @"(?<![\p{L}\p{N}])\d{1,5}[A-Za-z]?\s(?:\p{Lu}[\p{Ll}'’]+\s){1,3}(?:" + StreetSuffix + @")(?![\p{L}])"), strength: 2);

    private static readonly Recognizer PoBox = new PatternRecognizer(EntityType.Address, Patterns.Create(
        @"(?<![\p{L}])(?:P\.?\s?O\.?\sBox|Post\sOffice\sBox)\s\d{1,6}(?!\d)", RegexOptions.IgnoreCase), strength: 2);

    /// <summary>UK-Postleitzahl, optional mit Ort davor: „Manchester M1 4BT“, „SW1A 1AA“.</summary>
    private static readonly Recognizer UkPostcode = new PatternRecognizer(EntityType.Address, Patterns.Create(
        @"(?<![\p{L}\p{N}])(?:\p{Lu}[\p{Ll}]+(?:[\s-]\p{Lu}[\p{Ll}]+)?\s)?" +
        @"(?:[A-PR-UWYZ][A-HK-Y]?\d[A-Z\d]?|GIR)\s\d[ABD-HJLNP-UW-Z]{2}(?![\p{L}\p{N}])"), strength: 2);

    private const string UsStates =
        "AL|AK|AZ|AR|CA|CO|CT|DE|DC|FL|GA|HI|ID|IL|IN|IA|KS|KY|LA|ME|MD|MA|MI|MN|MS|MO|MT|NE|NV|NH|NJ|NM|NY|NC|ND|OH|OK|OR|PA" +
        "|RI|SC|SD|TN|TX|UT|VT|VA|WA|WV|WI|WY";

    /// <summary>US: „Springfield, IL 62704“, „Portland, OR 97204-1234“.</summary>
    private static readonly Recognizer UsCityStateZip = new PatternRecognizer(EntityType.Address, Patterns.Create(
        @"(?<![\p{L}\p{N}])\p{Lu}[\p{Ll}]+(?:\s\p{Lu}[\p{Ll}]+)?,\s(?:" + UsStates + @")\s\d{5}(?:-\d{4})?(?!\d)"), strength: 2);

    /// <summary>Kontonummern werden oft in Gruppen geschrieben: „8820 1145 77“.</summary>
    private static readonly Recognizer AccountNumber = Labelled.Create(EntityType.CustomerNumber,
        @"Account\s(?:number|no\.?)|Acct\.?\s(?:number|no\.?)", value: @"\d{2,6}(?:[\s-]\d{2,6}){1,4}(?!\d)", strength: 3);

    public static IReadOnlyList<Recognizer> All { get; } =
    [
        DateOfBirth, Age, NiLabelled, NiNumber, SsnLabelled, TaxReference, VatNumber, ReferenceLabelled, AccountNumber,
        Street, PoBox, UkPostcode, UsCityStateZip, new EnglishPhoneRecognizer(),
    ];

    /// <summary>Gültige NI-Präfixe (HMRC): erster Buchstabe nicht D, F, I, Q, U, V; zweiter nicht D, F, I, O, Q, U, V; nicht BG, GB, NK, KN, TN, NT, ZZ.</summary>
    internal static bool IsValidNiPrefix(string value)
    {
        var first = value[0];
        var second = value[1];
        var prefix = value[..2];
        return "DFIQUV".IndexOf(first, StringComparison.Ordinal) < 0
               && "DFIOQUV".IndexOf(second, StringComparison.Ordinal) < 0
               && prefix is not ("BG" or "GB" or "NK" or "KN" or "TN" or "NT" or "ZZ");
    }
}

/// <summary>
/// Britische und US-Rufnummern in Landesschreibweise („0161 496 0712“, „(202) 555-0147“). Die allgemeine Erkennung liest Nummern
/// ohne Ländervorwahl als deutsche; diese hier gilt nur, wenn ein englisches Telefon-Stichwort davor steht.
/// </summary>
internal sealed class EnglishPhoneRecognizer : Recognizer
{
    private static readonly PhoneNumberUtil Util = PhoneNumberUtil.GetInstance();

    private static readonly Regex PhoneLabelBefore = Patterns.Create(
        @"(?<![\p{L}])(?:phone|telephone|tel|mobile|cell|fax|call(?:\sme)?(?:\son)?|ring|reach\s(?:us|me|our\s\w+)\sat|hotline|helpline|contact)\.?\s*[:.]?\s*(?:\w+\s*[:.]?\s*)?$",
        RegexOptions.IgnoreCase);

    public override IEnumerable<Candidate> Find(string text, CancellationToken cancellationToken)
    {
        foreach (var region in new[] { "GB", "US" })
        {
            foreach (var match in Util.FindNumbers(text, region, PhoneNumberUtil.Leniency.VALID, long.MaxValue))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var before = text.AsSpan(Math.Max(0, match.Start - 40), Math.Min(40, match.Start)).ToString();
                if (PhoneLabelBefore.IsMatch(before))
                    yield return new Candidate(EntityType.Phone, match.Start, match.Start + match.Length, 2);
            }
        }
    }
}
