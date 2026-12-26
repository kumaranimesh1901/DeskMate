#!/bin/bash
# Fails when a built DeskMate.app has lost a protection or gained an ability. Runs before every disk image is made.
#   Scripts/security-check.sh path/to/DeskMate.app
set -euo pipefail
app="$1"; config="$(cd "$(dirname "$0")/.." && pwd)/Config"; bad=0
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
no() { echo "error: $1"; bad=1; }

codesign -d --entitlements - --xml "$app" > "$work/raw" 2>/dev/null
[ -s "$work/raw" ] || printf '<plist version="1.0"><dict/></plist>' > "$work/raw"
plutil -convert json -o "$work/has" "$work/raw"
plutil -convert json -o "$work/wants" "$config/DeskMate.entitlements"
for f in has wants; do tr '{},' '[\n*]' < "$work/$f" | sort > "$work/$f.txt"; done
cmp -s "$work/has.txt" "$work/wants.txt" || no "The entitlements differ from Config/DeskMate.entitlements: $(cat "$work/has")"

codesign -dv "$app" 2>&1 | grep -E '^CodeDirectory.*flags=.*runtime' >/dev/null || no "The hardened runtime is off."

plist="$app/Contents/Info.plist"
for key in CFBundleURLTypes CFBundleDocumentTypes NSServices NSAppTransportSecurity NSAppleScriptEnabled NSCameraUsageDescription NSMicrophoneUsageDescription NSAppleEventsUsageDescription; do
  if plutil -extract "$key" raw -o - "$plist" >/dev/null 2>&1; then no "Info.plist now has $key."; fi
done

binary="$app/Contents/MacOS/DeskMate"
otool -L "$binary" > "$work/libraries"; nm -u "$binary" > "$work/uses"; strings - "$binary" > "$work/strings"
others="$(tail -n +2 "$work/libraries" | awk '{print $1}' | grep -vE '^(/System/Library/|/usr/lib/)' || true)"
[ -z "$others" ] || no "The app loads code that is not part of macOS: $others"
# Functions that start programs, listen for connections, watch the keyboard or record the screen.
# shellcheck disable=SC2016
banned="$(grep -E '_(system|popen|fork|execv[pe]*|posix_spawnp?|listen|accept|CGEventTapCreate|AXUIElement[A-Za-z]+|CGWindowListCreateImage|CGDisplayStream[A-Za-z]+|OSAExecute)$|_OBJC_CLASS_\$_(NSTask|NSAppleScript|SCStream|AVCaptureSession|NSXPCListener|NSPasteboard)$' "$work/uses" || true)"
[ -z "$banned" ] || no "The app now uses: $banned"
if grep -q 'addGlobalMonitorForEvents' "$work/strings"; then no "The app now watches input meant for other apps."; fi

[ "$bad" = 0 ] || exit 1
echo "Sandbox, hardened runtime, permissions and libraries are as expected."
