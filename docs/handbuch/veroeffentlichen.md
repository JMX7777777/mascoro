# Mascoro veröffentlichen – Checkliste für Betreuer

Diese Liste ist für die Menschen, die Mascoro auf GitHub betreuen. Für Anwender sind die anderen Handbücher da.

## 1. Vor dem ersten Hochladen

- [ ] **Name prüfen.** Ist „Mascoro“ für Software schon als Marke geschützt?
  - Deutschland: [DPMAregister](https://register.dpma.de) → Marken → Einsteigerrecherche, Suchbegriff „Mascoro“,
    Nizza-Klassen **9** (Software) und **42** (Software-Dienste).
  - EU: [TMview](https://www.tmdn.org/tmview) (alle EU-Ämter und EUIPO auf einmal), gleiche Klassen.
  - Ein Eintrag mit gleichem Namen in Klasse 9/42 → vor dem Upload einen anderen Namen wählen.
    Treffer in anderen Klassen (z. B. Möbel) sind in der Regel unkritisch. Im Zweifel fachkundig beraten lassen.
- [ ] `dotnet test Mascoro.sln` grün unter Windows und Linux.
- [ ] `PublishReadinessTests` grün (keine persönlichen Pfade, keine fremden Marken als Behauptung).
- [ ] Interne Arbeitsnotizen (`CLAUDE.md`, `.superpowers/`) nicht mit hochladen oder vorher bereinigen.

## 2. Repository-Einstellungen

| Einstellung | Wert |
|---|---|
| Sichtbarkeit | öffentlich |
| Beschreibung | Share documents with AI – without sharing personal data. Offline, free, Windows/macOS/Linux. |
| Website | `https://jmx7777777.github.io/mascoro/` |
| Social preview (Settings → General) | `docs/site/social-preview.png` (1280×640) |
| Pages (Settings → Pages) | Source: **GitHub Actions** (Workflow `pages.yml`) |
| Security (Settings → Code security) | **Private vulnerability reporting** an (für `SECURITY.md`), Dependabot-Warnungen an |
| Issues | an; Discussions optional |
| Topics | `privacy` `gdpr` `dsgvo` `anonymization` `pseudonymization` `pii` `pii-detection` `data-protection` `chatgpt` `copilot` `llm` `ai-privacy` `redaction` `offline` `desktop-app` `avalonia` `dotnet` `cross-platform` `ocr` |

## 3. Erste Version veröffentlichen

1. Version in `Directory.Build.props` prüfen (und in `CHANGELOG.md`, `CITATION.cff`, Webseite – ein Test wacht darüber).
2. Tag setzen und hochladen: `git tag v1.0.0` und `git push origin v1.0.0`.
3. Der Workflow `release.yml` testet auf Windows, macOS und Linux, baut alle Installer und legt einen **Release-Entwurf** an.
4. Entwurf prüfen: alle Dateien da, `SHA256SUMS.txt` dabei, Text aus `CHANGELOG.md` übernehmen → **Publish release**.
5. Einen Installer je System einmal echt installieren und starten (macOS zum ersten Mal überhaupt).

## 4. Nach dem Upload

- Bilder für Handbuch und Webseite nach Änderungen an der Oberfläche neu erzeugen:
  `MASCORO_WRITE_SCREENSHOTS=1 dotnet test tests/Mascoro.UI.Tests --filter Every_page_renders`, danach
  `python scripts/make-media.py` (Vorführ-GIF, Vorschaubild, Bilder der Webseite, `llms-full.txt`).
- Webseite und `llms.txt` in der [Google Search Console](https://search.google.com/search-console) und bei
  [Bing Webmaster Tools](https://www.bing.com/webmasters) anmelden (Sitemap: `/sitemap.xml`).
- Eintrag in passende Listen vorschlagen, z. B. *awesome-privacy*, *awesome-selfhosted*, *awesome-dotnet*, *awesome-avalonia*.
- Vorstellung auf passenden Plattformen (Fachforen, Datenschutz-Gemeinschaften). Ehrlich bleiben: die Grenzen aus dem README nennen.
