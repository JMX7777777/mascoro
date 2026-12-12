# Phase 16 – Mascoro zweisprachig (Deutsch + Englisch)

**Auftrag (JMX, 2026-12-12):** „mache danach alles in Deutsch und Englisch!“ — Anlass: englische Startseite mit deutschen Bildschirmfotos wirkte widersprüchlich.

**Ziel:** Oberfläche, Meldungen, Markierungen, Bildschirmfotos, Handbücher, README und Webseite gibt es auf Deutsch **und** Englisch.
Deutsch bleibt die Hauptfassung (README.md, Webseite `/`); Englisch ist vollwertig (README.en.md, `/en/`, `docs/handbook/`).

**Regeln:** strenges TDD, alle Systeme (Windows + Linux lokal, macOS über GitHub), Fail-Closed unverändert, keine neuen Abhängigkeiten.

---

## Entscheidungen

| Frage | Entscheidung | Warum |
|---|---|---|
| Wie wird übersetzt? | `UiText.resx` bleibt Deutsch (neutrale Sprache), neu `UiText.en.resx` | .NET-Standard, Avalonia `x:Static` liest die aktuelle UI-Kultur |
| Welche Sprache beim Start? | `AppSettings.Language`: Automatisch / Deutsch / English. Automatisch = Systemsprache Deutsch → Deutsch, sonst Englisch | Wer kein Deutsch spricht, soll nicht erst Deutsch lesen müssen |
| Umschalten | Einstellungen → Aussehen → „Sprache“; gilt **sofort** (Hauptfenster wird mit derselben Sitzung neu aufgebaut) | Neustart wäre umständlich; die Sitzung (Anmeldung) bleibt |
| Meldungen aus dem Programmkern (Exceptions, deutsch) | Bleiben deutsch im Kern (Log, Tests); `UserMessages` übersetzt für die englische Oberfläche über eine Tabelle | Kern bleibt sprachneutral; keine Änderung an Sicherheitslogik |
| Markierungen im Text (`[Person 1 · K7Q2]`) | Bezeichnung folgt der Oberflächensprache beim Schützen (`[Address 1 · …]`); Zurückholen erkennt **beide** Sprachen | Englische Dokumente brauchen englische Markierungen; alte Texte bleiben lesbar |
| Branchenpakete | Mitgelieferte Pakete bekommen englische Namen/Beschreibungen/Bezeichnungen; eingespielte Pakete bleiben, wie sie sind | Pakete der Nutzer sind deren Inhalt |
| KRITIS-Bericht | bleibt Deutsch | deutsches Regelwerk (BSIG/KRITIS), Empfänger sind deutsche Behörden |
| Bildschirmfotos | je Sprache: `docs/handbuch/bilder/` (DE), `docs/handbook/images/` (EN) | Bilder passen zur Sprache des Textes |
| Handbücher | `docs/handbook/user.md`, `admin.md`, `installation.md`, `publishing.md` | vollständige Übersetzung |

## Schritte (je RED → GREEN → REFACTOR)

1. **Sprache wählen** — `AppLanguage` + `AppSettings.Language`, JSON-Speicher abwärtskompatibel, `LanguageChooser.Resolve(setting, systemCulture)`.
2. **Englische Texte** — `UiText.en.resx`; Test: jeder Schlüssel hat eine englische Fassung, gleiche Platzhalter `{0}`, keine Umlaute/deutschen Wörter;
   Verbotsliste auch englisch (token, vault, placeholder, anonymi…, operator, residual risk).
3. **Umschalten in der Oberfläche** — Auswahl in „Aussehen“, setzt Kultur, baut Fenster neu; Fenster-Rundgang je Rolle auf Englisch ohne deutsche Wörter.
4. **Kern-Meldungen** — `UserMessages` englisch; Test sammelt alle Meldungs-Literale aus `src/**` und verlangt eine Übersetzung.
5. **Markierungen** — englische Bezeichnungen, Scanner/Reparatur erkennen beide; Tests wie Format A.
6. **Pakete** — englische Felder für mitgelieferte Pakete.
7. **Bildschirmfotos + Medien** — Rundgang je Sprache, GIF/Vorschaubild je Sprache, `llms-full.txt` mit englischen Handbüchern.
8. **Handbücher EN + README/Webseite** — englische Bilder, Hinweis „UI is currently German“ entfällt (Test umstellen).
9. Abschluss: alle Tests Windows + Linux, Mutation, Bericht, Version **1.1.0**.
