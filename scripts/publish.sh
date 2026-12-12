#!/usr/bin/env bash
# Baut Mascoro für Linux bzw. macOS: dotnet publish (self-contained) + KI-Modell → .deb/AppImage bzw. .dmg.
# Aufruf: bash scripts/publish.sh [runtime …]   (Standard: linux-x64 linux-arm64 unter Linux, osx-x64 osx-arm64 unter macOS)
# Braucht: .NET SDK (global.json), KI-Modell (wird über scripts/download-models.sh geladen und geprüft);
#   Linux: dpkg-deb, für AppImage appimagetool (sonst übersprungen); macOS: hdiutil.
# Ergebnis: artifacts/installer/
set -euo pipefail
REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PROJECT="$REPO/src/Mascoro.UI/Mascoro.UI.csproj"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
command -v dotnet >/dev/null || export PATH="${DOTNET_ROOT:-$HOME/.dotnet}:$PATH"

if [[ $# -gt 0 ]]; then RUNTIMES=("$@")
elif [[ "$(uname -s)" == Darwin ]]; then RUNTIMES=(osx-x64 osx-arm64)
else RUNTIMES=(linux-x64 linux-arm64); fi

# Einzige Versionsquelle: <Version> in Directory.Build.props (hier über das UI-Projekt gelesen)
VERSION="$(dotnet msbuild "$PROJECT" -getProperty:Version | tr -d '[:space:]')"
[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "Version nicht lesbar: '$VERSION'"; exit 1; }
echo "Mascoro $VERSION"

if [[ "$(uname -s)" == Darwin ]]; then DATA="$HOME/Library/Application Support"; else DATA="${XDG_DATA_HOME:-$HOME/.local/share}"; fi
MODEL_DIR="${MASCORO_MODEL_DIR:-$DATA/Mascoro/models/ner-mbert-hrl}"
bash "$REPO/scripts/download-models.sh"

INSTALLER="$REPO/artifacts/installer"
mkdir -p "$INSTALLER"
for RID in "${RUNTIMES[@]}"; do
    OUT="$REPO/artifacts/publish/$RID"
    rm -rf "$OUT"
    dotnet publish "$PROJECT" -c Release -r "$RID" --self-contained -p:DebugType=None -p:DebugSymbols=false -o "$OUT/app"
    mkdir -p "$OUT/models/ner-mbert-hrl"
    cp "$MODEL_DIR"/* "$OUT/models/ner-mbert-hrl/"
    case "$RID" in
        linux-x64)   DEB=amd64; APPIMAGE=x86_64 ;;
        linux-arm64) DEB=arm64; APPIMAGE=aarch64 ;;
        osx-*)       bash "$REPO/installer/macos/build-dmg.sh" "$OUT" "$VERSION" "${RID#osx-}" "$INSTALLER"; continue ;;
        *) echo "Unbekannte Laufzeit $RID"; exit 1 ;;
    esac
    bash "$REPO/installer/linux/build-deb.sh" "$OUT" "$VERSION" "$DEB" "$INSTALLER"
    if command -v "${APPIMAGETOOL:-appimagetool}" >/dev/null; then
        bash "$REPO/installer/linux/build-appimage.sh" "$OUT" "$VERSION" "$APPIMAGE" "$INSTALLER"
    else
        echo "appimagetool fehlt — AppImage für $RID übersprungen"
    fi
done
(cd "$INSTALLER" && { sha256sum * 2>/dev/null || shasum -a 256 *; })
