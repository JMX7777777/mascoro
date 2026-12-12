# Installing Mascoro

Mascoro is free and runs on Windows, macOS and Linux (Intel/AMD and ARM each). The installers contain the AI model for
name recognition – after installing, Mascoro needs **no internet**.

Download: the project's **Releases** page on GitHub. Every file has a checksum in `SHA256SUMS.txt`.

> **Why does my system warn me?** The installers are not signed with a purchased certificate (Mascoro is free).
> Windows and macOS therefore warn on the first start. Check the checksum and follow the steps below.

## Checking the checksum (recommended)

| System | Command |
|---|---|
| Windows (PowerShell) | `Get-FileHash .\Mascoro-1.1.0-windows-x64-setup.exe -Algorithm SHA256` |
| macOS | `shasum -a 256 Mascoro-1.1.0-macos-arm64.dmg` |
| Linux | `sha256sum mascoro_1.1.0_amd64.deb` |

The output must match the line in `SHA256SUMS.txt`.

## Windows

1. Download `Mascoro-<version>-windows-x64-setup.exe` (ARM devices such as Surface Pro X: `…-arm64-setup.exe`).
2. Double-click it. If **“Windows protected your PC”** appears (SmartScreen):
   **“More info”** → **“Run anyway”**.
3. The installer needs **no administrator rights**; it installs to `%LOCALAPPDATA%\Programs\Mascoro` and adds a
   Start menu entry.

Text recognition for scans (Tesseract, with German language data) is included.

**Uninstalling:** Settings → Apps → Mascoro. Mascoro then asks whether your data should be deleted too –
**default “No”**. Without a backup, deleted data is lost for good.

## macOS

1. Download `Mascoro-<version>-macos-arm64.dmg` (Apple chip M1/M2/…) or `…-macos-x64.dmg` (Intel).
2. Open it and drag **Mascoro** into the **Applications** folder.
3. On the first start macOS reports that the developer is not verified (Gatekeeper):
   in the Finder **right-click Mascoro → Open → Open**. On newer macOS versions alternatively:
   System Settings → Privacy & Security → **“Open Anyway”**.
4. For scans install Tesseract via [Homebrew](https://brew.sh): `brew install tesseract tesseract-lang`.
   Without Tesseract everything works except scans; Mascoro then tells you what is missing.

## Linux

### Debian, Ubuntu, Linux Mint (.deb)

```bash
sudo apt install ./mascoro_1.1.0_amd64.deb      # ARM: mascoro_1.1.0_arm64.deb
```

`apt` installs Tesseract with German language data and the required libraries automatically. Start it from the
application menu or with `mascoro`. Remove it with `sudo apt remove mascoro` (your data in `~/.local/share/Mascoro` stays).

### Other distributions (AppImage)

```bash
chmod +x Mascoro-1.1.0-linux-x86_64.AppImage
./Mascoro-1.1.0-linux-x86_64.AppImage
```

For scans install Tesseract with your package manager, e.g. `sudo dnf install tesseract tesseract-langpack-deu` (Fedora) or
`sudo pacman -S tesseract tesseract-data-deu` (Arch). Some systems also need `libfuse2` for AppImages.

## Updating

Simply install the new version over the old one. Your data (links, accounts, activity log, history) is kept. To be safe,
create a backup first (Admin → Backup).

## Building from source

Requirements: the [.NET SDK](https://dotnet.microsoft.com) in the version from `global.json`, Tesseract with German language data.

```bash
git clone https://github.com/JMX7777777/mascoro.git
cd mascoro
bash scripts/download-models.sh          # Windows: powershell -File scripts\download-models.ps1
dotnet run --project src/Mascoro.UI
```

Build the installers yourself: `scripts/publish.ps1` (Windows, needs Inno Setup 6) or `bash scripts/publish.sh` (Linux/macOS).
Tests: `dotnet test Mascoro.sln`.

---

Publishing Mascoro (for maintainers, German): [veroeffentlichen.md](../handbuch/veroeffentlichen.md).
