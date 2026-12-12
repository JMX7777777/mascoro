#!/usr/bin/env bash
# Baut ein AppImage (läuft ohne Installation). Tesseract ist NICHT enthalten — fehlt es, zeigt Mascoro beim Scannen einen Hinweis.
# Braucht appimagetool (https://github.com/AppImage/appimagetool) im Suchpfad oder in $APPIMAGETOOL.
# Aufruf: build-appimage.sh <publish-ordner mit app/ und models/> <version> <x86_64|aarch64> <ausgabeordner>
set -euo pipefail
SOURCE="$1"; VERSION="$2"; ARCH="$3"; OUTPUT="$4"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"
TOOL="${APPIMAGETOOL:-appimagetool}"
APPDIR="$(mktemp -d)/Mascoro.AppDir"
trap 'rm -rf "$(dirname "$APPDIR")"' EXIT

install -d "$APPDIR/usr/lib/mascoro"
cp -a "$SOURCE/app/." "$APPDIR/usr/lib/mascoro/"
cp -a "$SOURCE/models" "$APPDIR/usr/lib/mascoro/models"
install -m 644 "$HERE/mascoro.desktop" "$APPDIR/mascoro.desktop"
install -m 644 "$REPO/src/Mascoro.UI/Assets/mascoro-256.png" "$APPDIR/mascoro.png"
cat > "$APPDIR/AppRun" <<'RUN'
#!/bin/sh
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/lib/mascoro/Mascoro.UI" "$@"
RUN
chmod 755 "$APPDIR/AppRun" "$APPDIR/usr/lib/mascoro/Mascoro.UI"

mkdir -p "$OUTPUT"
ARCH="$ARCH" "$TOOL" ${APPIMAGE_RUNTIME:+--runtime-file "$APPIMAGE_RUNTIME"} "$APPDIR" "$OUTPUT/Mascoro-${VERSION}-linux-${ARCH}.AppImage"
echo "Fertig: $OUTPUT/Mascoro-${VERSION}-linux-${ARCH}.AppImage"
