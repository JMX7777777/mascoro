# Contributing to Mascoro

Thank you for helping! Mascoro protects personal data, so a few rules are stricter than usual.
*(Deutsch: Beiträge auf Deutsch sind genauso willkommen.)*

## Ground rules

- **Never put real personal data** in issues, test files or screenshots. Use invented names (the test catalogues show how).
- **Fail closed:** if something goes wrong while protecting a document, Mascoro stops and outputs nothing. Keep it that way.
- **Offline:** no component may open network connections (`OfflineGuaranteeTests` checks this).
- **Test first:** every change starts with a failing test (TDD). Warnings are errors (`TreatWarningsAsErrors`).
- **All platforms:** Windows, macOS and Linux (x64 and ARM64). No Windows-only APIs, paths via `Path.Combine`.
- User interface texts live in `src/Mascoro.Presentation/Resources/UiText.resx` (German, informal "du").

## Getting started

```bash
bash scripts/download-models.sh            # Windows: powershell -File scripts\download-models.ps1
dotnet test Mascoro.sln                   # needs Tesseract with German language data for the OCR tests
dotnet run --project src/Mascoro.UI
```

Architecture overview: [docs/architecture.md](docs/architecture.md). Security design: [docs/security-concept.md](docs/security-concept.md).

## Pull requests

1. One topic per pull request, with tests.
2. `dotnet test Mascoro.sln` is green on your machine.
3. Describe *why*, not only *what*. If behaviour visible to users changes, update the handbooks in `docs/handbuch/`
   (screenshots: `MASCORO_WRITE_SCREENSHOTS=1 dotnet test tests/Mascoro.UI.Tests --filter Every_page_renders`).

## Industry packages

New industry packages are very welcome — see the format in the [admin guide](docs/handbuch/admin.md#branchenpakete).
Please include example texts (invented!) that show what the package finds and what it must not touch.
