# Abschlussbericht: Sicherung, Wiederherstellung, Notfallschlüssel, Platzhalter-Reparatur, Aufbewahrungsfrist

**Phase:** 13 · **Datum:** 2026-12-05 · **Status:** abgeschlossen (Windows + Linux geprüft, 912 Tests)

Diese Phase macht Mascoro **ausfallsicher**:

1. **Sicherung:** Der Admin speichert den ganzen Vault als eine Datei, z. B. auf einem USB-Stick, der danach offline liegt (Air-Gap).
2. **Wiederherstellung mit vier Augen:** Ein Admin und ein Operator spielen die Sicherung gemeinsam ein. Das geht auch vom Anmeldebildschirm aus, wenn der Vault kaputt ist.
3. **Notfallschlüssel:** Er hilft, wenn kein Operator mehr sein Passwort weiß. Sonst wären alle Originalwerte verloren (offener Punkt aus Phase 11).
4. **Platzhalter-Reparatur:** KIs verändern Platzhalter manchmal, etwa durch Kleinbuchstaben, Leerzeichen, **fett** oder breite Zeichen. Mascoro erkennt sie trotzdem, aber nur wenn es sicher ist.
5. **Aufbewahrungsfrist des Verlaufs:** Standard 90 Tage, einstellbar. Ältere Einträge werden bei jeder Anmeldung gelöscht und das Löschen wird protokolliert (Entscheidung aus Phase 12).

JMX hat gesagt: „Was das beste ist, das entscheidet!“ Darum stehen alle Entscheidungen mit Begründung in §1.

---

## 1. Entscheidungen (selbst getroffen, begründet)

| Frage | Gewählt | Warum |
|---|---|---|
| Was heißt „Recovery Engine“? Der Masterplan meint fehlende Platzhalter wiederfinden, CLAUDE.md meint Vault-Backup/Restore. | **Beides**, getrennt: `IRecoveryEngine` = Sicherung/Wiederherstellung · `ITokenEngine.RepairPlaceholdersAsync` = Platzhalter-Reparatur | Beides wird gebraucht. Es sind verschiedene Aufgaben, also gehören sie in verschiedene Bausteine. |
| Platzhalter, die die KI **ganz weggelassen** hat | werden **nicht** geraten | Raten (z. B. per Ähnlichkeit) könnte den **falschen** Originalwert einsetzen. Das ist schlimmer als eine Lücke, die der Mensch sieht. Fail-Closed. |
| Wann gilt ein veränderter Platzhalter als „sicher erkannt“? | Die UUID muss im Vault stehen. Die Signatur muss ganz übereinstimmen (Groß/klein egal) oder bei einer abgeschnittenen Signatur mindestens 16 Zeichen exakt. Danach prüft das normale Zurückwandeln HMAC und Dokument noch einmal. | Ab 16 Zeichen (96 Bit) ist ein Zufallstreffer ausgeschlossen. Ersetzt wird immer durch den **gespeicherten** Platzhalter, nie durch den Text der KI. |
| Wer darf sichern? | nur Admin, mit erneuter Passworteingabe | Der Admin verwaltet den Betrieb. Die Sicherung bleibt verschlüsselt, der Admin kann darin keine Originale lesen. |
| Wer darf wiederherstellen? | **zwei verschiedene Personen**: ein Admin und ein Operator, angemeldet **an der Sicherung** (mit den damals gültigen Passwörtern) | Vier-Augen-Prinzip aus security-concept §6. Die Anmeldung an der Sicherung beweist, dass die Datei echt und vollständig entschlüsselbar ist. |
| Was wird vor dem Einspielen geprüft? | Originalwerte (Integrität), Audit-Kette, Audit-Log nicht leer, Verlauf lesbar. Erst danach wird ersetzt. | Eine manipulierte oder kaputte Sicherung darf den funktionierenden Vault nicht ersetzen. |
| Was passiert mit dem alten Vault? | bleibt als `vault.db.pre-restore-<Zeit>` daneben liegen. Ersetzt wird in einem Schritt (`File.Replace`). | Nichts geht still verloren. Ein Fehler mittendrin hinterlässt nie einen halben Vault. |
| Wie wird die Wiederherstellung nachgewiesen? | zwei Einträge `VaultRestored` (Admin + Operator) im wiederhergestellten Vault, mit Stand und SHA-256 der Sicherung | Das Audit-Log zeigt danach, wer wann welchen Stand eingespielt hat. |
| Notfallschlüssel | Zufallsschlüssel R verpackt die Operator-Schlüssel. Er wird in **zwei Teile** zerlegt (Teil 2 = R xor Teil 1) und angezeigt, nie gespeichert. Erstellen: Admin + Operator als Zeuge. Benutzen: Admin + beide Teile, das ergibt ein **neues Operator-Konto**. | Ein Teil allein verrät nichts (wie ein One-Time-Pad). Die Teile gehören zwei Personen (z. B. Geschäftsführung und IT-Leitung). Ein neuer Schlüssel macht den alten wertlos. |
| Abtippfehler im Notfallschlüssel | Base32 (keine 0/O/1/I-Verwechslung), Gruppen zu 5 Zeichen, Prüfsumme je Teil. Die Meldung nennt den betroffenen Teil. | Die Teile liegen auf Papier. Ein Tippfehler soll sofort auffallen und nicht als „falscher Schlüssel“ verwirren. |
| Frist des Verlaufs | Standard 90 Tage, einstellbar 1–3650, nur Admin. Gelöscht wird bei jeder Anmeldung und sofort nach dem Ändern. Löschen und Ändern werden protokolliert. | DSGVO Art. 5 (Speicherbegrenzung). Ein ungültiger gespeicherter Wert fällt auf 90 Tage zurück. So kann eine kaputte Einstellung nie „alles löschen“ oder „ewig aufbewahren“ bewirken. |
| Audit-Log und Frist | Das Audit-Log wird **nie** gelöscht | Entscheidung aus Phase 12: Es ist der Nachweis. |
| Dateidialog für Sicherungen | lokaler Pfad (temporäre Datei daneben, prüfen, umbenennen). Ohne lokalen Pfad wird abgelehnt. | Eine Sicherung darf nie halb geschrieben sein. Unter Linux/macOS bekommt sie die Rechte 600 (nur der Besitzer darf sie lesen). |

## 2. Was gebaut wurde

| Datei | Inhalt |
|---|---|
| `src/Mascoro.Core/Engines/IRecoveryEngine.cs`, `Core/Domain/Credential.cs` | Schnittstelle neu: `CreateBackupAsync(pfad, admin)`, `VerifyBackupAsync`/`RestoreAsync(pfad, admin, operator)` → `BackupReceipt` (Stand, SHA-256, Anzahl Token/Konten/Einträge, Kette intakt). `Credential.ToString()` verbirgt das Passwort. |
| `src/Mascoro.Security/Recovery/VaultRecoveryEngine.cs` | Sicherung über die SQLite-Online-Sicherung (auch während Mascoro läuft), Prüfung an der Kopie, Prüfsumme, Verschieben ohne Überschreiben. Wiederherstellung wie in §1. |
| `src/Mascoro.Security/Vault/RecoveryKey.cs` + `VaultAccounts.cs` | Notfallschlüssel: erstellen, Stand anzeigen, damit einen Operator anlegen. Tabelle `recovery_key`. Ereignisse `RecoveryKeyCreated` (25) und `RecoveryKeyUsed` (26). |
| `src/Mascoro.Security/Tokens/TokenRepair.cs` + `TokenEngine.cs` | Platzhalter-Reparatur, ein eigener Durchlauf über den Text (kein Regex, kein Rückwärtssuchen, Fenster 240 Zeichen) |
| `src/Mascoro.Security/Vault/SqliteVaultRepository.cs` | `FindTokenValueAsync(uuid)`: sucht den gespeicherten Platzhalter. Braucht den Originale-Schlüssel, also nur Operator. |
| `src/Mascoro.Application/Anonymization/DetokenizeUseCase.cs` | repariert vor dem Zurückwandeln. Audit: `Platzhalter=n; Repariert=r` |
| `src/Mascoro.Application/History/HistoryRetentionUseCase.cs`, `Security/History/SqliteHistory.cs` | Frist lesen/ändern/anwenden, Ereignis `HistoryPurged` (55). `VaultAuthenticationService` löscht bei jeder Anmeldung. |
| `src/Mascoro.Presentation/ViewModels/RecoveryViewModel.cs` | Seite „Sicherung & Notfall“ (nur Admin) und `RestoreViewModel` (auch vom Anmelde-/Einrichtungsbildschirm). Passwörter werden nach jeder Aktion geleert. |
| `src/Mascoro.UI/Views/RecoveryView.axaml`, `RestoreView.axaml`, `UiServices.cs` | Oberfläche, Dateidialoge für `*.mascoro-backup`. Links „Aus Sicherung wiederherstellen …“ beim Anmelden und bei der Ersteinrichtung. |
| DI | `AddMascoroSecurity()` registriert `IRecoveryEngine`, `AddMascoroApplication()` registriert `IHistoryRetentionUseCase` |

## 3. Tests (96 neue, insgesamt 912 — Windows und Linux grün)

| Bereich | Tests | Wichtigste Fälle |
|---|---|---|
| Sicherung/Wiederherstellung (`Security.Tests/Recovery`) | 24 | Sicherung während Mascoro läuft · nur Admin · kein Überschreiben · Rechte 600 (Linux) · gleiche Person zweimal (auch mit anderer Schreibweise) · falsche Rollen (2 Admins, Viewer statt Admin/Operator, vertauscht) · Passwort der Sicherung zählt · **manipulierte Originale / Audit-Kette / geleertes Audit-Log → abgelehnt, Vault unverändert** · alter Vault bleibt liegen · zwei `VaultRestored`-Einträge |
| Notfallschlüssel (`Security.Tests/Vault`) | 14 | ein Teil allein nutzlos · Tippfehler erkannt (Prüfsumme) · neuer Schlüssel macht alten wertlos · nur Admin · Zeuge muss Operator **desselben** Vaults sein (Admin oder fremder Operator → abgelehnt) · **geänderter Zeitpunkt in der Datei fällt auf** |
| Platzhalter-Reparatur (`Security.Tests/Tokens`) | 12 + 2 | unabhängiger Katalog mit 16 Arten, wie KIs Platzhalter verändern · nie raten · fremde UUID / falsche Signatur (auch gekürzt) bleiben stehen · an ein Wort geklebt → wie Phase 6 kein Platzhalter · ohne Operator-Schlüssel kein Nachsehen |
| Aufbewahrungsfrist | 16 | Grenze genau am Stichtag · ungültige gespeicherte Werte (0, int.Max) → 90 · nur Admin · Löschen bei Anmeldung + protokolliert |
| Oberfläche | 17 Seite + 4 App/Navigation/Zurückwandeln + 1 echtes Fenster | Sicherung mit Passwortbestätigung · Prüfsumme sichtbar · Einspielen nur mit Häkchen · Notfallschlüssel nur einmal sichtbar · **echter Ablauf im Fenster: sichern → abmelden → zu zweit einspielen → Anmeldung** |

**Mutationsprüfung:** 45 absichtlich eingebaute Fehler im neuen Code. **44 werden von den Tests gefunden.**
Im ersten Durchlauf überlebten 6. Daraus wurden neue Tests: Viewer statt Admin beim Einspielen, Admin oder fremder Operator als
Zeuge, gefälschte gekürzte Signatur, Platzhalter an ein Wort geklebt, gleiche Person mit eigener Meldung.
**Echte Lücke dabei gefunden:** Für die Zeugenprüfung beim Notfallschlüssel gab es keinen Test. Der Code war richtig, aber ungeschützt.
Der verbleibende Überlebende ist `File.Move(…, overwrite: false)` beim Sichern. Das ist eine zweite Sicherung gegen einen
Wettlauf: Ein anderes Programm legt genau zwischen Prüfung und Verschieben dieselbe Datei an. Im Test lässt sich das nicht zuverlässig nachstellen.

**Messung Platzhalter-Reparatur** (Katalog mit 16 Veränderungsarten, vor dem Code geschrieben):
**93,8 % insgesamt, 100 % überall dort, wo die KI die Information erhalten hat.** Nicht repariert wird nur die stark gekürzte Form
`PV::0193…`, und das mit Absicht: Daraus lässt sich der Platzhalter nicht sicher bestimmen.
**Das Masterplan-Ziel „> 95 %“ ist damit streng genommen nicht erreicht.** Es wäre nur durch Raten erreichbar, und Raten widerspricht Fail-Closed (§1).

## 4. Gefundene und behobene Fehler

| Fehler | Behoben |
|---|---|
| Ein **geleertes Audit-Log** galt als „Kette intakt“ (eine leere Kette ist formal unversehrt). Eine Sicherung, deren Log jemand gelöscht hat, wäre eingespielt worden. | Die Wiederherstellung lehnt ein leeres Log ab, denn jeder echte Vault beginnt mit „Vault eingerichtet“. Dafür gibt es einen eigenen Test. |
| Bestätigungen (Zeuge, Anmeldung an der Sicherung) wären als normale „Anmeldung“ ins Audit-Log gelaufen und hätten die Statistik verfälscht. | eigener interner Anmeldeweg ohne Anmelde-Eintrag (Mutation geprüft) |
| Im Bericht stand schon „Zeuge muss Operator desselben Vaults sein“, aber es gab keinen Test dafür (Mutationsprüfung) | 2 Tests ergänzt |
| Warnung CS8602 in einem Phase-12-Test | behoben, Projektmappe wieder 0 Warnungen |

## 5. Risiken und Lücken (ehrlich)

| # | Risiko | Bewertung | Umgang |
|---|---|---|---|
| R1 | Zum Einspielen braucht es das Passwort eines **Operators der Sicherung**. Sind Vault und alle damaligen Operator-Passwörter weg, ist die Sicherung nutzlos, auch mit Notfallschlüssel (der hilft nur am laufenden Vault). | MITTEL | Anleitung: nach Passwortwechseln neu sichern und den Notfallschlüssel vor der Sicherung erstellen. Später möglich: Wiederherstellung mit Admin + Notfallschlüssel. |
| R2 | Beim **Sichern** kann der Admin die Originalwerte nicht prüfen (er besitzt den Schlüssel nicht). Geprüft werden sie beim Einspielen. | NIEDRIG | „Sicherung prüfen“ (mit Operator) gleich nach dem Sichern empfehlen (Oberfläche bietet es an). |
| R3 | Das **laufende** Audit-Log meldet ein leeres Log weiter als „intakt“. | NIEDRIG | Der Prüfanker im KRITIS-Bericht (Phase 12) erkennt es. Die Wiederherstellung prüft selbst. Auf die Liste für Phase 14. |
| R4 | Die Sicherung enthält die **damaligen** Passwörter. Ein später gesperrter Mitarbeiter mit altem Passwort und alter Sicherung könnte sich daran anmelden. | MITTEL | Vier-Augen hilft nur, wenn nicht beide Personen weg sind. Sicherungen offline und unter Verschluss halten, alte Sicherungen vernichten. Im Betriebshandbuch (Phase 15) festhalten. |
| R5 | Die Teile des Notfallschlüssels liegen auf Papier. Wer **beide** Teile und ein Admin-Passwort hat, kann einen Operator anlegen und alles zurückwandeln. | MITTEL (gewollt) | getrennte Verwahrung durch zwei Personen. Erstellen und Benutzen werden protokolliert und stehen im Audit-Log. |
| R6 | Gelöschte Verlaufseinträge: Die Datei überschreibt sie (`secure_delete`), aber ältere **Sicherungen** enthalten sie weiter. | NIEDRIG | DSGVO: Sicherungen haben eigene Löschfristen, das gehört ins Betriebshandbuch. |
| R7 | Platzhalter-Reparatur: Eine KI könnte einen echten Platzhalter **aus einem anderen Dokument** einschleusen. | NIEDRIG | Das Zurückwandeln prüft danach die Dokumentbindung (Phase 6), solche Platzhalter werden abgelehnt und protokolliert. |
| R8 | macOS nicht getestet (nur Windows + Linux ARM64) | wie bisher | GitHub Actions nach dem Upload |

## 6. Offen für spätere Phasen

- Phase 14: Sicherheitstests über das ganze Programm, dazu R3 (leeres Log im laufenden Vault) und R1 (Wiederherstellung mit Notfallschlüssel?)
- Phase 15: Betriebshandbuch mit Sicherungs-Routine, Verwahrung der Schlüsselteile und Löschfristen für Sicherungen (R4, R5, R6)
- KRITIS-Bericht: Kennzahl „reparierte Platzhalter“ (das Audit-Detail `Repariert=` wird schon geschrieben)
