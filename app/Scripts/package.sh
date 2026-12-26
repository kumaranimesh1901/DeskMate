#!/bin/bash
# Makes Download/DeskMate.dmg, the file to share with other Macs.
#   In Xcode: choose the "Make Download" scheme and press ⌘B. It passes the app it built.
#   In Terminal: Scripts/package.sh            builds the app first
#
# Without a paid Apple Developer account the app is signed ad hoc: people have to allow it once in
# System Settings > Privacy & Security. With one, this makes a notarised image that opens normally:
#   export SIGN_IDENTITY="Developer ID Application: Your Name (TEAMID)"
#   xcrun notarytool store-credentials deskmate      (once; asks for your Apple ID and an app-specific password)
#   NOTARY_PROFILE=deskmate Scripts/package.sh
set -euo pipefail
cd "$(dirname "$0")/.."
fail() { echo "error: $1"; exit 1; }      # Xcode lists lines that start with "error:"

source_app="${1:-}"
if [ -z "$source_app" ]; then Scripts/build-app.sh; source_app="dist/DeskMate.app"; fi
[ -d "$source_app" ] || fail "DeskMate.app was not built, so there is nothing to package."

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
stage="$work/DeskMate"
app="$stage/DeskMate.app"
binary="$app/Contents/MacOS/DeskMate"
mkdir "$stage"
ditto "$source_app" "$app"

for part in Characters Wardrobe Sounds AppIcon.icns container-migration.plist; do
  [ -e "$app/Contents/Resources/$part" ] || fail "$part is missing from the app."
done
lipo "$binary" -verify_arch arm64 || fail "The app was not built for Apple Silicon."

# Debug symbols contain the folder names of the Mac that built the app.
strip -S -x "$binary"
if LC_ALL=C grep -aqF "$HOME/" "$binary"; then echo "warning: The app still contains the name of your home folder."; fi

# Changing the binary breaks its signature. An app with a broken one is reported as "damaged" and cannot be allowed.
xattr -cr "$app"
if [ -n "${SIGN_IDENTITY:-}" ]; then
  codesign --force --options runtime --entitlements Config/DeskMate.entitlements --timestamp --sign "$SIGN_IDENTITY" "$app"
else
  codesign --force --options runtime --entitlements Config/DeskMate.entitlements --sign - "$app"
fi
codesign --verify --deep --strict "$app" || fail "The app's signature is not valid."
Scripts/security-check.sh "$app" || fail "The app does not have the protections it should have."

# The steps are only needed when macOS blocks the app.
if [ -z "${NOTARY_PROFILE:-}" ]; then cp "Config/How to open DeskMate.txt" "$stage/"; fi
ln -s /Applications "$stage/Applications"
made="$work/DeskMate.dmg"
# hdiutil sometimes reports "Resource busy" while macOS is still scanning the files.
for try in 1 2 3; do
  if hdiutil create -volname DeskMate -srcfolder "$stage" -fs HFS+ -format UDZO -ov "$made"; then break; fi
  [ "$try" -lt 3 ] || fail "The disk image could not be made."
  sleep 3
done
hdiutil verify -quiet "$made" || fail "The disk image is not valid."

if [ -n "${SIGN_IDENTITY:-}" ]; then codesign --timestamp --sign "$SIGN_IDENTITY" "$made"; fi
if [ -n "${NOTARY_PROFILE:-}" ]; then
  xcrun notarytool submit "$made" --keychain-profile "$NOTARY_PROFILE" ${NOTARY_KEYCHAIN:+--keychain "$NOTARY_KEYCHAIN"} --wait
  xcrun stapler staple "$made"
fi

mkdir -p Download
mv -f "$made" Download/DeskMate.dmg
echo "Made $PWD/Download/DeskMate.dmg"
open -R Download/DeskMate.dmg || true      # shows it in Finder
