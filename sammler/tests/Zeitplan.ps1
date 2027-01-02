# Tests zum Zeitplan. Test-Sammler.ps1 lädt diese Datei. Alle Namen, SIDs und Werte sind erfunden.
Set-Lage
$eigene = 'S-1-5-21-1-2-3-1105'; $dienst = 'S-1-5-21-1-2-3-1150'
function Get-EigeneSid { 'S-1-5-21-1-2-3-1105' }
function Get-Kontosid([string]$Konto) { if ($Konto -match 'svc-sammler\$$') { 'S-1-5-21-1-2-3-1150' } else { '' } }
$laufwerk = ${function:Get-Laufwerksfehler}
function Plan-Auftrag([hashtable]$Anders) {
    $a = @{ Modus = 'Verwaltungsserver'; Tage = 7; Worker = @(); Systeme = @(@{ Name = 'CTX-W002'; Adresse = 'ctx-w002.geheim.test'; System = 'x'; Rolle = 'Worker'; Gruppe = 'x'; Hinweis = ''; Bestaetigt = $true }, @{ Name = 'FILES01'; Adresse = 'files01'; System = 'x'; Rolle = 'Server'; Gruppe = ''; Hinweis = ''; Bestaetigt = $false })
        Dieser = $false; DeliveryController = ''; Containerfreigabe = ''; ActiveDirectory = $true; Gruppenrichtlinien = $false; Zielordner = 'x' }
    if ($Anders) { foreach ($k in $Anders.Keys) { $a[$k] = $Anders[$k] } }; $a
}
function Plan-Ordner { $o = New-Testordner; Set-Content -LiteralPath (Join-Path $o 'Sammler.ps1') -Value 'x'; $o }
function Plan-Datei([string]$Ordner) { Join-Path $Ordner 'zeitplan.json' }

# --- Ordner: Wer darf etwas ändern? ---
Pruefe 'Zeitplan: Netzlaufwerk und Freigabe sind kein Ort für den Sammler' ((Get-Laufwerksfehler '\\files01\x') -and (Get-Laufwerksfehler 'Z:\Sammler') -and -not (Get-Laufwerksfehler 'C:\Sammler'))
function Get-Laufwerksfehler([string]$Ordner) { '' }
$nur = 'O:BAG:BAD:PAI(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)'
$faelle = [ordered]@{
    'nur Administratoren und SYSTEM' = $nur, ''; 'eigenes Konto und Dienstkonto' = "O:${eigene}G:BAD:P(A;;FA;;;BA)(A;;FA;;;$eigene)(A;OICI;0x1301bf;;;$dienst)", ''
    'TrustedInstaller, Domänen-Admins und Ersteller' = "O:S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464G:BAD:(A;;FA;;;DA)(A;OICIIO;GA;;;CO)(A;;FA;;;S-1-5-21-1-2-3-512)", ''
    'Verbot für Benutzer stört nicht' = "$nur(D;;FA;;;BU)", ''
    'Benutzer dürfen ändern' = "$nur(A;OICI;0x1301bf;;;BU)", 'Benutzer'; 'Angemeldete dürfen nur Ordner anlegen' = "$nur(A;;LC;;;AU)", 'angemeldeten Benutzer'; 'Benutzer dürfen nur Dateien anlegen' = "$nur(A;;DC;;;BU)", 'Benutzer'
    'Jeder darf alles' = "$nur(A;;FA;;;WD)", 'Jeder'; 'nur vererbt an neue Dateien' = "$nur(A;OICIIO;SDGXGWGR;;;AU)", 'angemeldeten Benutzer'; 'anderes Konto' = "$nur(A;;0x1301bf;;;S-1-5-21-1-2-3-1199)", 'anderes Konto'
    'fremder Besitzer' = 'O:S-1-5-21-1-2-3-1199G:BAD:P(A;;FA;;;BA)', 'anderes Konto'; 'unbekanntes Kürzel' = "$nur(A;;QQ;;;BU)", 'Benutzer'; 'Bedingung' = "$nur(XA;;FX;;;BU;(Member_of {SID(BA)}))", 'nicht lesbar'
    'ohne Rechteliste' = 'O:BAG:BAD:NO_ACCESS_CONTROL', 'nicht lesbar'; 'leer' = '', 'nicht lesbar'
}
$falsch = @(foreach ($n in $faelle.Keys) {
        $o = Plan-Ordner; Set-Lage @{ Rechte = @{ $o = $faelle[$n][0] } }; $s = Get-Ordnerschutz $o @($eigene, $dienst); $soll = $faelle[$n][1]
        if ($(if ($soll) { $s.Fehler -notmatch $soll } else { $s.Fehler })) { "${n}: $($s.Fehler)" } })
Pruefe "Zeitplan: geschützter Ordner ($($falsch -join ' | '))" ($falsch.Count -eq 0)
$o = Plan-Ordner; Set-Lage @{ Rechte = @{ (Join-Path $o 'Sammler.ps1') = "$nur(A;;0x1301bf;;;BU)" } }
Pruefe 'Zeitplan: Auch das Skript selbst zählt, nicht nur der Ordner' ((Get-Ordnerschutz $o @($eigene)).Fehler -match 'Benutzer')
Set-Lage @{ Rechte = @{ $o = "$nur(A;OICI;0x1200a9;;;BU)" } }; $s = Get-Ordnerschutz $o @($eigene)
Pruefe 'Zeitplan: Dürfen Benutzer nur lesen, ist es ein Hinweis' (-not $s.Fehler -and $s.Warnung -match 'lesen')
$oben = Split-Path $o -Parent
Set-Lage @{ Rechte = @{ $oben = "$nur(A;;LC;;;AU)(A;OICIIO;SDGXGWGR;;;AU)(A;OICI;0x1200a9;;;BU)" } }; $gut = Get-Ordnerschutz $o @($eigene)
Set-Lage @{ Rechte = @{ $oben = "$nur(A;;0x1301bf;;;BU)" } }; $schlecht = Get-Ordnerschutz $o @($eigene)
Pruefe 'Zeitplan: Im Ordner darüber darf man anlegen, aber nicht umbenennen' (-not $gut.Fehler -and -not $gut.Warnung -and $schlecht.Fehler -match 'darüber')

$wurzel = $o; while (Split-Path $wurzel -Parent) { $wurzel = Split-Path $wurzel -Parent }; Set-Lage @{ Rechte = @{ $wurzel = "$nur(A;;0x1301bf;;;AU)" } }; $gut = Get-Ordnerschutz $o @($eigene)
Set-Lage @{ Rechte = @{ $wurzel = "$nur(A;;FA;;;AU)" } }; $schlecht = Get-Ordnerschutz $o @($eigene)
Pruefe 'Zeitplan: Die Wurzel des Laufwerks kann niemand löschen oder umbenennen, «Ändern» stört dort nicht' (-not $gut.Fehler -and $schlecht.Fehler -match 'anderen Ordner')

# --- Einschalten ---
Set-Lage; $o = Plan-Ordner; $null = Get-Aufgabenrufe
Pruefe 'Zeitplan: ohne Aufgabe ist er aus' ((Get-Zeitplan $o).Stand -eq 'aus')
Set-Lage @{ Admin = $false }
Pruefe 'Zeitplan: ohne Administratorrechte ist es unbekannt, nicht «aus»' ((Get-Zeitplan $o).Stand -eq 'unbekannt')
Set-Lage; $f = Save-Zeitplan (Plan-Auftrag) @('Mo', 'Mi', 'So') '20:05' 'MUSTER\svc-sammler$' $o
$t = Get-Lage 'Aufgabe'; $z = Get-Zeitplan $o
Pruefe "Zeitplan: Aufgabe mit Name, Programm und Ordner ($f)" (-not $f -and "$(Get-Aufgabenrufe)" -eq 'Register \fleXunite Sammler' -and $t.Actions[0].Execute -match 'System32\\WindowsPowerShell\\v1\.0\\powershell\.exe$' -and $t.Actions[0].Arguments -match '^-NoProfile -NonInteractive (-ExecutionPolicy Bypass )?-File ".+Sammler\.ps1" -Geplant$')
Pruefe 'Zeitplan: Startzeit ohne Zeitzone, sonst verschiebt sie sich bei der Zeitumstellung' ($t.Triggers[0].StartBoundary -match '^\d{4}-\d\d-\d\dT20:05:00$' -and $t.Triggers[0].DaysOfWeek -eq 11)
Pruefe 'Zeitplan: Dienstkonto ohne Kennwort, höchste Rechte, nie zwei Läufe' ($t.Principal.LogonType -eq 'Password' -and $t.Principal.UserId -eq 'MUSTER\svc-sammler$' -and $t.Principal.RunLevel -eq 'Highest' -and $t.Settings.MultipleInstances -eq 'IgnoreNew')
Pruefe 'Zeitplan: wird zurückgelesen' ($z.Stand -eq 'an' -and $z.Ordner -eq $o -and ($z.Tage -join ',') -eq 'Mo,Mi,So' -and $z.Uhrzeit -eq '20:05' -and $z.Konto -eq 'MUSTER\svc-sammler$' -and -not $z.Plan.Fehler)
$p = (Read-Zeitplan $o).Auftrag
Pruefe 'Zeitplan: Auswahl bleibt erhalten' ($p.Modus -eq 'Verwaltungsserver' -and $p.Tage -eq 7 -and $p.Systeme.Count -eq 2 -and $p.Systeme[0].Adresse -eq 'ctx-w002.geheim.test' -and $p.Systeme[0].Name -eq 'CTX-W002' -and $p.Systeme[0].Rolle -eq 'Worker' -and $p.Systeme[0].Bestaetigt -and -not $p.Systeme[1].Bestaetigt -and $p.ActiveDirectory -and -not $p.Gruppenrichtlinien -and $p.Zielordner -eq $o)
$env:USERDOMAIN = 'MUSTER'; $f = Save-Zeitplan (Plan-Auftrag) @('Fr') '07:00' '' $o; $t = Get-Lage 'Aufgabe'
Pruefe 'Zeitplan: eigenes Konto läuft nur angemeldet' (-not $f -and $t.Principal.LogonType -eq 'Interactive' -and $t.Principal.UserId -eq 'MUSTER\erika.muster' -and (Get-Zeitplan $o).Konto -eq '')
function Get-ExecutionPolicy { param($Scope, [switch]$List) 'AllSigned' }; $null = Save-Zeitplan (Plan-Auftrag) @('Fr') '07:00' '' $o; $a = (Get-Lage 'Aufgabe').Actions[0].Arguments
function Get-ExecutionPolicy { param($Scope, [switch]$List) 'Bypass' }; $null = Save-Zeitplan (Plan-Auftrag) @('Fr') '07:00' '' $o; $b = (Get-Lage 'Aufgabe').Actions[0].Arguments
Remove-Item function:Get-ExecutionPolicy
Pruefe 'Zeitplan: umgeht die Execution Policy nur, wenn der Sammler so gestartet wurde' ($a -notmatch 'Bypass' -and $b -match '-ExecutionPolicy Bypass ')

# --- Was nicht geht ---
$null = Get-Aufgabenrufe; $vorher = Get-Content -LiteralPath (Plan-Datei $o) -Raw
$f = @((Save-Zeitplan (Plan-Auftrag) @() '20:00' '' $o), (Save-Zeitplan (Plan-Auftrag) @('Mo') '25:00' '' $o), (Save-Zeitplan (Plan-Auftrag) @('Mo') "20:00`n" '' $o), (Save-Zeitplan (Plan-Auftrag) @('Mo') '20:00' 'MUSTER\hans' $o), (Save-Zeitplan (Plan-Auftrag) @('Mo') '20:00' 'MUSTER\anders$' $o), (Save-Zeitplan (Plan-Auftrag @{ Modus = 'EntraId' }) @('Mo') '20:00' '' $o))
Pruefe "Zeitplan: ohne Tag, mit falscher Zeit, falschem Konto oder Modus bleibt alles, wie es war" (@($f | Where-Object { $_ }).Count -eq 6 -and $f[0] -match 'Wochentag' -and $f[1] -match 'Uhrzeit' -and $f[3] -match '\$' -and $f[4] -match 'nicht gefunden' -and @(Get-Aufgabenrufe).Count -eq 0 -and (Get-Content -LiteralPath (Plan-Datei $o) -Raw) -eq $vorher)
Set-Lage @{ Admin = $false }; $f = Save-Zeitplan (Plan-Auftrag) @('Mo') '20:00' '' $o
Pruefe 'Zeitplan: braucht Administratorrechte' ($f -match 'Administrator' -and @(Get-Aufgabenrufe).Count -eq 0)
Set-Lage @{ AufgabeGesperrt = $true }; $f = Save-Zeitplan (Plan-Auftrag @{ Tage = 30 }) @('Mo') '20:00' '' $o
Pruefe "Zeitplan: lässt sich die Aufgabe nicht anlegen, ist die alte Datei wieder da ($f)" ($f -match 'nicht anlegen' -and $f -notmatch 'GEHEIM' -and (Get-Content -LiteralPath (Plan-Datei $o) -Raw).Trim() -eq $vorher.Trim())
$neu = Plan-Ordner; $f = Save-Zeitplan (Plan-Auftrag) @('Mo') '20:00' '' $neu
Pruefe 'Zeitplan: und ohne alte Datei bleibt keine liegen' ($f -and -not (Test-Path -LiteralPath (Plan-Datei $neu)))
$neu = Plan-Ordner; Set-Lage @{ Rechte = @{ $neu = "$nur(A;;FA;;;WD)" } }; $f = Save-Zeitplan (Plan-Auftrag) @('Mo') '20:00' '' $neu
Pruefe 'Zeitplan: ein ungeschützter Ordner verhindert das Einschalten' ($f -match 'Jeder' -and @(Get-Aufgabenrufe).Count -eq 0 -and -not (Test-Path -LiteralPath (Plan-Datei $neu)))
$fremd = New-Objekt @{ State = 'Ready'; Actions = @(New-Objekt @{ Execute = 'C:\x.exe'; Arguments = '-File "D:\Sammler.ps1" -Geplant; x' }); Triggers = @(); Principal = New-Objekt @{ UserId = 'x' } }
Set-Lage @{ Aufgabe = $fremd }; $f = Save-Zeitplan (Plan-Auftrag) @('Mo') '20:00' '' $o; $g = Remove-Zeitplan $o
Pruefe 'Zeitplan: eine fremde Aufgabe mit demselben Namen bleibt unberührt' ((Get-Zeitplan $o).Stand -eq 'fremd' -and $f -match 'nicht vom Sammler' -and $g -match 'nicht vom Sammler' -and @(Get-Aufgabenrufe).Count -eq 0)

# --- Datei sicher schreiben ---
Set-Lage; $o = Plan-Ordner; $null = Save-Zeitplan (Plan-Auftrag) @('Mo') '20:00' '' $o; $vorher = Get-Content -LiteralPath (Plan-Datei $o) -Raw
function Set-Content { param($LiteralPath, $Value, $Encoding) Microsoft.PowerShell.Management\Set-Content -LiteralPath $LiteralPath -Value "$Value".Substring(0, 20) -Encoding $Encoding; throw 'Datenträger voll' }
$f = ''; try { Write-Zeitplan $o ($vorher + ' ') } catch { $f = 'Fehler' }; Remove-Item function:Set-Content
Pruefe 'Zeitplan: voller Datenträger, die Auswahl bleibt ganz' ($f -and (Get-Content -LiteralPath (Plan-Datei $o) -Raw) -eq $vorher -and @(Get-ChildItem -LiteralPath $o).Count -eq 2)

# --- Umziehen und entfernen ---
Set-Lage; $alt = Plan-Ordner; $neu = Plan-Ordner; $null = Save-Zeitplan (Plan-Auftrag) @('Mo') '20:00' '' $alt
Pruefe 'Zeitplan: Ein Sammler in einem anderen Ordner erkennt den Zeitplan' ((Get-Zeitplan $neu).Stand -eq 'an' -and (Get-Zeitplan $neu).Ordner -eq $alt -and (Get-Zeitplan $neu).Plan.Auftrag.Systeme.Count -eq 2)
$f = Save-Zeitplan (Plan-Auftrag) @('Di') '21:00' '' $neu
Pruefe 'Zeitplan: «ändern» übernimmt den neuen Ordner und lässt keine alte Datei liegen' (-not $f -and (Get-Zeitplan $alt).Ordner -eq $neu -and -not (Test-Path -LiteralPath (Plan-Datei $alt)))
Set-Content -LiteralPath (Join-Path $neu 'MGMT-01_2027-01-04.zip') -Value 'x'; $null = Get-Aufgabenrufe; $f = Remove-Zeitplan $neu
Pruefe 'Zeitplan: Entfernen löscht Aufgabe und Datei, die ZIP bleiben' (-not $f -and "$(Get-Aufgabenrufe)" -eq 'Unregister \fleXunite Sammler' -and (Get-Zeitplan $neu).Stand -eq 'aus' -and -not (Test-Path -LiteralPath (Plan-Datei $neu)) -and @(Get-ChildItem -LiteralPath $neu).Count -eq 2)

# --- Datei von Hand verändert ---
$null = Save-Zeitplan (Plan-Auftrag) @('Mo') '20:00' '' $o; $gut = Get-Content -LiteralPath (Plan-Datei $o) -Raw
$falsch = @(foreach ($paar in @('"Format":  1', '"Format":  2'), @('"Tage":  7', '"Tage":  31'), @('"Tage":  7', '"Tage":  7, "Befehl":  "calc"'), @('ctx-w002.geheim.test', 'x;calc'), @('"Rolle":  "Server"', '"Rolle":  "Ziel"'), @('"DeliveryController":  ""', '"DeliveryController":  "x & calc"'), @('"ActiveDirectory":  true', '"ActiveDirectory":  "ja"'), @('{', 'x')) {
        $muster = [regex]::Escape($paar[0]) -replace ':\\ \\ ', ':\s*'; $text = $gut -replace $muster, $paar[1]
        if ($text -eq $gut) { "$($paar[0]) kommt nicht vor" }; Set-Content -LiteralPath (Plan-Datei $o) -Value $text -Encoding UTF8
        $p = Read-Zeitplan $o; if (-not $p.Fehler -or $p.Auftrag) { $paar[1] } })
Pruefe "Zeitplan: eine veränderte Datei gilt ganz als ungültig ($($falsch -join ' | '))" ($falsch.Count -eq 0)
Pruefe 'Zeitplan: ohne Datei gibt es keinen Plan' ($null -eq (Read-Zeitplan (New-Testordner)))

# --- Lauf ohne Rückfrage ---
function Plan-Lauf([string]$Ordner, [hashtable]$Lage) { if (-not $Lage) { $Lage = @{} }; $Lage.Antworten = @(); Set-Lage $Lage; $null = Get-Ausgabe; $c = @(Start-Geplant $Ordner)
    @{ Code = $c[-1]; Anzahl = $c.Count; Zip = @(Get-ChildItem -LiteralPath $Ordner -Filter '*.zip').Count; Alle = @(Get-ChildItem -LiteralPath $Ordner).Count; Plan = Read-Zeitplan $Ordner; Text = Get-Ausgabe } }
Set-Lage; $o = Plan-Ordner; $null = Save-Zeitplan (Plan-Auftrag @{ ActiveDirectory = $false }) @('Mo') '20:00' '' $o; $vorher = Get-Date
Set-Content -LiteralPath (Join-Path $o 'kontrolle.json') -Value '{"Format":1,"Erstellt":"2026-12-31","Modus":"Verwaltungsserver","Tage":21,"Systeme":[{"Name":"ANDERS01","Rolle":"Worker","Bereiche":["defender"]}]}'
$null = Get-Auftraege; $l = Plan-Lauf $o @{ Ziele = @{ 'FILES01' = @{ Fehler = 'CannotConnect,x' } } }; $jobs = @((Get-Auftraege).Liste | ForEach-Object { $_.Kurz })
Pruefe "Zeitplan: Lauf schreibt ZIP und Testbericht ohne Frage ($($l.Code), $($l.Zip), $($l.Alle), $($l.Text))" ($l.Code -eq 0 -and $l.Anzahl -eq 1 -and $l.Zip -eq 1 -and $l.Alle -eq 5 -and -not $l.Text)
Pruefe "Zeitplan: kontrolle.json zählt nicht ($($jobs -join ','))" ($jobs -contains 'CTX-W002' -and $jobs -notcontains 'ANDERS01')
Pruefe "Zeitplan: Ergebnis steht in der Datei ($($l.Plan.Letzter.Text))" ($l.Plan.Letzter.Erfolg -and $l.Plan.Letzter.Text -match '^1 von 2 Systemen gelesen(, davon 1 mit Lücken)?\. Nicht gelesen: 1\.' -and $l.Plan.Letzter.Beginn -ge $vorher.AddSeconds(-1) -and $l.Plan.Auftrag.Systeme.Count -eq 2)
$l = Plan-Lauf $o @{ Ziele = @{ 'FILES01' = @{ Fehler = 'CannotConnect,x' }; 'CTX-W002' = @{ Fehler = 'CannotConnect,x' } } }
Pruefe "Zeitplan: kein einziges System gelesen ist kein Erfolg ($($l.Code), $($l.Plan.Letzter.Text))" ($l.Code -eq 1 -and -not $l.Plan.Letzter.Erfolg -and $l.Plan.Letzter.Text -match '^0 von 2')
$n = @(Get-ChildItem -LiteralPath $o -Filter '*.zip').Count; $null = Get-Auftraege; $l = Plan-Lauf $o @{ Rechte = @{ (Join-Path $o 'Sammler.ps1') = "$nur(A;;0x1301bf;;;BU)" } }
Pruefe "Zeitplan: Ordner nicht mehr geschützt, kein Lauf, Grund in der Datei ($($l.Plan.Letzter.Text))" ($l.Code -eq 1 -and $l.Zip -eq $n -and $l.Plan.Letzter.Text -match 'nicht mehr geschützt' -and $l.Plan.Letzter.Text -match 'Benutzer' -and $l.Plan.Eingerichtet -eq $eigene)
$l = Plan-Lauf $o @{ Rechte = @{ (Split-Path $o -Parent) = '' } }; Pruefe 'Zeitplan: Kann das Dienstkonto die Rechte weiter oben nicht lesen, läuft er trotzdem' ($l.Code -eq 0)
$text = Get-Content -LiteralPath (Plan-Datei $o) -Raw; Set-Content -LiteralPath (Plan-Datei $o) -Value ($text -replace '"Format":\s*1', '"Format": 9') -Encoding UTF8; $n = @(Get-ChildItem -LiteralPath $o -Filter '*.zip').Count
$l = Plan-Lauf $o; Pruefe 'Zeitplan: ungültige Datei, kein Lauf' ($l.Code -eq 1 -and $l.Zip -eq $n)
$leer = Plan-Ordner; $l = Plan-Lauf $leer; Pruefe 'Zeitplan: ohne Datei kein Lauf und keine neue Datei' ($l.Code -eq 1 -and $l.Alle -eq 1)
Set-Lage; $null = Save-Zeitplan (Plan-Auftrag @{ ActiveDirectory = $false; DeliveryController = 'ddc01' }) @('Mo') '20:00' '' $o; $l = Plan-Lauf $o @{ Dns = @{ 'ddc01' = @('8.8.8.8') } }
Pruefe "Zeitplan: geht der Auftrag nicht mehr, steht der Grund in der Datei ($($l.Plan.Letzter.Text))" ($l.Code -eq 1 -and $l.Plan.Letzter.Text -and -not $l.Plan.Letzter.Erfolg)
Set-Lage; $null = Save-Zeitplan (Plan-Auftrag @{ ActiveDirectory = $false }) @('Mo') '20:00' '' $o; $lesen = ${function:Start-Lesen}
function Start-Lesen { Remove-Zeitplandatei $o; @{ Abgebrochen = $false; Zip = 'x'; Hinweis = ''; Bereiche = @() } }; $script:Ziele = @(); $l = Plan-Lauf $o
Pruefe 'Zeitplan: während des Laufs entfernt, die Datei kommt nicht wieder' (-not (Test-Path -LiteralPath (Plan-Datei $o)))
$null = Save-Zeitplan (Plan-Auftrag) @('Mo') '20:00' '' $o; function Start-Lesen { throw 'GEHEIM' }; $l = Plan-Lauf $o
Pruefe "Zeitplan: ein Abbruch mit Fehler steht in der Datei ($($l.Plan.Letzter.Text))" ($l.Code -eq 1 -and $l.Plan.Letzter.Text -and $l.Plan.Letzter.Text -notmatch 'GEHEIM')
$dns = $env:USERDNSDOMAIN; $env:USERDNSDOMAIN = ''; function Start-Lesen { throw "x" }; $null = Save-Zeitplan (Plan-Auftrag) @('Mo') '20:00' '' $o; $null = Plan-Lauf $o
Pruefe "Zeitplan: ohne Domäne in der Umgebung gilt die des Servers ($env:USERDNSDOMAIN)" ($env:USERDNSDOMAIN -eq 'geheim.test'); $env:USERDNSDOMAIN = $dns
Set-Item -Path function:Start-Lesen -Value $lesen

$ohne = Plan-Auftrag @{ Systeme = @(); DeliveryController = 'ddc01' }
function Teilpaket([string]$Citrix, [string]$Ad) { @{ Abgebrochen = $false; Zip = 'x'; Hinweis = ''; Bereiche = @(@{ Bereich = 'citrix'; System = 'x'; Status = $Citrix; Grund = 'Keine Rechte'; Anzahl = 1 }, @{ Bereich = 'ad'; System = 'x'; Status = $Ad; Grund = 'Kein Zugriff'; Anzahl = 1 }) } }
$e = Get-Laufergebnis $ohne (Teilpaket 'nicht gelesen' 'nicht gelesen'); Pruefe "Zeitplan: ohne Systeme und kein Bereich gelesen ist kein Erfolg ($($e.Text))" (-not $e.Erfolg -and $e.Text -match 'Ohne Ergebnis: .*Citrix' -and $e.Text -match 'Active Directory')
$e = Get-Laufergebnis $ohne (Teilpaket 'nicht gelesen' 'gelesen'); Pruefe "Zeitplan: ein Bereich fehlt, Erfolg mit Lücke ($($e.Text))" ($e.Erfolg -and $e.Text -match 'Ohne Ergebnis: .*Citrix' -and $e.Text -match 'Keine Rechte')
$e = Get-Laufergebnis $ohne (Teilpaket 'gelesen' 'gelesen'); Pruefe "Zeitplan: alles gelesen ($($e.Text))" ($e.Erfolg -and $e.Text -notmatch 'Ohne Ergebnis')
$script:Ziele = @(@{ Name = 'FILES01'; Stand = 'Gelesen'; Detail = '' }); $e = Get-Laufergebnis (Plan-Auftrag @{ DeliveryController = 'ddc01' }) (Teilpaket 'nicht gelesen' 'gelesen'); $script:Ziele = @()
Pruefe "Zeitplan: Systeme gelesen, Citrix nicht, steht im Text ($($e.Text))" ($e.Erfolg -and $e.Text -match '^1 von 1 System' -and $e.Text -match 'Ohne Ergebnis: .*Citrix')
$e = Get-Laufergebnis $ohne (Teilpaket 'teilweise' 'gelesen'); Pruefe "Zeitplan: ein Bereich mit Lücken steht im Text ($($e.Text))" ($e.Erfolg -and $e.Text -match 'Mit Lücken: .*Citrix' -and $e.Text -notmatch 'Ohne Ergebnis')
$script:Ziele = @(@{ Name = 'A'; Stand = 'Teilweise gelesen'; Detail = '' }, @{ Name = 'B'; Stand = 'Gelesen'; Detail = '' }, @{ Name = 'C'; Stand = 'Nicht gelesen'; Detail = '' }); $e = Get-Laufergebnis (Plan-Auftrag @{ DeliveryController = 'ddc01' }) (Teilpaket 'gelesen' 'gelesen'); $script:Ziele = @()
Pruefe "Zeitplan: Systeme mit Lücken stehen im Text ($($e.Text))" ($e.Text -eq '2 von 3 Systemen gelesen, davon 1 mit Lücken. Nicht gelesen: 1. Die Gründe stehen im Testbericht.')

# --- Letzter Lauf ---
$b = [datetime]'2027-01-11T20:00:00'
function Letzter([hashtable]$Anders) { $z = @{ Laeuft = $false; LetzterStart = $b; Code = 0; Plan = @{ Fehler = ''; Letzter = @{ Beginn = $b.AddSeconds(9); Erfolg = $true; Text = '8 von 9 Systemen gelesen.' } } }; foreach ($k in $Anders.Keys) { $z[$k] = $Anders[$k] }; Get-Letzterlauf $z }
$l = Letzter @{}; Pruefe "Zeitplan: letzter Lauf gut ($($l.Titel))" ($l.Art -eq 'gut' -and $l.Titel -eq 'Montag, 11.01.2027, 20:00' -and $l.Text -match '8 von 9')
Pruefe 'Zeitplan: läuft, noch nie gelaufen' ((Letzter @{ Laeuft = $true }).Art -eq 'laeuft' -and (Letzter @{ LetzterStart = $null; Code = 267011; Plan = @{ Fehler = ''; Letzter = $null } }).Art -eq 'nie')
$l = Letzter @{ LetzterStart = $b.AddDays(1); Code = 2147943785 }
Pruefe "Zeitplan: gescheiterter Start zeigt nicht den alten Erfolg ($($l.Text))" ($l.Art -eq 'schlecht' -and $l.Titel -match '^Dienstag, 12' -and $l.Text -match 'Stapelverarbeitungsauftrag')
Pruefe 'Zeitplan: Anmeldung verweigert, unbekannter Code' ((Letzter @{ LetzterStart = $b.AddDays(1); Code = 2147943726 }).Text -match 'Anmeldung' -and (Letzter @{ LetzterStart = $b.AddDays(1); Code = 1 }).Text -match 'Code 0x1\b')
Pruefe 'Zeitplan: Mein Konto war nicht angemeldet, Fenster geschlossen' ((Letzter @{ LetzterStart = $b.AddDays(1); Code = 2147943645 }).Text -match 'nicht angemeldet' -and (Letzter @{ LetzterStart = $b.AddDays(1); Code = 2147946720 }).Text -match 'nicht angemeldet' -and (Letzter @{ LetzterStart = $b.AddDays(1); Code = 2147946720; Konto = 'MUSTER\x$' }).Text -notmatch 'nicht angemeldet' -and (Letzter @{ LetzterStart = $b.AddDays(1); Code = 3221225786 }).Text -match 'geschlossen')
Pruefe 'Zeitplan: Lauf mit Lücken ist erkennbar' ((Letzter @{ Plan = @{ Fehler = ''; Letzter = @{ Beginn = $b.AddSeconds(9); Erfolg = $true; Text = '8 von 9 Systemen gelesen. Nicht gelesen: 1.' } } }).Luecken -and (Letzter @{ Plan = @{ Fehler = ''; Letzter = @{ Beginn = $b.AddSeconds(9); Erfolg = $true; Text = '9 von 9 Systemen gelesen, davon 9 mit Lücken.' } } }).Luecken -and -not (Letzter @{}).Luecken)
Pruefe 'Zeitplan: Code mit Fehler trotz passendem Beginn, zum Beispiel beim Neustart abgebrochen' ((Letzter @{ Code = 267014 }).Art -eq 'schlecht')

Set-Item -Path function:Get-Laufwerksfehler -Value $laufwerk; Set-Lage
