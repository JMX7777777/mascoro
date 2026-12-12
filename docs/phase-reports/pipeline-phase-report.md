# Abschlussbericht: Anonymisierungs-Pipeline + Audit-Log

**Phase:** 10 · **Datum:** 2026-12-04 · **Status:** abgeschlossen (Windows + Linux geprüft, 643 Tests)

Bis Phase 9 gab es alle Bausteine einzeln. Jetzt gibt es **einen Ablauf**: Datei rein → anonymisierter Text raus
(oder eine begründete Sperre), und jeder Schritt steht fälschungssicher im Audit-Log.

---

## 1. Entscheidungen (von JMX bestätigt, 2026-12-04)

| Frage | Entscheidung | Doku vorher |
|---|---|---|
| Was passiert bei einer Sperre? | **Nachschwärzen**: Mascoro zeigt die gefundenen Stellen; auf Wunsch werden sie überall zusätzlich durch Platzhalter ersetzt, dann wird neu angegriffen. Eine Sperre lässt sich **nicht übergehen**. | nicht geregelt |
| Schutztiefe je Modus | **Jeder Modus schützt alles** (DSGVO + DVGW + KI). Die Modi unterscheiden sich nur im zulässigen Restrisiko (10 / 5 / 1 %). | security-concept §5: Standard nur DSGVO, Erweitert + Betriebsdaten, KRITIS + KI |
| Audit-Log | **Jetzt gebaut** (nicht erst Phase 12) | Schnittstelle ohne Umsetzung |
| Ausgabeform | **Text zum Kopieren** (alle 8 Formate gleich); Originalformat später | „FileEngine: Rekonstruktion“ |

Daraus folgende kleinere Abweichungen (hier dokumentiert, nicht gesondert gefragt):

| Abweichung | Grund |
|---|---|
| Der Angriffstest läuft in **jedem** Modus (Doku: „optional“ außer KRITIS) | Folgt aus „immer alles schützen“; kostet wenige Sekunden. |
| Reihenfolge: erst Platzhalter, **dann** Angriff (Doku: Angriff vor TokenEngine) | Angegriffen wird genau der Text, der hinausginge. Bei Sperre werden die Zuordnungen sofort wieder aus dem Vault gelöscht. |
| Audit-Log liegt **in der Vault-Datei** (Tabelle `audit`), Benutzer + Details zusätzlich verschlüsselt (neuer Schlüssel `HKDF("audit-enc")`) | Ein Passwort, eine Datei, eine Sicherung; Benutzerkennungen sind selbst personenbezogen. |
| `IAuditRepository.AppendAsync(ereignis, benutzer, dokument, details)` statt `AppendEntryAsync(fertiger Eintrag)` + `GetLastHashAsync` | Kette, Zeit und Signatur berechnet nur noch der Speicher selbst — kein Aufrufer kann sie falsch setzen. |
| MetaSanitizer ist nicht Teil der Text-Pipeline | Ausgegeben wird nur Text, Metadaten (Autor …) kommen darin nicht vor. Nötig wird er beim Originalformat. |
| Eigener Ergebnistyp `AnonymizationResult` (freigegeben/gesperrt) statt `ProcessingResult` | Eine Sperre ist kein Fehler, sondern ein Ergebnis mit Vorschlägen; Fehler bleiben Ausnahmen (Fail-Closed). |

## 2. Der Ablauf (`src/Mascoro.Application/Anonymization/AnonymizeDocumentUseCase.cs`)

1. **Text holen:** Dokument lesen (8 Formate); Bild oder PDF ohne Textebene → Texterkennung (Tesseract). Unbekanntes Format oder kein Text → Abbruch.
2. **Erkennen:** Regeln DSGVO → Regeln DVGW → KI (sieht die Funde der Regeln).
3. **Nachschwärzen** (falls gewünscht): jedes Vorkommen jedes gewählten Werts — auch in längeren Wörtern („Hellweg“ in „Hellwegstraße“) — wird zusätzlich geschützt. Bestehende Funde werden nie zerschnitten.
4. **Platzhalter setzen** (Zuordnungen verschlüsselt in den Vault).
5. **Angreifen** (27 Muster aus Phase 9) — genau den Text, der hinausginge.
6. **Restrisiko ≤ Grenze** → `AnonymizationReleased` (Text + Anzahl Platzhalter).
   **Sonst** → Zuordnungen löschen, `AnonymizationBlocked` mit lokaler Vorschau und Vorschlägen zum Nachschwärzen.

Vault, Platzhalter und Audit-Log existieren erst nach dem Entsperren — sie werden pro Aufruf als `VaultSession` übergeben;
der Ablauf selbst ist im DI-Container registriert.

**Fail-Closed:** Jeder Fehler und jeder Abbruch endet **ohne Text und ohne Zuordnungen** im Vault. Kann die Freigabe nicht
protokolliert werden, gibt es **keine** Freigabe.

**Audit-Log** (nur Zahlen, Muster-Ids, Kennungen — nie Inhalte, nie Dateinamen, nie Fehlermeldungen):

| Ereignis | Details (Beispiel) |
|---|---|
| `AttackSimulatorRun` | `Muster=27; Restrisiko=0,00 %; Befunde=-` |
| `DocumentProcessed` | `Modus=CriticalInfrastructure; Format=.txt; Platzhalter=7; Nachgeschwärzt=0; Restrisiko=0,00 %; Befunde=-; Dokumenthash=sha256:…` |
| `RiskThresholdExceeded` | `Modus=…; Restrisiko=22,40 %; Grenze=1 %; Befunde=BT-06,ST-04` |
| `DocumentRejected` | `Grund=Fehler; Fehler=DocumentProcessingException` bzw. `Grund=abgebrochen` |

## 3. Audit-Log (`src/Mascoro.Security/Audit/SqliteAuditLog.cs`)

- **Nur anhängen:** Datenbank-Trigger verbieten Ändern und Löschen.
- **Signiert und verkettet:** jede Zeile HMAC-SHA256 über Nummer, Kennung, Zeit, Ereignis, Dokument, Vorgänger-Hash, Benutzer, Details
  (Schlüssel `HKDF(Master Key, "audit-mac")`). Wer die Datei hat, aber nicht das Passwort, kann die Trigger löschen —
  aber keinen Eintrag unbemerkt ändern, entfernen, einfügen, vertauschen oder aus einem anderen Vault einspielen (getestet).
- **Verschlüsselt:** Benutzer + Details (AES-256-GCM, `HKDF(Master Key, "audit-enc")`).
- **Zeit läuft nie rückwärts** (auch wenn die Systemuhr zurückgestellt wird); parallele Schreiber ergeben eine gültige Kette.

## 4. Nebenbefunde → Nachbesserungen Phase 8/9 (mit Tests)

| Befund | Korrektur |
|---|---|
| Das KI-Modell las die Platzhalter `PV::01a2…` als Zeichensalat und stufte Nachbarwörter falsch ein („Leckrate“ als Organisation) — Ergebnisse schwankten von Lauf zu Lauf | Im Angriff liest die KI statt jedes Platzhalters das Wort „Platzhalter“ (mit Leerzeichen auf gleiche Länge, Positionen unverändert). Ergebnisse jetzt **stabil**. |
| Danach hielt das Modell Feldbezeichnungen vor Platzhaltern für Organisationen/Orte („IBAN:“, „Steuer-ID:“, „UTM“, „GIS“ …) | Diese Bezeichnungen und alle Wörter auf „-ID“ gelten als Fachbegriffe (gefunden in Katalog 1/3, **nicht** in Katalog 2). |

Messung Angriff über alle Kataloge (anonymisiert, dann angegriffen), vorher → nachher:

| | Phase 9 | Phase 10 |
|---|---|---|
| Fehlsperren Standard | 3 / 285 (schwankend) | **1 / 285** (stabil) |
| Fehlsperren KRITIS | 10–11 / 285 (schwankend) | **8 / 285** (stabil) — Ortsnamen, Uhrzeiten, „Finanzamt Essen-Süd“; per Nachschwärzen lösbar |
| Lecks bemerkt | 3 / 9 | 3 / 9 (unverändert, siehe Phase-9-Bericht R1) |

## 5. Tests

- `tests/Mascoro.Core.Tests/Application/AnonymizeDocumentUseCaseTests.cs` — 29 Tests mit Test-Engines: Reihenfolge, jeder Modus schützt alles,
  Sperre/Freigabe je Modus, Nachschwärzen (auch in Wörtern, nie zerschneidend), OCR-Weg, Fail-Closed an jedem Schritt, Abbruch, Audit ohne Klartext/Dateinamen
- `tests/Mascoro.Security.Tests/Audit/AuditLogTests.cs` — 16 Tests: Kette, Zeitraum, Uhr rückwärts, Wiederöffnen, 20 parallele Schreiber,
  Trigger, 5 Manipulationsarten, fremder Vault, Verschlüsselung, leerer Benutzer schreibt nichts
- `tests/Mascoro.Integration.Tests/PipelineEndToEndTests.cs` — echte Kette: Bericht raus → KI-Antwort zurück = Original; Szenario D gesperrt → nachgeschwärzt → frei;
  **echter Scan** (Phase-7-Testbild) → Texterkennung → frei nach Nachschwärzen; fehlende Datei protokolliert
- Mutationsprüfung: **24 absichtlich eingebaute Fehler, alle erkannt**. Dabei 2 überflüssige Prüfungen entfernt, 1 Testlücke geschlossen
  (abgelehnter Audit-Eintrag wurde vorher trotzdem gespeichert, wenn die Eingabeprüfung fehlte).
- Gesamt: **643 Tests grün auf Windows (ARM64) und Linux (WSL Ubuntu 24.04, ARM64)**, 0 Warnungen.

## 6. Risiken und offene Punkte

| Nr. | Risiko | Bewertung | Umgang |
|---|---|---|---|
| R1 | **Noch keine Oberfläche** für den Ablauf (Datei wählen, Ergebnis kopieren, Nachschwärzen anklicken). Der Phasenplan in CLAUDE.md hat keine eigene Phase für die Dokumentansicht. | HOCH (für Nutzbarkeit) | **Frage an JMX:** Dokumentansicht zusammen mit Phase 11 (Zurückwandeln braucht ohnehin eine Oberfläche)? |
| R2 | Gesperrte Vorschau enthält noch Klartext-Reste | MITTEL | Nur lokal. Die Oberfläche darf sie nie zum Kopieren anbieten, nur zum Markieren. |
| R3 | **Abschneiden der neuesten Audit-Einträge** fällt der Kette allein nicht auf; das Einspielen einer alten Vault-Sicherung setzt auch das Audit-Log zurück | MITTEL | Phase 12/13: letzten Hash + Anzahl extern festhalten (KRITIS-Bericht, Sicherungsprotokoll). |
| R4 | Audit-Log liegt im Vault → zum Lesen braucht man das Vault-Passwort; der Admin soll aber prüfen, nicht zurückwandeln | MITTEL | Phase 11 (RBAC): Lesen des Audit-Logs ohne Zurückwandel-Recht. |
| R5 | Nachschwärzen kann mehrere Runden brauchen; jede Runde liest die Datei neu (einige Sekunden) | NIEDRIG | Oberfläche zeigt Runde + Restrisiko. |
| R6 | Löschen der Zuordnungen nach Sperre geschieht einzeln; Stromausfall mittendrin hinterlässt verwaiste Zuordnungen | NIEDRIG | Kein Leck (kein Text hinaus). Aufräumen später (Phase 13). |
| R7 | Schlägt beim Protokollieren eines **Fehlers** auch das Audit-Log fehl, geht dieser Eintrag verloren | NIEDRIG | Der ursprüngliche Fehler wird trotzdem gemeldet, es gibt keinen Text. |
| R8 | Laufzeit: KI läuft zweimal (Erkennung + Angriff) | NIEDRIG | Nicht gesondert gemessen; Phase 8: 20 Seiten ≈ 6 s je Durchgang. |
