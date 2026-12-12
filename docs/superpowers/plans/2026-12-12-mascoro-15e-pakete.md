# Phase 15e — Branchenpakete und eigene Begriffe — Umsetzungsplan

> **For agentic workers:** superpowers:executing-plans (keine Subagents). Steps use checkbox (`- [ ]`) syntax.

**Ziel:** Mascoro passt sich jeder Branche an. Gas & Wasser ist ein Paket unter mehreren; Kanzlei und Praxis liegen als
Vorlagen bei. Jede Firma kann eigene Begriffe (Wörter oder Muster wie „AZ-123456“) anlegen, die als „[Aktenzeichen 1 · K7Q2]“
geschützt und wieder zurückgewandelt werden. Der Grundschutz (Personen, E-Mail, IBAN …) gilt immer.

**Spec:** `docs/superpowers/specs/2026-12-05-mascoro-phase15-design.md` §5.2 (Einführung Schritt „Branche“), §5.4. Plan 5 von 7.

## Architektur

- **Modell** (`Mascoro.Application/Packages/`): `DetectionPackage(Id, Name, Version, Description, Entries, NeverRedact, Recognizers)`,
  `PackageEntry(Label, Kind = Words|Pattern, Values, Pattern, Hints)`, `DetectionSettings(EnabledPackages, ImportedPackages, OwnTerms)`.
  `BuiltInPackages`: „gas-wasser“ (schaltet die bisherigen Code-Erkenner ein), „kanzlei“ (Aktenzeichen), „praxis“ (Versichertennummer);
  „eigene-begriffe“ ist immer aktiv und besteht aus `OwnTerms`.
- **Prüfung** `PackageValidator`: JSON ≤ 1 MB, ≤ 500 Muster, Bezeichnung = 1–2 Wörter aus Buchstaben/Bindestrich (≤ 30 Zeichen, passt in
  das Platzhalter-Format), Muster nur mit `RegexOptions.NonBacktracking` (linear, kein ReDoS) und dürfen nicht leer treffen,
  Wörter ≥ 3 Zeichen, „nie schützen“ nur Kürzel aus 1–10 Buchstaben, Kennung `[a-z0-9-]`, eingebaute Kennungen nicht importierbar.
- **Erkennen** `PackageMatcher`: Wortlisten wie gelernte Begriffe (Matcher verallgemeinert), Muster mit 100 ms Zeitlimit je Muster (seit 15f: 2 s, erster Lauf baut den Automaten auf) und
  Dokument → Zeitüberschreitung = `AnonymizationPipelineException` „Ein Muster im Paket „X“ ist zu kompliziert.“ (Fail-Closed).
  Hinweiswörter: Treffer zählt nur mit Hinweiswort ≤ 60 Zeichen davor. „Nie schützen“ = Kürzel + Nummer („G 491“), nimmt nur
  Paket-Treffer aus, nie Grundschutz.
- **Bezeichnung im Platzhalter:** `Entity.Label` (optional, neu). `TokenEngine` nummeriert je Bezeichnung.
  `PlaceholderScanner` erkennt zusätzlich **exakte** Platzhalter mit unbekannter Bezeichnung (`PlaceholderFormat.Canonical`) —
  so funktioniert die Rückwandlung; veränderte Formen eigener Bezeichnungen werden (ehrlich) nicht repariert, sondern abgewiesen.
- **Speicher** `Mascoro.Security/Packages/SqliteDetectionSettings.cs`: Vault-Tabelle `meta`, Schlüssel `detection_config` (JSON) +
  `detection_config_mac` = HMAC-SHA256 mit neuem Unterschlüssel **`config-mac`** (`VaultCapability.ConfigSigning`, nur Admin + Operator).
  Fehlt oder stimmt die Signatur nicht → `VaultException` (Manipulation, Fail-Closed). Einrichtung schreibt immer eine Konfiguration.
  Zugriff `IUserSession.DetectionSettings`.
- **Pipeline:** DSGVO → Gas & Wasser (nur wenn an) → Pakete + eigene Begriffe → KI → gelernte Begriffe → auch schützen.
- **Rechte** (`DetectionSettingsUseCase`): lesen Admin + Operator; Pakete an/aus + Import nur Admin; eigene Begriffe Admin + Operator.
  Audit `ConfigurationChanged` nur mit Kennung/Anzahl, nie mit Werten.
- **Oberfläche:** Einführung Schritt 3 „Branche“ (4 Punkte); Einstellungen: „Branchenpakete“ (Admin schaltet + importiert,
  Bearbeiter sieht), „Eigene Begriffe“ (Wort oder Muster über Baukasten „beginnt mit … dann N Ziffern“ oder freien Ausdruck,
  Testzeile mit Live-Treffern).

## Bewusst nicht in 15e
- Export von Paketen, Umbenennung von `IDvgwEngine` (nur Code-Name, nicht sichtbar), Schutz gegen Zurückspielen einer älteren,
  gültig signierten Konfiguration (Rollback) → im Abschlussbericht/Handbuch nennen.

## Aufgaben
1. [ ] Modell + `BuiltInPackages` + `PackageValidator` (Tests: gültig/ungültig je Regel, Größen, NonBacktracking, Bezeichnungen)
2. [ ] `Entity.Label`, `TokenEngine` je Bezeichnung, `PlaceholderScanner` exakte unbekannte Bezeichnungen (Rückwandlung „Aktenzeichen“)
3. [ ] `PackageMatcher` (Wörter, Muster, Hinweise, nie schützen, Zeitlimit) — Matcher-Kern mit gelernten Begriffen teilen
4. [ ] `ConfigSigning` + `SqliteDetectionSettings` (Signatur, Manipulation, fehlend, Rollen) + Einrichtung mit Paketwahl
5. [ ] Pipeline + `DetectionSettingsUseCase` (Rechte, Audit)
6. [ ] Oberfläche: Einführung „Branche“, Einstellungen „Branchenpakete“ + „Eigene Begriffe“, Datei-Dialog für Pakete
7. [ ] Doku, alle Tests Windows + Linux (Rauchtest ankündigen), Mutation, WEITER.md
