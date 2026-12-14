# Hobbys und Haustiere vergröbern — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Haustiernamen werden zu „Haustier“, seltene Hobbys zu ihrer Gruppe („Tierhobby“); häufige Hobbys bleiben stehen.

**Architecture:** Zwei neue Finder in `Application/Generalization` nach dem Muster von `Occupations`: `Pets` (Tierwort + Name) und
`Hobbies` (eigene Liste mit Gruppe; häufige Hobbys mit Beleg ausgeschlossen). `Generalizer` nimmt Haustiere nach Organisationen und vor
Orten auf, Hobbys zuletzt. Pipeline, Karte und Stufen bleiben wie in Phase 19.

**Tech Stack:** .NET 10, xUnit 2.9.3 + FluentAssertions 7, Avalonia 12 (keine Oberflächenänderung).

**Spec:** `docs/superpowers/specs/2026-12-14-mascoro-hobbies-pets-design.md`

## Global Constraints

- Offline; Listen im Code, häufige Hobbys je Zeile mit Quelle + Stand.
- Bezeichnung 1–5 Wörter, beginnt mit Buchstabe (`PlaceholderFormat.Canonical`).
- „Häufig“ = ≥ 1 % der Bevölkerung Deutschlands (≈ 800 000) mit Beleg; ohne Beleg selten.
- Nur der Name des Tiers wird ersetzt, das Tierwort bleibt. Schon Geschütztes wird nie angefasst.
- Windows, macOS, Linux; strenge TDD; keine Personendaten/Pfade im Repo; Eigentümer nur „JMX“. Version 1.6.0.

## Review Focus

1. Großgeschriebenes Funktionswort nach dem Tierwort („Den Hund Sie kennen ja“, „Hund Der“) → kein Name (Task 2).
2. Satzende zwischen Tierwort und Name („… unser Hund. Bello kam …“) → nichts (Task 2).
3. Hobby als Teil eines Organisationsnamens („Imkerverein Celle“) → nur die Organisation (Task 4).
4. Hobbywort, das auch Beruf ist („Imker“) → nur als Beruf; Hobbyliste enthält Tätigkeiten, keine Personenwörter (Test in Task 3).
5. Mehrdeutige Hobbywörter in Redewendungen („in Schach halten“) → nicht gefunden (Task 3).

---

### Task 1: Typen und Bezeichnungen

**Files:** Modify `src/Mascoro.Core/Domain/EntityType.cs`, `src/Mascoro.Core/Domain/PlaceholderFormat.cs`;
Test `tests/Mascoro.Core.Tests/Domain/PlaceholderFormatTests.cs`.

**Interfaces:** Produces `EntityType.Pet = 16`, `EntityType.Hobby = 17`; Labels DE „Haustier“/„Hobby“, EN „Pet“/„Hobby“.

- [ ] Tests für beide Labels DE/EN; rot sehen. Enum + Tabellen ergänzen; grün; Commit.

### Task 2: `Pets.Find`

**Files:** Create `src/Mascoro.Application/Generalization/Pets.cs`; Test `tests/Mascoro.Integration.Tests/Generalization/PetsTests.cs`.

**Interfaces:** Produces `internal static IReadOnlyList<(int Start, int End, string Label)> Pets.Find(string text, bool english)` —
Start/End umfassen nur den Namen; Label „Haustier“ / „Pet“.

- [ ] Tests (rot sehen):
  - „unser Kater Moritz schläft“ → nur „Moritz“; „Hündin Luna“, „Pferd Sternchen“, „Wellensittich Hansi“ → Name
  - „mein Hund heißt Bello“ → „Bello“; EN „my dog Max“, „our cat is called Luna“ → Name
  - „der Hund bellt“, „Hund Der“, „Hund Sie“, „unser Hund. Bello kam“ → nichts
  - Nur ganze Wörter: „Hundehalter Meier“ → nichts
  - Doppelname „Hund Sir Henry“ → beide Wörter (höchstens 2 großgeschriebene Wörter)
- [ ] Umsetzen: Tierwörter DE (inkl. weiblich/Jungtier) + EN; Name = 1–2 Wörter mit großem Anfangsbuchstaben, kein Funktionswort
      (eigene kurze Liste), kein Tierwort; „heißt“/„is called“/„named“ dazwischen erlaubt; Satzende (wie `OrganisationFinder.EndsSentence`) sperrt.
- [ ] Grün; Commit.

### Task 3: `Hobbies.Find`

**Files:** Create `src/Mascoro.Application/Generalization/Hobbies.cs`; Test `tests/Mascoro.Integration.Tests/Generalization/HobbiesTests.cs`.

**Interfaces:** Produces `internal static IReadOnlyList<(int Start, int End, string Label)> Hobbies.Find(string text, bool english)`;
`internal static IReadOnlyList<(string Word, string Source)> Hobbies.Common` (häufig, mit Beleg).

- [ ] Recherche: Hobbys ≥ 800 000 Ausübende (z. B. DOSB-Bestandserhebung für Sportarten, Freizeit-Umfragen); je Zeile Quelle + Stand.
- [ ] Tests (rot sehen):
  - „Falknerei“ → „Tierhobby“ / „Animal hobby“; „Bogenschießen“ → „Sporthobby“; „Imkerei“ → „Tierhobby“; EN „falconry“ → „Animal hobby“
  - „Fußball“, „Lesen“, „Wandern“ → nichts (häufig)
  - „in Schach halten“ → nichts
  - Jede Gruppe ergibt eine kanonische Bezeichnung DE/EN (`PlaceholderFormat.Canonical`)
  - Kein Hobbywort ist zugleich in `Occupations.Entries`; keins steht in `Common`; jede `Common`-Zeile hat eine Quelle
- [ ] Umsetzen wie `Occupations` (deutsch exakte Schreibweise als Substantiv, englisch Groß/klein egal, ganze Wörter);
      Gruppen: Sporthobby, Tierhobby, Handwerkshobby, Musikhobby, Sammelhobby, Naturhobby, Technikhobby, Kunsthobby, Spielhobby.
- [ ] Grün; Commit.

### Task 4: In den Generalizer

**Files:** Modify `src/Mascoro.Application/Generalization/Generalizer.cs`; Test `tests/Mascoro.Core.Tests/Application/GeneralizeTests.cs`,
`tests/Mascoro.Presentation.Tests/ProtectViewModelTests.cs`.

**Interfaces:** Consumes `Pets.Find`, `Hobbies.Find`.

- [ ] Tests (rot sehen):
  - Normal: „Kater Moritz“ bietet „Moritz“ → „Haustier“ an; „Falknerei“ → „Tierhobby“
  - Streng: automatisch ersetzt, Ausgabe enthält „Moritz“ und „Falknerei“ nicht
  - Modell meldet „Bello“ als Ort → angeboten als Haustier, nicht als Ort
  - Modell hat „Bello“ als Person geschützt → nicht angeboten
  - „Imkerverein Celle“ als Organisation → kein Hobby zusätzlich
  - Karte (Presentation) zeigt Haustier mit Bezeichnung
- [ ] Reihenfolge: Organisation, Haustier, Ort, Datum, Beruf, Hobby (Typen `Pet`, `Hobby`); grün; Commit.

### Task 5: Messen

**Files:** Create `tests/Mascoro.Integration.Tests/Generalization/HobbyPetCatalog.cs`, `HobbyPetMeasurementTests.cs` (Kategorie Model).

- [ ] Katalog VOR dem Messen: 20 deutsche + 10 englische Sätze mit ⟦Wert|Bezeichnung⟧ (Haustiere und seltene Hobbys gemischt),
      30 saubere Sätze mit Fallen (Tier ohne Namen, häufige Hobbys, Redewendungen, Berufe, Organisationen). Danach nicht anpassen.
- [ ] Messen: Anteil gefunden, richtige Bezeichnung, Fehlgriffe, Zusatzzeit (`GeneralizationMeasurementTests` nutzt Warm-up).
      Grenzen = Messwert auf 5 % abgerundet; Fehlgriffe 0; Commit.

### Task 6: Abschluss

- [ ] Handbuch DE/EN (Vergröbern + „Kleinigkeiten verraten zusammen viel“), README DE/EN, CHANGELOG 1.6.0, `Directory.Build.props`,
      CITATION, Webseite, Installationshandbücher, architecture.md, compliance-matrix, Bericht `docs/phase-reports/mascoro-phase21-report.md`
      (P21 erledigt bis auf Erlebnisse), `make-media.py`, CLAUDE.md, WEITER.md.
- [ ] Gegenproben (jede muss einen Test rot machen): Funktionswort-Sperre, Satzende, häufig ausgeschlossen, Vorrang Haustier vor Ort,
      Generalizer-Verdrahtung Hobbys, geschützte Person nicht angefasst.
- [ ] Windows komplett, dann Linux (`scripts/test-linux.sh`), nacheinander. Selbstdurchsicht. Upload wie 1.5.0.
