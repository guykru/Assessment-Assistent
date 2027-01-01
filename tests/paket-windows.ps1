# Prüft das Windows-Paket: installieren, in der App aktualisieren, entfernen. Akten bleiben immer.
# -Alt ist ein Debug-Bau, -Neu genau die Datei, die veröffentlicht wird.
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
$gesperrt = $false
try { Invoke-RestMethod "$url/api/akten" | Out-Null } catch { $gesperrt = [int]$_.Exception.Response.StatusCode -eq 401 }
Pruefe $gesperrt 'Ohne Code keine Akten'
$seite = Invoke-WebRequest "$url/api/zugang" -Method Post -Body @{ code = (Get-Content "$daten\zugangscode.txt" -Raw).Trim() } -SessionVariable sitzung -UseBasicParsing
# Das Cookie allein genügt nicht, siehe Zugang.cs
$kopf = @{ 'X-Seite' = [regex]::Match($seite.Content, 'data-seite="([0-9a-f]+)"').Groups[1].Value }
$angemeldet = @{ WebSession = $sitzung; Headers = $kopf }
Pruefe ((Invoke-WebRequest "$url/praesentation.html" @angemeldet -UseBasicParsing).StatusCode -eq 200) 'Seite der Präsentation liegt bei'
Pruefe (Test-Path $programm) 'Programm liegt im Profil des Benutzers'
Pruefe (Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Assessment Assistent.lnk") 'Eintrag im Startmenü'

# Noch einmal starten, diesmal mit dem nachgestellten GitHub als Quelle. Nur der Debug-Bau lässt das zu.
$pem = "$env:TEMP\oeffentlich.pem"
Remove-Item $pem -ErrorAction SilentlyContinue
$github = Start-Process node -ArgumentList "`"$PSScriptRoot\nachgestelltes-github.js`" `"$Neu`" $VersionNeu `"$pem`"" -PassThru -NoNewWindow
foreach ($i in 1..40) { if ((Test-Path $pem) -and (Get-Item $pem).Length) { break }; Start-Sleep -Milliseconds 500 }
Start-Process $programm beenden -Wait
$env:Probe__Api = 'http://127.0.0.1:5099/'
$env:Probe__Schluessel = Get-Content $pem -Raw
Start-Process $programm
Warte $VersionAlt
$json = @{ WebSession = $sitzung; Headers = $kopf; ContentType = 'application/json' }
Invoke-RestMethod "$url/api/akten" -Method Post @json -Body '{"name":"Muster AG"}' | Out-Null
Pruefe ((Invoke-RestMethod "$url/api/updates/suchen" @angemeldet -Method Post).neu.version -eq $VersionNeu) 'Neue Version gefunden'
Invoke-RestMethod "$url/api/updates/aktualisieren" @angemeldet -Method Post | Out-Null
Warte $VersionNeu
Pruefe (@(Invoke-RestMethod "$url/api/akten" @angemeldet).name -contains 'Muster AG') 'Akte ist nach dem Update noch da'
Pruefe ((Invoke-RestMethod "$url/api/updates" @angemeldet).letztesErgebnis -like "Aktualisiert auf*") 'App meldet das Update'
Stop-Process $github

Setup '/x' $Neu # Auch hier läuft sie noch
Pruefe (-not (Test-Path $programm)) 'Programm ist entfernt'
Pruefe (-not (Get-Process AssessmentAssistent -ErrorAction SilentlyContinue)) 'App ist beendet'
Pruefe (Test-Path "$daten\akten.db") 'Akten bleiben nach dem Entfernen liegen'
Write-Host 'Windows-Paket grün'
