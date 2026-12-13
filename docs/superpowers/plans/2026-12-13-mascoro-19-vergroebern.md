# Phase 19 — Vergröbern Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Orte, tagesgenaue Daten und Berufe werden durch grobe, sinntragende Markierungen ersetzt („[Kleinstadt in Niedersachsen 1 · K7Q2]“) – automatisch in Streng/Höchste Stufe, als Vorschlag im Modus Normal.

**Architecture:** Neuer Ordner `src/Mascoro.Application/Generalization/` (reine Logik, eingebettete Ortsliste, eigene Berufsliste). Orte findet weiter nur das KI-Modell (neue Methode `ISemanticPrivacyEngine.FindPlacesAsync`, ohne zweiten Modelllauf dank Zwischenspeicher im `NerTagger`). Die Pipeline wandelt Kandidaten in Entitäten mit `Label` um; Platzhalter, Tresor und Zurückholen bleiben unverändert, nur das Markierungsformat erlaubt längere Bezeichnungen.

**Tech Stack:** .NET 10, xUnit 2.9.3 + FluentAssertions 7, Avalonia 12 (UI-Tests xUnit v3), Python 3 (nur Entwickler-Skript).

**Spec:** `docs/superpowers/specs/2026-12-13-mascoro-generalize-design.md`

## Global Constraints

- Strenges TDD: jeder Test erst rot, dann grün.
- Läuft auf Windows, macOS, Linux; Abschluss: Windows-Komplettlauf, danach (nie gleichzeitig) `scripts/test-linux.sh`.
- Mascoro geht nie ins Internet; nur das Entwickler-Skript lädt GeoNames (CC BY 4.0) einmal herunter.
- Oberflächentexte nur in `UiText.resx` + `UiText.en.resx`; verbotene Wörter (Token, Platzhalter, anonymisier …) nicht auf dem Bildschirm.
- Kern-Meldungen deutsch, englische Fassung in `CoreMessages.English.cs`.
- Protokoll-Details nur Zahlen („Vergröbert=n“), nie Inhalte.
- Keine persönlichen Daten/Pfade im Repo (`PublishReadinessTests`); alte Namen nirgends.
- Dateien nie mit PowerShell Get-/Set-Content umschreiben; Python mit `newline=''` oder sed.
- Version 1.4.0 in `Directory.Build.props`, CHANGELOG, CITATION, Webseite, Installationshandbücher (DocumentationTests).

## Review Focus

1. Ortsname gleich normalem Wort („Essen“, „Hof“, „Weil“, „Brake“) außerhalb eines vom Modell erkannten Orts → bleibt unverändert (Task 6).
2. Seltene Kombination „Großstadt im Saarland“ → muss gröber werden (Mindestens-5-Regel, Task 2).
3. Normen/Regelwerke mit Datum („DIN 1988-300:2012-05“, „G 459-1 (2019-03)“) → unverändert (Task 3).
4. KI-Antwort mit leicht veränderter langer Bezeichnung („[Kleinstadt In Niedersachsen 1 · K7Q2]“) → Zurückholen rät nicht, bricht sicher ab oder findet über den Code (Task 1).
5. Gleicher Ort zweimal im Text, einmal vom Modell erkannt → beide Vorkommen gleich markiert (Task 6, wie bei Personen: Token-Engine ersetzt weitere Vorkommen).

---

### Task 1: Längere Bezeichnungen im Markierungsformat

**Files:**
- Modify: `src/Mascoro.Core/Domain/PlaceholderFormat.cs` (`Canonical`)
- Test: `tests/Mascoro.Core.Tests/Domain/PlaceholderFormatTests.cs`, `tests/Mascoro.Security.Tests/Tokens/PlaceholderScannerTests.cs`, `tests/Mascoro.Security.Tests/Tokens/TokenEngineTests.cs`

**Interfaces:**
- Produces: `PlaceholderFormat.Canonical` erkennt Bezeichnungen aus 1–5 Wörtern; Wort = `\p{L}[\p{L}-]*` oder vierstellige Jahreszahl `[12][0-9]{3}`; erstes Wort immer Buchstabe.

- [ ] **Step 1: Failing tests**
  - `Long_labels_with_year_are_canonical`: `TryParse("[Tag im März 2026 1 · K7Q2]")` → label „Tag im März 2026“, number 1, code „K7Q2“; ebenso „[Small town in Lower Saxony 2 · K7Q2]“ und „[Kleinstadt in Mecklenburg-Vorpommern 1 · K7Q2]“.
  - `Six_word_labels_are_not_canonical`: „[a b c d e f 1 · K7Q2]“ → false.
  - `Label_must_start_with_a_letter`: „[2026 1 · K7Q2]“ → false.
  - Scanner: `Exact_long_label_is_found_with_its_code` (Kandidat mit Label „Kleinstadt in Niedersachsen“, Code „K7Q2“).
  - TokenEngine: `Long_label_round_trips` – Entität mit `Label = "Kleinstadt in Niedersachsen"` tokenisieren, Antwort zurückwandeln → Original.
- [ ] **Step 2: Run → FAIL** (`dotnet test tests/Mascoro.Core.Tests --filter PlaceholderFormatTests` …)
- [ ] **Step 3: Regex anpassen** – nur die `label`-Gruppe: `\p{L}[\p{L}-]*(?: (?:\p{L}[\p{L}-]*|[12][0-9]{3})){0,4}`.
- [ ] **Step 4: Run Core, Security, Presentation (MarkedText), Infrastructure (LogSanitizer) → PASS**
- [ ] **Step 5: Commit** „Phase 19 (1): longer labels in markers“

### Task 2: Ortsliste Deutschland und Benennung

**Files:**
- Create: `scripts/make-places.py`, `src/Mascoro.Application/Generalization/places-de.tsv.gz` (EmbeddedResource), `src/Mascoro.Application/Generalization/PlaceNames.cs`
- Modify: `src/Mascoro.Application/Mascoro.Application.csproj`, `THIRD-PARTY-NOTICES.md`
- Test: `tests/Mascoro.Integration.Tests/Generalization/PlaceNamesTests.cs` (Application hat kein eigenes Testprojekt; Integration referenziert es; `InternalsVisibleTo` für Integration.Tests ergänzen, falls nötig)

**Interfaces:**
- Produces: `public static class PlaceNames { public static string Describe(string place, bool english); public static int MinimumPlacesPerLabel = 5; }`
  liefert z. B. „Kleinstadt in Niedersachsen“ / „Small town in Lower Saxony“; unbekannt oder mehrdeutig → „Ort“ / „Place“.

- [ ] **Step 1: Skript** `scripts/make-places.py` lädt `https://download.geonames.org/export/dump/DE.zip`, nimmt Featureklasse `P` mit Einwohnerzahl > 0, schreibt `name<TAB>admin1<TAB>einwohner` (nur die Spalte `name`) sortiert, gzip, ohne Zeitstempel (reproduzierbar). Ausführen, Datei committen; Größe < 1 MB.
- [ ] **Step 2: Failing tests** `PlaceNamesTests`:
  - „Visselhövede“ → „Kleinstadt in Niedersachsen“; englisch „Small town in Lower Saxony“.
  - „München“ → „Großstadt in Bayern“.
  - „Saarbrücken“ → „Großstadt in Deutschland“ (Saarland hat < 5 Großstädte).
  - Name in mehreren Bundesländern (Testwert aus der Liste per Abfrage im Test ermitteln: erster Name mit zwei verschiedenen Ländern) → „Ort“.
  - „Atlantis“ → „Ort“; Groß/klein und Leerzeichen am Rand egal.
  - Größenklassen: ≥ 100.000 Großstadt, ≥ 20.000 Mittelstadt, ≥ 5.000 Kleinstadt, sonst Landgemeinde (je ein Beispiel aus der Liste).
- [ ] **Step 3: Implement** – Liste beim ersten Zugriff laden (Lazy, threadsicher); 16 Bundesländer DE/EN (admin1-Codes 01–16 nach GeoNames); Zählung je (Größenklasse, Land) für die Mindestens-5-Regel; Stufen: Klasse+Land → Klasse+„Deutschland“ → „Ort in Deutschland“.
- [ ] **Step 4: PASS**; `THIRD-PARTY-NOTICES.md`: GeoNames, CC BY 4.0, Link.
- [ ] **Step 5: Commit**

### Task 3: Datumsangaben finden und benennen

**Files:** Create `src/Mascoro.Application/Generalization/DateFinder.cs`; Test `tests/Mascoro.Integration.Tests/Generalization/DateFinderTests.cs`

**Interfaces:**
- Produces: `internal static IReadOnlyList<(int Start, int End, string Label)> DateFinder.Find(string text, bool yearOnly, bool english)`;
  Bezeichnung „Tag im März 2026“ / „Day in March 2026“, mit `yearOnly` „Tag im Jahr 2026“ / „Day in 2026“.

- [ ] **Step 1: Failing tests** – findet „14.03.2026“, „14.3.26“ nicht (zweistellige Jahre: nein, mehrdeutig), „14. März 2026“, „2026-03-14“, „14 March 2026“, „March 14, 2026“, „14/03/2026“ (englisch: Tag/Monat, nur wenn Tag > 12 oder englische Oberfläche → sonst unverändert); ungültige Daten („31.02.2026“) nicht; nicht: „März 2026“, „2026“, „DIN 1988-300:2012-05“, „G 459-1 (2019-03)“, Uhrzeiten. „1.2.2026“ ist ein gültiges Datum und wird gefunden (bewusst).
- [ ] **Step 2–4:** Regex mit `RegexOptions.NonBacktracking`, Gültigkeit über `DateOnly.TryParseExact`; vor dem Treffer kein Buchstabe/Ziffer/„:“/„-“.
- [ ] **Step 5: Commit**

### Task 4: Berufe

**Files:** Create `src/Mascoro.Application/Generalization/Occupations.cs`; Test `tests/Mascoro.Integration.Tests/Generalization/OccupationsTests.cs`

**Interfaces:**
- Produces: `internal static IReadOnlyList<(int Start, int End, string Label)> Occupations.Find(string text, bool english)`; ~300 Einträge (DE männlich/weiblich, EN) → 12 Gruppen:
  Handwerksberuf, Technischer Beruf, Gesundheitsberuf, Pflegeberuf, Lehrberuf, Rechtsberuf, Kaufmännischer Beruf, Verwaltungsberuf,
  Sicherheitsberuf, Leitungsfunktion, Landwirtschaftlicher Beruf, Sozialer Beruf (EN: Skilled trade, Technical job, Healthcare job, Care job,
  Teaching job, Legal job, Business job, Administrative job, Security job, Management role, Farming job, Social work job).

- [ ] **Step 1: Failing tests** – „Elektriker“, „Elektrikerin“, „Betriebsleiter“, „electrician“ gefunden; „Elektrikerinnung“ nicht (ganzes Wort); Liste ohne Doppelte, jede Gruppe ≥ 10 Einträge, jedes Wort ≥ 4 Zeichen; deutsche Einträge Groß, Treffer nur bei gleicher Groß/klein-Schreibung des ersten Buchstabens (Substantiv), englische unabhängig.
- [ ] **Step 2–4:** lineare Wortsuche (HashSet je Wort, Mehrwort-Berufe ≤ 3 Wörter), kein Regex.
- [ ] **Step 5: Commit**

### Task 5: Orte vom Modell ohne zweiten Lauf

**Files:**
- Modify: `src/Mascoro.Core/Engines/ISemanticPrivacyEngine.cs`, `src/Mascoro.Infrastructure/Semantic/SemanticPrivacyEngine.cs`, `src/Mascoro.Infrastructure/Semantic/NerTagger.cs`, alle Test-Doubles von `ISemanticPrivacyEngine`
- Test: `tests/Mascoro.Infrastructure.Tests/Semantic/NerTaggerTests.cs`, `…/SemanticPrivacyEngineTests.cs` (Kategorie `Model` für echte Erkennung)

**Interfaces:**
- Produces: `Task<IReadOnlyList<PrivacyRisk>> FindPlacesAsync(Document document, CancellationToken ct)` – nur `PrivacyRiskKind.Location`, nicht überdeckt von `document.Entities`, Positionen im Originaltext.
- `NerTagger` merkt sich die Vorhersagen des letzten Textes (ordinal gleich) in einem unveränderlichen Datensatz (atomarer Austausch); anderer Schwellwert nutzt sie mit.

- [ ] **Step 1: Failing tests** – `Same_text_is_classified_once` (zählender Fake-Klassifizierer: zwei `Find` mit verschiedenen Schwellwerten → 1 Aufruf); `Different_text_is_classified_again`; Model: `Places_are_found_in_the_original_text` („Herr Ahrens wohnt in Visselhövede.“ → Spanne „Visselhövede“); `Covered_places_are_skipped`.
- [ ] **Step 2–4** implementieren; Test-Doubles geben `[]` zurück.
- [ ] **Step 5: Commit**

### Task 6: Vergröbern in der Pipeline

**Files:**
- Create: `src/Mascoro.Application/Generalization/Generalizer.cs`, `GeneralizationCandidate.cs`
- Modify: `src/Mascoro.Core/Domain/EntityType.cs` (+ `Place = 12`, `EventDate = 13`, `Occupation = 14`), `PlaceholderFormat` (Bezeichnungen „Ort“/„Datum“/„Beruf“, EN „Place“/„Date“/„Occupation“), `AnonymizationRequest` (+ `IReadOnlyList<string> Generalize`), `AnonymizationResult` (+ `IReadOnlyList<GeneralizationCandidate> Generalizable` in Released und Blocked), `AnonymizeDocumentUseCase`
- Test: `tests/Mascoro.Integration.Tests/Generalization/GeneralizerTests.cs`, `tests/Mascoro.Integration.Tests/…/AnonymizeDocumentUseCaseTests.cs`

**Interfaces:**
- Consumes: Task 2–5.
- Produces: `public sealed record GeneralizationCandidate(string Original, string Label, EntityType Type)`;
  `internal static IReadOnlyList<(GeneralizationCandidate Candidate, int Start, int End)> Generalizer.Find(Document document, IReadOnlyList<PrivacyRisk> places, ProcessingMode mode, bool english)` (überspringt überdeckte Stellen, gleiche Originale → ein Kandidat);
  `internal static Document Generalizer.Apply(Document document, IEnumerable<(GeneralizationCandidate, int, int)> chosen)` – Entitäten mit `Label`.

- [ ] **Step 1: Failing tests**
  - Streng: Text mit Ort, Datum, Beruf → Ergebnis enthält drei vergröberte Markierungen, `Generalizable` leer.
  - Höchste Stufe: Datum nur mit Jahr.
  - Normal ohne `Generalize`: Text unverändert bei Ort/Datum/Beruf, `Generalizable` = 3 Kandidaten; mit `Generalize = ["Visselhövede"]` nur der Ort vergröbert, 2 übrig.
  - Zurückholen der vergröberten Markierungen liefert die Originale (Operator).
  - Audit `DocumentProcessed` enthält „Vergröbert=3“; vergröberte Werte werden nicht gelernt (`LearnedTerms` unverändert).
  - „Essen“ ohne Modell-Ort bleibt unverändert; zweites Vorkommen eines vergröberten Ortes wird mit ersetzt.
- [ ] **Step 2–4:** Pipeline: nach `Redact` (ausdrückliche Wahl des Benutzers zuerst) `FindPlacesAsync(withRedactions)` → `Generalizer.Find` → je Modus anwenden → `TokenizeAsync`. Fehler → Fail-Closed wie bisher.
- [ ] **Step 5: Commit**

### Task 7: Oberfläche „vergröbern?“

**Files:** Modify `src/Mascoro.Presentation/ViewModels/ProtectViewModel.cs`, `src/Mascoro.Presentation/Resources/UiText.resx` + `.en.resx`, `src/Mascoro.UI/Views/ProtectView.axaml`; Tests `tests/Mascoro.Presentation.Tests/ProtectViewModelTests.cs`, `tests/Mascoro.UI.Tests/…`

**Interfaces:**
- Produces: `ObservableCollection<GeneralizeOptionViewModel> GeneralizeOptions` (Original, Label, IsSelected = true), `bool HasGeneralizeOptions`, Befehl `GeneralizeAndRunCommand` (übernimmt gewählte Originale in die Liste für `AnonymizationRequest.Generalize`, läuft erneut). Texte `Protect_Generalize_Title` „Diese Angaben verraten zusammen viel – vergröbern?“, `Protect_Generalize_Hint`, `Protect_Generalize_Button` „Vergröbern“ (+ EN).

- [ ] **Step 1: Failing tests** – Optionen erscheinen bei Normal; Knopf schickt gewählte Werte; abgewählte bleiben; „Neues Dokument“ leert; Karte im Fenster sichtbar (Headless) mit Hilfetext; ScreenTextTests grün.
- [ ] **Step 2–4**, Bilder neu erzeugen (`Every_page_renders_in_every_style`), `python scripts/make-media.py`.
- [ ] **Step 5: Commit**

### Task 8: Messen

**Files:** Create `tests/Mascoro.Integration.Tests/Generalization/GeneralizationCatalog.cs` + `GeneralizationMeasurementTests.cs` (Kategorie `Model`)

- [ ] Katalog: 40 deutsche + 20 englische Sätze mit markierten Orten/Daten/Berufen, 40 saubere Sätze mit Fallen („Essen kochen“, „im Hof“, Normen, „weil“). Vor dem Feinschliff schreiben, danach nicht anpassen.
- [ ] Messen: Anteil vergröbert (Untergrenze = gemessener Wert, abgerundet auf 5 %), Fehlgriffe auf sauberen Sätzen (Obergrenze = gemessen, aufgerundet); Laufzeit Pipeline mit/ohne Vergröbern auf 20 Seiten: Faktor < 1,05 (sonst Ruling + Bericht).
- [ ] Commit

### Task 9: Unterlagen, Version 1.4.0, Abschluss

**Files:** `docs/handbuch/benutzer.md` + `docs/handbook/user.md` (Abschnitt „Kombinationen verraten“ mit Rat zu Hobbys/Haustieren/Ereignissen), `README.md`, `README.en.md`, `CHANGELOG.md`, `Directory.Build.props`, `CITATION.cff`, Webseite, Installationshandbücher, `docs/architecture.md`, `docs/compliance/compliance-matrix.md`, `docs/phase-reports/mascoro-phase19-report.md`, `llms-full.txt`, `CLAUDE.md`, `.superpowers/WEITER.md`

- [ ] Texte schreiben, Version auf 1.4.0, `llms-full.txt` neu erzeugen; DocumentationTests + PublishReadinessTests grün.
- [ ] Gegenproben (je eine Schutzmaßnahme entfernen → Test rot): Mindestens-5-Regel, Wortgrenze Berufe, Normen-Ausschluss Daten, Überdeckt-Prüfung Orte, Modus-Automatik, Audit-Zahl, Tagger-Zwischenspeicher.
- [ ] Windows `dotnet test Mascoro.sln` (Rauchtest-Fenster vorher ankündigen), danach Linux `scripts/test-linux.sh`.
- [ ] Abschlussdurchsicht, Bericht mit Ergebnissen, Commit; Jim fragen vor Push/Tag/Veröffentlichen.
