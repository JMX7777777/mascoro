# Phase 15a — Umbenennung zu Mascoro: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Ziel:** Aus Mascoro wird überall Mascoro, und ein dauerhafter Test verhindert, dass alte Namen oder Persönliches zurückkommen.

**Architektur:** Ein einmaliges Umbenennungs-Skript ändert Ordner, Dateinamen und Inhalte in einem Durchgang. Ein neuer
Test `PublishReadinessTests` (Integration) ist die Wache und wird zuerst rot geschrieben.

**Technik:** .NET 10, Python 3 (Skript), xUnit + FluentAssertions.

**Spec:** `docs/superpowers/specs/2026-12-05-mascoro-phase15-design.md` §5.1. Dies ist Plan 1 von 7 (§6). Die Pläne 15b–15g
werden geschrieben, wenn sie an der Reihe sind.

## Global Constraints

- Arbeitskopie ist **kein Git-Repo** (JMX: Upload erst nach Phase 15). Statt Commits: **eine ZIP-Sicherung vor dem Umbenennen**,
  danach Testläufe als Prüfpunkte.
- Dateien sind CRLF: Python liest und schreibt mit `newline=''`, Shell-Skripte (`*.sh`) bleiben LF.
- Alle 965 Tests müssen danach grün sein, unter Windows und in WSL (`scripts/test-linux.sh`). Kein Test fällt weg.
- `TreatWarningsAsErrors` und `AnalysisModeSecurity=All` bleiben.
- Ersetzungsregeln, in dieser Reihenfolge:
  1. `PV::` → `PV::`
  2. `MASCORO-ANKER` → `MASCORO-ANKER`
  3. `MASCORO_` → `MASCORO_`
  4. `Mascoro` → `Mascoro`
  5. `Mascoro` → `Mascoro`
  6. `mascoro-backup` → `mascoro-backup`
  7. `mascoro` → `mascoro`
- Bezeichner mit `Dvgw` bleiben in diesem Plan (Umbau zu Paketen in Plan 15e).
- Der lokale Repo-Ordner behält vorerst seinen alten Namen (*Claudes Wahl*: Pfade in Gedächtnis und Werkzeugen bleiben gültig).

## Review Focus

1. **Altes Modell und alte Testdaten im Ordner `…/Mascoro/`:** Nach der Umbenennung sucht Mascoro unter `…/Mascoro/models`. Ohne
   Umzug schlagen alle `Model`-Tests fehl → Task 3 verschiebt die Modellordner unter Windows und WSL.
2. **Groß-/Kleinschreibung unter Linux:** Ein Verweis wie `Mascoro.core.csproj` würde unter Windows bauen, unter Linux nicht →
  der WSL-Lauf in Task 3 ist Pflicht.
3. **Eingebettete Ressourcen und AXAML-Namensräume** (`using:Mascoro.Presentation`, `x:Class="Mascoro.UI…"`, Ressourcen-Namen wie
   `Mascoro.Infrastructure.Tests.….docx`) werden vom Skript mit ersetzt. Prüfung: Die Fenster- und Fixture-Tests laufen.
4. **Platzhalter `PV::` in Regex-Lookbehinds** (`DetokenizeUseCase`, `TokenFormat`, `LogSanitizer`): Regeln 1 und 4 dürfen
   sich nicht stören. Prüfung: Die Token- und LogSanitizer-Tests laufen.
5. **Der Wachtest findet sich selbst:** `PublishReadinessTests` enthält die verbotenen Wörter → die eigene Datei wird
   ausgenommen, und die Wörter werden aus Teilen zusammengesetzt.

---

### Task 1: Sicherung + Wachtest (RED)

**Dateien:**
- Neu: `tests/Mascoro.Integration.Tests/PublishReadinessTests.cs`
- Ändern: `tests/Mascoro.Integration.Tests/OfflineGuaranteeTests.cs` (Projektmappen-Suche gemeinsam nutzen)
- Neu: `tests/Mascoro.Integration.Tests/RepositoryRoot.cs`

**Schnittstellen:**
- Liefert `internal static class RepositoryRoot { public static string Find(); }`: der erste Elternordner von
  `AppContext.BaseDirectory`, der eine `*.sln` **und** einen Ordner `src` enthält. Funktioniert vor und nach der Umbenennung.

- [ ] **Schritt 1: ZIP-Sicherung anlegen**

  Befehl (PowerShell):
  ```
  Compress-Archive -Path <Repo>\* -DestinationPath <Repo>-vor-umbenennung-2026-12-05.zip
  ```
  Dabei `bin`, `obj` und `.superpowers` vorher per Kopie ohne diese Ordner ausschließen.

  Erwartet: ZIP < 50 MB.

- [ ] **Schritt 2: Wachtest schreiben**

  `PublishReadinessTests`. Durchsucht werden alle Textdateien
  (`*.cs, *.axaml, *.csproj, *.sln, *.md, *.json, *.ps1, *.sh, *.manifest, *.props, *.html, *.py`) unter `src`, `tests`, `docs`,
  `scripts` und im Wurzelordner. Ausgenommen sind `bin`, `obj`, `.superpowers`, `CLAUDE.md` (Plan 15g) und die eigene Datei.

  ```csharp
  [Fact] public void No_old_product_name_remains()            // Treffer für "Mascoro"/"mascoro" (Groß/klein egal) → Liste "Datei:Zeile" muss leer sein
  [Fact] public void No_personal_paths_remain()               // Regex  [A-Za-z]:\\Users\\[^\\\s]+  und  /home/[a-z][a-z0-9_-]*/  (außer /home/runner/ für GitHub Actions)
  [Fact] public void No_freemail_addresses_remain()           // @(gmail|googlemail|gmx|web|outlook|hotmail|live|yahoo|icloud|t-online)\.  → nur erfundene Domains in Testdaten
  [Fact] public void No_certification_claims_remain()         // Konformitäts-/Zertifizierungs-Behauptung mit dem Verbandskürzel (Groß/klein egal)
  [Fact] public void Default_folders_are_named_mascoro()     // VaultLocation.Default().Path enthält Segment "Mascoro" + endet auf vault/vault.db; NerModelFiles-Standardordner enthält "Mascoro"
  ```

  Die Fehlermeldung listet die ersten 20 Fundstellen auf.

- [ ] **Schritt 3: Rot laufen lassen**

  Befehl: `dotnet test tests/Mascoro.Integration.Tests --filter FullyQualifiedName~PublishReadiness`

  Erwartet:
  - FAIL bei `No_old_product_name_remains` (≈ 1.000 Treffer) und `Default_folders_are_named_mascoro`
  - FAIL bei `No_freemail_addresses_remain` (`t-online.de` in Testdaten)
  - die anderen beiden PASS

### Task 2: Umbenennungs-Skript ausführen (GREEN)

**Dateien:**
- Neu (Scratchpad, nicht im Repo): `rename_mascoro.py`
- Ändern: alle Fundstellen. Ordner `src/Mascoro.*` → `src/Mascoro.*`, `tests/Mascoro.*` → `tests/Mascoro.*`,
  `Mascoro.sln` → `Mascoro.sln`, Dateien mit `Mascoro`/`Mascoro` im Namen (z. B. `MascoroException.cs`).
- Ändern: die Testdaten-Zeile mit `t-online.de` → `example.de`

**Schnittstellen:**
- Liefert neue Namen, die alle späteren Pläne benutzen:
  - `Mascoro.Core|Application|Infrastructure|Security|Presentation|UI`
  - `MascoroException`
  - `Mascoro.sln`
  - Platzhalter-Präfix `TokenFormat.Prefix == "PV::"`
  - App-Datenordner `…/Mascoro/`
  - Sicherungs-Endung `.mascoro-backup`
  - Anker `MASCORO-ANKER-1-…`

- [ ] **Schritt 1: Skript schreiben.** `bin`/`obj` vorher löschen. Dann zuerst Inhalte ersetzen, danach Dateien umbenennen,
  zuletzt Ordner umbenennen (tiefste zuerst). Die Regeln aus den Global Constraints gelten in genau dieser Reihenfolge. Das
  Skript gibt aus: Anzahl geänderter Dateien und umbenannter Pfade.
- [ ] **Schritt 2: Skript ausführen**, dann `dotnet build Mascoro.sln`.

  Erwartet: 0 Fehler, 0 Warnungen.
- [ ] **Schritt 3: Wachtest grün**

  Befehl: `dotnet test tests/Mascoro.Integration.Tests --filter FullyQualifiedName~PublishReadiness`

  Erwartet: 5/5 PASS.
- [ ] **Schritt 4: Gegenprobe.** Vorübergehend „Mascoro“ in `docs/architecture.md` schreiben → Test rot → zurücknehmen → grün.

### Task 3: Modell umziehen, alle Tests Windows + Linux

**Dateien:**
- Ändern: `scripts/test-linux.sh` (prüft jetzt `…/Mascoro/models/…`; Arbeitsordner `~/mascoro-linux`)
- Ändern: `scripts/download-models.ps1|.sh` (Zielordner, schon durch das Skript)

- [ ] **Schritt 1: Modell verschieben.**
  - Windows: `%LOCALAPPDATA%\Mascoro\models` → `%LOCALAPPDATA%\Mascoro\models`
  - WSL: `~/.local/share/Mascoro/models` → `~/.local/share/Mascoro/models`
  - Die alten Entwicklungs-Tresore unter `…/Mascoro/vault` bleiben liegen, sie werden nicht übernommen.
- [ ] **Schritt 2: alle Tests unter Windows** (Rauchtest vorher ankündigen, er öffnet ein Fenster).

  Befehl: `dotnet test Mascoro.sln`

  Erwartet: 970 bestanden (965 + 5 neue), 0 Fehler.
- [ ] **Schritt 3: Linux.**

  Befehl:
  ```
  MSYS_NO_PATHCONV=1 wsl.exe -d Ubuntu-24.04 -- bash /mnt/c/<Repo>/scripts/test-linux.sh
  ```

  Erwartet: 970 bestanden.

### Task 4: Doku nachziehen

**Dateien:**
- Ändern: `CLAUDE.md`
  - Titel „Mascoro (früher Mascoro)“
  - Befehle mit `Mascoro.sln`
  - Abschnitt „Phase-15-Entscheidungen“ mit Name, Zielgruppe, Stile, Lernen, Platzhalter-Format A (Verweis auf Spec), MIT
  - Tabellenzeile 15 „in Arbeit“
- Ändern: `docs/architecture.md`, Satz unter dem Titel: „Mascoro hieß bis Phase 14 Mascoro.“ Den Satz so schreiben, dass der
  Wachtest nicht anschlägt, also ohne das alte Wort: „hieß bis Phase 14 anders (Arbeitsname)“.
- Gedächtnis `mascoro-projekt.md`: neue Projekt- und Mappen-Namen.

- [ ] **Schritt 1:** Texte ändern.
- [ ] **Schritt 2:** Wachtest erneut grün (`--filter FullyQualifiedName~PublishReadiness`).
