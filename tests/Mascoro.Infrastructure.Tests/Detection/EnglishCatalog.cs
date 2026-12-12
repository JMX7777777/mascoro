namespace Mascoro.Infrastructure.Tests.Detection;

/// <summary>
/// Phase 17 — englischer Katalog E1 (Entwicklung): typische englische Geschäftstexte (UK, US, international) mit markierten
/// Werten. An ihm wird die Erkennung verbessert. Geschrieben VOR den englischen Regeln; Grundlage der Ausgangsmessung.
/// Erfundene Personen und Firmen; Telefonnummern aus Bereichen für Film/Beispiele (UK 01632/07700 900, US 555-01xx).
/// </summary>
public static class EnglishCatalog
{
    public static readonly string[] Samples =
    [
        // Personen mit Anrede, Stichwort, Gruß
        "Dear Mr ⟦Person|Hargreaves⟧, thank you for your letter of 4 March.",
        "Dear Mrs ⟦Person|Patel⟧,",
        "Present: Ms ⟦Person|Olivia Bennett⟧ (Finance), Dr ⟦Person|Samuel Okafor⟧ (Legal)",
        "The inspection was carried out by Mr. ⟦Person|Daniel Fitzgerald⟧ on behalf of the landlord.",
        "Contact person: ⟦Person|Rachel Lindqvist⟧",
        "Prepared by: ⟦Person|Thomas Whitaker⟧",
        "Kind regards,\n⟦Person|Hannah Corcoran⟧",
        "Best regards,\n⟦Person|Michael Brennan⟧\nCustomer Service",
        "Yours sincerely,\n⟦Person|Margaret Holloway⟧",
        "Hi ⟦Person|Jessica⟧, could you send me the latest figures?",
        "Customer: ⟦Person|Robert Ashworth⟧",
        "Tenant: ⟦Person|Aisha Rahman⟧, flat 3",
        "Attendees: ⟦Person|Peter Novak⟧, ⟦Person|Laura Jenkins⟧ and ⟦Person|Kevin Doyle⟧",
        "The complaint was raised by ⟦Person|Emily Sanderson⟧ last Tuesday.",
        "I spoke to ⟦Person|James⟧ from the control room this morning.",
        "Signed: ⟦Person|A. Kowalczyk⟧",
        "From: ⟦Person|Sarah Mitchell⟧",
        "Mr ⟦Person|Hargreaves⟧ asked for a written reply. Later ⟦Person|Hargreaves⟧ called again.",
        "Prof. ⟦Person|Helen Marsh⟧ will chair the meeting.",

        // E-Mail
        "Please reply to ⟦Email|j.harper@northfield-utilities.co.uk⟧ by Friday.",
        "Questions can be sent to ⟦Email|support@riverside-water.com⟧.",
        "My address is ⟦Email|mike.dawson [at] example [dot] org⟧",

        // Telefon (UK, US, international)
        "Phone: ⟦Phone|01632 960 123⟧",
        "Call me on ⟦Phone|07700 900 456⟧ if anything changes.",
        "Tel. ⟦Phone|+44 20 7946 0958⟧",
        "You can reach our hotline at ⟦Phone|(202) 555-0147⟧.",
        "Mobile: ⟦Phone|+1 202 555 0143⟧",
        "Please call ⟦Phone|+353 1 555 0198⟧ (Dublin office).",
        "Fax: ⟦Phone|0161 496 0712⟧",

        // Anschrift (UK, US)
        "Address: ⟦Address|14 Elm Street⟧, ⟦Address|Manchester M1 4BT⟧",
        "The property is located at ⟦Address|221 Baker Road⟧, ⟦Address|London NW1 6XE⟧.",
        "Delivery address: ⟦Address|42 Station Lane⟧, ⟦Address|Leeds LS1 4AP⟧",
        "Our office: ⟦Address|1600 Maple Avenue⟧, ⟦Address|Springfield, IL 62704⟧",
        "He lives at ⟦Address|7 Church Close⟧ in ⟦Address|York YO1 7HH⟧.",
        "Send the documents to ⟦Address|PO Box 4471⟧, ⟦Address|Bristol BS1 3XX⟧.",
        "The leak was reported at ⟦Address|88 Victoria Drive⟧.",
        "Meeting point: ⟦Address|5 Harbour Way⟧, ⟦Address|Cardiff CF10 4PA⟧",

        // Bank
        "Please transfer the amount to IBAN ⟦Iban|GB82 WEST 1234 5698 7654 32⟧.",
        "Account holder: ⟦Person|Laura Jenkins⟧, IBAN ⟦Iban|IE29 AIBK 9311 5212 3456 78⟧",
        "Bank details: sort code ⟦CustomerNumber|20-00-00⟧, account number ⟦CustomerNumber|55779911⟧",

        // Steuer, Sozialversicherung
        "National Insurance number: ⟦SocialSecurity|QQ 12 34 56 C⟧",
        "His NI number is ⟦SocialSecurity|AB123456D⟧.",
        "Social Security Number: ⟦SocialSecurity|078-05-1120⟧",
        "VAT number ⟦TaxId|GB123456789⟧",
        "Unique Taxpayer Reference (UTR): ⟦TaxId|1234567890⟧",

        // Geburtsdatum, Alter
        "Date of birth: ⟦DateOfBirth|12/03/1984⟧",
        "DOB ⟦DateOfBirth|3 May 1979⟧",
        "The claimant, born ⟦DateOfBirth|14 February 1962⟧, has lived there since 1990.",
        "Mr ⟦Person|Hughes⟧ (⟦DateOfBirth|81⟧ years old) was not at home.",
        "a ⟦DateOfBirth|52⟧-year-old woman reported the smell of gas",

        // IP, Zugangsdaten
        "Failed login from ⟦IpAddress|203.0.113.77⟧ at 02:14.",
        "Username: ⟦Credential|r.ashworth⟧, password: ⟦Credential|Spring!2025⟧",
        "The Wi-Fi password is ⟦Credential|Blue-Kettle-48⟧",
        "PIN ⟦Credential|4471⟧",

        // Kunden- und Vorgangsnummern
        "Customer number: ⟦CustomerNumber|CN-4410-2281⟧",
        "Your account number ⟦CustomerNumber|8820 1145 77⟧ has been credited.",
        "Invoice no. ⟦CustomerNumber|INV-2026-00871⟧",
        "Our reference: ⟦CustomerNumber|REF/2026/1187⟧",
        "Order number ⟦CustomerNumber|774-1192-55⟧",
        "Policy number: ⟦CustomerNumber|PL-99231-04⟧",
        "Employee ID ⟦CustomerNumber|E-20417⟧",
        "Case reference ⟦CustomerNumber|CR-2026-4417⟧",
        "Meter number: ⟦CustomerNumber|K09A 776512⟧",
    ];

    /// <summary>Englische Texte ohne personenbezogene Werte — hier darf nichts gefunden werden.</summary>
    public static readonly string[] Negatives =
    [
        "The annual report covers 12 regions and 4,500 customers.",
        "Please see section 4.2 and table 7 for details.",
        "The meeting starts at 10:30 in room 204.",
        "Pressure dropped by 15 percent between March and May 2025.",
        "Kind regards from the whole team!",
        "Our new pricing applies from 1 January 2027.",
        "Main Street businesses reported fewer complaints this year.",
        "Version 2.4 of the app fixes several bugs.",
        "The password policy requires at least 12 characters.",
        "Contact our support team via the website.",
        "Customers in London and Manchester were informed.",
        "We replaced 300 meters of pipe in 2024.",
        "Monday to Friday, 8 am to 6 pm.",
        "The ISO 27001 audit is planned for next spring.",
        "Total cost: £12,400 including VAT.",
        "Dear customer, thank you for choosing us.",
        "Station Road is closed until further notice.",
        "The Head of Operations approved the plan.",
    ];
}
