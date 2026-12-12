#!/usr/bin/env bash
# Lädt das KI-Erkennungsmodell (Phase 8) einmalig herunter und prüft jede Datei per SHA-256.
# Linux:  ~/.local/share/Mascoro/models/ner-mbert-hrl   macOS: ~/Library/Application Support/Mascoro/models/ner-mbert-hrl
# Die App selbst lädt nie etwas aus dem Internet. Prüfsummen = src/Mascoro.Infrastructure/Semantic/NerModelFiles.cs
set -euo pipefail

REVISION=263e82c06569c8c2ac46238a7ae5107598934234
BASE="https://huggingface.co/Xenova/bert-base-multilingual-cased-ner-hrl/resolve/$REVISION"

if [[ "$(uname -s)" == "Darwin" ]]; then
    ROOT="$HOME/Library/Application Support"
else
    ROOT="${XDG_DATA_HOME:-$HOME/.local/share}"
fi
TARGET="${MASCORO_MODEL_DIR:-$ROOT/Mascoro/models/ner-mbert-hrl}"

sha256() { if command -v sha256sum >/dev/null; then sha256sum "$1" | cut -d' ' -f1; else shasum -a 256 "$1" | cut -d' ' -f1; fi; }

FILES=(
    "onnx/model_quantized.onnx 5b65139844be260b624a2a13782b01d122e613d64ce16ed0ba4d82e0b816f1a9"
    "vocab.txt fe0fda7c425b48c516fc8f160d594c8022a0808447475c1a7c6d6479763f310c"
    "config.json 7aa891abae067f95a40f5e2005b3de44824a083f256802934a993d301ec25076"
)

mkdir -p "$TARGET"
for entry in "${FILES[@]}"; do
    read -r source expected <<< "$entry"
    name="$(basename "$source")"
    file="$TARGET/$name"
    if [[ -f "$file" && "$(sha256 "$file")" == "$expected" ]]; then
        echo "vorhanden: $name"
        continue
    fi
    echo "lade: $name"
    curl -fL --proto '=https' --tlsv1.2 -o "$file.part" "$BASE/$source"
    actual="$(sha256 "$file.part")"
    if [[ "$actual" != "$expected" ]]; then
        rm -f "$file.part"
        echo "FEHLER: Prüfsumme von $name stimmt nicht ($actual) — Datei verworfen." >&2
        exit 1
    fi
    mv "$file.part" "$file"
done
echo "Modell bereit: $TARGET"
