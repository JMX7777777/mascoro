# Mascoro installieren

Mascoro ist kostenlos und läuft auf Windows, macOS und Linux (jeweils Intel/AMD und ARM). Die Installer enthalten das KI-Modell für
die Namenserkennung – nach der Installation braucht Mascoro **kein Internet**.

Download: Seite **Releases** des Projekts auf GitHub. Zu jeder Datei steht eine Prüfsumme in `SHA256SUMS.txt`.

> **Warum warnt mein System?** Die Installer sind nicht mit einem gekauften Zertifikat signiert (Mascoro ist kostenlos). Windows
> und macOS warnen deshalb beim ersten Start. Prüfe die Prüfsumme und folge den Schritten unten.

## Prüfsumme kontrollieren (empfohlen)

| System | Befehl |
|---|---|
| Windows (PowerShell) | `Get-FileHash .\Mascoro-1.2.0-windows-x64-setup.exe -Algorithm SHA256` |
| macOS | `shasum -a 256 Mascoro-1.2.0-macos-arm64.dmg` |
| Linux | `sha256sum mascoro_1.2.0_amd64.deb` |

Die Ausgabe muss mit der Zeile in `SHA256SUMS.txt` übereinstimmen.

## Windows

1. `Mascoro-<Version>-windows-x64-setup.exe` herunterladen (ARM-Geräte wie Surface Pro X: `…-arm64-setup.exe`).
2. Doppelklicken. Erscheint **„Der Computer wurde durch Windows geschützt“** (SmartScreen):
   **„Weitere Informationen“** → **„Trotzdem ausführen“**.
3. Der Installer braucht **keine Administratorrechte**; er installiert nach `%LOCALAPPDATA%\Programs\Mascoro` und legt einen
   Startmenü-Eintrag an.

Die Texterkennung für Scans (Tesseract, mit deutschen Sprachdaten) ist enthalten.

**Deinstallieren:** Einstellungen → Apps → Mascoro. Mascoro fragt danach, ob auch deine Daten gelöscht werden sollen –
**Voreinstellung „Nein“**. Ohne Sicherung sind gelöschte Daten für immer verloren.

## macOS

1. `Mascoro-<Version>-macos-arm64.dmg` (Apple-Chip M1/M2/…) oder `…-macos-x64.dmg` (Intel) herunterladen.
2. Öffnen und **Mascoro** in den Ordner **Programme** ziehen.
3. Beim ersten Start meldet macOS, dass der Entwickler nicht verifiziert ist (Gatekeeper):
   im Finder **Rechtsklick auf Mascoro → Öffnen → Öffnen**. Bei neueren macOS-Versionen alternativ:
   Systemeinstellungen → Datenschutz & Sicherheit → **„Dennoch öffnen“**.
4. Für Scans Tesseract über [Homebrew](https://brew.sh) installieren: `brew install tesseract tesseract-lang`.
   Ohne Tesseract funktioniert alles außer Scans; Mascoro sagt dann, was fehlt.

## Linux

### Debian, Ubuntu, Linux Mint (.deb)

```bash
sudo apt install ./mascoro_1.2.0_amd64.deb      # ARM: mascoro_1.2.0_arm64.deb
```

`apt` installiert Tesseract mit deutschen Sprachdaten und die nötigen Bibliotheken automatisch. Start über das Anwendungsmenü oder
mit `mascoro`. Entfernen: `sudo apt remove mascoro` (deine Daten in `~/.local/share/Mascoro` bleiben).

### Andere Distributionen (AppImage)

```bash
chmod +x Mascoro-1.2.0-linux-x86_64.AppImage
./Mascoro-1.2.0-linux-x86_64.AppImage
```

Für Scans Tesseract über die Paketverwaltung installieren, z. B. `sudo dnf install tesseract tesseract-langpack-deu` (Fedora) oder
`sudo pacman -S tesseract tesseract-data-deu` (Arch). Manche Systeme brauchen für AppImages zusätzlich `libfuse2`.

## Aktualisieren

Neue Version einfach über die alte installieren. Deine Daten (Zuordnungen, Konten, Protokoll, Verlauf) bleiben erhalten. Vorher
sicherheitshalber eine Sicherung erstellen (Admin → Sicherung).

## Aus dem Quellcode bauen

Voraussetzungen: [.NET SDK](https://dotnet.microsoft.com) in der Version aus `global.json`, Tesseract mit deutschen Sprachdaten.

```bash
git clone https://github.com/JMX7777777/mascoro.git
cd mascoro
bash scripts/download-models.sh          # Windows: powershell -File scripts\download-models.ps1
dotnet run --project src/Mascoro.UI
```

Installer selbst bauen: `scripts/publish.ps1` (Windows, braucht Inno Setup 6) bzw. `bash scripts/publish.sh` (Linux/macOS).
Tests: `dotnet test Mascoro.sln`.

---

Mascoro selbst veröffentlichen (für Betreuer): [veroeffentlichen.md](veroeffentlichen.md).
