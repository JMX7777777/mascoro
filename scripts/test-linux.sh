#!/usr/bin/env bash
# Führt die komplette Testsuite unter Linux aus (z. B. in WSL), Exitcode ≠ 0 bei Fehlern.
# Aufruf von Windows aus:  wsl -d Ubuntu-24.04 -- bash /mnt/c/<pfad>/mascoro/scripts/test-linux.sh
# Der Code wird ins Linux-Dateisystem kopiert (ohne bin/obj), damit sich Windows- und Linux-Builds
# nicht gegenseitig stören.
set -euo pipefail

SOURCE_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
WORK_DIR="${MASCORO_LINUX_WORKDIR:-$HOME/mascoro-linux}"

export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1

command -v dotnet >/dev/null || { echo "dotnet nicht gefunden (erwartet in $DOTNET_ROOT)"; exit 1; }
# Seit Phase 7: Die OCR-Tests brauchen Tesseract mit deutschen Sprachdaten.
command -v tesseract >/dev/null || { echo "tesseract nicht gefunden — sudo apt install tesseract-ocr tesseract-ocr-deu"; exit 1; }
# Seit Phase 8: Die KI-Tests brauchen das Erkennungsmodell (einmalig ≈ 180 MB, Prüfsummen werden geprüft).
[[ -f "${XDG_DATA_HOME:-$HOME/.local/share}/Mascoro/models/ner-mbert-hrl/model_quantized.onnx" ]]     || { echo "KI-Modell fehlt — bash scripts/download-models.sh"; exit 1; }

mkdir -p "$WORK_DIR"
rsync -a --delete --exclude bin --exclude obj --exclude .vs "$SOURCE_DIR/" "$WORK_DIR/"
cd "$WORK_DIR"

echo "System: $(uname -sm), .NET $(dotnet --version)"

filter=()
# Der Rauchtest startet die echte Desktop-App und braucht eine grafische Sitzung (WSLg bietet eine).
if [[ -z "${DISPLAY:-}${WAYLAND_DISPLAY:-}" ]]; then
    echo "Keine grafische Sitzung: Rauchtest wird übersprungen."
    filter=(--filter "Category!=Smoke")
fi

dotnet test Mascoro.sln -v q "${filter[@]}"
