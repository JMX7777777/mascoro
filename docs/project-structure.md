# AI Privacy Gateway Ultra Enterprise — Projektstruktur

**Version:** 1.0  
**Datum:** 2026-12-04  
**Zielplattform:** .NET 10 — Windows, macOS, Linux (x64 + ARM64), Oberfläche Avalonia (seit Phase 4; vorher WinUI 3)  
**Status:** Phase 0

---

## 1. Solution-Übersicht

```
Mascoro.sln
├── src/
│   ├── Mascoro.Core/              # Engines, Domain-Logik, Interfaces
│   ├── Mascoro.Application/       # Use Cases, Orchestratoren, DTOs
│   ├── Mascoro.Infrastructure/    # Vault, Logging, Repositories
│   ├── Mascoro.Security/          # Zero Trust, RBAC, Kryptografie
│   ├── Mascoro.Presentation/      # ViewModels (UI-neutral, seit Phase 3)
│   └── Mascoro.UI/                # Avalonia-App (Windows/macOS/Linux), Fenster
├── tests/
│   ├── Mascoro.Core.Tests/
│   ├── Mascoro.Application.Tests/
│   ├── Mascoro.Infrastructure.Tests/
│   ├── Mascoro.Security.Tests/
│   └── Mascoro.Integration.Tests/
└── docs/
    ├── architecture.md
    ├── threat-model.md
    ├── security-concept.md
    ├── project-structure.md   ← dieses Dokument
    ├── phase-reports/         # ein Abschlussbericht je Phase (Phase 14: security-tests-phase-report.md)
    ├── compliance/            # Phase 14: Nachweis-Matrix für Prüfer (KRITIS/DVGW/DSGVO), DSFA-Vorlage
    └── superpowers/
        ├── plans/
        └── specs/
```

---

## 2. Mascoro.Core

**Zweck:** Reine Domänenlogik. Keine Abhängigkeiten nach außen (kein EF, kein HTTP, kein UI).

```
Mascoro.Core/
├── Mascoro.Core.csproj               # TargetFramework: net10.0
│
├── Abstractions/                  # Interfaces für alle Engines
│   ├── IFileEngine.cs
│   ├── IMetaSanitizer.cs
│   ├── IDsgvoEngine.cs
│   ├── IDvgwEngine.cs
│   ├── ITokenEngine.cs
│   ├── IOcrEngine.cs
│   ├── ISemanticPrivacyEngine.cs
│   ├── IAttackSimulator.cs
│   └── IRecoveryEngine.cs
│
├── Engines/
│   ├── File/                      # ⚠ Umsetzung seit Phase 4 in Mascoro.Infrastructure/Files (Core bleibt ohne Fremdbibliotheken)
│   │   ├── FileEngine.cs          # Koordiniert Format-Parser
│   │   ├── Parsers/
│   │   │   ├── DocxParser.cs      # DocumentFormat.OpenXml
│   │   │   ├── PdfParser.cs       # PdfPig
│   │   │   ├── XlsxParser.cs      # ClosedXML
│   │   │   ├── CsvParser.cs       # CsvHelper
│   │   │   ├── TxtParser.cs
│   │   │   └── RtfParser.cs
│   │   └── Writers/
│   │       ├── DocxWriter.cs
│   │       ├── PdfWriter.cs
│   │       └── XlsxWriter.cs
│   │
│   ├── MetaSanitizer/
│   │   └── MetaSanitizer.cs       # Entfernt Autor, Firma, Kommentare etc.
│   │
│   ├── Detection/                 # Phase 5 (umgesetzt): eigene Regeln, siehe detection-phase-report.md
│   │   ├── TextView.cs            # Tarnung entfernen (unsichtbare Zeichen, Vollbreite) + Rückrechnung
│   │   ├── DetectionPipeline.cs   # Schutzbereiche, Erkenner, Überlappungen, Zeitlimit
│   │   ├── ReferenceSpans.cs      # Regelwerke/Normen/§ — erkannt, nie anonymisiert
│   │   ├── Checksums.cs           # IBAN, Steuer-ID, RV-Nr., MaLo-ID, GLN
│   │   ├── Patterns.cs, Labelled.cs, Recognizer.cs
│   │   ├── DsgvoEngine.cs, DvgwEngine.cs
│   │   ├── Dsgvo/                 # PersonRecognizer, PersonNames, TableRecognizer, DsgvoRecognizers
│   │   └── Dvgw/                  # DvgwRecognizers
│   │
│   ├── Token/                     # Phase 6: umgesetzt in src/Mascoro.Security/Tokens/ (Kryptographie gehört nach Security):
│   │                              #   TokenEngine.cs, TokenFormat.cs, TokenSigner.cs (HMAC) — siehe token-phase-report.md
│   │
│   ├── Ocr/
│   │   │                          # Phase 7: umgesetzt in src/Mascoro.Infrastructure/Ocr/ (kein Windows-OCR):
│   │   ├── TesseractOcrEngine.cs      # Ablauf, Grenzen, PDF-Scans
│   │   ├── TesseractRunner.cs         # Tesseract als eigener Prozess (Zeitlimit, Abbruch)
│   │   ├── TesseractLocator.cs        # Programm finden (Windows/macOS/Linux)
│   │   ├── ImageInspector.cs          # Format + Pixelmaße aus dem Dateikopf (Bildbomben)
│   │   └── PdfScanImages.cs           # Seitenbilder aus gescannten PDFs
│   │
│   ├── SemanticPrivacy/              # Phase 8: umgesetzt in src/Mascoro.Infrastructure/Semantic/ (kein Phi-3):
│   │   ├── SemanticPrivacyEngine.cs   # Ablauf, Fail-Closed, DI-Singleton
│   │   ├── WordPieceTokenizer.cs      # Text → Modellstücke mit exakten Positionen
│   │   ├── OnnxTokenClassifier.cs     # ONNX Runtime (CPU)
│   │   ├── NerTagger.cs               # Fenster à 512 Stücke, Wörter → Fundstellen
│   │   ├── PersonSpanFilter.cs        # Nachfilter (Anreden, Einheiten, Fachbegriffe)
│   │   ├── SemanticRiskAnalyzer.cs    # Risikoanalyse (Rolle+Ort, Art. 9, Organisation, Ort)
│   │   └── NerModelFiles.cs           # Modellordner + SHA-256 (statt Security/ModelIntegrityChecker)
│   │
│   ├── Attacks/                       # Phase 9 (statt AttackSimulator/ mit 4 Klassen + RiskScoreCalculator):
│   │   ├── AttackSimulator.cs         # 27 Muster, Restrisiko = 1 − Π(1 − Gewicht), Fail-Closed
│   │   └── AttackPattern.cs           # Id, STRIDE-Bedrohung, Gruppe (Reidentifikation/Kontext/Standort/Betreiber), Gewicht
│   │
│   ├── Recovery/                      # Phase 13 (statt Embedding-Raten):
│   │   └── VaultRecoveryEngine.cs     # IRecoveryEngine: Sicherung (Admin) + Vier-Augen-Wiederherstellung
│   │
│   └── Tokens/TokenRepair.cs          # Phase 13: veränderte Platzhalter finden (ITokenEngine.RepairPlaceholdersAsync)
│
├── Models/                        # Domain-Objekte
│   ├── Document.cs
│   ├── Entity.cs                  # Erkannte Entität (Typ, Position, Wert)
│   ├── Token.cs
│   ├── RiskScore.cs
│   └── ProcessingResult.cs
│
└── Exceptions/
    ├── PrivacyPipelineException.cs
    ├── VaultException.cs
    └── TokenVerificationException.cs
```

**NuGet-Abhängigkeiten:**
- `libphonenumber-csharp` — Telefonnummern (PII-Erkennung sonst eigene Regeln; TasmanianDevil 2026-12-04 verworfen)
- `DocumentFormat.OpenXml` — DOCX
- `PdfPig` — PDF-Parsing
- `ClosedXML` — XLSX
- `CsvHelper` — CSV
- Tesseract 5 — OCR, als **eigenes Programm** installiert (kein NuGet; Installer Phase 15)
- `Microsoft.ML.OnnxRuntime` 1.21 — ONNX für Semantic Engine (bringt Windows/macOS/Linux x64+ARM64 mit, auch Intel-Mac)
- `UUIDNext` — UUIDv7-Generierung

---

## 3. Mascoro.Application

**Zweck:** Use Cases / Anwendungsfälle. Orchestriert Core-Engines. Kennt keine UI, keine Datenbank direkt.

```
Mascoro.Application/
├── Mascoro.Application.csproj        # Referenziert: Mascoro.Core
│
├── Services/
│   ├── DocumentProcessor.cs       # Phase 10 umgesetzt als Anonymization/AnonymizeDocumentUseCase.cs
│   │                              #   (+ AnonymizationRequest/-Result): Datei/OCR → DSGVO → DVGW → KI
│   │                              #   → Platzhalter → Angriff → Freigabe (+ Verlauf) oder Sperre mit Nachschwärzen; nur Operator
│   ├── PrivacyOrchestrator.cs     # Steuert Anonymisierungstiefe nach Modus
│   ├── RecoveryOrchestrator.cs    # De-Tokenisierung: Phase 11 als Anonymization/DetokenizeUseCase.cs (nur Operator,
│   │                              #   Dokument am Platzhalter erkannt, jede Rückwandlung im Audit-Log); Phase 13: repariert veränderte Platzhalter vorher
│   │                              # Phase 11: Sessions/IUserSession.cs — CurrentUser, IUserSession (Schlüssel der Rolle),
│   │                              #   IAccountAdministration, IAuthenticationService; Common/Accounts.cs (NewAccount, AccountInfo)
│   ├── AuditService.cs            # Schreibt Audit-Einträge
│   └── PolicyService.cs           # Liest + enforced Richtlinien
│
├── DTOs/                          # Data Transfer Objects (zwischen Schichten)
│   ├── DocumentRequest.cs
│   ├── DocumentResponse.cs
│   ├── AnonymizationReport.cs
│   └── ComplianceReport.cs        # Phase 12 umgesetzt als Audit/KritisReport.cs
│
├── Abstractions/                  # Interfaces zu Infrastructure
│   ├── IVaultRepository.cs
│   ├── IAuditRepository.cs
│   ├── IHistoryRepository.cs      # Phase 11: Verlauf der freigegebenen Texte
│   │                              # Phase 12: Audit/AuditLogUseCase.cs (lesen je Rolle, CSV, Prüfanker AuditAnchor),
│   │                              #   Audit/KritisReport.cs (Kennzahlen), Audit/KritisReportHtml.cs (Bericht als HTML)
│   └── IPolicyRepository.cs
│
└── Enums/
    ├── ProcessingMode.cs          # Standard, Erweitert, KritischeInfrastruktur
    └── AnonymizationStrategy.cs
```

---

## 4. Mascoro.Infrastructure

**Zweck:** Datenzugriff, Verschlüsselung, Logging. Implementiert Interfaces aus Application.

```
Mascoro.Infrastructure/
├── Mascoro.Infrastructure.csproj     # Referenziert: Mascoro.Application
│
├── Repositories/
│   ├── AuditRepository.cs         # Phase 10 umgesetzt als Mascoro.Security/Audit/SqliteAuditLog.cs (braucht Vault-Schlüssel):
│   │                              #   Tabelle „audit“ in der Vault-Datei, HMAC-Kette, Benutzer/Details verschlüsselt
│   ├── PolicyRepository.cs        # Verschlüsselte Richtlinien
│   └── ConfigRepository.cs
│
├── Logging/
│   ├── SecureLogger.cs            # Serilog-Wrapper: filtert PII aus Logs
│   └── LogSanitizer.cs            # Interceptor: ersetzt PII durch Platzhalter
│
└── DependencyInjection/
    └── InfrastructureExtensions.cs  # AddMascoroInfrastructure()
```

### 4a. Mascoro.Infrastructure/Files (Phase 4, Entscheidung JMX 2026-12-04)

Datei-Lesen (`IFileEngine`) und Metadaten-Bereinigung (`IMetaSanitizer`) — nur verwaltete, plattformunabhängige Bibliotheken.

```
Mascoro.Infrastructure/Files/
├── FileEngine.cs                  # IFileEngine: 8 Formate, Grenzen, Fail-Closed, UUIDv7-Dokument-IDs
├── FileEngineOptions.cs           # Grenzen: Dateigröße, entpackte Größe, Textlänge
├── MetaSanitizer.cs               # IMetaSanitizer: privater Arbeitsordner, nie überschreiben, Fail-Closed
├── Extraction/
│   ├── PlainTextExtractor.cs      # TXT/CSV (BOM → UTF-8 → Windows-1252)
│   ├── DocxTextExtractor.cs       # DocumentFormat.OpenXml (inkl. verstecktem Text, ohne gelöschten Text)
│   ├── XlsxTextExtractor.cs       # DocumentFormat.OpenXml (alle Blätter, Datumswerte als Datum)
│   ├── PdfTextExtractor.cs        # PdfPig
│   ├── RtfTextExtractor.cs        # eigener Leser (ohne Rekursion)
│   ├── EmlTextExtractor.cs        # MimeKit.Core
│   ├── MsgTextExtractor.cs        # eigener Leser auf OpenMcdf (MS-OXMSG)
│   ├── ZipGuard.cs                # ZIP-Bomben + XML-Tiefe + DTD-Verbot (DOCX/XLSX)
│   └── PdfStructureGuard.cs       # PDF-Tiefe + Kompressionsbomben
└── Sanitizing/
    ├── DocxSanitizer.cs / XlsxSanitizer.cs / OpenXmlPackageMetadata.cs
    ├── PdfSanitizer.cs            # PDFsharp 6.2.4 (MIT — NICHT auf 6.5+ aktualisieren: AGPL)
    ├── RtfSanitizer.cs
    └── EmlSanitizer.cs            # .msg: bewusst nicht unterstützt (Fail-Closed, Hinweis auf .eml)
```

**NuGet-Abhängigkeiten:**
- `DocumentFormat.OpenXml`, `PdfPig`, `PDFsharp [6.2.4]`, `MimeKit.Core`, `OpenMcdf` (Phase 4)
- `libsodium-net` — Argon2id (AES-256-GCM seit Phase 4 über .NET `AesGcm`)
- `SQLitePCL.raw` + `SQLitePCL.bundle_e_sqlcipher` — SQLite + SQLCipher
- `Serilog` + `Serilog.Sinks.File` — Logging

---

## 5. Mascoro.Security

**Zweck:** Zero Trust Validierung, RBAC, Kryptografie-Primitiven, Policy Enforcement.

```
Mascoro.Security/
├── Mascoro.Security.csproj           # Referenziert: Mascoro.Core, Mascoro.Application
│
├── ZeroTrust/
│   ├── ZeroTrustValidator.cs      # Prüft jede Inter-Modul-Anfrage
│   ├── TrustPolicy.cs             # Welches Modul darf was aufrufen?
│   └── TrustContext.cs            # Kontextdaten einer Anfrage
│
├── Rbac/
│   ├── RbacManager.cs
│   ├── Role.cs                    # Admin, Operator, Viewer
│   ├── Permission.cs
│   └── RbacMiddleware.cs
│
├── Vault/                         # Phase 2 (laut CLAUDE.md: Vault + Kryptographie gehören in Mascoro.Security)
│   ├── SqliteVaultRepository.cs   # IVaultRepository: SQLite, AES-256-GCM pro Eintrag
│   ├── VaultEncryption.cs         # AES-256-GCM via .NET AesGcm (Betriebssystem-Krypto, plattformunabhängig)
│   ├── VaultKeyDerivation.cs      # Argon2id (Passwort → Wrapping-Schlüssel), HKDF-Unterschlüssel
│   ├── VaultKeyManager.cs         # Wrapping-Prinzip (Master-Passwort-Vault, nur noch Tests/Werkzeuge)
│   ├── VaultBackup.cs             # Geprüftes Backup + Wiederherstellung (Fail-Closed)
│   ├── VaultKeySet.cs             # Phase 11: Unterschlüssel je Rolle (VaultCapability)
│   ├── VaultAccounts.cs           # Phase 11: Konten (Einrichten, Anmelden, Wartezeit, Verwaltung), VaultAccess
│   └── RecoveryKey.cs             # Phase 13: Notfallschlüssel (zwei Teile, Base32 + Prüfsumme)
│
├── History/
│   └── SqliteHistory.cs           # Phase 11: Verlauf der freigegebenen Texte (IHistoryRepository)
│
├── Sessions/
│   └── VaultAuthenticationService.cs  # Phase 11: IAuthenticationService, UserSession, VaultLocation (App-Datenordner)
│
├── Crypto/
│   ├── HmacSha256.cs              # Token-Signatur
│   ├── Hkdf.cs                    # Key Derivation für Schlüsselhierarchie
│   ├── SecureBuffer.cs            # Klartextwerte sicher im RAM halten
│   └── ModelIntegrityChecker.cs   # SHA-256 für ONNX-Modelldateien
│
└── DependencyInjection/
    └── SecurityExtensions.cs      # AddMascoroSecurity()
```

---

## 6. Mascoro.UI (Avalonia — seit Phase 4; Phase 3 war WinUI 3)

**Zweck:** Benutzeroberfläche für Windows, macOS und Linux. Kommuniziert nur mit Application-/Presentation-Layer.

```
Mascoro.UI/
├── Mascoro.UI.csproj                 # TargetFramework: net10.0 (plattformunabhängig), Avalonia 12.2.1
│
├── Program.cs                     # Einstieg (UsePlatformDetect, Inter-Schrift mitgeliefert)
├── App.axaml / App.axaml.cs       # DI-Container (ValidateOnBuild), Hauptfenster
├── MainWindow.axaml               # zeigt die aktuelle Seite (Einrichten / Anmelden / Arbeitsbereich), meldet Eingaben für die Sperre
├── SectionIconConverter.cs        # Bereich → Symbol (FluentIcons, mitgeliefert)
├── UiServices.cs                  # Phase 11: Datei-Auswahl, Zwischenablage, Oberflächen-Thread (Avalonia)
├── SensitiveClipboard.cs          # Phase 14: Originalwerte als „vertraulich“ kopieren (kein Win+V-Verlauf, keine Cloud; macOS/Linux-Markierungen)
│
├── Views/                         # Phase 11 (*.axaml):
│   ├── SetUpView, SignInView      # Ersteinrichtung, Anmelden
│   ├── ShellView                  # Navigation je Rolle, Abmelden
│   ├── AnonymizeView              # Datei, Modus, Ergebnis kopieren, Nachschwärzen
│   ├── DetokenizeView             # KI-Antwort zurückwandeln
│   ├── HistoryView                # Verlauf
│   ├── AccountView                # Konten / eigenes Passwort
│   └── AuditView                  # Phase 12: Audit-Log, CSV-Export, KRITIS-Bericht (nur Admin)
│
│   (ViewModels liegen seit Phase 3 in Mascoro.Presentation, siehe unten)
│
├── Controls/                      # Wiederverwendbare UI-Komponenten
│   ├── EntityHighlighter.cs       # Markiert PII im Textdokument
│   ├── RiskScoreIndicator.cs      # Visualisiert AttackSimulator-Score
│   └── ModeSelector.cs            # Standard/Erweitert/KRITIS
│
```

**NuGet-Abhängigkeiten:**
- `Microsoft.Extensions.DependencyInjection` — DI
- `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter` (12.2.1), `FluentIcons.Avalonia`
- Linux braucht X11-Bibliotheken (`libice6 libsm6 libx11-6 libfontconfig1`) — Installer-Abhängigkeit (Phase 15)

### 6a. Mascoro.Presentation (seit Phase 3, Entscheidung JMX 2026-12-04)

**Zweck:** ViewModels ohne Abhängigkeit vom UI-Framework, damit sie mit normalen Unit-Tests (TDD) prüfbar sind.
Referenziert nur `Mascoro.Application`. Mascoro.UI enthält nur noch XAML-Fenster und den App-Start.

```
Mascoro.Presentation/
├── Services.cs                    # Phase 11: IFileDialogService, IClipboardService, IUiThread, WorkspaceServices
├── ViewModels/                    # Phase 11: App (Sperre nach 15 min), SetUp, SignIn, Shell (Navigation je Rolle),
│                                  #           Anonymize, Detokenize, History, Account; UserMessages (sichere Fehlertexte); Phase 12: Audit
└── Extensions/
    └── ServiceCollectionExtensions.cs  # AddMascoroPresentation()
```

**NuGet:** `CommunityToolkit.Mvvm` — MVVM-Framework

---

## 7. Teststrategie

```
Mascoro.Core.Tests/
├── Engines/
│   ├── DsgvoEngineTests.cs        # 95%+ Erkennungsrate (Testkatalog)
│   ├── DvgwEngineTests.cs         # DVGW-Testkatalog
│   ├── TokenEngineTests.cs        # Token-Format, HMAC-Verifikation
│   ├── MetaSanitizerTests.cs      # Keine Metadaten verbleiben
│   └── AttackSimulatorTests.cs    # Risikoscore wird berechnet

Mascoro.Infrastructure.Tests/
├── Files/                         # Phase 4: alle 8 Formate, Metadaten-Bereinigung, präparierte Dateien; Phase 14: FuzzingTests (je Format 500 kaputte Dateien)
└── AuditRepositoryTests.cs        # → Mascoro.Security.Tests/Audit/AuditLogTests.cs (Phase 10)

Mascoro.Security.Tests/
├── Vault/                         # Phase 2: Verschlüsselung, Schlüssel, Backup, Manipulation; Phase 11: Konten, Wartezeit; Phase 14: VaultFileAttackTests
├── History/, Sessions/            # Phase 11: Verlauf, Anmeldedienst
├── ZeroTrustValidatorTests.cs
└── RbacManagerTests.cs

Mascoro.Presentation.Tests/          # Phase 11: alle ViewModels mit Test-Bausteinen (Fakes.cs), automatische Sperre mit FakeTimeProvider
Mascoro.UI.Tests/                    # Phase 4: Hauptfenster ohne Bildschirm (Avalonia Headless, xUnit v3)
Mascoro.UI.SmokeTests/               # Phase 3: baut + startet die echte App ("startet fehlerfrei"), Windows + Linux

Alle Tests laufen unter Windows und Linux: `dotnet test Mascoro.sln` bzw. `scripts/test-linux.sh` (WSL).

Mascoro.Integration.Tests/
├── FullPipelineTests.cs           # → PipelineEndToEndTests.cs (Phase 10: Text + echter Scan, Sperre + Nachschwärzen, Rückweg)
├── FailClosedTests.cs             # Fehler → kein Klartextdurchfluss
├── EvasionTests.cs                # Phase 14: getarnte Personendaten (unsichtbare/breite Zeichen), echtes KI-Modell
└── OfflineGuaranteeTests.cs       # Phase 14: kein Mascoro-Baustein bindet eine Netzwerk-Bibliothek ein
```

---

## 8. Phasenplan (Überblick)

| Phase | Projekt | Abnahmekriterium |
|---|---|---|
| 0 | Docs | Vollständige Architektur ✅ |
| 1 | Core + Application + DI | Anwendung startet fehlerfrei |
| 2 | Mascoro.Core/File | Dateien öffnen + speichern |
| 3 | Mascoro.Core/MetaSanitizer | Keine sensiblen Metadaten |
| 4 | Mascoro.Core/Dsgvo | ≥95% Erkennungsrate |
| 5 | Mascoro.Core/Dvgw | DVGW-Testkatalog besteht |
| 6 | Mascoro.Core/Token | Manipulationsprüfung besteht |
| 7 | Mascoro.Security/Vault (in CLAUDE.md: Phase 2) | Alle Daten verschlüsselt |
| 8 | Mascoro.Core/Ocr | ≥90% OCR-Genauigkeit |
| 9 | Mascoro.Core/SemanticPrivacy | Semantische Risikoanalyse verfügbar |
| 10 | Mascoro.Core/AttackSimulator | Risikoscore wird berechnet |
| 11 | Mascoro.Core/Recovery | Wiederherstellungsquote >95% — umgesetzt in Phase 13: 93,8 % (100 % wo Information erhalten; Rest nur durch Raten erreichbar → bewusst nicht) |
| 12 | Alle | Keine kritischen Security-Findings — umgesetzt in Phase 14: 7 Befunde gefunden und behoben, keiner mit Datenabfluss |
| 13 | Mascoro.UI | Komplette GUI verfügbar |
| 14 | Application/Enterprise | RBAC + Audit + Compliance |
| 15 | Alle | Vollständige Dokumentation + Final Audit |
