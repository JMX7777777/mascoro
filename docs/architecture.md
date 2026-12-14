# Mascoro — Gesamtarchitektur

> Mascoro hieß bis Phase 14 anders (Arbeitsname „AI Privacy Gateway Ultra Enterprise“) und war nur für Gas- und Wasserversorger gedacht; seit Phase 15 für alle Branchen.

**Version:** 1.0  
**Datum:** 2026-12-04  
**Status:** Phase 0 — Architekturentwurf

---

## 1. Ziel und Kontext

Mascoro ist eine plattformübergreifende Desktop-Applikation (Avalonia / .NET 10; Windows, macOS, Linux — bis Phase 3 WinUI 3) für KRITIS-Betreiber im Gas- und Wasserfach. Sie ermöglicht die datenschutzkonforme Nutzung externer KI-Systeme (z. B. ChatGPT, Claude, Gemini), ohne dass DSGVO-relevante Personendaten oder DVGW-Betriebsdaten das lokale Netzwerk verlassen.

**Kern-Versprechen:**
- Sensible Daten verlassen den Rechner niemals im Klartext.
- Alle Transformationen sind reversibel und auditierbar.
- Das System arbeitet vollständig offline (Offline First).

---

## 2. Architekturprinzipien

| Prinzip | Umsetzung |
|---|---|
| **Zero Trust** | Jede Komponente authentifiziert jede andere. Kein implizites Vertrauen zwischen Modulen. |
| **Privacy by Design** | Tokenisierung vor jeder Ausgabe. Kein Klartextdurchfluss ohne explizite Autorisierung. |
| **Security by Design** | AES-256-GCM für Vault, Argon2id für Key Derivation, signierte Tokens. |
| **Offline First** | Alle Kern-Engines laufen lokal. Mascoro selbst hat **keine** Netzwerkfunktion — der Mensch kopiert den bereinigten Text in die KI. Seit Phase 14 per Test erzwungen (`OfflineGuaranteeTests`). |
| **Enterprise Ready** | RBAC, Audit Logs, Compliance Reports, Richtlinienverwaltung. |

---

## 3. Systemübersicht

```
┌─────────────────────────────────────────────────────────────────────┐
│                        Mascoro Desktop App (Avalonia)                  │
│                                                                     │
│  ┌────────────┐  ┌───────────────┐  ┌──────────────────────────┐   │
│  │  Standard  │  │   Erweitert   │  │  Kritische Infrastruktur  │   │
│  │    Modus   │  │     Modus     │  │         Modus             │   │
│  └────────────┘  └───────────────┘  └──────────────────────────┘   │
│                         │                                           │
│                    Mascoro.UI Layer                                    │
└─────────────────────────┼───────────────────────────────────────────┘
                          │
┌─────────────────────────▼───────────────────────────────────────────┐
│                     Mascoro.Application Layer                          │
│                                                                     │
│   DocumentProcessor   PrivacyOrchestrator   RecoveryOrchestrator   │
└──────┬──────────────────────────────────────────────────────────────┘
       │
┌──────▼──────────────────────────────────────────────────────────────┐
│                      Mascoro.Core (Engines)                            │
│                                                                     │
│  ┌─────────────┐  ┌──────────────┐  ┌────────────────────────┐    │
│  │ File Engine │  │ Meta Sanitize│  │    DSGVO Engine        │    │
│  │ DOCX/PDF/   │  │ Author/Firma/│  │ NER: Name/Addr/IBAN/   │    │
│  │ XLSX/CSV    │  │ Comments/Ver │  │ Email/Phone/KdNr        │    │
│  └─────────────┘  └──────────────┘  └────────────────────────┘    │
│                                                                     │
│  ┌─────────────┐  ┌──────────────┐  ┌────────────────────────┐    │
│  │ DVGW Engine │  │ Token Engine │  │  Semantic Privacy Eng. │    │
│  │ G/W/GW-Regl │  │ [Person 1 ·  │  │  ONNX/Phi: Kontext-    │    │
│  │ Betriebsdr. │  │       K7Q2]  │  │  analyse, Reident.     │    │
│  │ Stationsdtn │  │              │  │  Inference Detection    │    │
│  └─────────────┘  └──────────────┘  └────────────────────────┘    │
│                                                                     │
│  ┌─────────────┐  ┌──────────────┐  ┌────────────────────────┐    │
│  │  OCR Engine │  │Attack Simulat│  │  Recovery Engine       │    │
│  │  Tesseract  │  │ Red-Team vs. │  │  Embedding Similarity  │    │
│  │  (Prozess)  │  │ eigene Anon. │  │  >95% Wiederherst.     │    │
│  └─────────────┘  └──────────────┘  └────────────────────────┘    │
└─────────────────────────────────────────────────────────────────────┘
       │
┌──────▼──────────────────────────────────────────────────────────────┐
│                   Mascoro.Infrastructure Layer                         │
│                                                                     │
│   ┌──────────────────────────┐   ┌─────────────────────────────┐   │
│   │       Vault System       │   │       Audit & Logging       │   │
│   │  SQLite + AES-256-GCM   │   │   Strukturierte Audit Logs  │   │
│   │  Argon2id Key Derivation │   │   Compliance Reports        │   │
│   │  Token-Mapping / Backup  │   │                             │   │
│   └──────────────────────────┘   └─────────────────────────────┘   │
└─────────────────────────────────────────────────────────────────────┘
       │
┌──────▼──────────────────────────────────────────────────────────────┐
│                     Mascoro.Security Layer                             │
│                                                                     │
│   KeyManagement   ZeroTrustValidator   PolicyEnforcement   RBAC    │
└─────────────────────────────────────────────────────────────────────┘
```

---

## 4. Modulübersicht

### 4.1 Mascoro.Core

| Modul | Verantwortung |
|---|---|
| `FileEngine` | Import/Export DOCX, PDF, XLSX, CSV, TXT, RTF. Strukturerhaltung. **Seit Phase 18 abgeschottet** (`Files/Isolation/`): Die App liest über `IsolatedFileEngine`; Mascoro startet sich dafür selbst mit `--mascoro-file-reader` (ohne Oberfläche), übergibt nur den Inhalt über Standard-Ein-/Ausgabe (Format „MSCR“), Zeitlimit 2 min, Speichergrenze 1 GiB (`DOTNET_GCHeapHardLimit`), Antwort ≤ 512 MiB. Absturz/Hänger/Unsinn → „Datei nicht lesbar“, kein Rückfall aufs Hauptprogramm. Seitenbilder gescannter PDFs kommen ebenfalls aus dem Leser. |
| `MetaSanitizer` | Entfernt Autor, Firma, Kommentare, Versionshistorie, Tracking. |
| `DsgvoEngine` | Regelbasierte Erkennung: Namen, Adressen, E-Mail, Telefon, IBAN, Kundennummern u. a. Testsuite ≥ 95 % (erreicht 99 %), unabhängiger Prüfkatalog 2: 70,5 % (mit KI aus Phase 8: 75 %). |
| `DvgwEngine` | Fachregelwerk Gas/Wasser: G/W/GW-Regelwerke, Betriebsdruck, Prüfdruck, Leckrate, Stationsdaten, Netzdaten. |
| `TokenEngine` | Erzeugt lesbare Platzhalter `[Person 1 · K7Q2]` (seit Phase 15b; Code pro Tresor eindeutig, dokumentgebunden); gleicher Wert im selben Dokument = gleicher Platzhalter. Zurückwandeln nur als Operator. (Phase 6, `src/Mascoro.Security/Tokens/`) |
| `Generalization` (Phase 19) | `Mascoro.Application/Generalization/`: Ort (nur vom Modell erkannte Orte, Benennung über eingebettete GeoNames-Liste: Größenklasse + Bundesland, mindestens 5 Orte je Bezeichnung, Stadtstaaten nie), tagesgenaue Daten (Monat + Jahr; höchste Stufe nur Jahr), Berufe (eigene Liste, 12 Gruppen) → Entitäten mit `Label`. Pipeline nach Nachschwärzen: Streng/Höchste Stufe automatisch, Normal = Vorschlag (`AnonymizationReleased.Generalizable`, `AnonymizationRequest.Generalize`). |
| `Generalization` (Phase 20) | Organisationen: Modell-Risiko „Organisation“ + `OrganisationFinder` („Art-Wort + Ort“) → `Organisations.Describe` (17 Arten per Schlüsselwort, Land über `PlaceNames.StateOf`; seltene Arten nur mit Beleg ≥ 5 in `OrganisationCounts`; Stadtstaaten nie). Vorrang vor Orten. Typ `EntityType.Organisation`. |
| `Generalization` (Phase 21) | Haustiere: `Pets` (Besitzwort oder Nennwort + Tierwort + Name; nur der Name, Typ `EntityType.Pet`, vor Orten). Hobbys: `Hobbies` (eigene Liste seltener Hobbys, 9 Gruppen; häufige ≥ 1 % der Bevölkerung mit Beleg ausgeschlossen; Typ `EntityType.Hobby`, zuletzt). |
| `OcrEngine` | Tesseract als eigener Prozess für Scans (PDF/PNG/JPG/TIFF/BMP), alle Systeme. Prüft Bildmaße vor dem Start (Bildbomben). Gemessen 99,7–100 % auf künstlichen Scans (Phase 7). |
| `SemanticPrivacyEngine` | Lokales Erkennungsmodell (mehrsprachiges BERT, ONNX int8, ≈ 180 MB, CPU, Prüfsumme) findet Namen ohne Hinweiswort; Nachfilter gegen Fehlgriffe. Risikoanalyse `AssessRisksAsync`: Rolle mit Ortsbezug, Gesundheitsangaben (Art. 9), Organisationen, Orte im Klartext. Phi-3 verworfen (Entscheidung JMX 2026-12-04). (Phase 8, `src/Mascoro.Infrastructure/Semantic/`) |
| `AttackSimulator` | Red-Team: greift eigene Anonymisierung an — Reidentifikation, Kontext, Standort, Betreiberableitung. Umgesetzt Phase 9 (`Mascoro.Security/Attacks/`): 27 Muster, Ergebnis = **Restrisiko** 0–1 (siehe `docs/phase-reports/attack-simulator-phase-report.md`). |
| `RecoveryEngine` | **Seit Phase 13 zwei Teile:** `IRecoveryEngine` = Vault-Sicherung (nur Admin, Air-Gap-Datei `*.mascoro-backup`) + Wiederherstellung mit vier Augen (Admin + Operator der Sicherung, vorher volle Prüfung) — `Mascoro.Security/Recovery/VaultRecoveryEngine.cs`. Platzhalter-Reparatur = `ITokenEngine.RepairPlaceholdersAsync`: veränderte Platzhalter (Groß/klein, Leerzeichen, Markdown, breite Zeichen, gekürzte Signatur ≥ 16 Zeichen) werden nur bei eindeutigem Treffer im Vault ersetzt; **fehlende werden nie geraten** (kein Embedding-Raten, Fail-Closed). Gemessen 93,8 % (100 % wo die Information erhalten ist). |

### 4.2 Mascoro.Application

| Service | Verantwortung |
|---|---|
| `DocumentProcessor` | Orchestriert File→Meta→DSGVO→DVGW→Token Pipeline |
| `PrivacyOrchestrator` | Steuert Anonymisierungstiefe nach Modus (Standard/Erweitert/KRITIS) |
| `RecoveryOrchestrator` | Steuert De-Tokenisierung und Recovery |
| `AuditService` | Schreibt unveränderliche Audit-Einträge |
| `PolicyService` | Liest/enforced Unternehmensrichtlinien — **Stand Phase 14 nicht gebaut** (Lücke O3, Phase-14-Bericht) |
| `Learning/LearnedTermMatcher` | Phase 15d: gelernte Begriffe im Text finden (ganzes Wort, Groß/klein egal, Endungen s/es/'), linear, ohne Regex |
| `Learning/LearnedTermsUseCase` | Phase 15d: Liste/Löschen (nur Operator), Vergessen nach 365 Tagen ohne Treffer (bei jeder Anmeldung) |
| `Packages/BuiltInPackages`, `PackageValidator` | Phase 15e: mitgelieferte Pakete (Gas & Wasser = Code-Erkenner, Kanzlei, Praxis); Paketdatei (JSON) lesen und prüfen |
| `Packages/PackageMatcher` | Phase 15e: Wortlisten (über `LearnedTermMatcher`) und Muster (NonBacktracking + Zeitlimit, Hinweiswörter, „nie schützen“) mit eigener Bezeichnung |
| `Packages/DetectionSettingsUseCase` | Phase 15e: Pakete an/aus + einspielen (Admin), eigene Begriffe (Admin + Operator), Audit ohne Werte |

### 4.3 Mascoro.Infrastructure

| Komponente | Technologie |
|---|---|
| `Vault` | SQLite (Microsoft.Data.Sqlite) + AES-256-GCM (.NET `AesGcm`) + Argon2id (libsodium) |
| `KeyManager` | Schlüsselerzeugung, Rotation, Backup, Recovery |
| `AuditRepository` | Append-only Audit Log, tamper-evident |
| `ConfigRepository` | Verschlüsselte Konfigurationsspeicherung |

### 4.4 Mascoro.Security

| Komponente | Verantwortung |
|---|---|
| `ZeroTrustValidator` | Validiert jede Inter-Modul-Kommunikation |
| `RbacManager` | Rollenverwaltung (Admin, Operator, Viewer) |
| `PolicyEnforcer` | Erzwingt Datenschutzrichtlinien |
| `IntegrityChecker` | Prüft Token-Signaturen und Vault-Integrität |

### 4.5 Mascoro.UI (Avalonia, seit Phase 4)

Stand Phase 15g. Die Oberfläche spricht Alltagssprache: „Operator“ heißt „Bearbeiter“, Platzhalter heißen „Markierungen“,
Restrisiko heißt „Chance, die Person zu erraten“.

| Ansicht | Beschreibung |
|---|---|
| `MainWindow` + `ShellView` | Seitenleiste mit Logo und Navigation je Rolle; Seitenwechsel blendet über (`TransitioningContentControl` „PageHost“, CrossFade 200 ms) |
| `OnboardingView` + `SetUpView` | Ersteinrichtung in 4 Schritten: Willkommen → Aussehen → Branche (`IndustryView`, 15e) → Konten |
| `SignInView`, `RestoreView` | Anmelden; Sicherung einspielen (Vier-Augen) |
| `ProtectView` | „Schützen“ in 3 Schritten: Datei/Hineinziehen/Text einfügen → Prüfen (Markierungen, grüne oder gelbe Karte, „auch schützen“) → Teilen |
| `RetrieveView` | „Zurückholen“: links KI-Antwort mit Markierungen, rechts Text mit echten Angaben; Fehler je Art in Alltagssprache |
| `HistoryView` | Verlauf der geschützten Texte |
| `SettingsView` | Reiter Aussehen (`AppearanceView`, 4 Stile), Mein Konto (`AccountView`), Mein Protokoll (`AuditView`, nur Bearbeiter), Gelernte Begriffe (`LearnedTermsView`, nur Bearbeiter, 15d), Branchenpakete (`PackagesView`, 15e), Eigene Begriffe (`OwnTermsView`, 15e), Über Mascoro (`AboutView`, alle Rollen, 15g: Version aus `Directory.Build.props`, Lizenz und mitgelieferte Bausteine aus `LICENSE`/`THIRD-PARTY-NOTICES.md` als eingebettete Ressourcen) |
| `AccountView` | Konten (Admin) bzw. eigenes Passwort |
| `AuditView` | Protokoll, CSV-Export, KRITIS-Bericht mit Prüfanker (Admin alles, Bearbeiter nur eigene Einträge) |
| `RecoveryView` | Sicherung, Notfallschlüssel, Aufbewahrungsfrist (Admin) |
| `Controls/MarkedTextBlock` | Text mit farbigen Markierungen; Tooltip zeigt das Original (bzw. rechts die Markierung) |
| `Controls/LogoMark` | Logo (Augenmaske, seit 1.2.1); `Theming/AppIcons` erzeugt .ico/.png |

**Gestaltung (Phase 15c):**
- `Mascoro.Presentation/Theming/Palette.cs` — Farbpaletten Hell, Dunkel, Warm (+ Automatisch = folgt dem System); jede Textfarbe erfüllt WCAG AA (≥ 4,5 : 1, Test).
- `Mascoro.UI/Theming/ThemeService.cs` schreibt die Palette als Ressourcen `Mascoro{Name}Brush`, `MascoroCardRadius`, `MascoroButtonRadius`; Ansichten nutzen nur diese (Test: keine festen Farben).
- Stil wird in `settings.json` gespeichert (`JsonAppSettingsStore`, App-Datenordner; kaputte Datei → Standard).
- **Alle Bildschirmtexte** stehen in `Mascoro.Presentation/Resources/UiText.resx` (stark typisiert, `UiText.*`). Tests: keine festen Texte in AXAML,
  keine Fachwörter (Restrisiko, §, BSIG, schwärz, Token, Vault, Platzhalter, anonymisier, Operator; KRITIS/Tresor nur in `Admin_`-Texten),
  jede Seite hat einen blau abgesetzten Hilfetext (`HelpText`). Meldungen aus dem Kern übersetzt `UserMessages.Everyday` (Log bleibt technisch).

**Handbuch-Bilder (Phase 15g):** `MainWindowTests.Every_page_renders_in_every_style` rendert 17 Bildschirme × 3 Stile ohne Bildschirm;
mit `MASCORO_WRITE_SCREENSHOTS=1` landen sie in `docs/handbuch/bilder/`. `scripts/make-media.py` macht daraus das Vorführ-GIF,
das Vorschaubild, die Bilder der Webseite (`docs/site/`) und `llms-full.txt`. `DocumentationTests` prüfen Verweise, Beispiel-Paket,
Versionsangaben und dass die Webseite nichts von fremden Servern lädt.

---

## 5. Datenflussdiagramm

### 5.1 Anonymisierungsfluss (Dokument → KI)

```
[Originaldokument]
       │
       ▼
[1. FileEngine: Extraktion]
   → Strukturierter Text + Metadaten
       │
       ▼
[2. MetaSanitizer]
   → Text ohne Metadaten (Autor, Firma etc. entfernt)
       │
       ▼
[3. OcrEngine] (nur bei Scans)
   → Maschinenlesbarer Text
       │
       ▼
[4. DsgvoEngine: NER]
   → Erkannte PII-Entitäten mit Positionen
       │
       ▼
[5. DvgwEngine: Fachentitäten]
   → Erkannte DVGW-Betriebsdaten mit Positionen
       │
       ▼
[6. SemanticPrivacyEngine]
   → Kontextrisiken, implizite Identifikatoren
       │
       ▼
[7. AttackSimulator]  (Phase 10: läuft nach 8./9. auf genau dem Ausgabetext; bei Sperre werden die Zuordnungen gelöscht)
   → Restrisiko (Red-Team Validierung); Freigabe nur bis 10 % / 5 % / 1 % (Standard / Erweitert / KRITIS)
       │
       ▼
[8. TokenEngine]
   → [Bezeichnung Nummer · Code] pro Entität (seit Phase 15b)
       │
       ▼
[9. Vault: Speicherung]
   → Token↔Originalwert verschlüsselt gespeichert
       │
       ▼
[10. FileEngine: Rekonstruktion]
    → Tokenisiertes Dokument (bereinigt)
       │
       ▼
[→ Externe KI-System]
```

### 5.2 De-Tokenisierungsfluss (KI-Antwort → Original)

```
[KI-Antwort mit Tokens]
       │
       ▼
[1. Token-Erkennung]
   → Format A: [Bezeichnung Nummer · Code]  (PlaceholderFormat.Canonical; veränderte Formen: PlaceholderScanner)
       │
       ├─── Token gefunden → Vault Lookup → Originalwert
       │
       ├─── Token verändert → Reparatur (Phase 13/15b): bekannte Bezeichnung + Nummer + Code exakt im Tresor → gespeicherter Platzhalter
       │
       └─── Token fehlt ganz → wird NICHT geraten (Fail-Closed), der Mensch sieht die Lücke
       │
       ▼
[2. Integritätsprüfung]
   → HASH-Verifikation
       │
       ▼
[3. Rekonstruiertes Dokument]
       │
       ▼
[→ Benutzer]
```

---

## 6. Technologieentscheidungen

| Bereich | Entscheidung | Begründung |
|---|---|---|
| **UI-Framework** | Avalonia 12 (.NET 10) | Windows, macOS, Linux; ohne Bildschirm testbar; kein Electron (Entscheidung JMX 2026-12-04, ersetzt WinUI 3) |
| **PII-Erkennung** | Eigene Regeln (Kontext, Prüfsummen, libphonenumber) für DSGVO + DVGW; dazu lokales Erkennungsmodell (Phase 8) | Offline, deutsch, prüfbar. TasmanianDevil verworfen (2026-12-04: kaum gepflegt, englisch, ohne DVGW) — siehe `docs/phase-reports/detection-phase-report.md` |
| **OCR** | Tesseract 5 als eigener Prozess | Offline, alle Systeme, Absturz trifft nicht die App. Windows-OCR verworfen (nur Windows; Entscheidung JMX 2026-12-04) |
| **Vault-Verschlüsselung** | AES-256-GCM via .NET `AesGcm` (Betriebssystem-Krypto) | Authentifizierte Verschlüsselung, NIST/BSI-empfohlen, auf allen Systemen verfügbar |
| **Key Derivation** | Argon2id | OWASP-empfohlen, speicherhart, seitenkanal-resistent |
| **Datenbank** | SQLite via SQLitePCL.raw | Lokal, embedded, keine Netzwerkexponierung |
| **Lokales KI-Modell** | ONNX Runtime 1.21 + `bert-base-multilingual-cased-ner-hrl` (int8, AFL-3.0) | ≈ 180 MB, CPU, offline, 20 Seiten in ≈ 6 s; exakte Positionen, erfindet nichts. Phi-3-mini verworfen: Sekunden–Minuten je Seite ohne Grafikkarte, kann Fundstellen erfinden (Entscheidung JMX 2026-12-04) |
| **Token-Format** | Lesbar `[Person 1 · K7Q2]`: Bezeichnung + Nummer + 4-Zeichen-Code (Crockford-Base32) | Verständlich für Mensch und KI, übersteht Umformulieren besser; Bindung über den Tresor statt Signatur (Entscheidung JMX 2026-12-05, Phase 15b; vorher PV::UUIDv7::HMAC) |
| **DI-Framework** | Microsoft.Extensions.DependencyInjection | Standard .NET, keine Zusatzabhängigkeit |
| **Logging** | Serilog mit File-Sink (verschlüsselt) | Strukturiert, kein Klartextleak ins Log |
| **Testing** | xUnit + FluentAssertions + Moq | Standard .NET-Teststack |

---

## 7. Sicherheitsarchitektur (Überblick)

Vollständige Ausarbeitung → `security-concept.md`

- **Vault:** Alle Token-Mappings AES-256-GCM verschlüsselt. Schlüssel per Argon2id aus Benutzerpasswort + Salt abgeleitet. Kein Klartextschlüssel auf Disk.
- **Token-Integrität:** Zurückgewandelt wird nur, was genau so im Tresor steht und zum Dokument gehört; vertauschte Einträge erkennt die Verschlüsselung mit Zusatzdaten (seit Phase 15b statt HMAC im Platzhalter).
- **Audit-Log:** Append-only, jeder Eintrag enthält Hash des Vorgänger-Eintrags (Blockchain-ähnlich).
- **Zero Trust:** Kein Modul vertraut einem anderen blind. Policy Engine enforced alle Übergänge.
- **RBAC:** Admin / Operator / Viewer mit eigenen Konten. Seit Phase 11 kryptographisch: Jede Rolle besitzt nur ihre Schlüssel —
  nur Operatoren sehen Originalwerte, nur Admins verwalten Konten, Viewer sehen den Verlauf der anonymisierten Texte.
  Automatische Sperre nach 15 Minuten. Details: `security-concept.md` §3.4 + §7, Bericht `phase-reports/rbac-phase-report.md`.

---

## 8. Deployment

Stand Phase 15f/15g. Ein einzelner Rechner je Installation (Windows, macOS, Linux; x64 und ARM64), vollständig offline.

```
Programmordner (Installer; Windows pro Benutzer unter %LOCALAPPDATA%\Programs\Mascoro, ohne Admin-Rechte)
├── Mascoro.UI(.exe)     Avalonia-Anwendung, eigenständig veröffentlicht (.NET enthalten)
├── models/ner-mbert-hrl/ ONNX-Modell, per SHA-256 festgenagelt (wird zuerst gesucht)
└── tesseract/            Texterkennung mit deutschen Sprachdaten (nur Windows; Linux/macOS: Systempaket)

App-Datenordner (Windows %LOCALAPPDATA%\Mascoro, macOS ~/Library/Application Support/Mascoro, Linux ~/.local/share/Mascoro)
├── vault/vault.db        SQLite: Zuordnungen (je Eintrag AES-256-GCM), Konten, Audit-Log, Verlauf, gelernte Begriffe,
│                         signierte Paket-Einstellungen — eine Datei, eine Sicherung
├── models/               Modell, falls ohne Installer gestartet (scripts/download-models.*)
└── settings.json         nur der gewählte Stil (keine Sicherheitseinstellungen)
```

Mascoro öffnet **keine** Netzwerkverbindung (`OfflineGuaranteeTests`). Der Austausch mit der KI läuft über die Zwischenablage durch
den Menschen. Installer und Release: `scripts/publish.*`, `installer/`, `.github/workflows/release.yml`; Webseite: `pages.yml`.
