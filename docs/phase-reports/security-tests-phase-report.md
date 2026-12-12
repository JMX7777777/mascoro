# Phase 14 — Sicherheitstests (ganzes Programm) + Prüf-Vorbereitung (KRITIS/DVGW/DSGVO)

**Abgeschlossen:** 2026-12-05 · **Tests:** 965 (Phase 13: 912, also 53 neu; mit Fuzzing laufen intern über 8.000 Einzelfälle) ·
Windows ✅ · Linux (WSL Ubuntu 24.04, ARM64) ✅ · **Mutationsprüfung:** 16/16 erkannt

Masterplan Phase 12 „Sicherheitstests“ verlangt automatisierte Penetrationstests, Fuzzing, Input-Manipulation,
Token-Manipulation und Vault-Angriffe. **Abnahme: keine kritischen Findings.**

**Ergebnis:** Die Tests fanden **7 echte Befunde** (F1–F7), keinen davon mit Datenabfluss. Alle sind behoben und durch Tests
gesichert. Danach gab es keine offenen kritischen Findings mehr.

---

## 1. Entscheidungen (JMX: „Was das beste ist, das entscheidet!“)

| # | Entscheidung | Warum |
|---|---|---|
| E1 | **„DVGW-Zertifizierung“ ersetzt durch Prüf-Unterlagen** (Nachweis-Matrix, DSFA-Vorlage, dieser Bericht) | Der DVGW zertifiziert keine Software. Geprüft wird das ISMS des Versorgers (B3S WA / W 1060, BNetzA-IT-Sicherheitskatalog mit ISO 27001/27019, NIS2/BSIG, DSGVO). Am meisten hilft dem Versorger eine Matrix „Anforderung → was Mascoro leistet → Nachweis → was er selbst tun muss“. **Abweichung vom Wortlaut in CLAUDE.md.** |
| E2 | Fuzzing als normale xUnit-Tests mit festen Zufalls-Startwerten (kein SharpFuzz/AFL) | Läuft auf allen Systemen ohne Zusatzwerkzeug, Ergebnisse sind wiederholbar, ein Fund lässt sich über die Fall-Nummer nachstellen |
| E3 | **Unsichtbare Formatzeichen** (Unicode-Kategorie Cf: Null-Breite, weiches Trennzeichen, Richtungszeichen, BOM) werden **gleich nach dem Lesen entfernt**, für jedes Format | Sie tragen keine Bedeutung. Sie können aber Inhalte vor dem Menschen verstecken (Trojan Source mit U+202E) und eine Erkennung aushebeln. Geschützte Leerzeichen und breite Zeichen bleiben erhalten; die Erkennung kommt mit ihnen schon zurecht (gemessen). |
| E4 | Alle **Sicherheitsregeln der .NET-Codeanalyse** (`AnalysisModeSecurity=All`) in allen 6 Bausteinen; Verstöße brechen den Build ab | Fängt unsichere Muster schon beim Bauen (SQL aus Text, unsichere Zufallszahlen, XML mit DTD, schwache Krypto). 5 geprüfte Ausnahmen (CA2100) mit Begründung im Code. |
| E5 | **Offline-Garantie als Test**: Kein Mascoro-Baustein darf eine Netzwerk-Bibliothek einbinden | Macht das Architekturprinzip „Offline First“ prüfbar. Wer später Telemetrie oder Update-Prüfung einbaut, bekommt einen roten Test und muss bewusst entscheiden. |
| E6 | Zurückgewandelter Text wird als **vertraulich** in die Zwischenablage gelegt (offener Punkt aus Phase 11: Win+V) | Windows: `ExcludeClipboardContentFromMonitorProcessing`, `CanIncludeInClipboardHistory=0`, `CanUploadToCloudClipboard=0`. macOS: `org.nspasteboard.ConcealedType/TransientType`. Linux: `x-kde-passwordManagerHint=secret`. Anonymisierter Text bleibt normal kopierbar. |
| E7 | Beschädigte Vault-Datei → verständliche Meldung mit Hinweis auf „Aus Sicherung wiederherstellen“ | Ein Plattenfehler darf die App nicht mit einer Datenbank-Ausnahme beenden. Der Weg zur Wiederherstellung gibt es seit Phase 13 schon auf dem Anmeldebildschirm. |

## 2. Was getestet wurde

### 2.1 Automatische Prüfungen (Penetrationstest am Code)

| Prüfung | Ergebnis |
|---|---|
| Bekannte Schwachstellen in Paketen (`dotnet list package --vulnerable --include-transitive`) | keine |
| Netzwerkzugriff im Code | keiner; jetzt per Test erzwungen (`OfflineGuaranteeTests`, 6 Bausteine). Gegenprobe: ein eingebauter `HttpClient` macht den Test rot. |
| SQL-Einschleusung | Alle Werte laufen als Parameter. Die 3 zusammengesetzten SQL-Texte nutzen nur feste Bausteine aus derselben Klasse. CA2100 meldete 5 Stellen; alle sind geprüft und begründet. |
| Prozessstart (Tesseract) | `ArgumentList`, kein Shell-Aufruf; relative PATH-Einträge werden ignoriert (aus Phase 7) |
| Sicherheits-Codeanalyse (alle CA-Sicherheitsregeln) | 0 Verstöße nach den Ausnahmen. Gegenprobe: `new Random()` führt zu Build-Abbruch mit CA5394. |

### 2.2 Fuzzing der Datei-Leser (`FuzzingTests`, Kategorie `Fuzz`)

- **Aufbau:** Für jedes der 8 Formate werden gültige Ausgangsdateien 500-mal zufällig beschädigt. Beschädigungen: Bits kippen,
  Bytes ersetzen, abschneiden, Blöcke einfügen, verdoppeln oder löschen, „interessante“ Werte (0, −1, 0x7FFFFFFF, `%`, `<`,
  `\0`) einsetzen. Bei Office-Dateien werden zusätzlich **die einzelnen Teile im ZIP** beschädigt und XML-Attributwerte durch
  böse Werte ersetzt (riesige Zahlen, negative Werte, `../`, sehr lange Texte).
- **Bewertung:** Erlaubt sind nur zwei Ausgänge: die Datei wird gelesen, oder sie wird sauber mit `DocumentProcessingException`
  abgelehnt, jeweils innerhalb von 20 s. Alles andere (Absturz, fremde Ausnahme, Hänger) ist ein Befund.
- **Ergebnis:** ≈ 7.500 Lese- und ≈ 3.500 Bereinigungs-Fälle, **0 Befunde**. Die Office-Leser sind sehr streng: Die meisten
  Änderungen an XML-Werten werden schon beim Lesen als ungültig erkannt und sauber abgelehnt.

### 2.3 Input-Manipulation (`EvasionTests`, echte Pipeline mit KI-Modell)

10 getarnte Personendaten:
- E-Mail mit Null-Breite-Leerzeichen, weichem Trennzeichen oder Richtungszeichen
- IBAN mit geschützten Leerzeichen (wie aus Word) oder in breiten Zeichen
- Telefon mit schmalem geschütztem Leerzeichen oder weichen Trennzeichen
- Name mit Null-Breite-Verbinder, weichem Trennzeichen oder Wortverbinder

**Ergebnis: 10/10 geschützt** (nach E3). Zusätzlich gelangen unsichtbare Zeichen und Richtungs-Umkehr nicht in den
freigegebenen Text.

### 2.4 Token-Manipulation

Schon vorher abgedeckt (Phasen 6, 11, 13):
- gefälschte, vertauschte, fremde, beschädigte und abgeschnittene Platzhalter
- Platzhalter eines anderen Dokuments oder eines anderen Vaults
- Rolle ohne Berechtigung
- Platzhalter schon im Ausgangstext

**Neu:** feindliche KI-Antworten, mit denen jemand das Zurückwandeln lahmlegen will:
- 200.000 Beinahe-Platzhalter
- „Mascoro“ mit 2 Mio. Leerzeichen dahinter
- 100.000 Platzhalter-Anfänge ohne Ende

Alle drei werden in **unter 5 s** sauber abgelehnt (gemessen: < 40 ms), ohne Zeitüberschreitung der Mustersuche.

### 2.5 Vault-Angriffe mit Dateizugriff (`VaultFileAttackTests`)

- **Gezielt manipulierte Passwort-Parameter**, 7 Fälle:
  - zu wenige Durchläufe oder zu wenig Speicher (schneller raten)
  - Durchläufe = 2⁶³ (endlos rechnen)
  - 1 TiB Speicher (Absturz)
  - negativer Speicher
  - Salz 1 Byte
  - leere verpackte Schlüssel

  Alle werden **in unter 10 s** mit `VaultException` abgelehnt. Das andere Konto bleibt nutzbar.
- **500 zufällig beschädigte Vault-Dateien** (1–8 gekippte Bits), angemeldet über den echten Anmeldedienst der App: 431
  angemeldet (der Schaden traf ungenutzte Bereiche), 69 sauber abgelehnt, **0 Befunde**.
- **Geleertes Audit-Log** eines Konten-Vaults (Trigger entfernt, alle Zeilen gelöscht) gilt jetzt als **nicht intakt**
  (offener Punkt R3 aus Phase 13).

## 3. Befunde und Behebung

| Nr. | Befund | Schwere | Ursache | Behebung | Test |
|---|---|---|---|---|---|
| F1 | Manipulierte Durchlaufzahl (2⁶³) oder Speicherangabe (1 TiB) **legt die Anmeldung lahm oder beendet die App** (OutOfMemory) | hoch (Verfügbarkeit, D-02) | Obergrenzen fehlten; nur Untergrenzen waren geprüft | Obergrenzen `MaximumIterations = 256`, `MaximumMemoryBytes = 1 GiB` im Konstruktor erzwungen | `Argon2id_parameters_above_the_maximum_are_rejected`, `Tampered_password_derivation_parameters_are_refused_quickly` |
| F2 | Salz mit falscher Länge → **rohe `ArgumentException`** statt Vault-Meldung | mittel | Länge nicht vor der Ableitung geprüft | Salz (16 Byte) und verpackte Schlüssel (nicht leer) vorab geprüft | ebd. |
| F3 | Speicherangabe außerhalb des Zahlenbereichs → **`OverflowException`** | mittel | nicht abgefangen | in „Konto beschädigt oder manipuliert“ umgewandelt | ebd. |
| F4 | Kaputte letzte Audit-Zeile → **`InvalidCastException`** beim nächsten Eintrag | mittel | NULL-Wert in der Kette nicht erwartet | „Das Audit-Log ist beschädigt. Bitte eine Sicherung einspielen.“ | `Random_damage_to_the_file_never_crashes_the_sign_in` |
| F5 | Beschädigte Datei beim Anmelden → **`SqliteException` (Fehler 11 „malformed“)** | mittel | Datenbank-Fehler nicht umgewandelt | `SignInCoreAsync` wandelt SQLite-Fehler 11/26 in eine `VaultException` mit Hinweis auf die Wiederherstellung um | ebd. |
| F6 | Beschädigter **Verlauf** nach erfolgreicher Anmeldung → `SqliteException` aus dem Anmeldedienst | mittel | wie F5, aber erst beim Öffnen des Verlaufs | gleiche Umwandlung im `VaultAuthenticationService`; die Sitzung wird sicher geschlossen | ebd. |
| F7 | Getarnte Werte und Richtungs-Umkehr (Trojan Source) **landen unverändert im freigegebenen Text** | mittel (I-01) | unsichtbare Zeichen nicht entfernt | E3: Entfernen gleich nach dem Lesen | `Invisible_control_characters_are_removed_before_anything_else`, `EvasionTests` |
| R3 (Phase 13) | Leeres laufendes Audit-Log galt als intakt | mittel (T-03) | Kette ohne Einträge = gültig | Konten-Vault verlangt mindestens einen Eintrag (`requireEntries`) | `An_emptied_audit_log_of_an_account_vault_is_not_intact` |

**Kein Befund führte zu Datenabfluss oder Rechteausweitung.** F1 war der schwerste Befund: Wer die Vault-Datei verändern
kann, hätte die Anmeldung dauerhaft blockieren können. Daten verraten konnte er damit nicht.

## 4. Mutationsprüfung (16/16 erkannt)

Jede neue Schutzstelle wurde absichtlich kaputt gemacht. Die Tests mussten das jeweils bemerken:
- unsichtbare Zeichen bleiben stehen / falsche Zeichenklasse
- leeres Log gilt als intakt / Pflicht-Eintrag abgeschaltet
- Obergrenze für Durchläufe fehlt / Obergrenze für Speicher fehlt
- Salz wird nicht geprüft / Überlauf wird nicht abgefangen
- kaputtes Log-Ende wird weitergekettet
- Datenbank-Fehler bei und nach der Anmeldung werden roh weitergegeben (je 1)
- normal statt vertraulich kopiert
- Cloud erlaubt / Verlauf erlaubt / Mac-Markierung fehlt / Linux-Markierung falsch

Zusätzliche Gegenproben ohne Mutationsskript:
- Netzwerk-Bibliothek eingebaut → Offline-Test rot
- `new Random()` eingebaut → Build bricht ab

## 5. Prüf-Unterlagen (Teil B)

- `docs/compliance/compliance-matrix.md` enthält:
  - DSGVO, NIS2/§ 30 BSIG (10 Maßnahmen), ISO 27001 Anhang A / 27019, B3S WA / W 1060
  - jeweils: Anforderung → Mascoro leistet → Nachweis → Betreiber muss
  - eine Checkliste mit 10 Punkten vor dem Einsatz
  - ehrliche Grenzen
- `docs/compliance/dsfa-vorlage.md`: DSFA nach Art. 35 mit vorausgefüllten technischen Teilen (Ablauf, 9 Risiken mit Maßnahmen).
- Alle in der Matrix genannten Testklassen sind auf Existenz geprüft.

## 6. Risiken und offene Punkte

| Nr. | Punkt | Bewertung | Plan |
|---|---|---|---|
| O1 | **Keine Mehrfaktor-Anmeldung** (NIS2 § 30 Nr. 10) | mittel | Geräte-MFA als Betreiber-Maßnahme; MFA in Mascoro als Ausbau |
| O2 | **Datei-Leser ohne Sandbox** (Phase 4 R1); Fuzzing ohne Befund, aber Fremdbibliotheken bleiben ein Risiko | mittel | eigener Prozess für das Lesen (nach Phase 15) |
| O3 | **Richtlinien zentral verwalten** (Masterplan Phase 14 „PolicyService“, threat-model S-02/T-05) gibt es nicht | gering–mittel | Einstellungen sind pro Vault (Frist) oder fest im Code; Ausbau nach Phase 15 |
| O4 | Offline-Test prüft nur Mascoro-Bausteine, nicht Fremdbibliotheken (Avalonia, ONNX Runtime, PdfPig …) | gering | Diese haben keine bekannten Netzwerkfunktionen im genutzten Teil; Firewall-Regel für Mascoro im Betriebshandbuch (Phase 15) |
| O5 | Zwischenablage-Markierungen sind Bitten, kein Zwang (fremde Verlaufs-Werkzeuge) | gering | Leeren nach 60 s bleibt; Richtlinie „Win+V aus“ in der Checkliste |
| O6 | Bild-EXIF (Phase 4 R2) | gering | Mascoro gibt nur Text aus |
| O7 | Kein externer Penetrationstest | mittel | vor dem Produktiveinsatz empfohlen (Matrix §6) |
| O8 | macOS nicht selbst getestet (u. a. Zwischenablage-Markierung) | gering | GitHub Actions nach dem Upload (Phase 4 R10) |
| O9 | Regelwerks-Zuordnung nur sinngemäß (die Normtexte liegen nicht vor) | gering | Der Versorger ordnet mit seinem B3S-Exemplar zu |

## 7. Geänderte und neue Dateien

**Neu:**
- `tests/Mascoro.Infrastructure.Tests/Files/FuzzingTests.cs`
- `tests/Mascoro.Integration.Tests/EvasionTests.cs`, `OfflineGuaranteeTests.cs`
- `tests/Mascoro.Security.Tests/Vault/VaultFileAttackTests.cs`
- `tests/Mascoro.UI.Tests/SensitiveClipboardTests.cs`
- `src/Mascoro.UI/SensitiveClipboard.cs`
- `docs/compliance/compliance-matrix.md`, `docs/compliance/dsfa-vorlage.md`

**Geändert:**
- `AnonymizeDocumentUseCase` (unsichtbare Zeichen)
- `SqliteAuditLog` (`requireEntries`, kaputtes Ende)
- `SqliteVaultRepository.CreateAuditLog`
- `VaultAccounts` (Prüfungen, SQLite-Fehler, Pflicht-Eintrag)
- `VaultKeyDerivation` (Obergrenzen)
- `VaultAuthenticationService` (SQLite-Fehler)
- `IClipboardService.SetSensitiveTextAsync` (+ `MemoryClipboard`, `AvaloniaUiServices`)
- `DetokenizeViewModel`
- alle 6 `src/*.csproj` (`AnalysisModeSecurity=All`)
- 5 SQL-Hilfsmethoden (begründete CA2100-Ausnahme)
- Tests: `AnonymizeDocumentUseCaseTests`, `VaultAccountsTests`, `VaultKeyDerivationTests`, `TokenEngineTests`,
  `DetokenizeViewModelTests`, Test-Fakes
