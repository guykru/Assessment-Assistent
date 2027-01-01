#!/usr/bin/env bash
# Prüft den Container: nur vom eigenen Gerät erreichbar, Daten überstehen ein neues Abbild.
# Mit ABBILD=<Name> gegen ein vorhandenes Abbild, sonst wird es gebaut.
set -euo pipefail
cd "$(dirname "$0")/.."
if [ -n "${ABBILD:-}" ]; then docker tag "$ABBILD" assessment-assistent:aktuell; else docker build -t assessment-assistent:aktuell .; fi

sammler="$PWD/sammler/Sammler.ps1"
ort=$(mktemp -d)
cp docker/docker-compose.yml "$ort/"
cd "$ort"
mkdir daten
echo "BENUTZER=$(id -u):$(id -g)" > .env
trap 'status=$?; [ $status = 0 ] || cat "$ort"/daten*/app.log; docker compose down; rm -rf "$ort"; exit $status' EXIT

url=http://127.0.0.1:5090
# Das Cookie allein genügt nicht, siehe Zugang.cs
curl() { command curl -b "$ort/cookies" -c "$ort/cookies" -H "X-Seite: $(sed -n 's/.*data-seite="\([0-9a-f]*\)".*/\1/p' "$ort/angemeldet.html" 2>/dev/null || true)" "$@"; }
anmelden() { command curl -s -b "$ort/cookies" -c "$ort/cookies" -o "$ort/antwort.html" -w '%{http_code}' --data-urlencode "code=$1" $url/api/zugang; ! grep -q data-seite "$ort/antwort.html" || mv "$ort/antwort.html" "$ort/angemeldet.html"; }
erwarte() { # erwarte <Beschreibung> <Text> <Ausgabe>
  if [[ "$3" == *"$2"* ]]; then echo "ok: $1"; else echo "FEHLER: $1, erhalten: $3"; exit 1; fi
}
starte() {
  docker compose up -d "$@"
  for _ in $(seq 60); do curl -sf $url/api/zustand > /dev/null && break; sleep 0.5; done
  [ "$(anmelden "$(cat daten/zugangscode.txt)")" = 200 ] && return
  echo "FEHLER: Die App antwortet nicht"; exit 1
}

starte
erwarte "Code nur für den eigenen Benutzer" '-rw-------' "$(ls -l daten/zugangscode.txt)"
erwarte "Ohne Code keine Akten" 401 "$(command curl -s -o /dev/null -w '%{http_code}' $url/api/akten)"
erwarte "Ohne Code die Zugangsseite" 'Zugangscode eingeben' "$(command curl -s $url/)"
erwarte "Falscher Code" 403 "$(anmelden falsch)"
erwarte "Zustand" '"imContainer":true' "$(curl -s $url/api/zustand)"
erwarte "Seite" 'id="seitenleiste"' "$(curl -s $url/)"
erwarte "Präsentation" 200 "$(curl -s -o /dev/null -w '%{http_code}' $url/praesentation.html)"
erwarte "Sammler liegt bei" "$(sha256sum "$sammler" | cut -c1-64 | tr a-f A-F)" "$(curl -s $url/api/sammler)"
erwarte "Sammler-Paket" 200 "$(curl -s -o /dev/null -w '%{http_code}' $url/api/sammler/paket)"
erwarte "Port nur am eigenen Gerät" '127.0.0.1:5090' "$(docker compose port app 8080)"
erwarte "Akte anlegen" 'Muster AG' "$(curl -s -H 'Content-Type: application/json' -d '{"name":"Muster AG"}' $url/api/akten)"
erwarte "Demo einschalten" 204 "$(curl -s -o /dev/null -w '%{http_code}' -X POST $url/api/demo/ein)"
akte=$(curl -s $url/api/akten | grep -o '"id":[0-9]*,"name":"Test AG"' | grep -o '[0-9]*' | head -1)
erwarte "PDF ohne Schriften des Systems" '%PDF' "$(curl -s -X POST "$url/api/akten/$akte/berichte/voll/pdf" | head -c 4)"
erwarte "Word" 'PK' "$(curl -s -X POST "$url/api/akten/$akte/berichte/eine-seite/docx" | head -c 2)"
starte --force-recreate
erwarte "Demo ist nach dem Ersetzen noch an" '"demo":true' "$(curl -s $url/api/zustand)"
erwarte "Demo beenden" 204 "$(curl -s -o /dev/null -w '%{http_code}' -X POST $url/api/demo/aus)"
erwarte "Akte ist noch da" 'Muster AG' "$(curl -s $url/api/akten)"
test -f daten/akten.db
erwarte "Ohne KI-Schlüssel" '"schluesselVorhanden":false' "$(curl -s $url/api/ki)"
# Wie in LIESMICH.md beschrieben, mit einem erfundenen Schlüssel
echo sk-ant-ERFUNDEN-1234567890-1234 > ki_schluessel.txt
sed -i.alt 's/^\( *\)#\(secrets:\|  - ki_\|  ki_\|    file\)/\1\2/' docker-compose.yml
starte
erwarte "KI-Schlüssel aus der Datei" '"schluesselVorhanden":true,"schluesselAenderbar":false' "$(curl -s $url/api/ki)"
test ! -e daten/akten.db-wal
# Eine Akte an ein zweites Gerät geben: ein leerer Datenordner
passwort=erfunden-1234567
akte=$(curl -s $url/api/akten | grep -o '"id":[0-9]*,"name":"Muster AG"' | grep -o '[0-9]*' | head -1)
curl -sf -H 'Content-Type: application/json' -d "{\"passwort\":\"$passwort\"}" -o muster.akte $url/api/akten/$akte/weitergabe
if grep -q 'Muster AG' muster.akte; then echo "FEHLER: Die Datei ist lesbar"; exit 1; fi
docker compose down
mv daten daten-erstes && mkdir daten
starte
erwarte "Zweites Gerät ist leer" '[]' "$(curl -s $url/api/akten)"
lies() { curl -s -F "passwort=$1" -F datei=@muster.akte $url/api/akten/einlesen; }
erwarte "Falsches Passwort" 'Das Passwort stimmt nicht' "$(lies falsch-1234567)"
erwarte "Nach dem falschen Passwort ist nichts da" '[]' "$(curl -s $url/api/akten)"
erwarte "Akte einlesen" '"kunde":"Muster AG"' "$(lies "${LESEPASSWORT:-$passwort}")" # LESEPASSWORT: Gegenprobe, muss rot werden
erwarte "Akte ist auf dem zweiten Gerät" 'Muster AG' "$(curl -s $url/api/akten)"
if ls daten | grep weitergabe; then echo "FEHLER: Eine Zwischendatei blieb liegen"; exit 1; fi
echo "Container grün"
