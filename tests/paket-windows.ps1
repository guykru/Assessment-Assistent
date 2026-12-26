# Prüft das Windows-Paket: installieren, benutzen, aktualisieren, entfernen. Akten bleiben immer.
# Aufruf: tests/paket-windows.ps1 -Alt <MSI> -Neu <MSI> -VersionAlt x.y.z -VersionNeu x.y.z
param([string]$Alt, [string]$Neu, [string]$VersionAlt, [string]$VersionNeu)
$ErrorActionPreference = 'Stop'
$url = 'http://127.0.0.1:5090'
$programm = "$env:LOCALAPPDATA\Programs\AssessmentAssistent\AssessmentAssistent.exe"
$daten = "$env:LOCALAPPDATA\AssessmentAssistent"

function Setup([string]$art, [string]$msi) {
    $log = "$env:TEMP\setup.log"
    $p = Start-Process msiexec -ArgumentList "$art `"$msi`" /qn NEUSTART=1 /l*v `"$log`"" -Wait -PassThru
    if ($p.ExitCode -ne 0) { Get-Content $log -Tail 80; throw "msiexec $art endet mit $($p.ExitCode)" }
}
function Warte([string]$version) {
    foreach ($i in 1..60) {
        try { if ((Invoke-RestMethod "$url/api/zustand" -TimeoutSec 2).version -eq $version) { return } } catch { }
        Start-Sleep -Milliseconds 500
    }
    if (Test-Path "$daten\app.log") { Get-Content "$daten\app.log" }
    throw "Version $version antwortet nicht"
}
function Pruefe([bool]$ok, [string]$was) { if (-not $ok) { throw "FEHLER: $was" }; Write-Host "ok: $was" }

Setup '/i' $Alt
Warte $VersionAlt
Pruefe (Test-Path $programm) 'Programm liegt im Profil des Benutzers'
Pruefe (Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Assessment Assistent.lnk") 'Eintrag im Startmenü'
Invoke-RestMethod "$url/api/akten" -Method Post -ContentType 'application/json' -Body '{"name":"Muster AG"}' | Out-Null

Setup '/i' $Neu # Die App läuft dabei noch
Warte $VersionNeu
Pruefe (@(Invoke-RestMethod "$url/api/akten").name -contains 'Muster AG') 'Akte ist nach dem Update noch da'

Setup '/x' $Neu # Auch hier läuft sie noch
Pruefe (-not (Test-Path $programm)) 'Programm ist entfernt'
Pruefe (-not (Get-Process AssessmentAssistent -ErrorAction SilentlyContinue)) 'App ist beendet'
Pruefe (Test-Path "$daten\akten.db") 'Akten bleiben nach dem Entfernen liegen'
Write-Host 'Windows-Paket grün'
