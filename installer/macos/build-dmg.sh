#!/usr/bin/env bash
# Baut Mascoro.app und verpackt sie in eine .dmg (nur auf macOS: hdiutil). Unsigniert — beim ersten Start Rechtsklick → Öffnen.
# Tesseract kommt über Homebrew (brew install tesseract tesseract-lang); fehlt es, zeigt Mascoro beim Scannen einen Hinweis.
# Aufruf: build-dmg.sh <publish-ordner mit app/ und models/> <version> <x64|arm64> <ausgabeordner>
set -euo pipefail
SOURCE="$1"; VERSION="$2"; ARCH="$3"; OUTPUT="$4"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"
STAGE="$(mktemp -d)"
trap 'rm -rf "$STAGE"' EXIT
APP="$STAGE/Mascoro.app"

mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp -a "$SOURCE/app/." "$APP/Contents/MacOS/"
cp -a "$SOURCE/models" "$APP/Contents/MacOS/models"
cp "$REPO/src/Mascoro.UI/Assets/mascoro.icns" "$APP/Contents/Resources/mascoro.icns"
sed -e "s/{VERSION}/$VERSION/g" "$HERE/Info.plist.template" > "$APP/Contents/Info.plist"
chmod 755 "$APP/Contents/MacOS/Mascoro.UI"
cp "$REPO/LICENSE" "$REPO/THIRD-PARTY-NOTICES.md" "$STAGE/"
ln -s /Applications "$STAGE/Programme"

mkdir -p "$OUTPUT"
hdiutil create -volname "Mascoro $VERSION" -srcfolder "$STAGE" -ov -format UDZO "$OUTPUT/Mascoro-${VERSION}-macos-${ARCH}.dmg"
echo "Fertig: $OUTPUT/Mascoro-${VERSION}-macos-${ARCH}.dmg"
