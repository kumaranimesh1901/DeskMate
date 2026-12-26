#!/bin/bash
# Installs DeskMate from a disk image the way a person would, opens it and checks that it keeps running.
#   Scripts/smoke-test.sh Download/DeskMate.dmg [screenshot.png]
set -euo pipefail
dmg="$1"; shot="${2:-}"
work="$(mktemp -d)"
cleanup() { pkill -x DeskMate || true; hdiutil detach -quiet "$work/disk" 2>/dev/null || true; rm -rf "$work"; }
trap cleanup EXIT

hdiutil attach "$dmg" -nobrowse -readonly -mountpoint "$work/disk"
[ -L "$work/disk/Applications" ] || { echo "error: The Applications shortcut is missing."; exit 1; }
ditto "$work/disk/DeskMate.app" "$work/DeskMate.app"
codesign --verify --deep --strict "$work/DeskMate.app"
lipo -archs "$work/DeskMate.app/Contents/MacOS/DeskMate"

open "$work/DeskMate.app"
sleep 15
[ -z "$shot" ] || screencapture -x "$shot" || echo "warning: No screenshot could be taken."
pgrep -x DeskMate >/dev/null || { echo "error: DeskMate stopped by itself."; exit 1; }
ps -o rss=,%cpu= -p "$(pgrep -x DeskMate | head -1)" | awk '{printf "DeskMate is running: %.0f MB of memory, %s%% CPU\n", $1/1024, $2}'
