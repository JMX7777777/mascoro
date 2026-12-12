# Abschlussbericht: Konten, Rollen, Zurückwandeln + Oberfläche

**Phase:** 11 · **Datum:** 2026-12-05 · **Status:** abgeschlossen (Windows + Linux geprüft, 758 Tests)

Bis Phase 10 gab es den Ablauf nur als Code, ohne Anmeldung und ohne Fenster. Jetzt meldet man sich mit einem eigenen Konto an.
Jede Rolle besitzt **nur die Schlüssel, die sie braucht**. Im Fenster kann man anonymisieren, nachschwärzen, kopieren und
KI-Antworten zurückwandeln. Den Verlauf sehen alle Rollen.

---

## 1. Entscheidungen (von JMX bestätigt, 2026-12-04/05)

| Frage | Entscheidung | Doku vorher |
|---|---|---|
| Oberfläche jetzt? | **Ja, mitbauen**: Anmelden, Datei wählen, Ergebnis kopieren, per Klick nachschwärzen, KI-Antwort einfügen → Original zurück | Phase 10 R1 offen |
| Anmeldung + Rollen | **Eigene Konten, Schlüssel-Trennung**: Name + eigenes Passwort; jede Rolle bekommt nur ihre Schlüssel; neuer Operator nur mit Admin **und** vorhandenem Operator (Vier-Augen) | ein Vault-Passwort für alle |
| Viewer | **Verlauf speichern**: freigegebene, anonymisierte Texte verschlüsselt im Vault; Viewer sehen den Verlauf, Operatoren wählen daraus das Dokument | „Viewer: tokenisierte Dokumente lesen“ |
| Automatische Sperre | **Nach 15 Minuten** ohne Eingabe: Schlüssel überschreiben, neu anmelden | nicht geregelt |
| Fehlversuche | **Wartezeit wächst**: ab dem 5. Fehlversuch in Folge 30 s, dann jeweils doppelt, höchstens 15 min | threat-model S-01: „Konto-Sperrung nach 5 Versuchen“ |
| Zwischenablage | **Nach 60 s leeren** — nur zurückgewandelten Originaltext, und nur wenn er noch dort steht | nicht geregelt |

Daraus folgende kleinere Abweichungen (hier dokumentiert, nicht gesondert gefragt):

| Abweichung | Grund |
|---|---|
| Rollentrennung **kryptographisch** statt „Row-Level Security über SQLite-Views“ (security-concept §7) | SQLite hat keine Benutzerrechte; wer die Datei hat, liest alle Views. Ohne Schlüssel hilft auch der Dateizugriff nichts. |
| Der Master Key wird beim Einrichten **nirgends gespeichert**, nur die Unterschlüssel je Konto | Sonst bräuchte man doch wieder ein Passwort, das alles öffnet. |
| Eigener Admin-Schlüssel „Kontenverwaltung“ (`HKDF("account-admin")`) | Aus der Abschlussprüfung: Admin und Viewer hatten sonst dieselben Schlüssel. Ein Viewer mit Dateizugriff hätte sich ein Admin-Konto bauen können (Test belegt jetzt das Gegenteil). |
| `VaultSession` (Phase 10) → `IUserSession`; Benutzer kommt aus der Anmeldung, nicht aus dem Auftrag | Niemand kann im Auftrag einen fremden Namen eintragen. |
| `SqliteVaultRepository.Create/Open` mit Master-Passwort nur noch `internal` (Tests, Werkzeuge) | Die App kennt nur noch Konten-Vaults. Es gibt noch keine echten Vaults, also auch keine Umstellung. |
| Audit-Ansicht kommt erst in Phase 12; die Navigation hat jetzt 4 rollenabhängige Bereiche statt der 6 Platzhalter aus Phase 3 | Platzhalter ohne Funktion wären irreführend. |

## 2. Schlüssel je Rolle (`src/Mascoro.Security/Vault/VaultKeySet.cs`, `VaultAccounts.cs`)

```
Einrichten: zufälliger Master Key → HKDF → 6 Unterschlüssel → Master Key wird vergessen
            Konto = Argon2id(eigenes Passwort, eigenes Salt) verschlüsselt NUR die Schlüssel seiner Rolle
            (AAD = Name + Rolle: Rolle umschreiben oder Pakete tauschen → Konto öffnet sich nicht mehr)

                       Originale  Platzhalter  Audit-Sig.  Audit-Verschl.  Verlauf  Konten
                       vault-enc  token-mac    audit-mac   audit-enc       history  account-admin
  Operator                 ✔          ✔            ✔            ✔            ✔         –
  Admin                    –          –            ✔            ✔            ✔         ✔
  Viewer                   –          –            ✔            ✔            ✔         –
```

- **Ein Admin kann technisch nicht zurückwandeln.** Ihm fehlt der Schlüssel, auch mit der Datei in der Hand und einem veränderten Programm.
  Er erfährt nicht einmal, ob es einen Platzhalter gibt.
- **Neuer Operator:** Der Admin legt ihn an, ein angemeldeter Operator gibt als Zeuge seine Schlüssel dazu (Vier-Augen). Ohne Zeugen → Ablehnung + Audit-Eintrag.
- Der letzte Admin und der letzte Operator lassen sich nicht löschen (ohne Operator wären alle Originalwerte verloren).
- **Anmelden:** Ein falsches Passwort und ein unbekannter Name sehen gleich aus und kosten gleich viel Rechenzeit.
  Fehlversuche werden gezählt, bei der nächsten Anmeldung angezeigt und ins Audit-Log geschrieben. Ab dem 5. Fehlversuch wächst die Wartezeit.
- **Abmelden/Sperre** überschreibt alle Schlüssel der Sitzung.

## 3. Verlauf (`src/Mascoro.Security/History/SqliteHistory.cs`)

Tabelle `history` in der Vault-Datei. Inhalt (Benutzer, Modus, Anzahl Platzhalter, Restrisiko, Text) verschlüsselt mit `HKDF("history-enc")`.
Dokument-ID und Zeitpunkt sind mitauthentifiziert: Vertauschen und Rückdatieren fallen auf. Es werden **nie Dateinamen** gespeichert und nie Originalwerte.
Die Pipeline schreibt erst in den Verlauf, dann den Audit-Eintrag. Scheitert der Audit-Eintrag, wird der Verlaufseintrag zurückgenommen.

## 4. Zurückwandeln (`src/Mascoro.Application/Anonymization/DetokenizeUseCase.cs`)

- Nur Operatoren (sonst `AccessDenied` im Audit-Log + Ablehnung).
- Das Dokument wird am ersten Platzhalter erkannt oder aus dem Verlauf gewählt. Alle Platzhalter müssen zum selben Dokument gehören und gültig signiert sein.
- Jede Rückwandlung kommt ins Audit-Log (`TokenRetrieved`, nur die Anzahl). Gefälschte, fremde oder beschädigte Platzhalter führen zum Abbruch und zu `TokenVerificationFailed`.
- Ohne Audit-Eintrag gibt es keinen Text.

## 5. Oberfläche (`src/Mascoro.Presentation/ViewModels/`, `src/Mascoro.UI/Views/`)

| Seite | Wer | Was |
|---|---|---|
| Ersteinrichtung | erster Start | ersten Admin + ersten Operator anlegen (Passwort wiederholen, ≥ 12 Zeichen) |
| Anmelden | alle | Fehlversuche seit der letzten Anmeldung werden angezeigt |
| Anonymisieren | Operator | Datei wählen, Modus, Ergebnis kopieren; bei Sperre: Vorschläge an-/abhaken, eigene Werte ergänzen, erneut prüfen. Gesperrter Text ist nie kopierbar |
| Zurückwandeln | Operator | KI-Antwort einfügen, Dokument automatisch oder aus dem Verlauf wählen; kopierter Originaltext verschwindet nach 60 s aus der Zwischenablage |
| Verlauf | alle | freigegebene Texte ansehen + kopieren |
| Konten / Mein Konto | Admin / alle | anlegen, löschen (nicht sich selbst), neuer Operator mit Bestätigung eines Operators; eigenes Passwort ändern |

Fehlermeldungen zeigt die Oberfläche nur, wenn sie garantiert keine persönlichen Daten enthalten (Mascoro- und Berechtigungsfehler).
Bei allen anderen Fehlern steht dort nur „Unerwarteter Fehler — Vorgang abgebrochen, nichts freigegeben“. Passwortfelder werden nach jedem Versuch geleert.

## 6. Tests

- `tests/Mascoro.Security.Tests/Vault/VaultAccountsTests.cs` (33): Einrichten, Anmelden, Schlüssel je Rolle, Vier-Augen, Löschen,
  Passwortwechsel, Fehlversuche, Audit. Dazu **6 Angriffe mit Dateizugriff**: Rolle umschreiben (auch Admin → Viewer), Pakete tauschen
  (auch zwischen gleichen Rollen), selbstgebautes Operator-Konto, Viewer baut sich ein Admin-Konto.
- `SignInThrottleTests.cs` (6): wachsende Wartezeit · `History/HistoryTests.cs` (8) · `Sessions/AuthenticationServiceTests.cs` (7)
- `tests/Mascoro.Core.Tests/Application/DetokenizeUseCaseTests.cs` (11) + 6 neue Testfälle in `AnonymizeDocumentUseCaseTests.cs` (Rollen, Verlauf)
- `tests/Mascoro.Presentation.Tests/` (55): Ersteinrichtung, Anmelden, Abmelden, automatische Sperre (auch die Sperre, die erst nach dem
  nächsten Anmelden ankommt), Navigation je Rolle, alle Seiten
- `tests/Mascoro.UI.Tests/MainWindowTests.cs` (8): echtes Fenster ohne Bildschirm mit echtem Konten-Vault
- `tests/Mascoro.Integration.Tests/PipelineEndToEndTests.cs`: echte Kette mit Konten; der Admin sieht den Verlauf, kann aber nicht zurückwandeln
- **Mutationsprüfung: 49 absichtlich eingebaute Fehler.** Im ersten Durchgang blieben 10 unbemerkt; daraufhin 10 Testlücken geschlossen.
  Eine Prüfung war überflüssig und wurde entfernt. Am Ende werden alle erkannt.
  Dabei aufgefallen: Admin und Viewer hatten dieselben Schlüssel → eigener Admin-Schlüssel (siehe §1).
- Gesamt: **758 Tests grün auf Windows (ARM64) und Linux (WSL Ubuntu 24.04, ARM64)**, 0 Warnungen.

## 7. Risiken und offene Punkte

| Nr. | Risiko | Bewertung | Umgang |
|---|---|---|---|
| R1 | **Alle Operator-Passwörter vergessen → Originalwerte für immer verloren** (so gewollt: niemand sonst hat den Schlüssel) | HOCH (Verfügbarkeit) | Letzter Operator nicht löschbar; Empfehlung: mindestens 2 Operatoren. Phase 13 (Wiederherstellung, Vier-Augen) muss das lösen. |
| R2 | Wer die Datei **schreiben** kann, kann Konten löschen, den Zähler für Fehlversuche zurücksetzen oder die ganze Datei löschen | MITTEL | Lesen und Fälschen verhindert die Verschlüsselung, Löschen nicht. Abhilfe: Dateirechte des Betriebssystems + Sicherung (Phase 13/15). |
| R3 | Passwörter liegen kurz als .NET-Zeichenketten im Speicher (lassen sich nicht überschreiben) | NIEDRIG | Alle UI-Frameworks haben das; Felder werden sofort geleert, Schlüssel selbst werden überschrieben. |
| R4 | Windows-Zwischenablage-Verlauf (Win+V) oder Cloud-Synchronisation kann Originaltext innerhalb der 60 s mitschneiden | MITTEL | Plattformübergreifend nicht abschaltbar. Hinweis im Fenster; Admins sollten den Verlauf per Gruppenrichtlinie abschalten (Phase 15: Installationshinweis). |
| R5 | Der **Verlauf hat keine Aufbewahrungsfrist** (DSGVO Art. 5 Abs. 1 e) | MITTEL | Enthält nur anonymisierte Texte. Frist + Löschen: Phase 12/13. |
| R6 | Viewer haben den Audit-Schlüssel (sie müssen ihre eigene Anmeldung protokollieren) und könnten das Audit-Log mit einem veränderten Programm lesen | NIEDRIG | Enthält keine Inhalte, nur Benutzernamen + Ereignisse. Bei Bedarf in Phase 12 trennen (nur anhängen ≠ lesen). |
| R7 | Die Meldung „Zu viele Fehlversuche“ verrät, dass es den Namen gibt | NIEDRIG | Nur nach 5 Fehlversuchen und nur lokal am Gerät. |
| R8 | Die automatische Sperre zählt nur Eingaben im Mascoro-Fenster | NIEDRIG | Gewollt: Arbeit in anderen Programmen hält Mascoro nicht offen. |
| R9 | `VaultBackup` (Phase 2) arbeitet noch mit Master-Passwort | MITTEL | Phase 13 stellt Sicherung/Wiederherstellung auf Konten um. |
| R10 | Konto löschen fragt nicht nach („Wirklich löschen?“) | NIEDRIG | Letzter Admin/Operator und das eigene Konto sind geschützt; Rückfrage in Phase 12. |
