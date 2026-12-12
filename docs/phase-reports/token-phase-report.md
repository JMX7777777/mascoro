# Abschlussbericht: TokenEngine (Platzhalter)

**Phase:** 6 · **Datum:** 2026-12-04 · **Status:** abgeschlossen (Windows + Linux geprüft)

Diese Phase ersetzt die in Phase 5 gefundenen Angaben durch signierte Platzhalter, legt die Zuordnung verschlüsselt im
Vault ab und wandelt die Antwort der KI wieder zurück.

```
Vorher:  Prüfer Petra Wennekamp maß 4,2 bar an Station GDRM Nordtor.
An KI:   Prüfer PV::0193…::kQ3xT9_vLm2Pq8RsZ0aB1w maß PV::0193…::Zp… an Station PV::0193…::4f…
Zurück:  (Antwort der KI mit Platzhaltern) → Originalwerte wieder eingesetzt, nur als Operator
```

---

## 1. Entscheidungen (von JMX bestätigt, 2026-12-04)

| Entscheidung | Doku vorher | Begründung |
|---|---|---|
| **Signatur 128 Bit, Base64Url** → 66 Zeichen je Platzhalter | 256 Bit, Base64 (88 Zeichen, mit `+ / =`) | KIs schreiben lange Zufallsketten oft fehlerhaft ab; `+ / =` werden von Markdown/URLs verändert. 2^128 Fälschungsversuche bleiben unerreichbar. |
| **Nur Operator** darf zurückwandeln | widersprüchlich (CLAUDE.md: Admin, Schnittstelle: Admin + Operator, Sicherheitskonzept: Operator) | Trennung von Zuständigkeiten: Der Admin verwaltet, sieht aber keine Originalwerte. CLAUDE.md korrigiert. |
| **Gleicher Wert im selben Dokument = gleicher Platzhalter**, in anderen Dokumenten nie | nicht geregelt | Die KI erkennt „dieselbe Person“; Dokumente bleiben unverknüpfbar. |
| **Dokumentbindung über Dokument-ID** + Prüfung beim Zurückwandeln | Dokumenthash im HMAC | Der Vault speichert die ID, nicht den Hash. `DetokenizeAsync` bekommt die Dokument-ID als Parameter. |

Weitere Festlegungen (technisch, ohne Abweichung vom Ziel):
- Rolle als feste Auswahl `UserRole` (Viewer/Operator/Admin) statt Freitext — ein Tippfehler wie „operator“ kann nicht
  versehentlich Rechte geben oder nehmen.
- Schlüssel `HKDF(Master Key, "token-mac")`, getrennt vom Verschlüsselungsschlüssel `"vault-enc"`.
- Code in `src/Mascoro.Security/Tokens/` (Kryptographie gehört nach Security; project-structure.md nannte Infrastructure).

## 2. Was gebaut wurde

| Datei | Aufgabe |
|---|---|
| `TokenSigner.cs` | HMAC-SHA256 über Dokument-ID, Platzhalter-ID, Typ, Originalwert; Prüfung in konstanter Zeit; Schlüssel wird beim Freigeben überschrieben |
| `TokenFormat.cs` | Format, Erkennung gültiger und beschädigter Platzhalter (auch klein geschrieben / mit Leerzeichen) |
| `TokenEngine.cs` | Ersetzen, Nachziehen übersehener Vorkommen, Zurückwandeln mit allen Prüfungen |
| `SqliteVaultRepository` | + `CreateTokenSigner()`, + `StoreTokensAsync` (alle Zuordnungen in **einer** Transaktion) |
| `UserRole` (Core) | Rollen des RBAC-Modells |

**Fail-Closed** — jeder dieser Fälle bricht ab, es gibt nie eine halbe Ausgabe:

| Beim Ersetzen | Beim Zurückwandeln |
|---|---|
| Fundstellen passen nicht zum Text (Position, Wert, Überlappung) | Rolle ist nicht Operator (Vault wird gar nicht gelesen) |
| Dokument enthält schon `PV::`-Platzhalter (Einschleusen) | Platzhalter gehört zu anderem Dokument |
| Vault-Fehler (nichts wird gespeichert — alles oder nichts) | Signatur oder Vault-Eintrag verändert |
| Abbruch durch Benutzer | Platzhalter unbekannt (gefälscht) |
| | Platzhalter beschädigt (abgeschnitten, umformatiert) |

Fehlermeldungen enthalten nie Originalwerte (Test).

## 3. Gefundene und behobene Lücken

- **Übersehene Wiederholungen:** Erkennt Phase 5 nur die erste Erwähnung („Herr Wennekamp … Rückruf an Wennekamp“),
  wäre die zweite im Klartext hinausgegangen. Jetzt werden weitere Vorkommen eines erkannten Werts mit ersetzt —
  nur als ganzes Wort und erst ab 4 Zeichen („Bauer“ ≠ „Bauernhof“, „4“ wird nicht überall ersetzt).
- **Halbe Vorgänge im Vault:** Zuerst wurde jede Zuordnung einzeln gespeichert; bei einem Absturz wären Reste
  geblieben. Jetzt eine Transaktion → alles oder nichts. Nebeneffekt: 2.000 Fundstellen in **0,05 s statt 3,6 s**.
- **Widerspruch in der Doku** zur Berechtigung (siehe §1) aufgelöst; `security-concept.md` §3.2 an die Umsetzung angepasst
  (Schlüssel-Label hieß dort „Mascoro-Token-MAC“, in §3.4 „token-mac“).
- **Eigener Fehler im Prüfwerkzeug:** Ein Testname versprach mehr, als der Test prüfte („Schlüssel unterscheidet sich
  vom Verschlüsselungsschlüssel“) → umbenannt; die Trennung ist nur per Code-Durchsicht belegt (siehe R6).

**Mutationsproben** (absichtlich eingebauter Fehler muss auffallen) — alle 12 erkannt:
Signatur nie geprüft, Typ nicht signiert, Dokumentbindung fehlt, Rolle nicht geprüft, beschädigte Platzhalter
ignoriert, eingeschleuste Platzhalter erlaubt, einzeln statt alles-oder-nichts gespeichert, kein Nachziehen,
Wortgrenze ignoriert, gleicher Wert bekommt neuen Platzhalter, Fundstellen nicht geprüft, unbekannte Platzhalter
stehen gelassen.

## 4. Verbleibende Risiken

| # | Risiko | Bewertung | Gegenmaßnahme |
|---|---|---|---|
| R1 | **KI verändert einen Platzhalter** → die ganze Antwort wird abgelehnt (fail-closed) | mittel — kein Datenleck, aber Ärger für den Benutzer | Kürzeres Format (§1); Wiederherstellung fehlender Platzhalter = RecoveryEngine (Masterplan „Wenn Tokens fehlen“, Phase 13); UI sollte erklären, welcher Platzhalter fehlt |
| R2 | Die Rolle wird vom Aufrufer **behauptet** — es gibt noch keine Anmeldung | hoch, solange keine Anmeldung existiert | Phase 11 (RBAC mit echter Anmeldung) |
| R3 | Werte unter 4 Zeichen („Kai“, „Flur 4“) werden nicht nachgezogen | niedrig–mittel | hängt an der Erkennung (Phase 5/8) |
| R4 | Nachziehen ersetzt auch gewöhnliche Wörter, wenn sie einem erkannten Wert gleichen (Station „Nord“ → jedes „Nord“) | niedrig — schadet nur der Lesbarkeit, nie dem Datenschutz | bei echten Dokumenten beobachten |
| R5 | Platzhalter verraten der KI Anzahl, Wiederholungen und über UUIDv7 den Verarbeitungszeitpunkt (Millisekunden) | niedrig | bewusst in Kauf genommen (Doku: zeitgeordnet) |
| R6 | Trennung Signatur-/Verschlüsselungsschlüssel ist nicht durch einen Test belegt (Schlüssel sind absichtlich nicht auslesbar) | niedrig | Code-Durchsicht; zwei verschiedene HKDF-Labels |
| R7 | Die KI sieht nicht, welche **Art** von Angabe ein Platzhalter ist (Person? Druck?) — Antworten können ungenauer werden | mittel (Qualität, nicht Sicherheit) | Vorschlag 1 |
| R8 | Löschen aller Zuordnungen **eines Dokuments** (DSGVO Art. 17) gibt es nur pro Platzhalter | mittel | Phase 11/13 |
| R9 | TokenEngine ist nicht im DI-Container (Vault-Passwort erst zur Laufzeit) | — (bewusst) | Pipeline Phase 10 |

## 5. Verbesserungsvorschläge

1. **Typ-Hinweis für die KI** (R7): z. B. `[Person: PV::…]` oder ein kurzer Satz im Prompt „Mascoro-Platzhalter stehen für
   …“ — verbessert die Antworten, ohne Daten preiszugeben. Entscheidung vor Phase 10 nötig.
2. In der Oberfläche (Phase 10) bei abgelehnter Antwort anzeigen, **welcher** Platzhalter beschädigt ist.
3. `DeleteDocumentAsync(documentId)` im Vault für DSGVO-Löschanfragen (R8).
4. Phase 12 (Sicherheitstests): Fuzzing der Platzhalter-Erkennung mit zufällig verstümmelten KI-Antworten.

## 6. Prüfnachweis

| Testprojekt | Tests | Windows | Linux (WSL) |
|---|---|---|---|
| Mascoro.Core.Tests | 52 | ✅ | ✅ |
| Mascoro.Security.Tests (neu: 43 Platzhalter + 3 Vault-Stapel) | 119 | ✅ | ✅ |
| Mascoro.Infrastructure.Tests | 150 | ✅ | ✅ |
| Mascoro.Presentation.Tests | 13 | ✅ | ✅ |
| Mascoro.UI.Tests | 8 | ✅ | ✅ |
| Mascoro.Integration.Tests (neu: Erkennung → Platzhalter → zurück, echter Vault) | 7 | ✅ | ✅ |
| Mascoro.UI.SmokeTests | 1 | ✅ | ✅ |
| **Summe** | **350** | ✅ | ✅ |

Build: 0 Fehler, 0 Warnungen. Großes Dokument (≈ 2 MB, 2.000 Namen je 3-mal): Ersetzen + Zurückwandeln 0,45 s.

**Masterplan-Abnahme „Manipulationsprüfung erfolgreich“:** erfüllt — veränderte Signatur, vertauschter Vault-Eintrag,
fremder Vault, fremdes Dokument und gefälschte Platzhalter werden erkannt und abgelehnt.
