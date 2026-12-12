namespace Mascoro.Infrastructure.Tests.Detection;

/// <summary>
/// DSGVO-Testkatalog (Masterplan Phase „DSGVO-Engine“: 95 % Erkennungsrate in der Testsuite).
/// Realistische Texte aus dem Alltag eines Gas-/Wasserversorgers; jede personenbezogene Angabe ist markiert.
/// Alle Namen, Nummern und Adressen sind erfunden; IBAN/Steuer-ID/SV-Nummern haben gültige Prüfziffern.
/// </summary>
public static class DsgvoCatalog
{
    public static readonly string[] Samples =
    [
        // ── Namen ───────────────────────────────────────────────────────────────
        "Prüfbericht erstellt von ⟦Person|Hans Müller⟧, Tel. ⟦Phone|0231 9876-543⟧, E-Mail ⟦Email|h.mueller@stadtwerke-beispiel.de⟧.",
        "Sehr geehrte Frau ⟦Person|Yılmaz⟧,\nvielen Dank für Ihre Nachricht vom 3. März.",
        "Sehr geehrter Herr Dr. ⟦Person|Krause⟧,\nanbei erhalten Sie das Protokoll der Begehung.",
        "Mit freundlichen Grüßen\n⟦Person|Sabine Kowalski⟧\nNetzmeisterin",
        "Ansprechpartner: ⟦Person|Mehmet Öztürk⟧ (Bereitschaftsdienst), mobil ⟦Phone|+49 171 2345678⟧",
        "Die Arbeiten wurden von ⟦Person|Jürgen Schäfer⟧ und ⟦Person|Thomas Becker⟧ durchgeführt.",
        "⟦Person|Anna Lehmann⟧ hat die Abnahme am Montag bestätigt.",
        "Kunde: ⟦Person|Weber, Klaus⟧",
        "gez. ⟦Person|M. Hoffmann⟧",
        "Laut Frau ⟦Person|Schulz⟧ war der Schieber bereits geschlossen.",
        "Bitte Rückruf an ⟦Person|Piotr Nowak⟧ unter ⟦Phone|0201 / 45 67 89⟧.",
        "Der Monteur ⟦Person|Ali Hassan⟧ meldete Gasgeruch im Keller.",
        "Herr ⟦Person|Brandt⟧ war vor Ort. Später rief ⟦Person|Brandt⟧ erneut an.",
        "Teilnehmer: Dr. ⟦Person|Petra Vogel⟧, ⟦Person|Stefan Wolf⟧, ⟦Person|Lukas Neumann⟧",
        "Sachbearbeiterin ⟦Person|Christina Albrecht-Kühn⟧ (Durchwahl -214)",
        "Die Familie ⟦Person|Schröder⟧ meldete einen Wasserschaden.",
        "Prüfer: ⟦Person|K. Zimmermann⟧, Sachverständiger nach G 1000",
        "Hallo ⟦Person|Markus⟧,\nanbei der Bericht zur Störung.",
        "Verfasser: ⟦Person|Olga Iwanowa⟧",
        "Melder: ⟦Person|Nguyen Van Minh⟧",
        "⟦Person|Frank Meier⟧ übernimmt ab sofort die Bauleitung.",
        "Vertreten durch Herrn ⟦Person|Günter Fuchs⟧, Leiter Netzbetrieb.",
        "cc: ⟦Person|Julia Braun⟧; ⟦Person|Tobias Krüger⟧",
        "Die Zählerablesung erfolgte durch ⟦Person|Fatma Demir⟧.",

        // ── E-Mail ──────────────────────────────────────────────────────────────
        "Rückfragen bitte an ⟦Email|info@gw-netz-beispiel.de⟧.",
        "Rechnung an ⟦Email|max.mustermann+rechnung@example.de⟧ gesendet.",
        "Kontakt: ⟦Email|anna.lehmann [at] versorger-nord [dot] de⟧",
        "Verteiler: ⟦Email|NETZLEITSTELLE@EWV-NORD.DE⟧",
        "Bitte an ⟦Email|pruefer_17@labor.beispiel.co.uk⟧ weiterleiten.",
        "Absender: ⟦Email|j.oeztuerk@stadtwerke-sued.de⟧",

        // ── Telefon ─────────────────────────────────────────────────────────────
        "Erreichbar unter ⟦Phone|(030) 12345678⟧.",
        "Zentrale: ⟦Phone|+49 (0) 89 123456-0⟧",
        "Tel.: ⟦Phone|06221/123456⟧",
        "Mobil ⟦Phone|0171-2345678⟧, Fax ⟦Phone|0711 98765-99⟧",
        "Rufbereitschaft: ⟦Phone|0049 711 987654⟧",
        "Österreich: ⟦Phone|+43 1 5331234⟧, Schweiz: ⟦Phone|+41 44 668 18 00⟧",
        "Störungshotline ⟦Phone|0800 1234567⟧ (kostenfrei)",

        // ── Adressen ────────────────────────────────────────────────────────────
        "Anschrift: ⟦Address|Hauptstraße 12⟧, ⟦Address|45127 Essen⟧",
        "Der Hausanschluss ⟦Address|Am Wasserturm 3a⟧ ist undicht.",
        "Baustelle ⟦Address|Lindenallee 7-9⟧, Zufahrt über den Hof.",
        "Neue Adresse: ⟦Address|Bahnhofstr. 45⟧, ⟦Address|D-80331 München⟧",
        "Gasgeruch gemeldet in ⟦Address|An der Kirche 2⟧.",
        "Treffpunkt ⟦Address|Kurt-Schumacher-Platz 1⟧, ⟦Address|60311 Frankfurt am Main⟧",
        "Wohnhaft ⟦Address|Im Winkel 14⟧, ⟦Address|01067 Dresden⟧",
        "Rohrbruch vor ⟦Address|Alte Dorfstraße 8⟧.",
        "Postanschrift: ⟦Address|Postfach 10 12 34⟧, ⟦Address|10115 Berlin⟧",
        "Hydrant vor dem Haus ⟦Address|Rheinuferweg 101⟧ beschädigt.",

        // ── IBAN ────────────────────────────────────────────────────────────────
        "IBAN: ⟦Iban|DE86 5346 4097 4071 0507 24⟧",
        "Bitte überweisen Sie auf ⟦Iban|DE02 1203 0000 0000 2020 51⟧.",
        "Bankverbindung ⟦Iban|DE89370400440532013000⟧ (Sparkasse)",
        "Lastschrift von ⟦Iban|DE14 6299 2312 2795 7422 88⟧ eingezogen.",
        "Konto in Österreich: ⟦Iban|AT36 2188 9582 0130 4782⟧",
        "Erstattung auf ⟦Iban|CH56 1774 7622 0265 9345 5⟧",
        "Neue Bankverbindung: ⟦Iban|NL87 ABNA 9548 7386 49⟧",
        "IBAN ⟦Iban|DE41 8822 0482 2179 4198 93⟧, BIC GENODEF1XXX",

        // ── Steuer-ID / Steuernummer ───────────────────────────────────────────
        "Steuer-ID: ⟦TaxId|65388297184⟧",
        "Steueridentifikationsnummer ⟦TaxId|77 620 983 519⟧",
        "IdNr. ⟦TaxId|90536542158⟧",
        "Steuernummer ⟦TaxId|123/456/78901⟧ beim Finanzamt Essen-Süd",
        "St.-Nr. ⟦TaxId|21/815/08150⟧",
        "USt-IdNr.: ⟦TaxId|DE123456789⟧",

        // ── Sozialversicherung ──────────────────────────────────────────────────
        "Rentenversicherungsnummer ⟦SocialSecurity|42 090962 O 179⟧",
        "SV-Nr.: ⟦SocialSecurity|28 040778 K 096⟧",
        "Sozialversicherungsnummer ⟦SocialSecurity|65080754G853⟧",
        "Versicherungsnummer: ⟦SocialSecurity|24 260299 E 910⟧",

        // ── Geburtsdatum ────────────────────────────────────────────────────────
        "⟦Person|Hans Peter Lorenz⟧, geb. ⟦DateOfBirth|12.03.1965⟧",
        "geboren am ⟦DateOfBirth|3. Mai 1971⟧ in Bochum",
        "Geburtsdatum: ⟦DateOfBirth|1980-07-14⟧",
        "Mitarbeiter (* ⟦DateOfBirth|07.11.1959⟧) seit 1985 im Betrieb",
        "Kundin (geb. ⟦DateOfBirth|02.02.88⟧) widerspricht der Ablesung.",

        // ── IP-Adressen ─────────────────────────────────────────────────────────
        "Fernwirkanlage erreichbar unter ⟦IpAddress|192.168.10.25⟧.",
        "Gateway ⟦IpAddress|10.0.0.1⟧, Leitwarte ⟦IpAddress|172.16.4.200⟧:502",
        "IPv6: ⟦IpAddress|2001:db8::8a2e:370:7334⟧",
        "Zugriff von ⟦IpAddress|fe80::1⟧ protokolliert.",

        // ── Zugangsdaten ────────────────────────────────────────────────────────
        "Passwort: ⟦Credential|Sommer2024!⟧",
        "Kennwort ⟦Credential|Gas#Netz_77⟧ bitte ändern.",
        "PIN: ⟦Credential|4711⟧",
        "password=⟦Credential|hunter2⟧",
        "WLAN-Schlüssel: ⟦Credential|xY9!kLm2$Qr⟧",

        // ── Kundennummern (Masterplan) ──────────────────────────────────────────
        "Kundennummer: ⟦CustomerNumber|100234567⟧",
        "Kd.-Nr. ⟦CustomerNumber|K-2024-0815⟧",
        "Vertragskonto ⟦CustomerNumber|2000 1234 5678⟧",
        "Vertragsnummer: ⟦CustomerNumber|VN 4711-0815⟧",
        "Ihre Kundennr. ⟦CustomerNumber|884231⟧ bitte immer angeben.",
        "Marktlokation ⟦CustomerNumber|53420142283⟧",
        "MaLo-ID: ⟦CustomerNumber|50989925837⟧",
        "Zählpunkt ⟦CustomerNumber|DE0005432100000000000000012345678⟧",
        "Rechnungsnummer: ⟦CustomerNumber|RE-2026-004711⟧",
        "Debitor ⟦CustomerNumber|300412⟧ ist im Mahnverfahren.",

        // ── Übernommen aus Prüfkatalog 1 (2026-12-04): Die Regeln wurden an diesen Texten verbessert, daher
        //    zählen sie nicht mehr als unabhängige Messung. Unabhängig ist jetzt HoldoutCatalog (Prüfkatalog 2).
        // Weitergeleitete E-Mail
        "-----Ursprüngliche Nachricht-----\nVon: ⟦Person|Dirk Lambrecht⟧ <⟦Email|d.lambrecht@netze-west.de⟧>\nGesendet: Dienstag, 3. November 2026 08:14\nAn: ⟦Person|Ines Wohlfahrt⟧\nBetreff: Störung Ortsnetz",
        "Bitte ruf mich zurück, ⟦Phone|0157 31234567⟧. Gruß ⟦Person|Bernd⟧",
        // Tabellen / CSV
        "Name;Vorname;Telefon;Straße\n⟦Person|Wiegand⟧;⟦Person|Corinna⟧;⟦Phone|02361 58830⟧;⟦Address|Kampstraße 4⟧",
        "Monteur\tStunden\tDatum\n⟦Person|Yusuf Aksoy⟧\t6,5\t14.10.2026",
        "Prüfer | Station | Ergebnis\n⟦Person|R. Kleinschmidt⟧ | GDRM ⟦StationId|Hellweg 3⟧ | i. O.",
        // Großbuchstaben, Nachname zuerst
        "ANTRAGSTELLER: ⟦Person|BREUER, MONIKA⟧",
        "Eigentümer: ⟦Person|Hasselbach⟧, ⟦Person|Gerlinde⟧, wohnhaft ⟦Address|Mühlenweg 17⟧, ⟦Address|58452 Witten⟧",
        // Fließtext ohne Anrede
        "Nach Rücksprache mit ⟦Person|Kowalczyk⟧ wird der Schieber morgen getauscht.",
        "⟦Person|Svenja Ostendorf⟧ und ⟦Person|Ralf Tiemann⟧ übernehmen die Rufbereitschaft.",
        "Die Anwohnerin ⟦Person|Hildegard Pöppelmann⟧ (⟦DateOfBirth|81⟧ Jahre) meldete Gasgeruch.",
        // Telefonnummern in anderen Formaten
        "Rückruf erbeten: ⟦Phone|+49-2361-5883-0⟧",
        "Tel ⟦Phone|0 23 61 / 58 83 - 0⟧",
        // Adressen anders geschrieben
        "Einsatzort: ⟦Address|Dorstener Str. 112⟧, ⟦Address|45657 Recklinghausen⟧",
        "Leck vor Haus Nr. ⟦Address|14⟧ in der ⟦Address|Bergstraße⟧.",
        // Bankdaten ohne Stichwort, kleingeschrieben
        "überweisung bitte auf ⟦Iban|de44 5001 0517 5407 3249 31⟧",
        // Geburtsdatum anders
        "Herr ⟦Person|Albers⟧, Jahrgang ⟦DateOfBirth|1958⟧, ist seit 1984 im Bereitschaftsdienst.",
        // DVGW, andere Formulierungen
        "Die Anlage ⟦StationId|Westfalenstraße⟧ fährt mit ⟦PressureValue|0,8 bar⟧ Ausgangsdruck.",
        "p_ein = ⟦PressureValue|12 bar⟧, p_aus = ⟦PressureValue|55 mbar⟧",
        "Undichtigkeit an der Muffe, Leckmenge ca. ⟦LeakRate|40 Liter pro Stunde⟧.",
        "Koordinaten der Schadstelle: ⟦GeoCoordinate|51.6123 N, 7.1987 E⟧",
        "Regler-Seriennr. ⟦AssetSerial|RS-77812⟧, Baujahr 2009",
        "Nächster Prüftermin: ⟦InspectionDate|Q3/2027⟧",
        "Flurstücke ⟦CadastralRef|112/3⟧ und ⟦CadastralRef|112/4⟧ betroffen.",
        "Auslegung nach ⟦SafetyClass|MOP 4 bar⟧, Prüfdruck ⟦PressureValue|6 bar⟧ (1,5 × MOP).",
    ];

    /// <summary>Fachtexte ohne personenbezogene Daten — jede Fundstelle hier ist ein Fehlalarm.</summary>
    public static readonly string[] Negatives =
    [
        "Gemäß DVGW G 260 und G 459-1 wurde die Anlage geprüft.",
        "Die Stadtwerke betreiben 1.250 km Leitungsnetz.",
        "Am Montag, den 12.03.2026 um 10:30 Uhr beginnt die Besprechung.",
        "Installiert ist Version 2.4.1 der Fernwirksoftware.",
        "Rohre nach DIN EN 1555-2, Seite 3 von 12, Tabelle 4.",
        "Rechtsgrundlage ist Artikel 6 Abs. 1 lit. c DSGVO.",
        "Die Wasserstraße ist wegen Bauarbeiten gesperrt.",
        "Kosten: 12.500 EUR, Laufzeit 36 Monate, 4 Mitarbeiter.",
        "Er ist Herr der Lage und hat alles im Griff.",
        "Rohrdurchmesser DN 150, Länge 1.234,5 m, Baujahr 1978.",
        "Frank und frei gesagt: Die Dichtung war porös.",
        "Ernst zu nehmen ist der Hinweis auf Korrosion.",
        "Der Hausanschluss wurde nach Plan Nr. 7 verlegt.",
        "Die Störung wurde um 14:05 Uhr behoben, Dauer 45 Minuten.",
        "Wir bitten um Rückmeldung bis Freitag.",
        "Messwerte: 20,4 °C, pH 7,8, Leitfähigkeit 512 µS/cm.",
        "Am Ende der Leitung befindet sich ein Hydrant.",
        "Der Bericht umfasst 3 Anlagen und 2 Fotos.",
    ];
}
