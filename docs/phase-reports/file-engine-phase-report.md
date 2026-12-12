# Abschlussbericht: FileEngine + MetaSanitizer (+ Plattform-Umstellung)

**Phase:** 4 laut `CLAUDE.md` (im Masterplan: Phase 2 „Datei-Engine“)
**Datum:** 2026-12-04
**Methode:** TDD (RED → GREEN), Mutationsproben, Tests unter **Windows (ARM64)** und **Linux (WSL Ubuntu 24.04, ARM64)**

---

## 1. Entscheidungen (von JMX bestätigt, 2026-12-04)

| Thema | Entscheidung | Grund |
|-------|--------------|-------|
| Zielplattformen | **Windows, macOS, Linux** — gilt ab jetzt für jede Phase | Auftrag: „auf allen OS-Systemen später funktionieren“ |
| Oberfläche | WinUI 3 → **Avalonia 12.2.1** (jetzt umgezogen, nur 2 Fenster betroffen) | WinUI läuft nur unter Windows; Avalonia ist ohne Bildschirm testbar |
| Vault-AES-GCM | libsodium → **.NET `AesGcm`** (Betriebssystem-Krypto) | libsodiums AES-GCM fehlt je nach Build/Gerät (siehe F1) |
| Ort der Umsetzung | `Mascoro.Infrastructure/Files` statt `Mascoro.Core` | Core bleibt frei von Fremdbibliotheken (Clean Architecture) |
| Formate | **alle 8**: TXT, CSV, DOCX, XLSX, PDF, RTF, EML, MSG | Schnittstelle + Architektur nennen sie |
| Linux-Prüfung | .NET-SDK in WSL, jede Phase zusätzlich unter Linux getestet | `scripts/test-linux.sh` |

Bibliotheken (alle verwaltet, plattformunabhängig, freie Lizenzen): DocumentFormat.OpenXml 3.5.1 (MIT), PdfPig 0.1.16
(Apache-2.0), **PDFsharp 6.2.4 (MIT — fest gepinnt, ab 6.5 AGPL!)**, MimeKit.Core 5.0.0 (MIT), OpenMcdf 3.4.0 (MPL-2.0,
unverändert genutzt). RTF und Outlook-.msg mit eigenen schlanken Lesern (RtfPipe ohne Lizenzangabe im Paket; MsgReader
zieht .NET-10/MAUI-Pakete nach).

## 2. Was gebaut wurde

| Baustein | Inhalt | Tests |
|----------|--------|-------|
| `FileEngine` | 8 Formate → `Document` (UUIDv7-ID, Rohtext), Grenzen (Dateigröße, entpackte Größe, Textlänge), Fail-Closed, keine Pfade/Dateinamen in Fehlermeldungen | `FileEngineTests`, `PlainTextExtractionTests`, `OfficeExtractionTests`, `PdfExtractionTests`, `RtfExtractionTests`, `EmailExtractionTests` |
| `MetaSanitizer` | bereinigte Kopie; Original unverändert, nie überschreiben, privater Arbeitsordner, Zwischenname → Zielname, nur Namen entfernter Metadaten zurück | `MetaSanitizerTests`, `OfficeSanitizeTests`, `OtherFormatsSanitizeTests` |
| `ZipGuard` / `PdfStructureGuard` | Vorprüfung gegen ZIP-/Kompressionsbomben und Stapelüberlauf-Angriffe | `*_deep_nesting_*`, `*_bomb`, `HostilePdfTests` |
| DI | `IFileEngine`, `IMetaSanitizer`, `FileEngineOptions` als Singletons in `AddMascoroInfrastructure()` | `DiContainerTests` |
| `DocumentProcessingException` | neue Fehlerart in der Mascoro-Hierarchie, bewusst ohne InnerException | `DocumentProcessingExceptionTests` |
| Avalonia-UI | Hauptfenster, Symbole (FluentIcons, mitgeliefert), Headless-Tests | `Mascoro.UI.Tests` (8), Rauchtest Windows + Linux |

**Datenschutz-Grundsatz der Extraktion:** Zur KI geht später nur der extrahierte Text. Daher wird alles gelesen, was
im Dokument steht — **auch Verstecktes** (versteckter Word-Text, versteckte Excel-Blätter), damit es anonymisiert wird.
Nicht gelesen werden gelöschter Text der Änderungsverfolgung, Kommentare, Feldbefehle und technische E-Mail-Kopfzeilen
(diese entfernt der MetaSanitizer aus der Datei). Excel-Datumszellen werden als Datum ausgegeben (sonst würde ein
Geburtsdatum als Zahl „32874“ später nicht erkannt).

**Was der MetaSanitizer entfernt:**

| Format | Entfernt |
|--------|----------|
| DOCX/XLSX | Autor, letzter Bearbeiter, Titel, Zeiten, Firma, Manager, Vorlage, eigene Eigenschaften, Vorschaubild, eigene XML-Daten, Kommentare + Autorenliste |
| DOCX | Änderungsverfolgung (angenommen: Einfügungen bleiben, **gelöschter Text verschwindet**), Revisions-IDs (rsid), Vorlagenpfad, Dokumentvariablen |
| XLSX | Thread-Kommentare + Personenliste, Benutzername der Freigabe, absoluter Speicherpfad, Änderungsprotokoll |
| PDF | Dokumentinfo, XMP, PieceInfo, Kommentar-Anmerkungen, eingebettete Dateien, JavaScript/Aktionen; Neuschreiben entfernt frühere Fassungen |
| RTF | `\info`, Erzeuger, Revisions-Autorentabelle, Kommentare, Dokumentvariablen, rsid, Revisionsmarken; `\deleted` → Ablehnung |
| EML | alle Kopfzeilen außer Von/An/Cc/Antwort-an/Betreff/MIME (u. a. Received, IP, Message-Id, Datum, Mailprogramm, **Bcc**), Zeitstempel an Anhängen |
| MSG | **nicht unterstützt** → klare Ablehnung mit Hinweis auf .eml (Fail-Closed) |
| TXT/CSV | nichts (Format hat keine eingebetteten Metadaten) |

## 3. Gefundene und behobene Lücken

| # | Befund | Schwere | Behebung | Nachweis |
|---|--------|---------|----------|----------|
| F1 | Vault unter Linux-ARM64 unbenutzbar: libsodiums AES-GCM fehlte im Linux-Build (obwohl die CPU AES kann) → 42 von 72 Vault-Tests rot | Hoch (Totalausfall auf ganzen Plattformen) | .NET `AesGcm` | 73/73 unter Windows + Linux, offizieller GCM-Prüfvektor, Mutationsprobe |
| F2 | Projektmappe nur x64 → `dotnet test Mascoro.sln` brach auf ARM64 (auch Apple-Macs) ab | Mittel | Any CPU | Gesamtsuite per Projektmappe auf ARM64 |
| F3 | Rauchtest hing unbegrenzt (Build-Helfer hielten Ausgabe offen; Linux: 15 min) | Mittel | ohne Build-Server/Node-Reuse + 5-min-Zeitgrenze | 11 s Windows und Linux |
| F4 | Linux-Testskript meldete trotz Fehlern Exitcode 0 | Mittel | ein `dotnet test`-Aufruf mit `set -e`/`pipefail` | Exit 1 bei Fehler beobachtet |
| F5 | **Eine präparierte Word/Excel-Datei (100 000 Ebenen) beendete den ganzen Prozess (Stapelüberlauf, nicht abfangbar)** | **Hoch** (Absturz durch eine Datei) | `ZipGuard`: XML-Tiefe ≤ 256 vor dem Laden, ohne Rekursion gemessen; DTD verboten | Test reproduzierte den Absturz → jetzt saubere Ablehnung |
| F6 | **Dasselbe mit PDFs** (PdfPig und PDFsharp), auch versteckt im komprimierten Seiteninhalt | **Hoch** | `PdfStructureGuard`: Tiefe ≤ 256 in Struktur + Text-Streams (entpackt), Entpack-Budget gegen Kompressionsbomben | 4 Tests inkl. „normal verschachtelt bleibt lesbar“ |
| F7 | Unbereinigte Arbeitskopie lag im **Zielordner** (OneDrive/Dropbox könnten sie hochladen; bei Absturz blieb sie liegen) | Hoch (Datenabfluss) | privater Arbeitsordner (Unix 700), in den Zielordner nur bereinigter Inhalt unter Zwischennamen | Dateisystem-Beobachtung im Test |
| F8 | RTF-Bereinigung verschmolz Steuerwort und Text (`\pard` + `Sichtbarer` → `\pardSichtbarer`) → **Textverlust** | Mittel | Trennzeichen beim Entfernen | Test |
| F9 | Excel: Tabulator nach letzter Zelle blockierte den Zeilenumbruch | Niedrig | Zeilenumbruch ersetzt offenen Tabulator | Test |
| F10 | Passwort-PDF: PDFsharp liefert bei Abbruch `null` statt Fehler → NullReferenceException | Niedrig | ausdrückliche Prüfung, klare Meldung | Test |

Weitere eingebaute Schutzmaßnahmen: ZIP-Bomben-Grenze (entpackte Größe, Anzahl Bestandteile), Grenze für jeden
XML-Teil (`MaxCharactersInPart`), Textlängengrenze schon während des Lesens, RTF-Leser ohne Rekursion (Tiefe ≤ 512),
Binärdaten in `.txt` werden abgelehnt, Fehlermeldungen ohne Pfad/Dateiname/Inhalt (Dateinamen enthalten oft Namen).

## 4. Verbleibende Risiken

| # | Risiko | Bewertung | Empfehlung |
|---|--------|-----------|------------|
| R1 | Stapelüberlauf über **Objektverweise** in PDFs (z. B. extrem tiefer Seitenbaum), über seltene Filter (LZW/ASCII85) oder in Binär-Streams ist nicht vorab prüfbar | Mittel — nur Absturz (Verfügbarkeit), kein Datenabfluss (Fail-Closed) | **Datei-Parser in einem eigenen Prozess** ausführen („Sandbox“); stürzt er ab, bricht nur der Vorgang ab. Spätestens mit der Pipeline (Phase 10) |
| R2 | **Bild-Metadaten (EXIF, z. B. GPS)** in eingebetteten Bildern (DOCX/XLSX/PDF) werden nicht entfernt | Mittel — threat-model nennt GPS ausdrücklich | Bild-Bereinigung ergänzen (zusammen mit OCR, Phase 7) |
| R3 | Nicht gelesen/bereinigt: Excel-Pivot-Caches, Diagramme, Kopf-/Fußzeilen von Blättern, externe Verknüpfungspfade; Word-Bausteine, eingebettete OLE-Objekte | Niedrig für den KI-Versand (es geht nur extrahierter Text raus); relevant für die Rekonstruktion | in Phase 10 (Rekonstruktion) behandeln |
| R4 | `.msg` lässt sich nicht bereinigen (bewusst abgelehnt); 8-Bit-Texte in `.msg` werden als Windows-1252 gelesen | Niedrig | Nutzer auf .eml-Export hinweisen (UI) |
| R5 | PDFsharp schreibt ein neutrales XMP mit **Zeitpunkt + Zeitzone der Bereinigung** | Niedrig | später ggf. eigenes Nachbearbeiten |
| R6 | Stürzt das Programm mitten in der Bereinigung ab, bleibt die private Arbeitskopie (nur für den Benutzer lesbar) im Temp-Ordner | Niedrig | beim App-Start alte `mascoro-*`-Arbeitsordner löschen |
| R7 | Größenprüfung vor dem Lesen: Datei könnte zwischen Prüfung und Lesen wachsen (nur lokaler Angreifer) | Niedrig | Lesen mit harter Obergrenze |
| R8 | Passwortgeschützte **Office**-Dateien werden abgelehnt, aber mit allgemeiner Meldung | Niedrig (Fail-Closed korrekt) | eigene, verständliche Meldung |
| R9 | PDFsharp darf nicht auf ≥ 6.5 aktualisiert werden (AGPL) | Mittel (Lizenz) | Versions-Pin `[6.2.4]`; bei automatischen Update-Werkzeugen (Dependabot) ausschließen |
| R10 | macOS lokal nicht testbar | Mittel | GitHub Actions (Windows/Linux/macOS) direkt nach dem Upload einrichten |
| R11 | RTF mit gelöschtem Text der Änderungsverfolgung wird abgelehnt | Niedrig (Bedienbarkeit) | Hinweis in der UI |
| R12 | PdfPig liest beschädigte PDFs tolerant → evtl. Teiltext | Niedrig (kein Abfluss über den Inhalt hinaus) | in Phase 10 Plausibilitätsprüfung |

## 5. Verbesserungsvorschläge

1. **Parser-Sandbox** (eigener Prozess) für alle Fremdformate — schließt R1 grundsätzlich (Phase 10).
2. **GitHub Actions** mit Windows-, Linux- und macOS-Läufen sofort nach dem Upload (R10).
3. Bild-Metadaten entfernen (R2), aufräumen alter Arbeitsordner beim Start (R6).
4. Bereich „Dokumente“ in der Oberfläche an FileEngine/MetaSanitizer anbinden, sobald die Pipeline (Phase 10) steht —
   vorher würde die UI Text anzeigen, der noch nicht anonymisiert ist.
5. `RiskScore.IsAcceptableForMode` klären (aus Phase 3 offen).

## 6. Prüfnachweis

| Testprojekt | Tests | Windows | Linux |
|-------------|------:|:-------:|:-----:|
| Mascoro.Core.Tests | 50 | ✅ | ✅ |
| Mascoro.Security.Tests | 73 | ✅ | ✅ |
| Mascoro.Infrastructure.Tests (neu) | 85 | ✅ | ✅ |
| Mascoro.Presentation.Tests | 13 | ✅ | ✅ |
| Mascoro.UI.Tests (neu, ohne Bildschirm) | 8 | ✅ | ✅ |
| Mascoro.Integration.Tests | 5 | ✅ | ✅ |
| Mascoro.UI.SmokeTests (echte App) | 1 | ✅ | ✅ (WSLg) |
| **Summe** | **235** | ✅ | ✅ |

Build: 0 Fehler, 0 Warnungen (`TreatWarningsAsErrors`).
Mutationsproben (absichtlicher Fehler muss auffallen): AAD beim Entschlüsseln ignoriert (21 Tests rot), RTF-Dokumentinfo
nicht übersprungen, RTF-gelöschter Text mitgelesen, Zeichengrenze abgeschaltet, PDF-Entpack-Budget abgeschaltet — alle erkannt.

```bash
dotnet test Mascoro.sln                                     # Windows (oder jedes System)
wsl -d Ubuntu-24.04 -- bash <pfad>/mascoro/scripts/test-linux.sh   # Linux
dotnet run --project src/Mascoro.UI                         # App starten
```

---

## Nachtrag (2026-12-04, während Phase 5)

- **Umstieg auf .NET 10 (LTS)** — alle Projekte `net10.0`, Microsoft-Pakete 10.0.15, SDK über `global.json` festgelegt.
- **Sicherheitsfund:** PDFsharp 6.2.4 zieht `System.Security.Cryptography.Pkcs 8.0.1` mit bekannten Schwachstellen nach
  (vom NuGet-Audit unter .NET 10 gemeldet). Behoben durch direkte Referenz auf `System.Security.Cryptography.Pkcs 10.0.15`
  in `Mascoro.Infrastructure.csproj`. PDFsharp selbst bleibt fest auf 6.2.4 (Lizenz).
- Alle 235 Tests dieser Phase laufen auch unter .NET 10 auf Windows und Linux.
