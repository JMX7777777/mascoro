# Changelog

All notable changes are documented here. Format: [Keep a Changelog](https://keepachangelog.com/), versions: [SemVer](https://semver.org/).

## [1.6.0] – 2026-12-14

### Added
- **Pet names and rare hobbies made less precise.** A pet's name is replaced while the kind of animal stays: "our cat Moritz" →
  "our cat [Pet 1 · …]" (recognised with "my/our …" or "called/named"). Rare hobbies become their group: "falconry" → "animal hobby",
  "archery" → "sports hobby" (9 groups, German and English). Common hobbies done by at least 1 % of people in Germany (football,
  reading, hiking) stay. Same levels as before: suggested in Normal, automatic in Strict and Highest.

### Measured
- Test catalogue: every pet name and rare hobby in 20 German and 10 English sentences was made less precise or was already protected
  as a name; no mistakes in 30 clean sentences with traps; extra time 1.6 %.

## [1.5.0] – 2026-12-14

### Added
- **Organisations made less precise.** Company and organisation names become their kind: "Stadtwerke Celle" → "energy supplier
  in Lower Saxony", "Klinikum Lüneburg" → "hospital in Lower Saxony", "Hansen Electrical Ltd" → "trade business". 17 kinds in German
  and English. The federal state is kept only where at least five of that kind are known (otherwise "in Germany"); Berlin, Hamburg
  and Bremen are never named. Same levels as before: suggested in Normal, automatic in Strict and Highest.
- Names like "Klinikum Lüneburg" are recognised as one organisation even when the AI model only sees the place.

### Changed
- User handbook: new note on what the AI provider still learns from your connection (IP address, account, time).

### Measured
- Test catalogue: 83.3 % of organisations in German texts and 80 % in English texts made less precise, the kind was right every
  time, no mistakes in 30 clean sentences; extra time 3.2 %.

## [1.4.0] – 2026-12-13

### Added
- **Making details less precise.** Research from 2026 shows that AI programs often recognise people from a combination of
  small details such as place, job and date. Mascoro now replaces them with rough details the AI still understands:
  places become size and federal state ("small town in Lower Saxony"), exact dates become month and year, jobs become a job group
  ("skilled trade"). When you get the text back, the original returns.
  - Normal level: suggested on the check page, you tick what to change.
  - Strict and highest level: done automatically; at the highest level only the year of a date is kept.
  - A label always covers at least five places; otherwise Mascoro chooses a rougher one.
- Built-in list of German places (GeoNames, CC BY 4.0) and an own list of about 300 jobs in 12 groups.

### Changed
- The AI model reads the same text only once, so the extra step costs almost no time (measured +1.3 %).
- User handbook: new section on how small details add up, with advice on hobbies, pets and events.

### Measured
- Test catalogue: 93.9 % of places, dates and jobs made less precise in German texts, 100 % in English texts, no mistakes in 40 clean sentences.

## [1.3.0] – 2026-12-13

### Security
- Files are now read in a separate, short-lived reader process (Mascoro starts itself without a window). The reader only gets the
  file content, never its path, and runs with a time limit (2 minutes) and a memory limit (1 GiB). If a crafted or broken file
  crashes or hangs it, Mascoro keeps running and reports that the file cannot be read – nothing is shared.
- Page images of scanned PDFs are taken out in the same reader process.
- This also removes the crash on Linux computers with Intel AMX processors when a damaged PDF was read after an AI analysis.

### Changed
- User handbook: protected documents are pseudonymised, not anonymous – check with your data protection officer before using them as test data.

### Measured
- Extra time per file for starting the reader: about 50 ms.

## [1.2.1] – 2026-12-13

### Changed
- New logo: an eye mask, matching the name Mascoro (from *maschera* / *mask*). It replaces the earlier folding screen. App icons (Windows, macOS, Linux), screenshots, website and preview image are updated.

## [1.2.0] – 2026-12-12

### Added
- Recognition of English texts (UK, US, Ireland): street addresses (“14 Elm Street”), UK postcodes, US city/state/ZIP, PO boxes,
  National Insurance and Social Security numbers, UTR/EIN and VAT numbers, dates of birth and ages in English formats,
  account, invoice, order, policy, claim and other reference numbers, UK/US phone numbers behind a phone keyword.
- Names in English: Mr/Mrs/Ms/Miss/Mx, Dr/Prof without a dot, “Dear …”, “Kind regards”, “Prepared by:” and similar.
- Access data in English: username, login, pw, Wi-Fi password, “the password is …”.
- English test catalogues: E1 (development) and E2 (independent, never used for tuning).

### Measured
- English E1: 34.6 % → over 95 % with the AI model (every type at least 90 %); E2 (independent): 40.5 % → 97.3 %.
- German catalogues unchanged; no false alarms in the English or German test texts.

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
