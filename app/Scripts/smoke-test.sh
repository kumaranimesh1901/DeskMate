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

# On GitHub's empty Mac: does an update from a version without the sandbox keep the person's characters?
old="$HOME/Library/Application Support/DeskMate"; moved=
if [ "${CI:-}" = true ] && [ ! -e "$old" ]; then
  moved=yes; mkdir -p "$old/Characters/keep-me"; echo '{"characterSize":1.5}' > "$old/settings.json"
fi

open "$work/DeskMate.app"
sleep 15
[ -z "$shot" ] || screencapture -x "$shot" || echo "warning: No screenshot could be taken."
pgrep -x DeskMate >/dev/null || { echo "error: DeskMate stopped by itself."; exit 1; }
pid="$(pgrep -x DeskMate | head -1)"
if lsof -nP -a -p "$pid" -i 2>/dev/null | grep .; then echo "error: DeskMate opened a network connection by itself."; exit 1; fi
echo "DeskMate has no open ports or connections."
if [ -n "$moved" ]; then
  new="$HOME/Library/Containers/com.deskmate.app/Data/Library/Application Support/DeskMate"
  [ ! -e "$old" ] && [ -d "$new/Characters/keep-me" ] || { echo "error: Characters from an older version were not taken along."; ls -la "$old" "$new" || true; exit 1; }
  echo "Characters and settings from an older version were taken along."
fi
ps -o rss=,%cpu= -p "$(pgrep -x DeskMate | head -1)" | awk '{printf "DeskMate is running: %.0f MB of memory, %s%% CPU\n", $1/1024, $2}'
