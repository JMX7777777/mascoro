namespace Mascoro.Infrastructure.Tests.Detection;

/// <summary>
/// Phase 17 — englischer Prüfkatalog E2 (unabhängig, „Holdout“). Geschrieben zusammen mit E1, VOR den englischen Regeln;
/// die Regeln werden daran NIE angepasst. Er misst ehrlich, wie gut die Erkennung bei unbekannten englischen Texten ist.
/// Wird er doch einmal zum Verbessern genutzt, wandert er in <see cref="EnglishCatalog"/> und ein neuer entsteht.
/// </summary>
public static class EnglishHoldoutCatalog
{
    public static readonly string[] Samples =
    [
        "Dear Ms ⟦Person|Fairbanks⟧, we have received your request.",
        "On site: Mr ⟦Person|Colin Ridley⟧ (engineer) and Mrs ⟦Person|Pauline Ward⟧ (resident).",
        "Many thanks,\n⟦Person|Gareth Lloyd⟧",
        "Requested by: ⟦Person|Imogen Shaw⟧",
        "Hello ⟦Person|Priya⟧, the report is attached.",
        "According to ⟦Person|Martin Delaney⟧, the valve was closed at 3 pm.",
        "Owner: ⟦Person|Fiona MacLeod⟧",
        "Witness: ⟦Person|Ben Adeyemi⟧",
        "For enquiries write to ⟦Email|accounts@hillside-council.gov.uk⟧.",
        "cc: ⟦Email|t.morgan@brightwater.net⟧",
        "Telephone ⟦Phone|0113 496 0821⟧",
        "Please ring ⟦Phone|07700 900 312⟧ after 5 pm.",
        "US office: ⟦Phone|+1 (312) 555-0170⟧",
        "Correspondence address: ⟦Address|19 Queen's Road⟧, ⟦Address|Brighton BN1 3XE⟧",
        "The burst main is outside ⟦Address|63 Park Avenue⟧.",
        "Mailing address: ⟦Address|350 Oak Street⟧, ⟦Address|Portland, OR 97204⟧",
        "Flat 2, ⟦Address|11 Mill Lane⟧, ⟦Address|Oxford OX1 2JD⟧",
        "Refund to account ⟦Iban|GB33 BUKB 2020 1555 5555 55⟧",
        "NI no. ⟦SocialSecurity|JG 10 37 56 A⟧",
        "SSN ⟦SocialSecurity|219-09-9999⟧",
        "Born on ⟦DateOfBirth|21 July 1988⟧ in Glasgow.",
        "date of birth ⟦DateOfBirth|07/11/1955⟧",
        "the ⟦DateOfBirth|67⟧-year-old tenant",
        "Access from IP ⟦IpAddress|198.51.100.23⟧ was blocked.",
        "Login details – user: ⟦Credential|f.macleod⟧, pw: ⟦Credential|Harbour#77⟧",
        "Account no. ⟦CustomerNumber|4471 0098 21⟧",
        "Claim number: ⟦CustomerNumber|CLM-2026-0912⟧",
        "Ticket ⟦CustomerNumber|#55812⟧ has been closed.",
        "Membership number ⟦CustomerNumber|M-778120⟧",
        "Your ref: ⟦CustomerNumber|HB/2026/442⟧",
        "Tax reference ⟦TaxId|9876543210⟧",
        "The customer ⟦Person|Agnieszka Nowak⟧ disputes the estimated bill.",
    ];
}
