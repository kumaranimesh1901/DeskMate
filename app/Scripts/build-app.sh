#!/bin/bash
# Builds dist/DeskMate.app without opening Xcode.
#   Scripts/build-app.sh          build
#   Scripts/build-app.sh --run    build and start
# SIGN_IDENTITY="Developer ID Application: …" signs for distribution. Without it the app is signed for this Mac only.
set -euo pipefail
cd "$(dirname "$0")/.."
[ "$(uname)" = Darwin ] || { echo "This script needs macOS."; exit 1; }

swift build -c release --arch arm64
bin="$(swift build -c release --arch arm64 --show-bin-path)/DeskMate"
app="dist/DeskMate.app"
rm -rf "$app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp "$bin" "$app/Contents/MacOS/DeskMate"
cp Config/Info.plist "$app/Contents/Info.plist"
cp Config/AppIcon.icns Config/container-migration.plist "$app/Contents/Resources/"
cp -R Resources/Characters Resources/Wardrobe Resources/Sounds "$app/Contents/Resources/"
printf 'APPL????' > "$app/Contents/PkgInfo"
xattr -cr "$app"

if [ -n "${SIGN_IDENTITY:-}" ]; then
  codesign --force --options runtime --entitlements Config/DeskMate.entitlements --timestamp --sign "$SIGN_IDENTITY" "$app"
else
  codesign --force --options runtime --entitlements Config/DeskMate.entitlements --sign - "$app"
fi
codesign --verify --strict "$app"
echo "Built $app"
if [ "${1:-}" = --run ]; then open "$app"; fi
