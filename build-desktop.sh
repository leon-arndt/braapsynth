#!/bin/bash
# Packs the app for Windows (exe) and Linux (deb and a single program) into dist/.
set -e
cd "$(dirname "$0")"
VERSION=0.2.0
mkdir -p dist
# Start clean: a build that was interrupted can leave parts of the app out.
rm -rf artifacts/win-x64 artifacts/linux-x64
publish() {
  dotnet publish src/BraapSynth.Desktop -c Release -r "$1" --self-contained \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true \
    -p:DebugType=none --artifacts-path "artifacts/$1" -v quiet -o "artifacts/$1/out"
}
publish win-x64 &
WINDOWS=$!
publish linux-x64
wait $WINDOWS
cp artifacts/win-x64/out/BraapSynth.exe "dist/BraapSynth-$VERSION.exe"

ROOT=artifacts/deb
rm -rf "$ROOT"
mkdir -p "$ROOT/DEBIAN" "$ROOT/usr/bin" "$ROOT/usr/share/applications" "$ROOT/usr/share/doc/braapsynth"
cp artifacts/linux-x64/out/BraapSynth "$ROOT/usr/bin/braapsynth-app"
chmod 755 "$ROOT/usr/bin/braapsynth-app"
cp LICENSE "$ROOT/usr/share/doc/braapsynth/copyright"
cat > "$ROOT/usr/share/applications/braapsynth.desktop" <<END
[Desktop Entry]
Type=Application
Name=BraapSynth
Comment=Engine sounds, calculated live
Exec=braapsynth-app
Icon=audio-x-generic
Categories=AudioVideo;Audio;
END
cat > "$ROOT/DEBIAN/control" <<END
Package: braapsynth-app
Version: $VERSION
Architecture: amd64
Maintainer: The BraapSynth project
Section: sound
Priority: optional
Depends: libc6, libx11-6, libfontconfig1, libasound2 | libasound2t64
Description: Engine sounds, calculated live
 Choose an engine, open the throttle, and tune the exhaust by ear.
END
dpkg-deb --build --root-owner-group "$ROOT" "dist/braapsynth-app_${VERSION}_amd64.deb" > /dev/null
ls -la dist
