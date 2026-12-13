# Phase 18 — Abgeschotteter Datei-Leser (Version 1.3.0)

Auftrag (JMX, 2026-12-13): offener Punkt „Datei-Leser in eigenem Prozess“ (Phase 4 R1, Phase 14 O2, Phase 15 P5/P11).
Spec `docs/superpowers/specs/2026-12-13-mascoro-file-sandbox-design.md`, Plan `docs/superpowers/plans/2026-12-13-mascoro-18-datei-leser.md`.

## 1. Was gebaut wurde

- **Leser arbeiten auf Bytes** (`ITextExtractor.Extract(byte[] …)`, `FileEngine.ExtractText`, `PdfScanImages.Read`) — kein Leser
  braucht mehr einen Pfad.
- **Nachrichtenformat** `ReaderProtocol` (Kennung „MSCR“, Version 1, Längenangaben): Auftrag = Aufgabe (Text / Seitenbilder),
  Endung, Grenzen, Inhalt. Die Antwort wird wie fremde Eingabe gelesen: jede Länge vor dem Anlegen von Speicher geprüft,
  strenges UTF-8, abgeschnitten/Unsinn → Fehler.
- **`FileReaderHost`** beantwortet genau einen Auftrag; Fehler mit Alltagsmeldung werden weitergegeben, alle anderen werden zur
  festen Meldung „Die Datei konnte nicht gelesen werden.“ (ihr Text könnte Pfad oder Inhalt enthalten).
- **`IsolatedReader`** startet je Auftrag einen Prozess: Zeitlimit 2 min, `DOTNET_GCHeapHardLimit` 1 GiB, Antwort ≤ 512 MiB,
  Fehlerausgabe wird geleert und verworfen, Abbruch/Zeitlimit beendet den Prozessbaum. Meldungen des Lesers werden nur
  übernommen, wenn sie ≤ 300 Zeichen und ohne Steuerzeichen sind.
- **`IsolatedFileEngine`** ersetzt `FileEngine` im DI (Pfad, Endung, Existenz, Größe werden im Hauptprozess geprüft; leere oder
  zu lange Antworten abgelehnt). **`TesseractOcrEngine`** holt PDF-Seitenbilder nur noch über den Leser; Bild-Endungen aus dem
  Leser werden nur als `.png`/`.jpg` angenommen.
- **`Program.Main`**: Mascoro mit `--mascoro-file-reader` antwortet als Leser, bevor die Oberfläche startet — kein zusätzliches
  Programm in den Installern.
- **Testprogramm** `tests/Mascoro.FileReader.TestHost` mit Testformaten (Absturz, echter Stapelüberlauf, Hängen, Speicherhunger,
  viel Fehlerausgabe, Unsinn, Speichergrenze abfragen, lange/mehrzeilige Meldungen); wird nie ausgeliefert.

## 2. Entscheidungen (von Claude, im Rahmen der Spec)

| Entscheidung | Begründung |
|---|---|
| Weg 1: Mascoro startet sich selbst (JMX bestätigt) | keine zweite Programmdatei in 8 Installern und im Mac-Paket |
| Meldungen: Längen-/Zeichenprüfung statt fester Liste | die 31 bestehenden Meldungen enthalten Grenzwerte und Formatnamen |
| Kein eigener Protokoll-Eintrag bei abgebrochenem Lesen | endet wie jede unlesbare Datei — kein Dokument verarbeitet |
| `CoreMessagesTests` erkennt Konstanten mit `<summary>Meldung…` | sonst blieben die Leser-Meldungen ohne englische Fassung |
| Speicherhunger-Test prüft die Grenze über den Leser selbst (`.limit`) | ein Speicherfresser ohne Grenze wäre auf dem Entwicklungsrechner gefährlich |
| Leser-Test gegen die gebaute App in Kategorie `Reader` | braucht keinen Bildschirm → läuft in jedem Release-Lauf auf Windows, macOS und Linux |

## 3. Gemessen

- Mehrkosten je Datei für den Start des Lesers: **≈ 51 ms** (Windows ARM64, gebaute App; geschätzt waren 0,2–0,5 s).
- Großer Text (≈ 20 MB) kommt unverändert an; zwei Dateien gleichzeitig funktionieren.

## 4. Abschluss-Prüfung

- Tests: siehe §5 (Windows + Linux, inkl. Rauchtest und Leser-Test gegen die gebaute App).
- Gegenproben (je eine Schutzmaßnahme absichtlich entfernt, Test muss rot werden): siehe §5.
- `PublishReadinessTests` fand einen persönlich wirkenden Beispielpfad in einem Test — ersetzt.

## 5. Ergebnisse

(wird beim Abschluss eingetragen)

## 6. Risiken und offene Punkte

| Nr. | Punkt | Bewertung | Umgang |
|---|---|---|---|
| P5 | Datei-Leser ohne eigenen Prozess | **erledigt** | Phase 18 |
| P11 | Linux mit Intel AMX: Absturz beim Lesen einer kaputten PDF nach KI-Analyse | **erledigt** (Leser ist ein frischer Prozess ohne KI) | Phase 18 |
| P18 | Keine Betriebssystem-Sperren im Leser (Netz, Dateizugriff) — Schadcode in einer Fremdbibliothek hätte dort die Rechte des Benutzers | mittel | Leser bekommt keinen Pfad; Mascoro bindet keine Netzwerkbausteine ein; AppContainer/seccomp/sandbox-exec als möglicher Ausbau |
| P19 | Bilder (PNG, JPEG, TIFF, BMP) prüft Mascoro weiterhin selbst vor der Texterkennung (`ImageInspector`, eigener kleiner Code) | gering | Tesseract läuft schon als eigener Prozess |
| P20 | `MetaSanitizer` liest weiter im Hauptprogramm | gering | wird von der App nicht benutzt |
