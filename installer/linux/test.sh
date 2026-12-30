#!/usr/bin/env bash
set -euxo pipefail
ROOT=$(cd "$(dirname "$0")/../.." && pwd); OUT=$ROOT/out/release
export CI=true
export XDG_DATA_HOME=$(mktemp -d)
DB=$XDG_DATA_HOME/MedicalStore/medicalstore.db

chmod +x "$OUT/MedicalStore-x64.AppImage"
"$OUT/MedicalStore-x64.AppImage" --appimage-extract-and-run --smoke
xvfb-run -a timeout 120 "$OUT/MedicalStore-x64.AppImage" --appimage-extract-and-run --ui-check
test -f "$DB"
cp -r "$XDG_DATA_HOME/MedicalStore/shots" "$ROOT/shots"

sudo apt-get install -y "$OUT/MedicalStore-x64.deb"
test -f /usr/share/icons/hicolor/512x512/apps/medicalstore.png
medicalstore --smoke
xvfb-run -a timeout 120 medicalstore --ui-check
test "$(cat $XDG_DATA_HOME/MedicalStore/smoke.txt)" = 2   # data AppImage terbaca oleh paket DEB
sudo apt-get remove -y medicalstore
test ! -e /opt/medicalstore
test -f "$DB"                                             # data pengguna tetap ada

# RPM diuji di Fedora asli
docker run --rm -e CI=true -v "$OUT:/r:ro" fedora:latest bash -euxc \
  'dnf install -y /r/MedicalStore-x64.rpm && medicalstore --smoke && dnf remove -y medicalstore && test ! -e /opt/medicalstore'
