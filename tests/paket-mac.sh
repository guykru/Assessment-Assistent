#!/usr/bin/env bash
# Prüft ein Mac-Paket so, wie es beim Benutzer ankommt, und aktualisiert eine ältere App per «Klick» darauf.
# Aufruf: tests/paket-mac.sh <ZIP> <Version> <arm64|x86_64> [<ZIP einer älteren Version als Debug-Bau> <deren Version>]
# Auf einem Mac mit anderem Chip nur Aufbau und Signatur, ohne Start. Benutzt den Datenordner des Kontos, nur für Bau-Rechner gedacht.
set -euo pipefail
hier=$(cd "$(dirname "$0")" && pwd)
zip=$1 version=$2 arch=$3 alt=${4:-} version_alt=${5:-}
ort=$(cd "$(mktemp -d)" && pwd -P)
app="$ort/Assessment Assistent.app"
trap 'kill "${github:-}" 2>/dev/null || true; pkill -f "$app" || true; rm -rf "$ort"' EXIT

pruefe_paket() { # <ZIP> <Version>
  rm -rf "$app"
  ditto -x -k "$1" "$ort"
  codesign --verify --deep --strict "$app"
  plutil -lint "$app/Contents/Info.plist"
  [ "$(plutil -extract CFBundleShortVersionString raw "$app/Contents/Info.plist")" = "$2" ]
  file "$app/Contents/MacOS/AssessmentAssistent" | grep -q "$arch"
}
pruefe_paket "$zip" "$version"
[ "$(uname -m)" = "$arch" ] || { echo "Aufbau und Signatur grün, nicht gestartet (anderer Chip)"; exit 0; }

url=http://127.0.0.1:5090
# Das Cookie allein genügt nicht, siehe Zugang.cs
curl() { command curl -b "$ort/cookies" -c "$ort/cookies" -H "X-Seite: $(sed -n 's/.*data-seite="\([0-9a-f]*\)".*/\1/p' "$ort/angemeldet.html" 2>/dev/null || true)" "$@"; }
anmelden() { command curl -fsS -c "$ort/cookies" -o "$ort/angemeldet.html" --data-urlencode "code=$(cat "$HOME/Library/Application Support/AssessmentAssistent/zugangscode.txt")" $url/api/zugang; }
sende() { curl -fsS -X "$1" -H 'Content-Type: application/json' -d "${3:-}" "$url/api/$2"; }
warte_auf() { # <Version>
  for _ in $(seq 60); do curl -fsS $url/api/zustand 2>/dev/null | grep -q "\"version\":\"$1\"" && return; sleep 1; done
  echo "Version $1 antwortet nicht"; tail -n +1 "$HOME/Library/Application Support/AssessmentAssistent/"{start-fehler.html,app.log} || true; exit 1
}

"$app/Contents/MacOS/AssessmentAssistent"
warte_auf "$version"
[ "$(command curl -s -o /dev/null -w '%{http_code}' $url/api/akten)" = 401 ]
anmelden
curl -fsS $url/ | grep -q 'id="seitenleiste"'
curl -fsS -o /dev/null $url/praesentation.html
sende POST demo/ein
curl -fsS $url/api/akten | grep -q 'Beispiel AG'
sende POST demo/aus
sende POST beenden
for _ in $(seq 20); do pgrep -f "$app" > /dev/null || break; sleep 0.5; done
if pgrep -f "$app"; then echo "App läuft noch"; exit 1; fi
codesign --verify --deep --strict "$app" # Die App darf nichts in ihr Paket schreiben
echo "Mac-Paket grün"
[ -n "$alt" ] || exit 0

pruefe_paket "$alt" "$version_alt"
node "$hier/nachgestelltes-github.js" "$zip" "$version" "$ort/oeffentlich.pem" & github=$!
for _ in $(seq 20); do [ -s "$ort/oeffentlich.pem" ] && break; sleep 0.5; done
Probe__Api=http://127.0.0.1:5099/ Probe__Schluessel="$(cat "$ort/oeffentlich.pem")" "$app/Contents/MacOS/AssessmentAssistent"
warte_auf "$version_alt"
anmelden
sende POST akten '{"name":"Muster AG"}' > /dev/null
sende POST updates/suchen | grep -q "\"version\":\"$version\""
sende POST updates/aktualisieren
warte_auf "$version"
curl -fsS $url/api/akten | grep -q 'Muster AG'
curl -fsS $url/api/updates | grep -q "Aktualisiert auf Version $version"
[ "$(find "$ort" -maxdepth 1 -name '.assessment-assistent-*' | wc -l)" -eq 0 ]
sende POST beenden
echo "Update auf dem Mac grün"
