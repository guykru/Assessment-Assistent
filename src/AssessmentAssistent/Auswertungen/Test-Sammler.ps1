# Tests zum Wegwerf-Versuch des Sammlers. Alle Namen, SIDs und Werte sind erfunden.
# Start: pwsh -NoProfile -File Test-Sammler.ps1   (oder powershell.exe unter Windows)
# Die Windows-Befehle sind durch Attrappen ersetzt. Das ersetzt keinen Lauf auf einem echten System.
param([switch]$Eingeschraenkt)

$ErrorActionPreference = 'Stop'
$skript = Join-Path $PSScriptRoot 'Sammler-Versuch.ps1'
$script:fehler = 0; $script:anzahl = 0
function Pruefe([string]$Name, $Bedingung) {
    $script:anzahl++
    if ($Bedingung) { Write-Host "ok      $Name" } else { $script:fehler++; Write-Host "FEHLER  $Name" -ForegroundColor Red }
}

# --- Attrappen (Modul, damit sie auch bei Constrained Language Mode voll laufen) ---
$attrappen = New-Module -Name Attrappen -ScriptBlock {
    $script:lage = @{ Admin = $true; FehltFslogix = $false; Gesperrt = @(); OhneModule = $false; AeltesterTage = 3; Antwort = 'J' }
    function Set-Lage([hashtable]$Neu) { foreach ($k in $Neu.Keys) { $script:lage[$k] = $Neu[$k] } }
    function Fehler([string]$Id, [string]$Kategorie, $Ausnahme) {
        New-Object System.Management.Automation.ErrorRecord($Ausnahme, $Id, $Kategorie, $null)
    }
    function Ereignis([int]$Id, [string]$Provider, $Werte, $Sid) {
        [pscustomobject]@{ Id = $Id; ProviderName = $Provider; TimeCreated = (Get-Date).AddHours(-5); UserId = $Sid; Level = 2
            Properties = @($Werte | ForEach-Object { [pscustomobject]@{ Value = $_ } }) }
    }
    function whoami { if ($script:lage.Admin) { 'Mandatory Label\High S-1-16-12288' } else { 'Mandatory Label\Medium S-1-16-8192' } }
    function Read-Host { $script:lage.Antwort }
    function Get-WinEvent {
        [CmdletBinding()] param($LogName, $ListLog, $ListProvider, $FilterXPath, $MaxEvents, [switch]$Oldest)
        $log = "$LogName$ListLog"
        if ($ListProvider) {
            if ($ListProvider -eq 'Citrix Desktop Service') { $PSCmdlet.ThrowTerminatingError((Fehler 'NoMatchingProvidersFound' 'ObjectNotFound' ([Exception]::new('kein Anbieter')))) }
            return [pscustomobject]@{ Name = $ListProvider }
        }
        if ($script:lage.FehltFslogix -and $log -like '*FSLogix*') { $PSCmdlet.ThrowTerminatingError((Fehler 'NoMatchingLogsFound' 'ObjectNotFound' ([Exception]::new('kein Protokoll auf SRV-GEHEIM01')))) }
        if ($log -in $script:lage.Gesperrt) {
            if ($ListLog) { return [pscustomobject]@{ LogName = $log; RecordCount = $null; IsEnabled = $true; MaximumSizeInBytes = 1MB; LogMode = 'Circular' } }
            # Windows meldet fehlende Rechte teils als «keine Ereignisse»
            $PSCmdlet.ThrowTerminatingError((Fehler 'NoMatchingEventsFound' 'ObjectNotFound' ([Exception]::new('keine Ereignisse'))))
        }
        if ($ListLog) { return [pscustomobject]@{ LogName = $log; RecordCount = 100; IsEnabled = $true; MaximumSizeInBytes = 20MB; LogMode = 'Circular' } }
        if ($Oldest) { $x = Ereignis 1 'x' @() $null; $x.TimeCreated = (Get-Date).AddDays(-1 * $script:lage.AeltesterTage); return $x }
        $treffer = @()
        if ($FilterXPath -like "*'Application Error'*") {
            $w = 'OUTLOOK.EXE', '16.0.1', '0', 'beispiel-addin.dll', '1.0', '0', 'c0000005', '0001', '0x1', '0', 'C:\Users\erika.muster\x\OUTLOOK.EXE', 'C:\Users\erika.muster\beispiel-addin.dll'
            1..3 | ForEach-Object { $treffer += Ereignis 1000 'Application Error' $w $null }
        }
        if ($FilterXPath -like "*'.NET Runtime'*") {
            $treffer += Ereignis 1026 '.NET Runtime' @("Application: beispiel.exe`nFramework Version: v4.0`nDescription: The process was terminated.`nException Info: System.IO.FileNotFoundException: C:\Users\erika.muster\Lohnliste.xlsx`n at X") $null
        }
        if ($FilterXPath -like "*'Outlook'*") {
            $treffer += Ereignis 45 'Outlook' @("Outlook loaded the following add-in(s):`n`nName: A`nDescription: `nProgID: Beispiel.Addin`nGUID: {1}`nBoot Time (Milliseconds): 1200`n`nName: B`nProgID: Zwei.Addin`nBoot Time (Milliseconds): 15") $null
            $treffer += Ereignis 59 'Outlook' @("Outlook disabled the following add-ins`nProgID: Beispiel.Addin`nTime Taken (milliseconds): 719`nDisable Reason: slow") $null
        }
        if ($FilterXPath -like '*User Profiles Service*') { $treffer += Ereignis 1511 'P' @() 'S-1-5-21-1-2-3-1105'; $treffer += Ereignis 1511 'P' @() 'S-1-5-21-1-2-3-1106' }
        if ($FilterXPath -like "*'NETLOGON'*") { $treffer += Ereignis 5719 'NETLOGON' @('GEHEIMDOM', '%%1311', [byte[]](0xE5, 0, 0, 0xC0)) $null }
        if ($FilterXPath -like "*'Service Control Manager'*") { $treffer += Ereignis 7031 'SCM' @('Beispieldienst_1a2b3c', '1') $null; $treffer += Ereignis 7009 'SCM' @('30000', 'Zweitdienst') $null }
        if ($log -like '*FSLogix*') {
            $treffer += Ereignis 26 'F' @("Failed to get computer's group SIDs") $null
            $treffer += Ereignis 26 'F' @('LoadProfile failed for erika.muster on \\SRV-GEHEIM01\profile (0x00000020)') $null
        }
        if (-not $treffer) { $PSCmdlet.ThrowTerminatingError((Fehler 'NoMatchingEventsFound' 'ObjectNotFound' ([Exception]::new('keine')))) }
        $treffer
    }
    function Get-CimInstance { [CmdletBinding()] param($ClassName) [pscustomobject]@{ LastBootUpTime = (Get-Date).AddHours(-30) } }
    function Get-MpPreference { [CmdletBinding()] param()
        $a = if ($script:lage.Admin) { 'C:\Users\erika.muster\Tool', 'D:\Beispiel' } else { 'N/A: Must be an administrator to view exclusions' }
        [pscustomobject]@{ ExclusionPath = @($a); DisableRealtimeMonitoring = $false; ComputerID = 'GEHEIM-ID'; PSComputerName = $null } }
    function Get-MpComputerStatus { [CmdletBinding()] param() [pscustomobject]@{ AMRunningMode = 'Normal'; AntivirusSignatureLastUpdated = (Get-Date); ComputerID = 'GEHEIM-ID' } }
    function Get-ChildItem { [CmdletBinding()] param($Path, $LiteralPath, [switch]$Recurse, [switch]$File, [switch]$Directory, [switch]$Force, $Filter)
        $p = "$Path$LiteralPath"
        if ($p -like 'HKLM:*Uninstall*') { return [pscustomobject]@{ PSPath = 'U1' } }
        if ($p -like 'HKLM:*FSLogix*') { return @(
            [pscustomobject]@{ PSPath = 'F1'; Name = 'HKEY_LOCAL_MACHINE\SOFTWARE\FSLogix\Profiles' }
            [pscustomobject]@{ PSPath = 'F2'; Name = 'HKEY_LOCAL_MACHINE\SOFTWARE\FSLogix\Profiles\Sessions\S-1-5-21-1-2-3-1105' }
            [pscustomobject]@{ PSPath = 'F3'; Name = 'HKEY_LOCAL_MACHINE\SOFTWARE\FSLogix\Profiles\ObjectSpecific\S-1-5-21-1-2-3-1105' }) }
        if ($p -like '\\*') { return @(1..3 | ForEach-Object { [pscustomobject]@{ Name = "{$_$('0' * 7)-0000-0000-0000-000000000000}" } }) }
        Microsoft.PowerShell.Management\Get-ChildItem @PSBoundParameters }
    function Test-Path { [CmdletBinding()] param($Path, $LiteralPath, [Alias('Type')]$PathType)
        $p = "$Path$LiteralPath"
        if ($p -like 'HKLM:*FSLogix*') { return (-not $script:lage.FehltFslogix) }
        if ($p -like 'HKLM:*') { return $true }
        Microsoft.PowerShell.Management\Test-Path @PSBoundParameters }
    function Get-ItemProperty { [CmdletBinding()] param($Path, $LiteralPath)
        switch -Wildcard ("$Path$LiteralPath") {
            'U1' { return [pscustomobject]@{ DisplayName = 'Citrix Virtual Delivery Agent'; DisplayVersion = '2402'; Publisher = 'Citrix'; PSPath = 'U1' } }
            'F1' { return [pscustomobject]@{ Enabled = 1; VHDLocations = @('\\dateiserver\profile'); CCDLocations = 'type=azure,connectionString="DefaultEndpointsProtocol=https;AccountKey=GEHEIMSCHLUESSEL=="'; PSPath = 'F1' } }
            'F2' { return [pscustomobject]@{ ProfilePath = 'C:\Users\erika.muster'; PSPath = 'F2' } }
            'F3' { return [pscustomobject]@{ Enabled = 0; PSPath = 'F3' } }
            default { return [pscustomobject]@{ ProductName = 'Windows Server'; CurrentBuild = '20348'; UBR = 1; RegisteredOwner = 'erika.muster' } }
        } }
    function Import-Module { [CmdletBinding()] param($Name)
        if ($script:lage.OhneModule) { $PSCmdlet.ThrowTerminatingError((Fehler 'Modules_ModuleNotFound' 'ResourceUnavailable' ([IO.FileNotFoundException]::new('Modul auf SRV-GEHEIM01 fehlt')))) } }
    function Get-GPO { [CmdletBinding()] param([switch]$All) 1..2 | ForEach-Object { [pscustomobject]@{ Id = "$_$('0' * 7)-0000-0000-0000-000000000000"; DisplayName = "GPO $_" } } }
    function Get-GPOReport { [CmdletBinding()] param($Guid, $ReportType)
        if ($Guid -like '2*') { $PSCmdlet.ThrowTerminatingError((Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('GPO 2 gesperrt')))) }
        '<?xml version="1.0" encoding="utf-16"?><GPO xmlns="urn:a" xmlns:t="urn:t"><Owner><t:SID>S-1-5-21-1-2-3-1105</t:SID><t:Name xmlns="urn:z">DOM\erika.muster</t:Name></Owner><G><t:SID>S-1-5-21-1-2-3-512</t:SID><t:Name>DOM\Domain Admins</t:Name></G><Properties cpassword="GEHEIMPW" userName="hans.beispiel"/><FilterUser bool="AND" name="DOM\hans.beispiel" sid="S-1-5-21-1-2-3-1106"/><Members><Member name="DOM\hans.beispiel" action="ADD" sid=""/></Members></GPO>' }
    function Get-ADDomain { [CmdletBinding()] param() [pscustomobject]@{ DomainSID = 'S-1-5-21-1-2-3'; DomainMode = 'Windows2016Domain'; DNSRoot = 'beispiel.test' } }
    function Get-ADForest { [CmdletBinding()] param() [pscustomobject]@{ ForestMode = 'Windows2016Forest'; Domains = @('beispiel.test') } }
    function Get-ADDefaultDomainPasswordPolicy { [CmdletBinding()] param() [pscustomobject]@{ MinPasswordLength = 8; MaxPasswordAge = [timespan]'42.00:00:00' } }
    function Get-ADFineGrainedPasswordPolicy { [CmdletBinding()] param($Filter) }
    function Get-ADDomainController { [CmdletBinding()] param($Filter) [pscustomobject]@{ OperatingSystem = 'Windows Server 2022'; IsGlobalCatalog = $true; IsReadOnly = $false } }
    function Get-ADGroup { [CmdletBinding()] param($Identity, $Properties) [pscustomobject]@{ Name = 'Gruppe'; member = @('CN=erika.muster', 'CN=hans.beispiel') } }
    function Get-ADUser { [CmdletBinding()] param($Identity, $Properties) [pscustomobject]@{ PasswordLastSet = (Get-Date).AddDays(-900) } }
    function Get-ADTrust { [CmdletBinding()] param($Filter) }
    Export-ModuleMember -Function *
}
Microsoft.PowerShell.Core\Import-Module $attrappen -Force -Global -DisableNameChecking
$env:COMPUTERNAME = 'SRV-GEHEIM01'; $env:USERNAME = 'erika.muster'; $env:USERDNSDOMAIN = 'geheim.test'; $env:USERDOMAIN = 'GEHEIMDOM'

$basis = Join-Path ([IO.Path]::GetTempPath()) ('sammlertest_' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $basis
function Lauf([string]$Modus, [hashtable]$Lage) {
    Set-Lage (@{ Admin = $true; FehltFslogix = $false; Gesperrt = @(); OhneModule = $false; AeltesterTage = 3; Antwort = 'J' })
    Set-Lage $Lage
    $ziel = Join-Path $basis ([guid]::NewGuid().ToString('N')); $null = New-Item -ItemType Directory -Path $ziel
    $null = Start-Sammler -Modus $Modus -Tage 14 -Zielordner $ziel 6>&1
    $r = @{ Ziel = $ziel; Dateien = @(Microsoft.PowerShell.Management\Get-ChildItem $ziel); Bericht = ''; Alles = '' }
    $b = $r.Dateien | Where-Object Name -like 'Testbericht*'; if ($b) { $r.Bericht = Get-Content $b.FullName -Raw }
    $z = $r.Dateien | Where-Object Name -like '*.zip'
    if ($z) {
        $r.Aus = Join-Path $ziel 'aus'; Expand-Archive $z.FullName $r.Aus
        $r.Alles = (Microsoft.PowerShell.Management\Get-ChildItem $r.Aus -Recurse -File | ForEach-Object { Get-Content $_.FullName -Raw }) -join "`n"
    }
    $r
}
function Json($R, $Datei) { Get-Content (Join-Path $R.Aus $Datei) -Raw | ConvertFrom-Json }

if ($Eingeschraenkt) { $ExecutionContext.SessionState.LanguageMode = 'ConstrainedLanguage' }
. $skript
if ($Eingeschraenkt) {
    # Nur prüfen, ob das Skript selbst durchläuft. Auswertung im vollen Modus.
    $z = Join-Path $basis 'clm'; $null = New-Item -ItemType Directory -Path $z
    foreach ($m in 'Worker', 'Verwaltungsserver') { Start-Sammler -Modus $m -Tage 14 -Zielordner $z 6>&1 | Out-Null }
    $t = Get-Content (Join-Path $z 'Testbericht*') | Out-String
    $gelesen = [regex]::Matches($t, '(?m)^\[gelesen\]').Count
    Pruefe 'Beide Modi laufen im Constrained Language Mode durch' ($t -match 'Sprachmodus: ConstrainedLanguage' -and $gelesen -ge 20)
    Pruefe 'Nur das Fenster ist durch den Sprachmodus blockiert' ([regex]::Matches($t, 'Durch Constrained Language Mode blockiert').Count -eq 1)
    exit $script:fehler
}

# --- Worker ---
$w = Lauf 'Worker' @{}
Pruefe 'Worker: genau ein ZIP und ein Testbericht, kein Arbeitsordner übrig' (@($w.Dateien).Count -eq 2 -and $w.Aus)
$e = Json $w 'ereignisse.json'
$crash = @($e.Gruppen | Where-Object Id -eq 1000)
Pruefe 'Abstürze gruppiert mit Programm, Modul, Code' ($crash.Count -eq 1 -and $crash[0].Anzahl -eq 3 -and $crash[0].Programm -eq 'OUTLOOK.EXE' -and $crash[0].Modul -eq 'beispiel-addin.dll' -and $crash[0].Code -eq '0xC0000005')
$net = @($e.Gruppen | Where-Object Id -eq 1026)[0]
Pruefe '.NET: nur Programm und Ausnahmetyp' ($net.Programm -eq 'beispiel.exe' -and $net.Code -eq 'System.IO.FileNotFoundException')
$add = @($e.Gruppen | Where-Object { $_.Id -eq 45 -and $_.Programm -eq 'Beispiel.Addin' })[0]
Pruefe 'Outlook 45: Add-in mit Ladezeit' ($add.MaxMillisekunden -eq 1200)
Pruefe 'Outlook 59: abgeschaltetes Add-in' (@($e.Gruppen | Where-Object { $_.Id -eq 59 -and $_.Programm -eq 'Beispiel.Addin' }).Count -eq 1)
Pruefe '1511: zwei Ereignisse, zwei Benutzer, nur gezählt' (@($e.Gruppen | Where-Object { $_.Id -eq 1511 -and $_.Anzahl -eq 2 -and $_.AnzahlBenutzer -eq 2 }).Count -eq 1)
Pruefe '5719: Code aus Binärdaten' (@($e.Gruppen | Where-Object { $_.Id -eq 5719 -and $_.Code -eq '0xC00000E5' }).Count -eq 1)
Pruefe 'Dienste: Name ohne Sitzungsanhang, 7009 an zweiter Stelle' (@($e.Gruppen | Where-Object { $_.Id -eq 7031 -and $_.Programm -eq 'Beispieldienst' }).Count -eq 1 -and @($e.Gruppen | Where-Object { $_.Id -eq 7009 -and $_.Programm -eq 'Zweitdienst' }).Count -eq 1)
$f = @($e.Gruppen | Where-Object Id -eq 26)
Pruefe 'FSLogix 26: bekannter Text erkannt, sonst nur Code' ($f.Count -eq 2 -and @($f | Where-Object Textklasse -eq 'Gruppen-SIDs des Computers').Count -eq 1 -and @($f | Where-Object Code -eq '0x00000020').Count -eq 1)
Pruefe 'Ältester Eintrag pro Protokoll und pro Worker' (@($e.Protokolle | Where-Object { -not $_.AeltesterEintrag }).Count -eq 0 -and $e.AeltesterEintrag -and $e.LetzterStart)
Pruefe 'Verkürzter Zeitraum ausgewiesen' ($e.Protokolle[0].ZeitraumVerkuerzt -eq $true -and $w.Bericht -match '3\.0 Tage')
Pruefe 'Citrix-Quelle fehlt: nicht gelesen statt null Ereignisse' ($w.Bericht -match '(?m)^\[nicht gelesen\] Ereignisse: Citrix Desktop Service')
Pruefe 'Recht nur nennen, wenn eines fehlt' ($w.Bericht -notmatch 'Quelle auf diesem System nicht vorhanden\r?\n\s+Vermutlich nötig')
Pruefe 'FSLogix: Sitzungen ausgelassen, Einstellungen gelesen' ($w.Alles -match 'VHDLocations' -and $w.Alles -notmatch 'Sessions')
Pruefe 'ZIP Worker ohne Personen, Schlüssel, Dokumentnamen, ComputerID' ($w.Alles -notmatch 'erika|hans\.|GEHEIMSCHLUESSEL|Lohnliste|S-1-5-21-1|GEHEIM-ID|RegisteredOwner')
Pruefe 'Testbericht ohne Server-, Domänen-, Benutzernamen und Werte' ($w.Bericht -and $w.Bericht -notmatch 'GEHEIM|erika|hans|OUTLOOK\.EXE|beispiel|dateiserver|S-1-5-21')
$ps = Get-Content (Join-Path $w.Aus 'pruefsummen.txt') | Where-Object { $_ -match '^[0-9A-F]{64}  ' }
$falsch = @($ps | Where-Object { $h, $n = $_ -split '  ', 2; (Get-FileHash (Join-Path $w.Aus $n)).Hash -ne $h })
Pruefe 'Prüfsummen für alle Dateien und korrekt' ($ps.Count -eq @(Microsoft.PowerShell.Management\Get-ChildItem $w.Aus -Recurse -File).Count - 1 -and $falsch.Count -eq 0)

# --- Worker ohne Rechte und ohne FSLogix ---
$o = Lauf 'Worker' @{ Admin = $false; FehltFslogix = $true; Gesperrt = @('System') }
Pruefe 'Ohne Administrator: Defender teilweise, mit Grund' ($o.Bericht -match '(?m)^\[teilweise\] Defender' -and $o.Bericht -match 'Ausschlüsse')
Pruefe 'FSLogix fehlt: nicht gelesen' ($o.Bericht -match '(?m)^\[nicht gelesen\] FSLogix' -and $o.Bericht -match '(?m)^\[nicht gelesen\] Ereignisse: FSLogix')
Pruefe 'Gesperrtes Protokoll gilt nicht als null Ereignisse' ($o.Bericht -match '(?m)^\[nicht gelesen\] Ereignisse: Service Control Manager')
Pruefe 'Bericht nennt fehlende Administratorrechte' ($o.Bericht -match 'Als Administrator gestartet: nein')

# --- Verwaltungsserver ---
$v = Lauf 'Verwaltungsserver' @{}
Pruefe 'GPO: lesbare gespeichert, gesperrte als teilweise' (@(Microsoft.PowerShell.Management\Get-ChildItem (Join-Path $v.Aus 'gpo')).Count -eq 1 -and $v.Bericht -match '(?m)^\[teilweise\] Gruppenrichtlinien')
Pruefe 'GPO: SYSVOL-Abgleich meldet Lücke' ($v.Bericht -match 'SYSVOL')
$x = [xml](Get-Content (Microsoft.PowerShell.Management\Get-ChildItem (Join-Path $v.Aus 'gpo')).FullName -Raw)
Pruefe 'GPO: XML gültig, Domain Admins bleibt' ($x.GPO -and $v.Alles -match 'Domain Admins')
Pruefe 'ZIP Verwaltungsserver ohne Personen und Kennwörter' ($v.Alles -notmatch 'erika|hans\.|GEHEIMPW|S-1-5-21-1-2-3-11')
Pruefe 'AD: leere Kennwortrichtlinien nicht als gesichert ausgewiesen' ($v.Bericht -match '(?m)^\[teilweise\] AD: Feinabgestufte')
Pruefe 'AD: Gruppen nur als Anzahl' (@((Json $v 'ad-gruppen.json').Gruppen)[0].DirekteMitglieder -eq 2)
$n = Lauf 'Verwaltungsserver' @{ OhneModule = $true }
Pruefe 'Module fehlen: nicht gelesen mit Grund' ($n.Bericht -match '(?m)^\[nicht gelesen\] Gruppenrichtlinien' -and $n.Bericht -match 'Modul fehlt' -and $n.Bericht -notmatch 'GEHEIM')

# --- Rückfrage ---
$a = Lauf 'Worker' @{ Antwort = 'n' }
Pruefe 'Ohne J wird nichts gelesen und nichts geschrieben' ($a.Dateien.Count -eq 0)

# --- Skript selbst: nur lesend, kein Netz, Syntax von 5.1 ---
$tok = $null; $err = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($skript, [ref]$tok, [ref]$err)
Pruefe 'Skript ohne Syntaxfehler' ($err.Count -eq 0)
$eigene = $ast.FindAll({ $args[0] -is [Management.Automation.Language.FunctionDefinitionAst] }, $true).Name
$befehle = $ast.FindAll({ $args[0] -is [Management.Automation.Language.CommandAst] }, $true) | ForEach-Object { $_.GetCommandName() } | Where-Object { $_ -and $_ -notin $eigene } | Sort-Object -Unique
# Schreibende Befehle, die nur den eigenen Ausgabeordner betreffen
$erlaubt = 'New-Item', 'Set-Content', 'Remove-Item', 'Compress-Archive', 'Set-StrictMode', 'Import-Module', 'whoami',
    'Add-Type', 'New-Object',   # nur für den Fenstertest
    'Write-Host', 'Read-Host', 'Where-Object', 'ForEach-Object', 'Sort-Object', 'Select-Object', 'Out-String', 'Join-Path', 'Split-Path', 'Test-Path', 'ConvertTo-Json'
$fremd = @($befehle | Where-Object { $_ -notlike 'Get-*' -and $_ -notin $erlaubt })
Pruefe "Nur lesende Befehle ($($fremd -join ', '))" ($fremd.Count -eq 0)
$typ = @($ast.FindAll({ $args[0] -is [Management.Automation.Language.CommandAst] -and $args[0].GetCommandName() -in 'Add-Type', 'New-Object' }, $true) | ForEach-Object { $_.Extent.Text })
Pruefe 'Add-Type und New-Object nur für den Fenstertest' ($typ.Count -eq 2 -and $typ -contains 'Add-Type -AssemblyName PresentationFramework' -and $typ -contains 'New-Object -TypeName System.Windows.Window')
$neu = @($tok | Where-Object { $_.Kind -in 'QuestionMark', 'QuestionQuestion', 'QuestionQuestionEquals', 'QuestionDot', 'AndAnd', 'OrOr' })
Pruefe 'Keine Syntax, die erst ab PowerShell 7 geht' ($neu.Count -eq 0)
$bytes = [IO.File]::ReadAllBytes($skript)
Pruefe 'UTF-8 mit BOM (sonst liest 5.1 Umlaute falsch)' ($bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)

Microsoft.PowerShell.Management\Remove-Item $basis -Recurse -Force
Write-Host "`n$script:anzahl Prüfungen, $script:fehler Fehler"
exit [int]($script:fehler -gt 0)
