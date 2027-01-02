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
        foreach ($b in 'defender', 'version', 'zustand', 'absicherung', 'ereignis') { Pruefe "Bereich $b hat einen Stand" ($t -match "\[(gelesen|teilweise)\] ${b}:") }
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
$a = @(Get-Addindateien @("$env:SystemRoot\System32\kernel32.dll", 'C:\gibt-es-nicht\fehlt.dll'))
Pruefe 'Datei eines Add-ins: Version und Hersteller, eine fehlende bleibt leer' ($a.Count -eq 2 -and $a[0].Version -match '^\d+\.\d+' -and $a[0].Hersteller -match 'Microsoft' -and $a[1].Datei -eq 'fehlt.dll' -and $a[1].Version -eq '')
# Die Namen in den Regeln entscheiden, ob die App «per Richtlinie verteilt» sagt. Windows führt sie in seiner Vorlage.
[xml]$vorlage = Get-Content -LiteralPath "$env:SystemRoot\PolicyDefinitions\WindowsDefender.admx" -Raw -Encoding UTF8
$bekannt = @{}
foreach ($p in $vorlage.policyDefinitions.policies.policy) {
    if ($p.valueName) { $bekannt["$($p.key)\$($p.valueName)"] = 1 }
    foreach ($e in $p.SelectNodes('.//*[@valueName or local-name()="list"]')) {
        $k = $(if ($e.GetAttribute('key')) { $e.GetAttribute('key') } else { $p.key })
        if ($e.LocalName -eq 'list') { $bekannt["$k\*"] = 1 } else { $bekannt["$k\$($e.GetAttribute('valueName'))"] = 1 }
    }
}
foreach ($d in Get-ChildItem -LiteralPath "$wurzel\regeln\defender" -Filter '*.yaml') {
    if ((Get-Content -LiteralPath $d.FullName -Raw -Encoding UTF8) -notmatch '(?m)^\s+richtlinie: (.+?)\s*$') { continue }
    foreach ($n in $Matches[1].Trim('[]') -split ',\s*') {
        $w = "Software\Policies\Microsoft\Windows Defender\$n"
        Pruefe "$($d.BaseName): Windows kennt die Richtlinie «$n»" ($bekannt["$w"] -or $bekannt["$w\*"] -or $bekannt["$(Split-Path $w)\*"])
    }
}
# Der Bezug zu den Richtlinien stützt sich auf 4006. Was es bedeutet, sagt nur Windows selbst.
$text = @((Get-WinEvent -ListProvider 'Microsoft-Windows-GroupPolicy').Events | Where-Object { $_.Id -eq 4006 } | ForEach-Object { $_.Description })
Pruefe "4006 meldet die regelmässige Aktualisierung für den Computer: $($text -join ' / ')" ("$text" -match 'periodic' -and "$text" -match 'computer')
$fehlt = @($script:Einstellungsquellen | Where-Object { -not (Get-WinEvent -ListProvider $_ -ErrorAction SilentlyContinue) })
Pruefe "Quellen der Einstellungen aus Gruppenrichtlinien, es fehlen: $($fehlt -join ', ')" ($fehlt.Count -eq 0)
# Heisst ein Feld auf diesem Windows anders, bliebe die Angabe im ZIP leer, ohne dass es jemand merkt
$felder = [ordered]@{ 'Microsoft-Windows-Kernel-Power|41' = 'BugcheckCode', 'PowerButtonTimestamp'; 'Microsoft-Windows-GroupPolicy|1058' = 'ErrorCode'; 'Microsoft-Windows-GroupPolicy|1129' = 'ErrorCode'
    'Microsoft-Windows-Resource-Exhaustion-Detector|2004' = 'Process_1_Name', 'Process_3_Name'; 'Microsoft-Windows-User Profiles Service|1530' = 'Detail'; 'Ntfs|55' = 'DriveName'
    'Microsoft-Windows-Windows Defender|1008' = 'Threat Name', 'Severity Name', 'Cleaning Action Index', 'Error Code'; 'Microsoft-Windows-Windows Defender|2001' = 'Error Code'; 'Microsoft-Windows-Windows Defender|2003' = 'Error Code'
    'Microsoft-Windows-Windows Defender|3002' = 'Feature Name', 'Error Code'; 'Microsoft-Windows-Windows Defender|5013' = 'Value' }
foreach ($id in 1116, 1117, 1118, 1119) { $felder["Microsoft-Windows-Windows Defender|$id"] = 'Threat Name', 'Severity Name', 'Action ID', 'Error Code' }
foreach ($k in $felder.Keys) {
    $q, $id = $k -split '\|'; $n = Get-Feldnummern $q @{}
    $fassung = @($n.Keys | Where-Object { $_ -like "$id|*" } | Sort-Object { [int]($_ -split '\|')[1] })[-1]
    $fehlt = @($felder[$k] | Where-Object { -not $fassung -or -not $n[$fassung].ContainsKey($_) })
    Pruefe "Felder von $q $id $($fehlt -join ', ')" ($fehlt.Count -eq 0)
}
$script:Feldnummern = @{}; $start = Get-WinEvent -FilterHashtable @{ LogName = 'System'; ProviderName = 'Microsoft-Windows-Kernel-General'; Id = 12 } -MaxEvents 1
Pruefe 'Ein Feld eines echten Ereignisses wird über seinen Namen gefunden' ("$(Get-Feldwert $start 'MajorVersion')" -eq '10')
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

# 2c. Ein anderes System lesen, über WinRM auf diesem Rechner. Das Konto ist neu und hat kein Profil: So zeigt sich, ob der Lauf eines anlegt.
$name = 'sammlertest'; $kennwort = ConvertTo-SecureString ('Aa1!' + [guid]::NewGuid().ToString('N')) -AsPlainText -Force
function Get-Profile { @(Get-ChildItem -LiteralPath (Split-Path $env:PUBLIC -Parent) -Force | ForEach-Object { $_.Name }) + @(Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList' | ForEach-Object { $_.PSChildName }) | Sort-Object }
# PowerShell könnte im Profil «Default» eine Zwischendatei anlegen. Ein Vergleich der Ordner allein würde das nicht zeigen.
function Get-Standardprofil { @(Get-ChildItem -LiteralPath (Join-Path (Split-Path $env:PUBLIC -Parent) 'Default\AppData\Local') -Recurse -File -Force -ErrorAction SilentlyContinue | ForEach-Object { "$($_.FullName) $($_.Length) $($_.LastWriteTimeUtc.Ticks)" }) }
function Get-Fernlaeufe { @(Get-Process -Name wsmprovhost -ErrorAction SilentlyContinue).Count }
try {
    $null = Enable-PSRemoting -Force -SkipNetworkProfileCheck
    $null = New-LocalUser -Name $name -Password $kennwort -AccountNeverExpires
    Add-LocalGroupMember -SID 'S-1-5-32-544' -Member $name
    $konto = New-Object Management.Automation.PSCredential("$env:COMPUTERNAME\$name", $kennwort)
    # Der Aufruf des Sammlers bleibt, wie er ist. Nur das Konto kommt dazu.
    function Invoke-Command { Microsoft.PowerShell.Core\Invoke-Command @args -Credential $konto }
    $standard = Get-Standardprofil; $profile = Get-Profile; $laeufe = Get-Fernlaeufe
    foreach ($vermutung in 'Server', 'Worker') {
        $auftrag = Start-Ziel 'localhost' $vermutung 1; $null = Wait-Job $auftrag -Timeout 300
        $e = $null; try { $antwort = @(Receive-Job $auftrag); $e = $antwort[0] | ConvertFrom-Json } catch { Write-Host "Fehler: $($_.FullyQualifiedErrorId) $($_.Exception.Message)" }
        Pruefe "Ziel als ${vermutung}: ein Text, Rolle und Administratorrechte" ($antwort.Count -eq 1 -and $e.Rolle -eq $vermutung -and $e.Administrator -and $e.System -eq $env:COMPUTERNAME)
        foreach ($b in $e.Bereiche) { Write-Host "    $($b.Bereich): $($b.Status) $($b.Grund -replace [regex]::Escape($env:COMPUTERNAME), '[entfernt]')" }
        foreach ($n in 'defender', 'version', 'zustand', 'absicherung', 'ereignis') { Pruefe "Ziel als ${vermutung}: $n hat einen Stand" (@($e.Bereiche | Where-Object { $_.Bereich -eq $n -and $_.Status -ne 'nicht gelesen' -and $_.Inhalt }).Count -eq 1) }
        # Beide Uhren sind dieselbe: Mehr als die Dauer der Übertragung darf der Vergleich nicht ergeben
        $uhr = Get-Zieluhr $e $auftrag.PSEndTime @{ Sekunden = 0; Grund = '' }
        Pruefe "Ziel als ${vermutung}: Uhr weicht nicht ab ($($uhr.Sekunden) s $($uhr.Grund))" ($null -ne $uhr.Sekunden -and [math]::Abs($uhr.Sekunden) -le 10)
        $zustand = @($e.Bereiche | Where-Object { $_.Bereich -eq 'zustand' })[0].Inhalt | ConvertFrom-Json
        Pruefe "Ziel als ${vermutung}: Laufwerk, Arbeitsspeicher und Neustart gelesen" (@($zustand.Laufwerke | Where-Object { $_.Buchstabe -eq $zustand.Systemlaufwerk -and $_.GroesseMB -gt $_.FreiMB -and $_.FreiMB -gt 0 }).Count -eq 1 -and $zustand.ArbeitsspeicherMB -gt 1000 -and $zustand.Neustart.Aussteht -is [bool])
        Write-Host "    Auslagerungsdateien: $(@($zustand.Auslagerung).Count), fest: $(@($zustand.Auslagerung | Where-Object { $_.Fest }).Count)"
        Remove-Job $auftrag -Force
    }
    # Kontrolle: Das Ziel liest nur die verlangten Bereiche
    $auftrag = Start-Ziel 'localhost' 'Server' 1 'Ziel' 'version,zustand'; $null = Wait-Job $auftrag -Timeout 300
    $e = $null; try { $e = @(Receive-Job $auftrag)[0] | ConvertFrom-Json } catch { Write-Host "Fehler: $($_.FullyQualifiedErrorId)" }
    Pruefe 'Ziel liest nur die verlangten Bereiche' ((@($e.Bereiche | ForEach-Object { $_.Bereich }) -join ',') -eq 'version,zustand'); Remove-Job $auftrag -Force
    # Verbindungen: ein offener und ein geschlossener Port auf diesem Rechner, mit .NET Framework gemessen
    $offen = Get-Portstand '127.0.0.1' 5985; $zu = Get-Portstand '127.0.0.1' 9
    Pruefe "Verbindung: offener Port in $($offen.Millisekunden) ms, geschlossener ohne Antwort" ($offen.Erreichbar -and $offen.Millisekunden -lt 1000 -and -not $zu.Erreichbar -and $null -eq $zu.Millisekunden)
    # Windows räumt den Prozess auf dem Ziel erst kurz nach dem Ende weg
    foreach ($i in 1..20) { if ((Get-Fernlaeufe) -le $laeufe) { break }; Start-Sleep -Seconds 1 }
    Pruefe "Auf dem Ziel läuft danach nichts mehr ($(Get-Fernlaeufe) statt $laeufe)" ((Get-Fernlaeufe) -le $laeufe)
    $neu = @(Compare-Object $profile (Get-Profile) | ForEach-Object { $_.InputObject })
    Pruefe "Auf dem Ziel entsteht kein Profil ($($neu -join ', '))" ($neu.Count -eq 0)
    $neu = @(Compare-Object @($standard + 'x') @(@(Get-Standardprofil) + 'x') | ForEach-Object { $_.InputObject })
    Pruefe "Im Profil «Default» bleibt keine Datei zurück ($($neu -join ', '))" ($neu.Count -eq 0)
    # Gegenprobe: Ohne die Einstellung des Sammlers entsteht eines. Sonst würde die Prüfung nichts belegen.
    $null = Invoke-Command -ComputerName localhost -ScriptBlock { 1 }
    Start-Sleep -Seconds 3
    Pruefe 'Gegenprobe: ohne «NoMachineProfile» entsteht ein Profil' (@(Compare-Object $profile (Get-Profile)).Count -gt 0)
    # So melden sich Systeme, die nicht antworten oder das Konto nicht zulassen
    foreach ($n in 'gibtsnicht-sammler', '127.0.0.9') {
        $auftrag = Start-Ziel $n 'Server' 1; $null = Wait-Job $auftrag -Timeout 120
        try { $null = Receive-Job $auftrag } catch { Write-Host "    ${n}: $($_.FullyQualifiedErrorId) / $($_.CategoryInfo.Category) / $($_.Exception.ErrorCode) / $($_.Exception.GetType().Name)" }
        Remove-Job $auftrag -Force
    }
    $gross = ConvertTo-Json @{ a = 'x' * 5MB }; Pruefe 'Grosse Antworten lassen sich lesen' ((ConvertFrom-Json $gross).a.Length -eq 5MB)
}
catch { Pruefe "Anderes System: $($_.FullyQualifiedErrorId) $($_.Exception.Message)" $false }
finally {
    Get-CimInstance Win32_UserProfile -ErrorAction SilentlyContinue | Where-Object { $_.LocalPath -like "*\$name*" } | Remove-CimInstance -ErrorAction SilentlyContinue
    Remove-LocalUser -Name $name -ErrorAction SilentlyContinue
    Remove-Item function:Invoke-Command -ErrorAction SilentlyContinue
}

# 2d. Zeitplan: echte Aufgabenplanung und echte Rechte. Den Ordner schützen die Befehle aus der Kurzanleitung.
$offen = 'C:\sammler-offen'; $plan = 'C:\sammler-plan'; $eltern = 'C:\sammler-eltern'
try {
    . "$wurzel\sammler\Sammler.ps1"
    foreach ($o in $offen, $plan, "$eltern\innen") { $null = New-Item -ItemType Directory -Path $o -Force; Copy-Item -LiteralPath "$wurzel\sammler\Sammler.ps1" -Destination $o }
    Write-Host "    Rechte von C:\: $((Get-Acl -LiteralPath 'C:\').Sddl)"; Write-Host "    Rechte ohne Schutz: $((Get-Acl -LiteralPath $offen).Sddl)"
    $a = @{ Modus = 'Verwaltungsserver'; Tage = 1; Worker = @(); Systeme = @(); Dieser = $true; DeliveryController = ''; Containerfreigabe = ''; ActiveDirectory = $false; Gruppenrichtlinien = $false; Zielordner = $plan }
    Pruefe 'Zeitplan: zuerst aus' ((Get-Zeitplan $plan).Stand -eq 'aus')
    $f = Save-Zeitplan $a @('Mo') '20:00' '' $offen
    Pruefe "Zeitplan: gewöhnlicher Ordner auf C: wird abgelehnt ($f)" ($f -match 'sondern auch' -and (Get-Zeitplan $offen).Stand -eq 'aus' -and -not (Test-Path "$offen\zeitplan.json"))
    $befehle = @(Get-Content -LiteralPath "$wurzel\sammler\LIESMICH.txt" -Encoding UTF8 | Where-Object { $_ -match '^\s+icacls ' -and $_ -notmatch 'FIRMA' } | ForEach-Object { $_.Trim() })
    foreach ($o in $plan, "$eltern\innen") { foreach ($b in $befehle) { & $env:ComSpec /d /c ($b -replace 'C:\\fleXunite-Sammler', $o) | Out-Null; Pruefe "Befehl der Kurzanleitung: $b" ($LASTEXITCODE -eq 0) } }
    Write-Host "    Rechte mit Schutz: $((Get-Acl -LiteralPath $plan).Sddl) / $((Get-Acl -LiteralPath "$plan\Sammler.ps1").Sddl)"
    $f = Save-Zeitplan $a @('Mo') '20:00' '' "$eltern\innen"; Write-Host "    Geschützter Ordner in einem gewöhnlichen: $f"
    $null = & $env:ComSpec /d /c "icacls $eltern /grant *S-1-5-32-545:(OI)(CI)M"
    Pruefe 'Zeitplan: Ordner darüber für Benutzer änderbar, abgelehnt' ((Get-Ordnerschutz "$eltern\innen" @(Get-EigeneSid)).Fehler -match 'darüber')
    if ((Get-Zeitplan $plan).Stand -eq 'an') { $null = Remove-Zeitplan $plan }

    $f = Save-Zeitplan $a @('Mo', 'Mi', 'Fr') '20:00' '' $plan; $z = Get-Zeitplan $plan
    Pruefe "Zeitplan: im geschützten Ordner eingeschaltet $f" (-not $f -and $z.Stand -eq 'an' -and ($z.Tage -join ',') -eq 'Mo,Mi,Fr' -and $z.Uhrzeit -eq '20:00' -and $z.Naechster -gt (Get-Date) -and $z.Naechster.ToString('HH:mm') -eq '20:00' -and (Get-Letzterlauf $z).Art -eq 'nie')
    [xml]$x = Export-ScheduledTask -TaskName 'fleXunite Sammler'; $t = $x.Task
    Pruefe "Zeitplan: Startzeit ohne Zone, höchste Rechte, kein zweiter Lauf ($($t.Triggers.CalendarTrigger.StartBoundary))" ($t.Triggers.CalendarTrigger.StartBoundary -match 'T20:00:00$' -and $t.Principals.Principal.RunLevel -eq 'HighestAvailable' -and $t.Principals.Principal.LogonType -eq 'InteractiveToken' -and "$($t.Settings.MultipleInstancesPolicy)" -in '', 'IgnoreNew' -and "$($t.Settings.StartWhenAvailable)" -ne 'true')
    $f = Save-Zeitplan $a @('So') '06:15' '' $plan; $z = Get-Zeitplan $plan
    Pruefe "Zeitplan: geändert $f" (-not $f -and ($z.Tage -join ',') -eq 'So' -and $z.Uhrzeit -eq '06:15' -and @(Get-ScheduledTask -TaskName 'fleXunite Sammler').Count -eq 1)
    $f = Save-Zeitplan $a @('So') '06:15' 'GIBTSNICHT\svc-sammler$' $plan; Pruefe "Zeitplan: unbekanntes Dienstkonto ($f)" ($f -match 'nicht gefunden' -and (Get-Zeitplan $plan).Uhrzeit -eq '06:15')
    # Hier ist niemand angemeldet. Darum läuft die Aufgabe für die Probe als SYSTEM, wie ein Dienstkonto ohne Sitzung.
    $null = Set-ScheduledTask -TaskName 'fleXunite Sammler' -Principal (New-ScheduledTaskPrincipal -UserId 'SYSTEM' -LogonType ServiceAccount -RunLevel Highest)
    Start-Aufgabe; $lief = $false
    foreach ($i in 1..150) { Start-Sleep -Seconds 2; $z = Get-Zeitplan $plan; if ($z.Laeuft) { $lief = $true } elseif ($z.Plan.Letzter -or ($i -gt 10 -and -not $lief)) { break } }
    $zip = @(Get-ChildItem -LiteralPath $plan -Filter '*.zip'); $l = Get-Letzterlauf $z
    Pruefe "Zeitplan: Die Aufgabe liest und legt ein ZIP ab (Code $($z.Code), $($l.Art), $($l.Text))" ($z.Code -eq 0 -and $zip.Count -eq 1 -and $l.Art -eq 'gut' -and $l.Text -match '^1 von 1 System' -and @(Get-ChildItem -LiteralPath $plan).Count -eq 4)
    Pruefe "Zeitplan: Ablage ($(Get-Ablagetext $plan))" ((Get-Ablagetext $plan) -match '^1 ZIP')
    # Später gelockert: Der nächste Lauf liest nichts und nennt den Grund
    $null = & $env:ComSpec /d /c "icacls $plan\Sammler.ps1 /grant *S-1-5-32-545:M"; $vorher = $z.Plan.Letzter.Beginn
    Start-Aufgabe; foreach ($i in 1..30) { Start-Sleep -Seconds 2; $z = Get-Zeitplan $plan; if (-not $z.Laeuft -and $z.Plan.Letzter.Beginn -ne $vorher) { break } }
    $l = Get-Letzterlauf $z
    Pruefe "Zeitplan: Ordner nicht mehr geschützt, kein Lauf ($($l.Text))" ($z.Code -eq 1 -and $l.Art -eq 'schlecht' -and $l.Text -match 'nicht mehr geschützt' -and @(Get-ChildItem -LiteralPath $plan -Filter '*.zip').Count -eq 1 -and (Get-Plangefahr $z))
    $f = Remove-Zeitplan $plan
    Pruefe "Zeitplan: entfernt, das ZIP bleibt $f" (-not $f -and (Get-Zeitplan $plan).Stand -eq 'aus' -and -not (Get-ScheduledTask -TaskName 'fleXunite Sammler' -ErrorAction SilentlyContinue) -and -not (Test-Path "$plan\zeitplan.json") -and (Test-Path -LiteralPath $zip[0].FullName))
}
catch { Pruefe "Zeitplan: $($_.Exception.Message) $($_.ScriptStackTrace)" $false }
finally {
    Unregister-ScheduledTask -TaskName 'fleXunite Sammler' -Confirm:$false -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $offen, $plan, $eltern -Recurse -Force -ErrorAction SilentlyContinue
}

# 3. Das Fenster lässt sich mit dem echten WPF aufbauen. Gezeigt wird es nicht.
try {
    . "$wurzel\sammler\Sammler.ps1"
    $script:Fenster = New-Fenster
    Pruefe "Symbol in der Titelleiste, Grössen: $(@($script:Fenster.Icon.Decoder.Frames | ForEach-Object { $_.PixelWidth }) -join ', ')" (@($script:Fenster.Icon.Decoder.Frames).Count -eq 4)
    foreach ($m in 'Worker', 'Verwaltungsserver') {
        $script:Auftrag = @{ Modus = $m; Tage = 14; Worker = @(); Zielordner = $PWD.Path; DeliveryController = 'ddc01'; Containerfreigabe = '\\files01\x'; Gruppenrichtlinien = $true }
        Set-Modus $m
        Pruefe "Fenster lässt sich aufbauen, $m" ((Get-Teil 'Liste').Children.Count -eq @(Get-Leseliste $m).Count)
    }
}
catch { Pruefe "Fenster lässt sich aufbauen: $($_.Exception.Message)" $false }

# 3b. Die Ansichten zu anderen Systemen, bedient mit echtem WPF und erfundenen Namen. Die Bilder vergleicht man mit docs/mockups/sammler-gui.
function Save-Bild([string]$Name, [int]$Breite = 900, [int]$Hoehe = 740) {
    $inhalt = $script:Fenster.Content; $platz = [Windows.Size]::new($Breite, $Hoehe)
    $inhalt.Measure($platz); $inhalt.Arrange([Windows.Rect]::new($platz)); $inhalt.UpdateLayout()
    $bild = [Windows.Media.Imaging.RenderTargetBitmap]::new($Breite * 2, $Hoehe * 2, 192, 192, [Windows.Media.PixelFormats]::Pbgra32)
    $grund = [Windows.Media.DrawingVisual]::new(); $z = $grund.RenderOpen(); $z.DrawRectangle($script:Fenster.Background, $null, [Windows.Rect]::new($platz)); $z.Close()
    $bild.Render($grund); $bild.Render($inhalt)
    $png = [Windows.Media.Imaging.PngBitmapEncoder]::new(); $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bild))
    $datei = [IO.File]::Create((Join-Path (Resolve-Path $Bericht).Path "Fenster_$Name.png")); $png.Save($datei); $datei.Close()
}
function Klick($Teil) { $Teil.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent)) }
$rechner = $env:COMPUTERNAME
try {
    $env:COMPUTERNAME = 'MGMT-01'
    function Find-Systeme {
        $s = @(foreach ($i in 1..6) { @{ Name = "CTX-W00$i"; Rolle = 'Worker'; Gruppe = 'Office Desktop'; System = 'Windows Server 2022 Standard'; Hinweis = '' } })
        foreach ($n in 'CTX-DDC01', 'FILES01', 'PRINT01', 'SQL01') { $s += @{ Name = $n; Rolle = 'Server'; Gruppe = ''; System = 'Windows Server 2022 Standard'; Hinweis = '' } }
        $s += @{ Name = 'DC01'; Rolle = 'Server'; Gruppe = ''; System = 'Windows Server 2022 Datacenter'; Hinweis = 'Domänencontroller, braucht hohe Rechte' }
        $s += @{ Name = 'APP-ALT'; Rolle = 'Server'; Gruppe = ''; System = 'Windows Server 2016 Standard'; Hinweis = 'vermutlich ausser Betrieb' }
        foreach ($x in $s) { $x.Adresse = "$($x.Name).muster.example".ToLowerInvariant() }
        @{ Systeme = $s; Arbeitsplaetze = 18; Gruende = @() }
    }
    function Get-Adressen([string]$Name) { @('10.0.0.10') }
    # Ein System ohne Virtual Delivery Agent im Modus «Citrix-Worker»
    Initialize-Fenster @{ Modus = 'Worker'; Tage = 14; Worker = @(); Systeme = @(); Zielordner = $PWD.Path }
    Pruefe "Hinweis ohne Virtual Delivery Agent: $((Get-Teil 'Workerkopf').Text)" ((Get-Teil 'Workerkasten').Visibility -eq 'Visible')
    Save-Bild '11-kein-worker' 900 630
    # Dieselbe Verdrahtung wie beim Kunden, nur ohne das Fenster zu zeigen
    Initialize-Fenster @{ Modus = 'Verwaltungsserver'; Tage = 14; Worker = @(); Systeme = @(); Zielordner = $PWD.Path; DeliveryController = 'ctx-ddc01'; Containerfreigabe = '\\files01\fslogix$'; ActiveDirectory = $true; Gruppenrichtlinien = $false }
    Pruefe "Active Directory: Bitte an das Sicherheitsteam im Fenster" ((Get-Teil 'Zielkasten').Visibility -eq 'Visible' -and (Get-Teil 'Zielhinweis').Text -match 'Sicherheitsteam')
    Save-Bild '18-hinweis-active-directory' 900 830; Save-Bild '18-normal'
    Klick (Get-Teil 'SystemeAendern'); Klick (Get-Teil 'AlleWorker')
    foreach ($n in 'CTX-DDC01', 'FILES01', 'PRINT01') { Klick $script:Wahlzeilen[$n].FindName('Wahl') }
    (Get-Teil 'WeitereNamen').Text = 'test-rds01'; Klick (Get-Teil 'Hinzufuegen'); Klick $script:Wahlzeilen['TEST-RDS01'].FindName('Wahl')
    Pruefe "Systemwahl mit echtem WPF: $((Get-Teil 'Gewaehlt').Text)" ((Get-Teil 'Gewaehlt').Text -eq '9 von 13 gewählt')
    Save-Bild '7-systeme-auswaehlen' 900 1010; Save-Bild '7-klein' 780 560
    Klick (Get-Teil 'Uebernehmen')
    Pruefe "Auswahl übernommen: $((Get-Teil 'SystemeText').Text)" ((Get-Teil 'SystemeText').Text -eq '6 Worker, 3 Server' -and (Get-Teil 'Liste').Children.Count -eq 5)
    Save-Bild '8-vor-dem-start' 900 930; Save-Bild '8-normal'
    Pruefe 'Dieser Server: Häkchen ist aus' ((Get-Teil 'Dieser').IsChecked -eq $false)
    (Get-Teil 'Dieser').IsChecked = $true
    Pruefe 'Dieser Server: gewählt steht er zuoberst in der Liste' ((Get-Teil 'Liste').Children.Count -eq 6 -and (Get-Leseliste 'Verwaltungsserver' $script:Auftrag)[0].Titel -eq 'Dieser Server')
    Save-Bild '12-dieser-server' 900 930
    (Get-Teil 'Dieser').IsChecked = $false

    # Zeitplan: Aufgabenplanung und Ordner nachgestellt, Bedienung mit echtem WPF. Echt geprüft sind sie in 2d.
    $echt = @{}; foreach ($n in 'Get-Zeitplan', 'Save-Zeitplan', 'Get-Ordnerschutz', 'Get-Planerlaubt', 'Get-Sammlerordner', 'Get-Ablagetext') { $echt[$n] = (Get-Item "function:$n").ScriptBlock }
    $script:Probe = @{ Stand = 'aus'; Plan = $null }
    function Get-Zeitplan { $script:Probe }
    function Get-Sammlerordner { 'D:\fleXunite-Sammler' }
    function Get-Planerlaubt { @{ Fehler = ''; Erlaubt = @() } }
    function Get-Ordnerschutz { @{ Fehler = ''; Warnung = '' } }
    function Get-Ablagetext { '6 ZIP, zusammen 41 MB. Das älteste ist vom 04.01.2027.' }
    function Save-Zeitplan($Auftrag, $Tage, $Uhrzeit, $Konto) {
        $script:Probe = @{ Stand = 'an'; Ordner = 'D:\fleXunite-Sammler'; Tage = $Tage; Uhrzeit = $Uhrzeit; Konto = $Konto; Benutzer = ''; Laeuft = $false; Gesperrt = $false; Code = 0; Naechster = [datetime]'2027-01-12T20:00:00'; LetzterStart = [datetime]'2027-01-11T20:00:00'
            Plan = @{ Fehler = ''; Auftrag = @{} + $Auftrag; Konto = $Konto; Letzter = @{ Beginn = [datetime]'2027-01-11T20:00:08'; Erfolg = $true; Text = '8 von 9 Systemen gelesen. Nicht gelesen: 1. Die Gründe stehen im Testbericht.' } } }; '' }
    $script:Zeitplan = $null; Set-Modus 'Verwaltungsserver'; Save-Bild '15-zeitplan-einstieg' 900 900; Save-Bild '15-normal'
    Pruefe "Zeitplan mit echtem WPF: Auf der Startseite bleibt in normaler Grösse Platz für die Liste ($([int](Get-Teil 'Inhalt').ViewportHeight) von $([int](Get-Teil 'Inhalt').ExtentHeight))" ((Get-Teil 'Inhalt').ViewportHeight -ge 120)
    Klick (Get-Teil 'PlanOeffnen'); (Get-Teil 'PlanKonto').Text = 'MUSTER\svc-sammler$'; (Get-Teil 'PlanKonto').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.UIElement]::LostFocusEvent)); (Get-Teil 'PlanDarf').IsChecked = $true
    Pruefe "Zeitplan mit echtem WPF: einrichten, $((Get-Teil 'PlanAnzahl').Text), $((Get-Teil 'PlanAuswahl').Text)" ((Get-Teil 'Titel').Text -eq 'Zeitplan einrichten' -and (Get-Teil 'PlanAnzahl').Text -eq '5-mal pro Woche' -and (Get-Teil 'PlanEin').IsEnabled -and (Get-Teil 'PlanSchutz').Text -match '^Geschützt')
    Save-Bild '16-zeitplan-einrichten' 900 830; Save-Bild '16-klein' 780 560; Save-Bild '16-normal'
    Pruefe "Zeitplan mit echtem WPF: Seite zum Einrichten in normaler Grösse ($([int](Get-Teil 'PlanInhalt').ViewportHeight) von $([int](Get-Teil 'PlanInhalt').ExtentHeight) sichtbar)" ((Get-Teil 'PlanInhalt').ViewportHeight -ge 400 -and (Get-Teil 'PlanMo').ActualWidth -ge 44 -and (Get-Teil 'PlanKonto').ActualWidth -ge 200 -and (Get-Teil 'PlanSchutz').ActualHeight -gt 10)
    Klick (Get-Teil 'PlanEin')
    Pruefe "Zeitplan mit echtem WPF: Übersicht, $((Get-Teil 'Untertitel').Text) $((Get-Teil 'Meldung').Text)" ((Get-Teil 'Titel').Text -eq 'Zeitplan ist eingeschaltet' -and (Get-Teil 'PlanAktiv').Visibility -eq 'Visible')
    Save-Bild '17-zeitplan-aktiv' 900 660
    Klick (Get-Teil 'PlanAendern'); (Get-Teil 'PlanMein').IsChecked = $true
    Pruefe 'Zeitplan mit echtem WPF: die Wahl des Kontos schliesst sich aus' ((Get-Teil 'PlanDienst').IsChecked -eq $false)
    Klick (Get-Teil 'Zurueck'); Pruefe 'Zeitplan mit echtem WPF: zurück' ((Get-Teil 'Auswahl').Visibility -eq 'Visible' -and (Get-Teil 'PlanInhalt').Visibility -eq 'Collapsed' -and (Get-Teil 'SystemeText').Text -eq '6 Worker, 3 Server')
    foreach ($n in $echt.Keys) { Set-Item -Path "function:$n" -Value $echt[$n] }

    # Kontrolle nach dem Beheben: der Auftrag, wie ihn die App schreibt
    $ordner = Join-Path ([IO.Path]::GetTempPath()) "auftrag-$([guid]::NewGuid().ToString('N'))"; $null = New-Item -ItemType Directory -Path $ordner
    Copy-Item -LiteralPath "$wurzel\sammler\tests\kontrolle.json" -Destination $ordner
    $leer = @{ Modus = ''; Tage = 14; Worker = @(); Systeme = @(); Zielordner = $PWD.Path }
    $k = Get-MitKontrolle $leer $ordner $false; Remove-Item -LiteralPath $ordner -Recurse -Force
    Pruefe "Kontrolle: Auftrag der App gelesen $($k.Hinderung)" ([bool]$k.Kontrolle)
    $wahl = $script:Fenster; $vorher = $script:Auftrag; Initialize-Fenster $k
    Pruefe 'Kontrolle: Fenster zeigt den Auftrag' ((Get-Teil 'Titel').Text -eq 'Kontrolle nach dem Beheben' -and (Get-Teil 'Liste').Children.Count -eq 2 -and (Get-Teil 'Auswahl').Visibility -eq 'Collapsed')
    Save-Bild '14-kontrolle'
    Klick (Get-Teil 'KontrolleWeg')
    Pruefe 'Kontrolle: weggelassen führt zur normalen Auswahl' ((Get-Teil 'Titel').Text -eq 'Das wird auf MGMT-01 gelesen' -and (Get-Teil 'Auswahl').Visibility -eq 'Visible' -and (Get-Teil 'Verzeichnis').IsChecked)
    $script:Fenster = $wahl; $script:Auftrag = $vorher

    # Vorab-Prüfung: Ping echt, Ergebnis nachgestellt
    Pruefe 'Vorab: Ping an diesen Rechner und an einen Namen ohne System' ((Test-Antwort 'localhost') -and -not (Test-Antwort 'gibt-es-nicht.muster.invalid'))
    $lauf = ${function:Read-Vorab}
    function Read-Vorab([hashtable]$Auftrag, [scriptblock]$Fortschritt) {
        $o = @($script:Vorab | Where-Object { $_.Feld -eq 'Systeme' })
        foreach ($x in $script:Vorab) { Set-Vorab $x 'Bereit' '' }
        Set-Vorab $o[0] 'Geht nicht' (Get-Vorabrat $script:WinrmZu); Set-Vorab $o[1] 'Geht nicht' (Get-Vorabrat 'Zugriff verweigert'); $null = & $Fortschritt; $true
    }
    (Get-Teil 'Geprueft').IsChecked = $true; Klick (Get-Teil 'VorabPruefen')
    Pruefe "Vorab: Ergebnis mit echtem WPF: $((Get-Teil 'Titel').Text) $((Get-Teil 'Meldung').Text)" ((Get-Teil 'Titel').Text -eq 'Vorab geprüft: 2 Punkte sind offen' -and (Get-Teil 'Starten').Content -eq 'Trotzdem lesen')
    Save-Bild '13-vorab-pruefung' 900 780
    Klick (Get-Teil 'Zurueck'); Set-Item -Path function:Read-Vorab -Value $lauf

    # Der Lauf selbst ist nachgestellt: zuerst ein Stand unterwegs, dann das Ergebnis
    function Start-Lesen([hashtable]$Auftrag, [scriptblock]$Fortschritt) {
        $script:Melder = $Fortschritt; $script:Abbruch = $false; $script:Konten = @{}; $script:Rest = ''; $script:Arbeitsplaetze = 0; $script:Unbekannte = 0
        $script:Ziele = @(foreach ($s in $Auftrag.Systeme) { @{ Name = $s.Name; Adresse = $s.Adresse; Rolle = $s.Rolle; Vermutung = $s.Rolle; Bestaetigt = $true; Stand = 'Wartet'; Detail = ''; Seit = Get-Date; Fertig = $false; Fehlt = $false } })
        $z = $script:Ziele
        foreach ($i in 0..2) { $z[$i].Stand = 'Gelesen'; $z[$i].Detail = '8 von 8 Bereichen'; $z[$i].Fertig = $true }
        $z[3].Stand = 'Nicht gelesen'; $z[3].Detail = $script:WinrmZu; $z[3].Fertig = $true; $z[3].Fehlt = $true
        foreach ($i in 4..7) { $z[$i].Stand = 'Liest'; $z[$i].Seit = (Get-Date).AddSeconds(-(75, 65, 25, 12)[$i - 4]) }
        $script:Bereich = 'ziele'; Send-Fortschritt 'Liest'; Save-Bild '9-waehrend-des-lesens'
        foreach ($i in 4..7) { $z[$i].Stand = 'Gelesen'; $z[$i].Detail = $(if ($i -lt 6) { '8 von 8 Bereichen' } else { '4 von 4 Bereichen' }); $z[$i].Fertig = $true }
        $z[8].Stand = 'Teilweise gelesen'; $z[8].Detail = 'Defender: Befehl fehlt, Modul oder Funktion nicht installiert'; $z[8].Fertig = $true
        Send-Fortschritt '' $z[8]
        foreach ($b in 'ad', 'citrix', 'container') { $script:Bereich = $b; Send-Fortschritt 'Liest'; Send-Fortschritt '' @{ Bereich = $b; Status = 'gelesen'; Anzahl = 212; Grund = ''; NichtLesbar = @() } }
        @{ Zip = 'C:\Temp\Sammler\MGMT-01_2026-12-29.zip'; Sha256 = '0' * 64; Hinweis = ''; Testbericht = 'erfunden'; Bereiche = $script:Fertig; Namen = $true }
    }
    Klick (Get-Teil 'Starten')
    Pruefe "Ergebnis mit echtem WPF: $((Get-Teil 'Titel').Text) $((Get-Teil 'Meldung').Text)" ((Get-Teil 'Titel').Text -eq 'Fertig. 2 Angaben fehlen.' -and (Get-Teil 'Nochmals').Visibility -eq 'Visible')
    Save-Bild '10-fertig' 900 780
}
catch { Pruefe "Ansichten zu anderen Systemen: $($_.Exception.Message) $($_.ScriptStackTrace)" $false }
finally { $env:COMPUTERNAME = $rechner }

if ($fehler) { Write-Host "$fehler Fehler"; exit 1 }
Write-Host 'Sammler auf Windows grün'
