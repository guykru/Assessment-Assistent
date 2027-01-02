# Tests zum Sammler. Alle Namen, SIDs und Werte sind erfunden.
# Start: pwsh -NoProfile -File Test-Sammler.ps1   (unter Windows auch mit powershell.exe)
# Die Befehle von Windows sind durch Attrappen ersetzt. Das ersetzt keinen Lauf auf einem echten System.
# Mit -ZipOrdner bleiben ZIP liegen, die der Vertragstest der App liest.
param([switch]$Eingeschraenkt, [string]$ZipOrdner)

$ErrorActionPreference = 'Stop'
$skript = Join-Path (Split-Path $PSScriptRoot -Parent) 'Sammler.ps1'
# Module von Microsoft sind bei AppLocker und WDAC vertrauenswürdig und laufen voll. Hier nachgestellt, indem sie vor der Einschränkung geladen werden.
Import-Module Microsoft.PowerShell.Archive
Import-Module (Join-Path $PSScriptRoot 'Attrappen.psm1') -Force -Global -DisableNameChecking

if (-not $Eingeschraenkt) {
    # --- Nachweis «liest nur» am Quelltext ---
    $liste = Import-PowerShellDataFile (Join-Path $PSScriptRoot 'Befehle.psd1')
    $q = Read-Quelltext (Get-Content -LiteralPath $skript -Raw -Encoding UTF8)
    function Ohne([string]$Name, $Verstoesse) { $v = @($Verstoesse | Where-Object { $_ }); Pruefe ($Name + $(if ($v) { ': ' + ($v -join ' | ') })) ($v.Count -eq 0) }
    Ohne 'Skript ohne Syntaxfehler' $q.Syntaxfehler
    Ohne 'Nur erlaubte Befehle, schreibende nur beim Ausgeben' (Get-FremdeBefehle $q $liste)
    Ohne 'Kein .NET-Aufruf ausserhalb der Liste' (Get-FremdeTypen $q $liste)
    Ohne 'Syntax von 5.1' (Get-NeueSyntax $q)
    # Funktionen und CDXML aus Modulen erben die Vorgabe des Skripts nicht
    $ausModul = 'Get-MpPreference', 'Get-MpComputerStatus', 'Get-SmbServerConfiguration', 'Get-SmbClientConfiguration', 'Get-NetFirewallProfile', 'Get-ScheduledTask', 'Get-AppxPackage', 'Get-FileHash', 'Compress-Archive', 'Get-ScheduledTaskInfo', 'New-ScheduledTaskAction', 'New-ScheduledTaskTrigger', 'New-ScheduledTaskPrincipal', 'New-ScheduledTaskSettingsSet', 'Register-ScheduledTask', 'Unregister-ScheduledTask', 'Start-ScheduledTask'
    Ohne 'Befehle aus Modulen brechen bei jedem Fehler ab' (Find-Ast $q.Ast 'CommandAst' | Where-Object { $_.GetCommandName() -in $ausModul -and $_.Extent.Text -notmatch '-ErrorAction Stop' } | ForEach-Object { $_.Extent.Text })
    Ohne 'BOM und CRLF' (Get-Schreibweise $skript)
    Ohne 'Erlaubnisliste enthält nichts Überflüssiges' (Get-Unbenutzt $q $liste)
    $frei = @($liste.NurIn.Keys | Where-Object { ($_ -ne 'Invoke-WebRequest' -or ($liste.NurIn[$_] -join ',') -ne 'Get-CitrixSeite') -and ($_ -ne 'Invoke-Command' -or ($liste.NurIn[$_] -join ',') -ne 'Start-Ziel') })
    Pruefe 'Erlaubnisliste ohne Netz, Dateizugriff und Codeausführung' (-not (($liste.Typen + $liste.Methoden + $liste.Lesend + $liste.Hilfen + $frei) -match '\bNet\.|IO\.File|Invoke-(Expression|WebRequest|RestMethod|Command)|WebClient|(?<!Get-GP)Registry'))
    $b = Read-Quelltext 'function Get-CitrixSeite { Invoke-WebRequest -Uri "$Basis$Abfrage" -Method Post -UseBasicParsing -UseDefaultCredentials -MaximumRedirection 0 -TimeoutSec 60 @direkt }; irm x'
    $m = Read-Quelltext 'function Get-Graph { Invoke-MgGraphRequest -Method POST -Uri $adresse -OutputType Hashtable }; Get-MgUser; function Connect-Mandant { Connect-MgGraph -Scopes a }'
    $n = @(Find-Ast $q.Ast 'CommandAst' | Where-Object { $_.GetCommandName() -eq 'Invoke-WebRequest' }).Count
    Pruefe 'Netz: Invoke-WebRequest nur in Get-CitrixSeite, nur GET, ohne Umleitung' ($n -eq 1 -and @(Get-FremdeAnfragen $q).Count -eq 0 -and @(Get-FremdeAnfragen $b).Count -eq 2)

    $n = @(Find-Ast $q.Ast 'CommandAst' | Where-Object { $_.GetCommandName() -match '^(Register|Unregister|Start|Set|Enable|Disable|Stop)-ScheduledTask$|^schtasks' -and $_.Extent.Text -notmatch "-TaskName \`$script:Aufgabenname -TaskPath '\\'" } | ForEach-Object { $_.Extent.Text })
    Ohne 'Zeitplan: geändert wird nur die eigene Aufgabe' $n
    Pruefe 'Zeitplan: Der Name der Aufgabe steht fest' (@(Find-Ast $q.Ast 'AssignmentStatementAst' | Where-Object { $_.Left.Extent.Text -match 'Aufgabenname' }).Count -eq 1)

    $ohne = @(foreach ($d in '../LIESMICH.txt', '../../src/AssessmentAssistent/wwwroot/js/06-sammler.js') { $t = (Get-Content -LiteralPath (Join-Path $PSScriptRoot $d) -Raw -Encoding UTF8) -replace '\s+', ' '
            foreach ($wort in 'gMSA', 'Anmelden als Stapelverarbeitungsauftrag', 'zeitplan\.json', 'Aufgabenplanung', 'löscht (er|der Sammler) (nie|keine)', 'nur Administratoren') { if ($t -notmatch $wort) { "$(Split-Path $d -Leaf): $wort" } } })
    Ohne 'Zeitplan: Kurzanleitung und App nennen Konto, Recht, Ordner und alte ZIP' $ohne
    Pruefe 'Zeitplan: Fenster und Kurzanleitung raten bei gelöschten Protokollen zum täglichen Lesen' (-not @(@('../LIESMICH.txt', '../Sammler.ps1') | Where-Object { ((Get-Content -LiteralPath (Join-Path $PSScriptRoot $_) -Raw -Encoding UTF8) -replace '\s+', ' ') -notmatch 'Werden die Protokolle jede Nacht gelöscht\? Dann täglich und kurz vor dem Löschen lesen\.' }))
    Pruefe 'Zeitplan: Kurzanleitung nennt die Befehle für den Ordner und zum Entfernen' ((Get-Content -LiteralPath (Join-Path $PSScriptRoot '../LIESMICH.txt') -Raw -Encoding UTF8) -match '(?s)icacls .+/inheritance:r.+schtasks /Delete /TN "fleXunite Sammler"')

    $z = Read-Quelltext 'function Start-Ziel { Invoke-Command -ComputerName x -ScriptBlock { 1 }; New-PSSessionOption -SkipCACheck; Start-Job { 1 } }'
    $n = @(Find-Ast $q.Ast 'CommandAst' | Where-Object { $_.GetCommandName() -eq 'Invoke-Command' }).Count
    Pruefe 'Andere Systeme: nur dieses Skript, nur in Start-Ziel, ohne Profil und ohne Kennwort' ($n -eq 1 -and @(Get-FremdeAnfragen $z).Count -eq 3)
    Pruefe 'Entra: nur GET, kein anderer Befehl des Moduls erlaubt' (@($q.Ast.Extent.Text -split '\n' -match '\bInvoke-MgGraphRequest -').Count -eq 1 -and @(Get-FremdeAnfragen $m).Count -eq 3)
    $f = @(Find-Ast $q.Ast 'FunctionDefinitionAst' | Where-Object { $_.Name -eq 'Find-Eintraege' })[0].Extent.Text
    Pruefe 'AD: Die Feldliste geht immer mit der Suche mit, ohne Ausweg auf alle Felder' ($f -match 'DirectorySearcher -ArgumentList \$wurzel, \$Filter, \$Felder' -and $f -notmatch '\bcatch\b|AddRange')
    $lies = @('../LIESMICH.txt', '../../src/AssessmentAssistent/wwwroot/js/06-sammler.js') | ForEach-Object { Get-Content -LiteralPath (Join-Path $PSScriptRoot $_) -Raw -Encoding UTF8 }
    Pruefe 'Andere Systeme: Kurzanleitung und App nennen Port, Rechte, Konto, Spuren und Sicherheitsteam' (@($lies | Where-Object { $_ -match '5985' -and $_ -match 'Administratorrechte' -and $_ -match 'Domänen-Admin' -and $_ -match 'Ereignisprotokoll' -and $_ -match 'Sicherheitsteam' }).Count -eq 2)
    Pruefe 'Active Directory: Kurzanleitung und App bitten, das Sicherheitsteam zu informieren' (@($lies | Where-Object { $_ -match 'wie\s+ein\s+Angriff\s+aussehen' }).Count -eq 2)
    $texte = @((Join-Path (Split-Path $PSScriptRoot -Parent) 'LIESMICH.txt'), (Join-Path $PSScriptRoot '../../src/AssessmentAssistent/wwwroot/js/06-sammler.js')) | ForEach-Object { Get-Content -LiteralPath $_ -Raw -Encoding UTF8 }
    Pruefe 'Entra: Kurzanleitung und App nennen dieselben drei Leserechte' (@($texte | Where-Object { $_ -match 'Connect-MgGraph -Scopes User\.Read, Policy\.Read\.All, RoleManagement\.Read\.Directory' -and $_ -match 'drei Leserechten' }).Count -eq 2)
    # Windows PowerShell 5.1 lässt im Constrained Language Mode keine Methoden geordneter Listen zu, PowerShell 7 schon
    Pruefe 'Constrained Language Mode: kein .Contains() einer geordneten Liste' ($q.Ast.Extent.Text -notmatch '\.Contains\(')
    Pruefe 'Meldungstexte werden nie gelesen' (-not (Find-Ast $q.Ast 'MemberExpressionAst' | Where-Object { "$($_.Member.Extent.Text)" -eq 'Message' }))

    # --- Gegenprobe: Jede Prüfung muss einen Verstoss finden ---
    $b = Read-Quelltext 'Set-ItemProperty HKLM:\X Y 1; $x = "a"; & $x; "a" > C:\b.txt; function Read-X { Set-Content a b }'
    Pruefe 'Gegenprobe: Set-ItemProperty, & $x, Umleitung und Set-Content fallen auf' (@(Get-FremdeBefehle $b $liste).Count -eq 4)
    $b = Read-Quelltext '[IO.File]::Delete("x"); $k.DeleteSubKeyTree("y"); New-Object Net.WebClient; Add-Type -TypeDefinition "class A{}"'
    Pruefe 'Gegenprobe: Löschen über .NET, WebClient und eigener Code fallen auf' (@(Get-FremdeTypen $b $liste).Count -eq 5)
    if ($PSVersionTable.PSVersion.Major -ge 7) {
        $b = Read-Quelltext '$a ?? 1; ${a}?.b; a && b; $a ? 1 : 2; 1 | ForEach-Object -Parallel { 1 }'
        Pruefe 'Gegenprobe: Syntax ab PowerShell 7 fällt auf' (@(Get-NeueSyntax $b).Count -eq 5)
    }
}

if ($Eingeschraenkt) { $ExecutionContext.SessionState.LanguageMode = 'ConstrainedLanguage' }
. $skript
function Get-Verzeichniszeit { (Get-Date).ToUniversalTime().ToString('yyyyMMddHHmmss') + '.0Z' }
function Measure-Verbindung([string]$Ip, [int]$Port) { Get-Messung "${Ip}:$Port" }
Pruefe "Geladen mit «.» startet nichts ($($ExecutionContext.SessionState.LanguageMode))" ($script:Version -match '^\d+\.\d+$')

# --- Bereinigen ---
Pruefe 'Pfad: Benutzer ersetzt' ((Get-Bereinigt 'C:\Users\erika.muster\AppData\x.dll') -eq 'C:\Users\[Benutzer]\AppData\x.dll')
Pruefe 'Pfad: Benutzer auch mit Schrägstrichen und im Netz ersetzt' ((Get-Bereinigt 'C:/Users/hans.muster/x') -eq 'C:/Users/[Benutzer]/x' -and (Get-Bereinigt '\\fs01\Users\hans.muster\x') -eq '\\fs01\Users\[Benutzer]\x' -and (Get-Bereinigt 'C:/Users/Public/x') -eq 'C:/Users/Public/x')
Pruefe 'Pfad: Public und Platzhalter bleiben' ((Get-Bereinigt 'C:\Users\Public\x;C:\Users\*\y;C:\Users\%username%\z') -eq 'C:\Users\Public\x;C:\Users\*\y;C:\Users\%username%\z')
Pruefe 'Pfad: eigener Benutzername auch ausserhalb von C:\Users' ((Get-Bereinigt 'D:\Profile\Erika.Muster\x') -eq 'D:\Profile\[Benutzer]\x')
$env:USERNAME = 'Administrator'
Pruefe 'Eingebaute Kontonamen bleiben stehen' ((Get-Bereinigt 'Must be an Administrator') -eq 'Must be an Administrator')
$env:USERNAME = 'erika.muster'
foreach ($n in 'temp', 'java', 'fslogix', 'citrix') {
    $env:USERNAME = $n
    Pruefe "Konto «$n» nennt keine Person und verfälscht keine Werte" ((Get-Bereinigt "C:\$n\$n.exe") -eq "C:\$n\$n.exe" -and (Get-Schluesselname 'HKEY_LOCAL_MACHINE\SOFTWARE\FSLogix\Profiles') -eq 'HKLM\SOFTWARE\FSLogix\Profiles')
}
foreach ($n in 'normal', 'vda') {
    $env:USERNAME = $n
    Pruefe "Konto «$n»: ersetzt nur im Pfad und nach der Domäne" ((Get-Bereinigt 'Normal') -eq 'Normal' -and (Get-Bereinigt 'Citrix VDA 2402') -eq 'Citrix VDA 2402' -and (Get-Bereinigt "C:\x\$n.dll") -eq "C:\x\$n.dll" -and
        (Get-Bereinigt "C:\Daten\$n\x") -eq 'C:\Daten\[Benutzer]\x' -and (Get-Bereinigt "FIRMA\$n") -eq 'FIRMA\[Benutzer]')
}
$env:USERNAME = 'profiles'
Pruefe 'Namen von Registry-Schlüsseln bleiben, wie sie sind' ((Get-Schluesselname 'HKEY_LOCAL_MACHINE\SOFTWARE\FSLogix\Profiles\ObjectSpecific\S-1-5-21-9-9-9-1999') -match '^HKLM\\SOFTWARE\\FSLogix\\Profiles\\ObjectSpecific\\Konto-\d+$')
$env:USERNAME = 'erika.muster'; $script:Konten = @{}
Pruefe 'SID: gleiche Person, gleiche Nummer' ((Get-Bereinigt 'S-1-5-21-1-2-3-1105 S-1-5-21-1-2-3-1105 S-1-5-21-1-2-3-1106') -eq 'Konto-1 Konto-1 Konto-2')
Pruefe 'SID: Entra ID wird zur Nummer' ((Get-Bereinigt 'S-1-12-1-11-22-33-44') -eq 'Konto-3')
Pruefe 'SID: eingebaute Gruppe bleibt erkennbar' ((Get-Bereinigt 'S-1-5-21-1-2-3-512') -eq 'S-1-5-21-Domaene-512')
Pruefe 'Mailadresse' ((Get-Bereinigt 'an erika@muster.example gesendet') -eq 'an [Adresse] gesendet')
$t = Get-Bereinigt 'type=azure,connectionString="DefaultEndpointsProtocol=https;AccountKey=GEHEIM/abc==;x"'
Pruefe 'Speicherschlüssel in der Verbindungszeichenfolge' ($t -notmatch 'GEHEIM|abc' -and $t -match '^type=azure')
Pruefe 'Speicherschlüssel allein' ((Get-Bereinigt 'AccountKey=GEHEIM==;SharedAccessSignature=sv=1&sig=GEHEIM2') -notmatch 'GEHEIM')
Pruefe 'Dateiname ohne Pfad' ((Get-Dateiname 'C:\Users\erika.muster\beispiel.dll') -eq 'beispiel.dll' -and (Get-Dateiname $null) -eq '')

$env:USERNAME = 'erika.muster'

$e = Get-Eigenschaften (New-Objekt @{ Liste = @('a'); Leer = $null; Zahl = [uint32]7; Schalter = $true; Zeit = [datetime]'2026-12-26T09:05:07'; Bytes = [byte[]](1, 2); PSPath = 'x'; CimClass = 'y'; ComputerID = 'GEHEIM' }) @('ComputerID')
$j = ConvertTo-Json $e -Compress
Pruefe 'Werte: Liste mit einem Eintrag bleibt Liste, Zahlen bleiben Zahlen' ($j -match '"Liste":\["a"\]' -and $j -match '"Zahl":7' -and $j -match '"Schalter":true' -and $j -match '"Leer":null')
Pruefe 'Werte: Zeit, Bytes, ohne Verwaltungsfelder' ($j -match '"Zeit":"2026-12-26T09:05:07"' -and $j -match 'Bin.+2 Bytes' -and $j -notmatch 'PSPath|CimClass|GEHEIM')

# --- Gründe ohne Inhalte ---
function Grund([string]$Id, [string]$Kategorie, [string]$Text, [int]$Code) { Get-Grund (New-Fehler $Id $Kategorie (New-Ausnahme $Text $Code)) }
Pruefe 'Grund: Zugriff verweigert' ((Grund 'x' 'NotSpecified' 'Zugriff auf SRV-GEHEIM01 verweigert' -2147024891) -eq 'Zugriff verweigert, Recht fehlt')
Pruefe 'Grund: Defender-Dienst' ((Grund 'HRESULT 0x800106ba,Get-MpPreference' 'NotSpecified' 'x' 0) -match '^Defender-Dienst läuft nicht')
Pruefe 'Grund: Modul fehlt' ((Grund 'Modules_ModuleNotFound,x' 'ResourceUnavailable' 'x' 0) -eq 'Modul fehlt')
$g = Grund 'x SRV-GEHEIM01' 'NotSpecified' 'Fehler auf SRV-GEHEIM01' -2147023838
Pruefe "Grund: unbekannter Fehler nur mit Art und Code ($g)" ($g -match '0x80070422' -and $g -notmatch 'GEHEIM')

# --- Defender ---
function Hat($Liste, [string]$Name) { @($Liste.Keys) -contains $Name }
function Json($Wert) { ConvertTo-Json $Wert -Depth 8 -Compress }
Set-Lage; $d = Read-Defender
Pruefe 'Defender: Stufen der ASR-Regeln als Zahlen' ((Json $d.Daten) -match '"AttackSurfaceReductionRules_Actions":\[1,2,0\]')
Pruefe 'Defender: gelesen, ohne ComputerID und Benutzernamen' ($d.Status -eq 'gelesen' -and $d.Anzahl -eq 7 -and (Json $d.Daten) -notmatch 'GEHEIM|erika|CimClass')
Pruefe 'Defender: Ausschluss bleibt Liste' ((Json $d.Daten) -match '"ExclusionPath":\["C:\\\\Users\\\\\[Benutzer\]')
$h = $d.Daten.Herkunft
Pruefe 'Herkunft: Namen aus Richtlinie und Intune, ohne Werte' ((Json $h.Richtlinie) -eq '["PUAProtection","Exclusions\\Paths","Real-Time Protection\\DisableBehaviorMonitoring","Windows Defender Exploit Guard\\Controlled Folder Access\\ProtectedFolders"]' -and @($h.Mdm) -contains 'AllowCloudProtection' -and @($h.Mdm) -contains 'AttackSurfaceReductionRules\56A863A9-875E-4185-98A7-B882C64B5CE5' -and (Json $h) -notmatch 'GEHEIM|erika')
Pruefe 'Herkunft: Ausschlüsse heissen wie unter Einstellungen' ((Json $h.AusschluesseRichtlinie) -match '^\["C:\\\\Beispiel","C:\\\\Users\\\\\[Benutzer\]' -and @($h.AusschluesseRichtlinie) -contains $d.Daten.Einstellungen.ExclusionPath[0] -and (Json $h.AusschluesseMdm) -eq '["lib","obj"]')
Set-Lage @{ OhneRichtlinie = $true }; $h = (Read-Defender).Daten.Herkunft
Pruefe 'Herkunft: ohne Richtlinie leere Listen' ((Json $h) -eq '{"Richtlinie":[],"Mdm":[],"AusschluesseRichtlinie":[],"AusschluesseMdm":[]}')
Set-Lage @{ RichtlinieGesperrt = $true }; $d = Read-Defender
Pruefe 'Herkunft nicht lesbar: fehlt, der Bereich bleibt gelesen' (-not (Hat $d.Daten 'Herkunft') -and @($d.NichtLesbar) -contains 'Herkunft' -and $d.Status -eq 'gelesen')
Set-Lage @{ Admin = $false }; $d = Read-Defender
Pruefe 'Defender ohne Administrator: teilweise, Ausschlüsse nicht lesbar' ($d.Status -eq 'teilweise' -and @($d.NichtLesbar) -contains 'Einstellungen/ExclusionPath' -and $d.Grund -match '^Ausschlüsse fehlen')
Pruefe 'Defender ohne Administrator: Platzhalter steht nicht in den Daten' ((Json $d.Daten) -notmatch 'N/A|ExclusionPath' -and (Json $d.Daten) -match 'DisableRealtimeMonitoring')
Set-Lage @{ OrdnerVerborgen = $true }; $d = Read-Defender
Pruefe 'Defender: ein anderes verborgenes Feld ist keine Lücke bei den Ausschlüssen' ($d.Status -eq 'gelesen' -and -not $d.Grund -and (@($d.NichtLesbar) -join ',') -eq 'Einstellungen/ControlledFolderAccessDefaultProtectedFolders' -and (Json $d.Daten) -match 'ExclusionPath' -and (Json $d.Daten) -notmatch 'N/A')
Set-Lage @{ ZustandAus = $true }; $d = Read-Defender
Pruefe 'Defender: nur der Zustand fehlt' ($d.Status -eq 'teilweise' -and @($d.NichtLesbar) -contains 'Zustand' -and $d.Daten.Einstellungen)
Set-Lage @{ ZustandAus = $true; Admin = $false }; $d = Read-Defender; $s = $d.Grund -split '\. '
Pruefe 'Defender: Gründe stehen in der Reihenfolge der fehlenden Teile' ((@($d.NichtLesbar) -join ',') -eq 'Einstellungen/ExclusionPath,Zustand' -and $s.Count -eq 2 -and $s[0] -like 'Ausschlüsse fehlen*')
Set-Lage @{ DefenderAus = $true }; $d = Read-Defender
Pruefe 'Defender aus: nicht gelesen' ($d.Status -eq 'nicht gelesen' -and $d.Grund -match 'Defender-Dienst' -and -not $d.Daten)

# --- FSLogix ---
Set-Lage; $f = Read-FSLogix; $j = Json $f.Daten
Pruefe 'FSLogix: voller Schlüssel als Name, Liste bleibt Liste' ($f.Status -eq 'gelesen' -and $f.Daten['HKLM\SOFTWARE\FSLogix\Profiles'].Enabled -eq 1 -and $j -match '"VHDLocations":\[')
Pruefe 'FSLogix: ohne Sitzungen, SIDs und Speicherschlüssel' ($j -notmatch 'Sessions|S-1-5-21-1|GEHEIM|erika' -and $j -match 'ObjectSpecific\\\\Konto-')
Set-Lage @{ FslogixFehlt = $true }; $f = Read-FSLogix
Pruefe 'FSLogix fehlt: nicht gelesen' ($f.Status -eq 'nicht gelesen' -and $f.Grund -eq 'FSLogix nicht installiert')
Set-Lage @{ FslogixGesperrt = $true }; $f = Read-FSLogix
Pruefe 'FSLogix: gesperrter Schlüssel steht in NichtLesbar' ($f.Status -eq 'teilweise' -and @($f.NichtLesbar) -contains 'HKLM\SOFTWARE\FSLogix\Profiles\ObjectSpecific' -and $f.Grund -match '^1 ')

# --- Versionen ---
Set-Lage; $v = Read-Version; $j = Json $v.Daten
Pruefe 'Version: Windows mit vollem Build' ($v.Status -eq 'gelesen' -and $v.Daten.Windows.Build -eq '10.0.20348.2849' -and $v.Daten.Windows.InstallationType -eq 'Server')
Pruefe 'Version: Gerät in der Domäne, nicht in Entra ID' ($v.Daten.Geraet.InDomaene -eq $true -and $v.Daten.Geraet.InEntra -eq $false)
Pruefe 'Version: Office und Programme, ein Programm bleibt Liste' ($v.Daten.Office.VersionToReport -eq '16.0.17928.20000' -and $j -match '"Programme":\[\{' -and $v.Anzahl -eq 1)
Pruefe 'Version: ohne Personen' ($j -notmatch 'erika|Registered|Email')
Pruefe 'Version: Office-Produkte einzeln' ($j -match '"ProductReleaseIds":\["O365ProPlusRetail","VisioProRetail"\]')
Pruefe 'Version: Updates sortiert, nur KB-Nummern' ($j -match '"Updates":\["KB5049983","KB5055526"\]')
Set-Lage @{ ZweiProgramme = $true }; $v = Read-Version
Pruefe 'Version: Installationsdatum, sonst leer' ((@($v.Daten.Programme | ForEach-Object { $_.InstalliertAm }) -join ',') -eq '2026-12-14,')
Set-Lage @{ UpdatesGesperrt = $true }; $v = Read-Version
Pruefe 'Updates nicht lesbar: Bereich version bleibt teilweise gelesen' ($v.Status -eq 'teilweise' -and @($v.NichtLesbar) -contains 'Updates' -and -not (Hat $v.Daten 'Updates') -and $v.Daten.Windows.Build)
Set-Lage @{ EntraUnlesbar = $true; OfficeFehlt = $true }; $v = Read-Version
Pruefe 'Version: Entra ID nicht lesbar heisst null, nicht «nein»' ($null -eq $v.Daten.Geraet.InEntra -and $v.Status -eq 'teilweise' -and @($v.NichtLesbar) -contains 'Geraet/InEntra')
Pruefe 'Version: ohne Office ein leeres Objekt' ((Json $v.Daten) -match '"Office":\{\}')
Set-Lage

# --- Zertifikate, Teams, Edge, Ballast ---
$z = Read-Zertifikate; $j = Json $z.Daten
Pruefe 'Zertifikate: Name, Herausgeber, Ende, Zwecke' ($z.Status -eq 'gelesen' -and $z.Anzahl -eq 4 -and $z.Daten.Zertifikate[0].Name -eq 'ctx-w001.muster.example' -and $z.Daten.Zertifikate[0].Herausgeber -eq 'Muster Aussteller' -and $z.Daten.Zertifikate[0].GueltigBis -match '^\d{4}-\d\d-\d\dT' -and @($z.Daten.Zertifikate[0].Zwecke).Count -eq 2)
Pruefe 'Zertifikate: nur öffentlicher Teil' ($j -notmatch 'GEHEIM|Thumbprint|PrivateKey' -and (Get-Content -LiteralPath $skript -Raw -Encoding UTF8) -notmatch 'PrivateKey|Thumbprint')
Pruefe 'Zertifikate: Name einer Person wird bereinigt' ($z.Daten.Zertifikate[1].Name -eq '[Adresse]' -and $z.Daten.Zertifikate[2].Name -eq '[Person]' -and $j -notmatch 'erika|Hans')
Pruefe 'Zertifikate: selbst signiert, Text statt Computername wird ersetzt, ohne Zweck eine leere Liste' ($z.Daten.Zertifikate[3].SelbstSigniert -eq $true -and $z.Daten.Zertifikate[3].Name -eq '[Name]' -and $z.Daten.Zertifikate[3].Herausgeber -eq '[Name]' -and $z.Daten.Zertifikate[0].SelbstSigniert -eq $false -and $j -match '"Zwecke":\[\]')
$server = @('1.3.6.1.5.5.7.3.1'); $client = @('1.3.6.1.5.5.7.3.2')
$namen = @(@('CN=*.muster.example', $server, '*.muster.example'), @('CN=CTX-W001', @(), 'CTX-W001'), @('CN=intranet', $server, 'intranet'), @('CN=pc7.sub.muster.example', $client, '[Name]'), @('CN=vorname.nachname.firma', $client, '[Name]'), @('CN=ctx-w001.sub.muster.example', $client, 'ctx-w001.sub.muster.example'),
    @('CN=Hans Beispiel', $server, '[Name]'), @('CN=hans.beispiel', $client, '[Name]'), @('OU=Hans Beispiel, O=Muster', $server, '[Name]'))
$falsch = @($namen | Where-Object { (Get-Zertifikatname $_[0] $_[1]) -ne $_[2] })
Pruefe 'Zertifikate: nur Namen von Computern bleiben' ($falsch.Count -eq 0)
Pruefe 'Zertifikate: Herausgeber behält seinen Namen, ohne CN keiner' ((Get-Herausgeber 'CN=Muster Aussteller 1, O=Muster') -eq 'Muster Aussteller 1' -and (Get-Herausgeber 'OU=Hans Beispiel') -eq '[Name]')
Set-Lage @{ ZertifikateGesperrt = $true }; $z = Read-Zertifikate
Pruefe 'Zertifikate: gesperrt heisst nicht gelesen' ($z.Status -eq 'nicht gelesen' -and $z.Grund -match 'Zugriff verweigert')

Set-Lage; $t = Read-TeamsEdge; $j = Json $t.Daten
Pruefe 'Teams und Edge: Version als Liste, nur die zwei Richtlinien' ($t.Status -eq 'gelesen' -and $j -eq '{"Teams":["24295.605.3225.8804"],"EdgeRichtlinien":{"StartupBoostEnabled":0}}')
Set-Lage @{ TeamsFehlt = $true }
Pruefe 'Teams nicht installiert: leere Liste, gelesen' ((Json (Read-TeamsEdge).Daten) -match '"Teams":\[\]')
Set-Lage @{ Admin = $false }; $t = Read-TeamsEdge
Pruefe 'Teams: ohne Administrator ein Grund, kein leerer Wert' ($t.Status -eq 'teilweise' -and @($t.NichtLesbar) -contains 'Teams' -and -not (Hat $t.Daten 'Teams') -and $t.Grund -match '^Teams: ')

Set-Lage; $b = Read-Ballast; $j = Json $b.Daten
Pruefe 'Dienste pro Benutzer ohne Kennung' (@($b.Daten.Dienste | Where-Object { $_.Name -like 'CDPUserSvc*' }).Count -eq 1 -and @($b.Daten.Dienste | Where-Object { $_.Name -eq 'CDPUserSvc' })[0].Laeuft -eq $true -and $j -match '\{"Name":"VSS","Start":"Manual","Laeuft":false\}')
Pruefe 'Aufgaben: nur unter \Microsoft\, nur aktive' ((@($b.Daten.Aufgaben) -join ',') -eq 'IndexerAutomaticMaintenance,ScheduledDefrag')
Pruefe 'Autostart: nur Name und Dateiname' ((@($b.Daten.Autostarts | ForEach-Object { "$($_.Name)=$($_.Datei)" }) -join ',') -eq 'Erstes=erstes.exe,Zweites=zweites.exe')
$befehle = @(@('"C:\Program Files\Muster App\start.exe" -u hans', 'start.exe'), @('C:\GEHEIM Ordner\zweites.exe -p GEHEIM', 'zweites.exe'), @('%windir%\system32\tray.exe', 'tray.exe'), @('rundll32.exe muster.dll,Start', 'rundll32.exe'), @('\\srv\daten\start.cmd', 'start.cmd'),
    @('cmd /c net use Z: \\srv\daten /user:FIRMA\hans.beispiel Sommer2026! & start.cmd', ''), @('powershell -File logon_hans.beispiel.ps1', ''), @('wscript //B //Nologo anmeldung.vbs hans.beispiel', ''),
    @('"powershell.exe -File logon_hans.beispiel.ps1"', ''), @('C:\Muster\Meine App.exe -d \\srv\hans.beispiel.exe', ''), @('"C:\Muster\hans.beispiel"', ''), @('"C:\Muster\a.exe /user:FIRMA\hans.exe"', ''))
$falsch = @($befehle | Where-Object { (Get-Befehlsdatei $_[0]) -ne $(if ($_[1]) { $_[1] } else { 'nicht erkannt' }) } | ForEach-Object { "$($_[0]) => $(Get-Befehlsdatei $_[0])" })
Pruefe "Autostart: Dateiname nur bei eindeutigem Pfad $($falsch -join '; ')" ($falsch.Count -eq 0)
Pruefe 'Ballast ohne Konten, Pfade und Parameter' ($b.Status -eq 'gelesen' -and $j -notmatch 'GEHEIM|erika|Lohnliste')
Set-Lage @{ DiensteGesperrt = $true }; $b = Read-Ballast
Pruefe 'Dienste nicht lesbar: Rest bleibt gelesen' ($b.Status -eq 'teilweise' -and @($b.NichtLesbar) -contains 'Dienste' -and -not (Hat $b.Daten 'Dienste') -and (Hat $b.Daten 'Aufgaben'))
Set-Lage

# --- Ereignisse ---
Set-Kultur 'de-DE'
$e = Read-Ereignis 14 ''; $x = $e.Daten; $j = Json $x
function Get-Stundensumme($Gruppe) { $summe = 0; if ($Gruppe.JeStunde) { foreach ($n in @($Gruppe.JeStunde.Values)) { $summe += $n } }; $summe }
function Gruppe([int]$Id, [string]$Programm) { @($x.Gruppen | Where-Object { $_.Id -eq $Id -and ($_.Programm -eq $Programm -or -not $Programm) }) }
$g = @(Gruppe 1000)
Pruefe 'Absturz mit Programm, Modul und Code' ($e.Status -eq 'gelesen' -and $g.Count -eq 1 -and $g[0].Anzahl -eq 3 -and $g[0].Programm -eq 'OUTLOOK.EXE' -and $g[0].Modul -eq 'beispiel-addin.dll' -and $g[0].Code -eq '0xC0000005' -and $g[0].Stufe -eq 'Fehler' -and $g[0].Quelle -eq 'Application Error')
$g = @(Gruppe 1026)
Pruefe 'Text der .NET-Ausnahme: nur Programm und Ausnahmetyp' ($g[0].Programm -eq 'beispiel.exe' -and $g[0].Code -eq 'System.IO.FileNotFoundException')
Pruefe 'Outlook 45: jedes Add-in mit Ladezeit' (@(Gruppe 45).Count -eq 2 -and @(Gruppe 45 'Beispiel.Addin')[0].MaxMillisekunden -eq 1200)
Pruefe 'Outlook 63: nur Stufe Fehler' (@(Gruppe 63).Count -eq 1 -and @(Gruppe 63)[0].Anzahl -eq 1)
Pruefe 'Profile 1511: zwei Benutzer, nur gezählt' (@(Gruppe 1511)[0].Anzahl -eq 2 -and @(Gruppe 1511)[0].AnzahlBenutzer -eq 2)
Pruefe 'NETLOGON 5719: Code aus Binärdaten' (@(Gruppe 5719)[0].Code -eq '0xC00000E5')
Pruefe 'Dienst pro Benutzer ohne Sitzungsanhang, 7009 an zweiter Stelle' (@(Gruppe 7031)[0].Programm -eq 'Beispieldienst' -and @(Gruppe 7009)[0].Programm -eq 'Zweitdienst')
Pruefe 'Bluescreen mit Fehlercode' (@($x.Gruppen | Where-Object { $_.Quelle -like '*SystemErrorReporting' })[0].Code -eq '0x0000009f')
$g = @(Gruppe 26 | ForEach-Object { $_.Textklasse })
Pruefe 'FSLogix 26: bekannter Text oder «nicht eingeordnet»' ($g.Count -eq 2 -and $g -contains 'Gruppen-SIDs des Computers' -and $g -contains 'nicht eingeordnet')
$w = @($x.Weitere | Where-Object { $_.Id -eq 1002 })
Pruefe 'Weitere: Quelle, ID, Stufe und Anzahl' ($w.Count -eq 1 -and $w[0].Quelle -eq 'Application Hang' -and $w[0].Anzahl -eq 2 -and $w[0].Stufe -eq 'Fehler' -and @($w[0].Keys).Count -eq 9 -and @($w[0].Zeitpunkte).Count -eq 2 -and (Get-Stundensumme $w[0]) -eq 2 -and $w[0].Erste -and $w[0].Letzte)
$g = @(Gruppe 1000)[0]
Pruefe 'Absturz: Versionen von Programm und Modul' ($g.ProgrammVersion -eq '16.0.1' -and $g.ModulVersion -eq '1.0')
$g = @(Gruppe 45 'Beispiel.Addin')[0]; $g2 = @(Gruppe 45 'Zwei.Addin')[0]
Pruefe 'Outlook 45: Name und Dateiname, nie der Pfad' ($g.Name -eq 'Beispiel Archiv' -and $g.Datei -eq 'beispiel-addin.dll' -and $g2.Name -eq 'B' -and $g2.Datei -eq 'fehlt.dll' -and $j -notmatch 'AppData|Programme\\')
$g = @(Gruppe 59)
Pruefe 'Outlook 59: Grund eingeteilt, ohne Text' ($g.Count -eq 3 -and (@($g | ForEach-Object { $_.Grund } | Sort-Object) -join ',') -eq 'Absturz,langsam,nicht eingeordnet' -and $g[0].Name -eq 'Beispiel Archiv' -and $j -notmatch 'close slowly')
$a = @($x.Addins | Where-Object { $_.Datei -eq 'beispiel-addin.dll' }); $a2 = @($x.Addins | Where-Object { $_.Datei -eq 'fehlt.dll' })
Pruefe 'Add-ins: Version und Hersteller der Datei, nicht lesbar bleibt leer' (@($x.Addins).Count -eq 2 -and $a[0].Version -eq '3.1.0' -and $a[0].Hersteller -eq 'Muster Software' -and $a2.Count -eq 1 -and $a2[0].Version -eq '' -and $e.Status -eq 'gelesen')
function Angaben([int]$Id) { @(Gruppe $Id | ForEach-Object { "$($_.Code)|$($_.Grund)|$($_.Name)|$($_.Einstufung)" } | Sort-Object) -join ' ; ' }
function Gleich([string]$Name, [string]$Ist, [string]$Soll) { Pruefe "$Name$(if ($Ist -ne $Soll) { " (ist: $Ist)" })" ($Ist -eq $Soll) }
Gleich 'Neustart: Stoppcode, Einschaltknopf oder keine Angabe' (Angaben 41) '|Einschaltknopf|| ; |keine Angabe|| ; 0x0000009F|Bluescreen||'
Gleich 'Dienst startet nicht: Fehlercode' (Angaben 7000) '1069|||'
Gleich 'Dienst wartet auf einen anderen: dessen Name' (Angaben 7001) '1068||Anderer Dienst|'
Gleich 'Gruppenrichtlinie: Fehlercode, Computer oder Benutzer' (Angaben 1058) '5|Computer|| ; 53|Benutzer||'
Gleich 'Speicher: Dateinamen der grössten Verbraucher' (Angaben 2004) '||beispiel.exe, zweites.exe|'
Gleich 'Profil: Dateinamen der Programme' (Angaben 1530) '||beispiel.exe, zweites.exe|'
Gleich 'Datenträger: Nummer' (Angaben 153) '||Datenträger 2|'
Gleich 'Dateisystem: nur der Laufwerksbuchstabe' (Angaben 55) '||| ; ||C:|'
Gleich 'Defender: Fund und Stufe' (Angaben 1116) '||Trojan:Win32/Beispiel.A|schwerwiegend'
Gleich 'Defender: Aktion gelungen oder nur zugelassen' (Angaben 1117) '|Quarantäne|Trojan:Win32/Beispiel.A|schwerwiegend ; |Zulassen|PUA:Win32/Beispiel|niedrig'
Gleich 'Defender: Aktion gescheitert, mit Code' (Angaben 1119) '0x80508022|Entfernen|Trojan:Win32/Beispiel.A|schwerwiegend'
Gleich 'Defender: ein Pfad ist kein Fund' (Angaben 1118) '|andere||schwerwiegend'
Gleich 'Defender: Update' ((Angaben 2001) + ' ; ' + (Angaben 2003)) '0x80501004|Signaturen|| ; 0x80508007|Engine||'
Gleich 'Defender: ausgefallene Funktion' (Angaben 3002) '0x80508020||On Access|'
Gleich 'Defender: blockierte Einstellung, Ausschluss und Ordner ohne Pfad' (Angaben 5013) '||| ; ||Ausschluss| ; ||DisableRealtimeMonitoring|'
function Einstellung([string]$Quelle) { @($x.Gruppen | Where-Object { $_.Quelle -eq $Quelle } | ForEach-Object { "$($_.Id)|$($_.Stufe)|$($_.Programm)|$($_.Code)|$($_.Grund)|$($_.Name)|$($_.AnzahlBenutzer)" }) -join ' ; ' }
Gleich 'Einstellung aus Richtlinie: Bereich, Code, Art und Richtlinie, nie die Einstellung' (Einstellung 'Group Policy Drive Maps') '4098|Warnung|Drive Maps|0x80070005|Benutzer|Muster Laufwerke|1'
Gleich 'Einstellung aus Richtlinie: unbekannter Code bleibt leer' (Einstellung 'Group Policy Files') '4098|Warnung|Files||Computer|Muster Dateien|0'
Gleich 'Einstellung aus Richtlinie: ohne Kennung kein Name' (Einstellung 'Group Policy Printers') '4098|Warnung|Printers|0x800706BA|Benutzer||0'
Gleich 'Einstellung aus Richtlinie: 8192 und 8194 zählen nur mit dem Bereich' (((Einstellung 'Group Policy Shortcuts') -split ' ; ' | Sort-Object) -join ' ; ') '8192|Warnung|Shortcuts||||0 ; 8194|Warnung|Shortcuts||||1'
Pruefe 'Ereignis 8194 einer anderen Quelle ist keine Richtlinie' (@($x.Weitere | Where-Object { $_.Id -eq 8194 -and $_.Quelle -eq 'VSS' }).Count -eq 1 -and @($x.Gruppen | Where-Object { $_.Quelle -eq 'VSS' }).Count -eq 0)
Pruefe 'Einstellungen aus Richtlinien: 21 Quellen gelesen, eine fremde Quelle zählt unter «Weitere»' (@($x.Quellen | Where-Object { $_.Quelle -like 'Group Policy *' -and $_.Gelesen -and $_.Ids -contains 4098 }).Count -eq 21 -and
    @($x.Weitere | Where-Object { $_.Id -eq 4098 }).Count -eq 1 -and @($x.Weitere | Where-Object { $_.Id -eq 4098 })[0].Quelle -eq 'Fremde Quelle')
$l = $x.Richtlinienlaeufe
Pruefe 'Aktualisierung der Richtlinien: Zeitpunkte, neuste zuerst' ($l.Gelesen -and $l.Grund -eq '' -and @($l.Zeitpunkte).Count -eq 3 -and @($l.Zeitpunkte)[0] -gt @($l.Zeitpunkte)[2] -and $l.AeltesterEintrag -lt @($l.Zeitpunkte)[2])
Pruefe 'Starts des Systems mit Zeitpunkt' (@(@(Gruppe 6005)[0].Zeitpunkte).Count -eq 1)
Pruefe 'Weitere: ohne Ereignisse der festen Liste' (-not @($x.Weitere | Where-Object { $_.Id -in 1000, 63, 5719 }))
Pruefe 'Ereignisse ohne Texte, Personen, Server und Dokumente' ($j -notmatch 'GEHEIM|erika|Lohnliste|S-1-5-21|Users\\')
Pruefe 'Zeitraum: gewählt und voll gelesen' ($x.TageGewaehlt -eq 14 -and $x.Protokolle[0].TageGelesen -eq 14 -and $x.LetzterStart)
$c = @($x.Quellen | Where-Object { $_.Quelle -eq 'Citrix Desktop Service' })
Pruefe 'Unbekannter Anbieter: nicht gelesen statt null Ereignisse' ($c[0].Gelesen -eq $false -and $c[0].Grund -eq 'Quelle auf diesem System nicht vorhanden')
Pruefe 'Quellen mit null Ereignissen gelten als gelesen' (@($x.Quellen | Where-Object { $_.Quelle -eq 'disk' })[0].Gelesen -eq $true)

Set-Lage @{ Deutsch = $true }; $e = Read-Ereignis 14 ''; $x = $e.Daten; $j = Json $x
function Addin([int]$Id, [string]$Programm) { @(Gruppe $Id $Programm | ForEach-Object { "$($_.Name)|$($_.Datei)|$($_.MaxMillisekunden)|$($_.Grund)" }) -join ' ; ' }
Gleich 'Outlook 45 auf Deutsch: Datei und Ladezeit am Wert erkannt' (Addin 45 'Eins.Addin') 'Muster eins|eins.dll|1300|'
Gleich 'Outlook 45: Datei aus einer Adresse, nichts vom nächsten Add-in' (Addin 45 'Vier.Addin') 'Muster zwei|zwei.vsto|0|'
Gleich 'Outlook 45: ohne Datei bleibt sie leer' (Addin 45 'Drei.Addin') 'Muster drei||7|'
Gleich 'Outlook 59 auf Deutsch' (Addin 59 'Eins.Addin') 'Muster eins|eins.dll|812|Absturz'
Pruefe 'Add-ins auf Deutsch: kein Pfad im ZIP' ($j -notmatch 'GEHEIM|AppData|Speicherort')

Set-Lage @{ TextFehlt = $true }; $e = Read-Ereignis 14 ''; $x = $e.Daten
Pruefe 'Ereignis ohne darstellbaren Text zählt trotzdem' ($e.Status -eq 'gelesen' -and @(Gruppe 1000)[0].Anzahl -eq 3 -and @(Gruppe 6005).Count -eq 1)
Set-Lage @{ EreignisKaputt = $true }; $e = Read-Ereignis 14 ''; $x = $e.Daten; $quelle = @($x.Quellen | Where-Object { $_.Quelle -eq 'Application Error' })[0]
Pruefe 'Unverständliches Ereignis bricht das Lesen nicht ab' ($e.Status -eq 'teilweise' -and @(Gruppe 1000)[0].Anzahl -eq 2 -and $quelle.Gelesen -and $quelle.Grund -eq '1 von 3 Ereignissen nicht verständlich')
Set-Lage @{ LesenBricht = $true }; $e = Read-Ereignis 14 ''; $quelle = @($e.Daten.Quellen | Where-Object { $_.Quelle -eq 'Application Error' })[0]
Pruefe 'Bricht das Lesen einer Quelle ab, gilt sie nicht als gelesen' ($e.Status -eq 'teilweise' -and -not $quelle.Gelesen -and $quelle.Grund -match 'Zugriff verweigert')
Pruefe 'Stufe eines Fundes: Name vor Nummer, andere Sprachen über die Nummer' ((Get-Fundstufe 'Severe' '4') -eq 'schwerwiegend' -and (Get-Fundstufe 'Grave' '5') -eq 'schwerwiegend' -and (Get-Fundstufe 'Alta' '4') -eq 'hoch' -and (Get-Fundstufe 'x' '0') -eq '')
# In Zeitzonen ohne Umstellung, wie auf den Servern von GitHub, gibt es keine doppelte Stunde
$soll = ''; if (([datetime]'2026-10-25T00:30:00Z').ToLocalTime().Hour -eq ([datetime]'2026-10-25T01:30:00Z').ToLocalTime().Hour) { $soll = '2026-10-25T02:00:00' }
Pruefe 'Winterzeit: die doppelte Stunde' ((@(Get-DoppelteStunden ([datetime]'2026-10-20') ([datetime]'2026-10-30')) -join ',') -eq $soll -and @(Get-DoppelteStunden ([datetime]'2026-03-20') ([datetime]'2026-04-10')).Count -eq 0)

Set-Lage @{ OhneFeldnamen = $true }; $e = Read-Ereignis 14 ''; $x = $e.Daten
Pruefe 'Ohne Feldnamen: Angaben leer, keine Lücke' ($e.Status -eq 'gelesen' -and (Angaben 41) -eq '|||' -and @(Gruppe 41)[0].Anzahl -eq 3 -and @(Gruppe 1116).Count -eq 1)

Set-Lage @{ Abstuerze = 25 }; $x = (Read-Ereignis 14 '').Daten; $g = @(Gruppe 1000)[0]
Pruefe 'Zeitpunkte: höchstens 20, neuste zuerst' ($g.Anzahl -eq 25 -and @($g.Zeitpunkte).Count -eq 20 -and $g.Zeitpunkte[0] -eq $g.Letzte -and $g.Zeitpunkte[0] -gt $g.Zeitpunkte[19] -and $g.Zeitpunkte[19] -gt $g.Erste)

Set-Lage @{ VieleLaeufe = $true; VieleWeitere = $true }; $e = Read-Ereignis 14 ''; $x = $e.Daten; $l = $x.Richtlinienlaeufe; $w = @($x.Weitere | Where-Object { $_.Id -eq 36871 })[0]
Pruefe 'Aktualisierung der Richtlinien: höchstens 250, verglichen wird nur so weit zurück' ($l.Gelesen -and @($l.Zeitpunkte).Count -eq 250 -and $l.AeltesterEintrag -eq @($l.Zeitpunkte)[249] -and $e.Status -eq 'gelesen')
Pruefe 'Anzahl pro Stunde: auch was über die 20 Zeitpunkte hinausgeht' ((Get-Stundensumme $g) -eq 25 -and (Get-Stundensumme $w) -eq 30 -and $g.JeStunde[$g.Letzte.Substring(0, 13)] -ge 1)
Pruefe 'Anzahl pro Stunde: Ortszeit, älteste zuerst' (-not @(@($g.JeStunde.Keys) | Where-Object { $_ -notmatch '^\d{4}-\d\d-\d\dT\d\d$' }) -and "$(@($g.JeStunde.Keys))" -eq "$(@(@($g.JeStunde.Keys) | Sort-Object))")
Pruefe 'Weitere: die letzten 20 Zeitpunkte' ($w.Anzahl -eq 30 -and @($w.Zeitpunkte).Count -eq 20 -and @($w.Zeitpunkte)[0] -eq $w.Letzte)
Set-Lage @{ LogFehlt = @('Microsoft-Windows-GroupPolicy/Operational'); OhneEinstellungen = $true }; $e = Read-Ereignis 14 ''; $x = $e.Daten; $l = $x.Richtlinienlaeufe
Pruefe 'Protokoll der Richtlinien fehlt: übrige Ereignisse bleiben gelesen' (-not $l.Gelesen -and $l.Grund -and @($l.Zeitpunkte).Count -eq 0 -and $e.Status -eq 'gelesen')
Pruefe 'Einstellungen aus Richtlinien: ohne Quelle nicht gelesen statt null Ereignisse' (@($x.Quellen | Where-Object { $_.Quelle -like 'Group Policy *' -and -not $_.Gelesen -and $_.Grund -eq 'Quelle auf diesem System nicht vorhanden' }).Count -eq 21)
Set-Lage @{ AeltesterTage = 9 }; $x = (Read-Ereignis 14 '').Daten
Pruefe 'Kurzer Zeitraum mit Punkt, auch bei deutscher Ländereinstellung' ($x.Protokolle[0].TageGelesen -ge 8.9 -and $x.Protokolle[0].TageGelesen -le 9.1 -and (Json $x) -match '"TageGelesen":(9|8\.9|9\.1)(\.0)?[,}]')
# Der Start liegt 30 Stunden zurück. Davor steht nur, was aus dem Abbild stammt.
Set-Lage @{ LueckeVorStart = $true }; $x = (Read-Ereignis 14 '').Daten; $a = (Read-Anmeldung 14).Daten
Pruefe 'Worker ohne dauerhafte Festplatte: gelesen nur seit dem letzten Start' ($x.Protokolle[0].TageGelesen -ge 1.2 -and $x.Protokolle[0].TageGelesen -le 1.3 -and $x.Protokolle[0].SeitStart -and $a.TageGelesen -le 1.3)
Set-Lage @{ LueckeVorStart = $true; Abstuerze = 40 }; $x = (Read-Ereignis 14 '').Daten; $g = @(Gruppe 1000)[0]; $p = @{}; foreach ($n in $x.Protokolle) { $p[$n.Name] = $n.VorStart }
Pruefe 'Ereignisse aus dem Abbild zählen nicht mit, stehen aber da' ($g.Anzahl -eq 30 -and $p['Application'] -eq 10 -and $p['System'] -eq 0)
function Luecke($Vorher, $Jetzt) { Set-Lage @{ LueckeVorStart = $true; Abstuerze = 40; NameVorher = $Vorher; NameJetzt = $Jetzt }; $x = (Read-Ereignis 14 '').Daten; "$(@(Gruppe 1000)[0].Anzahl) $($x.Protokolle[0].SeitStart) $($x.Protokolle[0].VorStart) $((Read-Anmeldung 14).Daten.TageGelesen -gt 2)" }
Pruefe 'System war nur ausgeschaltet: gleicher Name, alles zählt' ((Luecke 'CTX-W001' 'CTX-W001') -eq '40 False 0 True')
Pruefe 'Gleicher Name in anderer Schreibweise, mit und ohne Domäne' ((Luecke 'CTX-W001' 'ctx-w001.firma.test') -eq '40 False 0 True')
Pruefe 'Abbild: anderer Name, zählt erst ab dem Start' ((Luecke 'CTX-MASTER' 'CTX-W001') -eq '30 True 10 False')
Pruefe 'Name nicht lesbar: zählt erst ab dem Start' ((Luecke $null 'CTX-W001') -eq '30 True 10 False' -and (Luecke 'CTX-W001' $null) -eq '30 True 10 False')
Set-Lage @{ Abstuerze = 40; NameVorher = 'CTX-MASTER'; NameJetzt = 'CTX-W001' }; $x = (Read-Ereignis 14 '').Daten
Pruefe 'Abbild erst am Vorabend erneuert: ohne Lücke, der andere Name genügt' (@(Gruppe 1000)[0].Anzahl -eq 30 -and $x.Protokolle[0].SeitStart -and $x.Protokolle[0].VorStart -eq 10 -and (Read-Anmeldung 14).Daten.TageGelesen -le 1.3)
Set-Lage @{ Abstuerze = 40; NameVorher = $null; NameJetzt = 'CTX-W001' }; $x = (Read-Ereignis 14 '').Daten
Pruefe 'Ohne Lücke und ohne lesbaren Namen zählt alles' (@(Gruppe 1000)[0].Anzahl -eq 40 -and -not $x.Protokolle[0].SeitStart)
Set-Lage @{ LueckeVorStart = $true; AlteWarnungen = 7 }; $x = (Read-Ereignis 14 '').Daten
Pruefe 'Vor dem Start zählen auch weitere Warnungen und Fehler' (@($x.Protokolle | Where-Object { $_.Name -eq 'System' })[0].VorStart -eq 7 -and @($x.Weitere | Where-Object { $_.Quelle -eq 'Schannel' }).Count -eq 0)
Set-Lage @{ LueckeVorStart = $true }
$x = (Read-Ereignis 1 '').Daten
Pruefe 'Lücke vor einem Start ausserhalb des Zeitraums zählt nicht' ($x.Protokolle[0].TageGelesen -eq 1 -and -not $x.Protokolle[0].SeitStart)
Set-Lage @{ LueckeVorStart = $true; AeltesterTage = 1 }; $x = (Read-Ereignis 14 '').Daten
Pruefe 'Überschriebenes Protokoll ist keine Lücke' ($x.Protokolle[0].TageGelesen -eq 1 -and -not $x.Protokolle[0].SeitStart)
Set-Lage @{ Gesperrt = @('System') }; $e = Read-Ereignis 14 ''; $x = $e.Daten
Pruefe 'Fehlendes Recht gilt nicht als null Ereignisse' ($e.Status -eq 'teilweise' -and -not $x.Protokolle[1].Lesbar -and @($x.Quellen | Where-Object { $_.Protokoll -eq 'System' -and $_.Gelesen }).Count -eq 0 -and $e.Grund -match 'System')
Set-Lage @{ LeeresLog = @('System') }; $e = Read-Ereignis 14 ''; $x = $e.Daten
Pruefe 'Leeres Protokoll: lesbar, ohne Zeitraum, kein Fehler' ($e.Status -eq 'gelesen' -and $x.Protokolle[1].Lesbar -and $null -eq $x.Protokolle[1].TageGelesen)
Set-Lage @{ LogFehlt = @('Microsoft-FSLogix-Apps/Operational') }; $e = Read-Ereignis 14 ''
Pruefe 'FSLogix nicht installiert: Rest bleibt gelesen' ($e.Status -eq 'gelesen' -and @($e.Daten.Quellen | Where-Object { $_.Quelle -like '*FSLogix*' })[0].Grund -eq 'Protokoll nicht vorhanden')
Set-Lage @{ Viele = $true }; $e = Read-Ereignis 14 ''
Pruefe "Grenze erreicht: teilweise, mit Grund ($($e.Grund))" ($e.Status -eq 'teilweise' -and $e.Grund -match 'Abgeschnitten nach 5000 Einträgen')
Set-Lage @{ NichtErreichbar = @('CTX-W003') }; $e = Read-Ereignis 14 'CTX-W003'
Pruefe 'Weiterer Worker nicht erreichbar: nicht gelesen, ohne Namen im Grund' ($e.Status -eq 'nicht gelesen' -and $e.Grund -match '^System nicht erreichbar' -and $e.Grund -notmatch 'CTX')
$vorher = @(Get-Abfragen).Count; $e = Read-Ereignis 14 'CTX-W002'
$neu = @(Get-Abfragen | Select-Object -Skip $vorher)
Pruefe 'Weiterer Worker: jede Abfrage geht an diesen Worker' ($e.Status -eq 'gelesen' -and $e.Daten.LetzterStart -and @($neu | Where-Object { $_.Computer -ne 'CTX-W002' }).Count -eq 0)
Pruefe 'Weiterer Worker: Dateien der Add-ins werden nicht am eigenen System gesucht' (@($e.Daten.Addins).Count -eq 0 -and @($e.Daten.Gruppen | Where-Object { $_.Datei -eq 'beispiel-addin.dll' }).Count -gt 0)
Pruefe 'Höchstens 30 Tage in jeder Abfrage' (@($neu | Where-Object { $_.XPath -match '<= (\d+)' -and [long]$Matches[1] -gt 2592000000 }).Count -eq 0)
Set-Kultur 'th-TH'; $d = [datetime]'2027-01-02T10:00:00'
Pruefe 'Datum folgt nicht dem Kalender von Windows' ((Get-Einfach $d) -eq '2027-01-02T10:00:00' -and (Get-Zeittext $d) -match '02\.01\.2027' -and (ConvertTo-Zeitplan @{ Tage = 14; Systeme = @() } '' @{ Beginn = $d; Erfolg = $true; Text = 'x' }) -match '2027-01-02T')
Pruefe 'Jedes Datum als Text nennt die feste Kultur' (-not @(Get-Content -LiteralPath (Join-Path $PSScriptRoot '../Sammler.ps1') -Encoding UTF8 | Where-Object { $_ -match "ToString\('[^']*(yyyy|HHmm)[^']*'\)" }).Count)
Set-Lage; Set-Kultur 'en-US'

# --- Zustand des Systems ---
$systemlaufwerk = $env:SystemDrive; $env:SystemDrive = 'C:'
function Get-Verzeichniszeit { if (Get-Lage 'DcWeg') { throw 'GEHEIM' }; (Get-Date).ToUniversalTime().AddSeconds([int](Get-Lage 'DcVor')).ToString('yyyyMMddHHmmss') + '.0Z' }
function Measure-Verbindung([string]$Ip, [int]$Port) { Get-Messung "${Ip}:$Port" }
function Nahe($Wert, [int]$Soll) { $null -ne $Wert -and $Wert - $Soll -le 3 -and $Soll - $Wert -le 3 }
function Zustand([hashtable]$Lage, [bool]$OhneUhr) { Set-Lage $Lage; $r = Read-Zustand $OhneUhr; $r.Text = Json $r.Daten; $r }
$z = Zustand @{}
Pruefe 'Zustand: nur angewendete Richtlinien, nur ihre Kennung' ($z.Text -match '"Richtlinien":\["10000000-0000-0000-0000-00000000000a"\]' -and $z.Text -notmatch 'GEHEIM')
$z = Zustand @{ RsopLeer = $true }
Pruefe 'Zustand: leere Liste in der Domäne heisst nicht festgehalten' (@($z.NichtLesbar) -contains 'Richtlinien' -and $z.Status -eq 'teilweise' -and $z.Text -match '"Richtlinien":null')
$z = Zustand @{ CimGesperrt = @('RSOP_GPO') }
Pruefe 'Zustand: angewendete Richtlinien gesperrt' (@($z.NichtLesbar) -contains 'Richtlinien' -and $z.Grund -match 'Angewendete Gruppenrichtlinien: Zugriff verweigert')
$z = Zustand @{ OhneDomaene = $true; RsopLeer = $true }
Pruefe 'Zustand: ohne Domäne sind fehlende Richtlinien keine Lücke' (@($z.NichtLesbar) -notcontains 'Richtlinien')
$z = Zustand @{}
Pruefe 'Zustand: nur feste Laufwerke, Grösse und freier Platz in MB, kein Name' ($z.Status -eq 'gelesen' -and $z.Anzahl -eq 1 -and $z.Daten.Systemlaufwerk -eq 'C:' -and $z.Text -match '"Laufwerke":\[\{"Buchstabe":"C:","GroesseMB":130048,"FreiMB":3891\}\]' -and $z.Text -notmatch 'GEHEIM|E:')
Pruefe 'Zustand: Arbeitsspeicher und Zeitpunkt' ($z.Daten.ArbeitsspeicherMB -eq 32768 -and $z.Daten.GelesenAm -match '^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d$')
Pruefe 'Zustand: kein Neustart, keine Auslagerungsdatei' ($z.Text -match '"Neustart":\{"Aussteht":false,"Gruende":\[\]\}' -and $z.Text -match '"Auslagerung":\[\]')
$z = Zustand @{ Laufwerke = @(@{ DeviceID = 'D:'; DriveType = 3; Size = $null; FreeSpace = $null }, @{ DeviceID = 'F:'; DriveType = 3; Size = [uint64]1073741824; FreeSpace = [uint64]0 }) }
Pruefe 'Zustand: gesperrtes Laufwerk ist eine Lücke, kein leeres' ($z.Status -eq 'teilweise' -and @($z.NichtLesbar) -contains 'Laufwerke' -and $z.Grund -eq 'Laufwerk D: gesperrt oder ohne Dateisystem' -and @($z.Daten.Laufwerke).Count -eq 2 -and @($z.Daten.Laufwerke)[1].FreiMB -eq 0)
$z = Zustand @{ Neustart = 'RebootRequired', 'RebootPending' }; $y = Zustand @{ Neustart = @('RebootPending') }
Pruefe 'Zustand: Neustart mit beiden Gründen und mit einem' ($z.Text -match '"Aussteht":true,"Gruende":\["Windows Update","Windows-Komponenten"\]' -and $y.Text -match '"Aussteht":true,"Gruende":\["Windows-Komponenten"\]')
$datei = @{ Name = 'C:\pagefile.sys'; AllocatedBaseSize = [uint32]4096; PeakUsage = [uint32]3900 }
$z = Zustand @{ Win32_PageFileUsage = $datei; Win32_PageFileSetting = @{ Name = 'c:\pagefile.sys'; InitialSize = [uint32]4096; MaximumSize = [uint32]8192 } }
Pruefe 'Zustand: feste Auslagerungsdatei zählt mit der höchsten Grösse' ($z.Text -match '"Auslagerung":\[\{"Laufwerk":"C:","Fest":true,"GroesseMB":8192,"HoechstMB":3900\}\]')
$z = Zustand @{ Win32_PageFileUsage = $datei }; $y = Zustand @{ Win32_PageFileUsage = $datei; Win32_PageFileSetting = @{ Name = 'C:\pagefile.sys'; MaximumSize = [uint32]0 } }
Pruefe 'Zustand: von Windows verwaltete Auslagerungsdatei' (@($z, $y | Where-Object { $_.Text -match '"Fest":false,"GroesseMB":4096,"HoechstMB":3900' }).Count -eq 2)
$z = Zustand @{ DcVor = 73 }; $y = Zustand @{ DcVor = -120 }
Pruefe 'Zustand: Uhr geht nach und vor' ((Nahe $z.Daten.Uhr.AbweichungSekunden -73) -and (Nahe $y.Daten.Uhr.AbweichungSekunden 120) -and $z.Status -eq 'gelesen')
$z = Zustand @{ DcWeg = $true }
Pruefe 'Zustand: ohne Domänencontroller ein Grund, nie 0' ($null -eq $z.Daten.Uhr -and @($z.NichtLesbar) -contains 'Uhr' -and $z.Grund -eq 'Uhrzeit: Domänencontroller antwortet nicht' -and $z.Status -eq 'teilweise')
$z = Zustand @{ DcWeg = $true; OhneDomaene = $true }; $y = Zustand @{ DcWeg = $true } $true
Pruefe 'Zustand: ohne Domäne oder als Ziel wird die Uhr nicht verglichen, ohne Lücke' (@($z, $y | Where-Object { $_.Status -eq 'gelesen' -and $null -eq $_.Daten.Uhr }).Count -eq 2)
$z = Zustand @{ CimGesperrt = 'Win32_LogicalDisk', 'Win32_PageFileUsage' }
Pruefe 'Zustand: fallen Angaben aus, bleibt der Rest' ($z.Status -eq 'teilweise' -and (@($z.NichtLesbar) -join ',') -eq 'Laufwerke,Auslagerung' -and @($z.Grund -split '\. ').Count -eq 2 -and $null -eq $z.Daten.Laufwerke -and $z.Daten.ArbeitsspeicherMB -eq 32768 -and $z.Grund -notmatch 'GEHEIM')

# --- Verbindungen aus Sicht des Workers ---
$vdaweg = 'HKLM:\SOFTWARE\Citrix\VirtualDesktopAgent'; $vdapol = 'HKLM:\SOFTWARE\Policies\Citrix\VirtualDesktopAgent'; $fslweg = 'HKLM:\SOFTWARE\FSLogix\Profiles'; $odfcweg = 'HKLM:\SOFTWARE\Policies\FSLogix\ODFC'
# Netz: Antworten der Reihe nach je Adresse und Port, $null heisst keine Antwort. Ohne Angabe 1.2 ms.
function Verbindung([hashtable]$Lage) { Set-Lage $Lage; $null = Get-Messungen; $r = Read-Verbindung; $script:gemessen = @(Get-Messungen); $r.Text = Json $r.Daten; $r }
function Ziele($V, [string]$Art) { @($V.Daten.Ziele | Where-Object { $_.Art -eq $Art }) }
$v = Verbindung @{ Registry = @{ $vdaweg = @{ ListOfDDCs = 'ddc01.geheim.test (ddc02.geheim.test ddc03.geheim.test)' }; $fslweg = @{ Enabled = 1; VHDLocations = @('\\files01\profile$\Hans Beispiel', '\\files02.geheim.test\x') } } }
Pruefe 'Verbindung: Controller mit Gruppen in Klammern, Port 80' ((@(Ziele $v 'Controller' | ForEach-Object { "$($_.Name):$($_.Ports[0].Port)" }) -join ',') -eq 'DDC01:80,DDC02:80,DDC03:80')
Pruefe 'Verbindung: Freigaben nur mit dem Namen des Servers' ((@(Ziele $v 'Profil' | ForEach-Object { "$($_.Name):$($_.Ports[0].Port)" }) -join ',') -eq 'FILES01:445,FILES02:445' -and $v.Text -notmatch 'Hans|profile')
Pruefe 'Verbindung: Domänencontroller der eigenen Domäne mit Standort und globalem Katalog' (@(Ziele $v 'Domaene')[0].Name -eq 'DC01' -and (@(@(Ziele $v 'Domaene')[0].Ports | ForEach-Object { $_.Port }) -join ',') -eq '88,389,3268' -and $v.Daten.Standort -eq 'Hauptsitz' -and $v.Text -notmatch 'DC77')
Pruefe 'Verbindung: drei Messungen je Port, zur geprüften Adresse' (@($script:gemessen | Where-Object { $_ -eq '10.0.0.5:445' }).Count -eq 6 -and @($script:gemessen).Count -eq 24 -and $v.Status -eq 'gelesen' -and $v.Anzahl -eq 6)
$v = Verbindung @{ OhneKatalog = $true; Netz = @{ '10.0.0.5:88' = @(9.9, 1.1, 2.2); '10.0.0.5:389' = @($null, 3.3, 3.1, 3.2) } }; $p = @(Ziele $v 'Domaene')[0].Ports
Pruefe 'Verbindung: mittlerer Wert, ein verlorener Versuch zählt nicht' ($p.Count -eq 2 -and $p[0].Millisekunden -eq 2.2 -and $p[1].Erreichbar -and $p[1].Millisekunden -eq 3.2)
$v = Verbindung @{ OhneKatalog = $true; Netz = @{ '10.0.0.5:88' = @($null, $null) } }; $p = @(Ziele $v 'Domaene')[0].Ports
Pruefe 'Verbindung: nach zwei Versuchen nicht erreichbar, der andere Port zählt weiter' ($p[0].Erreichbar -eq $false -and $null -eq $p[0].Millisekunden -and $p[1].Erreichbar -and @($script:gemessen | Where-Object { $_ -eq '10.0.0.5:88' }).Count -eq 2 -and $v.Status -eq 'gelesen')
$v = Verbindung @{ Registry = @{ $vdaweg = @{ ListOfDDCs = 'alt01' }; $vdapol = @{ ListOfDDCs = 'neu01'; ControllerRegistrarPort = 8080 } } }
Pruefe 'Verbindung: Richtlinie geht vor, eigener Port' ((@(Ziele $v 'Controller' | ForEach-Object { "$($_.Name):$($_.Ports[0].Port)" }) -join ',') -eq 'NEU01:8080')
$v = Verbindung @{ Registry = @{ $vdaweg = @{ ListOfDDCs = 'neu01'; ControllerRegistrarPort = 8080 }; 'HKLM:\SYSTEM\CurrentControlSet\Services\CitrixBrokerAgent\WebSocket' = @{ Enabled = 1 } } }
Pruefe 'Verbindung: mit WebSocket zählt nur Port 443' ((@(Ziele $v 'Controller' | ForEach-Object { "$($_.Name):$($_.Ports[0].Port)" }) -join ',') -eq 'NEU01:443')
$v = Verbindung @{ Registry = @{ $fslweg = @{ Enabled = 1; VHDLocations = '\\alt01\x'; CCDLocations = 'type=smb,name="A",connectionString=\\neu01\x;type=smb,name="B",connectionString="\\neu02\x";type=azure,connectionString="AccountKey=GEHEIM"' }; $odfcweg = @{ Enabled = 1; VHDLocations = '\\office01\x;\\neu01\y' } } }
Pruefe 'Verbindung: Cloud Cache geht vor, Office-Container dazu, jeder Server einmal' ((@(Ziele $v 'Profil' | ForEach-Object { $_.Name }) -join ',') -eq 'NEU01,NEU02,OFFICE01' -and $v.Text -notmatch 'GEHEIM')
$v = Verbindung @{ Registry = @{ $fslweg = @{ Enabled = 1; VHDLocations = @('\\geheim.test\dfs\profile', '\\GEHEIM\dfs\x', '\\files01\x') } } }; $p = @(Ziele $v 'Profil')
Pruefe 'Verbindung: Namensraum der Domäne wird nicht gemessen, der Grund steht da' ($p.Count -eq 3 -and @($p | Where-Object { $_.Grund -like 'Namensraum der Domäne*' -and -not @($_.Ports).Count }).Count -eq 2 -and $p[2].Name -eq 'FILES01' -and $p[2].Ports[0].Erreichbar)
$v = Verbindung @{ Registry = @{ $fslweg = @{ Enabled = 0; VHDLocations = '\\files01\x' }; $odfcweg = @{ Enabled = 1; VHDLocations = 'D:\Profile;\\%SERVER%\x' } } }
Pruefe 'Verbindung: ausgeschaltet, lokal oder mit Variable gibt es kein Ziel' (@(Ziele $v 'Profil').Count -eq 0 -and $v.Status -eq 'gelesen')
$v = Verbindung @{ OhneDomaene = $true; Dns = @{ 'konto.file.core.windows.net' = @('20.60.1.1'); 'weg01' = @(); 'gemischt.example' = @('10.0.0.9', '20.1.1.1') }; Registry = @{ $vdaweg = @{ ListOfDDCs = 'weg01 gemischt.example 8.8.8.8 10.0.0.7' }; $fslweg = @{ Enabled = 1; VHDLocations = '\\konto.file.core.windows.net\x' } } }
Pruefe 'Verbindung: nie zu einer Adresse im Internet, der Grund steht da' ((@($script:gemessen | Sort-Object -Unique) -join ',') -eq '10.0.0.7:80' -and @(Ziele $v 'Profil')[0].Grund -match 'Internet' -and @(@(Ziele $v 'Profil')[0].Ports).Count -eq 0 -and @(Ziele $v 'Controller')[0].Grund -eq 'Name nicht gefunden' -and @(Ziele $v 'Controller' | Where-Object { $_.Grund -match 'Internet' }).Count -eq 2)
Pruefe 'Verbindung: ohne Domäne kein Domänencontroller und keine Lücke' (@(Ziele $v 'Domaene').Count -eq 0 -and $v.Daten.InDomaene -eq $false -and $v.Status -eq 'gelesen')
$v = Verbindung @{ Dns = @{ 'ddc01.geheim.test' = @('2001:db8::1', '10.0.0.8') }; Registry = @{ $vdaweg = @{ ListOfDDCs = 'ddc01.geheim.test' } } }
Pruefe 'Verbindung: in der eigenen Domäne entscheidet die IPv4-Adresse' (@($script:gemessen) -contains '10.0.0.8:80' -and @($script:gemessen | Where-Object { $_ -match '2001' }).Count -eq 0)
$v = Verbindung @{ Registry = @{ $vdaweg = @{ ListOfDDCs = 'd1 d2 d3 d4 d5 d6 d7 d8' }; $fslweg = @{ Enabled = 1; VHDLocations = '\\f1\x;\\f2\x;\\f3\x;\\f4\x' } } }
Pruefe 'Verbindung: höchstens zehn Ziele, die übrigen stehen als nicht geprüft da' (@($v.Daten.Ziele | Where-Object { -not $_.Grund }).Count -eq 10 -and @($v.Daten.Ziele | Where-Object { $_.Grund -like 'Nicht geprüft*' }).Count -eq 3)
$v = Verbindung @{ CimGesperrt = @('Win32_NTDomain') }
Pruefe 'Verbindung: gesperrte Angabe ist eine Lücke' ($v.Status -eq 'teilweise' -and @($v.NichtLesbar) -contains 'Domaene' -and $v.Grund -match '^Domänencontroller: Zugriff verweigert')
if ($Eingeschraenkt) {
    function Measure-Verbindung([string]$Ip, [int]$Port) { $k = New-Object -TypeName Net.Sockets.TcpClient; 1 }
    Set-Lage; $e = Invoke-Bereich @{ System = 'X'; Bereich = 'verbindung'; Recht = '' } { Read-Verbindung }
    Pruefe 'Verbindung: im eingeschränkten Sprachmodus nicht gelesen, mit Grund' ($e.Status -eq 'nicht gelesen' -and $e.Grund -match 'Constrained Language Mode')
    function Measure-Verbindung([string]$Ip, [int]$Port) { Get-Messung "${Ip}:$Port" }
}

# --- Absicherung ---
function Absicherung([hashtable]$Lage) { Set-Lage $Lage; $null = Get-Smb1fragen; $r = Read-Absicherung; $r.Fragen = Get-Smb1fragen; $r.Text = Json $r.Daten; $r }
$dc = 'HKLM:\SYSTEM\CurrentControlSet\Control\ProductOptions'; $ntds = 'HKLM:\SYSTEM\CurrentControlSet\Services\NTDS\Parameters'; $lsa = 'HKLM:\SYSTEM\CurrentControlSet\Control\Lsa'
$laps = 'HKLM:\SOFTWARE\Microsoft\Policies\LAPS'; $lapsGpo = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\LAPS'; $lapsAlt = 'HKLM:\SOFTWARE\Policies\Microsoft Services\AdmPwd'
$a = Absicherung @{}; $d = $a.Daten
Pruefe 'Absicherung: gewöhnlicher Server, alles gelesen, nur Einstellungen' ($a.Status -eq 'gelesen' -and $a.Anzahl -eq 6 -and $d.InDomaene -eq $true -and $d.Domaenencontroller -eq $false -and $d.SmbServer.Smb1 -eq $false -and $d.SmbServer.Signatur -eq $false -and $d.SmbClient.Signatur -eq $false -and $null -eq $d.LmStufe -and
    $d.Firewall.Domain -eq $true -and $d.Firewall.Public -eq $true -and $d.Laps -eq 'Nicht eingerichtet' -and $null -eq $d.Ldap -and $null -eq $d.Druckdienst -and $a.Text -notmatch 'GEHEIM')
Pruefe 'Absicherung: der Teil SMB 1 wird nur gefragt, wenn der Dienst ihn zulässt' ($a.Fragen -eq 0 -and $null -eq $d.Smb1Teil)
$a = Absicherung @{ Smb1 = $true }; $b = Absicherung @{ Smb1 = $true; Smb1Teil = $true }
Pruefe 'Absicherung: SMB 1 im Dienst ein, mit und ohne den Teil von Windows' ($a.Daten.SmbServer.Smb1 -and $a.Daten.Smb1Teil -eq $false -and $b.Daten.Smb1Teil -eq $true -and $b.Fragen -eq 1)
$a = Absicherung @{ Smb1 = $true; Smb1Teil = $true; Smb1Server = $false }; $b = Absicherung @{ Smb1 = $true; Smb1Teil = $true; Smb1Server = $true }
Pruefe 'Absicherung: nur der Client von SMB 1 installiert zählt nicht' ($a.Daten.Smb1Teil -eq $false -and $b.Daten.Smb1Teil -eq $true)
# Direkt am Prompt gilt «Stop» nur im Skript, Befehle aus Modulen sehen «Continue»
function Am-Prompt([scriptblock]$Lies) { $vorher = $global:ErrorActionPreference; $global:ErrorActionPreference = 'Continue'; try { $ErrorActionPreference = 'Stop'; & $Lies } finally { $global:ErrorActionPreference = $vorher } }
$a = Am-Prompt { Absicherung @{ Weich = $true } }
Pruefe 'Am Prompt: verweigerter Zugriff ist eine Lücke, nie «aus»' ($a.Status -eq 'teilweise' -and (@($a.NichtLesbar) -join ',') -eq 'SmbServer,SmbClient,Firewall' -and $null -eq $a.Daten.SmbServer -and $a.Grund -match '^SMB-Server: Zugriff verweigert' -and $a.Text -notmatch 'GEHEIM')
$a = Am-Prompt { Set-Lage @{ Weich = $true }; @{ Defender = Read-Defender; Ballast = Read-Ballast } }
Pruefe 'Am Prompt: Defender und Aufgaben nennen ebenfalls die Lücke' (@($a.Defender.NichtLesbar) -contains 'Einstellungen' -and @($a.Ballast.NichtLesbar) -contains 'Aufgaben')
$a = Absicherung @{ Smb1 = $true; Smb1TeilLeer = $true }
Pruefe 'Absicherung: kennt Windows den Teil nicht, bleibt SMB 1 offen' ((@($a.NichtLesbar) -join ',') -eq 'Smb1Teil')
$a = Absicherung @{ SmbLeer = $true }
Pruefe 'Absicherung: eine leere Antwort ist nicht «aus»' ((@($a.NichtLesbar) -join ',') -eq 'SmbServer' -and $null -eq $a.Daten.SmbServer)
$a = Absicherung @{ SmbFehlt = $true; FirewallFehlt = $true }
Pruefe 'Absicherung: ein gesperrter Teil nimmt die anderen nicht mit, je Lücke ein Satz' ($a.Status -eq 'teilweise' -and (@($a.NichtLesbar) -join ',') -eq 'SmbServer,Firewall' -and @($a.Grund -split '\. ').Count -eq 2 -and $a.Grund -match '^SMB-Server: Zugriff verweigert' -and $a.Daten.Laps -and $a.Text -notmatch 'GEHEIM')
$a = Absicherung @{ FirewallAus = @('Public'); Signatur = $true; Registry = @{ $lsa = @{ LmCompatibilityLevel = 1 } } }
Pruefe 'Absicherung: Firewall je Profil, Signatur und LAN-Manager-Stufe' ($a.Daten.Firewall.Public -eq $false -and $a.Daten.Firewall.Private -eq $true -and $a.Daten.SmbServer.Signatur -and $a.Daten.SmbClient.Signatur -and $a.Daten.LmStufe -eq 1)
$a = Absicherung @{ Spooler = 'Auto', 'Running'; Registry = @{ $dc = @{ ProductType = 'LanmanNT' }; $ntds = @{ LDAPServerIntegrity = 1; LdapEnforceChannelBinding = 0; 'DSA Database file' = 'GEHEIM' } } }; $d = $a.Daten
Pruefe 'Absicherung: Domänencontroller mit LDAP und Druckdienst' ($d.Domaenencontroller -and $d.Ldap.Integritaet -eq 1 -and $null -eq $d.Ldap.Erzwungen -and $d.Ldap.Kanalbindung -eq 0 -and $d.Druckdienst -eq 'Läuft' -and $a.Status -eq 'gelesen' -and $a.Text -notmatch 'GEHEIM')
$stand = foreach ($s in @('Disabled', 'Stopped'), @('Manual', 'Stopped'), $null) { (Absicherung @{ Spooler = $s; Registry = @{ $dc = @{ ProductType = 'LanmanNT' } } }).Daten.Druckdienst }
Pruefe 'Absicherung: Druckdienst aus, bei Bedarf und nicht installiert' (($stand -join ',') -eq 'Aus,Startet bei Bedarf,Fehlt')
$stand = foreach ($r in @{ $laps = @{ BackupDirectory = 1 }; $lapsGpo = @{ BackupDirectory = 2 } }, @{ $laps = $null; $lapsGpo = @{ BackupDirectory = 2 } }, @{ $laps = @{ PasswordLength = 20 }; $lapsGpo = @{ BackupDirectory = 2 } }, @{ $lapsAlt = @{ AdmPwdEnabled = 1 } }, @{ $lapsGpo = @{ BackupDirectory = 0 }; $lapsAlt = @{ AdmPwdEnabled = 1 } }, @{ $lapsAlt = @{ AdmPwdEnabled = 0 } }) { (Absicherung @{ Registry = $r }).Daten.Laps }
Pruefe 'Absicherung: LAPS nimmt den ersten Ort mit einer Einstellung und mischt nie' (($stand -join ',') -eq 'Entra ID,Active Directory,Nicht eingerichtet,Alte Fassung,Nicht eingerichtet,Nicht eingerichtet')

# --- Ein Ziel, vom Verwaltungsserver aus gelesen ---
function Rolle([hashtable]$Lage, [string]$Vermutung) { Set-Lage $Lage; Get-Rolle $Vermutung }
Pruefe 'Rolle: Server ohne Citrix' ((Rolle @{} 'Server') -eq 'Server' -and (Rolle @{} '') -eq 'Server')
Pruefe 'Rolle: Worker am Schlüssel von Citrix oder nach dem Delivery Controller' ((Rolle @{ Vda = $true } 'Server') -eq 'Worker' -and (Rolle @{} 'Worker') -eq 'Worker')
Pruefe 'Rolle: Windows Server für eine Person ist ein Arbeitsplatz' ((Rolle @{ Vda = $true; Einzelplatz = $true } 'Worker') -eq 'Arbeitsplatz' -and (Rolle @{ Einzelplatz = $true } '') -eq 'Server')
Pruefe 'Rolle: Windows-Client ist ein Arbeitsplatz, auch mit Citrix' ((Rolle @{ Vda = $true; Windows = 'Client', 'Enterprise' } 'Worker') -eq 'Arbeitsplatz')
Pruefe 'Rolle: Windows mit mehreren Sitzungen ist kein Arbeitsplatz' ((Rolle @{ Vda = $true; Windows = 'Client', 'ServerRdsh' } '') -eq 'Worker')
function Ziel([hashtable]$Lage, [string]$Vermutung) { Set-Lage $Lage; $t = Read-Ziel 14 $Vermutung; $r = ConvertFrom-Json $t; $r | Add-Member Text $t; $r }
$z = Ziel @{ Vda = $true } 'Server'
Pruefe 'Ziel: Worker liefert alle elf Bereiche' ($z.System -eq 'CTX-W001' -and $z.Rolle -eq 'Worker' -and $z.Administrator -eq $true -and
    (@($z.Bereiche | ForEach-Object { $_.Bereich }) -join ',') -eq 'defender,fslogix,version,zustand,zertifikate,teams-edge,ballast,anmeldung,verbindung,absicherung,ereignis' -and @($z.Bereiche | Where-Object { $_.Status -ne 'gelesen' }).Count -eq 0)
Pruefe 'Ziel: Inhalt ist derselbe Text wie bei einem Lauf am Gerät' ((@($z.Bereiche)[0].Inhalt | ConvertFrom-Json).Einstellungen.MAPSReporting -eq 2 -and @($z.Bereiche)[4].Inhalt -eq (ConvertTo-Json -InputObject (Read-Zertifikate).Daten -Depth 8) -and @($z.Bereiche)[0].Anzahl -eq 7)
Pruefe 'Ziel: gewählte Tage gelten auch dort' ((@($z.Bereiche)[10].Inhalt | ConvertFrom-Json).TageGewaehlt -eq 14)
Pruefe 'Ziel: ohne Personen, SIDs und Schlüssel' ($z.Text -notmatch 'erika|hans\.|GEHEIM|Lohnliste|S-1-5-21-1')
$z = Ziel @{ Admin = $false } 'Server'; $d = @($z.Bereiche)[0]
Pruefe 'Ziel: Server liefert genau sechs Bereiche, mit Lücken' ($z.Rolle -eq 'Server' -and (@($z.Bereiche | ForEach-Object { $_.Bereich }) -join ',') -eq 'defender,version,zustand,zertifikate,absicherung,ereignis' -and $z.Administrator -eq $false -and
    $d.Status -eq 'teilweise' -and $d.Grund -match '^Ausschlüsse' -and @($d.NichtLesbar) -contains 'Einstellungen/ExclusionPath')
$z = Ziel @{ DefenderAus = $true } 'Server'; $d = @($z.Bereiche)[0]
Pruefe 'Ziel: nicht gelesener Bereich ohne Inhalt, mit Grund' ($d.Status -eq 'nicht gelesen' -and -not $d.Inhalt -and $d.Grund -match 'Defender-Dienst')
$vorher = @(Get-Abfragen).Count; $z = Ziel @{ Windows = 'Client', 'Enterprise' } 'Worker'
Pruefe 'Ziel: Arbeitsplatz wird weder gelesen noch genannt' ($z.Rolle -eq 'Arbeitsplatz' -and @($z.Bereiche).Count -eq 0 -and $z.Text -notmatch 'CTX-W001' -and @(Get-Abfragen).Count -eq $vorher)
Set-Lage @{ Antworten = @('J') }; $null = Get-Ausgabe; $t = @(& $skript 'Ziel' 3 'Worker'); $z = $t[0] | ConvertFrom-Json
Pruefe 'Ziel: Skript mit Angaben nach Position gibt genau einen Text aus, ohne Fenster und Frage' ($t.Count -eq 1 -and $z.Rolle -eq 'Worker' -and (@($z.Bereiche)[10].Inhalt | ConvertFrom-Json).TageGewaehlt -eq 3 -and -not (Get-Ausgabe))
Set-Lage

# --- Gruppenrichtlinien ---
function Gpo([hashtable]$Lage) {
    Set-Lage $Lage; $null = Get-Gpofragen
    $r = Read-Gpo; $r.Fragen = @(Get-Gpofragen); $r.Text = Json $r.Daten; $r
}
$g = Gpo @{}
Pruefe 'GPO: Werte zu Defender und FSLogix, nur Namen, auch aus Registry.xml' ($g.Status -eq 'gelesen' -and $g.Anzahl -eq 3 -and $g.Text -eq '{"Richtlinien":[{"Id":"10000000-0000-0000-0000-000000000000","Name":"GPO 1","Werte":["SOFTWARE\\Policies\\Microsoft\\Windows Defender\\Exclusions\\Paths","SOFTWARE\\Policies\\Microsoft\\Windows Defender\\PUAProtection","SOFTWARE\\Policies\\Microsoft\\Windows Defender\\Spynet\\SpynetReporting","SOFTWARE\\Policies\\Microsoft\\Windows Defender\\Windows Defender Exploit Guard\\ASR\\ASROnlyExclusions","SOFTWARE\\Policies\\Microsoft\\Windows Defender\\Windows Defender Exploit Guard\\Controlled Folder Access\\AllowedApplications"]},{"Id":"30000000-0000-0000-0000-000000000000","Name":"GPO 3","Werte":["SOFTWARE\\FSLogix\\Profiles\\LockedRetryCount","SOFTWARE\\Policies\\Microsoft\\Windows Defender\\Windows Defender Exploit Guard\\Controlled Folder Access\\ProtectedFolders"]}],"Lueckenhaft":false}')
Pruefe 'GPO: nur Richtlinien mit Registry.pol werden befragt' (($g.Fragen -join ',') -like '1*' -and $g.Fragen.Count -eq 1)
$g = Gpo @{ GpoWerteGesperrt = $true }
Pruefe 'GPO: Werte einer Richtlinie nicht lesbar ist eine Lücke, die anderen bleiben' ($g.Status -eq 'teilweise' -and $g.Text -match 'GPO 3' -and $g.Text -notmatch 'GPO 1' -and $g.Text -match '"Lueckenhaft":true' -and $g.Grund -match '^1 von 3 nicht lesbar')
$g = Gpo @{ GpoGesperrt = $true }
Pruefe 'GPO: gesperrter Ordner in SYSVOL gilt als nicht gelesen, nicht als leer' ($g.Status -eq 'teilweise' -and $g.Anzahl -eq 2 -and $g.Grund -match '^1 von 3 nicht lesbar: Zugriff verweigert')
$g = Gpo @{ MachineGesperrt = $true }
Pruefe 'GPO: gesperrter Ordner «Machine» gilt als nicht gelesen' ($g.Status -eq 'teilweise' -and $g.Anzahl -eq 2 -and $g.Text -notmatch 'GPO 1')
$g = Gpo @{ Verwaist = 2 }
Pruefe 'GPO: SYSVOL zeigt mehr Ordner als gelistet' ($g.Status -eq 'teilweise' -and $g.Grund -match 'SYSVOL enthält 2 Ordner mehr')
$g = Gpo @{ SysvolGesperrt = $true }
Pruefe 'GPO: ohne SYSVOL wird jede befragt, die Lücke steht da' ($g.Status -eq 'teilweise' -and $g.Fragen.Count -eq 3 -and $g.Text -match 'GPO 1' -and $g.Grund -match 'SYSVOL nicht lesbar, Einstellungen der Registry fehlen')
$g = Gpo @{ SysvolGesperrt = $true; GpoWerteGesperrt = $true }
Pruefe 'GPO: gar nichts lesbar' (-not $g.Daten -and @($g.NichtLesbar) -contains 'Richtlinien' -and $g.Grund -match '^3 von 3')
$g = Gpo @{ ModulFehlt = $true }
Pruefe 'GPO: Modul fehlt' ($g.Status -eq 'nicht gelesen' -and $g.Grund -eq 'Modul fehlt')
Set-Lage

# --- Citrix ---
function Citrix([hashtable]$Citrix, [string]$Controller = 'ddc01.geheim.test') {
    Set-Lage @{ Citrix = $Citrix }; $null = Get-Anfragen; $null = Get-Pausen
    $r = Read-Citrix $Controller; $r.Anfragen = @(Get-Anfragen); $r.Pausen = @(Get-Pausen); $r.Json = Json $r.Daten; $r
}
if ($Eingeschraenkt) {
    $c = Citrix @{}
    Pruefe 'Citrix: Constrained Language Mode heisst nicht gelesen, ohne Anfrage' ($c.Status -eq 'nicht gelesen' -and $c.Grund -match 'Constrained' -and $c.Anfragen.Count -eq 0)
}
else {
    $c = Citrix @{}; $d = $c.Daten
    Pruefe 'Citrix: gelesen, verschlüsselt, nur GET an den Controller' ($c.Status -eq 'gelesen' -and $d.Verschluesselt -eq $true -and $c.Anfragen.Count -eq 9 -and @($c.Anfragen | Where-Object { $_ -notlike 'Get https://ddc01.geheim.test/Citrix/Monitor/OData/v4/Data/*' }).Count -eq 0)
    Pruefe 'Citrix: Abfragen nennen weder Benutzer noch Endgerät' (@($c.Anfragen | Where-Object { $_ -match 'User|Client' }).Count -eq 0 -and @($c.Anfragen | Where-Object { $_ -notmatch 'metadata|\$select=' }).Count -eq 0 -and $c.Json -notmatch 'erika|GEHEIM')
    $g = @($d.Anmeldung.Phasen | Where-Object { $_.Name -eq 'Gruppenrichtlinien' })[0]; $k = @($d.Anmeldung.Phasen | Where-Object { $_.Name -eq 'Brokering' })[0]; $s = @($d.Anmeldung.Phasen | Where-Object { $_.Name -eq 'Start der Maschine' })[0]
    Pruefe 'Citrix: Median, P90 und Phasen; negative und leere Dauern zählen nicht' ($d.Anmeldung.Anzahl -eq 10 -and $d.Anmeldung.MedianMs -eq 55000 -and $d.Anmeldung.P90Ms -eq 90000 -and @($d.Anmeldung.Phasen).Count -eq 8 -and $g.Anzahl -eq 2 -and $g.MedianMs -eq 19000 -and $k.MedianMs -eq 1000 -and $s.Anzahl -eq 0 -and $null -eq $s.MedianMs)
    $w1 = @($d.Worker | Where-Object { $_.Name -eq 'CTX-W001' })[0]
    # 08:00 UTC ist im Winter in Zürich 9 Uhr. Auf einem Testgerät in einer anderen Zeitzone gilt deren Stunde.
    $soll = ([datetime]'2026-12-13T08:00:00Z').ToLocalTime().Hour; if ("$env:TZ" -eq 'Europe/Zurich') { $soll = 9 }
    $h = @($w1.Stunden | Where-Object { $_.Stunde -eq $soll })[0]
    Pruefe 'Citrix: UTC 08:00 zählt im Winter in Zürich zur Stunde 9' ($h.Anzahl -eq 2 -and $h.Cpu -eq 65 -and $h.CpuMax -eq 70 -and $h.Speicher -eq 75)
    Pruefe 'Citrix: Worker mit Gruppe und Höchstwerten, ohne Domäne' (@($d.Worker).Count -eq 2 -and $w1.Gruppe -eq 'Büro Standard' -and $w1.SitzungenMax -eq 30 -and $w1.CpuMax -eq 70 -and $w1.SpeicherMax -eq 75)
    Pruefe 'Citrix: Stunde ohne Angabe zum Speicher bleibt dort leer' ($null -eq @($w1.Stunden | Where-Object { $_.Stunde -ne $soll })[0].Speicher)
    Pruefe 'Citrix: neueste zuerst, wirklich gelesener Zeitraum' (@($c.Anfragen -match 'Sessions\?.*orderby=StartDate%20desc').Count -eq 1 -and @($c.Anfragen -match 'Connections\?.*orderby=CreatedDate%20desc').Count -eq 1 -and
        ([datetime]$d.Anmeldung.Bis - [datetime]$d.Anmeldung.Von).TotalDays -eq 2 -and $d.AuslastungVon -match '-12-12T' -and $d.AuslastungBis -match '-12-13T' -and $null -eq $d.Einzelplaetze)
    Pruefe 'Citrix: Auslastung pro Worker abgefragt' (@($c.Anfragen -match 'ResourceUtilizationSummary\?.*MachineId%20eq%2011111111-').Count -eq 2)
    foreach ($text in $false, $true) {
        $c = Citrix @{ Persoenlich = $true; AlsText = $text }
        Pruefe "Citrix: persönliche Arbeitsplätze nur gezählt, ohne Namen (Text: $text)" ($c.Status -eq 'gelesen' -and $c.Daten.Einzelplaetze -eq 2 -and @($c.Daten.Worker).Count -eq 2 -and $c.Json -notmatch 'hans' -and
            @($c.Anfragen -match 'Machines.*DnsName').Count -eq 1 -and @($c.Anfragen -match 'MachineId%20eq').Count -eq 2)
    }
    $c = Citrix @{ Persoenlich = $true; NurPersoenlich = $true }
    Pruefe 'Citrix: nur persönliche Arbeitsplätze ergibt keine Auslastung, mit Grund' ($c.Status -eq 'teilweise' -and $c.Daten.Einzelplaetze -eq 2 -and @($c.NichtLesbar) -contains 'Worker' -and $c.Grund -match 'persönliche Arbeitsplätze' -and @($c.Anfragen -match 'DnsName|ResourceUtil').Count -eq 0)
    $c = Citrix @{ OhneFeld = 'SessionSupport' }
    Pruefe 'Citrix: ohne Angabe zur Art der Gruppe wird kein Worker gelesen' ($c.Status -eq 'teilweise' -and @($c.NichtLesbar) -contains 'Worker' -and $c.Grund -match 'mehrere Sitzungen' -and @($c.Anfragen -match 'Machines|ResourceUtil').Count -eq 0)
    $c = Citrix @{ Status = 500; Bei = 'eq%2011111111-0000-0000-0000-000000000002' }
    Pruefe 'Citrix: nur vollständig gelesene Worker, danach Schluss' ($c.Status -eq 'teilweise' -and @($c.Daten.Worker).Count -eq 1 -and $c.Grund -match '1 von 2 Workern gelesen')
    $alt = $script:MaxWorker; $script:MaxWorker = 1; $c = Citrix @{}; $script:MaxWorker = $alt
    Pruefe 'Citrix: höchstens die erlaubte Zahl Worker, mit Grund' ($c.Status -eq 'teilweise' -and @($c.Daten.Worker).Count -eq 1 -and $c.Grund -match '1 von 2 Workern gelesen')
    foreach ($n in 'ddc.fremd.example', '8.8.8.8', '134744072', '0x08080808', '172.32.0.1') {
        $c = Citrix @{} $n
        Pruefe "Citrix: $n liegt nicht sicher im Netz des Kunden, ohne Anfrage" ($c.Status -eq 'nicht gelesen' -and $c.Anfragen.Count -eq 0 -and $c.Grund -match 'Netz des Kunden')
    }
    foreach ($n in 'ddc01', '10.1.2.3', '172.16.0.1', '192.168.1.1', 'DDC01.sub.GEHEIM.test') { $c = Citrix @{} $n; Pruefe "Citrix: $n wird abgefragt" ($c.Status -eq 'gelesen') }
    foreach ($n in 'kunde.cloud.com', 'api.cloud.com', 'X.CITRIX.com', 'citrix.com.') {
        $c = Citrix @{} $n
        Pruefe "Citrix: $n wird abgelehnt, ohne Anfrage" ($c.Status -eq 'nicht gelesen' -and $c.Anfragen.Count -eq 0 -and $c.Grund -match 'Citrix Cloud')
    }
    $c = Citrix @{ Seiten = 3; Fremd = 'fremd.example' }
    Pruefe 'Citrix: Folgeseite mit anderem Servernamen wird beim eigenen Controller gelesen' ($c.Status -eq 'gelesen' -and @($c.Anfragen -match 'fremd').Count -eq 0 -and @($c.Anfragen -like 'Get https://ddc01.geheim.test/*Sessions?*skiptoken*').Count -eq 2 -and $c.Daten.Anmeldung.Anzahl -eq 30)
    $c = Citrix @{ Seiten = 3; Relativ = $true }
    Pruefe 'Citrix: Folgeseite ohne Servernamen' ($c.Status -eq 'gelesen' -and $c.Daten.Anmeldung.Anzahl -eq 30)
    $c = Citrix @{ Seiten = 3; Unklar = $true }
    Pruefe 'Citrix: unbekannte Folgeseite wird nicht abgerufen, Bereich teilweise' ($c.Status -eq 'teilweise' -and @($c.Anfragen -match 'fremd|anderes').Count -eq 0 -and $c.Grund -match 'Folgeseite' -and $c.Daten.Anmeldung.Anzahl -eq 10)
    $c = Citrix @{ Seiten = 3 }
    Pruefe 'Citrix: Folgeseiten werden gelesen' ($c.Status -eq 'gelesen' -and $c.Daten.Anmeldung.Anzahl -eq 30)
    $alt = $script:MaxSeiten; $script:MaxSeiten = 2; $c = Citrix @{ Seiten = 3 }; $script:MaxSeiten = $alt
    Pruefe 'Citrix: höchstens die erlaubten Seiten, danach teilweise mit Zahl' ($c.Status -eq 'teilweise' -and $c.Daten.Anmeldung.Anzahl -eq 20 -and $c.Grund -match 'nach 2 Seiten')
    $c = Citrix @{ Status = 429; Bei = 'Sessions\?'; Einmal = $true }; $c2 = Citrix @{ Status = 429; Bei = 'Sessions\?' }
    Pruefe 'Citrix: 429 wartet einmal, danach Grund' ($c.Status -eq 'gelesen' -and $c.Pausen.Count -eq 1 -and $c2.Pausen.Count -eq 1 -and $c2.Status -eq 'teilweise' -and $c2.Grund -match 'keine Abfragen mehr' -and @($c2.NichtLesbar) -contains 'Anmeldung' -and @($c2.Daten.Worker).Count -eq 2)
    foreach ($n in 401, 403) { $c = Citrix @{ Status = $n; Bei = '.' }; Pruefe "Citrix: $n ergibt «Leserolle in Citrix fehlt»" ($c.Status -eq 'nicht gelesen' -and $c.Grund -eq 'Leserolle in Citrix fehlt' -and $c.Anfragen.Count -eq 1) }
    $c = Citrix @{ Zertifikat = $true }
    Pruefe 'Citrix: Zertifikatsfehler führt nicht zu HTTP' ($c.Status -eq 'nicht gelesen' -and $c.Anfragen.Count -eq 1 -and $c.Grund -match 'Zertifikat')
    $c = Citrix @{ OhneHttps = $true }
    Pruefe 'Citrix: ohne HTTPS über HTTP, als unverschlüsselt vermerkt' ($c.Status -eq 'gelesen' -and $c.Daten.Verschluesselt -eq $false -and @($c.Anfragen -like 'Get http://*').Count -eq 9)
    $c = Citrix @{ Status = 404; Bei = '^https ' }
    Pruefe 'Citrix: über HTTPS ohne Monitor Service wird über HTTP gelesen' ($c.Status -eq 'gelesen' -and $c.Daten.Verschluesselt -eq $false -and $c.Anfragen.Count -eq 10)
    $c = Citrix @{ Status = 404; Bei = '.' }
    Pruefe 'Citrix: Monitor Service fehlt auf beiden Wegen' ($c.Status -eq 'nicht gelesen' -and $c.Anfragen.Count -eq 2 -and $c.Grund -eq 'Citrix Monitor Service auf diesem System nicht vorhanden')
    $c = Citrix @{ Abbruch = $true }
    Pruefe 'Citrix: Port 443 ohne Zertifikat bricht ab, gelesen wird über HTTP' ($c.Status -eq 'gelesen' -and $c.Daten.Verschluesselt -eq $false)
    $c = Citrix @{ OhneFeld = 'GpoEndDate' }; $g = @($c.Daten.Anmeldung.Phasen | Where-Object { $_.Name -eq 'Gruppenrichtlinien' })[0]
    Pruefe 'Citrix: fehlendes Feld laut $metadata ergibt «keine Werte» für diese Phase' ($g.Anzahl -eq 0 -and $null -eq $g.MedianMs -and @($c.Anfragen -match 'GpoStartDate|GpoEndDate').Count -eq 0 -and @($c.NichtLesbar) -contains 'Anmeldung/Gruppenrichtlinien' -and $c.Status -eq 'teilweise')
    $c = Citrix @{ OhneFeld = 'UptimeInMinutes' }
    Pruefe 'Citrix: ältere Version ohne Betriebszeit bleibt lesbar' ($c.Status -eq 'gelesen' -and @($c.Anfragen -match 'Uptime').Count -eq 0)
    $c = Citrix @{ Leer = $true }
    Pruefe 'Citrix: ohne Werte ist nichts «in Ordnung», sondern teilweise' ($c.Status -eq 'teilweise' -and @($c.NichtLesbar) -contains 'Anmeldung' -and @($c.NichtLesbar) -contains 'Worker' -and -not (Hat $c.Daten 'Worker'))
    foreach ($text in $false, $true) {
        $c = Citrix @{ Persoenlich = $true; AlsText = $text }; $v = $c.Daten.Verbindungen; $x = @($v.Gruppen | Where-Object { $_.Art -eq 'Mehrere' })[0]; $y = @($v.Gruppen | Where-Object { $_.Art -eq 'Persönlich' })[0]; $z = @($v.Gruppen | Where-Object { $_.Art -eq 'Unbekannt' })[0]
        $f = @($x.Fehler | Where-Object { $_.Code -eq 100 })[0]
        Pruefe "Citrix: gescheiterte Verbindungen je Gruppe und Ursache, ohne Ausfälle von Maschinen (Text: $text)" ($v.Anmeldungen -eq 220 -and @($v.Gruppen).Count -eq 3 -and $x.Gruppe -eq 'Büro Standard' -and $x.Anmeldungen -eq 200 -and @($x.Fehler).Count -eq 2 -and $f.Anzahl -eq 12 -and "$($f.Letztes)" -match '^\d{4}-\d\d-\d\dT' -and $c.Json -notmatch '"Anzahl": *900\b')
        Pruefe "Citrix: Namen nur von Gruppen mit mehreren Sitzungen (Text: $text)" ($y.Anmeldungen -eq 20 -and @($y.Fehler)[0].Anzahl -eq 3 -and -not (Hat $y 'Gruppe') -and @($z.Fehler)[0].Code -eq 3 -and -not (Hat $z 'Gruppe') -and $c.Json -notmatch 'hans|22222222')
    }
    $c = Citrix @{ OhneFehler = $true }; $v = $c.Daten.Verbindungen
    Pruefe 'Citrix: keine gescheiterten Verbindungen ist ein Ergebnis, keine Lücke' ($c.Status -eq 'gelesen' -and $v.Anmeldungen -eq 220 -and @($v.Gruppen | Where-Object { @($_.Fehler).Count }).Count -eq 0)
    $c = Citrix @{ Status = 500; Bei = 'SessionActivitySummaries' }
    Pruefe 'Citrix: ohne Zahl der Anmeldungen bleiben die Ursachen' ($c.Status -eq 'teilweise' -and @($c.NichtLesbar) -contains 'Verbindungen/Anmeldungen' -and $null -eq $c.Daten.Verbindungen.Anmeldungen -and @($c.Daten.Verbindungen.Gruppen).Count -eq 2 -and $c.Grund -match 'Anzahl Verbindungen: .*Fehler 500')
    $c = Citrix @{ Status = 500; Bei = 'FailureLogSummaries' }
    Pruefe 'Citrix: gescheiterte Verbindungen nicht lesbar, mit Grund' ($c.Status -eq 'teilweise' -and @($c.NichtLesbar) -contains 'Verbindungen' -and -not (Hat $c.Daten 'Verbindungen') -and $c.Grund -match 'Gescheiterte Verbindungen: .*Fehler 500' -and $c.Daten.Anmeldung.Anzahl -eq 10)
    foreach ($u in @{ FailureCategory = 1; FailureCode = 'NoMachineAvailable'; FailureCount = 400 }, @{ FailureCategory = 'ConnectionFailure'; FailureCode = 100; FailureCount = 400 }, @{ FailureCategory = 1; FailureCode = 100; FailureCount = $null }) {
        $c = Citrix @{ Unklar = $u }
        Pruefe "Citrix: eine unverständliche Zeile fehlt nicht still ($($u.FailureCategory), $($u.FailureCode))" ($c.Status -eq 'teilweise' -and @($c.NichtLesbar) -contains 'Verbindungen' -and -not (Hat $c.Daten 'Verbindungen') -and $c.Grund -match 'nicht verständlich, Art/Code/Anzahl zum Beispiel \w+/\w+/')
    }
    $c = Citrix @{ Unklar = @{ FailureCategory = 0; FailureCode = 3; FailureCount = 8 } }
    Pruefe 'Citrix: Fehler ohne Art zählen nicht mit, stehen aber als Lücke da' ($c.Status -eq 'teilweise' -and @($c.NichtLesbar) -contains 'Verbindungen/OhneArt' -and $c.Daten.Verbindungen.Anmeldungen -eq 220 -and $c.Grund -match '8 ohne Angabe der Art')
    $c = Citrix @{ Unklar = @{ FailureCategory = 0; FailureCode = 0; FailureCount = 0 } }
    Pruefe 'Citrix: eine Zeile ohne Fehler stört nicht' ($c.Status -eq 'gelesen')
    $c = Citrix @{ OhneFeld = 'FailureCount' }
    Pruefe 'Citrix: ältere Version ohne Tageswerte wird nicht gefragt' ($c.Status -eq 'teilweise' -and @($c.NichtLesbar) -contains 'Verbindungen' -and @($c.Anfragen -match 'FailureLog|SessionActivity').Count -eq 0 -and $c.Grund -match 'keine gescheiterten Verbindungen')
    $c = Citrix @{ Leer = $true }
    Pruefe 'Citrix: ohne Tageswerte sind keine Fehler keine Aussage' (@($c.NichtLesbar) -contains 'Verbindungen' -and $c.Grund -match 'Keine Tageswerte')
}
Set-Lage

# --- FSLogix-Container ---
# Konten und freier Platz kommen auf Windows aus dem Verzeichnis und von der Freigabe. Beides prüft erst der Lauf auf Windows.
$kontoattrappe = {
    function Get-Verzeichniszeit { (Get-Date).ToUniversalTime().ToString('yyyyMMddHHmmss') + '.0Z' }
    function Measure-Verbindung([string]$Ip, [int]$Port) { Get-Messung "${Ip}:$Port" }
    function Get-EigeneSid { 'S-1-5-21-1-2-3-1000' }
    # Wie Windows: antwortet auch ohne Verbindung aus dem Zwischenspeicher
    function Test-Konto([string]$Sid) { $Sid -notin 'S-1-5-21-1-2-3-1106', 'S-1-5-21-1-2-3-1108' }
    function Find-Verzeichniskonto([string]$Sid) {
        if ((Get-Lage 'VerzeichnisWeg') -or ((Get-Lage 'VerzeichnisFaelltAus') -and $Sid -eq 'S-1-5-21-1-2-3-1106')) { throw 'GEHEIM' }
        $Sid -notin 'S-1-5-21-1-2-3-1106', 'S-1-5-21-1-2-3-1107' }
    # Nur diese zwei Funktionen des Sammlers sprechen mit Active Directory
    function Get-Verzeichniswurzel { if (Get-Lage 'AdWeg') { throw 'GEHEIM' }; if (Get-Lage 'AdOhneDomaene') { return @{ Domaene = ''; Stamm = ''; Ebene = 0 } }
        @{ Domaene = 'DC=muster,DC=example'; Stamm = $(if (Get-Lage 'AdStamm') { 'DC=stamm,DC=example' } elseif (Get-Lage 'AdWurzel') { 'DC=wurzel,DC=example' } else { 'DC=muster,DC=example' }); Ebene = $(if ($null -ne (Get-Lage 'AdEbene')) { Get-Lage 'AdEbene' } else { 7 }) } }
    function Find-Eintraege([string]$Basis, [string]$Filter, [string[]]$Felder, [switch]$NurBasis, [int]$Hoechstens) { Search-Adbestand $Basis $Filter $Felder $NurBasis $Hoechstens }
    function Get-Freigabeplatz([string]$Freigabe) { if (Get-Lage 'PlatzUnlesbar') { throw 'GEHEIM' }; @{ FreiGB = 1100; GesamtGB = 8000 } }
}
. $kontoattrappe
function Container([hashtable]$Lage) { Set-Lage $Lage; $r = Read-Container '\\files01\fslogix$'; $r.Json = Json $r.Daten; $r }
$c = Container @{}; $d = $c.Daten
Pruefe 'Container: Klassen, Grenzen 5, 15 und 30 GB gehören zur kleineren Klasse' ($c.Status -eq 'gelesen' -and $d.Anzahl -eq 7 -and $d.GroesseGB -eq 85 -and $d.Klassen.Bis5 -eq 4 -and $d.Klassen.Bis15 -eq 1 -and $d.Klassen.Bis30 -eq 1 -and $d.Klassen.Ueber30 -eq 1)
Pruefe 'Container: verwaist nur bei Konto der eigenen Domäne, das sich nicht auflösen lässt' ($d.Verwaist.Anzahl -eq 2 -and $d.Verwaist.GroesseGB -eq 45)
Pruefe 'Container: SID aus Entra ID oder fremder Domäne zählt als nicht prüfbar' ($d.KontoNichtPruefbar -eq 4)
Pruefe 'Container: ohne Änderung seit 90 Tagen, freier Platz' ($d.Ohne90Tage -eq 2 -and $d.FreiGB -eq 1100 -and $d.GesamtGB -eq 8000)
Pruefe 'Container: weder Name noch SID noch Pfad im Ergebnis' ($c.Json -notmatch "erika|hans|GEHEIM|S-1-|files01|fslogix|Konto-\d")
$c = Container @{ Container = 'hans_S-1-5-21-1-2-3-1105-2024\a.vhdx', 'Sicherung-S-1-5-21-1-2-3-1105-20261201\b.vhdx', 'x_S-1-5-21-1-2-3-11050000-1\b.vhdx' }
Pruefe 'Container: SID mit angehängter Zahl ist nicht prüfbar statt verwaist' ($c.Daten.Verwaist.Anzahl -eq 2 -and $c.Daten.KontoNichtPruefbar -eq 7)
$c = Container @{ Container = 'a_S-1-5-21-1-2-3-1107\a.vhdx', 'b_S-1-5-21-1-2-3-1108\b.vhdx' }
Pruefe 'Container: verwaist nur, wenn Verzeichnis und Windows das Konto nicht kennen' ($c.Daten.Verwaist.Anzahl -eq 2)
$c = Container @{ VerzeichnisFaelltAus = $true }
Pruefe 'Container: Verzeichnis fällt unterwegs aus → nichts ist verwaist' ($c.Status -eq 'teilweise' -and $null -eq $c.Daten.Verwaist -and $c.Daten.KontoNichtPruefbar -eq 7)
$c = Container @{ Container = 'GEHEIM Ordner\Tief\Tiefer\z.vhdx', 'GEHEIM Ordner\Tief\Auch\z.vhdx' }
Pruefe 'Container: tiefere Ordner ergeben teilweise mit Anzahl' ($c.Status -eq 'teilweise' -and $c.Grund -match '^2 tiefere Ordner nicht gelesen' -and $c.Daten.Anzahl -eq 7 -and $c.Grund -notmatch 'GEHEIM')
foreach ($p in '\\files01\fslogix$\GEHEIM Ordner', '\\files01.x\a\b', '\\geheim.test\profile', '\\GEHEIMDOM\profile') { Pruefe "Container: Platz bei Unterordner oder Namensraum nicht prüfbar, $($p.Length)" (Get-Platzhindernis $p) }
Pruefe 'Container: Platz einer einfachen Freigabe ist prüfbar' (-not (Get-Platzhindernis '\\files01\fslogix$'))
Set-Lage; $c = Read-Container '\\files01\fslogix$\GEHEIM Ordner'
Pruefe 'Container: Unterordner als Freigabe lässt den freien Platz weg, mit Grund' ($c.Status -eq 'teilweise' -and $null -eq $c.Daten.FreiGB -and @($c.NichtLesbar) -contains 'FreiGB' -and $c.Grund -match 'ohne Unterordner')
$c = Container @{ VerzeichnisWeg = $true }
Pruefe 'Container: eigenes Konto nicht auflösbar → Verwaist ist null, Grund genannt' ($c.Status -eq 'teilweise' -and (Hat $c.Daten 'Verwaist') -and $null -eq $c.Daten.Verwaist -and $c.Daten.KontoNichtPruefbar -eq 7 -and $c.Grund -match 'Verzeichnis' -and $c.Daten.Anzahl -eq 7)
$c = Container @{ OrdnerGesperrt = $true }
Pruefe 'Container: gesperrte Ordner ergeben teilweise mit Anzahl' ($c.Status -eq 'teilweise' -and $c.Grund -match '^1 Ordner nicht lesbar' -and $c.Daten.Anzahl -eq 5 -and $c.Grund -notmatch 'hans')
$c = Container @{ PlatzUnlesbar = $true }
Pruefe 'Container: freier Platz nicht lesbar lässt die Zählung stehen' ($c.Status -eq 'teilweise' -and $null -eq $c.Daten.FreiGB -and $c.Daten.Anzahl -eq 7 -and $c.Grund -match 'Freier Platz' -and $c.Grund -notmatch 'GEHEIM')
$c = Container @{ FreigabeGesperrt = $true }
Pruefe 'Container: Freigabe gesperrt heisst nicht gelesen' ($c.Status -eq 'nicht gelesen' -and $c.Grund -eq 'Zugriff verweigert, Recht fehlt')
$script:Melder = { $script:Meldungen++; $script:Meldungen -ge 2 }; $script:Meldungen = 0; $script:Abbruch = $false
$c = Container @{}; $script:Melder = $null; $script:Abbruch = $false
Pruefe 'Container: Abbruch wirkt auch mitten im Zählen' ($c.Status -eq 'nicht gelesen' -and $c.Grund -eq 'Abgebrochen' -and $script:Meldungen -eq 2)

# --- Active Directory ---
function Ad([hashtable]$Lage) { Set-Lage $Lage; $r = Read-Ad; $r.Json = Json $r.Daten; $r }
function Namen($Liste) { "$($Liste.Anzahl): $(@($Liste.Namen) -join ', ')" }
$a = Ad @{}; $d = $a.Daten
Pruefe "AD: gelesen, Einstellungen der Domäne ($($a.Grund))" ($a.Status -eq 'gelesen' -and $d.Domaene -eq 'muster.example' -and $d.KrbtgtTage -eq 912 -and $d.Computerkontingent -eq 10 -and $d.Mindestlaenge -eq 7 -and $d.GastAktiv -eq $false)
Pruefe 'AD: Gruppen im Kreis beenden den Lauf nicht, Mitglied über die primäre Gruppe zählt, Verteilerliste nicht' ((Namen $d.Gruppen.DomaenenAdmins) -eq '4: a.beispiel.adm, b.beispiel (deaktiviert), g.beispiel, p.beispiel')
Pruefe 'AD: Mitglied aus anderer Domäne trägt deren Namen' ((Namen $d.Gruppen.OrganisationsAdmins) -eq '1: ANDERE\q.beispiel')
Pruefe 'AD: Schema-Admins mit dem eingebauten Konto' ((Namen $d.Gruppen.SchemaAdmins) -eq '1: Chefkonto')
Pruefe 'AD: Konto in zwei Operatorengruppen steht einmal da' ((Namen $d.Gruppen.Operatoren) -eq '1: svc-sicherung (Server-Operatoren, Sicherungs-Operatoren)')
Pruefe 'AD: Domänencontroller zählen nicht bei Delegierung' ((Namen $d.Konten.Delegierung) -eq '1: svc-web')
Pruefe 'AD: Vorauthentifizierung und Kennwort' ((Namen $d.Konten.OhneVorauthentifizierung) -eq '1: d.beispiel' -and (Namen $d.Konten.OhneSicheresKennwort) -eq '2: e.beispiel, f.beispiel')
Pruefe 'AD: Dienstprinzipalname nur bei aktiven Konten mit hohen Rechten' ((Namen $d.Konten.Spn) -eq '1: a.beispiel.adm')
Pruefe 'AD: Mitglied von Protected Users ist nicht delegierbar' ((Namen $d.Konten.Delegierbar) -eq '3: a.beispiel.adm, ANDERE\q.beispiel, Chefkonto')
Pruefe 'AD: 103 Tage ohne Anmeldung nicht gemeldet, 105 schon; neu angelegte nicht' ((Namen $d.Konten.Unbenutzt) -eq '2: nie-alt, tage105')
Pruefe 'AD: Kennwort in Richtlinien, leerer Wert zählt nicht' ((Namen $d.Richtlinien.Kennwort) -eq '2: Laufwerke 1, Laufwerke 3')
Pruefe 'AD: Namen nur von betroffenen Konten, sonst keine Angaben zu Personen' ($a.Json -notmatch 'unbeteiligt|GEHEIM|S-1-5|tage103|Gast"' -and $a.Json -match '"Namen":\["Chefkonto"\]')
Pruefe 'AD: Leere Liste bleibt eine Liste' ((Json (Ad @{ AdOhneFeld = 'serviceprincipalname' }).Daten.Konten.Spn) -eq '{"Anzahl":0,"Namen":[]}')
$such = @(Get-Suchen)
Pruefe 'AD: verlangt nie Anzeigename eines Kontos, Adresse oder Kennwort' ($such.Count -gt 20 -and @($such | Where-Object { $_ -match 'mail|description|telephone|unixUserPassword|unicodePwd|ms-Mcs|laps' -or ($_ -match 'displayname' -and $_ -notmatch 'groupPolicyContainer') }).Count -eq 0)
$a = Ad @{ AdEbene = 5 }
Pruefe 'AD: Protected Users schützt erst ab Funktionsebene 2012 R2' ($a.Daten.Konten.Delegierbar.Anzahl -eq 4)
$a = Ad @{ AdStueck = 2 }
Pruefe 'AD: grosse Gruppe wird in Stücken gelesen' ($a.Status -eq 'gelesen' -and $a.Daten.Gruppen.DomaenenAdmins.Anzahl -eq 4)
$a = Ad @{ AdStamm = $true }
Pruefe "AD: Stammdomäne nicht erreichbar → nur diese Gruppen nicht lesbar ($($a.Grund))" ($a.Status -eq 'teilweise' -and @($a.NichtLesbar) -contains 'Gruppen/OrganisationsAdmins' -and @($a.NichtLesbar) -contains 'Gruppen/SchemaAdmins' -and @($a.NichtLesbar).Count -eq 2 -and $a.Daten.Gruppen.DomaenenAdmins.Anzahl -eq 4 -and -not (Hat $a.Daten.Gruppen 'SchemaAdmins'))
$a = Ad @{ AdWurzel = 7 }
Pruefe "AD: Protected Users der Stammdomäne schützt deren Konten ($($a.Grund))" ($a.Status -eq 'gelesen' -and (Namen $a.Daten.Gruppen.OrganisationsAdmins) -eq '2: WURZEL\r.beispiel, WURZEL\s.beispiel' -and @($a.Daten.Konten.Delegierbar.Namen) -contains 'WURZEL\r.beispiel' -and @($a.Daten.Konten.Delegierbar.Namen) -notcontains 'WURZEL\s.beispiel')
$a = Ad @{ AdWurzel = 5 }
Pruefe 'AD: unter 2012 R2 schützt Protected Users der Stammdomäne nicht' (@($a.Daten.Konten.Delegierbar.Namen) -contains 'WURZEL\s.beispiel')
$a = Ad @{ AdWurzel = 'ohne' }
Pruefe "AD: Funktionsebene der Stammdomäne nicht lesbar → Lücke genannt ($($a.Grund))" ($a.Status -eq 'teilweise' -and $a.Grund -match 'Delegierbare Konten')
$a = Ad @{ AdEinmalWeg = 'Team Drei' }
Pruefe "AD: eine Gruppe, die einmal nicht antwortet, gilt später nicht als leer ($($a.Grund))" ($a.Status -eq 'teilweise' -and $a.Grund -match 'Domänen-Admins' -and (Namen $a.Daten.Gruppen.Operatoren) -eq '2: svc-sicherung (Server-Operatoren, Sicherungs-Operatoren), svc-web (Server-Operatoren)')
$a = Ad @{ AdMitgliedWeg = $true }
Pruefe "AD: nicht lesbares Mitglied: Fund bleibt, null Konten gelten nicht als in Ordnung ($($a.Grund))" ($a.Status -eq 'teilweise' -and $a.Daten.Gruppen.OrganisationsAdmins.Anzahl -eq 1 -and @($a.NichtLesbar) -notcontains 'Gruppen/OrganisationsAdmins' -and $a.Daten.Gruppen.Operatoren.Anzahl -eq 1 -and $a.Grund -match 'mindestens' -and $a.Grund -notmatch 'GEHEIM|beispiel')
$a = Ad @{ AdOhneFeld = 'useraccountcontrol' }
Pruefe "AD: Merkmale der Konten verborgen → nicht lesbar statt null Konten ($($a.Grund))" ($a.Status -eq 'teilweise' -and @('Konten/Delegierung', 'Konten/OhneVorauthentifizierung', 'Konten/OhneSicheresKennwort', 'Konten/Unbenutzt', 'Konten/Spn', 'Konten/Delegierbar', 'GastAktiv' | Where-Object { @($a.NichtLesbar) -notcontains $_ }).Count -eq 0)
$a = Ad @{ AdOhneFeld = 'lastlogontimestamp' }
Pruefe 'AD: letzte Anmeldung verborgen → Unbenutzt nicht lesbar' (@($a.NichtLesbar) -contains 'Konten/Unbenutzt' -and -not (Hat $a.Daten.Konten 'Unbenutzt'))
$a = Ad @{ AdIntervall = 0 }
Pruefe 'AD: letzte Anmeldung wird nicht nachgeführt → Unbenutzt nicht lesbar' (@($a.NichtLesbar) -contains 'Konten/Unbenutzt')
$a = Ad @{ AdIntervall = 5 }
Pruefe 'AD: kürzeres Intervall gilt' ((Namen $a.Daten.Konten.Unbenutzt) -eq '3: nie-alt, tage103, tage105')
$a = Ad @{ AdNull = $true }
Pruefe 'AD: der Wert 0 ist gelesen, nicht «fehlt»' ($a.Status -eq 'gelesen' -and $a.Daten.Computerkontingent -eq 0 -and $a.Daten.Mindestlaenge -eq 0)
$a = Ad @{ AdGast = $true }
Pruefe 'AD: aktiver Gast' ($a.Daten.GastAktiv -eq $true)
$a = Ad @{ AdViele = 700 }
Pruefe 'AD: 702 unbenutzte Konten → volle Anzahl, 500 Namen' ($a.Daten.Konten.Unbenutzt.Anzahl -eq 702 -and @($a.Daten.Konten.Unbenutzt.Namen).Count -eq 500)
$a = Ad @{ AdRichtlinieFehlt = $true }
Pruefe 'AD: Ordner ohne Richtlinie' ((Namen $a.Daten.Richtlinien.Kennwort) -eq '2: Laufwerke 1, Ordner ohne Richtlinie')
$a = Ad @{ SysvolGesperrt = $true }; $b = Ad @{ SysvolLuecke = $true }
Pruefe "AD: SYSVOL nicht oder nur teilweise lesbar ($($b.Grund))" (@($a.NichtLesbar) -contains 'Richtlinien/Kennwort' -and $a.Status -eq 'teilweise' -and $b.Status -eq 'teilweise' -and $b.Daten.Richtlinien.Kennwort.Anzahl -eq 2 -and $b.Grund -match 'SYSVOL')
$alt = $script:MaxKonten; $script:MaxKonten = 2; $a = Ad @{}; $script:MaxKonten = $alt
Pruefe 'AD: Grenze der Mitglieder ergibt einen Mindestwert mit Grund' ($a.Status -eq 'teilweise' -and $a.Grund -match 'mindestens')
foreach ($l in 'AdWeg', 'AdOhneDomaene') { $a = Ad @{ $l = $true }; Pruefe "AD: ohne Verzeichnis nicht gelesen, mit Grund ($l)" ($a.Status -eq 'nicht gelesen' -and $a.Grund -match 'Konto der Domäne' -and $a.Grund -notmatch 'GEHEIM') }
$script:Melder = { $script:Meldungen++; $script:Meldungen -ge 2 }; $script:Meldungen = 0; $script:Abbruch = $false
$a = Ad @{}; $script:Melder = $null; $script:Abbruch = $false
Pruefe 'AD: Abbruch wirkt auch mitten in den Gruppen' ($a.Status -eq 'nicht gelesen' -and $a.Grund -eq 'Abgebrochen' -and $script:Meldungen -lt 4)
Pruefe 'AD: SID aus Bytes' ((Get-Sidtext (Get-Sidbytes 'S-1-5-21-4294967295-2-3-512')) -eq 'S-1-5-21-4294967295-2-3-512')

# --- Server und Worker vorschlagen ---
function Suche([hashtable]$Lage, [string]$Controller) { Set-Lage $Lage; $null = Get-Anfragen; $null = Get-Suchen; $r = Find-Systeme @{ DeliveryController = $Controller }; $r.Namen = @($r.Systeme | ForEach-Object { $_.Name }) -join ','; $r }
function Hinweis($R, [string]$Name) { @($R.Systeme | Where-Object { $_.Name -eq $Name })[0].Hinweis }
$v = Suche @{ AdServer = $true } ''; $such = @(Get-Suchen)
Pruefe "Vorschläge: aktive Server der Domäne, ohne den eigenen ($($v.Namen))" ($v.Namen -eq 'ALT103,ALT105,CTX-W002,DC02,FILES01,NAME01,NEU01,OHNE01,PC-HANS,RODC01' -and $v.Gruende.Count -eq 0 -and $v.Arbeitsplaetze -eq 0)
Pruefe 'Vorschläge: Suche verlangt aktives Konto und Windows Server, nur nötige Felder' ($such.Count -eq 1 -and $such[0] -match 'operatingSystem=\*Server\*' -and $such[0] -match '803:=2' -and $such[0] -notmatch 'mail|description|member')
Pruefe 'Vorschläge: Domänencontroller und schreibgeschützte mit Hinweis' ((Hinweis $v 'DC02') -eq 'Domänencontroller, braucht hohe Rechte' -and (Hinweis $v 'RODC01') -eq 'Domänencontroller, braucht hohe Rechte' -and -not (Hinweis $v 'FILES01'))
Pruefe 'Vorschläge: 105 Tage ohne Anmeldung vermutlich ausser Betrieb, 103 Tage und ohne Angabe nicht' ((Hinweis $v 'ALT105') -eq 'vermutlich ausser Betrieb' -and -not (Hinweis $v 'ALT103') -and -not (Hinweis $v 'NEU01'))
$f = @($v.Systeme | Where-Object { $_.Name -eq 'FILES01' })[0]
Pruefe 'Vorschläge: Rolle, Betriebssystem und Adresse' ($f.Rolle -eq 'Server' -and $f.System -eq 'Windows Server 2022 Standard' -and $f.Adresse -eq 'files01.geheim.test' -and -not $f.Gruppe)
Pruefe 'Vorschläge: Name ausserhalb der eigenen Domäne oder ohne DNS wird kurz angesprochen' ((@($v.Systeme | Where-Object { $_.Name -in 'NAME01', 'OHNE01' } | ForEach-Object { $_.Adresse }) -join ',') -eq 'NAME01,OHNE01')
if (-not $Eingeschraenkt) {
    $v = Suche @{ AdServer = $true; Citrix = @{ Persoenlich = $true } } 'ddc01.geheim.test'; $c = @($v.Systeme)[0]
    Pruefe "Vorschläge: Worker aus Citrix und AD steht einmal, zuerst, mit Gruppe und Betriebssystem ($($v.Namen))" ($v.Namen -match '^CTX-W002,ALT103' -and $v.Namen -notmatch ',CTX-W00' -and $c.Rolle -eq 'Worker' -and $c.Gruppe -eq 'Büro Standard' -and $c.System -eq 'Windows Server 2019 Standard')
    Pruefe 'Vorschläge: persönliche Arbeitsplätze nur gezählt, auch wenn das AD sie nennt' ($v.Arbeitsplaetze -eq 2 -and $v.Namen -notmatch 'HANS' -and (Json $v) -notmatch 'hans')
    Pruefe 'Vorschläge: Citrix wird nur nach Gruppen und Maschinen gefragt' (@(Get-Anfragen | Where-Object { $_ -notmatch 'metadata|DesktopGroups\?|Machines\?' }).Count -eq 0)
    $v = Suche @{ AdWeg = $true; Citrix = @{ Persoenlich = $true } } 'ddc01'
    Pruefe 'Vorschläge: AD antwortet nicht, Citrix schon' ($v.Namen -eq 'CTX-W002' -and $v.Gruende.Count -eq 1 -and $v.Gruende[0] -match '^Active Directory' -and $v.Arbeitsplaetze -eq 2 -and @(Get-Anfragen | Where-Object { $_ -match 'DnsName' }).Count -eq 1)
    $v = Suche @{ AdServer = $true; Citrix = @{ Status = 401; Bei = '.' } } 'ddc01'
    Pruefe 'Vorschläge: Citrix antwortet nicht, AD schon' ($v.Namen -match 'FILES01' -and ($v.Gruende -join '|') -eq 'Citrix: Leserolle in Citrix fehlt')
    $v = Suche @{ AdOhneDomaene = $true; Citrix = @{ OhneFeld = 'SessionSupport' } } 'ddc01'
    Pruefe 'Vorschläge: beide fehlen, leere Liste mit zwei Gründen' (@($v.Systeme).Count -eq 0 -and $v.Gruende.Count -eq 2 -and $v.Gruende[1] -match 'mehrere Sitzungen')
    $v = Suche @{ AdServer = $true } 'kunde.cloud.com'
    Pruefe 'Vorschläge: Citrix Cloud wird nicht gefragt' ($v.Gruende.Count -eq 1 -and $v.Gruende[0] -match 'Citrix Cloud' -and @(Get-Anfragen).Count -eq 0)
}
Set-Lage

# --- Anmeldung aus den Gruppenrichtlinien ---
Set-Lage; $a = Read-Anmeldung 14; $j = Json $a.Daten
Pruefe 'Anmeldung: Dauer aus 8001, Erweiterungen nur von Anmeldungen' ($a.Status -eq 'gelesen' -and $a.Daten.Anzahl -eq 3 -and $a.Daten.MedianMs -eq 20000 -and $a.Daten.TageGelesen -eq 14 -and @($a.Daten.Erweiterungen).Count -eq 1 -and $a.Daten.Erweiterungen[0].Name -eq 'Ordnerumleitung' -and $a.Daten.Erweiterungen[0].MedianMs -eq 2000)
Pruefe 'Anmeldung: nur Dauer und Name der Erweiterung, kein Benutzer' ($j -notmatch 'erika|GEHEIM|S-1-|25537BA6')
Set-Lage @{ Gesperrt = @('Microsoft-Windows-GroupPolicy/Operational') }; $a = Read-Anmeldung 14
Pruefe 'Anmeldung: fehlendes Recht heisst nicht gelesen' ($a.Status -eq 'nicht gelesen' -and $a.Grund)
Set-Lage @{ LeeresLog = @('Microsoft-Windows-GroupPolicy/Operational') }; $a = Read-Anmeldung 14
Pruefe 'Anmeldung: keine Anmeldung ist keine Dauer null' ($a.Status -eq 'teilweise' -and $null -eq $a.Daten.MedianMs -and $a.Grund -match 'Keine Anmeldung')
Set-Lage

# --- Entra ID ---
# Der Lauf braucht nur Zielordner und Modus
function Mandant([hashtable]$Graph, [scriptblock]$Fortschritt) {
    Set-Lage @{ Graph = $Graph }; $null = Get-Graphrufe; $ziel = New-Testordner
    $r = Start-Lesen @{ Modus = 'EntraId'; Tage = 14; Worker = @(); Zielordner = $ziel } $Fortschritt
    $r.Rufe = @(Get-Graphrufe); $r.Dateien = @(Get-ChildItem -LiteralPath $ziel); $r.Entra = @($r.Bereiche | Where-Object { $_.Bereich -eq 'entra' })[0]; $r.Rollen = @($r.Bereiche | Where-Object { $_.Bereich -eq 'entra-rollen' })[0]
    if ($r.Testbericht) { $r.Text = Get-Content -LiteralPath $r.Testbericht -Raw -Encoding UTF8 }
    if ($r.Zip) { $r.Aus = New-Testordner; Expand-Archive -LiteralPath $r.Zip -DestinationPath $r.Aus -Force
        $r.Alles = @(Get-ChildItem -LiteralPath $r.Aus -Recurse -File | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw -Encoding UTF8 }) -join "`n" }
    $r
}
$m = Mandant @{}; $abfragen = @($m.Rufe | Where-Object { $_ -notmatch '^(Modul|Anmelden|Abmelden)' })
Pruefe 'Entra: Anmeldung ohne -Scopes, nur für diesen Prozess, genau einmal' (@($m.Rufe -match '^Anmelden').Count -eq 1 -and $m.Rufe -contains 'Anmelden Process True')
Pruefe 'Entra: nur GET an acht Adressen, alle relativ' ($abfragen.Count -eq 8 -and @($abfragen -notmatch '^GET /v1\.0/(policies/|identity/|roleManagement/|applications\?)').Count -eq 0)
Pruefe 'Entra: Abmeldung nach Erfolg' ($m.Rufe[-1] -eq 'Abmelden')
$x = Mandant @{ Rechte = @('User.Read') }
Pruefe 'Entra: fehlendes Recht → nicht gelesen, keine Abfrage gestellt' ($x.Entra.Status -eq 'nicht gelesen' -and $x.Entra.Grund -match 'Policy\.Read\.All' -and $x.Rollen.Grund -match 'RoleManagement\.Read\.Directory' -and @($x.Rufe -match '^GET').Count -eq 0 -and $x.Rufe[-1] -eq 'Abmelden' -and $x.Text -match 'Vermutlich nötig: .*Globaler Leser')
$x = Mandant @{ Rechte = @('RoleManagement.Read.Directory') }
Pruefe 'Entra: ein fehlendes Recht lässt den anderen Bereich stehen' ($x.Entra.Status -eq 'nicht gelesen' -and $x.Rollen.Status -ne 'nicht gelesen')
$x = Mandant @{} { param($Bereich, $Text, $Ergebnis) $Bereich -eq 'entra' -and $Ergebnis }
Pruefe 'Entra: Abmeldung nach Abbruch, kein ZIP' ($x.Abgebrochen -and $x.Dateien.Count -eq 0 -and $x.Rufe[-1] -eq 'Abmelden')
$x = Mandant @{} { param($Bereich, $Text, $Ergebnis) $Text -match 'Anmeldung' }
Pruefe 'Entra: Abbruch bei der Anmeldung stellt keine Abfrage' ($x.Abgebrochen -and @($x.Rufe -match '^GET').Count -eq 0 -and $x.Dateien.Count -eq 0)
$x = Mandant @{ Status = @{ 'policies' = 500; 'role' = 500 } }
Pruefe 'Entra: Abmeldung nach Fehlern, Grund ohne Namen' ($x.Rufe[-1] -eq 'Abmelden' -and $x.Rollen.Status -eq 'nicht gelesen' -and "$($x.Rollen.Grund)$($x.Text)" -match 'Fehler 500' -and $x.Text -notmatch 'erika|geheim')
foreach ($u in 'https://fremd.example/v1.0/x', 'https://graph.microsoft.com.fremd.example/v1.0/x', 'https://graph.microsoft.com/beta/x', 'http://graph.microsoft.com/v1.0/x') {
    $x = Mandant @{ Fremd = $u }
    Pruefe "Entra: Folgeseite auf fremdem Host → bricht ab ($u)" ($x.Rollen.Status -eq 'nicht gelesen' -and $x.Rollen.Grund -match 'Folgeseite' -and @($x.Rufe -match 'fremd|beta|http').Count -eq 0)
}
$x = Mandant @{ Fremd = 'https://graph.microsoft.com/v1.0/roleManagement/directory/roleAssignments?$expand=principal' }
Pruefe 'Entra: höchstens 100 Seiten' ($x.Rollen.Status -eq 'nicht gelesen' -and $x.Rollen.Grund -match '100 Seiten' -and @($x.Rufe -match 'roleAssignments').Count -eq 100)
Set-Lage @{ ModulFehlt = $true; Graph = @{} }; $null = Get-Graphrufe
$x = Start-Lesen @{ Modus = 'EntraId'; Tage = 14; Worker = @(); Zielordner = (New-Testordner) } $null; $r = @(Get-Graphrufe)
Pruefe 'Entra: Modul fehlt → nicht gelesen, nichts installiert' (($x.Bereiche | ForEach-Object { $_.Grund }) -match 'Microsoft\.Graph\.Authentication.*fehlt' -and @($r | Where-Object { $_ -ne 'Modul' }).Count -eq 0)
$x = Mandant @{ Abgebrochen = $true }
Pruefe 'Entra: Anmeldung abgebrochen → nicht gelesen, nur einmal gefragt' ($x.Entra.Status -eq 'nicht gelesen' -and $x.Entra.Grund -match 'Anmeldung.*Genehmigung.*Zustimmung' -and $x.Rollen.Status -eq 'nicht gelesen' -and @($x.Rufe -match '^Anmelden').Count -eq 1)

$d = $m.Entra.Daten; $p = $d.Richtlinien
Pruefe 'Entra: Einstellungen des Mandanten' ($m.Entra.Status -eq 'gelesen' -and $d.MandantId -match '^1111' -and $d.Modul -eq '2.30.0' -and $d.Sicherheitsstandards -eq $false -and $d.Sms -eq $true -and $d.Anruf -eq $false -and $d.AppsRegistrieren -eq $true -and $d.MandantenErstellen -eq $false -and $d.Einladen -eq 'everyone' -and $d.Gastrolle -match '^10dae51f' -and @($d.Zustimmung).Count -eq 1)
Pruefe 'Entra: Richtlinie mit Ausnahmen als Zahl' ($p.Count -eq 3 -and $p[0].Alle -and $p[0].OhneBenutzer -eq 2 -and $p[0].OhneGruppen -eq 1 -and $p[0].OhneGaeste -and $p[0].OhneRollen.Count -eq 1 -and $p[0].AlleAnwendungen -and $p[0].OhneAnwendungen -eq 0 -and $p[0].Bedingungen.Count -eq 0 -and $p[0].Verlangt[0] -eq 'mfa' -and $p[0].Zustand -eq 'enabled')
Pruefe 'Entra: Verfahren einzeln, auch das zweite' (($p[1].Verfahren -join '|') -eq 'deviceCodeFlow|authenticationTransfer' -and $p[1].Verlangt[0] -eq 'block')
Pruefe 'Entra: unbekannte Art einer Bedingung heisst «Andere»' ((@($p[2].Bedingungen | Sort-Object) -join ',') -eq 'Andere,Geräte,Orte,Risiko')
Pruefe 'Entra: Stärke, Nutzungsbedingungen, einzelne Benutzer und Gäste' ($p[2].Staerke -and $p[2].Verlangt -contains 'termsOfUse' -and $p[2].Verknuepfung -eq 'AND' -and -not $p[2].Alle -and $p[2].Benutzer -eq 1 -and $p[2].Gaeste -and $p[2].Rollen.Count -eq 1)
Pruefe 'Entra: Kennung eines ausgenommenen Benutzers fehlt im ZIP' ($m.Alles -notmatch '77777777|88888888|66666666-0000' -and $m.Alles -notmatch 'hans')

Pruefe 'Entra: Phishing-resistent nur mit einer Stärke, die nichts anderes zulässt' ($p[2].Resistent -eq $true -and $p[0].Resistent -eq $false)
$stand = foreach ($s in @{ id = '00000000-0000-0000-0000-000000000004'; requirementsSatisfied = 'mfa' }, @{ id = 'x'; requirementsSatisfied = 'mfa'; allowedCombinations = @('fido2', 'password,softwareOath') }, @{ id = 'x'; requirementsSatisfied = 'mfa' }) { $w = (Mandant @{ Staerke = $s }).Entra.Daten.Richtlinien[2].Resistent; if ($null -eq $w) { 'offen' } else { "$w" } }
Pruefe 'Entra: eingebaute Stärke, gemischte Stärke und Stärke ohne Angabe' (($stand -join ',') -eq 'True,False,offen')
$g = @($m.Bereiche | Where-Object { $_.Bereich -eq 'entra-anwendungen' })[0]
Pruefe 'Entra: Anwendungen nur mit gültigem Geheimnis oder Zertifikat, ohne Schlüssel und Hinweis' ($g.Status -eq 'gelesen' -and $g.Daten.Gezaehlt -eq 4 -and (@($g.Daten.Anwendungen | ForEach-Object { "$($_.Name) $($_.Geheimnisse) $($_.ZertifikatTage)" }) -join '|') -eq 'Beispiel-Lohn 1 |Beispiel-Portal 0 730' -and $m.Alles -notmatch 'GEH"|hint|keyId')
$x = Mandant @{ Rechte = @('Policy.Read.All', 'RoleManagement.Read.Directory') }; $g = @($x.Bereiche | Where-Object { $_.Bereich -eq 'entra-anwendungen' })[0]
Pruefe 'Entra: ohne das freiwillige Recht bleibt alles andere gelesen' ($g.Status -eq 'nicht gelesen' -and $g.Grund -eq 'Die Zustimmung zum Recht «Application.Read.All» fehlt. Dieses Recht ist freiwillig' -and $x.Entra.Status -eq 'gelesen' -and @($x.Rufe -match 'applications').Count -eq 0)

$z = $m.Rollen.Daten.Zuweisungen
Pruefe 'Entra: Rolleninhaber, auch abrufbar heisst nicht dauerhaft, nur die hohen Rollen' ($m.Rollen.Daten.AbrufbareGelesen -and $z.Count -eq 9 -and @($z | Where-Object { $_.Name -like 'a.beispiel*' }).Count -eq 1 -and @($z | Where-Object { $_.Name -like 'a.beispiel*' })[0].Abrufbar -and -not @($z | Where-Object { $_.Name -like 'notfall1*' })[0].Abrufbar -and @($z | Where-Object { $_.Name -like 'd.abruf*' })[0].Abrufbar)
Pruefe 'Entra: Art, Gast, Verwaltungseinheit' ((@($z | ForEach-Object { $_.Art } | Sort-Object -Unique) -join ',') -eq 'Anwendung,Benutzer,Gruppe' -and @($z | Where-Object { $_.Gast }).Count -eq 1 -and @($z | Where-Object { -not $_.Mandantweit }).Count -eq 1)
$n = @($z | Where-Object { $_.Name -like 'notfall1*' })[0]
Pruefe 'Entra: nie synchronisiertes Konto ist sicher nicht synchronisiert' ($n.Synchronisiert -eq $false -and $null -ne $n.Synchronisiert -and $n.Aktiv -eq $true)
$u = @($z | Where-Object { $_.Rolle -match '^729827e3' -and $null -eq $_.Aktiv })
Pruefe 'Entra: Konto ohne lesbare Angaben → null, nicht false' ($u.Count -eq 1 -and $null -eq $u[0].Gast -and $null -eq $u[0].Synchronisiert -and $m.Rollen.Status -eq 'teilweise' -and $m.Rollen.Grund -match '1 Konto')
Pruefe 'Entra: Name nur von betroffenen Konten, kein Anzeigename' ($m.Alles -notmatch 'erika|geheim(?!nisse)|z\.leser|v\.einheit|u\.unauffaellig' -and $m.Alles -match 'notfall1@muster\.example' -and $m.Alles -match 'g\.gast_fremd')
Pruefe 'Entra: kein Kontoname in Testbericht und Protokoll' ($m.Text -notmatch '@|beispiel|notfall|11111111|Mehrstufig' -and (@(Get-ChildItem -LiteralPath $m.Aus -Recurse -File | Where-Object { (Get-Content -LiteralPath $_.FullName -Raw -Encoding UTF8) -match 'notfall1' } | ForEach-Object { $_.Name }) -join ',') -eq 'entra-rollen.json')
Pruefe 'Entra: System heisst Mandant, Dateiname nennt den Modus' ((@($m.Bereiche | ForEach-Object { $_.System } | Sort-Object -Unique) -join ',') -eq 'Mandant' -and (Split-Path $m.Zip -Leaf) -like 'EntraID_*' -and $m.Text -notmatch '\[entfernt\]')
$x = Mandant @{ Status = @{ 'conditionalAccess' = 403 } }
Pruefe 'Entra: eine gescheiterte Abfrage lässt die übrigen stehen' ($x.Entra.Status -eq 'teilweise' -and ($x.Entra.NichtLesbar -join ',') -eq 'Richtlinien' -and $x.Entra.Daten.Sms -eq $true -and $x.Entra.Grund -match 'Bedingter Zugriff: Zugriff verweigert' -and -not (Hat $x.Entra.Daten 'Richtlinien'))
$x = Mandant @{ Status = @{ 'authorizationPolicy' = 403 } }
Pruefe 'Entra: gescheiterte Abfrage mit mehreren Angaben nennt jede' ($x.Entra.NichtLesbar.Count -eq 5 -and $x.Entra.NichtLesbar -contains 'Einladen')
$x = Mandant @{ Status = @{ 'Eligibility' = 400 } }
Pruefe 'Entra: keine abrufbaren Rollen lesbar → AbrufbareGelesen false' ($x.Rollen.Status -eq 'teilweise' -and $x.Rollen.Daten.AbrufbareGelesen -eq $false -and $x.Rollen.Grund -match 'Abrufbare Rollen' -and $x.Rollen.Daten.Zuweisungen.Count -eq 8)
$entrazip = $m.Zip
$altesProfil = $env:USERPROFILE; $env:USERPROFILE = New-Testordner; $satz = Join-Path (New-Item -ItemType Directory -Path (Join-Path $env:USERPROFILE '.mg')).FullName 'mg.authrecord.json'; Set-Content -LiteralPath $satz -Value '{}'
$x = Mandant @{}
Pruefe 'Entra: bestehende Anmeldung von Microsoft Graph bleibt unberührt, Grund genannt' ($x.Entra.Status -eq 'nicht gelesen' -and $x.Entra.Grund -match 'Disconnect-MgGraph' -and @($x.Rufe -match 'Anmelden|Abmelden|^GET').Count -eq 0 -and (Test-Path -LiteralPath $satz))
$env:USERPROFILE = $altesProfil
Pruefe 'Entra: Texte nennen die Datei, die das Modul von Microsoft anlegt' ($script:Anmeldetext -match 'Datei in Ihrem Profil' -and (Get-Content -LiteralPath (Join-Path (Split-Path $skript -Parent) 'LIESMICH.txt') -Raw -Encoding UTF8) -match 'mg\.authrecord\.json')

$alt = $env:COMPUTERNAME, $env:USERDOMAIN; $env:COMPUTERNAME = 'TEST'; $env:USERDOMAIN = 'DEMO'
$t = Get-Testbericht @{ Modus = 'Worker'; Worker = @('Citrix'); Systeme = @() } @(@{ System = 'TEST'; Bereich = 'defender'; Status = 'nicht gelesen'; Grund = 'Test und Citrix in DEMO'; Recht = '' }) $true 1
$env:COMPUTERNAME = $alt[0]; $env:USERDOMAIN = $alt[1]
Pruefe 'Testbericht: auch ein System mit einem gewöhnlichen Wort als Namen bleibt ungenannt' ($t -match 'Grund: \[entfernt\] und \[entfernt\] in \[entfernt\]')

# --- Ganzer Lauf ---
Pruefe 'Systemname: ohne Domäne, gross, Adresse bleibt' ((Get-Systemname 'ctx-w002.geheim.test') -eq 'CTX-W002' -and (Get-Systemname '10.0.0.5') -eq '10.0.0.5')
function Lauf([string]$Modus, [hashtable]$Lage, [string[]]$Worker, [scriptblock]$Fortschritt, [string]$Ziel, [string]$Controller, [string]$Freigabe) {
    Set-Lage $Lage
    if (-not $Ziel) { $Ziel = New-Testordner }
    $r = Start-Lesen @{ Modus = $Modus; Tage = 14; Worker = $Worker; Zielordner = $Ziel; DeliveryController = $Controller; Containerfreigabe = $Freigabe; Gruppenrichtlinien = $true } $Fortschritt
    $r.Ziel = $Ziel; $r.Dateien = @(Get-ChildItem -LiteralPath $Ziel); $r.Alles = ''; $r.Text = ''
    if ($r.Testbericht) { $r.Text = Get-Content -LiteralPath $r.Testbericht -Raw -Encoding UTF8 }
    if ($r.Zip) {
        $r.Aus = New-Testordner; Expand-Archive -LiteralPath $r.Zip -DestinationPath $r.Aus -Force
        $r.Alles = @(Get-ChildItem -LiteralPath $r.Aus -Recurse -File | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw -Encoding UTF8 }) -join "`n"
    }
    $r
}
$null = Get-Graphrufe
$geheim = 'erika|hans\.|GEHEIM|Lohnliste|S-1-5-21-1|RegisteredOwner'

$w = Lauf 'Worker' @{} @('ctx-w002.geheim.test', 'CTX-W002', 'ctx-w001')
Pruefe 'Lauf: genau ein ZIP und ein Testbericht, kein Arbeitsordner' ($w.Dateien.Count -eq 2 -and (Split-Path $w.Zip -Leaf) -match '^CTX-W001_\d{4}-\d\d-\d\d\.zip$' -and (Split-Path $w.Testbericht -Leaf) -match '^Testbericht_\d{4}-\d\d-\d\d\.txt$')
Pruefe 'Lauf: Prüfsumme gehört zum ZIP' ($w.Sha256 -eq (Get-FileHash -LiteralPath $w.Zip).Hash)
Pruefe 'Lauf: doppelte Worker und das eigene System nur einmal' (@($w.Bereiche | Where-Object { $_.Bereich -eq 'ereignis' }).Count -eq 2)
Pruefe 'ZIP ohne Personen, Schlüssel und Dokumentnamen' ($w.Alles -and $w.Alles -notmatch $geheim)
$n = Lauf 'Worker' @{ Heisst = @{ '10.0.0.2' = 'CTX-W002.geheim.test'; '10.0.0.1' = 'ctx-w001.geheim.test' } } @('CTX-W002', '10.0.0.2', '10.0.0.1', '10.0.0.9')
Pruefe 'Lauf: gleicher Worker als Name und als Adresse zählt nur einmal' ((@($n.Bereiche | Where-Object { $_.Bereich -eq 'ereignis' } | ForEach-Object { $_.System }) -join ',') -eq 'CTX-W001,CTX-W002,10.0.0.9')
foreach ($l in 'localhost', '127.0.0.1', 'LOCALHOST.geheim.test') { Pruefe "Auftrag: $l wird abgelehnt" ((Get-Auftragsfehler @{ Zielordner = $w.Ziel; Worker = @($l) }) -match 'dieses System') }
$summen = @(Get-Content -LiteralPath (Join-Path $w.Aus 'pruefsummen.txt') -Encoding UTF8)
$falsch = @($summen | Where-Object { $h, $n = $_ -split '  ', 2; (Get-FileHash -LiteralPath (Join-Path $w.Aus $n)).Hash -ne $h })
Pruefe 'Prüfsummen für alle Dateien und richtig' ($summen.Count -eq @(Get-ChildItem -LiteralPath $w.Aus -Recurse -File).Count - 1 -and $falsch.Count -eq 0)
Pruefe 'Testbericht ohne Namen und Werte' ($w.Text -and $w.Text -notmatch "$geheim|CTX-|OUTLOOK|beispiel|dateiserver|2849|muster")
Pruefe 'Testbericht: Stand, Anzahl, Laufzeit, Sprachmodus, gelesene Tage' ($w.Text -match '(?m)^\[gelesen\] defender: 7 Einträge, \d+ ms' -and $w.Text -match "Sprachmodus: $($ExecutionContext.SessionState.LanguageMode)" -and $w.Text -match 'Application: 14 Tage' -and $w.Text -match 'Execution Policy')
$konto = $env:USERNAME; $env:USERNAME = 'Administrator'
Pruefe 'Testbericht: das Konto «Administrator» verdeckt keine Wörter' ((Get-Testbericht @{ Modus = 'Worker'; Worker = @(); Systeme = @() } @() $true 1) -match 'Als Administrator gestartet: ja')
$env:USERNAME = $konto
$o = New-Testordner; $leer = Get-Resthinweis $o; $null = New-Item -ItemType Directory -Path (Join-Path $o 'Sammler-Arbeit_20261231-101500')
Pruefe 'Rest eines abgebrochenen Laufs wird genannt, nicht gelöscht' (-not $leer -and (Get-Resthinweis $o) -match 'von Hand' -and @(Get-ChildItem -LiteralPath $o).Count -eq 1)
Pruefe 'Testbericht: weitere Worker nur als Nummer' ($w.Text -match '(?m)^\[gelesen\] ereignis, Worker 2:')
$inhalt = Get-Content -LiteralPath $w.Zip -Raw
$z = Lauf 'Worker' @{} @() $null $w.Ziel
Pruefe 'Vorhandenes ZIP wird nicht überschrieben' ($z.Zip -ne $w.Zip -and (Get-Content -LiteralPath $w.Zip -Raw) -eq $inhalt -and $z.Dateien.Count -eq 4)

$o = Lauf 'Worker' @{ Admin = $false; FslogixFehlt = $true; NichtErreichbar = @('CTX-W003') } @('CTX-W002', 'CTX-W003')
Pruefe 'Lücken: Recht genannt, Grund genannt' ($o.Text -match '(?m)^\[teilweise\] defender' -and $o.Text -match 'Vermutlich nötig: Lokaler Administrator' -and $o.Text -match 'FSLogix nicht installiert')
Pruefe 'Ein Worker nicht erreichbar, die übrigen bleiben gelesen' ((@($o.Bereiche | Where-Object { $_.Bereich -eq 'ereignis' } | ForEach-Object { $_.Status }) -join ',') -eq 'gelesen,gelesen,nicht gelesen')

$k = Join-Path (New-Testordner) 'Test[1]'; $null = New-Item -ItemType Directory -Path $k
$l = Start-Lesen @{ Modus = 'Worker'; Tage = 14; Worker = @(); Zielordner = $k }; $aus = New-Testordner; $n = Join-Path $aus 'k.zip'; Copy-Item -LiteralPath $l.Zip -Destination $n; Expand-Archive -LiteralPath $n -DestinationPath $aus
Pruefe 'Zielordner mit eckigen Klammern: ZIP mit Inhalt' ((Test-Path -LiteralPath (Join-Path $aus 'sammler.json')) -and (Test-Path -LiteralPath (Join-Path $aus 'systeme/CTX-W001/defender.json')) -and -not $l.Hinweis)
$echt = ${function:Get-FreierName}
function Get-FreierName([string]$Zielordner, [string]$Name, [datetime]$Zeit, [string]$Endung) { if ($Endung -eq 'txt') { throw 'GEHEIM' }; Join-Path $Zielordner "$Name.$Endung" }
$l = Lauf 'Worker' @{} @()
Pruefe 'Testbericht gescheitert: Ergebnis nennt ZIP, Prüfsumme und Fehler' ((Test-Path -LiteralPath $l.Zip) -and $l.Sha256 -match '^[0-9A-F]{64}$' -and -not $l.Testbericht -and $l.Hinweis -match 'Testbericht' -and $l.Hinweis -notmatch 'GEHEIM')
$b = @{ Modus = 'Worker'; Tage = 14; Worker = @(); Zielordner = (New-Testordner) }; Set-Lage @{ Antworten = @('J') }; $null = Get-Ausgabe; Show-Text $b; $t = Get-Ausgabe
Pruefe 'Testbericht gescheitert: Textmodus zeigt ZIP und Hinweis' ($t -match '\.zip' -and $t -match 'Testbericht liess sich nicht schreiben' -and $t -notmatch 'kein ZIP|ohne Namen und Werte')
Set-Item function:Get-FreierName $echt
$echt = ${function:Remove-Arbeitsordner}
function Remove-Arbeitsordner { throw 'GEHEIM' }
$l = Lauf 'Worker' @{} @()
Pruefe 'Arbeitsordner lässt sich nicht entfernen: ZIP bleibt genannt, Hinweis zum Löschen' ((Test-Path -LiteralPath $l.Zip) -and $l.Hinweis -match 'Sammler-Arbeit_.* von Hand')
Set-Item function:Remove-Arbeitsordner $echt
$melder = { param($Bereich, $Text, $Ergebnis) [bool]$Ergebnis }
$a = Lauf 'Worker' @{} @() $melder
Pruefe 'Abbruch nach dem ersten Bereich: kein ZIP, kein Testbericht, kein Arbeitsordner' ($a.Abgebrochen -and $a.Dateien.Count -eq 0 -and @($a.Bereiche).Count -eq 1)

function Read-Defender { throw 'Unerwartet auf GEHEIM' }
$f = Lauf 'Worker' @{} @()
Pruefe 'Fehler in einem Bereich beendet den Lauf nicht' ($f.Zip -and $f.Text -match '(?m)^\[nicht gelesen\] defender' -and $f.Text -match '(?m)^\[gelesen\] version' -and $f.Text -notmatch 'GEHEIM')

$v = Lauf 'Verwaltungsserver' @{} @() $null '' '' ''
Pruefe 'Leeres Feld: Bereich fehlt in Schritten und Leseliste' ((@($v.Bereiche | ForEach-Object { $_.Bereich }) -join ',') -eq 'gpo,ad' -and (@(Get-Leseliste 'Verwaltungsserver' @{ DeliveryController = ''; Containerfreigabe = '\\a\b'; Gruppenrichtlinien = $true } | ForEach-Object { $_.Bereich }) -join ',') -eq 'gpo,ad,container' -and @(Get-Leseliste 'Verwaltungsserver' @{ DeliveryController = 'a' }).Count -eq 2)
Pruefe 'Gruppenrichtlinien nur auf Wunsch' ((@(Get-Schritte @{ Modus = 'Verwaltungsserver' } | ForEach-Object { $_.Bereich }) -join ',') -eq 'ad' -and (@(Get-Leseliste 'Verwaltungsserver' @{} | ForEach-Object { $_.Bereich }) -join ',') -eq 'ad')
Pruefe 'Verwaltungsserver: ganz ohne Auswahl startet nichts' ((Get-Auftragsfehler @{ Modus = 'Verwaltungsserver'; Zielordner = $w.Ziel; Worker = @(); ActiveDirectory = $false }) -match 'mindestens')
$v = Lauf 'Verwaltungsserver' @{} @() $null '' 'ddc01.geheim.test' '\\files01\fslogix$'
Pruefe 'Testbericht enthält weder Controller noch Freigabe' ($v.Text -match '(?m)^\[\w+( \w+)*\] citrix: ' -and $v.Text -match '\] container: 7 Einträge' -and "$($v.Text)$($v.Alles)" -notmatch 'ddc01|files01|fslogix\$')
Pruefe 'AD: Kontonamen im ZIP nur in ad.json, nie im Testbericht und im Protokoll' ($v.Text -match '(?m)^\[gelesen\] ad: ' -and $v.Text -notmatch 'beispiel|Chefkonto|svc-|muster|Laufwerke' -and
    (@(Get-ChildItem -LiteralPath $v.Aus -Recurse -File | Where-Object { (Get-Content -LiteralPath $_.FullName -Raw -Encoding UTF8) -match 'a\.beispiel\.adm' } | ForEach-Object { $_.Name }) -join ',') -eq 'ad.json')
Pruefe 'Verwaltungsserver: Richtlinien, Active Directory, Citrix und Container, sonst ohne Personen' (@($v.Bereiche).Count -eq 4 -and (Test-Path -LiteralPath (Join-Path $v.Aus 'systeme/CTX-W001/gpo.json')) -and -not (Test-Path -LiteralPath (Join-Path $v.Aus 'systeme/CTX-W001/gpo')) -and $v.Alles -notmatch $geheim)

Pruefe 'Andere Modi rufen das Modul nie auf' (@(Get-Graphrufe).Count -eq 0)
Pruefe 'Auftrag: Zielordner und Namen werden geprüft' ((Get-Auftragsfehler @{ Zielordner = (Join-Path $w.Ziel 'gibtsnicht'); Worker = @() }) -match 'Zielordner' -and (Get-Auftragsfehler @{ Zielordner = $w.Ziel; Worker = @('a b') }) -match 'a b' -and -not (Get-Auftragsfehler @{ Zielordner = $w.Ziel; Worker = @('CTX-W002') }))
function Angabe([string]$C, [string]$F) { Get-Auftragsfehler @{ Modus = 'Verwaltungsserver'; Zielordner = $w.Ziel; Worker = @(); DeliveryController = $C; Containerfreigabe = $F } }
$falsch = @(@('ddc01/x', ''), @('http://ddc01', ''), @('ddc01 x', ''), @('kunde.cloud.com', ''), @('ddc.fremd.example', ''), @('8.8.8.8', ''), @('', 'C:\Profile'), @('', '\\srv'), @('', '\\srv\a"b'), @('', '\\srv\a\..\b')) | Where-Object { -not (Angabe $_[0] $_[1]) }
# Nur im Netz des Kunden: Der Name entscheidet, danach jede Adresse, die DNS dazu nennt
$netz = @(@('10.1.2.3', $true), @('172.16.0.1', $true), @('172.32.0.1', $false), @('192.168.1.5', $true), @('192.169.1.5', $false), @('8.8.8.8', $false), @('fd12:3456::1', $true), @('fe80::1%4', $true), @('2001:db8::1', $false), @('::ffff:8.8.8.8', $false), @('127.0.0.1', $true), @('::1', $true), @('', $false), @('10.1.2', $false), @('10.1.2.3.example.com', $false))
Pruefe 'Netz: nur private Adressen' (@($netz | Where-Object { (Test-PrivateAdresse $_[0]) -ne $_[1] }).Count -eq 0)
$azure = 'konto.file.core.windows.net'
foreach ($n in @('öffentlich', @('20.60.1.2')), @('keine', @()), @('gemischt', @('10.1.2.3', '20.60.1.2'))) {
    Set-Lage @{ Dns = @{ $azure = $n[1] } }; $null = Get-Freigabezugriffe
    Pruefe "Netz: Azure Files, Adresse $($n[0]), wird abgelehnt" ((Angabe '' "\\$azure\profile") -match 'nur über einen privaten Endpunkt.*konto')
    $c = Read-Container "\\$azure\profile"
    Pruefe "Netz: Azure Files, Adresse $($n[0]), vor dem Verbinden nochmals geprüft" ($c.Status -eq 'nicht gelesen' -and $c.Grund -match 'privaten Endpunkt' -and @(Get-Freigabezugriffe).Count -eq 0)
}
Set-Lage @{ Dns = @{ $azure = @('10.1.2.3') } }
Pruefe 'Netz: Azure Files über einen privaten Endpunkt ist erlaubt' (-not (Angabe '' "\\$azure\profile"))
$v6 = @(@(@('10.1.2.3', '2001:db8::1'), $true), @(@('20.60.1.2', 'fd12::1'), $false), @(@('fd12::1', '2001:db8::1'), $false), @(@('fd12::1'), $true), @(@(), $false))
Pruefe 'Öffentliche IPv6-Adresse neben einer privaten IPv4-Adresse: in der eigenen Domäne erlaubt, sonst nicht' (@($v6 | Where-Object { (Test-NurPrivat $_[0] $true) -ne $_[1] }).Count -eq 0 -and -not (Test-NurPrivat $v6[0][0] $false) -and (Test-NurPrivat @('10.1.2.3') $false))
Set-Lage @{ Dns = @{ 'files.fremd-beispiel.test' = @('10.0.0.5', '2001:db8::5'); 'files2.fremd-beispiel.test' = @('10.0.0.5'); 'fs01' = @('10.0.0.5', '2001:db8::5') } }
Pruefe 'Freigabe ausserhalb der eigenen Domäne: jede Adresse muss privat sein' ((Get-Netzfehler 'files.fremd-beispiel.test' 'Freigabe') -match 'zeigt ins Internet' -and (Get-Netzfehler 'files2.fremd-beispiel.test' 'Freigabe') -eq '' -and (Get-Netzfehler 'fs01' 'Freigabe') -eq '')
$kopf = (Get-Content -LiteralPath $skript -Raw -Encoding UTF8) -replace '(?s)^.*?Set-StrictMode -Version 1', ''
Pruefe 'Anderes System: Zwischendatei von PowerShell ist aus, bevor ein Befehl gesucht wird' ($kopf -match "(?s)^\s*\`$ErrorActionPreference = 'Stop'\s+\`$script:Version = '[\d.]+'\s+(#[^\n]*\s+)*if \(\`$Modus -in 'Ziel', 'Vorab'\) \{ \`$env:PSModuleAnalysisCachePath = 'NUL' \}")
Set-Lage @{ Dns = @{ 'v6srv' = @('10.1.2.3', '2001:db8::1') } }; Pruefe 'Server mit öffentlicher IPv6-Adresse wird gelesen' ((Get-Netzfehler 'v6srv' 'Worker') -eq '' -and (Get-Zielhindernis 'v6srv') -eq '')
Set-Lage @{ Dns = @{ 'profile' = @('20.60.1.2'); 'vda09' = @('20.60.1.2'); 'vda08' = @() } }
Pruefe 'Netz: kurzer Name, der ins Internet zeigt, wird abgelehnt' ((Angabe '' '\\profile\x') -match '«profile»' -and (Angabe 'vda09' '') -match '«vda09»')
function Worker([string]$N) { Get-Auftragsfehler @{ Modus = 'Worker'; Zielordner = $w.Ziel; Worker = @($N) } }
Pruefe 'Netz: Worker ausserhalb der eigenen Domäne, mit öffentlicher Adresse oder ohne Antwort' (@('vda.example.com', '8.8.8.8', 'vda09', 'vda08' | Where-Object { -not (Worker $_) }).Count -eq 0)
Pruefe 'Netz: Worker im Netz des Kunden' (@('vda01', 'vda01.geheim.test', '192.168.1.5' | Where-Object { Worker $_ }).Count -eq 0)
$vorher = @(Get-Abfragen).Count; $e = Read-Ereignis 14 'vda09'
Pruefe 'Netz: Worker wird vor dem Verbinden nochmals geprüft' ($e.Status -eq 'nicht gelesen' -and $e.Grund -match 'Netz des Kunden' -and @(Get-Abfragen).Count -eq $vorher)
Set-Lage
Pruefe 'Ungültige Namen werden abgelehnt' (@($falsch).Count -eq 0 -and -not (Angabe 'ddc01.geheim.test' '\\files01\fslogix$\Profile 1') -and -not (Angabe '' ''))

# --- Viele Systeme in einem Lauf ---
Set-Zielskript { param($Modus, $Tage, $Vermutung, $Bereiche) & $skript $Modus $Tage $Vermutung $Bereiche }
function Zentral([hashtable]$Lage, $Systeme, [scriptblock]$Fortschritt, [bool]$Dieser) {
    Set-Lage $Lage; $null = Get-Auftraege; $ziel = New-Testordner
    $a = @{ Modus = 'Verwaltungsserver'; Tage = 7; Worker = @(); Zielordner = $ziel; ActiveDirectory = $false; Systeme = @($Systeme | Where-Object { $_ }); Dieser = $Dieser }
    $r = Start-Lesen $a $Fortschritt; $r.Jobs = Get-Auftraege; $r.Dateien = @(Get-ChildItem -LiteralPath $ziel); $r.Text = ''; $r.Alles = ''
    if ($r.Testbericht) { $r.Text = Get-Content -LiteralPath $r.Testbericht -Raw -Encoding UTF8 }
    if ($r.Zip) {
        $r.Aus = New-Testordner; Expand-Archive -LiteralPath $r.Zip -DestinationPath $r.Aus -Force
        $r.Kopf = Get-Content -LiteralPath (Join-Path $r.Aus 'sammler.json') -Raw -Encoding UTF8 | ConvertFrom-Json; $r.Tabelle = @(Get-Content -LiteralPath (Join-Path $r.Aus 'bereiche.json') -Raw -Encoding UTF8 | ConvertFrom-Json | ForEach-Object { $_ })
        $r.Alles = @(Get-ChildItem -LiteralPath $r.Aus -Recurse -File | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw -Encoding UTF8 }) -join "`n"
    }
    $r
}
function Sys([string]$Name, [string]$Rolle = 'Server', [bool]$Bestaetigt = $true) { @{ Name = $Name; Adresse = $Name; Rolle = $Rolle; Bestaetigt = $Bestaetigt } }
function Zeilen($R, [string]$System) { @($R.Tabelle | Where-Object { $_.System -eq $System }) }
$z = Zentral @{ Ziele = @{ 'CTX-W002' = @{ Vda = $true }; 'CTX-W003' = @{ Fehler = 'NetworkPathNotFound,PSSessionStateBroken' } } } @((Sys 'CTX-W002' 'Worker'), (Sys 'FILES01'), (Sys 'CTX-W003' 'Worker'))
Pruefe 'Zentral: ein ZIP mit Format 2 und Rolle in jeder Zeile' ($z.Dateien.Count -eq 2 -and $z.Kopf.Format -eq 2 -and $z.Kopf.Modus -eq 'Verwaltungsserver' -and $z.Kopf.Tage -eq 7 -and @($z.Tabelle | Where-Object { $_.Rolle -notin 'Worker', 'Server' }).Count -eq 0)
Pruefe 'Zentral: Worker mit elf, Server mit sechs Bereichen und Dateien' (@(Zeilen $z 'CTX-W002').Count -eq 11 -and @(Zeilen $z 'FILES01').Count -eq 6 -and @(Get-ChildItem -LiteralPath (Join-Path $z.Aus 'systeme/CTX-W002') -File).Count -eq $(if ($Eingeschraenkt) { 10 } else { 11 }) -and @(Get-ChildItem -LiteralPath (Join-Path $z.Aus 'systeme/FILES01') -File).Count -eq 6)
$w3 = @(Zeilen $z 'CTX-W003')
Pruefe 'Zentral: ohne Antwort stehen alle Bereiche der Rolle als «nicht gelesen»' ($w3.Count -eq 11 -and @($w3 | Where-Object { $_.Status -eq 'nicht gelesen' -and $_.Rolle -eq 'Worker' -and $_.Grund -eq 'System antwortet gar nicht: ausgeschaltet, oder die Firewall sperrt alles' }).Count -eq 11)
Pruefe 'Zentral: gewählte Tage gelten auf den Zielen' ((Get-Content -LiteralPath (Join-Path $z.Aus 'systeme/CTX-W002/ereignis.json') -Raw -Encoding UTF8 | ConvertFrom-Json).TageGewaehlt -eq 7)
Pruefe 'Zentral: Testbericht nennt Rolle und Nummer, keine Namen' ($z.Text -match '(?m)^\[gelesen\] ereignis, Worker 1: ' -and $z.Text -match '(?m)^\[gelesen\] defender, Server 2: ' -and $z.Text -match 'Application: 7 Tage' -and $z.Text -notmatch "CTX-|FILES|$geheim")
Pruefe 'Zentral: ZIP ohne Personen und Schlüssel' ($z.Alles -notmatch $geheim)
if ($ZipOrdner) { Copy-Item -LiteralPath $z.Zip -Destination (Join-Path $ZipOrdner 'Zentral.zip') }
# Uhrzeit: Ziel gegen den Verwaltungsserver, dieser gegen den Domänencontroller
$script:dcfragen = 0
function Get-Verzeichniszeit { $script:dcfragen++; if (Get-Lage 'DcWeg') { throw 'GEHEIM' }; (Get-Date).ToUniversalTime().AddSeconds([int](Get-Lage 'DcVor')).ToString('yyyyMMddHHmmss') + '.0Z' }
function Measure-Verbindung([string]$Ip, [int]$Port) { Get-Messung "${Ip}:$Port" }
function Uhr($R, [string]$System) { $d = Get-Content -LiteralPath (Join-Path $R.Aus "systeme/$System/zustand.json") -Raw -Encoding UTF8 | ConvertFrom-Json; if ($d.Uhr) { $d.Uhr.AbweichungSekunden } }
$z = Zentral @{ DcVor = 30; Ziele = @{ 'FILES01' = @{ Uhr = 120 }; 'FILES02' = @{ Uhr = 120; Ende = 600 }; 'FILES03' = @{ OhneUhr = $true }; 'FILES04' = @{ OhneEnde = $true } } } @((Sys 'FILES01'), (Sys 'FILES02'), (Sys 'FILES03'), (Sys 'FILES04')) $null $true
Pruefe 'Uhr zentral: Abweichung des Ziels samt jener des Verwaltungsservers, auch wenn die Antwort lange liegt' ((Nahe (Uhr $z 'FILES01') 90) -and (Nahe (Uhr $z 'FILES02') 90))
Pruefe 'Uhr zentral: der eigene Server hat seine eigene Abweichung, gefragt wird einmal' ((Nahe (Uhr $z 'CTX-W001') -30) -and $script:dcfragen -eq 1)
$l = @((Zeilen $z 'FILES03') + (Zeilen $z 'FILES04') | Where-Object { $_.Bereich -eq 'zustand' })
Pruefe 'Uhr zentral: ohne Vergleich eine Lücke mit Grund' ($l.Count -eq 2 -and @($l | Where-Object { $_.Status -eq 'teilweise' -and @($_.NichtLesbar) -contains 'Uhr' -and $_.Grund -eq 'Uhrzeit: liess sich nicht vergleichen' }).Count -eq 2 -and $null -eq (Uhr $z 'FILES03'))
$z = Zentral @{ DcWeg = $true } (Sys 'FILES01'); $l = @(Zeilen $z 'FILES01' | Where-Object { $_.Bereich -eq 'zustand' })[0]
Pruefe 'Uhr zentral: ohne Domänencontroller eine Lücke, der Rest bleibt' ($l.Grund -eq 'Uhrzeit: Domänencontroller antwortet nicht' -and (Get-Content -LiteralPath (Join-Path $z.Aus 'systeme/FILES01/zustand.json') -Raw -Encoding UTF8 | ConvertFrom-Json).ArbeitsspeicherMB -eq 32768)
# Der eigene Server liest auf Wunsch mit, direkt und ohne Verbindung
. $skript   # Read-Defender wieder herstellen
function Get-Verzeichniszeit { (Get-Date).ToUniversalTime().ToString('yyyyMMddHHmmss') + '.0Z' }
function Measure-Verbindung([string]$Ip, [int]$Port) { Get-Messung "${Ip}:$Port" }
. $kontoattrappe
$z = Zentral @{} (Sys 'FILES01') $null $true; $e = @(Zeilen $z 'CTX-W001')
Pruefe 'Dieser Server: Rolle Server mit sechs Bereichen, ohne Verbindung zu sich selbst' ($z.Kopf.Format -eq 3 -and ((@($e | ForEach-Object { "$($_.Rolle) $($_.Bereich)" }) -join ',') -eq 'Server defender,Server version,Server zustand,Server zertifikate,Server absicherung,Server ereignis') -and @(Zeilen $z 'FILES01').Count -eq 6 -and @($z.Jobs.Liste).Count -eq 1 -and @($script:Ziele).Count -eq 2 -and $script:Ziele[0].Stand -eq 'Gelesen')
Pruefe 'Dieser Server: Testbericht ohne Namen' ($z.Text -match '(?m)^\[gelesen\] defender, Server 1: ' -and $z.Text -notmatch "CTX-|FILES|$geheim")
$z = Zentral @{ Vda = $true } @() $null $true; $e = @(Zeilen $z 'CTX-W001')
Pruefe 'Dieser Server: mit Virtual Delivery Agent als Worker, auch ohne andere Systeme' ($e.Count -eq 11 -and @($e | Where-Object { $_.Rolle -ne 'Worker' }).Count -eq 0 -and $z.Alles -notmatch $geheim -and @($z.Jobs.Liste).Count -eq 0 -and (Get-Content -LiteralPath (Join-Path $z.Aus 'systeme/CTX-W001/ereignis.json') -Raw -Encoding UTF8 | ConvertFrom-Json).TageGewaehlt -eq 7)
$z = Zentral @{ Windows = 'Client', 'Enterprise'; Ziele = @{ 'FILES01' = @{ Windows = 'Server', 'ServerStandard' } } } (Sys 'FILES01') $null $true
Pruefe 'Dieser Server: ein persönlicher Arbeitsplatz wird nur gezählt' (@(Zeilen $z 'CTX-W001').Count -eq 0 -and @(Zeilen $z 'FILES01').Count -eq 6 -and $z.Text -match 'Persönliche Arbeitsplätze, nicht gelesen: 1')
$z = Zentral @{ Admin = $false; Ziele = @{ 'ICH' = @{ Heisst = 'CTX-W001' } } } (Sys 'ich') $null $true
Pruefe 'Dieser Server: Lücke nennt das fehlende Recht, zweiter Name zählt nicht' (@($z.Tabelle).Count -eq 6 -and @(Zeilen $z 'CTX-W001')[0].Status -eq 'teilweise' -and $z.Text -match 'Vermutlich nötig: Lokaler Administrator' -and $script:Ziele[1].Stand -eq 'Übersprungen' -and @($script:Ziele | Where-Object { $_.Fehlt }).Count -eq 0)
$z = Zentral @{ Ziele = @{ 'TIPPFEHLER' = @{ Fehler = 'ComputerNotFound,PSSessionStateBroken' } } } (Sys 'TIPPFEHLER' 'Server' $false)
Pruefe 'Zentral: ohne ein gelesenes System kein ZIP, mit Meldung' (-not $z.Zip -and $z.Dateien.Count -eq 0 -and $z.Abgebrochen -and $z.Meldung -match 'Kein System gelesen')
$z = Zentral @{} (Sys 'FILES01') { $true } $true
Pruefe 'Dieser Server: Abbruch schreibt nichts' ($z.Abgebrochen -and $z.Dateien.Count -eq 0)
Set-Lage; $null = Get-Suchen; $ziel = New-Testordner
$z = Start-Lesen @{ Modus = 'Verwaltungsserver'; Tage = 7; Worker = @(); Zielordner = $ziel; Systeme = @(); Dieser = $true; ActiveDirectory = $true } { $false }
Pruefe 'Dieser Server: steht in beiden Rollen im ZIP' (((@($z.Bereiche | ForEach-Object { "$($_.System) $($_.Rolle) $($_.Bereich)" }) -join ',') -eq 'CTX-W001 Server defender,CTX-W001 Server version,CTX-W001 Server zustand,CTX-W001 Server zertifikate,CTX-W001 Server absicherung,CTX-W001 Server ereignis,CTX-W001 Verwaltungsserver ad'))
if ($ZipOrdner) { Copy-Item -LiteralPath $z.Zip -Destination (Join-Path $ZipOrdner 'Dieser.zip') }
$k = Lauf 'Verwaltungsserver' @{} @(); $kopf = Get-Content -LiteralPath (Join-Path $k.Aus 'sammler.json') -Raw -Encoding UTF8; $tab = Get-Content -LiteralPath (Join-Path $k.Aus 'bereiche.json') -Raw -Encoding UTF8
Pruefe 'Ohne andere Systeme bleibt das ZIP bei Format 1, ohne Rolle' (($kopf | ConvertFrom-Json).Format -eq 1 -and $tab -notmatch 'Rolle' -and ((($kopf | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $_.Name }) -join ',') -eq 'Format,Version,Modus,Beginn,Ende,Administrator,Tage')
$gruende = @(@('NetworkPathNotFound', 'System antwortet gar nicht: ausgeschaltet, oder die Firewall sperrt alles'), @('CannotConnect', 'System antwortet gar nicht: ausgeschaltet, oder die Firewall sperrt alles'), @('AccessDenied', 'Zugriff verweigert, Administratorrechte auf diesem System fehlen'), @('ComputerNotFound', 'Name nicht gefunden'),
    @('ServerNotTrusted', 'Anmeldung nicht möglich: Das System gehört nicht zur Domäne, oder Kerberos kennt diesen Namen nicht'))
foreach ($g in $gruende) { $z = Zentral @{ Ziele = @{ 'FILES01' = @{ Fehler = "$($g[0]),PSSessionStateBroken" } } } (Sys 'FILES01'); Pruefe "Zentral: Grund bei $($g[0])" (@(Zeilen $z 'FILES01')[0].Grund -eq $g[1] -and $z.Alles -notmatch 'GEHEIM') }
$null = Get-Pings; $z = Zentral @{ Ping = @('FILES01'); Ziele = @{ 'FILES01' = @{ Fehler = 'CannotConnect,PSSessionStateBroken' } } } (Sys 'FILES01')
Pruefe 'Zentral: antwortet das System auf einen Ping, ist nur WinRM zu' (@(Zeilen $z 'FILES01')[0].Grund -eq 'WinRM antwortet nicht: Das System ist eingeschaltet, Port 5985 ist aber zu' -and (@(Get-Pings) -join ',') -eq 'FILES01')
$z = Zentral @{ Dns = @{ 'boese.geheim.test' = @('8.8.8.8') } } (Sys 'boese.geheim.test')
Pruefe 'Zentral: kein Ping an eine Adresse im Internet' (@(Get-Pings).Count -eq 0 -and @($z.Jobs.Liste).Count -eq 0)
$z = Zentral @{ Ziele = @{ 'FILES01' = @{ Fehler = 'Neuer Fehler GEHEIM' } } } (Sys 'FILES01')
Pruefe "Zentral: unbekannter Fehler ohne Meldungstext ($(@(Zeilen $z 'FILES01')[0].Grund))" (@(Zeilen $z 'FILES01')[0].Grund -match '^Verbindung nicht möglich oder abgebrochen' -and $z.Alles -notmatch 'GEHEIM')
$alt = $script:MaxZielminuten; $script:MaxZielminuten = 0
$z = Zentral @{ Ziele = @{ 'FILES01' = @{ Haengt = $true } } } @((Sys 'FILES01'), (Sys 'PRINT01'))
$script:MaxZielminuten = $alt
Pruefe 'Zentral: hängendes System wird beendet, die anderen laufen weiter' (@(Zeilen $z 'FILES01')[0].Grund -match '^Nach \d+ Minuten abgebrochen$' -and @($z.Jobs.Liste)[0].Gestoppt -and @($z.Jobs.Liste | Where-Object { -not $_.Entfernt }).Count -eq 0 -and $z.Zip)
Pruefe 'Zentral: Frist 15 Minuten, 8 gleichzeitig, höchstens 500' ($script:MaxZielminuten -eq 15 -and $script:MaxGleichzeitig -eq 8 -and $script:MaxSysteme -eq 500)
$z = Zentral @{} @(1..20 | ForEach-Object { Sys "SRV$_" })
Pruefe 'Zentral: 20 Systeme, nie mehr als 8 gleichzeitig' (@($z.Jobs.Liste).Count -eq 20 -and $z.Jobs.Gleichzeitig -eq 8 -and @($z.Tabelle | Where-Object { $_.Status -eq 'gelesen' }).Count -eq 120)
$z = Zentral @{ Dns = @{ 'aussen01' = @('20.60.1.2'); 'weg01' = @() } } @((Sys 'aussen01'), (Sys 'weg01'), (Sys 'FILES01'))
Pruefe 'Zentral: öffentliche Adresse und unbekannter Name werden nie verbunden' (@($z.Jobs.Liste).Count -eq 1 -and @(Zeilen $z 'AUSSEN01')[0].Grund -match 'Internet' -and @(Zeilen $z 'WEG01')[0].Grund -eq 'Name nicht gefunden')
$z = Zentral @{ Ziele = @{ 'PC-HANS' = @{ Windows = 'Client', 'Enterprise' } } } @((Sys 'PC-HANS'), (Sys 'FILES01'))
Pruefe 'Zentral: persönlicher Arbeitsplatz steht nicht im ZIP, der Testbericht nennt nur die Anzahl' ($z.Alles -notmatch 'HANS' -and $z.Text -match '(?m)^Persönliche Arbeitsplätze, nicht gelesen: 1' -and @($z.Tabelle).Count -eq 6)
$aus = @{ Fehler = 'NetworkPathNotFound,PSSessionStateBroken' }
$z = Zentral @{ AdServer = $true; Ziele = @{ 'PC01' = $aus; 'FILES01' = $aus; 'UNBEKANNT' = $aus } } @((Sys 'PC01' 'Server' $false), (Sys 'FILES01' 'Server' $false), (Sys 'UNBEKANNT' 'Server' $false))
Pruefe 'Zentral: von Hand eingetragen und ohne Antwort: nur ein bestätigter Server steht im ZIP' ($z.Alles -notmatch 'PC01|UNBEKANNT' -and @(Zeilen $z 'FILES01').Count -eq 6 -and $z.Text -match 'Ohne Antwort und keinem Server zuzuordnen: 2')
$z = Zentral @{ Ziele = @{ 'CLUSTER' = @{ Heisst = 'FILES01' }; 'ICH' = @{ Heisst = 'CTX-W001' } } } @((Sys 'files01'), (Sys 'FILES01.geheim.test'), (Sys 'cluster'), (Sys 'ich'))
Pruefe 'Zentral: kurzer, voller und zweiter Name zählen einmal, der eigene Server gar nicht' (@($z.Tabelle).Count -eq 6 -and @(Zeilen $z 'FILES01').Count -eq 6 -and @($z.Jobs.Liste).Count -eq 3)
foreach ($n in '{"System":"..\\..\\x","Rolle":"Server","Administrator":true,"Bereiche":[{"Bereich":"version","Status":"gelesen","Inhalt":"{}"}]}', '{"System":"FILES01","Rolle":"Server","Administrator":true,"Bereiche":[{"Bereich":"../x","Status":"gelesen","Inhalt":"{}"}]}', 'kein JSON') {
    $z = Zentral @{ Ziele = @{ 'FILES01' = @{ Antwort = $n } } } (Sys 'FILES01')
    Pruefe "Zentral: unverständliche Antwort wird nicht übernommen ($($n.Length))" (@(Zeilen $z 'FILES01' | Where-Object { $_.Grund -eq 'Antwort nicht verständlich' }).Count -eq 6 -and @(Get-ChildItem -LiteralPath $z.Aus -Recurse -Filter '*x*.json').Count -eq 0)
}
$script:Meldungen = 0
$z = Zentral @{ Ziele = @{ 'SRV1' = @{ Haengt = $true }; 'SRV2' = @{ Haengt = $true } } } @(1..9 | ForEach-Object { Sys "SRV$_" }) { param($Bereich, $Text, $Ergebnis) $script:Meldungen++; $script:Meldungen -ge 3 }
Pruefe 'Zentral: Abbruch beendet jeden offenen Auftrag, kein ZIP, kein Arbeitsordner' ($z.Abgebrochen -and $z.Dateien.Count -eq 0 -and @($z.Jobs.Liste).Count -ge 8 -and @($z.Jobs.Liste | Where-Object { -not $_.Entfernt }).Count -eq 0 -and @($z.Jobs.Liste | Where-Object { $_.Kurz -in 'SRV1', 'SRV2' -and $_.Gestoppt }).Count -eq 2)
function Zielauftrag($Systeme) { Set-Lage; Get-Auftragsfehler @{ Modus = 'Verwaltungsserver'; Zielordner = $w.Ziel; Worker = @(); ActiveDirectory = $false; Systeme = @($Systeme) } }
Pruefe 'Auftrag: nur andere Systeme genügt' (-not (Zielauftrag (Sys 'FILES01')))
Pruefe 'Auftrag: nur dieser Server genügt' (-not (Get-Auftragsfehler @{ Modus = 'Verwaltungsserver'; Zielordner = $w.Ziel; Worker = @(); ActiveDirectory = $false; Systeme = @(); Dieser = $true }))
Pruefe 'Auftrag: IP-Adresse, eigener Server, ungültiger Name und über 500 werden vor dem Start abgelehnt' ((Zielauftrag (Sys '10.0.0.5')) -eq 'Bitte den Namen angeben, keine IP-Adresse: «10.0.0.5».' -and (Zielauftrag (Sys 'ctx-w001.geheim.test')) -match 'dieser Server' -and (Zielauftrag (Sys 'localhost')) -match 'dieser Server' -and
    (Zielauftrag (Sys 'a b')) -match 'kein gültiger Name' -and (Zielauftrag @(1..501 | ForEach-Object { Sys "S$_" })) -match 'höchstens 500')
Set-Lage

# --- Textmodus ---
function Auftrag([string]$Modus) { @{ Modus = $Modus; Tage = 14; Worker = @(); Zielordner = (New-Testordner) } }
function Dateien($A) { @(Get-ChildItem -LiteralPath $A.Zielordner).Count }
. $skript   # Read-Defender wieder herstellen
function Get-Verzeichniszeit { (Get-Date).ToUniversalTime().ToString('yyyyMMddHHmmss') + '.0Z' }
function Measure-Verbindung([string]$Ip, [int]$Port) { Get-Messung "${Ip}:$Port" }
. $kontoattrappe
foreach ($m in 'Worker', 'Verwaltungsserver', 'EntraId') {
    $a = Auftrag $m; $a.DeliveryController = 'ddc01'; $a.Containerfreigabe = '\\files01\fslogix$'; Set-Lage @{ Antworten = $(if ($m -ne 'Verwaltungsserver') { 'n' } else { '', 'j', 'n' }) }; $vorher = @(Get-Abfragen).Count
    Show-Text $a; $t = Get-Ausgabe
    Pruefe "Textmodus ${m}: ohne J wird nichts gelesen und nichts geschrieben" ((Dateien $a) -eq 0 -and @(Get-Abfragen).Count -eq $vorher -and $t -match 'Es wurde nichts gelesen')
    $alle = @(Get-Leseliste $m); $fehlt = @($alle | Where-Object { $t -notmatch [regex]::Escape($_.Beschreibung) -or $t -notmatch [regex]::Escape($_.Quellen[0]) })
    Pruefe "Textmodus ${m}: zeigt die ganze Leseliste vor der Rückfrage" ($alle.Count -ge 1 -and $fehlt.Count -eq 0 -and $t -match 'ändert und installiert nichts')
    if ($m -eq 'EntraId') { Pruefe 'Entra: Textmodus sagt «Internet: nur Abfragen an Microsoft»' ($t -match 'Internet: nur Abfragen an Microsoft' -and $t -notmatch 'Kein Internetzugriff' -and $t -match 'Das wird in Entra ID gelesen' -and $t -match 'Globaler Leser' -and @(Get-Graphrufe).Count -eq 0) }
    else { Pruefe "Textmodus ${m}: sagt weiterhin «Kein Internetzugriff»" ($t -match 'Kein Internetzugriff') }
}
$a = Auftrag ''; Set-Lage @{ Antworten = @('3', 'j'); Graph = @{} }; Show-Text $a; $t = Get-Ausgabe
Pruefe 'Textmodus: 3 liest Entra ID, Satz zur Weitergabe' ($a.Modus -eq 'EntraId' -and (Dateien $a) -eq 2 -and $t -match 'Es enthält Einstellungen des Mandanten und Namen von Konten\.')
$a = Auftrag 'Worker'; Set-Lage @{ Antworten = @('J'); Admin = $false }
Show-Text $a; $t = Get-Ausgabe
Pruefe 'Textmodus mit J: ZIP, Prüfsumme, Lücke mit Grund' ((Dateien $a) -eq 2 -and $t -match 'Teilweise gelesen' -and $t -match 'Ausschlüsse fehlen' -and $t -match '[0-9A-F]{64}' -and $t -match 'Fertig\. 2 Angaben fehlen\.')
$a = Auftrag ''; Set-Lage @{ Antworten = @('2', '', '', '', '', 'j') }
Show-Text $a; $t = Get-Ausgabe
Pruefe 'Textmodus fragt nach beiden, Enter überspringt' ($t -match 'Delivery Controller' -and $t -match 'Freigabe der Container' -and $t -notmatch 'Invoke-WebRequest' -and -not $a.DeliveryController)
$b = Auftrag 'Verwaltungsserver'; Set-Lage @{ Antworten = @(' ddc01 ', '\\files01\fslogix$\', 'nein', '', 'n') }; Show-Text $b; $t2 = Get-Ausgabe
Pruefe 'Textmodus übernimmt beide Angaben' ($b.DeliveryController -eq 'ddc01' -and $b.Containerfreigabe -eq '\\files01\fslogix$' -and $t2 -match 'Invoke-WebRequest')
Pruefe 'Textmodus fragt nach Active Directory, Enter heisst ja' ($t -match 'Active Directory lesen, mit Kontonamen\?' -and $t -match 'LDAP-Suche' -and $t -match 'Namen der auffälligen Konten kommen ins ZIP' -and $t2 -notmatch 'LDAP-Suche' -and $b.ActiveDirectory -eq $false)
Pruefe 'Textmodus fragt nach Gruppenrichtlinien, Enter heisst nein' ($t -match 'Gruppenrichtlinien lesen\?' -and $a.Gruppenrichtlinien -eq $false -and $t -notmatch 'Get-GPOReport')
Pruefe 'Textmodus: Satz zur Weitergabe nennt die Kontonamen' ($t -match 'Es enthält Servernamen, Einstellungen und Namen von Konten\.')
$b = Auftrag 'Verwaltungsserver'; $b.ActiveDirectory = $false; Set-Lage @{ Antworten = @('', '', 'j', 'j') }; $null = Get-Suchen; Show-Text $b; $t2 = Get-Ausgabe
Pruefe 'Abgewählt: keine Frage, kein LDAP, kein Bereich, Satz ohne Kontonamen' ((Dateien $b) -eq 2 -and @(Get-Suchen).Count -eq 0 -and $t2 -notmatch 'Active Directory' -and $t2 -match 'Es enthält Servernamen und Einstellungen\.')
foreach ($ja in $true, $false) {
    $b.ActiveDirectory = $ja; $null = Get-Prozesse; Start-AlsAdministrator $b
    Pruefe "Neustart als Administrator übergibt die Abwahl ($ja)" ((@(Get-Prozesse)[0].Argumente -match ' -OhneActiveDirectory') -ne $ja)
    $b.Gruppenrichtlinien = $ja; Start-AlsAdministrator $b
    Pruefe "Neustart als Administrator übergibt die Wahl der Gruppenrichtlinien ($ja)" ((@(Get-Prozesse)[0].Argumente -match ' -Gruppenrichtlinien') -eq $ja)
}
Pruefe 'Textmodus fragt nach dem Modus' ($a.Modus -eq 'Verwaltungsserver' -and (Dateien $a) -eq 2 -and $t -match 'Fertig\.')
$a = Auftrag 'Worker'; $a.Zielordner = 'Z:\gibtsnicht'; Set-Lage @{ Antworten = @('J') }
Show-Text $a; $t = Get-Ausgabe
Pruefe 'Textmodus: falscher Zielordner wird gemeldet' ($t -match 'Zielordner existiert nicht')
Pruefe 'Liste weiterer Worker auch als ein Text mit Komma' ((@(Get-Workerliste @('CTX-W002,CTX-W003', ' CTX-W004 ')) -join '|') -eq 'CTX-W002|CTX-W003|CTX-W004' -and @(Get-Workerliste @()).Count -eq 0)

# --- Vorab prüfen ---
function Vorab([hashtable]$Lage, $Systeme, [hashtable]$Mehr) {
    Set-Lage $Lage; $null = Get-Auftraege; $null = Get-Pings
    $a = Auftrag 'Verwaltungsserver'; $a.ActiveDirectory = $false; $a.Systeme = @($Systeme | Where-Object { $_ }); foreach ($k in @($Mehr.Keys)) { $a[$k] = $Mehr[$k] }
    $script:Vorab = @(Get-Vorabliste $a); $fertig = Read-Vorab $a { $false }
    @{ Fertig = $fertig; Zeilen = $script:Vorab; Jobs = @((Get-Auftraege).Liste); Dateien = Dateien $a; Auftrag = $a }
}
function Stand($V, [string]$Name) { $z = @($V.Zeilen | Where-Object { $_.Name -eq $Name })[0]; "$($z.Stand)|$($z.Detail)" }
$viele = @((Sys 'CTX-W002' 'Worker'), (Sys 'FILES01'), (Sys 'WINRM01'), (Sys 'RECHT01'), (Sys 'ENG01'), (Sys 'PC-HANS'), (Sys 'boese.geheim.test'))
$ziele = @{ 'CTX-W002' = @{ Vda = $true }; 'FILES01' = @{ Fehler = 'CannotConnect,x' }; 'WINRM01' = @{ Fehler = 'CannotConnect,x' }; 'RECHT01' = @{ Fehler = 'AccessDenied,x' }; 'ENG01' = @{ Antwort = '{"Rolle":"Server","Administrator":true,"Sprachmodus":"ConstrainedLanguage"}' }; 'PC-HANS' = @{ Windows = 'Client', 'Enterprise' } }
$vorher = @(Get-Abfragen).Count
$vp = Vorab @{ Ping = @('WINRM01'); Dns = @{ 'boese.geheim.test' = @('8.8.8.8') }; Ziele = $ziele } $viele @{}
Pruefe "Vorab: Worker bereit, eingeschränkt nur im eingeschränkten Sprachmodus ($(Stand $vp 'CTX-W002'))" ((Stand $vp 'CTX-W002') -like 'Bereit|*')
Pruefe 'Vorab: System antwortet gar nicht' ((Stand $vp 'FILES01') -like 'Geht nicht|Antwortet gar nicht.*')
Pruefe 'Vorab: nur WinRM zu' ((Stand $vp 'WINRM01') -eq 'Geht nicht|Eingeschaltet, aber WinRM antwortet nicht. Port 5985 in der Firewall öffnen lassen.')
Pruefe 'Vorab: Rechte fehlen' ((Stand $vp 'RECHT01') -eq 'Geht nicht|Ihr Konto ist dort nicht Administrator.')
Pruefe 'Vorab: eingeschränkter Sprachmodus dort wird genannt' ((Stand $vp 'ENG01') -like 'Bereit|PowerShell läuft dort eingeschränkt*')
Pruefe 'Vorab: persönlicher Arbeitsplatz ist kein offener Punkt' ((Stand $vp 'PC-HANS') -like 'Übersprungen|*')
Pruefe 'Vorab: keine Verbindung und kein Ping ins Internet' ((Stand $vp 'BOESE') -match 'Internet' -and @($vp.Jobs | Where-Object { $_.Name -like 'boese*' }).Count -eq 0 -and @(Get-Pings) -notcontains 'boese.geheim.test')
Pruefe 'Vorab: schreibt nichts, liest keine Bereiche, räumt Aufträge weg' ($vp.Fertig -and $vp.Dateien -eq 0 -and @(Get-Abfragen).Count -eq $vorher -and @($vp.Jobs | Where-Object { -not $_.Entfernt }).Count -eq 0 -and @($vp.Jobs | Where-Object { $_.Angaben[0] -ne 'Vorab' }).Count -eq 0)
Pruefe 'Vorab: Titel zählt offene Punkte' ((Get-Vorabtitel) -eq 'Vorab geprüft: 4 Punkte sind offen')
$alt = $script:MaxVorabsekunden; $script:MaxVorabsekunden = 0; $vp = Vorab @{ Ping = @('FILES01'); Ziele = @{ 'FILES01' = @{ Haengt = $true } } } (Sys 'FILES01') @{}; $script:MaxVorabsekunden = $alt
Pruefe 'Vorab: nach der Zeitgrenze gestoppt' ((Stand $vp 'FILES01') -like 'Geht nicht|Eingeschaltet, aber keine Antwort innert*' -and $vp.Jobs[0].Gestoppt -and $vp.Jobs[0].Entfernt)
$a = Auftrag 'Verwaltungsserver'; $a.Systeme = @(Sys 'FILES01'); Set-Lage @{ Ziele = @{ 'FILES01' = @{ Haengt = $true } } }; $null = Get-Auftraege; $script:Vorab = @(Get-Vorabliste $a)
$fertig = Read-Vorab $a { @($script:Vorab | Where-Object { $_.Job }).Count -gt 0 }; $j = @((Get-Auftraege).Liste)
Pruefe 'Vorab: Abbruch lässt keinen Auftrag zurück' ($fertig -eq $false -and $j.Count -eq 1 -and $j[0].Gestoppt -and $j[0].Entfernt -and (Dateien $a) -eq 0)
$script:Abbruch = $false
$mehr = @{ Dieser = $true; Containerfreigabe = '\\files01\fslogix$'; Gruppenrichtlinien = $true }
$vp = Vorab @{} @() $mehr
Pruefe 'Vorab: eigener Server, Freigabe und Modul bereit' ((@($vp.Zeilen | ForEach-Object { "$($_.Feld) $($_.Stand)" }) -join ',') -eq 'Dieser Bereit,Freigabe Bereit,Richtlinien Bereit')
$vp = Vorab @{ Admin = $false; FreigabeGesperrt = $true; ModulFehlt = $true } @() $mehr
Pruefe 'Vorab: Rechte, Leserecht und Modul fehlen' ((@($vp.Zeilen | ForEach-Object { "$($_.Feld) $($_.Stand)" }) -join ',') -eq 'Dieser Teilweise,Freigabe Teilweise,Richtlinien Geht nicht')
$vp = Vorab @{} @() @{ ActiveDirectory = $true }
Pruefe "Vorab: Active Directory ($(Stand $vp 'Active Directory'))" ((Stand $vp 'Active Directory') -match '^(Bereit|Geht nicht)\|')
$a = Auftrag 'Verwaltungsserver'; $a.DeliveryController = 'ddc01'; $a.Containerfreigabe = '\\files01\fslogix$'; $a.ActiveDirectory = $false; $a.Vorab = $true; $a.Systeme = @(Sys 'FILES01'); Set-Lage @{ Citrix = @{}; Antworten = @('n', 'j', 'n'); Ziele = @{ 'FILES01' = @{ Fehler = 'CannotConnect,x' } } }
$null = Get-Ausgabe; Show-Text $a; $t = Get-Ausgabe
Pruefe 'Textmodus: Vorab-Prüfung mit Ergebnis, danach die Rückfrage' ($t -match '\[Geht nicht\] FILES01, Antwortet gar nicht' -and $t -match 'Vorab geprüft: ' -and $t -match 'Es wurde nichts gelesen' -and (Dateien $a) -eq 0)
$a.Vorab = $false; Set-Lage @{ Antworten = @('n', 'n') }; Show-Text $a; $t = Get-Ausgabe
Pruefe 'Textmodus: nennt den Schalter' ($t -match '-VorabPruefen' -and $t -notmatch '\[Geht nicht\]')

# --- Hinweis, wenn das System kein Worker ist ---
$satz = 'CTX-W001 ist vermutlich kein Citrix-Worker. Der Virtual Delivery Agent ist nicht installiert. Um Worker von hier aus zu lesen, wählen Sie «Verwaltungsserver» und dort die Systeme.'
Set-Lage; $ohne = Get-Workerhinweis; Set-Lage @{ Vda = $true }; $mit = Get-Workerhinweis
Pruefe 'Hinweis: nur ohne Virtual Delivery Agent' ($ohne -eq $satz -and $mit -eq '')
$a = Auftrag 'Worker'; Set-Lage @{ Antworten = @('n') }; Show-Text $a; $t = Get-Ausgabe
Pruefe 'Hinweis: im Textmodus vor der Liste' ($t.IndexOf($satz) -ge 0 -and $t.IndexOf($satz) -lt $t.IndexOf('Das wird auf CTX-W001 gelesen'))
$a = Auftrag 'Worker'; Set-Lage @{ Vda = $true; Antworten = @('n') }; Show-Text $a; $t = Get-Ausgabe; $a = Auftrag 'EntraId'; Set-Lage @{ Antworten = @('n') }; Show-Text $a; $t += Get-Ausgabe
Pruefe 'Hinweis: nicht auf einem Worker und nicht im Modus «Entra ID»' ($t -notmatch 'vermutlich kein Citrix-Worker')

# --- Andere Systeme im Textmodus ---
Pruefe 'Auswahl: einzelne Nummern, Bereiche und «alle»' (((Get-Auswahl '1,3-5' 6) -join ',') -eq '1,3,4,5' -and ((Get-Auswahl ' 3 - 4 ; 1, 3' 6) -join ',') -eq '1,3,4' -and ((Get-Auswahl 'Alle' 3) -join ',') -eq '1,2,3')
Pruefe 'Auswahl: ungültige Eingaben ergeben nichts' (@('0', '7', '5-3', 'x', '1,x', '', '1-7', '99999999999' | Where-Object { @(Get-Auswahl $_ 6).Count }).Count -eq 0)
$a = Auftrag 'Verwaltungsserver'; $a.DeliveryController = ''; $a.ActiveDirectory = $false; $a.Gruppenrichtlinien = $false; $a.SystemeSuchen = $true
Set-Lage @{ AdServer = $true; Antworten = @('', '', '99', '5', 'J') }; Show-Text $a; $t = Get-Ausgabe
Pruefe 'Textmodus: Vorschläge mit Nummer und Hinweis, falsche Eingabe fragt nochmals' ($t -match '(?m)^\s+5  FILES01\s+Server\s+Windows Server 2022 Standard' -and $t -match 'Domänencontroller, braucht hohe Rechte' -and $t -match 'Bitte Nummern von 1 bis 10' -and @($a.Systeme).Count -eq 1 -and $a.Systeme[0].Name -eq 'FILES01')
Pruefe 'Textmodus: nennt vor dem Start Systeme, Bereiche und Spuren' ($t -match '1 Server: Defender, Versionen, Zustand, Zertifikate, Absicherung und Ereignisse' -and $t -match 'FILES01' -and $t -match 'Administratorrechten' -and $t -match 'Sicherheitsteam' -and $t -match 'Das wird von CTX-W001 aus gelesen')
Pruefe 'Textmodus: Stand pro System und Ergebnis' ($t -match '\[Gelesen\] FILES01, 6 von 6 Bereichen' -and $t -match 'Fertig\.' -and $t -match '1 von 1 System gelesen' -and (Dateien $a) -eq 2)
$a = Auftrag 'Verwaltungsserver'; $a.ActiveDirectory = $false; $a.Gruppenrichtlinien = $false; $a.Systeme = @(Get-Handsysteme 'FILES01,weg01'); Set-Lage @{ AdServer = $true; Dns = @{ 'weg01' = @() }; Antworten = @('', '', 'J') }; Show-Text $a; $t = Get-Ausgabe
Pruefe 'Textmodus: fehlendes System steht mit Grund im Ergebnis' ($t -match '\[Nicht gelesen\] WEG01, Name nicht gefunden' -and $t -match 'Fertig\. Eine Angabe fehlt\.' -and $t -match '1 von 2 Systemen gelesen')
$a = Auftrag 'Worker'; $a.Systeme = @(Get-Handsysteme 'FILES01'); Set-Lage @{ Antworten = @('J') }; Start-Sammler $a $true; $t = Get-Ausgabe
Pruefe 'Andere Systeme nur im Modus «Verwaltungsserver»' ($t -match 'nur im Modus «Verwaltungsserver»' -and (Dateien $a) -eq 0)
$null = Get-Prozesse; Start-AlsAdministrator @{ Modus = 'Verwaltungsserver'; Tage = 7; Worker = @(); Zielordner = $a.Zielordner; Systeme = @((Sys 'FILES01'), (Sys 'ctx-w002.geheim.test' 'Worker'), (Sys 'neu01' 'Server' $false)) }
Pruefe 'Neustart als Administrator behält Systeme, Rollen und Tage' (@(Get-Prozesse)[0].Argumente -cmatch '-Tage 7 -Systeme FILES01:Server,ctx-w002\.geheim\.test:Worker,neu01 ')
$s = @(Get-Startsysteme 'FILES01:Server,ctx-w002.geheim.test:Worker,neu01,fe80::1')
Pruefe 'Neustart als Administrator: ein Worker bleibt ein Worker' ((@($s | ForEach-Object { "$($_.Name)|$($_.Adresse)|$($_.Rolle)|$($_.Bestaetigt)" }) -join ' ') -ceq 'FILES01|FILES01|Server|True ctx-w002.geheim.test|ctx-w002.geheim.test|Worker|True neu01|neu01|Server|False fe80::1|fe80::1|Server|False')
$a = Auftrag 'Verwaltungsserver'; $a.ActiveDirectory = $false; $a.Gruppenrichtlinien = $false; $a.Systeme = @(); $a.Dieser = $true; Set-Lage @{ Antworten = @('', '', 'J') }; Show-Text $a; $t = Get-Ausgabe
Pruefe 'Textmodus mit -DieserServer: Liste und Stand' ($t -match 'Dieser Server: Defender, Versionen, Zustand, Zertifikate, Absicherung und Ereignisse' -and $t -match 'Das wird auf CTX-W001 gelesen' -and $t -match '\[Gelesen\] CTX-W001, 6 von 6 Bereichen' -and $t -match '1 von 1 System gelesen' -and $t -notmatch 'Sicherheitsteam|mit -DieserServer starten' -and (Dateien $a) -eq 2)
$null = Get-Prozesse; Start-AlsAdministrator $a; Pruefe 'Neustart als Administrator behält «Dieser Server»' (@(Get-Prozesse)[0].Argumente -match ' -DieserServer ')
$a = Auftrag 'Worker'; $a.Dieser = $true; Set-Lage @{ Antworten = @('J') }; Start-Sammler $a $true; $t = Get-Ausgabe
Pruefe '-DieserServer nur im Modus «Verwaltungsserver»' ($t -match 'nur im Modus «Verwaltungsserver»' -and (Dateien $a) -eq 0)
Set-Lage @{ Antworten = @('', '', 'n', '', 'n') }; & $skript -DieserServer -Textmodus -Zielordner $a.Zielordner; $t = Get-Ausgabe
Pruefe '-DieserServer allein startet im Modus «Verwaltungsserver»' ($t -match 'Delivery Controller' -and $t -match 'Dieser Server: ' -and (Dateien $a) -eq 0)
$a = Auftrag 'Verwaltungsserver'; Set-Lage @{ Antworten = @('', '', 'n', '', 'n') }; Show-Text $a; $t = Get-Ausgabe
Pruefe 'Textmodus nennt den Schalter für den eigenen Server' ($t -match 'mit -DieserServer starten')
Pruefe 'Textmodus nennt die Schalter für andere Systeme' ($t -match '-SystemeSuchen')
$a = Auftrag 'Verwaltungsserver'; Set-Lage @{ Antworten = @('', '', '', '', 'n') }; Show-Text $a; $t = Get-Ausgabe
Pruefe 'Textmodus: Active Directory bittet, das Sicherheitsteam zu informieren' ($a.ActiveDirectory -and $t -match 'wie ein Angriff aussehen' -and $t -match 'informieren Sie das Sicherheitsteam' -and $t -notmatch 'Administratorrechten')
$a = Auftrag 'Verwaltungsserver'; $a.Systeme = @(Get-Handsysteme 'FILES01'); Set-Lage @{ Antworten = @('', '', '', '', 'n') }; Show-Text $a; $t = Get-Ausgabe
Pruefe 'Textmodus: andere Systeme und Active Directory, die Bitte steht nur einmal' ($t -match 'Administratorrechten' -and $t -match 'wie ein Angriff aussehen' -and [regex]::Matches($t, 'Sicherheitsteam').Count -eq 1)
Set-Lage

# --- Start ---
function New-Fenster { throw 'kein WPF auf GEHEIM' }
$a = Auftrag 'Worker'; Set-Lage @{ Antworten = @('n') }
Start-Sammler $a $false; $t = Get-Ausgabe
Pruefe 'Startet das Fenster nicht, läuft der Textmodus und nennt den Grund' ($t -match 'Das Fenster startet nicht: ' -and $t -match 'Mit J starten' -and $t -notmatch 'GEHEIM')
function New-Fenster { $script:Gestartet = $true; throw 'x' }
$script:Gestartet = $false; Start-Sammler $a $true; $null = Get-Ausgabe
Pruefe 'Textmodus gewählt: Es wird kein Fenster versucht' (-not $script:Gestartet)
foreach ($t in 0, 31) { $ok = $false; try { & $skript -Tage $t -Textmodus } catch { $ok = $_.FullyQualifiedErrorId -match 'ParameterArgumentValidationError' }; Pruefe "Tage $t wird abgelehnt" $ok }

function Show-Fenster { $script:Gezeigt = $true; throw 'mittendrin' }
Start-Sammler $a $false; $t = Get-Ausgabe
Pruefe 'Fehler im offenen Fenster startet keinen zweiten Lauf' ($t -match 'mit einem Fehler beendet' -and $t -notmatch 'Mit J starten')

# --- Fenster ---
. $skript
function Get-Verzeichniszeit { (Get-Date).ToUniversalTime().ToString('yyyyMMddHHmmss') + '.0Z' }
function Measure-Verbindung([string]$Ip, [int]$Port) { Get-Messung "${Ip}:$Port" }
$xaml = Get-Fensteraufbau; $x = [xml]$xaml
$namen = @([regex]::Matches($xaml, 'x:Name="(\w+)"') | ForEach-Object { $_.Groups[1].Value })
Pruefe 'Fenster: gültiges XML, Namen eindeutig' ($x.Window -and $namen.Count -gt 15 -and @($namen | Sort-Object -Unique).Count -eq $namen.Count)
Pruefe 'Fenster: nennt unter dem Logo die Version' ($xaml -match "x:Name=`"Fassung`" Text=`"Version $([regex]::Escape($script:Version))`"")
if (-not $Eingeschraenkt) {
    $ico = [Convert]::FromBase64String($script:Symbol); $groessen = @(for ($i = 0; $i -lt $ico[4]; $i++) { $ico[6 + 16 * $i] })
    Pruefe "Fenster: Symbol in vier Grössen ($($groessen -join ', '))" ($ico[0] -eq 0 -and $ico[2] -eq 1 -and ($groessen -join ',') -eq '16,24,32,48')
}
$zeile = Get-Zeilenaufbau (Get-Leseliste 'Worker')[0] $false; $z = [xml]$zeile
Pruefe 'Fenster: Zeile eines Bereichs ist gültiges XML' ([bool]$z.Grid)
if (-not $Eingeschraenkt) {
    $gesucht = @(Find-Ast $q.Ast 'CommandAst' | Where-Object { $_.GetCommandName() -eq 'Get-Teil' } | ForEach-Object { $_.CommandElements[1].Extent.Text -replace "^'|'$", '' } | Where-Object { $_ -ne '$t' -and $_ -notmatch '^"Plan\$\(' }) + @($script:Wochentage | ForEach-Object { "Plan$($_.Kurz)" })
    $gesucht += @(Find-Ast $q.Ast 'ForEachStatementAst' | Where-Object { $_.Body.Extent.Text -match 'Get-Teil \$t\)' } | ForEach-Object { [regex]::Matches($_.Condition.Extent.Text, "'(\w+)'") } | ForEach-Object { $_.Groups[1].Value })
    Ohne 'Fenster enthält jeden gesuchten Namen' ($gesucht | Where-Object { $namen -notcontains $_ })
    $gesucht = @([regex]::Matches((Get-Content -LiteralPath $skript -Raw -Encoding UTF8), "\.Zeile\.FindName\('(\w+)'\)") | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
    Ohne 'Zeile enthält jeden gesuchten Namen' (@($gesucht | Where-Object { "$zeile$(Get-Wahlzeile $true)$(Get-Ergebniszeile)" -notmatch "x:Name=`"$_`"" }) + @(if (-not $gesucht) { 'keine Namen gefunden' }))

    # Jeder Befehl, der in Read-* vom System liest, muss in der Leseliste stehen
    $orte = @{ 'ad' = 'Read-Ad', 'Get-Kennwortrichtlinien'; 'defender' = 'Read-Defender', 'Get-Herkunft'; 'fslogix' = 'Read-FSLogix'; 'version' = 'Read-Version'; 'zustand' = 'Read-Zustand'; 'absicherung' = 'Read-Absicherung', 'Get-LapsStand', 'Get-Druckdienst'; 'verbindung' = 'Read-Verbindung', 'Get-GenutzterDc', 'Get-Registrywert'; 'ereignis' = 'Read-Ereignis', 'Read-Richtlinienlaeufe', 'Read-Protokoll', 'Get-Protokollstand', 'Get-ErstesEreignis', 'Get-LetzterStart', 'Get-StartNachLuecke', 'Get-Feldnummern'; 'gpo' = 'Read-Gpo', 'Get-GpoWerte'
        'container' = 'Read-Container'; 'anmeldung' = 'Read-Anmeldung', 'Read-Protokoll', 'Get-Protokollstand', 'Get-ErstesEreignis', 'Get-LetzterStart', 'Get-StartNachLuecke'; 'zertifikate' = 'Read-Zertifikate'; 'teams-edge' = 'Read-TeamsEdge'; 'ballast' = 'Read-Ballast' }
    $luecken = foreach ($b in @(Get-Leseliste 'Worker') + @(Get-Leseliste 'Verwaltungsserver')) {
        $text = $b.Quellen -join ' '
        foreach ($c in Find-Ast $q.Ast 'CommandAst') {
            $n = $c.GetCommandName()
            if ($liste.Lesend -notcontains $n -or $n -eq 'Get-Date' -or $orte[$b.Bereich] -notcontains (Get-Funktion $c)) { continue }
            if ($n -in 'Test-Path', 'Get-Item', 'Get-ItemProperty', 'Get-ChildItem', 'Get-Content') { if ($text -notmatch 'Registry|HKLM|SYSVOL|Cert:|Freigabe') { "$($b.Bereich): $n" } }
            elseif ($text -notmatch "$n\b") { "$($b.Bereich): $n" }
        }
    }
    Ohne 'Leseliste nennt jeden lesenden Befehl' $luecken
}

# --- Zeitplan ---
. (Join-Path $PSScriptRoot 'Zeitplan.ps1')

# --- Kontrolle nach dem Beheben: Auftrag aus der App ---
function Neuer-Auftrag($Systeme, [hashtable]$Anders) {
    $k = [ordered]@{ Format = 1; Erstellt = '2026-12-31'; Modus = 'Verwaltungsserver'; Tage = 21; Systeme = @($Systeme) }; if ($Anders) { foreach ($n in $Anders.Keys) { $k[$n] = $Anders[$n] } }
    $o = New-Testordner; Set-Content -LiteralPath (Join-Path $o 'kontrolle.json') -Value (ConvertTo-Json $k -Depth 5) -Encoding UTF8; $o
}
function Ks([string]$Name, [string]$Rolle, [string[]]$Bereiche) { @{ Name = $Name; Rolle = $Rolle; Bereiche = @($Bereiche) } }
function Leer([string]$Ordner) { @{ Modus = ''; Tage = 14; Worker = @(); Systeme = @(); SystemeSuchen = $false; Dieser = $false; DeliveryController = ''; Containerfreigabe = ''; ActiveDirectory = $null; Gruppenrichtlinien = $null; Vorab = $false; Zielordner = $Ordner } }
function Mit($Systeme, [hashtable]$Anders) { Get-MitKontrolle (Leer (New-Testordner)) (Neuer-Auftrag $Systeme $Anders) $false }
function Entpackt($R) {
    $R.Aus = New-Testordner; Expand-Archive -LiteralPath $R.Zip -DestinationPath $R.Aus -Force
    $R.Kopf = Get-Content -LiteralPath (Join-Path $R.Aus 'sammler.json') -Raw -Encoding UTF8 | ConvertFrom-Json; $R.Tabelle = @(Get-Content -LiteralPath (Join-Path $R.Aus 'bereiche.json') -Raw -Encoding UTF8 | ConvertFrom-Json | ForEach-Object { $_ }); $R
}
function Paare($R) { (@($R.Tabelle | ForEach-Object { "$($_.System) $($_.Rolle) $($_.Bereich)" } | Sort-Object) -join '|') }
Set-Lage
$gut = Ks 'CTX-W002' 'Worker' 'defender', 'version'
Pruefe 'Kontrolle: ohne Datei bleibt alles wie bisher' ($null -eq (Read-Kontrolle (New-Testordner)) -and -not (Get-MitKontrolle (Leer 'x') (New-Testordner) $false).Kontrolle)
$k = Read-Kontrolle (Neuer-Auftrag @($gut, (Ks 'files01.geheim.test' 'Server' 'zustand')))
Pruefe 'Kontrolle: Auftrag der App wird gelesen' (-not $k.Fehler -and $k.Erstellt -eq '31.12.2026' -and $k.Tage -eq 21 -and $k.Systeme.Count -eq 2 -and $k.Systeme[0].Bereiche.Count -eq 2)
$o = New-Testordner; Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'kontrolle.json') -Destination $o; $k = Read-Kontrolle $o
Pruefe 'Kontrolle: Datei, wie die App sie schreibt (Vertrag, siehe KontrollauftragTests)' (-not $k.Fehler -and $k.Erstellt -eq '05.01.2027' -and $k.Systeme.Count -eq 2 -and $k.Systeme[1].Rolle -eq 'Verwaltungsserver')
$schlecht = [ordered]@{
    'neuere Fassung' = @($gut), @{ Format = 2 }; 'kein Auftrag' = @($gut), @{ Format = $null }; 'Modus' = @($gut), @{ Modus = 'Worker' }; 'Modus anders geschrieben' = @($gut), @{ Modus = 'entraid' }
    'Tage' = @($gut), @{ Tage = 31 }; 'Tage als Text' = @($gut), @{ Tage = '7; whoami' }; 'Datum' = @($gut), @{ Erstellt = 'heute' }; 'keine Systeme' = @(), @{}
    'Befehl im Namen' = @(Ks 'x;whoami' 'Worker' 'defender'), @{}; 'Zeilenende im Namen' = @(Ks "CTX-W002`n" 'Worker' 'defender'), @{}; 'IP-Adresse' = @(Ks '10.0.0.5' 'Worker' 'defender'), @{}; 'localhost' = @(Ks 'localhost' 'Worker' 'defender'), @{}; 'Pfad' = @(Ks '..\x' 'Worker' 'defender'), @{}
    'Rolle' = @(Ks 'CTX-W002' 'Ziel' 'defender'), @{}; 'fremde Rolle im Modus' = @(Ks 'CTX-W002' 'EntraId' 'entra'), @{}; 'unbekannter Bereich' = @(Ks 'CTX-W002' 'Worker' 'defender', '..\x'), @{}
    'Bereich einer anderen Rolle' = @(Ks 'FILES01' 'Server' 'fslogix'), @{}; 'ohne Bereiche' = @(Ks 'CTX-W002' 'Worker' @()), @{}; 'doppelt' = @($gut, $gut), @{}; 'zwei Mandanten' = @((Ks 'Mandant' 'EntraId' 'entra'), (Ks 'Zwei' 'EntraId' 'entra')), @{ Modus = 'EntraId' }
    'unbekanntes Feld' = @($gut), @{ Befehl = 'calc' }; 'unbekanntes Feld beim System' = @(@{ Name = 'CTX-W002'; Rolle = 'Worker'; Bereiche = @('defender'); Ziel = 'http://x' }), @{}
    'zu viele' = @(1..501 | ForEach-Object { Ks "S$_" 'Server' 'zustand' }), @{}
}
$durch = @(foreach ($n in $schlecht.Keys) { $k = Read-Kontrolle (Neuer-Auftrag $schlecht[$n][0] $schlecht[$n][1]); if (-not $k.Fehler -or $k.Systeme) { $n } })
Pruefe "Kontrolle: ungültiger Inhalt wird ganz abgelehnt ($($durch -join ', '))" ($durch.Count -eq 0)
$o = New-Testordner; Set-Content -LiteralPath (Join-Path $o 'kontrolle.json') -Value 'Start-Process calc' -Encoding UTF8; $gross = New-Testordner; Set-Content -LiteralPath (Join-Path $gross 'kontrolle.json') -Value (' ' * 1100000) -Encoding UTF8
Pruefe 'Kontrolle: anderer Inhalt und mehr als 1 MB werden abgelehnt' ((Read-Kontrolle $o).Fehler -match 'nicht lesbar' -and (Read-Kontrolle $gross).Fehler -match '1 MB')
$a = Leer 'x'; $a.Modus = 'Worker'; $o = Neuer-Auftrag @($gut)
Pruefe 'Kontrolle: Wer beim Start selbst wählt oder -OhneAuftrag angibt, bekommt keinen Auftrag' (-not (Get-MitKontrolle $a $o $false).Kontrolle -and -not (Get-MitKontrolle (Leer 'x') $o $true).Kontrolle -and (Get-Ausgabe) -match 'selbst gewählt')

$a = Mit @((Ks 'CTX-W001' 'Server' 'zustand'), (Ks 'CTX-W001' 'Verwaltungsserver' 'ad'), $gut, (Ks 'CTX-W003' 'Worker' 'zustand', 'ereignis', 'version'), (Ks 'FILES01' 'Server' 'defender'), (Ks 'MGMT-02' 'Verwaltungsserver' 'ad'))
$z = @(Get-Kontrollzeilen $a)
Pruefe 'Kontrolle: Zeilen je System, Ereignisse mit Tagen, der eigene Server zuerst' ($z.Count -eq 4 -and $z[0].Namen -eq 'CTX-W001 (dieser Rechner)' -and $z[0].Bereiche -eq 'Zustand, Active Directory' -and $z[1].Bereiche -eq 'Defender, Versionen' -and $z[2].Bereiche -eq 'Versionen, Zustand, Ereignisse der letzten 21 Tage')
$h = @(Get-Kontrollhinweise $a) -join "`n"
Pruefe 'Kontrolle: Zahl der Systeme und Bereiche, Namen von Konten, Rechte und was von hier aus nicht geht' ($h -match '^4 Systeme, 5 statt 12 Bereiche\. Alles Übrige in der Akte bleibt, wie es ist\.' -and $h -match 'Namen auffälliger Konten' -and $h -match 'Administratorrechten' -and $h -match 'gehört in der Akte zu MGMT-02')
$null = Get-Auftraege
Set-Lage @{ Ziele = @{ 'CTX-W003' = @{ Fehler = 'NetworkPathNotFound,PSSessionStateBroken' }; 'FILES01' = @{ Vda = $true } } }
$e = Entpackt (Start-Lesen $a $null); $jobs = @((Get-Auftraege).Liste)
Pruefe "Kontrolle: Format 4, nur die verlangten Bereiche, jede Zeile mit Rolle" ($e.Kopf.Format -eq 4 -and $e.Kopf.Modus -eq 'Verwaltungsserver' -and $e.Kopf.Tage -eq 21 -and (Paare $e) -eq 'CTX-W001 Server zustand|CTX-W001 Verwaltungsserver ad|CTX-W002 Worker defender|CTX-W002 Worker version|CTX-W003 Worker ereignis|CTX-W003 Worker version|CTX-W003 Worker zustand|FILES01 Server defender')
Pruefe 'Kontrolle: das Ziel bekommt nur die Namen der Bereiche, der eigene Server keine Verbindung' ($jobs.Count -eq 3 -and $jobs[0].Angaben[3] -eq 'defender,version' -and @($jobs | Where-Object { $_.Kurz -eq 'CTX-W001' }).Count -eq 0)
Pruefe 'Kontrolle: ohne Antwort stehen nur die verlangten Bereiche als Lücke' (@($e.Tabelle | Where-Object { $_.System -eq 'CTX-W003' -and $_.Status -eq 'nicht gelesen' }).Count -eq 3)
Pruefe 'Kontrolle: Aus dem Server wurde ein Worker, darum zählt nichts davon' (@($e.Tabelle | Where-Object { $_.System -eq 'FILES01' })[0].Grund -match '^In der Akte ein Server, jetzt ein Worker' -and -not (Test-Path (Join-Path $e.Aus 'systeme/FILES01')))
Pruefe 'Kontrolle: Testbericht nennt sie, ohne Namen' ((Get-Content -LiteralPath $e.Testbericht -Raw -Encoding UTF8) -match 'Kontrolle nach dem Beheben' -and (Get-Content -LiteralPath $e.Testbericht -Raw -Encoding UTF8) -notmatch 'CTX-|FILES')
$a = Mit @($gut); Set-Lage @{ Ziele = @{ 'CTX-W002' = @{ Heisst = 'ANDERS01' } } }; $e = Entpackt (Start-Lesen $a $null)
Pruefe 'Kontrolle: Antwortet ein anderes System, zählt nichts davon' ((Paare $e) -eq 'CTX-W002 Worker defender|CTX-W002 Worker version' -and @($e.Tabelle | Where-Object { $_.Status -ne 'nicht gelesen' }).Count -eq 0)
$a = Mit @((Ks 'vda.example.com' 'Worker' 'defender')); Set-Lage; $null = Get-Auftraege; $e = Entpackt (Start-Lesen $a $null)
Pruefe 'Kontrolle: Ein Name im Internet wird nicht verbunden' (@((Get-Auftraege).Liste).Count -eq 0 -and $e.Tabelle[0].Grund -match 'Netz des Kunden')
$a = Mit @($gut); Set-Lage; $r = Start-Lesen $a { $true }
Pruefe 'Kontrolle: Abbruch schreibt kein ZIP' ($r.Abgebrochen -and @(Get-ChildItem -LiteralPath $a.Zielordner).Count -eq 0)
Set-Lage @{ Vda = $true }; $a = Mit @((Ks 'CTX-W001' 'Worker' 'fslogix'), $gut); $null = Get-Auftraege; $e = Entpackt (Start-Lesen $a $null)
Pruefe 'Kontrolle auf einem Worker: liest nur sich selbst und nennt die übrigen' ((Paare $e) -eq 'CTX-W001 Worker fslogix' -and @((Get-Auftraege).Liste).Count -eq 0 -and (@(Get-Kontrollhinweise $a) -join ' ') -match 'Nicht in diesem Lauf: CTX-W002')
$a = Mit @($gut)
Pruefe 'Kontrolle auf einem Worker, der nicht darin steht: kein Auftrag, mit Grund' (-not $a.Kontrolle -and $a.Hinderung -match 'CTX-W002.*Verwaltungsserver')
Set-Lage; $a = Mit @(Ks 'CTX-W001' 'Verwaltungsserver' 'ad'); $e = Entpackt (Start-Lesen $a $null)
Pruefe 'Kontrolle: nur Active Directory' ((Paare $e) -eq 'CTX-W001 Verwaltungsserver ad' -and $e.Kopf.Format -eq 4 -and (Get-Kontrollhinweise $a)[0] -match '^1 System, 1 Bereich\.')
Pruefe 'Kontrolle: Active Directory bittet, das Sicherheitsteam zu informieren' ((@(Get-Kontrollhinweise $a) -join ' ') -match 'wie ein Angriff aussehen.*Sicherheitsteam')
Set-Lage; $a = Mit @(Ks 'Mandant' 'EntraId' 'entra') @{ Modus = 'EntraId' }; $e = Entpackt (Start-Lesen $a $null)
Pruefe 'Kontrolle in Entra ID: nur der verlangte Bereich' ((Paare $e) -eq 'Mandant EntraId entra' -and $e.Kopf.Format -eq 4 -and $e.Kopf.Modus -eq 'EntraId' -and (Get-Kontrollhinweise $a)[0] -match '^1 System, 1 statt 3 Bereiche')
Pruefe 'Kontrolle in Entra ID: kein Hinweis zu Active Directory' ((@(Get-Kontrollhinweise $a) -join ' ') -notmatch 'Sicherheitsteam')
if ($ZipOrdner) {
    Set-Lage @{ Ziele = @{ 'CTX-W003' = @{ Fehler = 'NetworkPathNotFound,PSSessionStateBroken' } } }
    $e = Start-Lesen (Mit @((Ks 'CTX-W001' 'Verwaltungsserver' 'ad'), $gut, (Ks 'CTX-W003' 'Worker' 'zustand'))) $null; Copy-Item -LiteralPath $e.Zip -Destination (Join-Path $ZipOrdner 'Kontrolle.zip')
}

# Textmodus
Set-Lage @{ Antworten = @('J') }; $a = Mit @($gut); $null = Get-Ausgabe; Start-Sammler $a $true; $t = Get-Ausgabe
Pruefe 'Kontrolle im Textmodus: zeigt Auftrag und Bereiche, fragt sonst nichts' ($t -match 'Kontrolle nach dem Beheben' -and $t -match 'vom 31\.12\.2026' -and $t -match 'CTX-W002: Defender, Versionen' -and $t -match '2 statt 11 Bereiche' -and @(Get-ChildItem -LiteralPath $a.Zielordner).Count -eq 2)
Set-Lage @{ Antworten = @('A', '1', 'n') }; $a = Mit @($gut); Start-Sammler $a $true; $t = Get-Ausgabe
Pruefe 'Kontrolle im Textmodus: mit A wählt man selbst' ($t -match 'Das wird auf CTX-W001 gelesen' -and $t -match 'Abgebrochen' -and @(Get-ChildItem -LiteralPath $a.Zielordner).Count -eq 0)
Set-Lage @{ Antworten = @('J') }; $a = Mit @($gut) @{ Format = 2 }; Start-Sammler $a $true; $t = Get-Ausgabe
Pruefe 'Kontrolle im Textmodus: ungültiger Auftrag liest nichts, mit Grund und Ausweg' ($t -match 'neueren App' -and $t -match '-OhneAuftrag' -and @(Get-ChildItem -LiteralPath $a.Zielordner).Count -eq 0)

$a = Auftrag 'Worker'; Set-Lage @{ Antworten = @('J') }; $env:PROCESSOR_ARCHITEW6432 = 'AMD64'
Start-Sammler $a $true; $t = Get-Ausgabe; $env:PROCESSOR_ARCHITEW6432 = $null
Pruefe '32-Bit-PowerShell auf 64-Bit-Windows: bricht ab, nennt den Weg, kein ZIP' ($t -match '32 Bit' -and $t -match 'Sammler-starten\.cmd' -and (Dateien $a) -eq 0)

if ($Eingeschraenkt) {
    $a = Auftrag 'Worker'; Set-Lage @{ Antworten = @('J') }
    Start-Sammler $a $false; $t = Get-Ausgabe
    Pruefe 'Constrained Language Mode: Textmodus statt Fenster, mit ZIP' ($t -match 'Das Fenster startet nicht' -and (Dateien $a) -eq 2)
}
else {
    # Bedienung mit nachgestellten Elementen. Aussehen und echtes WPF prüft erst der Lauf auf Windows.
    function New-Fenster { New-Element 'Fenster' }
    function ConvertTo-Element([string]$Xaml) { New-Element 'Zeile' }
    function Update-Fenster { $script:Untertitel += @((Teil 'Untertitel').Text); $null = $script:Fenster.Dispatcher.Invoke() }
    function Klick([string]$Name, [string]$Art = 'Click') { & $script:Fenster.FindName($Name).Handler[$Art] }
    function Teil([string]$Name) { $script:Fenster.FindName($Name) }
    $a = Auftrag 'Worker'; Set-Lage @{ Admin = $false }; $script:Untertitel = @()
    Show-Fenster $a
    Pruefe 'Fenster: Titel, elf Bereiche, Start ohne Häkchen gesperrt' ((Teil 'Titel').Text -eq 'Das wird auf CTX-W001 gelesen' -and (Teil 'Liste').Children.Count -eq 11 -and (Teil 'Starten').IsEnabled -eq $false)
    Pruefe 'Fenster: Hinweis, dass das System kein Worker ist' ((Teil 'Workerkasten').Visibility -eq 'Visible' -and (Teil 'Workerkopf').Text -eq 'CTX-W001 ist vermutlich kein Citrix-Worker.' -and (Teil 'Workerrest').Text -match '^ Der Virtual Delivery Agent')
    (Teil 'Geprueft').IsChecked = $true; Klick 'Geprueft' 'Checked'
    Pruefe 'Fenster: mit Häkchen lässt sich starten' ((Teil 'Starten').IsEnabled -eq $true)
    Klick 'ModusVerwaltung' 'Checked'
    Pruefe 'Fenster: anderer Modus zeigt andere Liste und verlangt das Häkchen neu' ((Teil 'Liste').Children.Count -eq 1 -and (Teil 'Verzeichnis').IsChecked -eq $true -and (Teil 'Richtlinien').IsChecked -eq $false -and (Teil 'Geprueft').IsChecked -eq $false -and (Teil 'Starten').IsEnabled -eq $false -and (Teil 'Zeitraum').Visibility -eq 'Collapsed' -and (Teil 'Verwaltung').Visibility -eq 'Visible')
    Pruefe 'Fenster: Active Directory bittet, das Sicherheitsteam zu informieren' ((Teil 'Zielkasten').Visibility -eq 'Visible' -and (Teil 'Zielhinweis').Text -match 'wie ein Angriff aussehen.*Sicherheitsteam')
    (Teil 'Geprueft').IsChecked = $true; Klick 'Geprueft' 'Checked'
    (Teil 'Controller').Text = 'ddc01'; Klick 'Controller' 'TextChanged'; (Teil 'Freigabe').Text = '\\files01\fslogix$'; Klick 'Freigabe' 'TextChanged'
    Pruefe 'Fenster: Angaben ergänzen die Liste und verlangen das Häkchen neu' ((Teil 'Liste').Children.Count -eq 3 -and (Teil 'Geprueft').IsChecked -eq $false -and (Teil 'Starten').IsEnabled -eq $false)
    (Teil 'Controller').Text = 'http://ddc01'; Klick 'Starten'
    Pruefe 'Fenster: ungültiger Controller wird gemeldet' ((Teil 'Meldung').Text -match 'Delivery Controller' -and (Dateien $a) -eq 0)
    (Teil 'Controller').Text = ''; Klick 'Controller' 'TextChanged'
    Pruefe 'Fenster: geleertes Feld nimmt den Bereich wieder weg' ((Teil 'Liste').Children.Count -eq 2)
    (Teil 'Geprueft').IsChecked = $true; Klick 'Geprueft' 'Checked'; (Teil 'Verzeichnis').IsChecked = $false; Klick 'Verzeichnis' 'Unchecked'
    Pruefe 'Fenster: Active Directory abgewählt verlangt das Häkchen neu' ((Teil 'Liste').Children.Count -eq 1 -and (Teil 'Geprueft').IsChecked -eq $false -and $a.ActiveDirectory -eq $false)
    Pruefe 'Fenster: ohne Active Directory und andere Systeme kein Hinweis' ((Teil 'Zielkasten').Visibility -eq 'Collapsed')
    (Teil 'Richtlinien').IsChecked = $true; Klick 'Richtlinien' 'Checked'
    Pruefe 'Fenster: Gruppenrichtlinien auf Wunsch' ((Teil 'Liste').Children.Count -eq 2 -and $a.Gruppenrichtlinien -eq $true)
    Klick 'ModusEntra' 'Checked'
    Pruefe 'Entra: Fenster sagt «Internet: nur Abfragen an Microsoft»' ((Teil 'KeinInternet').Text -eq 'Internet: nur Abfragen an Microsoft' -and (Teil 'Titel').Text -eq 'Das wird in Entra ID gelesen' -and (Teil 'Liste').Children.Count -eq 3 -and (Teil 'Mandant').Visibility -eq 'Visible' -and (Teil 'Verwaltung').Visibility -eq 'Collapsed' -and (Teil 'Zeitraum').Visibility -eq 'Collapsed')
    Klick 'ModusWorker' 'Checked'
    Pruefe 'Übrige Modi sagen weiterhin «Kein Internetzugriff»' ((Teil 'KeinInternet').Text -match '^Kein Internetzugriff' -and (Teil 'Mandant').Visibility -eq 'Collapsed' -and (Teil 'Titel').Text -eq 'Das wird auf CTX-W001 gelesen')
    (Teil 'Tage').Text = '31'; Klick 'Starten'
    Pruefe 'Fenster: 31 Tage werden abgelehnt' ((Teil 'Meldung').Text -match '1 bis 30' -and (Dateien $a) -eq 0)
    (Teil 'Tage').Text = '7'; (Teil 'Worker').Text = 'CTX-W002; CTX-W003'; Klick 'Starten'
    Pruefe 'Fenster: Ergebnis mit ZIP, Prüfsumme und Lücke' ((Dateien $a) -eq 2 -and (Teil 'Titel').Text -eq 'Fertig. 2 Angaben fehlen.' -and (Teil 'ZipPfad').Text -match '\.zip$' -and (Teil 'Pruefsumme').Text -match '^[0-9A-F]{64}$' -and (Teil 'Untertitel').Text -match 'Defender')
    Pruefe 'Fenster: Angaben kommen beim Lesen an' ($a.Tage -eq 7 -and $a.Worker.Count -eq 2 -and $script:Zeilen['ereignis'].Zeile.FindName('Detail').Text -eq 'von 3 Workern')
    Pruefe 'Fenster: zeichnet sich während des Lesens neu' ($script:Fenster.Dispatcher.Zeichnet -ge 8)
    Pruefe 'Fenster: zählt fertige Bereiche' ($script:Untertitel[0] -like '0 von 11 Bereichen sind fertig*' -and @($script:Untertitel) -like '1 von 11 Bereichen ist fertig*')
    Pruefe 'Fenster: Neustart als Administrator wird angeboten' ($script:Zeilen['defender'].Zeile.FindName('AlsAdmin').Visibility -eq 'Visible')
    $null = Get-Prozesse
    & $script:Zeilen['defender'].Zeile.FindName('AlsAdmin').Handler['Click']; $p = @(Get-Prozesse)
    Pruefe 'Neustart als Administrator mit gleichen Angaben' ($p.Count -eq 1 -and $p[0].Verb -eq 'RunAs' -and $p[0].Argumente -match '-Modus Worker -Tage 7 -Worker CTX-W002,CTX-W003 -Zielordner "' -and $script:Fenster.Offen -eq $false)
    Start-AlsAdministrator @{ Modus = 'Verwaltungsserver'; Tage = 14; Worker = @(); Zielordner = $a.Zielordner; DeliveryController = 'ddc01.muster.example'; Containerfreigabe = '\\files01\Meine Profile$' }; $p = @(Get-Prozesse)
    Pruefe 'Neustart als Administrator übergibt beide Angaben' ($p[0].Argumente -match ' -DeliveryController ddc01\.muster\.example -Containerfreigabe "\\\\files01\\Meine Profile\$" ')
    Klick 'BerichtAnsehen'
    Pruefe 'Fenster: Testbericht im Fenster lesbar' ((Teil 'Bericht').Text -match 'Testbericht ohne Namen und Werte' -and (Teil 'Bericht').Visibility -eq 'Visible')
    Klick 'OrdnerOeffnen'; $p = @(Get-Prozesse)
    Pruefe 'Fenster: öffnet nur den Zielordner' ($p.Count -eq 1 -and $p[0].Datei -eq 'explorer.exe' -and $p[0].Argumente -match [regex]::Escape($a.Zielordner))

    # Server und Worker auswählen
    . $kontoattrappe
    function Klickzeile([string]$Name) { $k = $script:Wahlzeilen[$Name].FindName('Wahl'); & $k.Handler['Click'] $k }
    function Gruppe([string]$Titel) { @($script:Gruppenzeilen | Where-Object { $_.Titel -eq $Titel })[0] }
    $a = Auftrag 'Verwaltungsserver'; $a.DeliveryController = 'ddc01'; $a.ActiveDirectory = $false
    Set-Lage @{ AdServer = $true; Citrix = @{ Persoenlich = $true }; Ziele = @{ 'FILES01' = @{ Fehler = 'CannotConnect,PSSessionStateBroken' }; 'CTX-W002' = @{ Vda = $true }; 'TEST-RDS01' = @{ DefenderAus = $true } } }; $null = Get-Suchen
    Show-Fenster $a
    Pruefe 'Systemwahl: ohne Klick wird nichts gesucht' (@(Get-Suchen).Count -eq 0 -and (Teil 'SystemeText').Text -eq 'keine gewählt' -and (Teil 'SystemeAendern').Content -eq 'auswählen')
    Klick 'SystemeAendern'
    Pruefe 'Systemwahl: Gruppen, nichts vorgewählt' ((Teil 'Titel').Text -eq 'Welche Systeme sollen gelesen werden?' -and (@($script:Gruppenzeilen | ForEach-Object { $_.Titel }) -join '|') -eq 'Citrix-Worker «Büro Standard»|Server' -and (Teil 'Gewaehlt').Text -eq '0 von 9 gewählt' -and (Teil 'Uebernehmen').Visibility -eq 'Visible' -and (Teil 'Starten').Visibility -eq 'Collapsed')
    Pruefe 'Systemwahl: Quellen, Arbeitsplätze und Erfahrungswert genannt' ((Teil 'Untertitel').Text -match 'Active Directory und vom Delivery Controller ddc01' -and (Teil 'Wahlhinweis').Text -match '^2 persönliche Arbeitsplätze' -and (Teil 'Wahlhinweis').Text -match '104 Tagen.*Erfahrungswert fleXunite')
    Klick 'AlleWorker'; Klickzeile 'FILES01'
    Pruefe 'Systemwahl: alle Worker und ein Server' ((Teil 'Gewaehlt').Text -eq '2 von 9 gewählt' -and (Gruppe 'Server').Zeile.FindName('Zahl').Text -eq '1 von 8 gewählt' -and $null -eq (Gruppe 'Server').Zeile.FindName('Wahl').IsChecked -and (Gruppe 'Citrix-Worker «Büro Standard»').Zeile.FindName('Wahl').IsChecked -eq $true)
    (Teil 'Filter').Text = 'alt'; Klick 'Filter' 'TextChanged'
    Pruefe 'Systemwahl: Suche blendet andere Namen aus' ($script:Wahlzeilen['FILES01'].Visibility -eq 'Collapsed' -and $script:Wahlzeilen['ALT105'].Visibility -eq 'Visible')
    $k = (Gruppe 'Server').Zeile.FindName('Wahl'); & $k.Handler['Click'] $k
    Pruefe 'Systemwahl: Gruppe wählt nur, was sichtbar ist' ((Teil 'Gewaehlt').Text -eq '4 von 9 gewählt')
    $k = (Gruppe 'Server').Zeile.FindName('Wahl'); & $k.Handler['Click'] $k
    Pruefe 'Systemwahl: zweiter Klick nimmt sie zurück' ((Teil 'Gewaehlt').Text -eq '2 von 9 gewählt')
    (Teil 'Filter').Text = ''; Klick 'Filter' 'TextChanged'
    (Teil 'WeitereNamen').Text = '10.0.0.5'; Klick 'Hinzufuegen'
    Pruefe 'Systemwahl: IP-Adresse wird abgelehnt' ((Teil 'Meldung').Text -match 'keine IP-Adresse' -and (Teil 'Gewaehlt').Text -eq '2 von 9 gewählt')
    (Teil 'WeitereNamen').Text = 'test-rds01, files01'; Klick 'Hinzufuegen'
    Pruefe 'Systemwahl: Name von Hand ergänzt, bekannter nicht doppelt' ((Teil 'Gewaehlt').Text -eq '3 von 10 gewählt' -and (Gruppe 'Von Hand ergänzt') -and $script:Wahlzeilen['TEST-RDS01'].FindName('System').Text -eq 'unbekannt' -and -not (Teil 'WeitereNamen').Text -and -not (Teil 'Meldung').Text)
    (Teil 'Geprueft').IsChecked = $true; Klick 'Geprueft' 'Checked'; Klick 'Uebernehmen'
    Pruefe 'Systemwahl: Übernehmen zeigt Liste neu und verlangt das Häkchen neu' ((Teil 'SystemeText').Text -eq '1 Worker, 2 Server' -and (Teil 'SystemeAendern').Content -eq 'ändern' -and (Teil 'Titel').Text -eq 'Das wird von CTX-W001 aus gelesen' -and (Teil 'Geprueft').IsChecked -eq $false -and (Teil 'Starten').IsEnabled -eq $false -and (Teil 'Liste').Children.Count -eq 3 -and (Teil 'Zielhinweis').Text -match 'auf den 3 Systemen')
    Klick 'SystemeAendern'; Klick 'AuswahlLeeren'; Klick 'Zurueck'
    Pruefe 'Systemwahl: Zurück ändert nichts' ($a.Systeme.Count -eq 3 -and (Teil 'SystemeText').Text -eq '1 Worker, 2 Server')
    (Teil 'Controller').Text = ''; Klick 'Controller' 'TextChanged'; (Teil 'ZielTage').Text = '40'; Klick 'Starten'
    Pruefe 'Fenster: Tage für andere Systeme werden geprüft' ((Teil 'Meldung').Text -match '1 bis 30' -and (Dateien $a) -eq 0)
    (Teil 'ZielTage').Text = '7'; $script:Untertitel = @(); Klick 'Starten'
    Pruefe 'Fenster: Stand pro System während des Lesens' ($script:Untertitel -like '0 von 3 Systemen sind fertig*' -and $a.Tage -eq 7)
    Pruefe "Fenster: Ergebnis mit fehlenden Systemen zuerst ($((Teil 'Untertitel').Text))" ((Teil 'Titel').Text -eq 'Fertig. 2 Angaben fehlen.' -and (Teil 'Untertitel').Text -eq '2 von 3 Systemen gelesen. Das ZIP enthält alles, was lesbar war.' -and (@($script:Ergebniszeilen | ForEach-Object { $_.Name }) -join '|') -eq 'FILES01|TEST-RDS01|1 weiteres System' -and (Teil 'Nochmals').Visibility -eq 'Visible')
    $k = $script:Ergebniszeilen[-1].Zeile.FindName('Anzeigen'); & $k.Handler['Click'] $k
    Pruefe 'Fenster: gelesene Systeme lassen sich anzeigen' ($script:Ergebniszeilen[-1].Name -eq 'CTX-W002')
    $script:lage = $null; Set-Lage @{ AdServer = $true }; Klick 'Nochmals'
    Pruefe 'Fenster: «nochmals lesen» liest nur, was fehlte, in ein zweites ZIP' ((Dateien $a) -eq 4 -and (Teil 'Titel').Text -eq 'Fertig.' -and (Teil 'Untertitel').Text -eq '1 von 1 System gelesen. Das ZIP enthält alles, was lesbar war.' -and (Teil 'Nochmals').Visibility -eq 'Collapsed')

    # Vorab prüfen
    $a = Auftrag 'Verwaltungsserver'; $a.ActiveDirectory = $false; $a.Containerfreigabe = '\\files01\fslogix$'; $a.Systeme = @(Get-Handsysteme 'FILES01, CTX-W002, APP01'); Set-Lage @{ Ziele = @{ 'FILES01' = @{ Fehler = 'CannotConnect,x' }; 'APP01' = @{} } }
    Show-Fenster $a
    Pruefe 'Vorab: Knopf nur beim Verwaltungsserver, gesperrt ohne Häkchen' ((Teil 'VorabPruefen').Visibility -eq 'Visible' -and (Teil 'VorabPruefen').IsEnabled -eq $false)
    (Teil 'Geprueft').IsChecked = $true; Klick 'Geprueft' 'Checked'; Klick 'VorabPruefen'
    Pruefe "Vorab: Offenes zuerst, Bereites in einer Zeile ($((@($script:Ergebniszeilen | ForEach-Object { $_.Name }) -join '|')))" ((Teil 'Titel').Text -eq 'Vorab geprüft: 1 Punkt ist offen' -and (@($script:Ergebniszeilen | ForEach-Object { $_.Name }) -join '|') -eq 'FILES01|2 Server|\\files01\fslogix$' -and (Teil 'Starten').Content -eq 'Trotzdem lesen' -and (Teil 'Vorabknoepfe').Visibility -eq 'Visible' -and (Teil 'Zurueck').Visibility -eq 'Visible' -and (Dateien $a) -eq 0)
    $k = $script:Ergebniszeilen[1].Zeile.FindName('Anzeigen'); & $k.Handler['Click'] $k
    Pruefe 'Vorab: bereite Systeme lassen sich anzeigen' ($script:Ergebniszeilen.Count -eq 4)
    Set-Lage @{}; $null = Get-Auftraege; Klick 'OffenePruefen'
    Pruefe 'Vorab: nochmals prüfen fragt nur Offenes, danach alles bereit' (@((Get-Auftraege).Liste).Count -eq 1 -and (Teil 'Titel').Text -eq 'Vorab geprüft: alles bereit' -and (Teil 'Starten').Content -eq 'Lesen starten' -and (Teil 'Vorabknoepfe').Visibility -eq 'Collapsed')
    Klick 'Zurueck'
    Pruefe 'Vorab: Zurück zeigt die Leseliste und verlangt das Häkchen' ((Teil 'Auswahl').Visibility -eq 'Visible' -and (Teil 'Geprueft').IsChecked -eq $false -and (Teil 'Zurueck').Visibility -eq 'Collapsed' -and (Teil 'ZielkopfStand').Text -eq 'Stand' -and (Teil 'Liste').Children.Count -eq 2)
    Set-Lage @{ FreigabeGesperrt = $true; Ziele = @{ 'FILES01' = @{ Fehler = 'CannotConnect,x' } } }; Klick 'VorabPruefen'; Klick 'OffeneAbwaehlen'
    Pruefe 'Vorab: Offene abwählen nimmt System und Freigabe aus dem Auftrag' ($a.Systeme.Count -eq 2 -and -not (Teil 'Freigabe').Text -and (Teil 'Titel').Text -eq 'Vorab geprüft: alles bereit')
    Klick 'Freigabe' 'TextChanged'; Klick 'Starten'
    Pruefe 'Vorab: danach lässt sich lesen' ((Dateien $a) -eq 2 -and (Teil 'Titel').Text -like 'Fertig*' -and (Teil 'Vorabknoepfe').Visibility -eq 'Collapsed' -and (Teil 'Zurueck').Visibility -eq 'Collapsed')

    $a = Auftrag 'Verwaltungsserver'; $a.ActiveDirectory = $false; $a.Systeme = @(Get-Handsysteme 'FILES01'); Set-Lage @{ Admin = $false }
    Show-Fenster $a; Klick 'Starten'
    Pruefe 'Fenster: Defender auf einem anderen System teilweise gelesen, Ergebnis steht trotzdem' ((Teil 'Titel').Text -eq 'Fertig. Eine Angabe fehlt.' -and $script:Ergebniszeilen[0].Name -eq 'FILES01')

    # Dieser Server
    $a = Auftrag 'Verwaltungsserver'; $a.ActiveDirectory = $false; Set-Lage
    Show-Fenster $a
    Pruefe 'Dieser Server: Häkchen ist aus und nennt den Namen, kein Hinweis zum Worker' ((Teil 'Dieser').IsChecked -eq $false -and (Teil 'Dieser').Content -eq 'CTX-W001 mitlesen' -and (Teil 'Liste').Children.Count -eq 0 -and (Teil 'Workerkasten').Visibility -eq 'Collapsed')
    (Teil 'Geprueft').IsChecked = $true; (Teil 'Dieser').IsChecked = $true; Klick 'Dieser' 'Checked'
    Pruefe 'Dieser Server: gewählt steht er in der Liste und verlangt das Häkchen neu' ((Teil 'Liste').Children.Count -eq 1 -and $a.Dieser -eq $true -and (Teil 'Geprueft').IsChecked -eq $false -and (Teil 'Zielkasten').Visibility -eq 'Collapsed' -and (Teil 'ZielTageFeld').Visibility -eq 'Collapsed')
    Klick 'Starten'
    Pruefe 'Dieser Server: Ergebnis im Fenster' ((Teil 'Titel').Text -eq 'Fertig.' -and (Teil 'Untertitel').Text -match '^1 von 1 System gelesen' -and (Dateien $a) -eq 2 -and (Teil 'Nochmals').Visibility -eq 'Collapsed')
    $a = Auftrag 'Verwaltungsserver'; $a.ActiveDirectory = $false; $a.Dieser = $true; Set-Lage @{ Vda = $true }
    Show-Fenster $a
    Pruefe 'Dieser Server: ist er ein Worker, gilt der Zeitraum' ((Teil 'Dieser').IsChecked -eq $true -and (Teil 'ZielTageFeld').Visibility -eq 'Visible')
    (Teil 'ZielTage').Text = '40'; Klick 'Starten'
    Pruefe 'Dieser Server: auch dann werden die Tage geprüft' ((Teil 'Meldung').Text -match '1 bis 30' -and (Dateien $a) -eq 0)

    # Abbruch, während andere Systeme antworten sollten
    $a = Auftrag 'Verwaltungsserver'; $a.ActiveDirectory = $false; $a.Systeme = @(Get-Handsysteme 'FILES01'); Set-Lage @{ Ziele = @{ 'FILES01' = @{ Haengt = $true } } }; $null = Get-Auftraege
    Show-Fenster $a; $script:Bilder = 0
    function Update-Fenster { $script:Bilder++; if ($script:Bilder -eq 3) { Klick 'Abbrechen' } }
    Klick 'Starten'
    Pruefe 'Fenster: Abbruch bei anderen Systemen beendet sie, ohne ZIP' ((Teil 'Titel').Text -eq 'Abgebrochen' -and (Dateien $a) -eq 0 -and @((Get-Auftraege).Liste | Where-Object { -not $_.Entfernt }).Count -eq 0)

    $a = Auftrag 'Worker'; Set-Lage
    function Read-FSLogix { Klick 'Abbrechen'; New-NichtGelesen 'x' }
    Show-Fenster $a; Klick 'Starten'
    Pruefe 'Fenster: Abbruch während des Lesens schreibt nichts' ((Dateien $a) -eq 0 -and (Teil 'Titel').Text -eq 'Abgebrochen' -and $script:Fenster.Offen)
    Klick 'Schliessen'
    Pruefe 'Fenster: Schliessen' (-not $script:Fenster.Offen)
    $a = Auftrag 'Worker'
    function Read-FSLogix { $w = @{ Cancel = $false }; & $script:Fenster.Handler['Closing'] $null $w; $script:Gehalten = $w.Cancel; New-NichtGelesen 'x' }
    Show-Fenster $a; Klick 'Starten'
    Pruefe 'Fenster: Schliessen während des Lesens bricht zuerst sauber ab' ($script:Gehalten -and (Dateien $a) -eq 0)
    . (Join-Path $PSScriptRoot 'Zeitplanfenster.ps1')
    # Kontrolle nach dem Beheben
    Set-Lage @{ Ziele = @{ 'CTX-W003' = @{ Fehler = 'NetworkPathNotFound,PSSessionStateBroken' } } }
    $a = Mit @((Ks 'CTX-W002' 'Worker' 'defender', 'version'), (Ks 'CTX-W003' 'Worker' 'defender', 'version'), (Ks 'CTX-W001' 'Verwaltungsserver' 'ad'))
    Show-Fenster $a
    Pruefe 'Kontrolle im Fenster: Auftrag statt Auswahl' ((Teil 'Titel').Text -eq 'Kontrolle nach dem Beheben' -and (Teil 'Untertitel').Text -match 'vom 31\.12\.2026' -and (Teil 'Auswahl').Visibility -eq 'Collapsed' -and (Teil 'Liste').Children.Count -eq 2 -and (Teil 'Liste').Children[1].FindName('Namen').Text -eq 'CTX-W002, CTX-W003' -and (Teil 'KontrolleWeg').Visibility -eq 'Visible' -and (Teil 'Starten').IsEnabled -eq $false -and (Teil 'VorabPruefen').Visibility -eq 'Visible')
    (Teil 'Geprueft').IsChecked = $true; Klick 'Geprueft' 'Checked'; Klick 'VorabPruefen'
    Pruefe 'Kontrolle im Fenster: Vorab-Prüfung nur für ihre Systeme' (@($script:Vorab).Count -eq 3 -and (Teil 'Kontrollkopf').Visibility -eq 'Collapsed' -and (Teil 'KontrolleWeg').Visibility -eq 'Collapsed')
    Klick 'Zurueck'
    Pruefe 'Kontrolle im Fenster: zurück zum Auftrag' ((Teil 'Titel').Text -eq 'Kontrolle nach dem Beheben' -and (Teil 'Auswahl').Visibility -eq 'Collapsed' -and (Teil 'Kontrollkopf').Visibility -eq 'Visible')
    (Teil 'Geprueft').IsChecked = $true; Klick 'Geprueft' 'Checked'; Klick 'Starten'
    Pruefe 'Kontrolle im Fenster: Ergebnis und fehlendes System' ((Dateien $a) -eq 2 -and (Teil 'Titel').Text -match '^Fertig\.' -and (Teil 'Kontrollkopf').Visibility -eq 'Collapsed' -and (Teil 'Nochmals').Visibility -eq 'Visible')
    Set-Lage; $null = Get-Auftraege; Klick 'Nochmals'; $j = @((Get-Auftraege).Liste)
    Pruefe 'Kontrolle im Fenster: Fehlende nochmals lesen bleibt bei den verlangten Bereichen' ($j.Count -eq 1 -and $j[0].Kurz -eq 'CTX-W003' -and $j[0].Angaben[3] -eq 'defender,version')
    Set-Lage; $a = Mit @($gut); Show-Fenster $a; Klick 'KontrolleWeg'
    Pruefe 'Kontrolle im Fenster: Auftrag weglassen führt zur normalen Auswahl' ((Teil 'Titel').Text -eq 'Das wird auf CTX-W001 gelesen' -and (Teil 'Auswahl').Visibility -eq 'Visible' -and (Teil 'KontrolleWeg').Visibility -eq 'Collapsed' -and (Teil 'Untertitel').Visibility -eq 'Collapsed' -and (Teil 'Liste').Children.Count -eq 11 -and (Teil 'Verzeichnis').IsChecked -eq $true -and -not $script:Auftrag.Kontrolle)
    Set-Lage; $a = Mit @(Ks 'Mandant' 'EntraId' 'entra') @{ Modus = 'EntraId' }; Show-Fenster $a; (Teil 'Geprueft').IsChecked = $true; Klick 'Geprueft' 'Checked'; Klick 'Starten'
    Pruefe 'Kontrolle im Fenster: Entra ID' ((Dateien $a) -eq 2 -and (Teil 'Titel').Text -match '^Fertig\.' -and (Teil 'Spaltenkopf').Visibility -ne 'Collapsed')
    Set-Lage; $a = Mit @($gut) @{ Format = 2 }; Show-Fenster $a
    Pruefe 'Kontrolle im Fenster: ungültiger Auftrag steht als Meldung, gewählt wird wie sonst' ((Teil 'Meldung').Text -match 'neueren App' -and (Teil 'Titel').Text -eq 'Das wird auf CTX-W001 gelesen')
}

if ($ZipOrdner) {
    Copy-Item -LiteralPath $w.Zip -Destination (Join-Path $ZipOrdner 'worker.zip')
    Copy-Item -LiteralPath $v.Zip -Destination (Join-Path $ZipOrdner 'verwaltungsserver.zip')
    Copy-Item -LiteralPath $entrazip -Destination (Join-Path $ZipOrdner 'entra.zip')
}
Remove-Testordner
$stand = Get-Pruefstand
Write-Pruefstand
if ($stand.Fehler) { exit 1 }
