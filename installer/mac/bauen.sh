#!/usr/bin/env bash
# Baut «Assessment Assistent.app» und packt sie als ZIP. Nur auf einem Mac, wegen codesign und ditto.
# Aufruf: installer/mac/bauen.sh <arm64|x64> <Version> <Zielordner>, für Prüfungen mit KONFIGURATION=Debug
set -euo pipefail
arch=$1 version=$2 ziel=$3
cd "$(dirname "$0")/../.."
mkdir -p "$ziel"
bau=$(mktemp -d)
trap 'rm -rf "$bau"' EXIT

dotnet publish src/AssessmentAssistent -c "${KONFIGURATION:-Release}" -r "osx-$arch" --self-contained -p:PublishSingleFile=true -p:DebugType=none -p:Version="$version" -o "$bau/programm"

app="$bau/Assessment Assistent.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
# Neben dem Programm nur, was selbst eine Signatur trägt. Alles andere gehört zu den Ressourcen, siehe Start/Programm.cs.
mv "$bau/programm/AssessmentAssistent" "$bau"/programm/*.dylib "$app/Contents/MacOS/"
mv "$bau/programm/wwwroot" "$bau/programm/regeln" "$bau/programm/listen" "$bau/programm/anleitungen" "$bau/programm/demo" "$bau/programm/sammler" "$app/Contents/Resources/"
cp installer/symbole/AssessmentAssistent.icns "$app/Contents/Resources/"
sed "s/@VERSION@/$version/g" installer/mac/Info.plist > "$app/Contents/Info.plist"

# Ad hoc, ohne Zertifikat: Ohne jede Signatur startet ein Mac mit Apple-Chip das Programm gar nicht.
codesign --force --sign - "$app"/Contents/MacOS/*.dylib
codesign --force --sign - "$app"
codesign --verify --deep --strict "$app"

zip="$ziel/AssessmentAssistent-$version-mac-$arch.zip"
rm -f "$zip"
ditto -c -k --keepParent "$app" "$zip"
echo "$zip"
