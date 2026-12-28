# Prüft den Sammler auf einem echten Windows mit Windows PowerShell 5.1, ohne Attrappen.
# Gedacht für den leeren Rechner von GitHub. Behalten wird nur der Testbericht ohne Namen und Werte.
# Start im Wurzelverzeichnis: powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests\sammler-windows.ps1 -Bericht <Ordner>
param([Parameter(Mandatory = $true)][string]$Bericht)

$ErrorActionPreference = 'Stop'
$wurzel = Split-Path $PSScriptRoot -Parent
$ps = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
$fehler = 0
function Pruefe([string]$Name, [bool]$Ok) {
    if ($Ok) { Write-Host "ok: $Name" } else { Write-Host "FEHLER: $Name"; $script:fehler++ }
}
Pruefe 'Windows PowerShell 5.1' ($PSVersionTable.PSVersion.Major -eq 5)

# 1. Dieselben Tests wie unter Linux
& $ps -NoProfile -ExecutionPolicy Bypass -File "$wurzel\sammler\tests\Test-Sammler.ps1"
Pruefe 'Tests mit Attrappen' ($LASTEXITCODE -eq 0)
& $ps -NoProfile -ExecutionPolicy Bypass -File "$wurzel\sammler\tests\Test-Sammler.ps1" -Eingeschraenkt
Pruefe 'Tests mit Attrappen, eingeschränkter Sprachmodus' ($LASTEXITCODE -eq 0)

# 2. Echter Lauf im Textmodus, über die Startdatei wie beim Kunden. «J» bestätigt, die leere Zeile beendet «pause».
$ziel = Join-Path ([IO.Path]::GetTempPath()) "sammler-$([guid]::NewGuid().ToString('N'))"
$null = New-Item -ItemType Directory -Path $ziel, $Bericht -Force
try {
    'J', '' | & "$wurzel\sammler\Sammler-starten.cmd" -Textmodus -Modus Worker -Tage 1 -Zielordner $ziel | Tee-Object -Variable ausgabe | Out-Null
    $dateien = @(Get-ChildItem -LiteralPath $ziel)
    $zip = @($dateien | Where-Object Extension -eq '.zip'); $text = @($dateien | Where-Object Name -like 'Testbericht_*.txt')
    Pruefe 'Genau ein ZIP und ein Testbericht, kein Arbeitsordner' ($dateien.Count -eq 2 -and $zip.Count -eq 1 -and $text.Count -eq 1)
    if ($text) {
        Copy-Item -LiteralPath $text[0].FullName -Destination $Bericht
        $t = Get-Content -LiteralPath $text[0].FullName -Raw -Encoding UTF8
        Write-Host $t
        foreach ($b in 'defender', 'version', 'ereignis') { Pruefe "Bereich $b hat einen Stand" ($t -match "\[(gelesen|teilweise)\] ${b}:") }
        Pruefe 'Testbericht ohne Rechnernamen' ($t -notmatch [regex]::Escape($env:COMPUTERNAME))
    }
    if ($zip) {
        $summe = (Get-FileHash -LiteralPath $zip[0].FullName).Hash
        Pruefe 'Angezeigte Prüfsumme stimmt' (($ausgabe -join "`n") -match $summe)
        $env:SAMMLER_ECHT = $zip[0].FullName
        dotnet test "$wurzel\tests\AssessmentAssistent.Tests" --filter Category=SammlerEcht --nologo
        Pruefe 'Die App liest das echte ZIP' ($LASTEXITCODE -eq 0)
    }
}
finally { Remove-Item -LiteralPath $ziel -Recurse -Force }

# 2b. Verwaltungsserver mit einer Freigabe auf diesem Rechner. Ohne Verzeichnis darf nichts als verwaist gelten.
. "$wurzel\sammler\Sammler.ps1"
$ordner = Join-Path ([IO.Path]::GetTempPath()) "container-$([guid]::NewGuid().ToString('N'))"
$null = New-Item -ItemType Directory -Path "$ordner\S-1-5-21-1-2-3-1105_beispiel" -Force
try {
    Set-Content -LiteralPath "$ordner\S-1-5-21-1-2-3-1105_beispiel\Profile_beispiel.vhdx" -Value 'x'
    $c = Read-Container ("\\localhost\" + $ordner.Substring(0, 1) + '$' + $ordner.Substring(2))
    Pruefe "Container gezählt, nichts verwaist ($($c.Grund))" ($c.Daten.Anzahl -eq 1 -and $null -eq $c.Daten.FreiGB -and $null -eq $c.Daten.Verwaist)
    Pruefe 'Freier Platz einer Freigabe wird gelesen' ((Get-Freigabeplatz ("\\localhost\" + $ordner.Substring(0, 1) + '$')).FreiGB -gt 0)
    Pruefe 'Eigenes Konto wird gefunden, ein erfundenes nicht' ((Test-Konto (Get-EigeneSid)) -and -not (Test-Konto 'S-1-5-21-1-2-3-1105'))
    $c = Read-Citrix 'localhost'
    Pruefe "Citrix fehlt hier und gilt als nicht gelesen ($($c.Grund))" ($c.Status -eq 'nicht gelesen' -and $c.Grund -notmatch 'Anderer Fehler')
    $c = Read-Ad
    Pruefe "Ohne Domäne ist Active Directory nicht gelesen, mit Hinweis ($($c.Grund))" ($c.Status -eq 'nicht gelesen' -and $c.Grund -match 'Konto der Domäne')
}
catch { Pruefe "Verwaltungsserver: $($_.Exception.Message)" $false }
finally { Remove-Item -LiteralPath $ordner -Recurse -Force }

# 3. Das Fenster lässt sich mit dem echten WPF aufbauen. Gezeigt wird es nicht.
try {
    . "$wurzel\sammler\Sammler.ps1"
    $script:Fenster = New-Fenster
    foreach ($m in 'Worker', 'Verwaltungsserver') {
        $script:Auftrag = @{ Modus = $m; Tage = 14; Worker = @(); Zielordner = $PWD.Path; DeliveryController = 'ddc01'; Containerfreigabe = '\\files01\x'; Gruppenrichtlinien = $true }
        Set-Modus $m
        Pruefe "Fenster lässt sich aufbauen, $m" ((Get-Teil 'Liste').Children.Count -eq @(Get-Leseliste $m).Count)
    }
}
catch { Pruefe "Fenster lässt sich aufbauen: $($_.Exception.Message)" $false }

if ($fehler) { Write-Host "$fehler Fehler"; exit 1 }
Write-Host 'Sammler auf Windows grün'
