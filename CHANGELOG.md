# Changelog

All notable changes are documented here. Format: [Keep a Changelog](https://keepachangelog.com/), versions: [SemVer](https://semver.org/).

## [1.0.0] – unreleased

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
