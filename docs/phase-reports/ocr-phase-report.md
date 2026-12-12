# Abschlussbericht: OcrEngine (Texterkennung für Scans)

**Phase:** 7 · **Datum:** 2026-12-04 · **Status:** abgeschlossen (Windows + Linux geprüft)

Gescannte Dokumente (Prüfprotokolle, Kundenbriefe, Faxe) enthalten keinen Text, nur Bilder. Diese Phase macht daraus
Text, damit die Erkennung (Phase 5) und die Platzhalter (Phase 6) auch dort greifen — vollständig offline.

---

## 1. Entscheidungen (von JMX bestätigt, 2026-12-04)

| Entscheidung | Doku vorher | Begründung |
|---|---|---|
| **Tesseract als eigenes Programm**, das die App startet | Tesseract (+ Windows OCR) | Bewährt, Apache-Lizenz, sehr gutes Deutsch, auf Windows/macOS/Linux inkl. ARM64. Ein Absturz durch ein präpariertes Bild trifft nur diesen Prozess, nicht die App. |
| **Kein Windows OCR** | „Windows OCR“ als zweiter Weg | Gibt es nur unter Windows → widerspricht „läuft auf allen Systemen“; gleiche Ergebnisse überall. |
| PaddleOCR (PaddleOcrNet) **verworfen** | — | Junges Paket eines Einzelentwicklers, Deutsch schlechter belegt, Absturz träfe die ganze App. |
| Tesseract auf JMX’ Laptop + WSL installiert | — | Windows: UB-Mannheim 5.4.0 (winget); Linux: tesseract-ocr 5.3.4 + -deu. |

## 2. Was gebaut wurde (`src/Mascoro.Infrastructure/Ocr/`)

| Datei | Aufgabe |
|---|---|
| `TesseractOcrEngine` | Ablauf: Pfad/Größe prüfen → Bild prüfen → Tesseract → Text bereinigen; PDF-Scans; als `IOcrEngine` im DI |
| `ImageInspector` | Format **am Inhalt** (nicht an der Endung) + Pixelmaße je Seite aus dem Dateikopf — PNG, JPEG, BMP, TIFF (mehrseitig, beide Byte-Reihenfolgen) |
| `TesseractRunner` | Eigener Prozess, Argumente einzeln (keine Shell), Text über stdout (keine Ausgabedatei), Zeitlimit je Seite, Abbruch beendet den Prozess samt Kindprozessen |
| `TesseractLocator` | Findet Tesseract: Einstellung → Suchpfad → übliche Orte (Windows, macOS/Homebrew, Linux) |
| `PdfScanImages` | Seitenbilder aus PDF-Scans (verlustfrei/CCITT → PNG, JPEG direkt) in einen privaten Arbeitsordner |
| `OcrOptions` | Sprache (Standard Deutsch), Zeitlimit 2 min/Seite, 100 MiB, 60 Mio. Pixel/Seite, 500 Seiten |

**Schutz vor präparierten Dateien** (threat-model D-02):
- *Bildbombe:* 100.000 × 100.000 Pixel in 33 Byte → abgelehnt, **bevor** Tesseract ~10 GB Speicher anfordert.
- *Getarnte Datei:* Text, der „scan.png“ heißt → abgelehnt.
- *TIFF-Schleife:* Seitenkette, die auf sich selbst zeigt → abgelehnt statt Endlosschleife.
- *PDF:* bewährte Vorprüfung aus Phase 4 (`PdfStructureGuard`), Seitenzahl, Pixelmaße laut PDF **und** laut echtem
  Bildinhalt, Kompressionsbomben in Bildern.
- *Hängender/abgebrochener Tesseract:* wird beendet (per Test nachgewiesen: Prozess existiert danach nicht mehr).
- *Einschleusen über Einstellungen:* Sprachcode nur Buchstaben (`deu`, `deu+eng`), Pfade nur absolut; relative
  Suchpfad-Einträge („.“) werden ignoriert, damit nie ein Programm aus einem Download-Ordner startet.
- *Klartext auf der Platte:* PDF-Seitenbilder nur im privaten Ordner (Linux/macOS: Rechte 700), danach **immer**
  gelöscht — auch bei Fehlern (Test).
- Fehlermeldungen ohne Pfade (Dateinamen können Namen enthalten).

## 3. Messung

Testbilder: künstliche Scans mit bekanntem Text (`tests/.../Ocr/Fixtures/`, erzeugt von `generate_fixtures.py`):
verschiedene Schriften (Arial, Times, Courier/Schreibmaschine, Verdana), 200–300 dpi, Schräglage, Rauschen,
Unschärfe, JPEG-Kompression, 1-Bit-Fax-TIFF (CCITT G4), PDF mit eingebetteten Bildern.

| Testbild | Windows (Tesseract 5.4) | Linux (Tesseract 5.3.4) |
|---|---|---|
| Prüfprotokoll, PNG 300 dpi | 99,7 % | 99,7 % |
| Kundenbrief, JPEG, schief + Rauschen | 99,7 % | 99,7 % |
| Störungsmeldung, Schreibmaschine 200 dpi, unscharf | 100 % | 100 % |
| Formular, BMP | 100 % | 100 % |
| Wartungsbericht, 2-seitiges Fax-TIFF | 99,7 % | 99,7 % |
| PDF-Scan (2 Seiten, PNG + JPEG) | 99,7 % | 99,7 % |

**Masterplan-Abnahme „mindestens 90 % OCR-Genauigkeit“: erfüllt** (jedes Bild einzeln geprüft).

**Ehrliche Einordnung:** Künstliche Scans sind sauberer als echte (keine Stempel, Handschrift, Knicke, Kaffeeflecken,
Tabellenlinien). Zusätzliche Belastungsprobe (einmalig, nicht dauerhaft im Test):

| Kundenbrief | Genauigkeit | IBAN exakt gelesen? |
|---|---|---|
| 300 dpi sauber | 99,7 % | **nein** („DES89 …“) |
| 150 dpi / 100 dpi | 99,3 % / 99,7 % | **nein** |
| 2° / 5° schief | 99,3 % / 97,6 % | ja |
| starkes Rauschen / unscharf | 98,3 % / 99,0 % | ja |
| JPEG-Qualität 20 | 99,3 % | **nein** |

## 4. Wichtigster Befund: ein Lesefehler wird zum Datenleck — behoben

Die Gesamtgenauigkeit ist hoch, aber **ein einziges falsch gelesenes Zeichen** in einer IBAN zerstört deren
Prüfsumme. Die Erkennung aus Phase 5 verlangte eine gültige Prüfsumme → die IBAN wäre im Klartext an die KI gegangen
(4 von 9 Belastungsproben).

Behoben (TDD): Hinter „IBAN“/„Bankverbindung“ wird der Wert immer geschützt (≥ 12 Ziffern, auch mit O/l statt 0/1),
ohne Stichwort gilt weiter die Prüfsumme (keine Fehlalarme). Alle Kataloge aus Phase 5 bleiben bei 0 Fehlalarmen.
Ein Zusammenspiel-Test liest den Kundenbrief-Scan und prüft, dass IBAN, Name und Kundennummer gefunden werden.

Das gleiche Muster betrifft grundsätzlich **alle** Prüfsummen-Werte (Steuer-ID, Rentenversicherungsnummer,
Marktlokation) — siehe R2.

## 5. Mutationsproben — alle 12 erkannt

Pixelgrenze abgeschaltet, Dateigröße ungeprüft, eingestellter Tesseract-Pfad wird stillschweigend ersetzt, relativer
Suchpfad erlaubt, kein Zeitlimit, Prozess bei Abbruch nicht beendet, Arbeitsordner bleibt liegen, keine
Textbereinigung, Sprachcode ungeprüft, Inhalt nicht geprüft (nur Endung), TIFF-Seitengrenze fehlt, verlesene IBAN
nicht geschützt. (Die Prozess-Beendigung fiel zuerst *keinem* Test auf → Test ergänzt.)

Bekannte Lücke der Probe: Die Schleifenerkennung im TIFF ist doppelt abgesichert (Seitengrenze) — ihr Fehlen fällt
darum nicht auf, ist aber auch nicht gefährlich.

## 6. Verbleibende Risiken

| # | Risiko | Bewertung | Gegenmaßnahme |
|---|---|---|---|
| R1 | **Echte Scans** (Stempel, Handschrift, Tabellen, schlechte Kopien) sind schwerer als die Testbilder | hoch für die Aussagekraft | **JMX:** 5–10 echte, geschwärzte Scans als Prüfkatalog; Handschrift erkennt Tesseract praktisch nicht |
| R2 | Lesefehler in anderen Prüfsummen-Werten (Steuer-ID, RV-Nummer, MaLo-ID) → wie bei der IBAN unerkannt | mittel | gleiche Stichwort-Regel nachziehen (Phase 8/12); Vorschau vor Versand (Phase 10) |
| R3 | **Tesseract muss installiert sein**; Version/Herkunft liegt beim System (threat-model: „Prüfsumme beim Build“ nicht erfüllt) | mittel | Installer (Phase 15) liefert Tesseract + Sprachdaten mit fester Prüfsumme; bis dahin klare Fehlermeldung |
| R4 | Windows-ARM64: UB-Mannheim-Build ist x64 und läuft in Emulation (langsamer) | niedrig | gemessen ausreichend; nativer Build bei Bedarf in Phase 15 |
| R5 | PDF-Scans mit **JBIG2 oder JPEG 2000** werden abgelehnt (manche Großkopierer speichern so) | mittel | klare Meldung; Unterstützung bei Bedarf (Tesseract kann JP2, PdfPig liefert die Rohdaten) |
| R6 | Speicherverbrauch von Tesseract selbst ist nicht begrenzt (nur Pixelmaße und Zeit) | niedrig | eigener Prozess; Betriebssystem-Grenzen im Installer |
| R7 | Bilder in Word/E-Mail-Anhängen werden nicht gelesen (nur eigenständige Bilder/PDFs) | mittel | Pipeline Phase 10 entscheidet, wann OCR läuft |
| R8 | Testbilder-Erzeuger braucht Windows-Schriften; die Bilder selbst liegen im Repo | — | bewusst |

## 7. Verbesserungsvorschläge

1. Echte geschwärzte Scans als dritten Prüfkatalog (R1) — größter Hebel für ehrliche Zahlen.
2. Stichwort-Regel für alle Prüfsummen-Werte (R2).
3. Phase 10: FileEngine meldet „PDF ohne Text“ → automatisch OCR anbieten; bei schlechter Bildqualität (wenig
   erkannte Zeichen) Warnung „bitte mit 300 dpi scannen“.
4. Phase 15: Tesseract + `deu.traineddata` mit Prüfsumme mitliefern.

## 8. Prüfnachweis

| Testprojekt | Tests | Windows | Linux (WSL) |
|---|---|---|---|
| Mascoro.Core.Tests | 52 | ✅ | ✅ |
| Mascoro.Security.Tests | 119 | ✅ | ✅ |
| Mascoro.Infrastructure.Tests (neu: 69 OCR + 6 IBAN) | 225 | ✅ | ✅ |
| Mascoro.Presentation.Tests | 13 | ✅ | ✅ |
| Mascoro.UI.Tests | 8 | ✅ | ✅ |
| Mascoro.Integration.Tests (neu: OCR im DI) | 8 | ✅ | ✅ |
| Mascoro.UI.SmokeTests | 1 | ✅ | ✅ |
| **Summe** | **426** | ✅ | ✅ |

Build: 0 Fehler, 0 Warnungen. `scripts/test-linux.sh` bricht jetzt mit Installationshinweis ab, wenn Tesseract fehlt.
