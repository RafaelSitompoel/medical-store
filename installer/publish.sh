#!/usr/bin/env bash
# Susun folder Release dan website siap unggah dari installer yang SUDAH lolos uji.
set -euo pipefail
ROOT=$(cd "$(dirname "$0")/.." && pwd); IN=$1
VERSION=$(tr -d '[:space:]' < "$ROOT/VERSION")
mkdir -p $ROOT/Release/{Windows,Linux,macOS,Icons}
cp $IN/MedicalStore-Setup-x64.exe $IN/MedicalStore-Portable-x64.zip $ROOT/Release/Windows/
cp $IN/MedicalStore-x64.AppImage $IN/MedicalStore-x64.deb $IN/MedicalStore-x64.rpm $ROOT/Release/Linux/
cp $IN/MedicalStore-Intel-x64.dmg $IN/MedicalStore-AppleSilicon-arm64.dmg $ROOT/Release/macOS/
cp $ROOT/branding/application.{ico,png,icns,svg} $ROOT/Release/Icons/
(cd $ROOT/Release && find . -type f ! -name SHA256SUMS.txt -exec sha256sum {} + > SHA256SUMS.txt)
cd $ROOT/web
reg() { node tools/add-release.mjs "$1" "$ROOT/Release/$2" "$VERSION"; }
reg win-setup Windows/MedicalStore-Setup-x64.exe
reg win-portable Windows/MedicalStore-Portable-x64.zip
reg linux-appimage Linux/MedicalStore-x64.AppImage
reg linux-deb Linux/MedicalStore-x64.deb
reg linux-rpm Linux/MedicalStore-x64.rpm
reg mac-x64 macOS/MedicalStore-Intel-x64.dmg
reg mac-arm64 macOS/MedicalStore-AppleSilicon-arm64.dmg
npm ci && npm run build
