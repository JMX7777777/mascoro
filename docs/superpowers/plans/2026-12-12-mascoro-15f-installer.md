# Plan 15f — Installer und Auslieferung (Spec §5.6)

**Ziel:** Mascoro lässt sich auf Windows, Linux und macOS wie gewohnt installieren — mit KI-Modell, ohne Download beim Start.

## Entscheidungen (Claude, nach Spec)
- **Eine Versionsquelle:** `<Version>` in `Directory.Build.props` (1.0.0; in 15g aus dem UI-Projekt dorthin verschoben). Skripte lesen sie mit `-getProperty:Version`
  und setzen sie in die Vorlagen ein (`{VERSION}`), nie doppelt gepflegt.
- **Mitgeliefertes zuerst:** KI-Modell unter `<Programm>/models/ner-mbert-hrl` (`NerModelFiles.Locate`), Tesseract unter
  `<Programm>/tesseract` (`TesseractLocator`: eingestellt → mitgeliefert → PATH → übliche Orte), Sprachdaten `tessdata` daneben werden
  ausdrücklich übergeben. Ohne Installer gilt weiter der Benutzerordner (`scripts/download-models`).
- **Windows:** Inno Setup (`installer/windows/Mascoro.iss`), pro Benutzer, `PrivilegesRequired=lowest`, `{localappdata}\Programs\Mascoro`.
  Tesseract (x64, läuft auf ARM64 emuliert) nur mit deu/eng/osd, ohne Trainingswerkzeuge. Deinstallieren fragt nach den Daten
  (Voreinstellung „Nein“, still = nie löschen).
- **Linux:** `.deb` (`/opt/mascoro`, `/usr/bin/mascoro`, Desktop-Eintrag, Symbole; `Depends` Tesseract + X11) und AppImage
  (ohne Tesseract; Hinweis in der App).
- **macOS:** `Mascoro.app` in `.dmg`, Symbol `mascoro.icns` aus dem Vektor-Logo (`AppIcons.WriteIcns`, 16–1024). Nur in GitHub Actions baubar.
- **GitHub Actions** `.github/workflows/release.yml`: Tests auf Windows/Linux/macOS, dann Installer für 6 Laufzeiten, Prüfsummen,
  Release als **Entwurf** bei Tag `v*.*.*`. Angelegt, läuft erst nach dem Hochladen.
- `LICENSE` (MIT, „Mascoro-Mitwirkende“ — nichts Persönliches), `THIRD-PARTY-NOTICES.md`, `.gitignore`.

## Prüfung
- `PackagingTests` (8): Versionsquelle, Windows ohne Admin + Tresor bleibt, Linux-Abhängigkeiten, Desktop-Eintrag, Info.plist,
  `.icns`-Aufbau, Skripte/Workflow für alle 6 Laufzeiten, Lizenzhinweise.
- Echt gebaut und installiert: Windows ARM64 (Installieren, Start, Deinstallieren), Linux ARM64 `.deb` in WSL.

## Bewusst nicht in 15f
- Code-Signatur (keine gekauften Zertifikate), Auto-Update (Offline-Versprechen), Tesseract im AppImage/.dmg,
  Installationshandbuch mit Bildern (15g).
