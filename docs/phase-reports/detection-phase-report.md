# Abschlussbericht: DsgvoEngine + DvgwEngine (Erkennung)

**Phase:** 5 · **Datum:** 2026-12-04 · **Status:** abgeschlossen (Windows + Linux geprüft)

Diese Phase findet schützenswerte Angaben im Dokumenttext: Personendaten (DSGVO) und Betriebsdaten von
Gas-/Wasserversorgern (DVGW). Sie ersetzt noch nichts — das macht die TokenEngine (Phase 6).

---

## 1. Entscheidungen (von JMX bestätigt, 2026-12-04)

| Entscheidung | Begründung |
|---|---|
| **Eigene Regeln statt TasmanianDevil** | TasmanianDevil ist kaum gepflegt, englischsprachig und kennt kein Deutsch/DVGW. Eigene Regeln sind prüfbar und offline. |
| **Umstieg auf .NET 10** (SDK 10.0.404, `global.json`) | .NET 9 endet 05/2026 (STS); .NET 10 ist LTS bis 11/2028. Alle Pakete auf 10.0.15. |
| **Regeln jetzt, KI in Phase 8** | Namen ohne Hinweiswörter brauchen Sprachverständnis (Phi-3-mini, Phase 8). Die Regeln bilden die sichere Grundlage. |
| Telefonnummern über **libphonenumber-csharp 9.0.44** (Apache-2.0) | Googles Nummernplan-Daten für alle Länder — selbst geschriebene Telefon-Regex ist unzuverlässig. |
| Neuer Typ **`EntityType.CustomerNumber = 11`** | Kunden-, Vertrags-, Rechnungsnummer, Marktlokation, Zählpunkt (Masterplan nennt „Kundennummern“ ausdrücklich). |
| **Regelwerke werden erkannt, aber nie anonymisiert** | „DVGW G 260“, „DIN EN 1555“, „§ 16 BetrSichV“ sind öffentlich und für die KI-Antwort nötig. `DvgwEngine.FindRulesetReferences` liefert sie; die Erkennung meldet in diesen Bereichen nichts. |
| Ort: `src/Mascoro.Infrastructure/Detection/` | Core bleibt ohne Fremdbibliotheken (wie in Phase 4). |

## 2. Was gebaut wurde

```
Detection/
├── TextView.cs           Bereinigte Sicht: unsichtbare Zeichen raus, Sonder-Leerzeichen/Vollbreite → normal,
│                         Fundstellen werden exakt auf den Originaltext zurückgerechnet
├── DetectionPipeline.cs  Ablauf: Schutzbereiche → alle Erkenner → längste/stärkste Fundstelle gewinnt →
│                         mit früheren Fundstellen zusammenführen (nie überlappend), Regex-Zeitlimit 2 s
├── ReferenceSpans.cs     Geschützte Bereiche: DVGW-Regelwerke, Normen, Paragraphen
├── Checksums.cs          IBAN (mod 97), Steuer-ID (ISO 7064), Rentenversicherungsnr., MaLo-ID, GLN/EAN-13
├── Patterns.cs / Labelled.cs   Bausteine (Zahl, Datum, Kennung) + „Stichwort: Wert“-Erkenner
├── DsgvoEngine.cs / DvgwEngine.cs
├── Dsgvo/  PersonRecognizer (7 Regeln: Anrede, Stichwort-Listen, Grußformel, Anrede „Hallo“, Vornamenkette,
│           Folgeerwähnung, eindeutiger Nachname), PersonNames (≈ 700 Vornamen, multikulturell),
│           TableRecognizer (Tabellen/CSV mit Spaltenkopf), DsgvoRecognizers (E-Mail, Telefon, IBAN, Steuer-ID,
│           USt-IdNr, SV-Nummer, Geburtsdatum/Alter/Jahrgang, IP, Zugangsdaten, Kundennummern, Adressen)
└── Dvgw/   DvgwRecognizers (Station, Netzabschnitt, Druck, MOP/MIP/DP, Druckstufe, Leckrate, Koordinaten in
            6 Schreibweisen, Zählernummer DIN 43863, Betreiber-GLN, Flurstück/Gemarkung/Grundbuch, Prüfdatum)
```

Beide Engines sind als Singleton registriert (`AddMascoroInfrastructure`).

## 3. Messung — ehrlich getrennt

| Katalog | Inhalt | Erkannt | Fehlalarme |
|---|---|---|---|
| DSGVO-Hauptkatalog | 131 Texte, 149 Fundstellen | **148 / 149 (99,3 %)** | 0 |
| DVGW-Katalog | 83 Texte, 81 Fundstellen | **81 / 81 (100 %)** | 0 |
| Negativ-Texte | 30 Texte ohne schützenswerte Angaben | — | 0 |
| **Prüfkatalog 2 (unabhängig)** | 30 Texte, 44 Fundstellen | **31 / 44 (70,5 %)** | 0 |

**Wichtig:** Die beiden Hauptkataloge und die Regeln stammen vom selben Autor (Claude). 99–100 % dort beweist
nur, dass die Regeln das abdecken, woran gedacht wurde. Darum gibt es den **Prüfkatalog 2**: geschrieben, nachdem
die Regeln fertig waren, und die Regeln wurden daran **nicht** angepasst. Seine 70,5 % sind die realistischere Zahl.

Verlauf: Prüfkatalog 1 ergab zunächst **66 %** (29/44). Die Regeln wurden für die gefundenen *Kategorien*
verbessert (Tabellen, GROSSGESCHRIEBENE Namen, Alter/Jahrgang, „Dorstener Str.“, „Liter pro Stunde“, „N/E“ ohne °,
Quartalsangaben, Flurstück-Listen); danach wanderte er in den Hauptkatalog.

Der Test `Holdout_catalogue_written_after_the_rules_is_measured_honestly` sichert den Stand: Erkennung ≥ 70 %,
Präzision ≥ 95 %. Der Wert darf nur steigen.

**Masterplan-Abnahme:** „95 % Erkennungsrate in Testsuite“ und „DVGW-Testkatalog erfolgreich“ sind für die
Testsuite erfüllt. Für **unbekannte** Texte gilt das nachweislich noch nicht — siehe Risiko R1.

### Was Prüfkatalog 2 verfehlt (13 Fundstellen)

| Lücke | Beispiel |
|---|---|
| Name nach „Unterschrieben:“ / „Schadensmeldung von“ | „A. Brzezinski“, „Marius Gottschalk“ |
| Geburtsjahr allein nach „geb.“ | „geb. 1979“ |
| Benutzername ohne Ziffer/Sonderzeichen-Regel | „Benutzer t.krings“ |
| Aktenzeichen | „Ihr Zeichen: KA/2026/1187“ |
| Datum nach „am … gewartet“ | „wurde am 17.09.2026 gewartet“ |
| Netz-/Stationsnamen ohne Kennzahl | „Leitung HD-07“, „Stationen Nord und Süd“, „Zone West“ |
| Leckrate in „Prozent“ ausgeschrieben | „0,2 Prozent“ |
| Grad-Minuten mit Strichzeichen ′ | „52°31′N 13°24′O“ |
| Zählernummer mit Leerzeichen | „Nr. 83 140 552“ |

## 4. Gefundene und behobene Lücken (während der Phase)

- **Sicherheitslücke in Abhängigkeit:** PDFsharp zog `System.Security.Cryptography.Pkcs 8.0.1` mit bekannter
  Schwachstelle (vom .NET-10-Audit gemeldet) → fest auf 10.0.15 angehoben.
- **Datum als Telefonnummer:** libphonenumber hält „03.02.2025“ für gültig → Datumsfilter (Test vorhanden).
- **„Herstellnummer“ enthält „tel“** → Telefon-Stichwort nur am Wortanfang.
- **Tarnung:** Null-Breite-Leerzeichen und Vollbreite-＠ in E-Mails → `TextView` (Tests vorhanden).
- **Präparierter Text:** Regex-Zeitlimit; Zeitüberschreitung bricht fail-closed ab, ohne den Dokumenttext in der
  Ausnahme mitzuschleppen. 2-MB-Dokument < 60 s, bösartiges Muster < 20 s (Tests).
- **Überlappungen** werden pro Zeichen geprüft (linear statt quadratisch) — sonst bräche das spätere Ersetzen den Text.
- **Anreden in Listen** („Hr. Pfeiffer, Fr. Dr. Sandmann“) wurden selbst als Name gemeldet → behoben (Test).

**Mutationsproben** (absichtlich eingebauter Fehler muss von Tests bemerkt werden) — alle 8 erkannt:
IBAN-Prüfsumme abgeschaltet, unsichtbare Zeichen nicht entfernt, frühere Fundstellen verworfen, Telefon-Datumsfilter
entfernt, Regelwerke nicht geschützt, Folgeerwähnungen abgeschaltet, Überlappungen erlaubt, Reihenfolge nach Länge
ignoriert. (Zwei davon fielen zuerst *nicht* auf → Tests nachgeschärft, `DetectionPipelineTests.cs` neu.)

## 5. Verbleibende Risiken

| # | Risiko | Bewertung | Gegenmaßnahme |
|---|---|---|---|
| R1 | **Namen und Bezeichnungen ohne Hinweiswort** werden übersehen (Prüfkatalog 2: 70,5 %) | **hoch** — ein übersehener Name geht im Klartext an die KI | Phase 8 (KI-Erkennung); bis dahin Vorschau mit manueller Freigabe in der UI (Phase 10) einplanen |
| R2 | Testkataloge sind selbst geschrieben | hoch | **JMX:** 10–20 echte, vorher von Hand geschwärzte Dokumente (Prüfbericht, Kundenbrief, Störungsmeldung) als dritten Katalog |
| R3 | Präzision bei echten Texten unbekannt (Fehlalarme machen den Text für die KI unbrauchbar) | mittel | wie R2 |
| R4 | Schutzbereich für Regelwerke könnte eine Kennung wie „W 12“ (z. B. Wohnung 12) fälschlich schützen | niedrig–mittel | Muster eng (nur G/W/GW + Nummer); bei echten Daten prüfen |
| R5 | Nur Deutsch (Anreden, Monate, Stichwörter) | mittel | Erweiterung bei Bedarf; Phase 8 |
| R6 | Namenslisten veralten / unvollständig | niedrig | Kontextregeln tragen den Großteil; Listen erweiterbar |

## 6. Verbesserungsvorschläge

1. Vorschau mit „Treffer bestätigen / ergänzen“ vor dem Versand (Phase 10) — schließt R1 praktisch.
2. Dritter Prüfkatalog aus echten, geschwärzten Dokumenten (R2/R3).
3. Phase 8 so einbinden, dass die KI nur *ergänzt* (Regeln bleiben die Untergrenze).
4. Prüfkatalog-2-Lücken aus §3 gezielt schließen — danach neuen unabhängigen Katalog 3 schreiben.

## 7. Prüfnachweis

| Testprojekt | Tests | Windows | Linux (WSL) |
|---|---|---|---|
| Mascoro.Core.Tests | 50 | ✅ | ✅ |
| Mascoro.Security.Tests | 73 | ✅ | ✅ |
| Mascoro.Infrastructure.Tests (davon 65 Erkennung) | 150 | ✅ | ✅ |
| Mascoro.Presentation.Tests | 13 | ✅ | ✅ |
| Mascoro.UI.Tests | 8 | ✅ | ✅ |
| Mascoro.Integration.Tests | 6 | ✅ | ✅ |
| Mascoro.UI.SmokeTests | 1 | ✅ | ✅ |
| **Summe** | **301** | ✅ | ✅ |

Build: 0 Fehler, 0 Warnungen (`TreatWarningsAsErrors`), .NET 10.

---

## Nachtrag (2026-12-04, Phase 7)

OCR-Messungen zeigten: Tesseract liest eine IBAN oft mit **einem** falschen Zeichen („DES89 …“, „37O4“) — die Prüfsumme
stimmt dann nicht, und die IBAN wäre durchgerutscht. Neu: Hinter „IBAN“/„Bankverbindung“ wird der Wert **immer**
geschützt (mindestens 12 Ziffern), auch ohne gültige Prüfsumme. Ohne Stichwort gilt weiter nur die Prüfsumme.
Kataloge unverändert bei 0 Fehlalarmen. Details: `ocr-phase-report.md`.
