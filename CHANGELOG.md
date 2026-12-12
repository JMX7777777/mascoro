# Changelog

All notable changes are documented here. Format: [Keep a Changelog](https://keepachangelog.com/), versions: [SemVer](https://semver.org/).

## [1.1.0] – 2026-12-12

### Added
- English user interface. Choose the language on the welcome page or under Settings → Appearance (Automatic follows the system); the switch takes effect at once, without signing out.
- Markers follow the screen language (`[Email 1 · K7Q2]` / `[E-Mail 1 · K7Q2]`); getting an answer back understands both. Built-in industry packages have English labels.
- Messages, dates and numbers, the activity log and the licence list in both languages.
- English handbooks with English screenshots (`docs/handbook/`); README and website show English pictures.

### Changed
- German stays the main language; nothing changes for existing German users. The activity log keeps storing details in German (evidence never changes) and translates them only for display.

## [1.0.1] – 2026-12-12

### Fixed
- macOS: the menu bar shows “Mascoro” instead of “Avalonia Application”.
- Release build: the macOS disk image is retried when macOS reports the device as busy.
- Closing Mascoro during an analysis could crash it: the AI model is now freed only after the last running analysis.
- Release tests: AI tests run in a separate process. On Linux with Intel AMX processors the .NET runtime crashed after AI use when converting a null access into an exception (known limitation, see report P11).

### Changed
- README and website now start in German, like the program and its screenshots; the English version says so openly.

### Added
- Release check that opens the published macOS installers on Apple-chip and Intel Macs and starts Mascoro.

## [1.0.0] – 2026-12-12

First public version.

### Added
- Protect documents in three steps (file → check → share) and restore the AI's answer locally.
- Formats: Word, Excel, PDF, text, CSV, RTF, e-mail (.eml), scans (offline OCR with Tesseract).
- Detection with rules plus a local AI model (names); re-identification check with 27 attack patterns; three security levels.
- Markers like `[Person 1 · K7Q2]` that survive small changes by the AI; damaged markers are repaired or rejected, never guessed.
- Learning: values marked in addition are recognised next time; forgotten after 365 days without a hit.
- Industry packages (utilities, law firms, medical practices), JSON import, own terms with live test line.
- Roles with separate keys (editor, admin, read-only), tamper-evident audit log, compliance report with check anchor.
- Encrypted backup, four-eyes restore, two-part emergency key; retention period for the history.
- Three looks (light, dark, warm) and automatic; guided first start.
- Installers: Windows (per user, no admin rights), Linux (.deb, AppImage), macOS (.dmg).
