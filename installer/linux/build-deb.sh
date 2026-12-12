#!/usr/bin/env bash
# Baut das Debian-Paket aus einem fertigen Veröffentlichungsordner (scripts/publish.sh ruft das auf).
# Aufbau: /opt/mascoro (Programm + KI-Modell), /usr/bin/mascoro, Desktop-Eintrag, Symbole. Tesseract kommt über Depends.
# Aufruf: build-deb.sh <publish-ordner mit app/ und models/> <version> <amd64|arm64> <ausgabeordner>
set -euo pipefail
SOURCE="$1"; VERSION="$2"; ARCH="$3"; OUTPUT="$4"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"
ROOT="$(mktemp -d)"
trap 'rm -rf "$ROOT"' EXIT

install -d "$ROOT/opt/mascoro" "$ROOT/usr/bin" "$ROOT/usr/share/applications" "$ROOT/usr/share/doc/mascoro" "$ROOT/DEBIAN"
cp -a "$SOURCE/app/." "$ROOT/opt/mascoro/"
cp -a "$SOURCE/models" "$ROOT/opt/mascoro/models"
chmod 755 "$ROOT/opt/mascoro/Mascoro.UI"
ln -s /opt/mascoro/Mascoro.UI "$ROOT/usr/bin/mascoro"
install -m 644 "$HERE/mascoro.desktop" "$ROOT/usr/share/applications/mascoro.desktop"
for size in 16 32 48 64 128 256 512; do
    install -Dm 644 "$REPO/src/Mascoro.UI/Assets/mascoro-$size.png" "$ROOT/usr/share/icons/hicolor/${size}x${size}/apps/mascoro.png"
done
install -m 644 "$REPO/LICENSE" "$ROOT/usr/share/doc/mascoro/copyright"
install -m 644 "$REPO/THIRD-PARTY-NOTICES.md" "$ROOT/usr/share/doc/mascoro/THIRD-PARTY-NOTICES.md"

SIZE="$(du -sk "$ROOT/opt" | cut -f1)"
sed -e "s/{VERSION}/$VERSION/" -e "s/{ARCH}/$ARCH/" -e "s/{SIZE}/$SIZE/" "$HERE/control.template" > "$ROOT/DEBIAN/control"

mkdir -p "$OUTPUT"
dpkg-deb --root-owner-group --build "$ROOT" "$OUTPUT/mascoro_${VERSION}_${ARCH}.deb"
echo "Fertig: $OUTPUT/mascoro_${VERSION}_${ARCH}.deb"
