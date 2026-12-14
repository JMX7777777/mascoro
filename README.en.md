<p align="center">
  <img src="src/Mascoro.UI/Assets/mascoro-128.png" alt="Mascoro logo" width="96">
</p>

<h1 align="center">Mascoro</h1>

<p align="center"><b>Share documents with AI — without sharing personal data.</b></p>

<p align="center">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-blue"></a>
  <img alt="Platforms" src="https://img.shields.io/badge/platforms-Windows%20%7C%20macOS%20%7C%20Linux-informational">
  <img alt="Works offline" src="https://img.shields.io/badge/works-100%25%20offline-success">
  <a href="https://github.com/JMX7777777/mascoro/actions/workflows/release.yml"><img alt="Tests" src="https://github.com/JMX7777777/mascoro/actions/workflows/release.yml/badge.svg"></a>
</p>

<p align="center"><a href="README.md">🇩🇪 Deutsche Fassung (Hauptfassung)</a></p>

Mascoro replaces names, addresses, phone numbers, bank details and other personal data with markers like
`[Person 1 · K7Q2]` **before** you paste a text into ChatGPT, Copilot or any other AI. When the answer comes back, Mascoro puts the
real data back in — locally. Nothing leaves your computer.

> **Language:** Mascoro speaks English and German – choose on the welcome page or under Settings → Appearance.
> Markers follow the language too (`[Email 1 · K7Q2]` / `[E-Mail 1 · K7Q2]`); getting an answer back understands both.

![Protect, check, share, get back](docs/handbook/images/demo.gif)

## Download

| Windows | macOS | Linux |
|---|---|---|
| [Installer (.exe)](https://github.com/JMX7777777/mascoro/releases/latest) — x64 and ARM64, no admin rights needed | [Disk image (.dmg)](https://github.com/JMX7777777/mascoro/releases/latest) — Apple silicon and Intel | [.deb](https://github.com/JMX7777777/mascoro/releases/latest) or [AppImage](https://github.com/JMX7777777/mascoro/releases/latest) — x64 and ARM64 |

The installers are not signed with a paid certificate, so Windows and macOS show a warning on first start —
see the [installation guide](docs/handbook/installation.md) for the two clicks it takes. Checksums: `SHA256SUMS.txt` in every release.

## How it works

1. **Protect** – drop a Word, Excel, PDF, e-mail or scanned file into Mascoro. It finds personal data with rules **and** a small
   local AI model, then attacks its own result to check whether someone could still guess who it is about.
2. **Share** – copy the protected text into the AI of your choice and ask your question.
3. **Get back** – paste the AI's answer. Mascoro restores the real names and numbers, even if the AI slightly changed a marker.

The mapping between markers and real data is stored **encrypted on your computer** (AES-256-GCM, keys derived with Argon2id).

## Why Mascoro

| | Mascoro | Manual redaction | Cloud "PII filters" |
|---|---|---|---|
| Data stays on your device | ✔ | ✔ | ✘ |
| Gets the real data back into the AI's answer | ✔ | ✘ | partly |
| Checks the result for re-identification (27 attack patterns) | ✔ | ✘ | rarely |
| Learns what you mark additionally | ✔ | ✘ | varies |
| Industry packages (utilities, law firms, medical practices) + your own terms | ✔ | ✘ | varies |
| Roles, tamper-evident audit log, four-eyes backup restore | ✔ | ✘ | varies |
| Free and open source | ✔ | ✔ | rarely |

## Features

- Reads **Word, Excel, PDF, text, CSV, RTF, e-mail (.eml)** and **scans** (OCR with Tesseract, offline)
- Three security levels: at most 10 %, 5 % or 1 % estimated chance to guess the person
- **Roles**: editor (protects and restores), admin (accounts, backup — cannot restore real data), read-only
- **Learns**: values you mark in addition are recognised automatically next time — forgotten after a year without a hit
- **Industry packages** and **your own terms** with a live test line; import packages as JSON
- **Tamper-evident audit log** with compliance report; **encrypted backup** with four-eyes restore and a two-part emergency key
- **Isolated file reader**: files are read in a separate, short-lived process with time and memory limits — a crafted or
  broken file can no longer crash Mascoro
- **Less precise details**: place, date and job can become rough details (“small town in Lower Saxony”, “day in March 2026”,
  “skilled trade”) – because together they often reveal who is meant; companies and organisations become their kind
  (“Stadtwerke Celle” → “energy supplier in Lower Saxony”); pet names and rare hobbies are replaced
  (“our cat Moritz” → “our cat [Pet 1 · …]”, “falconry” → “animal hobby”)
- Three looks: light, dark, warm — plus automatic
- User interface and handbooks in English and German

## Honest limits

- Mascoro finds a lot, but **not guaranteed everything**. Look at the markers before sharing.
- Recognition is measured on German and English test texts (English: 97 % on an independent test set); other languages are not measured.
- The re-identification check is an estimate, not a proof. Mascoro handles special events only through place and date,
  and deliberately leaves common hobbies (football, hiking) – together they can also reveal a person.
- Images inside documents (photos, signatures) are not protected — text only. Output is plain text, not the original format.
- No signed installers, no auto-update (by design: Mascoro never goes online).
- Not a certification. The [compliance matrix](docs/compliance/compliance-matrix.md) maps GDPR, NIS2, ISO 27001/27019 requirements
  to what Mascoro does — and what the operator still has to do.

## FAQ

**How can I use ChatGPT with customer data and stay GDPR compliant?**
Remove the personal data before it leaves your organisation. Mascoro does that locally and gives you the real data back in the answer.
You remain responsible for the processing — Mascoro is a tool, not legal advice.

**Does the AI ever see the real names?** No. It only sees markers like `[Person 1 · K7Q2]`.

**Does Mascoro need the internet or an account?** No. Everything, including the name recognition model, runs on your computer.

**Which AI can I use?** Any — ChatGPT, Microsoft Copilot, Claude, Gemini, a local model. Mascoro only works with text you copy and paste.

## Documentation

- [User guide](docs/handbook/user.md) · [Admin guide](docs/handbook/admin.md) · [Installation](docs/handbook/installation.md)
- German: [Benutzer](docs/handbuch/benutzer.md) · [Admin](docs/handbuch/admin.md) · [Installation](docs/handbuch/installation.md)
- Technical documents (German): [Architecture](docs/architecture.md) · [Security concept](docs/security-concept.md) · [Threat model](docs/threat-model.md)
- Compliance (German): [Compliance matrix](docs/compliance/compliance-matrix.md) · [DPIA template](docs/compliance/dsfa-vorlage.md)

## Contributing

Issues and pull requests are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md). Security problems: please follow [SECURITY.md](SECURITY.md)
instead of opening a public issue.

## License

[MIT](LICENSE). Third-party components and their licenses: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
