#!/usr/bin/env bash
# Prüft ein Mac-Paket so, wie es beim Benutzer ankommt. Aufruf: tests/paket-mac.sh <ZIP> <Version> <arm64|x86_64>
# Auf einem Mac mit anderem Chip nur Aufbau und Signatur, ohne Start.
set -euo pipefail
zip=$1 version=$2 arch=$3
ort=$(mktemp -d)
trap 'pkill -f "$ort/Assessment Assistent.app" || true; rm -rf "$ort"' EXIT
ditto -x -k "$zip" "$ort"
app="$ort/Assessment Assistent.app"
codesign --verify --deep --strict "$app"
plutil -lint "$app/Contents/Info.plist"
[ "$(plutil -extract CFBundleShortVersionString raw "$app/Contents/Info.plist")" = "$version" ]
file "$app/Contents/MacOS/AssessmentAssistent" | grep -q "$arch"
[ "$(uname -m)" = "$arch" ] || { echo "Aufbau und Signatur grün, nicht gestartet (anderer Chip)"; exit 0; }

url=http://127.0.0.1:5090
export Datenordner="$ort/daten"
"$app/Contents/MacOS/AssessmentAssistent"
curl -fsS $url/api/zustand | grep -q "\"version\":\"$version\""
curl -fsS $url/ | grep -q 'Assessment Assistent'
curl -fsS -H 'Content-Type: application/json' -d '{"name":"Muster AG"}' $url/api/akten > /dev/null
curl -fsS -X POST $url/api/demo/ein
curl -fsS $url/api/akten | grep -q 'Beispiel AG'
curl -fsS -X POST $url/api/demo/aus
curl -fsS -X POST $url/api/beenden
for _ in $(seq 20); do pgrep -f "$app" > /dev/null || break; sleep 0.5; done
! pgrep -f "$app"
codesign --verify --deep --strict "$app" # Die App darf nichts in ihr Paket schreiben
echo "Mac-Paket grün"
