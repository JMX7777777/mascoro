# Mascoro — Nachweis-Matrix für Prüfer (KRITIS / DVGW / DSGVO)

**Stand:** 2026-12-05 (Phase 14) · **Gilt für:** Mascoro-Quellstand nach Phase 14 · **Zielgruppe:** Informationssicherheits-Beauftragte,
Datenschutz-Beauftragte und Prüfer von Gas- und Wasserversorgern

---

## 0. Vorweg: Was dieses Dokument ist und was nicht

**Es gibt keine DVGW-Zertifizierung für Software.** Der DVGW zertifiziert Produkte wie Armaturen und Geräte, Fachfirmen und
Sachverständige, aber keine Anwendungen. Im Phasenplan stand „DVGW-Zertifizierungs-Vorbereitung“. Gemeint ist richtig:
**Mascoro so vorbereiten, dass ein Versorger es in seinem geprüften Sicherheits-Management einsetzen und den Einsatz belegen kann.**

Geprüft wird immer der **Betreiber**, nie die Software allein. Die Regelwerke prüfen den Betrieb, also das ISMS des Versorgers:

| Regelwerk | Wen betrifft es | Was wird geprüft |
|---|---|---|
| **B3S Wasser/Abwasser** (Ausgabe 2023), verankert als **DVGW W 1060 / DWA-M 1060** (Ausgabe 2024-09) + IT-Sicherheitsleitfaden | Wasserversorger als KRITIS-Betreiber (§ 8a BSIG) | Nachweis alle 2 Jahre gegenüber dem BSI; Software ist ein Baustein des ISMS |
| **IT-Sicherheitskatalog der BNetzA** nach § 11 Abs. 1a EnWG | Gas- (und Strom-)Netzbetreiber | ISMS nach **ISO/IEC 27001 + 27019**, zertifiziert durch eine akkreditierte Stelle (ein reines 27001-Zertifikat reicht nicht). Ein neuer Katalog nach § 5c EnWG ist angekündigt. |
| **NIS2-Umsetzungsgesetz** (in Kraft seit 06.12.2025, neues BSIG) | „wichtige“ und „besonders wichtige Einrichtungen“, darunter fast alle Versorger | Risikomanagement-Maßnahmen § 30 BSIG (u. a. Kryptographie, Zugriffskontrolle, Lieferkette, Vorfallbehandlung), Meldepflichten, Haftung der Geschäftsleitung |
| **KRITIS-Dachgesetz** (in Kraft März 2026) | Betreiber kritischer Anlagen | physische Resilienz, Risikoanalysen, Resilienzpläne; für Mascoro nur am Rand (Wiederherstellung) |
| **DSGVO** Art. 5, 25, 32, 35 | jeder Versorger mit Kundendaten | Datenschutz durch Technik, Sicherheit der Verarbeitung, Folgenabschätzung |

**Warum es Mascoro überhaupt gibt:** Wer Dokumente mit Kunden- oder Anlagendaten in eine externe KI kopiert, gibt
personenbezogene und sicherheitskritische Daten an einen Dritten weiter, oft außerhalb der EU. Das betrifft DSGVO Art. 28/44 ff.
und die Lieferketten-Pflicht nach § 30 BSIG. Mascoro sorgt dafür, dass **nur anonymisierter Text** das Gerät verlässt.

**Quellen:**
- DVGW: B3S WA Ausgabe 2023 (dvgw.de, b3swa-edition-2023)
- DIN/DVGW W 1060 (2024-09)
- Bundesnetzagentur: IT-Sicherheitskatalog § 11 Abs. 1a EnWG
- BSIG in der Fassung des NIS2UmsuCG
- KRITIS-Dachgesetz
- DSGVO

Wenn Paragraphen oder Kapitelnummern genannt sind, gilt der Stand vom Dezember 2026. **Vor einem Audit gegen die aktuell
gültige Fassung prüfen.**

---

## 1. So liest man die Matrix

| Spalte | Bedeutung |
|---|---|
| **Anforderung** | sinngemäß zusammengefasst, nicht wörtlich zitiert (die Normtexte sind urheberrechtlich geschützt) |
| **Mascoro leistet** | was die Software technisch erzwingt |
| **Nachweis** | Datei, Test oder Bericht, mit dem ein Prüfer das selbst nachvollziehen kann |
| **Betreiber muss** | was Mascoro nicht leisten kann; es gehört ins ISMS des Versorgers |

Die Tests lassen sich mit `dotnet test Mascoro.sln` auf Windows und Linux ausführen. Die Testnamen sind auf Englisch und
beschreiben die geprüfte Eigenschaft.

---

## 2. DSGVO

| Anforderung | Mascoro leistet | Nachweis | Betreiber muss |
|---|---|---|---|
| **Art. 25 Datenschutz durch Technik:** nur so viele Daten wie nötig | Personen, E-Mail, Telefon, IBAN, Adresse, Kundennummer u. a. (11 Typen) werden **vor** dem Kopieren durch Platzhalter ersetzt. Die Erkennung kombiniert Regeln und ein lokales KI-Modell. Was übrig bleibt, wird angegriffen (27 Angriffsmuster). Ist das Restrisiko zu hoch, wird **gesperrt**. | `detection-phase-report.md`, `semantic-phase-report.md`, `attack-simulator-phase-report.md`; Tests `DetectionEngineTests`, `CatalogTests`, `AttackSimulatorTests`, `EvasionTests` | Mitarbeiter verpflichten, KI nur über Mascoro zu nutzen (Arbeitsanweisung) |
| **Art. 25 Voreinstellungen** | Jeder Modus schützt alles, die Modi unterscheiden sich nur in der Schwelle. Eine Sperre lässt sich nicht übergehen, nur durch Nachschwärzen auflösen. | `pipeline-phase-report.md`; `AnonymizeDocumentUseCaseTests` | Modus „Kritische Infrastruktur“ für Anlagendaten vorschreiben |
| **Art. 32 Verschlüsselung** | Zuordnungstabelle: AES-256-GCM pro Eintrag. Schlüssel aus Argon2id (64 MiB, t=32). Jede Rolle besitzt nur die eigenen Schlüssel. | `security-concept.md` §3; `vault-phase-report.md`, `rbac-phase-report.md`; `VaultKeyDerivationTests`, `VaultAccountsTests` | Festplattenverschlüsselung des Geräts (BitLocker, FileVault, LUKS) |
| **Art. 32 Vertraulichkeit/Zugriff** | Drei Rollen. Nur der Operator kann zurückwandeln, kryptographisch erzwungen. Automatische Sperre nach 15 min. Wachsende Wartezeit nach Fehlversuchen. | `rbac-phase-report.md`; `AuthenticationServiceTests`, `DetokenizeUseCaseTests` | Konten-Vergabe nach Need-to-know, Passwortrichtlinie |
| **Art. 32 Integrität** | Platzhalter werden nur zurückgewandelt, wenn sie genau so im Tresor stehen und zum Dokument gehören; vertauschte Tresor-Einträge erkennt die Verschlüsselung (AES-GCM mit Zusatzdaten). Das Audit-Log ist verkettet und signiert; UPDATE und DELETE sind per Trigger gesperrt. Ein Prüfanker im Bericht erkennt ein abgeschnittenes Log. Paket-Einstellungen und eigene Begriffe sind signiert; Veränderung bricht das Schützen ab (Phase 15e). | `token-phase-report.md`, `audit-report-phase-report.md`; `TokenEngineTests`, `TokenEngineVaultTests`, `AuditLogTests`, `AuditAnchorTests`, `DetectionSettingsTests` | Prüfanker der KRITIS-Berichte aufbewahren; Pakete nur aus vertrauenswürdiger Quelle einspielen |
| **Art. 32 Verfügbarkeit/Wiederherstellung** | Sicherung (nur Admin), Einspielen nach dem Vier-Augen-Prinzip, Notfallschlüssel in zwei Teilen | `recovery-phase-report.md`; `VaultRecoveryTests`, `RecoveryKeyTests` | Sicherungen offline aufbewahren, Wiederherstellung üben, Löschfristen für Sicherungen festlegen |
| **Art. 32 Abs. 1 d: regelmäßig testen** | Über 900 automatische Tests, Mutationsprüfung in jeder Phase, Sicherheitstests (Phase 14) | `security-tests-phase-report.md` | Tests bei jeder neuen Version laufen lassen bzw. Prüfprotokoll des Herstellers anfordern |
| **Art. 17 Löschen / Art. 5 Speicherbegrenzung** | `secure_delete` (Gelöschtes wird überschrieben). Verlaufsfrist einstellbar, Standard 90 Tage, automatisches Löschen wird protokolliert. Bei einer Sperre werden die Zuordnungen sofort gelöscht. Gelernte Begriffe werden nach 365 Tagen ohne Treffer vergessen und sind einzeln löschbar (Phase 15d). | `recovery-phase-report.md` §Verlauf; `HistoryRetentionTests`; `LearnedTermsUseCaseTests` | Frist im Löschkonzept festlegen |
| **Art. 30 Verzeichnis / Rechenschaft (Art. 5 Abs. 2)** | Das Audit-Log enthält jeden Vorgang ohne Inhalt. Der KRITIS-Bericht zeigt Kennzahlen. | `audit-report-phase-report.md`; `KritisReportTests` | Mascoro im Verzeichnis der Verarbeitungstätigkeiten eintragen |
| **Art. 35 Folgenabschätzung** | Vorlage mit vorausgefüllten technischen Teilen | `docs/compliance/dsfa-vorlage.md` | DSFA durchführen, DSB beteiligen |
| **Art. 44 ff. Drittland** | Klartext verlässt das Gerät nicht; Mascoro hat **keine** Netzwerkfunktion (per Test erzwungen) | `OfflineGuaranteeTests` | Prüfen, ob auch anonymisierte Texte in die gewählte KI dürfen (Vertrag, Auftragsverarbeitung) |

---

## 3. NIS2 / BSIG § 30 (Risikomanagement-Maßnahmen)

| Maßnahme (§ 30 Abs. 2 BSIG, sinngemäß) | Mascoro leistet | Nachweis | Betreiber muss |
|---|---|---|---|
| Nr. 1 Risikoanalyse, Sicherheitskonzepte | STRIDE-Bedrohungsmodell (23 Bedrohungen) mit Maßnahmen und Restrisiken | `threat-model.md`, `security-concept.md` | Mascoro in die eigene Risikoanalyse aufnehmen |
| Nr. 2 Bewältigung von Sicherheitsvorfällen | Fail-Closed: Jeder Fehler bricht ab, es gibt keine Teil-Ausgabe. Manipulation wird erkannt und protokolliert (`TokenVerificationFailed`). Eine beschädigte Datei liefert eine verständliche Meldung statt eines Absturzes. | `security-concept.md` §4; `VaultFileAttackTests`, `DetokenizeUseCaseTests` | Audit-Log in die Vorfallerkennung einbinden, Meldewege (24 h / 72 h) |
| Nr. 3 Aufrechterhaltung des Betriebs, Backup, Krisenmanagement | Sicherung und Einspielen nach dem Vier-Augen-Prinzip, Notfallschlüssel, alter Vault bleibt beim Einspielen erhalten | `recovery-phase-report.md` | Notfallhandbuch, Aufbewahrung der Schlüsselteile bei verschiedenen Personen |
| Nr. 4 Sicherheit der Lieferkette | Feste Paketversionen, Prüfung auf bekannte Schwachstellen (`dotnet list package --vulnerable`), KI-Modell mit SHA-256 festgelegt, PDFsharp bewusst auf der Lizenz-sicheren Version 6.2.4 gehalten | `CLAUDE.md` (NuGet), `semantic-phase-report.md` (Modell-Prüfsumme), `security-tests-phase-report.md` §2 | Bezugsquelle der Installationsdatei festlegen, Signatur prüfen (Phase 15) |
| Nr. 5 Sicherheit bei Entwicklung und Wartung, Schwachstellenmanagement | TDD, Mutationsprüfung, alle Sicherheitsregeln der .NET-Codeanalyse brechen den Build ab, Fuzzing, Sicherheitstest-Bericht | `security-tests-phase-report.md` | Updates zeitnah einspielen |
| Nr. 6 Bewertung der Wirksamkeit | Messkataloge mit fester Untergrenze (die Erkennungsrate darf nur steigen), unabhängige Prüfkataloge | `detection-phase-report.md`, `semantic-phase-report.md` | eigene Stichproben mit echten Dokumenten |
| Nr. 7 Cyberhygiene, Schulungen | Verständliche Meldungen, Hinweis beim Kopieren von Originalwerten | Oberfläche | Schulung „KI nur über Mascoro“ |
| Nr. 8 Kryptographie | AES-256-GCM, HMAC-SHA256, Argon2id, HKDF-SHA256, SHA-256-Kette; nur Betriebssystem-Krypto und libsodium, keine eigene Krypto | `security-concept.md` §3 | — |
| Nr. 9 Personalsicherheit, Zugriffskontrolle, Anlagenverwaltung | Rollen Admin/Operator/Viewer; ein neuer Operator nur mit Zeugen; der letzte Admin/Operator ist nicht löschbar | `rbac-phase-report.md` | Rollen bei Personalwechsel entziehen |
| Nr. 10 Multi-Faktor-Authentisierung | **Nicht vorhanden** (nur Passwort). Ausgleich: Argon2id, wachsende Wartezeit, Vier-Augen-Prinzip bei kritischen Aktionen | — (Lücke, siehe §6) | Geräteanmeldung mit MFA (Windows Hello, Smartcard) |

---

## 4. B3S Wasser/Abwasser · DVGW W 1060 · IT-Sicherheitskatalog (ISO 27001/27019)

Diese Regelwerke verlangen **Maßnahmen im Betrieb**. Für eine eingesetzte Anwendung prüft der Auditor typischerweise die
folgenden Themen (Anhang A der ISO/IEC 27001:2022 und Ergänzungen der 27019):

| Thema (ISO 27001 Anhang A, Kontrollnummer) | Mascoro leistet | Nachweis |
|---|---|---|
| 5.12/5.13 Klassifizierung und Kennzeichnung von Informationen | Erkennt **DVGW-spezifische** Daten (Stationskennzeichen, Netzabschnitte, Druckwerte, Leckraten, Koordinaten, Seriennummern, Flurstücke u. a., 10 Typen). Regelwerks-Verweise (G 491 …) bleiben stehen. | `detection-phase-report.md`; `DetectionEngineTests`, `CatalogTests` |
| 5.14 Informationsübertragung | Nur anonymisierter Text geht in die Zwischenablage. Zurückgewandelte Texte werden als vertraulich markiert (nicht im Zwischenablage-Verlauf, nicht in der Cloud-Zwischenablage) und nach 60 s geleert. | `SensitiveClipboardTests`, `DetokenizeViewModelTests` |
| 5.15–5.18 Zugriffssteuerung, Authentisierung | Rollen kryptographisch getrennt | `rbac-phase-report.md` |
| 5.23 Cloud-Dienste | Werkzeug, das die Nutzung von KI-Cloud-Diensten absichert | dieses Dokument §0 |
| 5.28/8.15 Beweissicherung, Protokollierung | Audit-Log manipulationssicher, Export als CSV, KRITIS-Bericht | `audit-report-phase-report.md` |
| 5.33 Schutz von Aufzeichnungen | Audit-Log wird nie gelöscht; der Verlauf hat eine Frist | `recovery-phase-report.md` |
| 5.34 Datenschutz/PII | siehe §2 | — |
| 8.5 Sichere Authentisierung | Argon2id, gleiche Rechenzeit bei unbekanntem Benutzer, wachsende Wartezeit | `VaultAccountsTests` |
| 8.7 Schutz vor Schadsoftware | Präparierte Dateien (ZIP-Bomben, verschachtelte PDFs, DTD) werden abgelehnt. 7.500 kaputte Dateien beim Fuzzing führten zu keinem Absturz. | `file-engine-phase-report.md`, `FuzzingTests` |
| 8.10 Löschung von Informationen | `secure_delete`, private Arbeitsordner werden immer gelöscht | `MetaSanitizerTests`, `OcrEngineTests` |
| 8.11 Datenmaskierung | Kernfunktion: Pseudonymisierung mit signierten Platzhaltern | `token-phase-report.md` |
| 8.12 Verhinderung von Datenabfluss | keine Netzwerkfunktion (Test), Sperre bei Restrisiko | `OfflineGuaranteeTests` |
| 8.13 Sicherung | Sicherung und Prüfung an der Kopie, SHA-256-Quittung | `recovery-phase-report.md` |
| 8.24 Kryptographie | siehe §3 Nr. 8 | `security-concept.md` |
| 8.25–8.29 Sichere Entwicklung, Tests | TDD, Codeanalyse, Fuzzing, Sicherheitstests | `security-tests-phase-report.md` |
| 27019: Schutz von Prozessdaten der Leittechnik | Mascoro läuft **nicht** im Leitsystem-Netz und braucht keine Verbindung dorthin. Es verarbeitet nur Büro-Dokumente. Empfehlung: nur auf Büro-Arbeitsplätzen einsetzen. | Architektur `architecture.md` |

**B3S WA / W 1060:** Der Branchenstandard ordnet Maßnahmen nach Komponenten (Leittechnik, Büro-IT, Fernwirktechnik …). Mascoro
gehört zur **Büro-IT**. Es verhindert, dass Anlagen- und Netzdaten (Stationsbezeichnungen, Drücke, Lagepläne) in externe
Dienste abfließen. Darauf zielen die Maßnahmen zum Schutz vertraulicher Betriebsinformationen ab. Die Zuordnung zu den
einzelnen B3S-Maßnahmen-Nummern muss der Versorger mit seinem eigenen B3S-Exemplar vornehmen. Die Normtexte liegen dem Projekt
nicht vor und werden deshalb nicht zitiert.

---

## 5. Was der Versorger vor dem Einsatz tun muss (Checkliste)

1. DSFA mit `dsfa-vorlage.md` durchführen, Datenschutz-Beauftragten beteiligen.
2. Mascoro ins Verzeichnis der Verarbeitungstätigkeiten und in die ISMS-Risikoanalyse aufnehmen.
3. Arbeitsanweisung: externe KI nur mit über Mascoro anonymisiertem Text, Modus „Kritische Infrastruktur“ für Anlagendaten.
4. Rollen vergeben: mindestens 1 Admin und 2 Operatoren (wegen Vier-Augen-Prinzip und Ausfallsicherheit).
5. Notfallschlüssel erstellen, die beiden Teile bei **verschiedenen** Personen verwahren.
6. Sicherung einrichten: Ablageort offline, Rhythmus und Löschfrist festlegen, Wiederherstellung einmal üben.
7. Geräte: Festplattenverschlüsselung, Bildschirmsperre, möglichst MFA bei der Geräteanmeldung.
8. KRITIS-Bericht regelmäßig erzeugen und den Prüfanker getrennt aufbewahren.
9. Zwischenablage-Verlauf (Win+V) per Richtlinie abschalten, wenn möglich (zusätzlich zur Markierung durch Mascoro).
10. Tesseract (OCR) und das KI-Modell aus den festgelegten Quellen installieren; Mascoro prüft die Prüfsumme des Modells.

---

## 6. Ehrliche Grenzen (Stand Phase 14)

| Grenze | Wirkung | Ausgleich / Plan |
|---|---|---|
| Keine Mehrfaktor-Anmeldung | NIS2 Nr. 10 nur teilweise erfüllt | Geräte-MFA; MFA in Mascoro als möglicher Ausbau |
| Erkennung nie 100 % (unabhängiger Prüfkatalog 2: 70,5 % auf Regelebene, mit KI-Modell und Angriffstest deutlich mehr) | Restrisiko, dass ein seltener Wert durchrutscht | Angriffstest, Sperre, Vorschau vor dem Kopieren; der Mensch prüft |
| Datei-Leser laufen seit 1.3.0 in einem eigenen, kurzlebigen Prozess – aber ohne Sperren des Betriebssystems | Eine Lücke in einer Fremdbibliothek trifft nur den Leser-Prozess; Schadcode dort hätte noch die Rechte des Benutzers | Leser bekommt nur den Inhalt (keinen Pfad), Zeitlimit 2 min, Speichergrenze 1 GiB, Wächter, Fuzzing; Betriebssystem-Sperren als möglicher Ausbau |
| Richtlinien zentral verwalten (Masterplan „PolicyService“) fehlt | S-02/T-05: Einstellungen nur pro Gerät | Ausbau nach Phase 15 |
| Kombinationen aus Kleinigkeiten (Hobby, Haustier, Erlebnis) verraten Personen auch ohne Namen (KI-Studie 2026) | Restrisiko trotz Pseudonymisierung | Seit 1.4.0: Ort, Datum, Beruf, seit 1.5.0 Organisationen, seit 1.6.0 Haustiernamen und seltene Hobbys werden vergröbert; Erlebnisse nur über Ort/Datum → Handbuch-Hinweis, Benutzer prüft |
| Verbindungsdaten zur KI (IP-Adresse, Konto, Zeitpunkt) verraten Region bzw. Organisation des Benutzers | Restrisiko außerhalb von Mascoro | Handbuch-Hinweis seit 1.5.0; Betreiber: freigegebenes KI-Angebot mit AV-Vertrag, Training aus |
| Bild-Metadaten (EXIF) in Dokumenten werden nicht bereinigt | Nur relevant bei Weitergabe der Datei, nicht des Textes | Mascoro gibt nur Text aus |
| Zwischenablage-Markierungen sind Bitten an Verlaufs-Werkzeuge | Ein fremdes Werkzeug kann sie ignorieren | zusätzlich Leeren nach 60 s; Richtlinie (Checkliste Nr. 9) |
| Kein Prüfzeichen, kein externer Penetrationstest | Prüfer muss sich auf eigene Tests und diese Nachweise stützen | Externer Pentest vor dem Produktiveinsatz empfohlen |
