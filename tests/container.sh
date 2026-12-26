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
trap 'status=$?; [ $status = 0 ] || docker compose logs; docker compose down; rm -rf "$ort"; exit $status' EXIT

url=http://127.0.0.1:5090
erwarte() { # erwarte <Beschreibung> <Text> <Ausgabe>
  if [[ "$3" == *"$2"* ]]; then echo "ok: $1"; else echo "FEHLER: $1, erhalten: $3"; exit 1; fi
}
starte() {
  docker compose up -d "$@"
  for _ in $(seq 60); do curl -sf $url/api/zustand > /dev/null && return; sleep 0.5; done
  echo "FEHLER: Die App antwortet nicht"; exit 1
}

starte
erwarte "Zustand" '"imContainer":true' "$(curl -s $url/api/zustand)"
erwarte "Seite" 'Assessment Assistent' "$(curl -s $url/)"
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
erwarte "Ohne Leseschlüssel" '"schluesselVorhanden":false' "$(curl -s $url/api/updates)"
erwarte "Ohne KI-Schlüssel" '"schluesselVorhanden":false' "$(curl -s $url/api/ki)"
# Wie in LIESMICH.md beschrieben, mit erfundenen Schlüsseln
echo github_pat_ERFUNDEN123 > github_schluessel.txt
echo sk-ant-ERFUNDEN-1234567890-1234 > ki_schluessel.txt
sed -i.alt 's/^\( *\)#\(secrets:\|  - github\|  github\|  - ki_\|  ki_\|    file\)/\1\2/' docker-compose.yml
starte
erwarte "Leseschlüssel aus der Datei" '"schluesselVorhanden":true,"schluesselAenderbar":false' "$(curl -s $url/api/updates)"
erwarte "KI-Schlüssel aus der Datei" '"schluesselVorhanden":true,"schluesselAenderbar":false' "$(curl -s $url/api/ki)"
test ! -e daten/akten.db-wal
echo "Container grün"
