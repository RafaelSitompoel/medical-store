#!/usr/bin/env bash
set -euxo pipefail
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
DMG=$(ls "$ROOT"/out/release/*.dmg)
export CI=true MEDICALSTORE_DATA=
export HOME_DATA="$HOME/Library/Application Support/MedicalStore"
MNT=$(mktemp -d); APPS=$(mktemp -d)
hdiutil attach "$DMG" -nobrowse -mountpoint "$MNT"
cp -R "$MNT/MedicalStore.app" "$APPS/"
hdiutil detach "$MNT"
BIN="$APPS/MedicalStore.app/Contents/MacOS/MedicalStore"
test -f "$APPS/MedicalStore.app/Contents/Resources/application.icns"
"$BIN" --smoke
"$BIN" --ui-check &
PID=$!; ( sleep 120; kill $PID 2>/dev/null ) & 
wait $PID
"$BIN" --smoke
test "$(cat "$HOME_DATA/smoke.txt")" = 2
rm -rf "$APPS/MedicalStore.app"
test -f "$HOME_DATA/medicalstore.db"
