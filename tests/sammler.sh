#!/usr/bin/env bash
# Prüft den Sammler ohne Windows: Attrappen statt echter Befehle, zuerst im vollen, dann im eingeschränkten Sprachmodus.
# Braucht das .NET SDK. PowerShell kommt als dotnet-Tool in einen temporären Ordner (7.7.1 liess sich so nicht installieren).
set -euo pipefail
cd "$(dirname "$0")/.."
version=7.6.11
werkzeug="${TMPDIR:-/tmp}/sammler-pwsh-$version"
[ -x "$werkzeug/pwsh" ] || dotnet tool install --tool-path "$werkzeug" PowerShell --version "$version" >/dev/null

# Ein Test rechnet UTC in Ortszeit um
export TZ=Europe/Zurich

zips=$(mktemp -d)
trap 'rm -rf "$zips"' EXIT
"$werkzeug/pwsh" -NoProfile -File sammler/tests/Test-Sammler.ps1 -ZipOrdner "$zips"
"$werkzeug/pwsh" -NoProfile -File sammler/tests/Test-Sammler.ps1 -Eingeschraenkt

# Vertrag: Die App liest, was das Skript geschrieben hat
SAMMLER_ZIPS="$zips" dotnet test tests/AssessmentAssistent.Tests --filter Category=Sammlervertrag --nologo
