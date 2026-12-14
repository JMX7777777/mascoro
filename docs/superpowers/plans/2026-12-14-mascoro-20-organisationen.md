# Organisationen vergröbern — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Organisationsnamen werden zu „Art (+ Bundesland)“ vergröbert, Bundesland nur bei ≥ 5 Organisationen dieser Art im Land.

**Architecture:** Neue Klasse `Organisations` (Application/Generalization) erkennt die Art per Schlüsselwort und das Land über
`PlaceNames`; seltene Arten prüfen eine eingebaute Zähltabelle. `Generalizer` nimmt Organisations-Risiken des Modells vor Orten auf.
Pipeline, Karte und Stufen bleiben wie in Phase 19.

**Tech Stack:** .NET 10, xUnit 2.9.3 + FluentAssertions 7, Avalonia 12 (keine Oberflächenänderung nötig).

**Spec:** `docs/superpowers/specs/2026-12-14-mascoro-organisations-design.md`

## Global Constraints

- Offline: keine Netzzugriffe zur Laufzeit; Zähltabelle im Code mit Quelle + Stand je Zeile.
- Bezeichnung 1–5 Wörter, beginnt mit Buchstabe (`PlaceholderFormat.Canonical`).
- Mindestens 5 Organisationen je „Art in Land“; Berlin/Hamburg/Bremen nie; unbekannt → kein Land; unbekannte Art → „Organisation“.
- Windows, macOS, Linux; strenge TDD; keine Personendaten/Pfade im Repo; Eigentümer nur „JMX“.
- Version 1.5.0.

## Review Focus

1. Gattungswort allein („die Stadtwerke“, „bei der Bank“) → bleibt stehen (Test in Task 3/5).
2. Name mit Ort einer Stadtstaat-Stadt („Stadtwerke Bremen“) → „Energieversorger in Deutschland“ (Task 2).
3. Organisation, deren Ortsteil schon als Ort vergröbert würde („Klinikum Lüneburg“ + „Lüneburg“ einzeln) → ein Vorschlag, kein Doppel (Task 3).
4. Englischer Text („Celle Municipal Utilities“) → englische Bezeichnung (Task 2).
5. Schon geschützter Name (Person „Hansen“ in „Elektro Hansen GmbH“) → Organisation nicht angeboten, weil überlappend (Task 3).

---

### Task 1: Typ und Bezeichnung „Organisation“

**Files:** Modify `src/Mascoro.Core/Domain/EntityType.cs`, `src/Mascoro.Core/Domain/PlaceholderFormat.cs`;
Test `tests/Mascoro.Core.Tests/Domain/PlaceholderFormatTests.cs` (bestehende Label-Tests erweitern).

**Interfaces:** Produces `EntityType.Organisation = 15`; Label DE „Organisation“, EN „Organisation“.

- [ ] Test: `PlaceholderFormat.Label(EntityType.Organisation, false)` == "Organisation", englisch == "Organisation"; rot sehen.
- [ ] Enum + beide Label-Tabellen ergänzen; grün; Commit.

### Task 2: `Organisations.Describe` + Zähltabelle

**Files:** Create `src/Mascoro.Application/Generalization/Organisations.cs`, `OrganisationCounts.cs`;
Modify `PlaceNames.cs` (neu `internal static string? StateOf(string name)` — Ländercode eines eindeutigen Orts oder null);
Test `tests/Mascoro.Integration.Tests/Generalization/OrganisationsTests.cs`.

**Interfaces:** Produces `internal static string Organisations.Describe(string name, bool english)`.

- [ ] Recherche: Anzahl je Bundesland für Energieversorger (Stadtwerke/Netzbetreiber), Wasserversorger, Krankenhaus, Hochschule,
      Flughafen (Verkehrsflughafen), Hafen, Verkehrsbetrieb — aus öffentlichen Statistiken; je Zeile Quelle + Stand als Kommentar.
      Fehlende Zahl = Eintrag weglassen (→ kein Land).
- [ ] Tests (rot sehen):
  - „Stadtwerke Celle“ → „Energieversorger in Niedersachsen“; EN „Energy supplier in Lower Saxony“
  - „Klinikum Lüneburg“ → „Krankenhaus in Niedersachsen“
  - „Elektro Hansen GmbH“ → „Handwerksbetrieb“ (kein Ort)
  - „Bäckerei Krüger Visselhövede“ → „Handwerksbetrieb in Niedersachsen“ (häufige Art, kein Tabellenblick)
  - „Flughafen Saarbrücken“ → „Flughafen in Deutschland“ (< 5 im Saarland)
  - „Stadtwerke Bremen“ → „Energieversorger in Deutschland“ (Stadtstaat)
  - „Hansen & Partner“ → „Organisation“
  - Jede Art der Liste erzeugt eine kanonische Bezeichnung (`PlaceholderFormat.Canonical` passt) — Schleife über alle Arten × alle Länder
  - Zähltabelle: jede Zeile hat Quelle; Untergrenze-Regel per Test: keine „seltene Art in Land“ mit Tabellenwert < 5
- [ ] Umsetzen: Schlüsselwörter je Art (ganzes Wort oder Wortanfang/-ende in Komposita, Groß/klein egal für Englisch, exakt
      großgeschrieben für Deutsch wie `Occupations`); Land über `PlaceNames.StateOf` für jedes Wort/Wortpaar im Namen.
- [ ] Grün; Commit.

### Task 3: In den Generalizer

**Files:** Modify `src/Mascoro.Application/Generalization/Generalizer.cs`; Test `tests/Mascoro.Core.Tests/Application/GeneralizeTests.cs`,
`tests/Mascoro.Core.Tests/Application/PipelineFakes.cs` (Organisations-Risiken liefern).

**Interfaces:** Consumes `Organisations.Describe`; Risiken `PrivacyRiskKind.Organisation`.

- [ ] Tests (rot sehen):
  - Normal: „Stadtwerke Celle“ wird mit „Energieversorger in Niedersachsen“ angeboten, „Celle“ nicht zusätzlich
  - Streng: automatisch ersetzt, Ausgabe enthält „Celle“ nicht
  - Schon geschützte Person in der Organisation → Organisation nicht angeboten
- [ ] Organisationen vor Orten aufnehmen (Typ `EntityType.Organisation`); grün; Commit.

### Task 4: Oberfläche prüfen

**Files:** Test `tests/Mascoro.Presentation.Tests/ProtectViewModelTests.cs`.

- [ ] Test: Karte zeigt eine Organisation mit ihrer Bezeichnung (Ablauf unverändert, nur Absicherung). Bilder nur neu, falls sich
      der Beispieltext ändert (dann `MASCORO_WRITE_SCREENSHOTS=1` + `scripts/make-media.py`). Commit.

### Task 5: Messen

**Files:** Create `tests/Mascoro.Integration.Tests/Generalization/OrganisationCatalog.cs`, `OrganisationMeasurementTests.cs` (Kategorie Model).

- [ ] Katalog VOR dem Messen schreiben: 30 deutsche + 15 englische Sätze mit ⟦Organisation|Art⟧, 30 saubere Sätze mit Fallen.
- [ ] Messen: Anteil vergröbert, Anteil richtige Art, Fehlgriffe, Zusatzzeit. Grenzen = Messwert abgerundet auf 5 %; Commit.

### Task 6: Abschluss

- [ ] Handbuch DE/EN (Abschnitt Vergröbern), README DE/EN, CHANGELOG 1.5.0, `Directory.Build.props`, CITATION, Webseite, Installationshandbücher,
      architecture.md, compliance-matrix (P23 erledigt), Bericht `docs/phase-reports/mascoro-phase20-report.md`, `make-media.py`, CLAUDE.md, WEITER.md.
- [ ] Handbuch DE/EN zusätzlich: „Was die KI trotzdem über dich weiß“ — IP-Adresse (Region, im Firmennetz oft die Organisation selbst),
      Konto, Zeitpunkt; Rat: freigegebenes KI-Angebot mit Auftragsverarbeitungsvertrag, Training abschalten; VPN verbirgt nur die IP.
      compliance-matrix: Zeile „Verbindungsdaten zur KI“ (Restrisiko, Betreiber). (Anmerkung JMX 2026-12-14)
- [ ] Gegenproben (jede muss einen Test rot machen): Mindestens-5, Stadtstaaten, unbekannte Art → „Organisation“, Vorrang vor Ort, überlappend geschützt.
- [ ] Windows komplett, dann Linux (`scripts/test-linux.sh`), nacheinander. Selbstdurchsicht. Upload wie 1.4.0.
