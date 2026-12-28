#!/bin/bash
# Builds the Android app for phones (and for the emulator) into dist/.
# Needs a .NET SDK with the "android" workload, a Java 21 JDK, and the Android SDK.
# Set DOTNET, JAVA_HOME, and ANDROID_HOME if yours are somewhere else.
set -e
cd "$(dirname "$0")"
DOTNET="${DOTNET:-$HOME/.local/share/dotnet-android/dotnet}"
[ -x "$DOTNET" ] || DOTNET=dotnet
export DOTNET_ROOT="$(dirname "$(readlink -f "$(command -v "$DOTNET")")")"
OUT="artifacts/android"
# Start clean: a build that was interrupted can leave parts of the app out.
rm -rf artifacts/android
"$DOTNET" publish src/BraapSynth.Android/BraapSynth.Android.csproj -c Release -r android-arm64 \
  -p:AndroidSdkDirectory="${ANDROID_HOME:-$HOME/Android/Sdk}" \
  -p:JavaSdkDirectory="${JAVA_HOME:-$HOME/.local/share/jdk-21}" \
  --artifacts-path "$OUT/build" -v quiet
mkdir -p dist
cp "$(find "$OUT/build/publish" -name '*-Signed.apk' | head -1)" "dist/BraapSynth-0.2.0.apk"
ls -la "dist/BraapSynth-0.2.0.apk"
