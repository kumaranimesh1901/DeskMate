#!/bin/bash
# Checks what the sandbox in Config/DeskMate.entitlements really stops on this Mac, with and without it. Changes nothing permanently.
set -euo pipefail
cd "$(dirname "$0")/.."
work="$(mktemp -d)"; private="$HOME/deskmate-probe-$$.txt"
trap 'rm -rf "$work" "$private"' EXIT
echo "private" > "$private"
app="$work/Probe.app"; mkdir -p "$app/Contents/MacOS"
swiftc -O -o "$app/Contents/MacOS/Probe" Scripts/sandbox-probe.swift
cat > "$app/Contents/Info.plist" <<'P'
<?xml version="1.0" encoding="UTF-8"?>
<plist version="1.0"><dict><key>CFBundleIdentifier</key><string>com.deskmate.probe</string><key>CFBundleExecutable</key><string>Probe</string><key>CFBundlePackageType</key><string>APPL</string><key>LSUIElement</key><true/></dict></plist>
P
codesign --force --options runtime --sign - "$app"
echo "--- Without the sandbox"; "$app/Contents/MacOS/Probe" "$private" | tee "$work/without"
codesign --force --options runtime --entitlements Config/DeskMate.entitlements --sign - "$app"
echo "--- With DeskMate's sandbox"; "$app/Contents/MacOS/Probe" "$private" | tee "$work/with"
grep -q '^done' "$work/with" || { echo "error: The probe did not finish."; exit 1; }
grep -q '^yes read a private file$' "$work/without" || { echo "error: The probe proves nothing: it fails without the sandbox too."; exit 1; }
if grep -v NEEDED "$work/with" | grep '^yes'; then echo "error: The sandbox allowed the above."; exit 1; fi
if grep NEEDED "$work/with" | grep '^no'; then echo "error: The sandbox blocks something DeskMate needs."; exit 1; fi
