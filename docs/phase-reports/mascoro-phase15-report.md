# Phase 15 — Mascoro: Umbenennung, Design, Lernen, Branchenpakete, Installer, Handbücher, GitHub-Auftritt

Stand: 2026-12-12. Spec: `docs/superpowers/specs/2026-12-05-mascoro-phase15-design.md`, Pläne `docs/superpowers/plans/2026-12-*-mascoro-15*.md`.
Dieser Bericht ist zugleich die **Abschlussprüfung nach Masterplan** (Sicherheit, Datenschutz, Architektur, Risiken) für das ganze Projekt.

## 1. Was Phase 15 gebracht hat

| Teil | Inhalt | Tests (Windows + Linux) | Mutation |
|---|---|---|---|
| 15a Umbenennung | neuer Name **Mascoro**, Namensräume, Datenordner, Sicherung `*.mascoro-backup`; `PublishReadinessTests` | 970 | – |
| 15b Markierungen | `[Person 1 · K7Q2]` statt `PV::…`; Code je Dokument, Scanner für veränderte Formen, nie raten | 1013 | 19/20 (1 gleichwertig) |
| 15c Design | 3 Stile + Automatisch (WCAG AA), Einführung, Schützen in 3 Schritten, Alltagssprache, Logo | 1126 | – |
| 15d Lernen | zusätzlich Markiertes wird verschlüsselt gemerkt, Vergessen nach 365 Tagen | 1172 | 17/17 |
| 15e Branchenpakete | Gas & Wasser, Kanzlei, Praxis, JSON-Import, eigene Begriffe, signierte Einstellungen | 1243 | 19/19 sinnvolle |
| 15f Installer | Windows (pro Benutzer), .deb, AppImage, .dmg, Release-Workflow, Lizenzen | 1257 | 11/11 |
| 15g Auftritt | Handbücher mit 51 Bildern, README DE/EN, Webseite, `llms.txt`, Community-Dateien, „Über Mascoro“, Abschlussprüfung | 1267 | 19/19 |

## 2. Entscheidungen in 15g (von Claude, im Rahmen der Spec)

- **Neuer Name Mascoro** (Ende 15g): JMX fand vor dem Upload ein Werkzeug mit gleicher Funktion unter dem bisherigen Namen.
  JMX: „wähle du“ → Mascoro (verworfen nach Websuche: Nimbra, Velum, Privoro, Larvo, Kaschee, Umbrio, Mantelo, Velyra);
  JMX prüfte DPMA/TMview. Umbenannt per Skript (403 Dateien, 50 Namen); `PublishReadinessTests` kennt beide alten Namen und
  prüft jetzt auch Datei- und Ordnernamen. Datenordner `…/Mascoro/` (es gab noch keine Nutzer, daher keine Übernahme alter Daten).
  Das Logo (Stellwand mit drei Flügeln) bleibt vorerst. Danach: **1268 Tests grün unter Windows und Linux** (je mit Rauchtest).

- **Bilder entstehen aus der echten Oberfläche** (Headless-Test, 17 Bildschirme × 3 Stile) — nach jeder Änderung neu erzeugbar.
  Vorführ-GIF, Vorschaubild, Webseiten-Bilder und `llms-full.txt` baut `scripts/make-media.py` (Python + Pillow) daraus.
- **README und Webseite zuerst auf Deutsch** (seit v1.0.1, Entscheidung JMX: englische Startseite mit deutschen Bildschirmfotos wirkte widersprüchlich); englische Fassung `README.en.md` bzw. `/en/` sagt offen „user interface is currently German“. Handbücher auf Deutsch wie die Oberfläche.
- **Webseite** `docs/site/` über einen eigenen Pages-Workflow: zwei statische Seiten (EN/DE), JSON-LD `SoftwareApplication` + `FAQPage`,
  `sitemap.xml`, `robots.txt`. Sie lädt **nichts** von fremden Servern (Test) — passend zum Datenschutz-Versprechen.
- **Sicherheitsmeldungen über GitHubs private Meldefunktion** statt einer E-Mail-Adresse — nichts Persönliches im Repo.
- **Eine Versionsquelle** `Directory.Build.props`; Webseite, `CITATION.cff` und `CHANGELOG.md` werden per Test abgeglichen.
- **Reiter „Über Mascoro“** für alle Rollen: Version, Lizenz, alle mitgelieferten Bausteine (aus den Dateien im Repo eingebettet).
- **Obergrenzen für gelernte Begriffe** (Spec §8 hatte sie gefordert, in 15d fehlten sie): 10.000 Einträge, je 3–200 Zeichen;
  darüber wird nichts Neues gemerkt, Freigeben läuft weiter. Zeittest mit 10.000 Begriffen.
- Verweise auf der Einführungsseite („Aus Sicherung wiederherstellen …“) sehen jetzt wie Verweise aus (Stil `Button.link`);
  die Einstellungs-Reiter brechen bei schmalem Fenster um.

## 3. Sicherheitsbericht (Fortschreibung Phase 14)

Unverändert gültig: Fail-Closed in der ganzen Pipeline, Schlüssel-Trennung je Rolle (Admin kann nicht zurückholen), Audit-Kette mit
Prüfanker, Vier-Augen-Wiederherstellung, Offline-Garantie per Test, Zwischenablage mit Ablauf und Vertraulich-Markierung.

Neu in Phase 15 und geprüft:

| Thema | Maßnahme | Nachweis |
|---|---|---|
| Kurze Markierungen ohne Signatur (15b) | Code je Dokument, Zuordnung nur aus dem Tresor, veränderte Formen nur bei eindeutigem Treffer | `PlaceholderRepairTests`, `TokenEngineTests` |
| Gelernte Begriffe (15d) | verschlüsselt, nur Operator, nur hinzufügen, nie bei Sperre, Obergrenzen (15g) | `LearnedTermsTests`, `LearnedTermMatcherTests` |
| Fremde Pakete (15e) | ≤ 1 MB, ≤ 500 Muster, nur NonBacktracking (linear), Zeitlimit 2 s, kein leerer Treffer | `PackageValidatorTests`, `PackageMatcherTests` |
| Manipulierte Einstellungen (15e) | HMAC `config-mac`; fehlt/falsch → Abbruch | `DetectionSettingsTests` |
| Installer (15f) | ohne Admin-Rechte, Modell per SHA-256 geprüft, Daten bleiben beim Deinstallieren (Rückfrage, Standard Nein) | `PackagingTests` |
| Doku/Webseite (15g) | keine fremden Server, keine persönlichen Daten | `DocumentationTests`, `PublishReadinessTests` |

## 4. Datenschutzbericht (aus der Compliance-Matrix)

- **Datenminimierung (Art. 5 Abs. 1 c):** Die KI bekommt nur Markierungen; Audit-Log ohne Inhalte, Verlauf ohne Dateinamen.
- **Speicherbegrenzung (Art. 5 Abs. 1 e):** Verlauf 90 Tage (einstellbar), gelernte Begriffe 365 Tage ohne Treffer, Zuordnungen bei Sperre
  sofort gelöscht, `secure_delete`. Das Audit-Log bleibt (Rechenschaft, Art. 5 Abs. 2) und enthält keine Inhalte.
- **Integrität und Vertraulichkeit (Art. 32):** AES-256-GCM je Eintrag, Argon2id, Rollen mit getrennten Schlüsseln, signierte Einstellungen.
- **Privacy by Design/Default (Art. 25):** nichts vorausgewählt außer dem Grundschutz; offline; Webseite ohne Tracker.
- **Pseudonymisierung, nicht Anonymisierung:** Wer Tresor und Text hat, kann zurückführen. Das ist Absicht (Zurückholen) und in Handbuch,
  README und DSFA-Vorlage benannt. Die Verantwortung bleibt beim Betreiber; Mascoro ersetzt keine Datenschutzberatung.
- Vorlage Datenschutz-Folgenabschätzung: `docs/compliance/dsfa-vorlage.md`; Zuordnung DSGVO/NIS2/ISO 27001/27019: `docs/compliance/compliance-matrix.md`.

## 5. Architektur

`docs/architecture.md` ist auf Stand 15g: Module (Lernen, Pakete), Oberfläche mit allen Reitern, Handbuch-Bilder, Auslieferung
(Programmordner, App-Datenordner, keine Netzwerkverbindung). Der veraltete Satz aus Phase 0 („Netzwerkverbindung für KI-APIs“) ist entfernt.

## 6. Abschluss-Prüfung 15g

- **Windows: 1267 Tests grün, Linux (WSL, ARM64): 1267 grün** — jeweils mit Rauchtest (echte App startet).
- Erster Linux-Lauf: 3 rot. Zwei Zeittests (KI-Analyse 20 Seiten, große Dokumente) nur unter Volllast aller parallel laufenden
  Testprojekte; einzeln und im Wiederholungslauf grün — kein Fehler im Programm. Der dritte war echt: dieser Bericht nannte den alten
  Projektnamen (`PublishReadinessTests` hat ihn gefunden) → umformuliert.
- **Mutation 19/19:** zuerst 17/19. Übersehen wurden (a) das Entfernen der Code-Zeichen in „Über Mascoro“ → Test ergänzt,
  (b) eine Änderung an `README.de.md` → die deutsche README gehört jetzt auch in `llms-full.txt` (für deutsche KI-Suchen) und wird geprüft.

## 7. Risiken und offene Punkte (Gesamtprojekt)

| Nr. | Punkt | Bewertung | Plan |
|---|---|---|---|
| P1 | Name: Der erste Name war vergeben (gleiche Funktion bei einem anderen Anbieter) → **Mascoro**. Websuche (Software, Apps, GitHub, Marken) ohne Treffer; DPMA/TMview von JMX geprüft (2026-12-12). Ähnlich klingend, aber andere Branche bzw. anderer Gesamteindruck: „Scoro“ (Firmensoftware), „Masco“ (Armaturen) | gering | eigene Marke anmelden erwägen (DPMA, Klassen 9 und 42) |
| P2 | **macOS nur auf GitHub-Macs geprüft** — Tests grün; veröffentlichte .dmg (Apple-Chip + Intel) eingehängt, Mascoro.app gestartet, Fenster per Bildschirmfoto belegt (`mac-check.yml`). Zwischenablage-Markierung nie von Hand geprüft; Menüleiste zeigt „Avalonia Application“ statt „Mascoro“ | niedrig | Menüleisten-Namen in der nächsten Version korrigieren |
| P3 | Installer ohne Code-Signatur (SmartScreen/Gatekeeper-Warnung) | gering | ehrlich dokumentiert, Prüfsummen; Signatur später möglich (z. B. SignPath für Open Source) |
| P4 | Keine Mehrfaktor-Anmeldung (Phase 14 O1) | mittel | Geräte-MFA in der Betriebs-Checkliste |
| P5 | Datei-Leser ohne eigenen Prozess (Phase 14 O2) | mittel | Ausbau nach Version 1.0 |
| P6 | Erkennung nicht vollständig (Prüfkatalog 2: 70,5 %; Angriffstest teilt blinde Flecken) | mittel | Prüfschritt „Prüfen“ durch den Menschen, Lernen, Pakete; ehrlich in README/Handbuch |
| P7 | Kein externer Penetrationstest (Phase 14 O7) | mittel | vor produktivem Einsatz in kritischen Bereichen empfohlen |
| P8 | Oberfläche nur Deutsch | gering | README/Webseite sagen es; Übersetzung über `UiText.resx` vorbereitet |
| P9 | Alte Einstellungen zurückspielen (Sicherung) setzt auch Paketwahl zurück | gering | gewollt (ganzer Stand); Protokoll zeigt `VaultRestored` |
| P10 | Bilder im Handbuch zeigen Beispieldaten aus Tests — Oberflächenänderung ohne neue Bilder macht sie alt | gering | Anzahl/Stile per Test geprüft; Neu-Erzeugen in der Betreuer-Checkliste |
| P11 | **Linux auf Prozessoren mit AMX** (z. B. Intel Xeon 6975P): Hat die KI einmal gerechnet (ONNX nutzt AMX), stürzt .NET beim nächsten hardwareseitigen Nullzugriff ab, statt eine NullReferenceException zu werfen — nachgewiesen auf GitHub (KI + Fuzzing 15/16 Abstürze, getrennt 0/32; Absturz in PDFsharp `PdfPages.GetKids` bei kaputter PDF, Fehlerbehandlung in `libcoreclr`). Folge: Programm endet statt „Datei nicht lesbar“ (Fail-Closed bleibt, nichts wird geteilt). Windows/macOS/ARM nicht betroffen | niedrig | CI trennt KI-Tests; Datei-Leser in eigenem Prozess (Parser-Sandbox, O2) behebt es grundsätzlich; Meldung an .NET/ONNX Runtime |

## 8. Neue und geänderte Dateien (15g)

- Neu: `docs/handbuch/{benutzer,admin,installation,veroeffentlichen}.md`, `docs/handbuch/beispiel-paket.json`, `docs/handbuch/bilder/` (51 PNG + GIF),
  `README.md`, `README.en.md`, `CONTRIBUTING.md`, `SECURITY.md`, `CODE_OF_CONDUCT.md`, `CHANGELOG.md`, `CITATION.cff`, `llms.txt`, `llms-full.txt`,
  `.github/ISSUE_TEMPLATE/*`, `.github/PULL_REQUEST_TEMPLATE.md`, `.github/workflows/pages.yml`, `docs/site/**`, `scripts/make-media.py`,
  `Directory.Build.props`, `AboutViewModel`, `AboutView`, `tests/Mascoro.Integration.Tests/DocumentationTests.cs`
- Geändert: `SettingsViewModel` (Reiter), `UiText.resx`, `App.axaml` (`Button.link`), `SettingsView` (Umbruch), `SqliteLearnedTerms` +
  `ILearnedTermsRepository` (Obergrenzen), `MainWindowTests` (Bilder), `docs/architecture.md`, `docs/security-concept.md`
- Entfernt: `docs/screenshots/15c/` (ersetzt durch `docs/handbuch/bilder/`)
