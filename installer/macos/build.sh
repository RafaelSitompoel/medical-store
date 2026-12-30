#!/usr/bin/env bash
# Pakai: build.sh osx-arm64|osx-x64   (dijalankan di macOS)
# Penandatanganan publik (opsional): set MAC_SIGN_IDENTITY, APPLE_ID, APPLE_TEAM_ID, APPLE_APP_PASSWORD
set -euo pipefail
RID=$1
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
VERSION=$(tr -d '[:space:]' < "$ROOT/VERSION")
OUT=$ROOT/out/release; PUB=$ROOT/out/$RID
case $RID in
  osx-arm64) DMG=$OUT/MedicalStore-AppleSilicon-arm64.dmg ;;
  osx-x64)   DMG=$OUT/MedicalStore-Intel-x64.dmg ;;
  *) echo "RID tidak dikenal"; exit 1 ;;
esac
mkdir -p "$OUT"
dotnet publish "$ROOT/desktop/MedicalStore.App" -c Release -r $RID --self-contained true -o "$PUB"
STAGE=$ROOT/out/dmg-$RID; APP=$STAGE/MedicalStore.app
rm -rf "$STAGE"; mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp -R "$PUB/." "$APP/Contents/MacOS/"
chmod +x "$APP/Contents/MacOS/MedicalStore"
cp "$ROOT/branding/application.icns" "$APP/Contents/Resources/"
cat > "$APP/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleName</key><string>Medical Store</string>
  <key>CFBundleIdentifier</key><string>id.sehatkita.medicalstore</string>
  <key>CFBundleExecutable</key><string>MedicalStore</string>
  <key>CFBundleIconFile</key><string>application.icns</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>$VERSION</string>
  <key>CFBundleVersion</key><string>$VERSION</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST
IDENTITY=${MAC_SIGN_IDENTITY:--}
if [ "$IDENTITY" = "-" ]; then
  codesign --force --deep --sign - "$APP"          # tanda tangan ad-hoc
else
  codesign --force --deep --options runtime --timestamp --entitlements "$ROOT/installer/macos/entitlements.plist" --sign "$IDENTITY" "$APP"
fi
codesign --verify --deep --strict "$APP"
ln -s /Applications "$STAGE/Applications"
cp "$ROOT/installer/macos/CARA-UNINSTALL.txt" "$STAGE/"
hdiutil create -volname "Medical Store" -srcfolder "$STAGE" -ov -format UDZO "$DMG"
if [ "$IDENTITY" != "-" ] && [ -n "${APPLE_APP_PASSWORD:-}" ]; then
  xcrun notarytool submit "$DMG" --apple-id "$APPLE_ID" --team-id "$APPLE_TEAM_ID" --password "$APPLE_APP_PASSWORD" --wait
  xcrun stapler staple "$DMG"
fi
