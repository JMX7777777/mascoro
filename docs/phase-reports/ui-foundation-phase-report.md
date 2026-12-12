# Abschlussbericht: WinUI-3-Grundstruktur

> **Nachtrag Phase 4 (2026-12-04):** Die Oberfläche wurde auf **Avalonia** umgezogen (Ziel: Windows, macOS, Linux;
> Entscheidung JMX). Dadurch ist Risiko R3 (Fenster nicht automatisch testbar) behoben: `tests/Mascoro.UI.Tests` prüft das
> Hauptfenster ohne Bildschirm. Details: `file-engine-phase-report.md`.

**Stand:** 2026-12-04 · **Code:** `src/Mascoro.UI/`, `src/Mascoro.Presentation/` ·
**Tests:** `tests/Mascoro.Presentation.Tests/` (13), `tests/Mascoro.UI.SmokeTests/` (1)

> **Phasennummer:** In `CLAUDE.md` **Phase 3** („WinUI 3 Grundstruktur“). Im Masterplan ist die vollständige
> Oberfläche **Phase 13**; diese Phase legt nur das Gerüst. Gleichzeitig schließt sie das offene
> Abnahmekriterium von **Masterplan-Phase 1: „Anwendung startet fehlerfrei“**.

---

## 1. Lieferumfang

| Baustein | Umsetzung | Nachweis |
|---|---|---|
| Startbare Desktop-App | `Mascoro.UI` als WinUI-3-App (ohne MSIX-Paket, Windows App SDK mitgeliefert), x64 + ARM64 | `App_starts_shows_its_main_window_and_keeps_running` |
| DI beim Start | Reihenfolge laut CLAUDE.md + `AddMascoroPresentation()`, `ValidateOnBuild` (fehlende Abhängigkeit → App startet gar nicht) | `PresentationDiTests` |
| Navigation | 6 Bereiche aus architecture.md §4.5 (Dokumente, Datenschutzprüfung, Vault, Audit-Log, Angriffssimulation, Einstellungen) | `ShellViewModelTests` |
| Moduswahl | Standard 90 % / Erweitert 95 % / KRITIS 99 % + Angriffssimulation Pflicht (Warnhinweis §8a BSIG) | `ShellViewModelTests` |
| Testbare Logik | ViewModels in eigenem Projekt `Mascoro.Presentation` (ohne WinUI) — Entscheidung JMX 2026-12-04 | — |

**Ergebnis:** Abnahme erfüllt — die Anwendung startet fehlerfrei, zeigt ihr Hauptfenster und läuft stabil
(automatisch geprüft; zusätzlich per Screenshot sichtgeprüft). Build 0 Fehler / 0 Warnungen; Gesamtsuite grün
(Core 49, Security 72, Presentation 13, Integration 4, Smoke 1).

Gegenprobe: Ein absichtlich eingebauter Startfehler wird vom Rauchtest erkannt.

---

## 2. Quellcode-Analyse

| # | Prüfpunkt | Ergebnis |
|---|---|---|
| A1 | Kann WinUI die App durch Abwählen (null) in einen ungültigen Zustand bringen? | Abgesichert: null-Auswahl wird ignoriert (Tests) |
| A2 | Kann der KRITIS-Modus still herabgestuft werden? | Abgesichert: null-Modus wird ignoriert (Test) |
| A3 | Logik im Fenster-Code (nicht testbar)? | Nein — `MainWindow` reicht Auswahl nur ans getestete ViewModel weiter |
| A4 | Rechte | `asInvoker` (keine Admin-Rechte), unverändert |
| A5 | Fehlende DI-Registrierung | Fällt beim Start sofort auf (`ValidateOnBuild`) |

Keine Sicherheitslücken gefunden, die in dieser Phase behebbar wären.

---

## 3. Verbleibende Risiken

| # | Risiko | Bewertung | Wo es gelöst wird |
|---|---|---|---|
| R1 | **Der gewählte Modus ist bisher nur Anzeige.** Es gibt noch keine Pipeline, die ihn anwendet; er wird auch nicht gespeichert. Sobald die Pipeline existiert, muss sie den Modus aus einer zentralen Stelle im Application-Layer lesen — sonst könnte KRITIS umgangen werden. | Mittel | Pipeline-Phase (AnonymizeDocument) |
| R2 | Keine zentrale Behandlung unerwarteter Fehler: Die App stürzt ab (Fail-Closed), protokolliert aber nichts | Niedrig | mit Audit-Log / SecureLogger |
| R3 | Die Verdrahtung Fenster ↔ ViewModel (Klick wechselt Bereich/Modus) ist nicht automatisch getestet, nur die ViewModel-Logik und der Start | Niedrig | UI-Automatisierung in der GUI-Phase (Masterplan 13) |
| R4 | Rauchtest braucht eine Desktop-Sitzung (läuft nicht auf einem Server ohne Bildschirm, z.B. GitHub Actions) | Niedrig | beim Einrichten von CI berücksichtigen |
| R5 | App ist nicht signiert, kein Installer | Niedrig | Installer-Phase |
| R6 | Vault ist in der App noch nicht nutzbar (kein Login/Entsperren) | erwartet | Vault-/Login-Ansicht in späterer Phase |

---

## 4. Verbesserungsvorschläge

1. Den gewählten Modus als zentralen Dienst im Application-Layer führen (z.B. `IProcessingModeProvider`) und vom ViewModel nur setzen lassen (löst R1).
2. Globale Fehlerbehandlung mit Audit-Eintrag und verständlicher Meldung an den Benutzer (R2).
3. Mica-Hintergrund und App-Symbol für ein professionelleres Erscheinungsbild.

---

## 5. App starten

```bash
dotnet run --project src/Mascoro.UI -p:Platform=ARM64   # auf dem ARM64-Laptop
dotnet run --project src/Mascoro.UI -p:Platform=x64     # auf x64-Rechnern
```
