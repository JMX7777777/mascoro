# Abschlussbericht: Audit-Log-Ansicht + KRITIS-Bericht

**Phase:** 12 · **Datum:** 2026-12-05 · **Status:** abgeschlossen (Windows + Linux geprüft, 816 Tests)

Bisher wurde das Audit-Log nur geschrieben. Jetzt kann man es in der App **lesen**, als **CSV exportieren** und daraus einen
**KRITIS-Bericht** erstellen. Der Bericht ist eine HTML-Datei mit Kennzahlen, ohne Namen und ohne Inhalte. Er enthält einen
**Prüfanker**. Damit fällt auf, wenn jemand die neuesten Einträge abschneidet. Das war die bekannte Lücke aus Phase 10.

JMX hat geschlafen, während diese Phase gebaut wurde. Darum gab es keine Rückfragen. Alle Entscheidungen stehen in §1, die offenen Fragen in §6.

---

## 1. Entscheidungen (selbst getroffen, leicht änderbar — bitte prüfen)

| Frage | Gewählt | Warum |
|---|---|---|
| Wer sieht was? | **Admin:** alle Einträge, CSV, KRITIS-Bericht · **Operator:** nur die eigenen Einträge („Mein Protokoll“), CSV der eigenen · **Viewer:** nichts | So steht es in security-concept §7 („Operator: eigene Audit-Einträge“). Der Viewer soll nur Ergebnisse sehen. |
| Format des Berichts | **HTML-Datei**, im Browser als PDF druckbar | Läuft auf allen Systemen ohne zusätzliches PDF-Paket. Ein echtes PDF ist eine Frage an JMX. |
| Inhalt des Berichts | nur Kennzahlen: Freigaben/Sperren je Modus, Restrisiko (Mittel/Max), sperrende Angriffsmuster, Rückwandlungen, gefälschte Platzhalter, Anmeldungen, Fehlversuche, verweigerte Zugriffe, Sperren, Kontoänderungen | Den Bericht kann man an Prüfer weitergeben (Datensparsamkeit). Namen stehen nur im CSV. |
| Gegen Abschneiden | **Prüfanker** `MASCORO-ANKER-1-<Anzahl>-<Hash>` steht in jedem Bericht und wird beim nächsten Bericht eingefügt und geprüft | Was nur in Mascoro gespeichert ist, kann ein Angreifer mit Dateizugriff mit zurückdrehen. Der Anker liegt **außerhalb**. |
| Zeitraum | ganze Tage in Ortszeit, Standard: letzte 30 Tage | Das ist für Menschen verständlich. |
| CSV | UTF-8 mit BOM, `;`-getrennt, Zellen mit Formel-Anfängen (`= + - @`) werden entschärft | Excel öffnet die Datei mit Umlauten. Schutz gegen CSV-Injection über präparierte Benutzernamen. |
| Protokoll vom Protokoll | Lesen ablehnen, CSV-Export und Bericht stehen selbst im Audit-Log | Nachweis, wer Daten herausgegeben hat. |

## 2. Was gebaut wurde

| Datei | Inhalt |
|---|---|
| `src/Mascoro.Application/Audit/AuditLogUseCase.cs` | `IAuditLogUseCase`: lesen je Rolle, CSV, `AuditAnchor` (Format, Lesen), `CheckAnchorAsync` (nur Admin) |
| `src/Mascoro.Application/Audit/KritisReport.cs` | `IKritisReportUseCase`: zählt die Einträge des Zeitraums aus (Format „Schlüssel=Wert; …“ der Abläufe aus Phase 10/11) |
| `src/Mascoro.Application/Audit/KritisReportHtml.cs` | Bericht als eigenständige HTML-Datei (eigene Maskierung: Umlaute bleiben lesbar, `<>&"'` werden ersetzt) |
| `src/Mascoro.Application/Common/AuditEntry.cs` | neue Ereignisse `AuditExported`, `ComplianceReportCreated` |
| `src/Mascoro.Presentation/ViewModels/AuditViewModel.cs` | Audit-Seite: Zeitraum, Liste (neueste zuerst, Ereignisse auf Deutsch), Kettenstatus, CSV, Bericht + Anker |
| `src/Mascoro.Presentation/Services.cs` | `IFileDialogService.SaveTextAsync` |
| `src/Mascoro.UI/UiServices.cs` | Speichern über den System-Dialog, geschrieben über den Datenstrom des Dialogs (funktioniert auch in der macOS-Sandbox und mit Flatpak-Portalen) |
| `src/Mascoro.UI/Views/AuditView.axaml` | Datumsauswahl, Kettenstatus grün/rot, Berichtsbereich nur für Admin |
| Navigation | Admin: Verlauf · **Audit & KRITIS-Bericht** · Konten — Operator: … · Verlauf · **Mein Protokoll** · Mein Konto — Viewer unverändert |

## 3. Tests (58 neue, insgesamt 816 — Windows und Linux grün)

| Datei | Tests | Prüft |
|---|---|---|
| `tests/Mascoro.Core.Tests/Application/AuditLogUseCaseTests.cs` | 24 | Rollen, Zeitraum, CSV + Injection, Anker (Format, Abschneiden, Umschreiben, zu lang, 0), Zufallseingaben (20 000) |
| `tests/Mascoro.Core.Tests/Application/KritisReportTests.cs` | 10 | Kennzahlen aus **echten** Abläufen (Anonymisieren, Sperren, Zurückwandeln), nur Admin, HTML ohne Namen, Warnungen, feindliche/kaputte Details (2 000 Zufallseinträge) |
| `tests/Mascoro.Security.Tests/Sessions/AuditAnchorTests.cs` | 3 | **echter Vault:** Mit Dateizugriff die neuesten Einträge löschen → Kette bleibt stimmig, der Anker schlägt an |
| `tests/Mascoro.Presentation.Tests/AuditViewModelTests.cs` (16) + `ShellViewModelTests.cs` (2) | 18 | Seite, Zeitraum, Speichern/Abbruch, Anker-Meldungen, Navigation je Rolle |
| `tests/Mascoro.UI.Tests/MainWindowTests.cs` | 2 | echtes Fenster mit echtem Vault: Admin sieht Log + Berichtsbereich, Operator nur Eigenes ohne Bericht |
| `tests/Mascoro.Integration.Tests/DiContainerTests.cs` | 1 | Registrierung |

Die drei Tests mit echtem Vault und die Zufallsproben liefen sofort grün, weil die Logik schon stand. Es sind Bestätigungstests, kein TDD im engen Sinn.

**Mutationsprüfung:** 38 absichtlich eingebaute Fehler. Im ersten Lauf blieben 4 unbemerkt:
- Anker mit Anzahl 0
- Platzhalter gezählt statt summiert
- Passwortwechsel nicht als Kontoänderung gezählt
- „Befunde=-“ als Muster gezählt

Alle 4 sind jetzt durch neue Tests abgedeckt. Drei Mutationen ließen sich im ersten Lauf nicht kompilieren. Zwei davon habe ich umformuliert, und sie werden jetzt erkannt. Die dritte („Zeit nicht aus Uhr“) verhindert der Compiler selbst. **Ergebnis: alle erkannt.**

## 4. Gefundene und behobene Fehler

| Fund | Behebung |
|---|---|
| `WebUtility.HtmlEncode` machte aus Umlauten Zahlen-Codes (`H&#246;chstes`) | eigene Maskierung nur für `& < > " '` |
| Ein Anker mit Anzahl 0 wäre beim Prüfen abgestürzt (Index −1) | Parser lehnt 0 ab (Mutation + Test) |

## 5. Risiken

| # | Risiko | Bewertung / Gegenmaßnahme |
|---|---|---|
| R1 | Der Prüfanker schützt nur, wenn der Admin den Bericht **außerhalb** ablegt und den Anker beim nächsten Mal **einfügt** | Prozessfrage → Administratorhandbuch (Phase 15). Die App erinnert im Bericht und auf der Seite daran. |
| R2 | Was zwischen zwei Berichten am Ende abgeschnitten wird, bevor es einen Anker gibt, bleibt unentdeckt | Grundsätzliche Grenze ohne externen Zeitstempeldienst. Häufigere Berichte verkleinern das Fenster. |
| R3 | Das CSV enthält Benutzernamen (personenbezogene Daten der Mitarbeitenden) | Hinweis beim Export: „nur intern weitergeben“. Der Bericht selbst ist namensfrei (Test). |
| R4 | Bericht und Ansicht lesen und entschlüsseln jedes Mal das **ganze** Log (Anker + Kettenprüfung) | **Nicht gemessen.** Bei sehr großen Logs (Jahre) kann es langsam werden. Später eine schnelle Abfrage „Anzahl + letzter Hash“ ergänzen. |
| R5 | Die Kennzahlen hängen vom Textformat der Audit-Details ab | Die Tests erzeugen die Einträge über die echten Abläufe. Eine Formatänderung fällt sofort auf. |
| R6 | HTML statt PDF | Druck als PDF über den Browser. Ein echtes PDF wäre ein weiteres Paket (Frage 2). |

## 6. Fragen an JMX → entschieden (2026-12-05)

JMX: „Was das beste ist, das entscheidet!“ Darum hier die Entscheidungen mit Begründung:

| # | Frage | Entscheidung | Warum |
|---|---|---|---|
| 1 | Eigene Runde Sicherheitstests? | **Ja, als erster Teil von Phase 14** (DVGW-Zertifizierungs-Vorbereitung): Fuzzing der Datei-Leser, Manipulation am Vault, Angriffe auf Rollen und Sitzungen, über das ganze Programm | Eine Zertifizierung verlangt genau diese Nachweise. Gleich am Anfang von Phase 14 bleibt Zeit, Funde vor dem Installer (Phase 15) zu beheben. |
| 2 | Echtes PDF? | **Nein, HTML bleibt** („im Browser als PDF drucken“) | QuestPDF ist nur für Firmen unter 1 Mio. $ Jahresumsatz kostenlos. Stadtwerke und KRITIS-Betreiber liegen darüber und bräuchten eine Lizenz. Dazu kämen Grafik-Bibliotheken je Betriebssystem. HTML läuft überall und ist offline prüfbar. |
| 3 | Rollen beim Audit-Log | **Bleibt so:** Admin alles, Operator nur Eigenes, Viewer nichts | Entspricht security-concept §7 und dem Prinzip der geringsten Rechte. |
| 4 | Aufbewahrungsfrist | **Audit-Log:** wird nie gelöscht, es gibt keine Löschfunktion (Hash-Kette, Nachweis, enthält keine Dokumentinhalte). **Verlauf:** Admin stellt eine Frist ein, Standard **90 Tage**. Ältere Einträge löscht Mascoro automatisch, und jede Löschung steht im Audit-Log. Wird in **Phase 13** gebaut. | Der Verlauf enthält anonymisierte Texte mit möglichem Restrisiko. DSGVO Art. 5 (1) e verlangt Speicherbegrenzung. Das Audit-Log dagegen ist der Nachweis selbst. Löschen würde die Kette brechen und Manipulation ermöglichen. |
