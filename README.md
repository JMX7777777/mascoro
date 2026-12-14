<p align="center">
  <img src="src/Mascoro.UI/Assets/mascoro-128.png" alt="Mascoro-Logo" width="96">
</p>

<h1 align="center">Mascoro</h1>

<p align="center"><b>Dokumente mit KI teilen – ohne persönliche Daten zu teilen.</b></p>

<p align="center">
  <a href="LICENSE"><img alt="Lizenz: MIT" src="https://img.shields.io/badge/Lizenz-MIT-blue"></a>
  <img alt="Systeme" src="https://img.shields.io/badge/Systeme-Windows%20%7C%20macOS%20%7C%20Linux-informational">
  <img alt="Offline" src="https://img.shields.io/badge/l%C3%A4uft-100%25%20offline-success">
  <a href="https://github.com/JMX7777777/mascoro/actions/workflows/release.yml"><img alt="Tests" src="https://github.com/JMX7777777/mascoro/actions/workflows/release.yml/badge.svg"></a>
</p>

<p align="center"><a href="README.en.md">🇬🇧 English version</a></p>

Mascoro ersetzt Namen, Adressen, Telefonnummern, Bankdaten und andere persönliche Angaben durch Markierungen wie
`[Person 1 · K7Q2]`, **bevor** du einen Text in ChatGPT, Copilot oder eine andere KI einfügst. Kommt die Antwort zurück, setzt
Mascoro die echten Angaben wieder ein – auf deinem Computer. Nichts verlässt das Gerät.

![Schützen, prüfen, teilen, zurückholen](docs/handbuch/bilder/ablauf.gif)

## Download

| Windows | macOS | Linux |
|---|---|---|
| [Installer (.exe)](https://github.com/JMX7777777/mascoro/releases/latest) – x64 und ARM64, ohne Admin-Rechte | [Disk-Image (.dmg)](https://github.com/JMX7777777/mascoro/releases/latest) – Apple-Chip und Intel | [.deb](https://github.com/JMX7777777/mascoro/releases/latest) oder [AppImage](https://github.com/JMX7777777/mascoro/releases/latest) – x64 und ARM64 |

Die Installer sind nicht mit einem gekauften Zertifikat signiert. Windows und macOS warnen deshalb beim ersten Start – wie es
trotzdem geht, steht im [Installationshandbuch](docs/handbuch/installation.md). Prüfsummen: `SHA256SUMS.txt` in jedem Release.

## So funktioniert es

1. **Schützen** – Word-, Excel-, PDF-, E-Mail- oder Scan-Datei hineinziehen. Mascoro findet persönliche Angaben mit Regeln **und**
   einem kleinen KI-Modell auf deinem Computer und greift danach sein eigenes Ergebnis an: Könnte man die Person noch erraten?
2. **Teilen** – den geschützten Text in die KI deiner Wahl kopieren und die Frage stellen.
3. **Zurückholen** – die Antwort der KI einfügen. Mascoro setzt die echten Namen und Nummern ein, auch wenn die KI eine Markierung
   leicht verändert hat.

Die Zuordnung zwischen Markierungen und echten Angaben liegt **verschlüsselt auf deinem Computer** (AES-256-GCM, Schlüssel aus Argon2id).

## Warum Mascoro

| | Mascoro | Von Hand schwärzen | „PII-Filter“ in der Cloud |
|---|---|---|---|
| Daten bleiben auf dem Gerät | ✔ | ✔ | ✘ |
| Echte Angaben zurück in die KI-Antwort | ✔ | ✘ | teils |
| Prüft das Ergebnis auf Wiedererkennbarkeit (27 Angriffsmuster) | ✔ | ✘ | selten |
| Lernt, was du zusätzlich markierst | ✔ | ✘ | unterschiedlich |
| Branchenpakete (Versorger, Kanzleien, Praxen) + eigene Begriffe | ✔ | ✘ | unterschiedlich |
| Rollen, manipulationssicheres Protokoll, Sicherung nach Vier-Augen-Prinzip | ✔ | ✘ | unterschiedlich |
| Kostenlos und quelloffen | ✔ | ✔ | selten |

## Funktionen

- Liest **Word, Excel, PDF, Text, CSV, RTF, E-Mail (.eml)** und **Scans** (Texterkennung mit Tesseract, offline)
- Drei Sicherheitsstufen: höchstens 10 %, 5 % oder 1 % geschätzte Chance, die Person zu erraten
- **Rollen**: Bearbeiter (schützt und holt zurück), Admin (Konten, Sicherung – kann nicht zurückholen), Nur lesen
- **Lernt**: zusätzlich markierte Werte erkennt Mascoro beim nächsten Mal von selbst – vergessen nach einem Jahr ohne Treffer
- **Branchenpakete** und **eigene Begriffe** mit Testzeile; Pakete als JSON einspielen
- **Manipulationssicheres Protokoll** mit KRITIS-Bericht; **verschlüsselte Sicherung** mit Vier-Augen-Wiederherstellung und
  zweiteiligem Notfallschlüssel
- **Abgeschotteter Datei-Leser**: Dateien werden in einem eigenen, kurzlebigen Prozess gelesen – mit Zeit- und Speichergrenze.
  Eine präparierte oder kaputte Datei kann Mascoro nicht mehr zum Absturz bringen
- **Vergröbern**: Ort, Datum und Beruf werden auf Wunsch zu groben Angaben („Kleinstadt in Niedersachsen“, „Tag im März 2026“,
  „Handwerksberuf“) – denn zusammen verraten sie oft, wer gemeint ist; Firmen und Einrichtungen werden zu ihrer Art
  („Stadtwerke Celle“ → „Energieversorger in Niedersachsen“); Haustiernamen und seltene Hobbys werden ersetzt
  („unser Kater Moritz“ → „unser Kater [Haustier 1 · …]“, „Falknerei“ → „Tierhobby“)
- Drei Stile: Hell, Dunkel, Warm – dazu Automatisch
- Oberfläche und Handbücher auf Deutsch und Englisch (umschaltbar); erkennt auch englische Texte (Anschriften, Postleitzahlen,
  Sozialversicherungs- und Kontonummern aus UK, USA und Irland)

## Ehrliche Grenzen

- Mascoro findet viel, aber **nicht garantiert alles**. Schau dir die Markierungen vor dem Teilen an.
- Die Prüfung auf Wiedererkennbarkeit ist eine Schätzung, kein Beweis. Besondere Erlebnisse erkennt Mascoro
  nur über Ort und Datum, häufige Hobbys (Fußball, Wandern) lässt es bewusst stehen – auch sie können zusammen eine Person verraten.
- Bilder in Dokumenten (Fotos, Unterschriften) werden nicht geschützt – nur Text. Ausgabe ist Text, nicht das Originalformat.
- Keine signierten Installer, keine automatischen Updates (Absicht: Mascoro geht nie ins Internet).
- Keine Zertifizierung. Die [Compliance-Matrix](docs/compliance/compliance-matrix.md) ordnet Anforderungen aus DSGVO, NIS2,
  ISO 27001/27019 zu: was Mascoro leistet – und was der Betreiber selbst tun muss.

## Häufige Fragen

**Wie nutze ich ChatGPT DSGVO-konform mit Kundendaten?**
Indem die persönlichen Angaben entfernt werden, bevor der Text das Haus verlässt. Mascoro macht das auf deinem Computer und setzt die
echten Angaben in der Antwort wieder ein. Die Verantwortung für die Verarbeitung bleibt bei dir – Mascoro ist ein Werkzeug, keine
Rechtsberatung.

**Sieht die KI jemals die echten Namen?** Nein. Sie sieht nur Markierungen wie `[Person 1 · K7Q2]`.

**Braucht Mascoro Internet oder ein Konto bei einem Anbieter?** Nein. Alles, auch das Modell für die Namenserkennung, läuft lokal.

**Welche KI kann ich nutzen?** Jede – ChatGPT, Microsoft Copilot, Claude, Gemini, ein lokales Modell. Mascoro arbeitet mit Text,
den du kopierst und einfügst.

## Dokumentation

- [Handbuch für Bearbeiter](docs/handbuch/benutzer.md) · [Handbuch für Admins](docs/handbuch/admin.md) · [Installation](docs/handbuch/installation.md)
- [Architektur](docs/architecture.md) · [Sicherheitskonzept](docs/security-concept.md) · [Bedrohungsmodell](docs/threat-model.md)
- [Compliance-Matrix](docs/compliance/compliance-matrix.md) · [Vorlage Datenschutz-Folgenabschätzung](docs/compliance/dsfa-vorlage.md)

## Mitmachen

Fehlermeldungen und Verbesserungen sind willkommen – siehe [CONTRIBUTING.md](CONTRIBUTING.md). Sicherheitslücken bitte nach
[SECURITY.md](SECURITY.md) melden, nicht als öffentliches Issue.

## Lizenz

[MIT](LICENSE). Mitgelieferte Fremdkomponenten und ihre Lizenzen: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
