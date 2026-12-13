# Abgeschotteter Datei-Leser (Phase 18, Version 1.3.0) — Kurzentwurf

Freigegeben von JMX am 2026-12-13 („Ja“ auf den Vorschlag im Gespräch).

## Warum

Mascoro liest fremde Dateien (Word, Excel, PDF, RTF, E-Mail) mit fremden Bibliotheken im Hauptprogramm. Eine präparierte
oder kaputte Datei kann dort einen Stapelüberlauf oder harten Absturz auslösen — dann endet ganz Mascoro
(offene Punkte: Phase 4 R1, Phase 14 O2, Phase 15 P5). Auf Linux-Rechnern mit Intel AMX führt ein Nullzugriff im
PDF-Leser nach einer KI-Analyse sogar zum Prozessabsturz (Phase 15 P11).

**Erfolg:** Eine bösartige Datei kann nur noch einen kurzlebigen Hilfsprozess beenden. Mascoro läuft weiter und meldet
„Datei nicht lesbar“ — Fail-Closed, nie Teiltext.

## Ziele

- Text aus allen Formaten (`IFileEngine.ExtractTextAsync`) wird in einem eigenen Prozess gelesen.
- Die Seitenbilder gescannter PDFs (`PdfScanImages`, vor der Texterkennung) werden ebenfalls dort ausgelesen.
- Der Leser bekommt **den Dateiinhalt, nicht den Pfad**; er schreibt nichts auf die Platte.
- Grenzen: Zeitlimit (Standard 2 Minuten), Speichergrenze des verwalteten Speichers (Standard 1 GiB),
  Ausgabegrenze (Text wie bisher `MaxExtractedCharacters`, Bilder wie bisher `MaxPixelsPerPage`/`MaxPages`).
- Absturz, Zeitüberschreitung, Speicherende oder unverständliche Antwort → `DocumentProcessingException`
  mit Alltagstext, ohne Pfad/Inhalt. Für den Nutzer sieht alles aus wie bisher.
- Läuft auf Windows, macOS, Linux (x64 + ARM64); Tests auf allen drei Systemen.

## Nicht-Ziele

- Betriebssystem-Sperren (kein Netz, kein Dateizugriff per AppContainer/seccomp/sandbox-exec) — eigener späterer Schritt.
  Der Leser bekommt ohnehin keinen Pfad, und Mascoro bindet keine Netzwerkbausteine ein (`OfflineGuaranteeTests`).
- `MetaSanitizer` (wird von der App nicht genutzt), Tesseract (läuft schon als eigenes Programm).
- Keine neue Bedienung, keine neuen Einstellungen in der Oberfläche.

## Anti-Ziele (wäre ein Fehlschlag, auch wenn es „läuft“)

- Der Leser fällt still auf das Lesen im Hauptprogramm zurück, wenn der Hilfsprozess nicht startet.
- Pfad, Dateiname oder Dateiinhalt landen in Fehlermeldung, Protokoll oder Befehlszeile.
- Ein zusätzlicher Programmteil muss in den Installern mitgeliefert werden.

## Wege (im Gespräch abgewogen)

1. **Mascoro startet sich selbst als Leser** (verstecktes Startargument, kein Fenster). — **gewählt**: keine zusätzliche Datei
   in den 8 Installern und im Mac-Paket; Kosten ≈ 0,2–0,5 s Start je Datei.
2. Eigenes kleines Leseprogramm neben Mascoro — sauber getrennt, aber jede Installer-Variante müsste eine zweite
   Programmdatei mitliefern; mehr Aufwand und Fehlerquellen.
3. Nur weitere Schutzprüfungen im Hauptprogramm — keine echte Abschottung, behebt P11 nicht.

## Festgelegt

- Weg 1. Der Einstieg (`Program.Main`) erkennt das Leser-Argument **vor** dem Start der Oberfläche.
- Übergabe über Standard-Ein-/Ausgabe (Länge + Daten), Auftrag: Formatkennung + Dateiinhalt; Antwort: Text bzw. Bilder
  oder Alltagstext-Meldung. (Bauplan: Die bisherigen 31 Meldungen enthalten Grenzwerte/Formatnamen, eine feste Liste passt nicht —
  das Hauptprogramm übernimmt eine Meldung nur bis 300 Zeichen ohne Steuerzeichen, sonst eine eigene feste Meldung.)
- Fehlerfall immer Fail-Closed; kein Rückfall auf das Lesen im Hauptprogramm.

## Dem Bauplan überlassen

- Genaues Nachrichtenformat, Name des Startarguments, wie der Hilfsprozess in Tests gestartet wird
  (Testprojekte haben kein Mascoro-Programm daneben).
- Wie die Speichergrenze gesetzt wird (z. B. `DOTNET_GCHeapHardLimit` für den Kindprozess).
- Wo die Lesebausteine für das Kind liegen (Infrastructure bleibt Ort der Leser; der Prozessstart davor).
- Messung der Mehrkosten pro Datei. Entschieden im Bauplan: kein eigener Protokoll-Eintrag — ein abgebrochenes Lesen
  endet wie jede unlesbare Datei (kein Dokument verarbeitet).
