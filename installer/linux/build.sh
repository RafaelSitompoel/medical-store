#!/usr/bin/env bash
# Butuh: dotnet 10, dpkg-deb, rpmbuild, curl
set -euo pipefail
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
VERSION=$(tr -d '[:space:]' < "$ROOT/VERSION")
OUT=$ROOT/out/release
PUB=$ROOT/out/linux-x64
rm -rf "$ROOT/out/pkg"; mkdir -p "$OUT" "$ROOT/out/pkg"
dotnet publish "$ROOT/desktop/MedicalStore.App" -c Release -r linux-x64 --self-contained true -o "$PUB"
chmod +x "$PUB/MedicalStore"

# tata letak bersama untuk DEB dan RPM
T=$ROOT/out/pkg/tree
mkdir -p $T/opt/medicalstore $T/usr/bin $T/usr/share/applications $T/usr/share/icons/hicolor/512x512/apps
cp -a "$PUB/." $T/opt/medicalstore/
ln -s /opt/medicalstore/MedicalStore $T/usr/bin/medicalstore
cp "$ROOT/installer/linux/medicalstore.desktop" $T/usr/share/applications/
cp "$ROOT/branding/application.png" $T/usr/share/icons/hicolor/512x512/apps/medicalstore.png

D=$ROOT/out/pkg/deb; cp -a $T $D; mkdir -p $D/DEBIAN
cat > $D/DEBIAN/control <<CTRL
Package: medicalstore
Version: $VERSION
Architecture: amd64
Maintainer: SehatKita <noreply@example.invalid>
Depends: libc6, libfontconfig1, libx11-6, libice6, libsm6
Description: Medical Store - toko obat dan alat kesehatan
CTRL
dpkg-deb --root-owner-group --build $D "$OUT/MedicalStore-x64.deb"

cat > $ROOT/out/pkg/medicalstore.spec <<SPEC
Name: medicalstore
Version: $VERSION
Release: 1
Summary: Medical Store
License: Proprietary
AutoReqProv: no
Requires: fontconfig, libX11, libICE, libSM
%global __strip /bin/true
%global _build_id_links none
%global debug_package %{nil}
%description
Aplikasi toko obat dan alat kesehatan.
%install
cp -a $T/. %{buildroot}/
%files
/opt/medicalstore
/usr/bin/medicalstore
/usr/share/applications/medicalstore.desktop
/usr/share/icons/hicolor/512x512/apps/medicalstore.png
SPEC
rpmbuild -bb --define "_topdir $ROOT/out/pkg/rpm" $ROOT/out/pkg/medicalstore.spec
cp $ROOT/out/pkg/rpm/RPMS/x86_64/*.rpm "$OUT/MedicalStore-x64.rpm"

A=$ROOT/out/pkg/AppDir; mkdir -p $A/usr/bin
cp -a "$PUB/." $A/usr/bin/
cp "$ROOT/installer/linux/medicalstore.desktop" $A/
cp "$ROOT/branding/application.png" $A/medicalstore.png
cp "$ROOT/branding/application.png" $A/.DirIcon
printf '#!/bin/sh\nexec "$(dirname "$(readlink -f "$0")")/usr/bin/MedicalStore" "$@"\n' > $A/AppRun
chmod +x $A/AppRun
curl -fsSL -o $ROOT/out/pkg/appimagetool https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage
chmod +x $ROOT/out/pkg/appimagetool
ARCH=x86_64 $ROOT/out/pkg/appimagetool --appimage-extract-and-run $A "$OUT/MedicalStore-x64.AppImage"
