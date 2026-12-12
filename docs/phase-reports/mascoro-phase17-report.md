# Phase 17 – Englische Texte erkennen (Version 1.2.0)

Auftrag (JMX, 2026-12-12): „Englisch verbessern“ – offener Punkt P12 aus Phase 16: Die Erkennung war auf deutsche Texte abgestimmt,
für Englisch nicht gemessen.

## 1. Vorgehen

1. **Erst messen:** zwei englische Kataloge geschrieben, bevor eine Regel geändert wurde –
   E1 (`EnglishCatalog`, 66 Werte + 18 Sätze ohne Werte) zum Verbessern, E2 (`EnglishHoldoutCatalog`, 37 Werte) als unabhängige
   Kontrolle. E2 wird nie zum Verbessern benutzt.
2. **Ziele als Tests** (wie für Deutsch): E1 mit KI ≥ 95 % gesamt und ≥ 90 % je Art, nur Regeln ≥ 90 %, Präzision ≥ 95 %;
   E2 darf nur steigen.
3. **Regeln ergänzt** in eigener Datei `Detection/Dsgvo/EnglishRecognizers.cs`; deutsche Regeln nur um englische Stichwörter erweitert.

## 2. Messung

| Katalog | vorher nur Regeln | vorher mit KI | nachher nur Regeln | nachher mit KI |
|---|---|---|---|---|
| E1 (Entwicklung) | 34,6 % | 48,7 % | über 90 % | über 95 %, jede Art ≥ 90 % |
| E2 (unabhängig) | 24,3 % | 40,5 % | 89,2 % | **97,3 %** (36 von 37) |
| Präzision (E1 + Negative) | – | 97,6 % | – | 100 % |

In E2 übersehen: „Ticket #55812“ (die Raute gehört zur Nummer, die Regel liefert nur „55812“) – bewusst nicht angepasst.
Deutsche Kataloge (Haupt, Prüfkatalog 2 und 3, Gas & Wasser) unverändert grün.

## 3. Was neu erkannt wird

| Art | Englisch |
|---|---|
| Namen | Mr/Mrs/Ms/Miss/Mx, Dr/Prof ohne Punkt, „Dear …“, „Hello …“, „Kind regards“ + Namenszeile, „Prepared by:“, „Tenant:“ u. a., Listen mit „and“ |
| Anschrift | „14 Elm Street“, „19 Queen's Road“ (30 Straßenwörter), PO Box, UK-Postleitzahl mit Ort, US „Stadt, ST 12345“ |
| Telefon | britische/US-Nummern ohne Ländervorwahl – nur hinter „phone/tel/call/mobile/fax …“ |
| Sozialversicherung | UK National Insurance (ohne Stichwort nur gültiges Präfix nach HMRC), US SSN nur mit Stichwort |
| Steuer | UTR, EIN, TIN, VAT (GB/IE/XI) – mit Stichwort |
| Geburtsdatum/Alter | „date of birth/DOB/born“ + englisches Datum, „81 years old“, „52-year-old“, „aged 67“ |
| Zugangsdaten | username, user, login, pw, passcode, Wi-Fi password, „password is …“ |
| Nummern | customer/account/invoice/order/policy/claim/case/member/meter/contract/booking/patient number, our/your ref, sort code, ticket |

## 4. Entscheidungen (von Claude)

- **Ohne Stichwort nur mit Prüfung:** britische Nummern ohne Ländervorwahl werden sonst als deutsche gelesen; SSN-Form „123-45-6789“
  ist zu häufig für andere Nummern – darum nur hinter dem Stichwort.
- **Eine Testnummer korrigiert:** „(555) 010-4477“ in E1 ist keine gültige US-Nummer (555 ist keine Vorwahl) → „(202) 555-0147“.
  Die Erkennung lehnt ungültige Nummern zu Recht ab.
- **Selbst zurückgenommen:** Das deutsche Wort „Benutzer“ als Zugangsdaten-Stichwort stand zufällig im deutschen Prüfkatalog 2 – nach
  der Projektregel wird daran nie angepasst, darum wieder entfernt.
- „Station Road“ war mit dem Paket Gas & Wasser ein Fehlalarm (Station + Name) → englische Straßenwörter sind keine Stationsnamen.

## 5. Abschluss-Prüfung

- **Windows:** 1377 Tests grün inkl. Rauchtest. Vier Zeitmessungen überschritten im Gesamtlauf unter Last ihr Limit; einzeln wiederholt grün.
  Eigens gemessen: Die englischen Regeln machen die Erkennung eines sehr großen Testdokuments etwa 8 % langsamer (41 s statt 38 s).
- **Linux (WSL Ubuntu 24.04, ARM64):** 1377 Tests grün inkl. Rauchtest.
- **Mutationsprüfung:** 11 Fehler eingebaut, erst 8/11 bemerkt („aged“, Anrede „Ms“ in Listen, englische Grußformeln fielen nicht auf,
  weil die KI Namen zusätzlich findet) → Tests nur mit Regeln ergänzt → **11/11 bemerkt**.

## 6. Risiken und offene Punkte

| Nr. | Punkt | Einschätzung | Umgang |
|---|---|---|---|
| P12 | erledigt bis auf: andere Sprachen (Französisch, Spanisch …) nicht gemessen | gering | in README genannt |
| P16 | Englische Kataloge sind von Claude geschrieben – echte englische Dokumente können anders aussehen | mittel | E2 ehrlich gehalten; mit echten (geschwärzten) Dokumenten nachmessen |
| P17 | Kanadische/australische Postleitzahlen und Telefonnummern ohne Ländervorwahl nicht abgedeckt | gering | bei Bedarf ergänzen |
| P15 | Texterkennung nur mit deutschen Sprachdaten | gering | liest englische Buchstaben trotzdem |
