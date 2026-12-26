#!/usr/bin/env bash
# Prüft den Sammler ohne Windows: Attrappen statt echter Befehle, zuerst im vollen, dann im eingeschränkten Sprachmodus.
# Braucht das .NET SDK. PowerShell kommt als dotnet-Tool in einen temporären Ordner (7.7.1 liess sich so nicht installieren).
set -euo pipefail
cd "$(dirname "$0")/.."
version=7.6.11
werkzeug="${TMPDIR:-/tmp}/sammler-pwsh-$version"
[ -x "$werkzeug/pwsh" ] || dotnet tool install --tool-path "$werkzeug" PowerShell --version "$version" >/dev/null

"$werkzeug/pwsh" -NoProfile -File sammler/tests/Test-Sammler.ps1
"$werkzeug/pwsh" -NoProfile -File sammler/tests/Test-Sammler.ps1 -Eingeschraenkt
