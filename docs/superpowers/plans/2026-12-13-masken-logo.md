# Masken-Logo Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Das Stellwand-Logo durch die Augenmaske ersetzen und als Version 1.2.1 ausliefern.

**Architecture:** Das Logo ist eine Vektor-Geometrie in `LogoMark` (64×64-Raster). Alle Symbole (`AppIcons`) und Bilder
(Bildschirmfotos, `scripts/make-media.py`) entstehen daraus — es reicht, die Geometrie zu tauschen und alles neu zu erzeugen.

**Tech Stack:** .NET 10, Avalonia 12.2.1 (Headless-Tests, xUnit v3), Python + Pillow für Medien.

**Spec:** `docs/superpowers/specs/2026-12-13-masken-logo-design.md`

## Global Constraints

- Strenges TDD: Test zuerst, muss am alten Logo fehlschlagen.
- Farben nur über den übergebenen Pinsel (Akzentfarbe des Stils), keine festen Farben.
- Außenform genau: `M4,28 C4,19 14,17 22,19 C27,20 29,23 32,23 C35,23 37,20 42,19 C50,17 60,19 60,28 C60,39 50,47 42,45 C37,44 35,39 32,39 C29,39 27,44 22,45 C14,47 4,39 4,28 Z`; Augen Ellipsen Mittelpunkt (19,30) und (45,30), Radius 7 × 4,5; Füllregel EvenOdd.
- Tests nacheinander: erst Windows, dann Linux (nie parallel — Speicher). Rauchtest öffnet kurz ein Fenster: vorher ankündigen.
- Dateien nie mit PowerShell Get-/Set-Content umschreiben (Umlaute).
- Push, Tag und Veröffentlichen: Push + Tag sind von JMX freigegeben (2026-12-13); veröffentlichen tut JMX selbst.

## Review Focus

1. Logo in 16 px (Taskleiste, .ico): Augenlöcher müssen noch sichtbar sein — Bild `mascoro-16.png` ansehen.
2. Dunkler Stil: Maske in Akzentfarbe auf dunklem Grund sichtbar — Bildschirmfoto `*-dunkel.png` der Kopfzeile ansehen.
3. Seitenverhältnis: Kontrolle ist nicht quadratisch → `Draw` nutzt `Math.Min`; unverändert lassen.
4. `DocumentationTests` prüft Versionsangaben — alle Stellen mit 1.2.0 (außer historischen CHANGELOG-/Berichtseinträgen) auf 1.2.1.
5. Vorschaubild enthält das Logo → nach Veröffentlichung neu auf GitHub hochladen.

---

### Task 1: Augenmaske im Code

**Files:**
- Modify: `src/Mascoro.UI/Controls/LogoMark.cs`
- Test: `tests/Mascoro.UI.Tests/IconExportTests.cs`

**Interfaces:**
- Consumes: `AppIcons.RenderPng(int size, Stream target)`
- Produces: `LogoMark.Draw(DrawingContext, double size, IBrush)` (Signatur unverändert)

- [ ] **Step 1: Failing test** `Logo_is_an_eye_mask` (`[AvaloniaFact]`): `RenderPng(64)`, Pixel per `Bitmap.CopyPixels` lesen, Alphawert prüfen:
  durchsichtig (Alpha 0) bei (19,30), (45,30), (32,8), (32,56); gefärbt (Alpha > 200) bei (32,30), (6,28), (58,28).
- [ ] **Step 2:** `dotnet test tests/Mascoro.UI.Tests --filter Logo_is_an_eye_mask` → FAIL (Stellwand füllt (19,30)).
- [ ] **Step 3:** Geometrie aus den Global Constraints als eine `PathGeometry` mit `FillRule.EvenOdd`, ohne zweite Deckkraft; Kommentar „Augenmaske“.
- [ ] **Step 4:** Test → PASS; `Icons_match_the_logo`, `Rendered_logo_is_not_empty` grün.
- [ ] **Step 5: Mutationsprobe:** Augen-Ellipsen entfernen → Test rot; Datei zurück, `os.utime` setzen.

### Task 2: Bilder, Texte, Version 1.2.1

**Files:**
- Modify: `src/Mascoro.UI/Assets/*` (erzeugt), `docs/handbuch/bilder/*`, `docs/handbook/images/*`, `docs/site/**` (erzeugt), `llms-full.txt`
- Modify: `docs/architecture.md` (Zeile LogoMark: „Augenmaske“), `Directory.Build.props`, `CHANGELOG.md`, `CITATION.cff`,
  `docs/site/index.html`, `docs/site/en/index.html`, `docs/handbuch/installation.md`, `docs/handbook/installation.md`

- [ ] **Step 1:** `MASCORO_WRITE_ICONS=1 dotnet test tests/Mascoro.UI.Tests --filter Icons_match_the_logo`; `mascoro-16.png` und `-256.png` ansehen.
- [ ] **Step 2:** `MASCORO_WRITE_SCREENSHOTS=1 dotnet test tests/Mascoro.UI.Tests --filter Every_page_renders`, dann `python scripts/make-media.py`; Vorschaubild ansehen.
- [ ] **Step 3:** Version 1.2.0 → 1.2.1 an den genannten Stellen; CHANGELOG-Eintrag 1.2.1 „Neues Logo: Augenmaske“ (DE/EN wie bisherige Einträge).
- [ ] **Step 4:** Volle Tests Windows (`dotnet test Mascoro.sln > win-logo.log`), danach Linux (`scripts/test-linux.sh`) → alle grün.
- [ ] **Step 5:** Commit „New logo: eye mask (version 1.2.1)“, push, Tag `v1.2.1` pushen; Release-Lauf abwarten, Notes DE/EN setzen.
- [ ] **Step 6:** JMX veröffentlicht; Vorschaubild über Chrome neu hochladen; mac-check.yml mit tag=v1.2.1; CLAUDE.md + WEITER.md nachtragen.
