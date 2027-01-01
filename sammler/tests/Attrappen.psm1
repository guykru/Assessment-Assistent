# Ersatz für die Befehle von Windows und Hilfen für die Tests. Alle Namen, SIDs und Werte sind erfunden.
# Als Modul geladen, damit alles auch bei Constrained Language Mode voll läuft.
$script:fehler = 0; $script:anzahl = 0

function Pruefe([string]$Name, $Bedingung) {
    $script:anzahl++
    if ($Bedingung) { Microsoft.PowerShell.Utility\Write-Host "ok      $Name" }
    else { $script:fehler++; Microsoft.PowerShell.Utility\Write-Host "FEHLER  $Name" -ForegroundColor Red }
}
function Get-Pruefstand { @{ Anzahl = $script:anzahl; Fehler = $script:fehler } }
function Write-Pruefstand { Microsoft.PowerShell.Utility\Write-Host "`n$script:anzahl Prüfungen, $script:fehler Fehler" }

$script:basis = Join-Path ([IO.Path]::GetTempPath()) ('sammlertest_' + [guid]::NewGuid().ToString('N'))
function New-Testordner { (Microsoft.PowerShell.Management\New-Item -ItemType Directory -Path (Join-Path $script:basis ([guid]::NewGuid().ToString('N')))).FullName }
function Remove-Testordner { Microsoft.PowerShell.Management\Remove-Item -LiteralPath $script:basis -Recurse -Force }

# --- Prüfungen am Quelltext des Sammlers ---

function Read-Quelltext([string]$Text) {
    $tok = $null; $err = $null
    $ast = [Management.Automation.Language.Parser]::ParseInput($Text, [ref]$tok, [ref]$err)
    @{ Ast = $ast; Token = $tok; Syntaxfehler = @($err) }
}
function Find-Ast($Ast, [string]$Art) { @($Ast.FindAll({ $args[0].GetType().Name -eq $Art }.GetNewClosure(), $true)) }
function Get-Funktion($Knoten) {
    while ($Knoten) {
        if ($Knoten -is [Management.Automation.Language.FunctionDefinitionAst]) { return $Knoten.Name }
        $Knoten = $Knoten.Parent
    }
    ''
}

# Jede Prüfung liefert die Verstösse als Text. Leer heisst bestanden.
function Get-FremdeBefehle($Quelltext, $Liste) {
    $eigene = (Find-Ast $Quelltext.Ast 'FunctionDefinitionAst').Name
    foreach ($c in Find-Ast $Quelltext.Ast 'CommandAst') {
        $name = $c.GetCommandName(); $in = Get-Funktion $c
        if (-not $name) {
            if ("$($c.CommandElements[0].Extent.Text)" -ne $Liste.Berechnet[$in]) { "berechnet in «$in»: $($c.Extent.Text)" }
        }
        elseif ($Liste.NurIn.ContainsKey($name)) { if ($Liste.NurIn[$name] -notcontains $in) { "$name in «$in»" } }
        elseif (($Liste.Lesend + $Liste.Hilfen + $eigene) -notcontains $name) { $name }
    }
    foreach ($r in Find-Ast $Quelltext.Ast 'FileRedirectionAst') { "Umleitung in Datei: $($r.Extent.Text)" }
}
function Get-FremdeTypen($Quelltext, $Liste) {
    foreach ($art in 'TypeExpressionAst', 'TypeConstraintAst', 'AttributeAst') {
        foreach ($t in Find-Ast $Quelltext.Ast $art) {
            $n = $t.TypeName.FullName
            if ($Liste.TypenNurIn.ContainsKey($n)) { if ($Liste.TypenNurIn[$n] -notcontains (Get-Funktion $t)) { "$n in «$(Get-Funktion $t)»" } }
            elseif ($Liste.Typen -notcontains $n) { $n }
        }
    }
    foreach ($c in Find-Ast $Quelltext.Ast 'CommandAst') {
        if ($c.GetCommandName() -eq 'New-Object') {
            # Mit Argumenten steht der Typ nach -TypeName und darf nur in der genannten Funktion vorkommen
            $n = "$($c.CommandElements[-1].Extent.Text)"; if ("$($c.CommandElements[1].Extent.Text)" -eq '-TypeName') { $n = "$($c.CommandElements[2].Extent.Text)" }
            if ($Liste.TypenNurIn.ContainsKey($n)) { if ($Liste.TypenNurIn[$n] -notcontains (Get-Funktion $c)) { "$n in «$(Get-Funktion $c)»" } }
            elseif ($Liste.Typen -notcontains $n) { $c.Extent.Text }
        }
        if ($c.GetCommandName() -eq 'Add-Type' -and $c.Extent.Text -notmatch '^Add-Type -AssemblyName \w+(, \w+)*$') { $c.Extent.Text }
    }
    foreach ($m in Find-Ast $Quelltext.Ast 'InvokeMemberExpressionAst') {
        $statisch = $m.Static
        $name = "$($m.Member.Extent.Text)"
        if ($statisch) { $name = "$($m.Expression.Extent.Text)::$name" }
        if ($Liste.Methoden -notcontains $name) { $name }
    }
}
# Die Stellen mit Netzzugriff stehen wörtlich fest: nur GET, zum Delivery Controller ohne Umleitung. Vom Modul Microsoft Graph sind nur vier Befehle erlaubt
function Get-FremdeAnfragen($Quelltext) {
    $fest = 'Invoke-WebRequest -Uri "$Basis$Abfrage" -Method Get -UseBasicParsing -UseDefaultCredentials -MaximumRedirection 0 -TimeoutSec 60 @direkt'
    $ziel = 'Invoke-Command -ComputerName $Name -FilePath $script:Skript -ArgumentList $Art, $Tage, $Vermutung, $Nur -SessionOption $option -AsJob'
    $option = 'New-PSSessionOption -NoMachineProfile -OpenTimeout 30000 -CancelTimeout 10000 -ProxyAccessType NoProxyServer'
    $mg = @{ 'Connect-MgGraph -ContextScope Process -NoWelcome' = 'Connect-Mandant'; 'Get-MgContext' = 'Connect-Mandant'; 'Disconnect-MgGraph' = 'Disconnect-Mandant'
        'Invoke-MgGraphRequest -Method GET -Uri $adresse -OutputType Hashtable' = 'Get-Graph' }
    foreach ($c in Find-Ast $Quelltext.Ast 'CommandAst') {
        if ($c.GetCommandName() -match '^(Invoke-(WebRequest|RestMethod)|iwr|irm|curl|wget|Start-BitsTransfer)$' -and ($c.Extent.Text -ne $fest -or (Get-Funktion $c) -ne 'Get-CitrixSeite')) { $c.Extent.Text }
        # Auf andere Systeme geht nur dieses Skript, ohne Profil, ohne Proxy und ohne Kennwort
        if ($c.GetCommandName() -match '^(Invoke-Command|icm|New-PSSession|Enter-PSSession|Start-Job)$' -and $c.Extent.Text -ne $ziel) { $c.Extent.Text }
        if ($c.GetCommandName() -eq 'New-PSSessionOption' -and $c.Extent.Text -ne $option) { $c.Extent.Text }
        if ($c.GetCommandName() -match '^\w+-Mg' -and $mg[$c.Extent.Text] -ne (Get-Funktion $c)) { $c.Extent.Text }
    }
}
function Get-NeueSyntax($Quelltext) {
    $Quelltext.Token | Where-Object { $_.Kind -in 'QuestionMark', 'QuestionQuestion', 'QuestionQuestionEquals', 'QuestionDot', 'QuestionLBracket', 'AndAnd', 'OrOr' } | ForEach-Object { "Zeile $($_.Extent.StartLineNumber): $($_.Text)" }
    foreach ($c in Find-Ast $Quelltext.Ast 'CommandAst') { if ($c.GetCommandName() -eq 'ForEach-Object' -and $c.Extent.Text -match '\s-Parallel\b') { $c.Extent.Text } }
}
function Get-Unbenutzt($Quelltext, $Liste) {
    $benutzt = @(Find-Ast $Quelltext.Ast 'CommandAst' | ForEach-Object { $_.GetCommandName() })
    @($Liste.Lesend) + @($Liste.Hilfen) + @($Liste.NurIn.Keys) | Where-Object { $benutzt -notcontains $_ }
}
function Get-Schreibweise([string]$Datei) {
    $b = [IO.File]::ReadAllBytes($Datei); $t = [Text.Encoding]::UTF8.GetString($b)
    if ($b[0] -ne 0xEF -or $b[1] -ne 0xBB -or $b[2] -ne 0xBF) { 'BOM fehlt' }
    if ($t -match '(?<!\r)\n') { 'einzelnes LF' }
}

# --- Attrappen für Windows ---

$env:COMPUTERNAME = 'CTX-W001'; $env:USERNAME = 'erika.muster'; $env:USERDNSDOMAIN = 'geheim.test'; $env:USERDOMAIN = 'GEHEIMDOM'; $env:USERPROFILE = $script:basis

function New-Objekt([hashtable]$Werte) { [pscustomobject]$Werte }
function New-Fehler([string]$Id, [string]$Kategorie, $Ausnahme) { New-Object System.Management.Automation.ErrorRecord($Ausnahme, $Id, $Kategorie, $null) }
function New-Ausnahme([string]$Text, [int]$Code) { [Runtime.InteropServices.COMException]::new($Text, $Code) }

# Zustand des vorgetäuschten Systems. Set-Lage ohne Angabe stellt den Normalfall her.
$script:lage = @{}
function Set-Lage([hashtable]$Neu) {
    $script:lage = @{ Admin = $true; DefenderAus = $false; ZustandAus = $false; FslogixFehlt = $false; FslogixGesperrt = $false; EntraUnlesbar = $false; OrdnerVerborgen = $false; OfficeFehlt = $false
        Gesperrt = @(); LogFehlt = @(); LeeresLog = @(); AeltesterTage = 40; LueckeVorStart = $false; Viele = $false; NichtErreichbar = @()
        Antworten = @(); ModulFehlt = $false; GpoGesperrt = $false; Verwaist = 0; SysvolGesperrt = $false; RichtlinieGesperrt = $false; OhneRichtlinie = $false }
    if ($Neu) { foreach ($k in $Neu.Keys) { $script:lage[$k] = $Neu[$k] } }
}
Set-Lage

function whoami { if ($script:lage.Admin) { 'Mandatory Label\High S-1-16-12288' } else { 'Mandatory Label\Medium S-1-16-8192' } }
function Get-MpPreference { [CmdletBinding()] param()
    if ($script:lage.Weich) { $PSCmdlet.WriteError((Get-Weich)); return }
    if ($script:lage.DefenderAus) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'HRESULT 0x800106ba' 'NotSpecified' (New-Ausnahme 'aus auf GEHEIM' 0))) }
    $pfade = @('C:\Users\erika.muster\Werkzeug'); if (-not $script:lage.Admin) { $pfade = @('N/A: Must be an administrator to view exclusions') }
    $ordner = 'C:\Windows'; if ($script:lage.OrdnerVerborgen) { $ordner = 'N/A: Controlled folder access is disabled' }
    New-Objekt @{ ExclusionPath = $pfade; ControlledFolderAccessDefaultProtectedFolders = $ordner; DisableRealtimeMonitoring = $false; MAPSReporting = [byte]2; AttackSurfaceReductionRules_Actions = [byte[]](1, 2, 0); ComputerID = 'GEHEIM-ID'; PSComputerName = $null; CimClass = 'x' } }
function Get-MpComputerStatus { [CmdletBinding()] param()
    if ($script:lage.DefenderAus -or $script:lage.ZustandAus) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'HRESULT 0x800106ba' 'NotSpecified' (New-Ausnahme 'aus' 0))) }
    New-Objekt @{ AMRunningMode = 'Normal'; AntivirusSignatureLastUpdated = (Get-Date); ComputerID = 'GEHEIM-ID' } }
function Get-CimInstance { [CmdletBinding()] param($ClassName, $Namespace, $Filter)
    if ($script:lage.CimGesperrt -contains $ClassName) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('GEHEIM')))) }
    if ($ClassName -eq 'Win32_LogicalDisk') {
        $alle = @(@{ DeviceID = 'C:'; DriveType = 3; Size = [uint64]136365211648; FreeSpace = [uint64]4080009216; VolumeName = 'GEHEIM' }, @{ DeviceID = 'E:'; DriveType = 5; Size = [uint64]1; FreeSpace = [uint64]0 }) + @($script:lage.Laufwerke | Where-Object { $_ })
        return $alle | Where-Object { $Filter -ne 'DriveType=3' -or $_.DriveType -eq 3 } | ForEach-Object { New-Objekt $_ }
    }
    if ($ClassName -eq 'Win32_PingStatus') {
        if ($Filter -notmatch "^Address='([^']+)' AND Timeout=1000$") { throw 'falsche Abfrage' }
        $script:pings += $Matches[1]; $kurz = ($Matches[1] -split '\.')[0].ToUpper()
        return New-Objekt @{ StatusCode = $(if ($script:lage.Ping -contains $kurz) { [uint32]0 } else { [uint32]11010 }) }
    }
    if ($ClassName -eq 'RSOP_GPO') {
        if ($Namespace -ne 'root\rsop\computer') { throw 'falscher Namensraum' }
        if ($script:lage.RsopLeer) { return }
        New-Objekt @{ guidName = '{10000000-0000-0000-0000-00000000000A}'; name = 'GEHEIM'; enabled = $true; accessDenied = $false; filterAllowed = $true }
        New-Objekt @{ guidName = '{20000000-0000-0000-0000-000000000000}'; enabled = $true; accessDenied = $true; filterAllowed = $true }
        New-Objekt @{ guidName = '{30000000-0000-0000-0000-000000000000}'; enabled = $true; accessDenied = $false; filterAllowed = $false }
        New-Objekt @{ guidName = '{40000000-0000-0000-0000-000000000000}'; enabled = $false; accessDenied = $false; filterAllowed = $true }
        return New-Objekt @{ guidName = 'Local Group Policy'; enabled = $true; accessDenied = $false; filterAllowed = $true }
    }
    if ($ClassName -like 'Win32_PageFile*') { return $script:lage[$ClassName] | Where-Object { $_ } | ForEach-Object { New-Objekt $_ } }
    if ($ClassName -eq 'Win32_TerminalServiceSetting') { return New-Objekt @{ TerminalServerMode = [uint32]$(if ($script:lage.Einzelplatz) { 0 } else { 1 }) } }
    if ($ClassName -eq 'Win32_QuickFixEngineering') {
        if ($script:lage.UpdatesGesperrt) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('gesperrt')))) }
        return 'KB5055526', 'KB5049983', 'File 1' | ForEach-Object { New-Objekt @{ HotFixID = $_; InstalledBy = 'GEHEIMDOM\erika.muster' } }
    }
    if ($ClassName -eq 'Win32_OptionalFeature') {
        if ($Filter -ne "Name='SMB1Protocol' OR Name='SMB1Protocol-Server'") { throw 'falsche Abfrage' }
        $script:smb1fragen++; if ($script:lage.Smb1TeilLeer) { return }; $teile = @(New-Objekt @{ Name = 'SMB1Protocol'; InstallState = [uint32]$(if ($script:lage.Smb1Teil) { 1 } else { 2 }) })
        if ($null -ne $script:lage.Smb1Server) { $teile += New-Objekt @{ Name = 'SMB1Protocol-Server'; InstallState = [uint32]$(if ($script:lage.Smb1Server) { 1 } else { 2 }) } }; return $teile
    }
    if ($ClassName -eq 'Win32_Service' -and $Filter) {
        if ($Filter -ne "Name='Spooler'") { throw 'falsche Abfrage' }
        if ($script:lage.Spooler) { New-Objekt @{ Name = 'Spooler'; StartMode = $script:lage.Spooler[0]; State = $script:lage.Spooler[1]; StartName = 'GEHEIM' } }
        return
    }
    if ($ClassName -eq 'Win32_Service') {
        if ($script:lage.DiensteGesperrt) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('gesperrt')))) }
        New-Objekt @{ Name = 'SysMain'; StartMode = 'Auto'; State = 'Running'; StartName = 'GEHEIMDOM\erika.muster'; PathName = 'C:\GEHEIM\x.exe -k' }
        New-Objekt @{ Name = 'CDPUserSvc'; StartMode = 'Auto'; State = 'Stopped' }
        New-Objekt @{ Name = 'CDPUserSvc_3f2a1'; StartMode = 'Auto'; State = 'Running' }
        New-Objekt @{ Name = 'CDPUserSvc_4b7c2'; StartMode = 'Auto'; State = 'Stopped' }
        return New-Objekt @{ Name = 'VSS'; StartMode = 'Manual'; State = 'Stopped' }
    }
    if ($ClassName -eq 'Win32_NTDomain') {
        New-Objekt @{ Name = 'Domain: CTX-W001'; DomainName = $null; DomainControllerName = $null }
        New-Objekt @{ DomainName = 'FREMD'; DomainControllerName = '\\DC77'; ClientSiteName = $null; DcSiteName = 'Fern'; DSGlobalCatalogFlag = $true }
        if ($script:lage.OhneDc) { return }
        return New-Objekt @{ DomainName = 'GEHEIM'; DomainControllerName = '\\DC01'; ClientSiteName = 'Hauptsitz'; DcSiteName = $(if ($script:lage.DcSite) { $script:lage.DcSite } else { 'Hauptsitz' }); DSGlobalCatalogFlag = -not $script:lage.OhneKatalog }
    }
    if ($ClassName -eq 'Win32_ComputerSystem') { return New-Objekt @{ PartOfDomain = -not $script:lage.OhneDomaene; Domain = 'geheim.test'; UserName = 'GEHEIMDOM\erika.muster' } }
    New-Objekt @{ LastBootUpTime = (Get-Date).AddHours(-30); TotalVisibleMemorySize = [uint64]33554432; CSName = 'GEHEIM' } }

$script:smb1fragen = 0
function Get-Smb1fragen { $n = $script:smb1fragen; $script:smb1fragen = 0; $n }
# Wie die Befehle von Windows aus Modulen: meldet «Zugriff verweigert», ohne selbst abzubrechen
function Get-Weich { New-Fehler 'Windows System Error 5' 'PermissionDenied' ([UnauthorizedAccessException]::new('GEHEIM')) }
function Get-SmbServerConfiguration { [CmdletBinding()] param()
    if ($script:lage.Weich) { $PSCmdlet.WriteError((Get-Weich)); return }
    if ($script:lage.SmbLeer) { return }
    if ($script:lage.SmbFehlt) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('GEHEIM')))) }
    New-Objekt @{ EnableSMB1Protocol = [bool]$script:lage.Smb1; RequireSecuritySignature = [bool]$script:lage.Signatur; ServerHidden = 'GEHEIM' } }
function Get-SmbClientConfiguration { [CmdletBinding()] param() if ($script:lage.Weich) { $PSCmdlet.WriteError((Get-Weich)); return }; New-Objekt @{ RequireSecuritySignature = [bool]$script:lage.Signatur; EnableSecuritySignature = $true } }
function Get-NetFirewallProfile { [CmdletBinding()] param($PolicyStore)
    if ($PolicyStore -ne 'ActiveStore') { throw 'falscher Speicher' }
    if ($script:lage.Weich) { $PSCmdlet.WriteError((Get-Weich)); return }
    if ($script:lage.FirewallFehlt) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('GEHEIM')))) }
    'Domain', 'Private', 'Public' | ForEach-Object { New-Objekt @{ Name = $_; Enabled = $(if ($script:lage.FirewallAus -contains $_) { 'False' } else { 'True' }); LogFileName = 'GEHEIM' } } }

# Aufgabenplanung für den Zeitplan. «Aufgabe» ist die eigene Aufgabe, «Aufgabenrufe» merkt sich jede Änderung.
$script:aufgabenrufe = @()
function Get-Aufgabenrufe { $a = $script:aufgabenrufe; $script:aufgabenrufe = @(); $a }
function New-ScheduledTaskAction { [CmdletBinding()] param($Execute, $Argument) New-Objekt @{ Execute = $Execute; Arguments = $Argument } }
function New-ScheduledTaskTrigger { [CmdletBinding()] param([switch]$Weekly, [DayOfWeek[]]$DaysOfWeek, [datetime]$At)
    $n = 0; foreach ($d in $DaysOfWeek) { $n += [Math]::Pow(2, [int]$d) }; New-Objekt @{ DaysOfWeek = [int]$n; StartBoundary = $At.ToString('yyyy-MM-ddTHH:mm:ss') + '+01:00'; Weekly = [bool]$Weekly } }
function New-ScheduledTaskPrincipal { [CmdletBinding()] param($UserId, $LogonType, $RunLevel) New-Objekt @{ UserId = $UserId; LogonType = $LogonType; RunLevel = $RunLevel } }
function New-ScheduledTaskSettingsSet { [CmdletBinding()] param($MultipleInstances, [switch]$AllowStartIfOnBatteries, [switch]$DontStopIfGoingOnBatteries) New-Objekt @{ MultipleInstances = $MultipleInstances } }
function Register-ScheduledTask { [CmdletBinding()] param($TaskName, $TaskPath, $Action, $Trigger, $Principal, $Settings, $Description, [switch]$Force)
    if ($script:lage.AufgabeGesperrt) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'HRESULT 0x80070005' 'PermissionDenied' (New-Ausnahme 'GEHEIM' 0))) }
    $script:aufgabenrufe += "Register $TaskPath$TaskName"
    $script:lage.Aufgabe = New-Objekt @{ TaskPath = $TaskPath; TaskName = $TaskName; State = 'Ready'; Actions = @($Action); Triggers = @($Trigger); Principal = $Principal; Settings = $Settings; Description = $Description } }
function Unregister-ScheduledTask { [CmdletBinding(SupportsShouldProcess)] param($TaskName, $TaskPath) $script:aufgabenrufe += "Unregister $TaskPath$TaskName"; $script:lage.Aufgabe = $null }
function Start-ScheduledTask { [CmdletBinding()] param($TaskName, $TaskPath) $script:aufgabenrufe += "Start $TaskPath$TaskName"; $script:lage.Aufgabe.State = 'Running' }
function Get-ScheduledTaskInfo { [CmdletBinding()] param($TaskName, $TaskPath)
    $i = @{ LastRunTime = [datetime]'1999-11-30'; LastTaskResult = 267011; NextRunTime = [datetime]'2027-01-12T20:00:00' }; if ($script:lage.Info) { foreach ($k in $script:lage.Info.Keys) { $i[$k] = $script:lage.Info[$k] } }; New-Objekt $i }
# Rechte auf Ordner und Dateien. Ohne Angabe dürfen nur SYSTEM und Administratoren etwas.
function Get-Acl { [CmdletBinding()] param($LiteralPath)
    $s = 'O:BAG:BAD:PAI(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)'; if ($script:lage.Rechte) { foreach ($k in $script:lage.Rechte.Keys) { if ($LiteralPath -like $k) { $s = $script:lage.Rechte[$k] } } }; New-Objekt @{ Sddl = $s } }

function Get-ScheduledTask { [CmdletBinding()] param($TaskPath, $TaskName)
    if ($TaskName -eq 'fleXunite Sammler') {
        if ($script:lage.Aufgabe) { return $script:lage.Aufgabe }
        $PSCmdlet.ThrowTerminatingError((New-Fehler 'CmdletizationQuery_NotFound_TaskName' 'ObjectNotFound' (New-Ausnahme 'GEHEIM' 0)))
    }
    if ($script:lage.Weich) { $PSCmdlet.WriteError((Get-Weich)); return }
    $alle = @(@('\Microsoft\Windows\Defrag\', 'ScheduledDefrag', 'Ready'), @('\Microsoft\Windows\Maps\', 'MapsToastTask', 'Disabled'), @('\Microsoft\Windows\Shell\', 'IndexerAutomaticMaintenance', 'Running'),
        @('\', 'Update-S-1-5-21-1-2-3-1105', 'Ready'), @('\Beispiel\', 'Lohnliste erika.muster', 'Ready'))
    foreach ($a in $alle) { if ($a[0] -like $TaskPath) { New-Objekt @{ TaskPath = $a[0]; TaskName = $a[1]; State = $a[2]; Author = 'GEHEIMDOM\erika.muster' } } } }
function Get-AppxPackage { [CmdletBinding()] param([switch]$AllUsers, $Name)
    if ($AllUsers -and -not $script:lage.Admin) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('gesperrt')))) }
    if ($Name -eq 'MSTeams' -and -not $script:lage.TeamsFehlt) { New-Objekt @{ Name = 'MSTeams'; Version = '24295.605.3225.8804'; InstallLocation = 'C:\GEHEIM'; PackageUserInformation = 'S-1-5-21-1-2-3-1105' } } }
function New-Zertifikat([string]$Name, [string]$Aussteller, [int]$Tage, [string[]]$Zwecke) {
    New-Objekt @{ Subject = $Name; Issuer = $Aussteller; NotAfter = (Get-Date).Date.AddDays($Tage); Thumbprint = 'GEHEIMABDRUCK'; HasPrivateKey = $true
        EnhancedKeyUsageList = @($Zwecke | Where-Object { $_ } | ForEach-Object { New-Objekt @{ FriendlyName = 'x'; ObjectId = $_ } }) } }

$script:registry = @{
    'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' = @{ ProductName = 'Windows Server 2022 Standard'; DisplayVersion = '21H2'; CurrentBuild = '20348'; UBR = 2849; InstallationType = 'Server'; EditionID = 'ServerStandard'; RegisteredOwner = 'erika.muster' }
    'HKLM:\SOFTWARE\Microsoft\Office\ClickToRun\Configuration' = @{ VersionToReport = '16.0.17928.20000'; UpdateChannel = 'http://officecdn.example/x'; ProductReleaseIds = 'O365ProPlusRetail,VisioProRetail'; EmailAddress = 'erika@muster.example' }
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall' = $null
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\A' = @{ DisplayName = 'Beispiel Virtual Delivery Agent'; DisplayVersion = '2402'; Publisher = 'Beispiel'; InstallDate = '20261214' }
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\B' = @{ NoRemove = 1 }
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\C' = @{ DisplayName = 'Beispiel ohne Datum'; DisplayVersion = '1.0'; Publisher = 'Beispiel'; InstallDate = 'gestern' }
    'HKLM:\SOFTWARE\FSLogix' = $null
    'HKLM:\SOFTWARE\FSLogix\Profiles' = @{ Enabled = 1; VHDLocations = @('\\dateiserver\profile'); CCDLocations = 'type=azure,connectionString="AccountKey=GEHEIMSCHLUESSEL=="' }
    'HKLM:\SOFTWARE\FSLogix\Profiles\Sessions' = $null
    'HKLM:\SOFTWARE\FSLogix\Profiles\Sessions\S-1-5-21-1-2-3-1105' = @{ ProfilePath = 'C:\Users\erika.muster' }
    'HKLM:\SOFTWARE\FSLogix\Profiles\ObjectSpecific\S-1-5-21-1-2-3-1105' = @{ Enabled = 0 }
    'HKLM:\SYSTEM\CurrentControlSet\Control\CloudDomainJoin\JoinInfo' = $null
    'HKLM:\SOFTWARE\Citrix\VirtualDesktopAgent' = $null
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired' = $null
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending' = $null
    'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender' = @{ PUAProtection = 1 }
    'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection' = @{ DisableBehaviorMonitoring = 1 }
    'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender\Exclusions' = $null
    'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender\Windows Defender Exploit Guard\Controlled Folder Access\ProtectedFolders' = @{ 'D:\Daten\Hans Beispiel\GEHEIM' = 0 }
    'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender\Exclusions\Paths' = @{ 'C:\Users\erika.muster\Werkzeug' = 0; 'C:\Beispiel' = 0 }
    'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender\Policy Manager' = @{ AllowCloudProtection = 1; ExcludedExtensions = 'lib|obj'; AttackSurfaceReductionRules = '56A863A9-875E-4185-98A7-B882C64B5CE5=1|GEHEIM=1' }
    'HKLM:\SOFTWARE\Policies\Microsoft\Edge' = @{ StartupBoostEnabled = 0; HomepageLocation = 'https://GEHEIM.example' }
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run' = @{ Erstes = '"C:\Program Files\GEHEIM Ordner\erstes.exe" /konto GEHEIM' }
    'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run' = @{ Zweites = 'C:\GEHEIM Ordner\zweites.exe -p GEHEIM' }
}
function Get-Sichtbar { @(@($script:lage.Registry.Keys | Where-Object { $_ }) + @($script:registry.Keys | Where-Object { -not ($script:lage.FslogixFehlt -and $_ -like '*FSLogix*') -and -not ($script:lage.OfficeFehlt -and $_ -like '*Office*') -and -not ($script:lage.OhneRichtlinie -and $_ -like '*Policies\Microsoft\Windows Defender*') -and ($script:lage.ZweiProgramme -or $_ -notlike '*\Uninstall\C') -and ($script:lage.Vda -or $_ -notlike '*VirtualDesktopAgent') -and ($_ -notlike '*\Reboot*' -or $script:lage.Neustart -contains ($_ -split '\\')[-1]) }) | Sort-Object -Unique) }
function New-Schluessel([string]$Pfad) { New-Objekt @{ PSPath = $Pfad; Name = $Pfad -replace '^HKLM:', 'HKEY_LOCAL_MACHINE' } }
function Test-Path { [CmdletBinding()] param($Path, $LiteralPath, [Alias('Type')]$PathType)
    if ("$Path$LiteralPath" -like 'HKLM:*') { return (Get-Sichtbar) -contains "$Path$LiteralPath" }
    Microsoft.PowerShell.Management\Test-Path @PSBoundParameters }
function Get-Item { [CmdletBinding()] param($Path, $LiteralPath, [switch]$Force)
    if ($LiteralPath -like 'HKLM:*') { return New-Schluessel $LiteralPath }
    if ($LiteralPath -like 'C:\*beispiel-addin.dll') { return New-Objekt @{ VersionInfo = New-Objekt @{ FileVersion = '3, 1, 0 (GEHEIM)'; CompanyName = 'Muster Software' } } }
    if ($LiteralPath -like 'C:\*fehlt.dll') { $PSCmdlet.ThrowTerminatingError((New-Fehler 'PathNotFound' 'ObjectNotFound' (New-Ausnahme 'GEHEIM' 0))) }
    Microsoft.PowerShell.Management\Get-Item @PSBoundParameters }
function Get-ItemProperty { [CmdletBinding()] param($LiteralPath)
    if ((Get-Sichtbar) -notcontains $LiteralPath) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'PathNotFound' 'ObjectNotFound' (New-Ausnahme 'fehlt' 0))) }
    $w = $script:registry[$LiteralPath]; if ($script:lage.Registry -and $script:lage.Registry.ContainsKey($LiteralPath)) { $w = $script:lage.Registry[$LiteralPath] }; if (-not $w) { return }
    $o = New-Objekt $w; if ($script:lage.Windows -and $LiteralPath -like '*Windows NT\CurrentVersion') { $o.InstallationType, $o.EditionID = $script:lage.Windows }; $o | Add-Member PSPath $LiteralPath; $o }
# Freigabe mit FSLogix-Containern. Grösse in GB, Alter in Tagen.
$script:freigabe = @(
    @('S-1-5-21-1-2-3-1105_erika.muster\Profile_erika.muster.VHDX', 5, 1), @('hans.beispiel_S-1-5-21-1-2-3-1106\Profile_hans.beispiel.vhdx', 15, 100), @('hans.beispiel_S-1-5-21-1-2-3-1106\ODFC_hans.beispiel.vhdx', 30, 100),
    @('S-1-5-21-9-9-9-1200_GEHEIM\Profile_x.vhd', 31, 1), @('S-1-12-1-1-2-3-4_GEHEIM\Profile_x.vhdx', 1, 1), @('GEHEIM Ordner\Profile_x.vhdx', 1, 1), @('GEHEIM Ordner\Profile_x.vhdx.lock', 1, 1), @('GEHEIM Ordner\Tief\y.vhdx', 2, 1))
# Antworten im Netz der Reihe nach, siehe «Verbindung» in Test-Sammler.ps1
$script:messungen = @()
function Get-Messung([string]$Ziel) {
    $nr = @($script:messungen | Where-Object { $_ -eq $Ziel }).Count; $script:messungen += $Ziel
    if ($script:lage.Netz -and $script:lage.Netz.ContainsKey($Ziel)) { return @($script:lage.Netz[$Ziel])[$nr] }
    1.2 }
function Get-Messungen { $a = $script:messungen; $script:messungen = @(); $a }
function Get-Lage([string]$Name) { $script:lage[$Name] }
$script:freigabezugriffe = @()
function Get-Freigabezugriffe { $a = $script:freigabezugriffe; $script:freigabezugriffe = @(); $a }
# Ohne Angabe hat jeder Name eine private Adresse. Der CNAME steht wie bei Windows mit in der Antwort.
function Resolve-DnsName { [CmdletBinding()] param($Name)
    $adressen = @('10.0.0.5'); if ($script:lage.Dns -and $script:lage.Dns.ContainsKey($Name)) { $adressen = @($script:lage.Dns[$Name]) }
    if (-not $adressen.Count) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'DNS_ERROR_RCODE_NAME_ERROR' 'ResourceUnavailable' ([ComponentModel.Win32Exception]::new(9003)))) }
    New-Objekt @{ Name = $Name; Type = 'CNAME'; NameHost = 'ziel.example' }
    foreach ($a in $adressen) { New-Objekt @{ Name = 'ziel.example'; Type = $(if ($a -match ':') { 'AAAA' } else { 'A' }); IPAddress = $a } } }
function Get-Freigabeinhalt([string]$Pfad) {
    $relativ = $Pfad -replace '^\\\\files01\\fslogix\$\\?', ''; if ($relativ) { $relativ += '\' }
    $schon = @()
    foreach ($f in $script:freigabe + @($script:lage.Container | Where-Object { $_ } | ForEach-Object { , @($_, 9, 1) })) {
        if (-not $f[0].StartsWith($relativ)) { continue }
        $rest = $f[0].Substring($relativ.Length); $name = $rest -replace '\\.*$', ''
        if ($schon -contains $name) { continue }; $schon += $name
        New-Objekt @{ Name = $name; FullName = "$($Pfad.TrimEnd('\'))\$name"; PSIsContainer = $rest.Contains('\'); Length = [long]($f[1] * 1GB); LastWriteTime = (Get-Date).AddDays(-1 * $f[2]) }
    }
}
function Get-ChildItem { [CmdletBinding()] param($Path, $LiteralPath, [switch]$Recurse, [switch]$File, [switch]$Directory, [switch]$Force, $Filter)
    $p = "$Path$LiteralPath"
    if ($p -like '\\*.file.core.windows.net\*') { $script:freigabezugriffe += $p; return }
    if ($p -like '\\files01\*') {
        if ($script:lage.FreigabeGesperrt) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('GEHEIM')))) }
        if ($script:lage.OrdnerGesperrt -and $p -like '*hans*') { $PSCmdlet.WriteError((New-Fehler 'DirUnauthorizedAccessError' 'PermissionDenied' ([UnauthorizedAccessException]::new('GEHEIM')))); return }
        return Get-Freigabeinhalt $p
    }
    if ($p -like '\\*\SYSVOL\*' -and $Recurse) {
        if ($script:lage.SysvolGesperrt) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('GEHEIM')))) }
        if ($script:lage.SysvolLuecke) { $PSCmdlet.WriteError((New-Fehler 'DirUnauthorizedAccessError' 'PermissionDenied' ([UnauthorizedAccessException]::new('GEHEIM')))) }
        return $script:sysvol.Keys | ForEach-Object { New-Objekt @{ Name = 'x.xml'; FullName = "$p\$_" } }
    }
    # Richtlinie 1 hat Werte, 2 nur einen Teil für Benutzer, 3 Einstellungen der Registry
    if ($p -like '\\*\SYSVOL\*\Policies\{*') {
        if ($script:lage.GpoGesperrt -and $p -like '*{2*') { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('GPO 2 gesperrt')))) }
        if ($script:lage.MachineGesperrt -and $p -like '*{1*\Machine') { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('GEHEIM')))) }
        $namen = switch -Wildcard ($p) { '*{1*\Machine' { 'Registry.pol' } '*{1*}' { 'Machine', 'User' } '*{2*}' { 'User' } '*{3*\Preferences' { 'Registry' } '*{3*\Machine' { 'Preferences', 'Scripts' } '*{3*}' { 'MACHINE', 'User' } }
        return @($namen) | ForEach-Object { New-Objekt @{ Name = $_ } }
    }
    if ($p -like '\\*\SYSVOL\*') {
        if ($script:lage.SysvolGesperrt) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('gesperrt')))) }
        New-Objekt @{ Name = 'PolicyDefinitions' }
        return 1..(3 + $script:lage.Verwaist) | ForEach-Object { New-Objekt @{ Name = "{$_$('0' * 7)-0000-0000-0000-000000000000}" } }
    }
    if ($p -like 'Cert:*') {
        if ($script:lage.ZertifikateGesperrt) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('gesperrt')))) }
        New-Zertifikat 'CN=ctx-w001.muster.example, O="Muster, AG"' 'CN=Muster Aussteller, DC=muster' 40 '1.3.6.1.5.5.7.3.1', '1.3.6.1.5.5.7.3.2'
        New-Zertifikat 'CN=erika@muster.example' 'CN=Muster Aussteller, DC=muster' 90 '1.3.6.1.5.5.7.3.2'
        New-Zertifikat 'CN=Hans Beispiel, OU=GEHEIM' 'CN=Muster Aussteller, DC=muster' 90 '1.3.6.1.5.5.7.3.4'
        return New-Zertifikat 'CN="Beispiel, selbst"' 'CN="Beispiel, selbst"' 900 @()
    }
    if ($p -notlike 'HKLM:*') { return Microsoft.PowerShell.Management\Get-ChildItem @PSBoundParameters }
    if ($p -like '*Policies\Microsoft\Windows Defender' -and $script:lage.RichtlinieGesperrt) { $PSCmdlet.WriteError((New-Fehler 'x' 'PermissionDenied' ([Security.SecurityException]::new('gesperrt')))); return }
    if ($p -like '*JoinInfo' -and $script:lage.EntraUnlesbar) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([Security.SecurityException]::new('gesperrt')))) }
    foreach ($k in Get-Sichtbar) {
        if (-not $k.StartsWith("$p\")) { continue }
        if (-not $Recurse -and $k.Substring($p.Length + 1).Contains('\')) { continue }
        if ($script:lage.FslogixGesperrt -and $k -like '*\ObjectSpecific\*') {
            $PSCmdlet.WriteError((New-Object System.Management.Automation.ErrorRecord([Security.SecurityException]::new('gesperrt'), 'x', 'PermissionDenied', 'HKEY_LOCAL_MACHINE\SOFTWARE\FSLogix\Profiles\ObjectSpecific'))); continue
        }
        New-Schluessel $k
    } }

# --- Active Directory ---
$script:pings = @()
function Get-Pings { $script:pings; $script:pings = @() }
$script:gpofragen = @()
function Get-Gpofragen { $script:gpofragen | Select-Object -Unique; $script:gpofragen = @() }
$script:registryxml = '<RegistrySettings><Registry name="a"><GPOSettingOrder>1</GPOSettingOrder><Properties action="U" hive="HKEY_LOCAL_MACHINE" key="SOFTWARE\FSLogix\Profiles" name="LockedRetryCount" type="REG_DWORD" value="0000000C"/></Registry><Registry name="b" disabled="1"><Properties action="U" hive="HKEY_LOCAL_MACHINE" key="SOFTWARE\FSLogix\Profiles" name="Aus" value="1"/></Registry><Registry name="c"><GPOSettingOrder>3</GPOSettingOrder><Properties action="D" hive="HKEY_LOCAL_MACHINE" key="SOFTWARE\FSLogix\Profiles" name="Geloescht"/></Registry><Registry name="d"><Properties action="U" hive="HKEY_LOCAL_MACHINE" key="SOFTWARE\Beispiel" name="Fremd" value="1"/></Registry><Registry name="leer"/><Registry name="e"><Filters/><Properties action="U" hive="HKEY_LOCAL_MACHINE" key="SOFTWARE\Policies\Microsoft\Windows Defender\Windows Defender Exploit Guard\Controlled Folder Access\ProtectedFolders" name="D:\Daten\Hans Beispiel\GEHEIM" value="0"/></Registry></RegistrySettings>'
$script:sysvol = @{}
foreach ($n in 1..4) { $script:sysvol["{0000000$n-0000-0000-0000-000000000000}\User\Preferences\Drives\Drives.xml"] = '<Drives><Drive><Properties action="U" userName="GEHEIM" cpassword="' + @('GEHEIMPW', '', 'GEHEIMPW2', '')[$n - 1] + '"/></Drive></Drives>' }
$script:sysvol['{00000001-0000-0000-0000-000000000000}\Machine\Preferences\Groups\Groups.xml'] = '<Groups><User><Properties cpassword="GEHEIMPW3"/></User></Groups>'
function Get-Content { [CmdletBinding()] param($LiteralPath, [switch]$Raw, $Encoding)
    if ("$LiteralPath" -like '*\Machine\Preferences\Registry\Registry.xml') { return $script:registryxml }
    if ("$LiteralPath" -like '\\*\SYSVOL\*') { return $script:sysvol["$LiteralPath" -replace '^.*\\Policies\\', ''] }
    Microsoft.PowerShell.Management\Get-Content @PSBoundParameters }

function Get-Sidbytes([string]$Sid) {
    $t = $Sid -split '-'; [byte[]]$b = @(1, ($t.Count - 3), 0, 0, 0, 0, 0, [byte]$t[2])
    foreach ($n in $t[3..($t.Count - 1)]) { $b += [BitConverter]::GetBytes([uint32]$n) }
    , $b
}
$script:adDn = 'DC=muster,DC=example'
function New-Adeintrag([string]$Name, [string]$Art, [int]$Rid, [hashtable]$Mehr) {
    $e = @{ distinguishedname = "CN=$Name,OU=Büro/IT,$script:adDn"; samaccountname = $Name; sid = "S-1-5-21-1-2-3-$Rid"; objectclass = @('top', $Art); displayname = "GEHEIM $Name"; mail = 'GEHEIM@muster.example'; description = 'GEHEIM' }
    if ($Art -ne 'group') { $e.useraccountcontrol = 512; $e.primarygroupid = 513; $e.samaccounttype = 805306368; $e.whencreated = (Get-Date).AddDays(-900); $e.lastlogontimestamp = (Get-Date).AddDays(-3).ToFileTimeUtc() }
    else { $e.grouptype = -2147483646 }
    if ($Mehr) { foreach ($k in $Mehr.Keys) { $e[$k] = $Mehr[$k] } }
    $e
}
function Get-Dn([string[]]$Namen) { @($Namen | ForEach-Object { "CN=$_,OU=Büro/IT,$script:adDn" }) }
function Get-Adbestand {
    $l = $script:lage
    @{ distinguishedname = $script:adDn; sid = 'S-1-5-21-1-2-3'; objectclass = @('top', 'domainDNS'); 'ms-ds-machineaccountquota' = $(if ($l.AdNull) { 0 } else { 10 }); minpwdlength = $(if ($l.AdNull) { 0 } else { 7 }); 'msds-logontimesyncinterval' = $l.AdIntervall }
    New-Adeintrag 'krbtgt' 'user' 502 @{ useraccountcontrol = 514; pwdlastset = (Get-Date).AddDays(-912.5).ToFileTimeUtc() }
    New-Adeintrag 'Gast' 'user' 501 @{ useraccountcontrol = $(if ($l.AdGast) { 544 } else { 546 }) }
    New-Adeintrag 'Chefkonto' 'user' 500
    New-Adeintrag 'a.beispiel.adm' 'user' 1101 @{ serviceprincipalname = @('MSSQLSvc/GEHEIM:1433', 'HTTP/GEHEIM') }
    New-Adeintrag 'b.beispiel' 'user' 1102 @{ useraccountcontrol = 514; serviceprincipalname = 'HTTP/GEHEIM' }
    New-Adeintrag 'p.beispiel' 'user' 1103 @{ primarygroupid = 512; useraccountcontrol = 1049088 }
    New-Adeintrag 'g.beispiel' 'user' 1104
    New-Adeintrag 'svc-sicherung' 'user' 1105
    New-Adeintrag 'svc-web' 'user' 1106 @{ useraccountcontrol = 524800 }
    New-Adeintrag 'DC01$' 'computer' 1107 @{ useraccountcontrol = 532480; primarygroupid = 516; samaccounttype = 805306369; serviceprincipalname = 'HOST/GEHEIM' }
    New-Adeintrag 'd.beispiel' 'user' 1108 @{ useraccountcontrol = 4194816 }
    New-Adeintrag 'e.beispiel' 'user' 1109 @{ useraccountcontrol = 544 }
    New-Adeintrag 'f.beispiel' 'user' 1110 @{ useraccountcontrol = 640 }
    New-Adeintrag 'tage103' 'user' 1111 @{ lastlogontimestamp = (Get-Date).AddDays(-103).ToFileTimeUtc() }
    New-Adeintrag 'tage105' 'user' 1112 @{ lastlogontimestamp = (Get-Date).AddDays(-105).ToFileTimeUtc() }
    New-Adeintrag 'nie-neu' 'user' 1113 @{ lastlogontimestamp = $null; whencreated = (Get-Date).AddDays(-1) }
    New-Adeintrag 'nie-alt' 'user' 1114 @{ lastlogontimestamp = $null; whencreated = (Get-Date).AddDays(-200) }
    New-Adeintrag 'c.unbeteiligt' 'user' 1115
    New-Adeintrag 'verteiler.beispiel' 'user' 1116
    if ($l.AdServer) {
        foreach ($k in @('FILES01', '2022 Standard', @{}), @('CTX-W001', '2022 Standard', @{}), @('CTX-W002', '2019 Standard', @{}), @('PC-HANS', '2022 Standard', @{}), @('DC02', '2022 Standard', @{ primarygroupid = 516 }),
            @('RODC01', '2022 Standard', @{ primarygroupid = 521 }), @('ALT105', '2016 Standard', @{ lastlogontimestamp = (Get-Date).AddDays(-105).ToFileTimeUtc() }), @('ALT103', '2016 Standard', @{ lastlogontimestamp = (Get-Date).AddDays(-103).ToFileTimeUtc() }),
            @('NEU01', '2025 Standard', @{ lastlogontimestamp = $null }), @('AUS01', '2022 Standard', @{ useraccountcontrol = 4098 }), @('NAME01', '2022 Standard', @{ dnshostname = 'name01.andere.example' }), @('OHNE01', '2022 Standard', @{ dnshostname = $null })) {
            $w = @{ samaccounttype = 805306369; useraccountcontrol = 4096; primarygroupid = 515; operatingsystem = "Windows Server $($k[1])"; dnshostname = "$($k[0].ToLower()).geheim.test" }; foreach ($n in $k[2].Keys) { $w[$n] = $k[2][$n] }
            New-Adeintrag "$($k[0])$" 'computer' 1400 $w
        }
        New-Adeintrag 'PC01$' 'computer' 1401 @{ samaccounttype = 805306369; operatingsystem = 'Windows 11 Enterprise'; dnshostname = 'pc01.geheim.test' }
    }
    New-Adeintrag 'Domänen-Admins' 'group' 512 @{ member = Get-Dn (@('Chefkonto', 'a.beispiel.adm', 'g.beispiel', 'Team Eins', 'Verteiler') + @(if ($l.AdEinmalWeg -ne $null) { 'Team Drei' })) }
    New-Adeintrag 'Team Drei' 'group' 1204 @{ member = Get-Dn 'svc-web' }
    New-Adeintrag 'Team Eins' 'group' 1201 @{ member = Get-Dn 'b.beispiel', 'Team Zwei' }
    New-Adeintrag 'Team Zwei' 'group' 1202 @{ member = Get-Dn 'Team Eins', 'a.beispiel.adm' }
    New-Adeintrag 'Verteiler' 'group' 1203 @{ member = Get-Dn 'verteiler.beispiel'; grouptype = 2 }
    New-Adeintrag 'Schema-Admins' 'group' 518 @{ member = Get-Dn 'Chefkonto' }
    New-Adeintrag 'Organisations-Admins' 'group' 519 @{ member = @(Get-Dn 'Chefkonto') + 'CN=q.beispiel,DC=andere,DC=example' + @(if ($l.AdMitgliedWeg) { 'CN=GEHEIM,DC=weg,DC=example' }) }
    New-Adeintrag 'Geschützte Benutzer' 'group' 525 @{ member = Get-Dn 'g.beispiel' }
    New-Adeintrag 'Administratoren' 'group' 0 @{ sid = 'S-1-5-32-544'; member = Get-Dn 'Chefkonto', 'Domänen-Admins', 'Organisations-Admins' }
    New-Adeintrag 'Konten-Operatoren' 'group' 0 @{ sid = 'S-1-5-32-548'; member = @(if ($l.AdMitgliedWeg) { 'CN=GEHEIM,DC=weg,DC=example' }) }
    New-Adeintrag 'Server-Operatoren' 'group' 0 @{ sid = 'S-1-5-32-549'; member = Get-Dn (@('svc-sicherung') + @(if ($l.AdEinmalWeg -ne $null) { 'Team Drei' })) }
    New-Adeintrag 'Druck-Operatoren' 'group' 0 @{ sid = 'S-1-5-32-550' }
    New-Adeintrag 'Sicherungs-Operatoren' 'group' 0 @{ sid = 'S-1-5-32-551'; member = Get-Dn 'svc-sicherung' }
    New-Adeintrag 'q.beispiel' 'user' 0 @{ distinguishedname = 'CN=q.beispiel,DC=andere,DC=example'; sid = 'S-1-5-21-7-7-7-1300' }
    if ($l.AdWurzel) {
        $w = 'DC=wurzel,DC=example'; $s = 'S-1-5-21-9-9-9'
        $kopf = @{ distinguishedname = $w; sid = $s; objectclass = @('top', 'domainDNS') }; if ($l.AdWurzel -ne 'ohne') { $kopf['msds-behavior-version'] = $l.AdWurzel }; $kopf
        foreach ($k in @('r.beispiel', 1401), @('s.beispiel', 1402)) { New-Adeintrag $k[0] 'user' 0 @{ distinguishedname = "CN=$($k[0]),$w"; sid = "$s-$($k[1])" } }
        New-Adeintrag 'Organisations-Admins' 'group' 0 @{ distinguishedname = "CN=Organisations-Admins,$w"; sid = "$s-519"; member = @("CN=r.beispiel,$w", "CN=s.beispiel,$w") }
        New-Adeintrag 'Schema-Admins' 'group' 0 @{ distinguishedname = "CN=Schema-Admins,$w"; sid = "$s-518" }
        New-Adeintrag 'Geschützte Benutzer' 'group' 0 @{ distinguishedname = "CN=Geschützte Benutzer,$w"; sid = "$s-525"; member = @("CN=s.beispiel,$w") }
    }
    foreach ($n in 1, 3) { if ($n -eq 1 -or -not $l.AdRichtlinieFehlt) { @{ distinguishedname = "CN={0000000$n-0000-0000-0000-000000000000},CN=Policies,CN=System,$script:adDn"; cn = "{0000000$n-0000-0000-0000-000000000000}"; objectclass = 'groupPolicyContainer'; displayname = "Laufwerke $n" } } }
    if ($l.AdViele) { foreach ($n in 1..$l.AdViele) { New-Adeintrag "alt$n" 'user' (2000 + $n) @{ lastlogontimestamp = (Get-Date).AddDays(-400).ToFileTimeUtc() } } }
}
# Wertet einen Suchfilter so aus wie das Verzeichnis, soweit der Sammler ihn braucht. Liefert Ergebnis und Rest.
function Test-Adfilter([string]$F, [hashtable]$E) {
    if ($F -match '^\(([&|!])') {
        $art = $Matches[1]; $rest = $F.Substring(2); $werte = @()
        while ($rest.StartsWith('(')) { $w, $rest = Test-Adfilter $rest $E; $werte += $w }
        if (-not $rest.StartsWith(')')) { throw "Filter falsch: $F" }
        $wert = switch ($art) { '&' { $werte -notcontains $false } '|' { $werte -contains $true } '!' { -not $werte[0] } }
        return $wert, $rest.Substring(1)
    }
    if ($F -notmatch '^\(([\w-]+)(:1\.2\.840\.113556\.1\.4\.803:)?(<?=)([^()]+)\)') { throw "Filter falsch: $F" }
    $name = $Matches[1]; $bit = $Matches[2]; $art = $Matches[3]; $soll = $Matches[4]; $rest = $F.Substring($Matches[0].Length)
    if ($name -eq 'objectSid') { $name = 'sid' }
    $ist = @($E[$name] | Where-Object { $null -ne $_ })
    if ($script:lage.AdOhneFeld -eq $name) { $ist = @() }
    if (-not $ist.Count) { return $false, $rest }
    if ($soll -eq '*') { return $true, $rest }
    if ($soll.Contains('*')) { return ("$($ist[0])" -like $soll), $rest }
    if ($ist[0] -is [datetime]) { $ist = @($ist[0].ToUniversalTime().ToString('yyyyMMddHHmmss') + '.0Z') }
    if ($bit) { return (([long]$ist[0] -band [long]$soll) -eq [long]$soll), $rest }
    if ($art -eq '<=') { return $(if ($soll -match '^\d+$') { [long]$ist[0] -le [long]$soll } else { "$($ist[0])" -le $soll }), $rest }
    (@($ist | ForEach-Object { "$_" }) -contains $soll), $rest
}
$script:suchen = @()
function Get-Suchen { $a = $script:suchen; $script:suchen = @(); $a }
function Search-Adbestand([string]$Basis, [string]$Filter, [string[]]$Felder, [bool]$NurBasis, [int]$Hoechstens) {
    $script:suchen += "$Filter $($Felder -join ',')"
    if ($Basis -match 'DC=weg|DC=stamm') { throw (New-Ausnahme 'GEHEIM' -2147016656) }
    if ($script:lage.AdEinmalWeg -and $Filter -eq '(objectClass=group)' -and $Basis -eq (Get-Dn $script:lage.AdEinmalWeg)) { $script:lage.AdEinmalWeg = ''; throw (New-Ausnahme 'GEHEIM' -2147016656) }
    $n = 0
    foreach ($e in @(Get-Adbestand)) {
        $dn = $e.distinguishedname
        if (($NurBasis -and $dn -ne $Basis) -or (-not $NurBasis -and $dn -ne $Basis -and -not $dn.EndsWith(",$Basis"))) { continue }
        if (-not (Test-Adfilter $Filter $e)[0]) { continue }
        $n++; if ($Hoechstens -and $n -gt $Hoechstens) { return }
        $r = @{}
        foreach ($f in $Felder) {
            if ($script:lage.AdOhneFeld -eq $f) { continue }
            if ($f -eq 'objectsid') { $r.objectsid = , (Get-Sidbytes $e.sid); continue }
            if ($f -match '^member;range=(\d+)-\*$' -or ($f -eq 'member' -and $script:lage.AdStueck -and @($e.member).Count -gt $script:lage.AdStueck)) {
                $ab = 0; if ($f -ne 'member') { $ab = [int]$Matches[1] }; $bis = $ab + $script:lage.AdStueck - 1; $ende = $bis; if ($bis -ge $e.member.Count - 1) { $bis = $e.member.Count - 1; $ende = '*' }
                $r["member;range=$ab-$ende"] = @($e.member[$ab..$bis]); continue
            }
            if ($null -ne $e[$f]) { $r[$f] = @($e[$f]) }
        }
        $r
    }
}

# --- Ereignisse ---
$script:abfragen = @()
function Get-Abfragen { $script:abfragen }
function Set-Kultur([string]$Name) { [Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::new($Name) }
function New-Ereignis([int]$Id, [string]$Quelle, $Werte, [int]$Stufe = 2, [string]$Sid, [int]$VorStunden = 5) {
    New-Objekt @{ Id = $Id; Version = [byte]2; ProviderName = $Quelle; TimeCreated = (Get-Date).AddHours(-1 * $VorStunden); UserId = $Sid; Level = [byte]$Stufe; Message = 'GEHEIM Meldungstext'
        Properties = @(foreach ($w in $Werte) { New-Objekt @{ Value = $w } }) } }
function Get-Vorrat([string]$Log) {
    if ($Log -eq 'Application') {
        $absturz = 'OUTLOOK.EXE', '16.0.1', '0', 'beispiel-addin.dll', '1.0', '0', 'c0000005', '0001', '0x1', '0', 'C:\Users\erika.muster\OUTLOOK.EXE', 'C:\Users\erika.muster\beispiel-addin.dll'
        $n = 3; if ($script:lage.Viele) { $n = 5200 }
        if ($script:lage.Abstuerze) { foreach ($i in 1..$script:lage.Abstuerze) { New-Ereignis 1000 'Application Error' $absturz 2 '' $i } }
        else { $e = New-Ereignis 1000 'Application Error' $absturz; 1..$n | ForEach-Object { $e } }
        New-Ereignis 1001 'Windows Error Reporting' @('x') 4
        New-Ereignis 1026 '.NET Runtime' @("Application: beispiel.exe`nFramework Version: v4.0`nDescription: The process was terminated.`nException Info: System.IO.FileNotFoundException: C:\Users\erika.muster\Lohnliste.xlsx`n at X")
        New-Ereignis 45 'Outlook' @("Outlook loaded the following add-in(s):`n`nName: Beispiel Archiv`nProgID: Beispiel.Addin`nGUID: {1}`nLocation: C:\Users\erika.muster\AppData\beispiel-addin.dll`nBoot Time (Milliseconds): 1200`n`nName: B`nProgID: Zwei.Addin`nLocation: C:\Programme\fehlt.dll`nBoot Time (Milliseconds): 15") 4
        foreach ($grund in 'This add-in caused Outlook to crash.', 'This add-in caused Outlook to close slowly.', 'Etwas anderes GEHEIM.') {
            New-Ereignis 59 'Outlook' @("Outlook disabled the following add-ins`nProgID: Beispiel.Addin`nName: Beispiel Archiv`nLocation: beispiel-addin.dll`nTime Taken (milliseconds): 719`nDisable Reason: $grund") 3
        }
        if ($script:lage.Deutsch) {
            # Aufbau wie im Englischen, nur die Bezeichnungen sind übersetzt. Der genaue Wortlaut von Outlook ist offen.
            New-Ereignis 45 'Outlook' @("Outlook hat die folgenden Add-Ins geladen:`n`nName: Muster eins`nBeschreibung: Liest C:\GEHEIM\a.dll`nProgID: Eins.Addin`nGUID: {1}`nLadeverhalten: 03`nHKLM: 1`nSpeicherort: C:\Users\erika.muster\AppData\eins.dll`nStartzeit (Millisekunden): 1300`n`nName: Muster zwei`nBeschreibung: Öffnet C:\GEHEIM\falsch.dll`nProgID: Vier.Addin`nGUID: {2}`nSpeicherort: file:///C:/GEHEIM/zwei.vsto|vstolocal`nStartzeit (Millisekunden): 0`n`nName: Muster drei`nBeschreibung: `nProgID: Drei.Addin`nSpeicherort: `nStartzeit (Millisekunden): 7") 4
            New-Ereignis 59 'Outlook' @("Outlook hat das folgende Add-In deaktiviert:`nProgID: Eins.Addin`nName: Muster eins`nSpeicherort: `"%ProgramFiles%\GEHEIM\eins.dll`"`nDauer (Millisekunden): 812`nGrund für die Deaktivierung: Das Add-In hat einen Absturz verursacht.") 3
        }
        New-Ereignis 63 'Outlook' @('GEHEIM') 2; New-Ereignis 63 'Outlook' @('GEHEIM') 3
        New-Ereignis 1511 'Microsoft-Windows-User Profiles Service' @() 2 'S-1-5-21-1-2-3-1105'
        New-Ereignis 1511 'Microsoft-Windows-User Profiles Service' @() 2 'S-1-5-21-1-2-3-1106'
        New-Ereignis 1530 'Microsoft-Windows-User Profiles Service' @("2 user registry handles leaked from \Registry\User\S-1-5-21-1-2-3-1105:`nProcess 2428 (\Device\HarddiskVolume1\Users\erika.muster\beispiel.exe) has opened key \REGISTRY\USER\S-1-5-21-1-2-3-1105`nProcess 99 (\Device\HarddiskVolume1\GEHEIM\zweites.exe) has opened key \REGISTRY\USER\S-1-5-21-1-2-3-1105") 3
        New-Ereignis 1002 'Application Hang' @('GEHEIM.exe'); New-Ereignis 1002 'Application Hang' @('GEHEIM.exe')
        New-Ereignis 77 'Werkzeug erika.muster' @('GEHEIM') 3
        $id = '{11111111-2222-3333-4444-555555555555}'
        New-Ereignis 4098 'Group Policy Drive Maps' @('user', 'erika.muster', "Muster Laufwerke $id", '0x80070005 Zugriff verweigert GEHEIM') 3 'S-1-5-21-1-2-3-1105'
        New-Ereignis 4098 'Group Policy Files' @('Computer', 'C:\GEHEIM\erika.muster.txt', "Muster Dateien $id", 'abc GEHEIM') 3
        New-Ereignis 4098 'Group Policy Printers' @('Benutzer', 'GEHEIM', '\\GEHEIM\erika.muster', '0x800706ba') 3
        New-Ereignis 8194 'Group Policy Shortcuts' @('apply', 'user', "Muster GEHEIM $id", '0x80070005') 3 'S-1-5-21-1-2-3-1105'
        New-Ereignis 8192 'Group Policy Shortcuts' @('user', 'erika.muster', "Muster GEHEIM $id", '0x80070005') 3
        New-Ereignis 8194 'VSS' @('GEHEIM') 2
        New-Ereignis 4098 'Fremde Quelle' @('user', 'GEHEIM', "GEHEIM $id", '0x80070005') 3
        if ($script:lage.VieleWeitere) { foreach ($i in 1..30) { New-Ereignis 36871 'Schannel' @('GEHEIM') 2 '' $i } }
    }
    if ($Log -eq 'System') {
        if ($script:lage.AlteWarnungen) { foreach ($i in 1..$script:lage.AlteWarnungen) { New-Ereignis 36871 'Schannel' @('GEHEIM') 2 '' 90 } }
        New-Ereignis 5719 'NETLOGON' @('GEHEIMDOM', '%%1311', [byte[]](0xE5, 0, 0, 0xC0))
        New-Ereignis 7031 'Service Control Manager' @('Beispieldienst_1a2b3c', '1'); New-Ereignis 7009 'Service Control Manager' @('30000', 'Zweitdienst')
        New-Ereignis 1001 'Microsoft-Windows-WER-SystemErrorReporting' @('0x0000009f (0x1, 0x2, 0x3, 0x4)', 'C:\GEHEIM.dmp')
        New-Ereignis 6005 'EventLog' @() 4 '' 30
        $null41 = @([uint32]0, [uint64]0, [uint64]0, [uint64]0, [uint64]0, [uint32]0)
        New-Ereignis 41 'Microsoft-Windows-Kernel-Power' (@([uint32]159) + $null41[1..5] + @([uint64]0)) 1
        New-Ereignis 41 'Microsoft-Windows-Kernel-Power' ($null41 + @([uint64]131728546170882432)) 1
        New-Ereignis 41 'Microsoft-Windows-Kernel-Power' ($null41 + @([uint64]0)) 1
        New-Ereignis 7000 'Service Control Manager' @('Beispieldienst', '%%1069'); New-Ereignis 7001 'Service Control Manager' @('Beispieldienst', 'Anderer Dienst', '%%1068')
        New-Ereignis 1058 'Microsoft-Windows-GroupPolicy' @([uint32]1, [uint32]2, [uint32]0, [uint32]300, [uint32]5, 'GEHEIM Zugriff', '\\SRV-GEHEIM01', 'cn={1}', '\\GEHEIMDOM\SysVol\gpt.ini') 2 'S-1-5-18'
        New-Ereignis 1058 'Microsoft-Windows-GroupPolicy' @([uint32]1, [uint32]2, [uint32]0, [uint32]300, [uint32]53, 'GEHEIM', '\\SRV-GEHEIM01', 'cn={1}', '\\GEHEIMDOM\SysVol\gpt.ini') 2 'S-1-5-21-1-2-3-1105'
        New-Ereignis 2004 'Microsoft-Windows-Resource-Exhaustion-Detector' @([uint64]9, 'beispiel.exe', [uint32]4711, 'C:\Users\erika.muster\zweites.exe', [uint32]4712, '', [uint32]0, 'viertes.exe') 3
        New-Ereignis 153 'disk' @('\Device\Harddisk2\DR2', '0x1') 3
        New-Ereignis 55 'Ntfs' @('C:', '\Device\GEHEIM')
        New-Ereignis 55 'Ntfs' @('\\?\Volume{GEHEIM}', '\Device\GEHEIM')
    }
    if ($Log -like '*Windows Defender*') {
        function Fund([int]$Id, [string]$Name, [string]$Aktion, [string]$Code, [string]$Stufe) { New-Ereignis $Id 'Microsoft-Windows-Windows Defender' @('GEHEIM', $Name, '5', $Stufe, 'GEHEIMDOM\erika.muster', 'file:_C:\Users\erika.muster\geheim.docx', $Aktion, $Code) 3 }
        Fund 1116 'Trojan:Win32/Beispiel.A' '9' '0x00000000' 'Severe'; Fund 1117 'Trojan:Win32/Beispiel.A' '2' '0x00000000' 'Schwerwiegend'
        Fund 1119 'Trojan:Win32/Beispiel.A' '3' '0x80508022' 'Severe'; Fund 1117 'PUA:Win32/Beispiel' '6' '0x0' 'Low'
        Fund 1118 'C:\Users\erika.muster\geheim.docx' '77' 'GEHEIM' 'GEHEIM'
        New-Ereignis 2001 'Microsoft-Windows-Windows Defender' @('GEHEIM', '0x80501004') 2; New-Ereignis 2003 'Microsoft-Windows-Windows Defender' @('GEHEIM', '0x80508007') 2
        New-Ereignis 3002 'Microsoft-Windows-Windows Defender' @('GEHEIM', 'On Access', '0x80508020') 2
        New-Ereignis 5013 'Microsoft-Windows-Windows Defender' @('GEHEIM', 'HKLM\SOFTWARE\Microsoft\Windows Defender\Real-Time Protection\DisableRealtimeMonitoring = 0x1()') 4
        foreach ($n in 'Controlled Folder Access\ProtectedFolders\C:\GEHEIM', 'Controlled Folder Access\ProtectedFolders\\\srv\GEHEIM', 'Controlled Folder Access\ProtectedFolders\%userprofile%\GEHEIM', 'Controlled Folder Access\AllowedApplications\GEHEIM') { New-Ereignis 5013 'Microsoft-Windows-Windows Defender' @('GEHEIM', "HKLM\SOFTWARE\Microsoft\Windows Defender\Windows Defender Exploit Guard\$n = 0x0") 4 }
        New-Ereignis 5013 'Microsoft-Windows-Windows Defender' @('GEHEIM', 'HKLM\SOFTWARE\Microsoft\Windows Defender\Exclusions\Paths\C:\Users\erika.muster = 0x0') 4
    }
    if ($Log -like '*GroupPolicy/Operational') {
        $n = 3; if ($script:lage.VieleLaeufe) { $n = 300 }
        foreach ($i in 1..$n) { New-Ereignis 4006 'Microsoft-Windows-GroupPolicy' @('GEHEIM', 'GEHEIMDOM\CTX-W001$') 4 'S-1-5-18' $i }
        # Drei Anmeldungen. Die letzte 5016 gehört zu einer Aktualisierung im Hintergrund.
        foreach ($i in 1..3) {
            $e = New-Ereignis 8001 'Microsoft-Windows-GroupPolicy' @([uint32](10 * $i), [uint32]0, 'GEHEIMDOM\erika.muster', [uint32]0, $false) 4 'S-1-5-21-1-2-3-1105'; $e | Add-Member ActivityId "a$i"; $e
            $e = New-Ereignis 5016 'Microsoft-Windows-GroupPolicy' @([uint32](1000 * $i), [uint32]0, 'Ordnerumleitung', '{25537BA6-77A8-11D2-9B6C-0000F8080861}') 4; $e | Add-Member ActivityId "a$i"; $e
        }
        $e = New-Ereignis 5016 'Microsoft-Windows-GroupPolicy' @([uint32]99000, [uint32]0, 'Registrierung', '{x}') 4; $e | Add-Member ActivityId 'b'; $e
    }
    if ($Log -like '*FSLogix*') {
        New-Ereignis 26 'Microsoft-FSLogix-Apps' @("Failed to get computer's group SIDs")
        New-Ereignis 26 'Microsoft-FSLogix-Apps' @('LoadProfile failed for erika.muster on \\SRV-GEHEIM01\profile (0x00000020)')
    }
}
# So beschreibt Windows die Felder. Ältere Fassungen eines Ereignisses haben andere Felder.
function Get-Feldvorlagen([string]$Quelle) {
    $f = switch ($Quelle) {
        'Microsoft-Windows-Kernel-Power' { @{ 41 = 'BugcheckCode', 'BugcheckParameter1', 'BugcheckParameter2', 'BugcheckParameter3', 'BugcheckParameter4', 'SleepInProgress', 'PowerButtonTimestamp' } }
        'Microsoft-Windows-GroupPolicy' { @{ 1058 = 'SupportInfo1', 'SupportInfo2', 'ProcessingMode', 'ProcessingTimeInMilliseconds', 'ErrorCode', 'ErrorDescription', 'DCName', 'GPOCNName', 'FilePath' } }
        'Microsoft-Windows-Resource-Exhaustion-Detector' { @{ 2004 = 'SystemCommitLimit', 'Process_1_Name', 'Process_1_ID', 'Process_2_Name', 'Process_2_ID', 'Process_3_Name', 'Process_3_ID', 'Process_4_Name' } }
        'Microsoft-Windows-User Profiles Service' { @{ 1530 = @('Detail') } }
        'Ntfs' { @{ 55 = 'DriveName', 'DeviceName' } }
        'Microsoft-Windows-Windows Defender' { $x = 'Product Name', 'Threat Name', 'Severity ID', 'Severity Name', 'Detection User', 'Path', 'Action ID', 'Error Code'
            @{ 1116 = $x; 1117 = $x; 1118 = $x; 1119 = $x; 2001 = 'Product Name', 'Error Code'; 2003 = 'Product Name', 'Error Code'; 3002 = 'Product Name', 'Feature Name', 'Error Code'; 5013 = 'Product Name', 'Value' } }
        default { @{} }
    }
    foreach ($id in $f.Keys) {
        New-Objekt @{ Id = [long]$id; Version = [byte]0; Template = '<template xmlns="x"><data name="Alt" inType="a"/></template>' }
        New-Objekt @{ Id = [long]$id; Version = [byte]2; Template = '<template xmlns="x">' + (@($f[$id] | ForEach-Object { "`n  <data name=`"$_`" inType=`"win:UnicodeString`"/>" }) -join '') + '</template>' }
    }
}
function Get-WinEvent {
    [CmdletBinding()] param($LogName, $ListLog, $ListProvider, $FilterXPath, $MaxEvents, [switch]$Oldest, $ComputerName)
    $script:abfragen += New-Objekt @{ Computer = "$ComputerName"; Log = "$LogName$ListLog"; XPath = "$FilterXPath" }
    $nichts = New-Fehler 'NoMatchingEventsFound' 'ObjectNotFound' ([Exception]::new('keine'))
    $log = "$LogName$ListLog"
    if ($ComputerName -and $script:lage.NichtErreichbar -contains $ComputerName) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'System.Diagnostics.Eventing.Reader.EventLogException' 'NotSpecified' ([Exception]::new("RPC $ComputerName")))) }
    if ($ListProvider) {
        if ($ListProvider -eq 'Citrix Desktop Service' -or ($script:lage.OhneEinstellungen -and $ListProvider -like 'Group Policy *')) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'NoMatchingProvidersFound' 'ObjectNotFound' ([Exception]::new('kein Anbieter')))) }
        if ($script:lage.OhneFeldnamen) { return New-Objekt @{ Name = $ListProvider; Events = @() } }
        return New-Objekt @{ Name = $ListProvider; Events = @(Get-Feldvorlagen $ListProvider) }
    }
    if ($script:lage.LogFehlt -contains $log) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'NoMatchingLogsFound' 'ObjectNotFound' ([Exception]::new('kein Protokoll auf SRV-GEHEIM01')))) }
    if ($script:lage.Gesperrt -contains $log) {
        # Windows meldet fehlende Rechte teils als «keine Ereignisse»
        if ($ListLog) { return New-Objekt @{ RecordCount = $null; IsEnabled = $true } }
        $PSCmdlet.ThrowTerminatingError($nichts)
    }
    $leer = $script:lage.LeeresLog -contains $log
    if ($ListLog) { return New-Objekt @{ RecordCount = $(if ($leer) { 0 } else { 100 }); IsEnabled = $true } }
    if ($leer) { $PSCmdlet.ThrowTerminatingError($nichts) }
    if ($script:lage.OhneEinstellungen -and $FilterXPath -match 'EventID=4098') { $PSCmdlet.ThrowTerminatingError($nichts) }
    if (-not $FilterXPath -and -not $Oldest) {
        $e = New-Ereignis 1 'x' @() 4; $e | Add-Member MachineName $(if ($script:lage.NameJetzt) { $script:lage.NameJetzt } elseif ($script:lage.Heisst -and $script:lage.Heisst[$ComputerName]) { $script:lage.Heisst[$ComputerName] } else { $ComputerName }); return $e
    }
    if ($Oldest) { return New-Ereignis 1 'x' @() 4 '' (24 * $script:lage.AeltesterTage) }
    # Das letzte Ereignis vor dem Start, ohne Grenze nach hinten
    if ($FilterXPath -match 'timediff\(@SystemTime\) >= \d+\]') { $e = New-Ereignis 1 'x' @() 4 '' 90; $e | Add-Member MachineName $script:lage.NameVorher; return $e }
    if ($FilterXPath -match 'timediff\(@SystemTime\) >= ') {
        if ($script:lage.LueckeVorStart) { $PSCmdlet.ThrowTerminatingError($nichts) }
        return New-Ereignis 1 'x' @() 4 '' 31
    }
    $quelle = ''; if ($FilterXPath -match "@Name='([^']+)'") { $quelle = $Matches[1] }
    $ids = @([regex]::Matches($FilterXPath, 'EventID=(\d+)') | ForEach-Object { [int]$_.Groups[1].Value })
    $stufen = @([regex]::Matches($FilterXPath, 'Level=(\d)') | ForEach-Object { [int]$_.Groups[1].Value })
    $treffer = @(Get-Vorrat $log | Where-Object { (-not $quelle -or $_.ProviderName -eq $quelle) -and (-not $ids -or $ids -contains $_.Id) -and (-not $stufen -or $stufen -contains $_.Level) })
    # Nicht mit «Select-Object -First»: Windows PowerShell 5.1 legt dessen Abbruch in -ErrorVariable ab, das echte Get-WinEvent nicht
    if ($MaxEvents -and $treffer.Count -gt $MaxEvents) { $treffer = $treffer[0..($MaxEvents - 1)] }
    if (-not $treffer) { $PSCmdlet.ThrowTerminatingError($nichts) }
    # Den Text dieser Ereignisse kann Windows nicht darstellen: Es meldet einen Fehler und liefert sie trotzdem
    if ($script:lage.TextFehlt) { $PSCmdlet.WriteError((New-Fehler 'LogInfoUnavailable,NoEventMessage' 'NotSpecified' ([Exception]::new('GEHEIM')))) }
    if ($script:lage.EreignisKaputt) { $treffer[0] = New-Objekt @{ Id = $treffer[0].Id; Version = [byte]2; ProviderName = $treffer[0].ProviderName; TimeCreated = $treffer[0].TimeCreated; UserId = $null; Level = 'kaputt'; Properties = @() } }
    $treffer
    if ($script:lage.LesenBricht) { $PSCmdlet.WriteError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('GEHEIM')))) }
}

# --- Gruppenrichtlinien ---
function Import-Module { [CmdletBinding()] param($Name, $MinimumVersion, [switch]$PassThru)
    if ($Name -eq 'Microsoft.Graph.Authentication') { $script:graphrufe += 'Modul' }
    if ($script:lage.ModulFehlt) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'Modules_ModuleNotFound' 'ResourceUnavailable' ([IO.FileNotFoundException]::new('Modul auf SRV-GEHEIM01 fehlt')))) }
    if ($PassThru) { New-Objekt @{ Version = [version]'2.30.0' } } }
function Get-GPO { [CmdletBinding()] param([switch]$All) 1..3 | ForEach-Object { New-Objekt @{ Id = "$_$('0' * 7)-0000-0000-0000-000000000000"; DisplayName = "GPO $_" } } }
# Richtlinie 1 setzt Werte zu Defender. Ohne passenden Schlüssel meldet Windows einen Fehler.
function Get-GPRegistryValue { [CmdletBinding()] param($Guid, $Key)
    $script:gpofragen += "$Guid"
    if ($script:lage.GpoWerteGesperrt) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([UnauthorizedAccessException]::new('GEHEIM')))) }
    $d = 'HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows Defender'; $k = $Key -replace '^HKLM', 'HKEY_LOCAL_MACHINE'
    $werte = @{ $d = @('PUAProtection'); "$d\Windows Defender Exploit Guard\ASR\ASROnlyExclusions" = @('D:\GEHEIM\a.exe'); "$d\Windows Defender Exploit Guard\Controlled Folder Access\AllowedApplications" = @('D:\GEHEIM\b.exe'); "$d\Exclusions\Paths" = @('C:\Users\erika.muster\Werkzeug'); "$d\Spynet" = @('SpynetReporting', '-SubmitSamplesConsent') }
    if ($Guid -notlike '1*' -or -not @($werte.Keys | Where-Object { "$_\" -like "$k\*" })) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'UnableToRetrievePolicyRegistryItem' 'InvalidArgument' ([ArgumentException]::new('GEHEIM')))) }
    foreach ($n in $werte[$k]) { New-Objekt @{ FullKeyPath = $k; HasValue = $true; ValueName = $n.TrimStart('-'); PolicyState = $(if ($n -like '-*') { 'Delete' } else { 'Set' }); Value = 'GEHEIM' } }
    $werte.Keys | Where-Object { $_ -like "$k\*" } | ForEach-Object { "$k\" + ($_.Substring($k.Length + 1) -replace '\\.*$', '') } | Sort-Object -Unique | ForEach-Object { New-Objekt @{ FullKeyPath = $_; Hive = 'LocalMachine' } } }

# --- Citrix Monitor Service ---
class Webfehler : Exception { $Response; $Status; Webfehler([int]$Code, [string]$Status) : base('GEHEIM Meldung des Servers') { $this.Status = $Status; if ($Code) { $this.Response = [pscustomobject]@{ StatusCode = $Code } } } }
$script:anfragen = @(); $script:pausen = @()
function Get-Anfragen { $a = $script:anfragen; $script:anfragen = @(); $a }
function Get-Pausen { $a = $script:pausen; $script:pausen = @(); $a }
function Start-Sleep { [CmdletBinding()] param($Seconds, $Milliseconds) if ($Seconds) { $script:pausen += $Seconds } else { $script:takt++ } }

# Andere Systeme. Ohne Angabe antwortet jedes mit dem echten Skript unter seinem Namen. lage.Ziele: Name (ohne Domäne) und Abweichung.
$script:takt = 0; $script:auftraege = @(); $script:hoechstens = 0
function Get-Auftraege { $a = $script:auftraege; $h = $script:hoechstens; $script:auftraege = @(); $script:hoechstens = 0; @{ Liste = $a; Gleichzeitig = $h } }
function New-PSSessionOption { [CmdletBinding()] param([switch]$NoMachineProfile, $OpenTimeout, $CancelTimeout, $ProxyAccessType) New-Objekt $PSBoundParameters }
function Invoke-Command { [CmdletBinding()] param($ComputerName, $FilePath, $ArgumentList, $SessionOption, [switch]$AsJob)
    $kurz = ($ComputerName -split '\.')[0].ToUpper(); $z = $script:lage.Ziele; if ($z) { $z = $z[$kurz] }; if (-not $z) { $z = @{} }
    $j = New-Objekt @{ Name = $ComputerName; Kurz = $kurz; Ziel = $z; Angaben = $ArgumentList; PSEndTime = $(if (-not $z.OhneEnde) { (Get-Date).AddSeconds(-1 * [int]$z.Ende) }); Fertig = $script:takt + 1; Gestoppt = $false; Entfernt = $false }
    $j | Add-Member -MemberType ScriptProperty -Name State -Value { if ($this.Gestoppt) { 'Stopped' } elseif ($this.Ziel.Haengt -or (Get-Takt) -lt $this.Fertig) { 'Running' } elseif ($this.Ziel.Fehler) { 'Failed' } else { 'Completed' } }
    $script:auftraege += $j
    $offen = @($script:auftraege | Where-Object { -not $_.Entfernt }).Count; if ($offen -gt $script:hoechstens) { $script:hoechstens = $offen }
    $j }
# Läuft im Bereich der Tests, nicht in dem dieses Moduls
function Set-Zielskript([scriptblock]$Aktion) { $script:zielskript = $Aktion }
function Get-Takt { $script:takt }
function Stop-Job { [CmdletBinding()] param($Job) $Job.Gestoppt = $true }
function Remove-Job { [CmdletBinding()] param($Job, [switch]$Force) $Job.Entfernt = $true }
function Receive-Job { [CmdletBinding()] param($Job)
    $z = $Job.Ziel
    if ($z.Fehler) { $PSCmdlet.ThrowTerminatingError((New-Fehler $z.Fehler 'OpenError' ([Management.Automation.Remoting.PSRemotingTransportException]::new("GEHEIM $($Job.Name)")))) }
    if ($z.Antwort) { return $z.Antwort }
    $alt = $env:COMPUTERNAME; $lage = $script:lage; $env:COMPUTERNAME = $(if ($z.Heisst) { $z.Heisst } else { $Job.Kurz }); $script:lage = $lage.Clone(); foreach ($k in $z.Keys) { $script:lage[$k] = $z[$k] }
    $a = $Job.Angaben
    try {
        $t = & $script:zielskript $a[0] $a[1] $a[2] $a[3]
        # Die Uhr des Ziels steht als Text in der Antwort. lage.Uhr verschiebt sie, lage.OhneUhr lässt sie weg.
        if ($z.OhneUhr) { $t = $t -replace '"Uhr":"[^"]+",', '' }
        elseif ($z.Uhr -or $z.Ende) { $t = $t -replace '"Uhr":"[^"]+"', ('"Uhr":"' + (Get-Date).ToUniversalTime().AddSeconds([int]$z.Uhr - [int]$z.Ende).ToString('yyyy-MM-ddTHH\:mm\:ssZ') + '"') }
        $t
    } finally { $env:COMPUTERNAME = $alt; $script:lage = $lage } }
$script:citrixfelder = @{
    Session = 'SessionKey', 'StartDate', 'LogOnDuration', 'UserId', 'MachineId', 'CreatedDate'
    Connection = 'Id', 'ClientName', 'ClientAddress', 'IsReconnect', 'CreatedDate', 'BrokeringDuration', 'AuthenticationDuration', 'VMStartStartDate', 'VMStartEndDate', 'HdxStartDate', 'HdxEndDate', 'GpoStartDate', 'GpoEndDate',
        'LogOnScriptsStartDate', 'LogOnScriptsEndDate', 'ProfileLoadStartDate', 'ProfileLoadEndDate', 'InteractiveStartDate', 'InteractiveEndDate'
    Machine = 'Id', 'DnsName', 'DesktopGroupId', 'AssociatedUserNames', 'LifecycleState'
    DesktopGroup = 'Id', 'Name', 'SessionSupport', 'IsRemotePC', 'LifecycleState'
    ResourceUtilizationSummary = 'SummaryDate', 'AvgPercentCpu', 'AvgUsedMemory', 'AvgTotalMemory', 'TotalSessionCount', 'UptimeInMinutes', 'Granularity', 'MachineId'
    FailureLogSummary = 'Id', 'SummaryDate', 'DesktopGroupId', 'FailureCategory', 'FailureCode', 'FailureCount', 'Granularity'
    SessionActivitySummary = 'Id', 'SummaryDate', 'DesktopGroupId', 'TotalLogOnCount', 'Granularity'
}
function Get-Citrixzeit([int]$TageZurueck, [string]$Uhrzeit) { (Get-Date).Date.AddDays(-1 * $TageZurueck).ToString('yyyy-MM-dd') + "T${Uhrzeit}Z" }
# Maschinen und Gruppen tragen eine GUID
$script:m = @{}; foreach ($n in 1..5) { $script:m[$n] = "11111111-0000-0000-0000-00000000000$n" }
$script:g = @{}; foreach ($n in 1..2) { $script:g[$n] = "22222222-0000-0000-0000-00000000000$n" }
function Get-Citrixdaten([string]$Menge, $c) {
    switch ($Menge) {
        'Sessions' { foreach ($d in @(1..10 | ForEach-Object { $_ * 10000 }) + @($null, -5)) { @{ StartDate = (Get-Citrixzeit $(if ($d -eq 10000) { 5 } else { 3 }) '11:00:00'); LogOnDuration = $d; User = 'erika.muster' } } }
        'Connections' {
            $z = { param($s) Get-Citrixzeit 3 ('07:00:{0:00}.5' -f $s) }
            @{ IsReconnect = $false; BrokeringDuration = 1200; AuthenticationDuration = 1400; GpoStartDate = (& $z 10); GpoEndDate = (& $z 28); ClientName = 'GEHEIM-PC' }
            @{ IsReconnect = $false; BrokeringDuration = 800; AuthenticationDuration = $null; GpoStartDate = (& $z 10); GpoEndDate = (& $z 30) }
            @{ IsReconnect = $false; BrokeringDuration = -7; GpoStartDate = (& $z 30); GpoEndDate = (& $z 10) }
            @{ IsReconnect = $true; BrokeringDuration = 900000; GpoStartDate = (& $z 0); GpoEndDate = (& $z 59) }
        }
        'Machines' {
            if (-not $c.NurPersoenlich) { @{ Id = $script:m[1]; DnsName = 'ctx-w001.geheim.test'; DesktopGroupId = $script:g[1] }; @{ Id = $script:m[2]; DnsName = 'ctx-w002.geheim.test'; DesktopGroupId = $script:g[1] } }
            @{ Id = $script:m[3]; DnsName = 'ddc.geheim.test'; DesktopGroupId = $null }
            if ($c.Persoenlich) { foreach ($n in 4, 5) { @{ Id = $script:m[$n]; DnsName = 'pc-hans.geheim.test'; DesktopGroupId = $script:g[2] } } }
        }
        'DesktopGroups' {
            if (-not $c.NurPersoenlich) { @{ Id = $script:g[1]; Name = 'Büro Standard'; SessionSupport = $(if ($c.AlsText) { 'MultiSession' } else { 2 }); IsRemotePC = $false } }
            if ($c.Persoenlich) { @{ Id = $script:g[2]; Name = 'PC von Hans'; SessionSupport = $(if ($c.AlsText) { 'SingleSession' } else { 1 }); IsRemotePC = $true } }
        }
        # Je Gruppe eine eigene, eine persönliche und eine, die es nicht mehr gibt
        'FailureLogSummaries' { if (-not $c.OhneFehler) {
            $art = @(0, 1, 2); if ($c.AlsText) { $art = 'Unknown', 'Connection', 'Machine' }; if ($c.Unklar) { $c.Unklar }
            @{ SummaryDate = (Get-Citrixzeit 3 '00:00:00'); DesktopGroupId = $script:g[1]; FailureCategory = $art[1]; FailureCode = 100; FailureCount = 7 }
            @{ SummaryDate = (Get-Citrixzeit 2 '00:00:00'); DesktopGroupId = $script:g[1]; FailureCategory = $art[1]; FailureCode = 100; FailureCount = 5 }
            @{ SummaryDate = (Get-Citrixzeit 2 '00:00:00'); DesktopGroupId = $script:g[1]; FailureCategory = $art[1]; FailureCode = 26; FailureCount = 2 }
            @{ SummaryDate = (Get-Citrixzeit 2 '00:00:00'); DesktopGroupId = $script:g[1]; FailureCategory = $art[2]; FailureCode = 4; FailureCount = 900 }
            @{ SummaryDate = (Get-Citrixzeit 2 '00:00:00'); DesktopGroupId = $script:g[2]; FailureCategory = $art[1]; FailureCode = 4; FailureCount = 3 }
            @{ SummaryDate = (Get-Citrixzeit 2 '00:00:00'); DesktopGroupId = '22222222-0000-0000-0000-000000000009'; FailureCategory = $art[1]; FailureCode = 3; FailureCount = 1 }
        } }
        'SessionActivitySummaries' {
            foreach ($t in 3, 2) { @{ SummaryDate = (Get-Citrixzeit $t '00:00:00'); DesktopGroupId = $script:g[1]; TotalLogOnCount = 100 }; @{ SummaryDate = (Get-Citrixzeit $t '00:00:00'); DesktopGroupId = $script:g[2]; TotalLogOnCount = 10 } }
        }
        'ResourceUtilizationSummary' {
            foreach ($t in 3, 2) { @{ MachineId = $script:m[1]; SummaryDate = "$((Get-Date).Year - 1)-12-1${t}T08:00:00Z"; AvgPercentCpu = 40 + 10 * $t; AvgUsedMemory = 6GB; AvgTotalMemory = 8GB; TotalSessionCount = 10 * $t } }
            @{ MachineId = $script:m[1]; SummaryDate = "$((Get-Date).Year - 1)-12-13T09:00:00Z"; AvgPercentCpu = 20; AvgUsedMemory = 4GB; AvgTotalMemory = 0; TotalSessionCount = 5 }
            @{ MachineId = $script:m[2]; SummaryDate = "$((Get-Date).Year - 1)-12-13T09:00:00Z"; AvgPercentCpu = 33.4; AvgUsedMemory = 4GB; AvgTotalMemory = 8GB; TotalSessionCount = 7 }
        }
    }
}
function Invoke-WebRequest { [CmdletBinding()] param($Uri, $Method, [switch]$UseBasicParsing, [switch]$UseDefaultCredentials, $MaximumRedirection, $TimeoutSec, [switch]$NoProxy, [switch]$AllowUnencryptedAuthentication)
    $script:anfragen += "$Method $Uri"
    $c = $script:lage.Citrix; if (-not $c) { $c = @{} }
    $weg = "$Uri" -replace '^(https?)://[^/]+/Citrix/Monitor/OData/v4/Data/', '$1 '
    $fehler = $null
    if ($c.OhneHttps -and $Uri -like 'https:*') { $fehler = [Webfehler]::new(0, 'ConnectFailure') }
    if ($c.Abbruch -and $Uri -like 'https:*') { $fehler = [Webfehler]::new(0, 'SendFailure') }
    # Ab PowerShell 6 verlangt der echte Befehl das ausdrücklich
    if ($Uri -like 'http:*' -and $PSVersionTable.PSVersion.Major -ge 6 -and -not $AllowUnencryptedAuthentication) { $fehler = [Webfehler]::new(0, 'Unverschluesselt') }
    if ($c.Zertifikat -and $Uri -like 'https:*') { $fehler = [Webfehler]::new(0, 'TrustFailure') }
    if ($c.Status -and $weg -match $c.Bei) { if (-not $c.Einmal -or -not $c.Gemeldet) { $c.Gemeldet = $true; $fehler = [Webfehler]::new($c.Status, 'ProtocolError') } }
    if ($fehler) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'WebCmdletWebResponseException' 'InvalidOperation' $fehler)) }
    if ($weg -like '*$metadata') {
        $t = '<?xml version="1.0"?><edmx:Edmx xmlns:edmx="http://docs.oasis-open.org/odata/ns/edmx"><edmx:DataServices><Schema xmlns="http://docs.oasis-open.org/odata/ns/edm">'
        foreach ($k in $script:citrixfelder.Keys) { $t += "<EntityType Name=`"$k`">"; foreach ($f in $script:citrixfelder[$k]) { if ($f -ne $c.OhneFeld) { $t += "<Property Name=`"$f`"/>" } }; $t += '</EntityType>' }
        $t += '</Schema></edmx:DataServices></edmx:Edmx>'
    }
    else {
        $menge = $weg -replace '^\w+ (\w+).*$', '$1'; $seite = 1; if ($weg -match 'skiptoken=(\d+)') { $seite = [int]$Matches[1] }
        # Der echte Dienst filtert selbst
        $nur = @{}; if ($weg -match '(MachineId|DesktopGroupId)%20eq%20([0-9a-f-]+)') { $nur[$Matches[1]] = $Matches[2] }
        $antwort = @{ value = @(if (-not $c.Leer) { Get-Citrixdaten $menge $c | Where-Object { $z = $_; @($nur.Keys | Where-Object { $z[$_] -ne $nur[$_] }).Count -eq 0 } }) }
        if ($menge -eq 'Sessions' -and $seite -lt $c.Seiten) { $antwort['@odata.nextLink'] = ("$Uri" -replace '\?.*$', "?`$skiptoken=$($seite + 1)") -replace $(if ($c.Relativ) { '^.*/' } else { '//[^/]+/' }), $(if ($c.Relativ) { '' } elseif ($c.Fremd) { "//$($c.Fremd)/" } else { '$0' })
            if ($c.Unklar) { $antwort['@odata.nextLink'] = 'https://fremd.example/anderes?x=1' } }
        $t = $antwort | ConvertTo-Json -Depth 5
    }
    New-Objekt @{ StatusCode = 200; RawContentStream = [IO.MemoryStream]::new([Text.Encoding]::UTF8.GetBytes($t)) }
}

# --- Microsoft Graph ---
$script:graphrufe = @()
function Get-Graphrufe { $a = $script:graphrufe; $script:graphrufe = @(); $a }
class Graphfehler : Exception { [object]$Response; Graphfehler([int]$Status) : base('Fehler bei erika.muster@geheim.test') { $this.Response = [pscustomobject]@{ StatusCode = [Net.HttpStatusCode]$Status } } }
function Connect-MgGraph { [CmdletBinding()] param($ContextScope, [switch]$NoWelcome, $Scopes)
    $script:graphrufe += "Anmelden $ContextScope $NoWelcome $Scopes".Trim()
    if ($script:lage.Graph.Abgebrochen) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'Authentication' 'AuthenticationError' ([OperationCanceledException]::new('erika.muster@geheim.test')))) } 'Willkommen' }
function Get-MgContext { $r = $script:lage.Graph.Rechte; if ($null -eq $r) { $r = 'openid', 'User.Read', 'Policy.Read.All', 'RoleManagement.Read.Directory', 'Application.Read.All' }
    New-Objekt @{ TenantId = '11111111-2222-3333-4444-555555555555'; Account = 'erika.muster@geheim.test'; Scopes = $r } }
function Disconnect-MgGraph { [CmdletBinding()] param() $script:graphrufe += 'Abmelden'; New-Objekt @{ Account = 'erika.muster@geheim.test' } }
function Get-Kennung([int]$Nr) { "$Nr$Nr$Nr$Nr$Nr$Nr$Nr$Nr-0000-0000-0000-000000000000" }
$script:rolle = @{ Global = '62e90394-69f5-4237-9190-012177145e10'; Sicherheit = '194ae4cb-b126-40b2-bd5b-6091b380977d'; Exchange = '29232cdf-9323-42fd-ade2-1d097af3e4de'; Helpdesk = '729827e3-9c14-49f7-bb1b-9608f156bbb8'
    Anwendungen = '9b895d92-2cd3-44c7-9d02-a6ac2d5ea5c3'; Benutzer = 'fe930be7-5e62-47db-91af-98c3a49a38b1'; Leser = '88d8e3e3-8f55-4a1e-953a-9b9898b8876b' }
function New-Rollenzeile([string]$Rolle, [int]$Nr, [string]$Name, $Weitere, [string]$Art = 'user', [string]$Bereich = '/') {
    $p = @{ '@odata.type' = "#microsoft.graph.$Art"; id = (Get-Kennung $Nr); displayName = 'Erika Geheim'; mail = 'hans.muster@geheim.test'; userPrincipalName = $Name; accountEnabled = $true; userType = 'Member'; onPremisesSyncEnabled = $null }
    foreach ($k in $Weitere.Keys) { $p[$k] = $Weitere[$k] }
    if ($Art -ne 'user') { foreach ($k in 'userPrincipalName', 'accountEnabled', 'userType', 'onPremisesSyncEnabled') { $p.Remove($k) } }
    @{ id = 'x'; roleDefinitionId = $script:rolle[$Rolle]; principalId = $p.id; directoryScopeId = $Bereich; principal = $p }
}
function New-Zugriffsrichtlinie([string]$Name, [string]$Zustand, $Benutzer, $Bedingungen, $Vorgaben) {
    $u = @{ includeUsers = @('All'); excludeUsers = @(); includeGroups = @(); excludeGroups = @(); includeRoles = @(); excludeRoles = @(); includeGuestsOrExternalUsers = $null; excludeGuestsOrExternalUsers = $null }
    foreach ($k in $Benutzer.Keys) { $u[$k] = $Benutzer[$k] }
    $c = @{ '@odata.type' = 'x'; users = $u; applications = @{ includeApplications = @('All'); excludeApplications = @(); includeUserActions = @(); applicationFilter = $null }; clientAppTypes = @('all'); signInRiskLevels = @(); userRiskLevels = @(); platforms = $null; locations = $null; devices = $null; authenticationFlows = $null; insiderRiskLevels = $null }
    foreach ($k in $Bedingungen.Keys) { $c[$k] = $Bedingungen[$k] }
    $g = @{ operator = 'OR'; builtInControls = @('mfa'); customAuthenticationFactors = @(); termsOfUse = @(); authenticationStrength = $null }
    foreach ($k in $Vorgaben.Keys) { $g[$k] = $Vorgaben[$k] }
    @{ id = (Get-Kennung 9); displayName = $Name; state = $Zustand; conditions = $c; grantControls = $g; sessionControls = $null }
}
function Get-Graphdaten([string]$Pfad) {
    switch -Wildcard ($Pfad) {
        'policies/identitySecurityDefaultsEnforcementPolicy' { @{ id = 'x'; isEnabled = $false } }
        'identity/conditionalAccess/policies' {
            @{ value = @(
                    New-Zugriffsrichtlinie 'Mehrstufig für alle, ohne hans.muster@geheim.test' 'enabled' @{ excludeUsers = @((Get-Kennung 7), (Get-Kennung 8), 'GuestsOrExternalUsers'); excludeGroups = @(Get-Kennung 6); excludeRoles = @($script:rolle.Leser) } @{} @{}
                    New-Zugriffsrichtlinie 'Gerätecode sperren' 'enabled' @{} @{ authenticationFlows = @{ transferMethods = 'deviceCodeFlow,authenticationTransfer' } } @{ builtInControls = @('block') }
                    New-Zugriffsrichtlinie 'Administratoren' 'enabledForReportingButNotEnforced' @{ includeUsers = @((Get-Kennung 5), 'GuestsOrExternalUsers'); includeRoles = @($script:rolle.Global) } @{
                        locations = @{ includeLocations = @('All'); excludeLocations = @('AllTrusted') }; platforms = @{ includePlatforms = @('all'); excludePlatforms = @() }; devices = @{ deviceFilter = @{ mode = 'exclude'; rule = 'GEHEIM' } }; signInRiskLevels = @('high'); neueBedingung = @('x') } @{
                        operator = 'AND'; builtInControls = @('compliantDevice'); termsOfUse = @('x'); authenticationStrength = $(if ($script:lage.Graph.Staerke) { $script:lage.Graph.Staerke } else { @{ displayName = 'Phishing'; requirementsSatisfied = 'mfa'; allowedCombinations = @('fido2', 'windowsHelloForBusiness') } }) }) } }
        'policies/authenticationMethodsPolicy' { @{ policyMigrationState = 'migrationComplete'; authenticationMethodConfigurations = @(@{ id = 'Fido2'; state = 'enabled' }, @{ id = 'Sms'; state = 'enabled' }, @{ id = 'Voice'; state = 'disabled' }) } }
        'applications?$select=displayName,passwordCredentials,keyCredentials&$top=999' {
            $ab = (Get-Date).AddDays(-10); $bis = (Get-Date).AddDays(50); $alt = (Get-Date).AddDays(-5)
            @{ value = @(
                    @{ displayName = 'Beispiel-Lohn'; passwordCredentials = @(@{ displayName = 'GEHEIM'; hint = 'GEH'; keyId = 'GEHEIM'; endDateTime = $bis.ToString('o') }, @{ hint = 'GEH'; endDateTime = $alt }); keyCredentials = @() }
                    @{ displayName = 'Beispiel-Portal'; passwordCredentials = @(); keyCredentials = @(@{ key = 'GEHEIM'; startDateTime = $ab; endDateTime = $ab.AddDays(730) }, @{ startDateTime = $ab; endDateTime = $ab.AddDays(90) }) }
                    @{ displayName = 'Beispiel-Abgelaufen'; passwordCredentials = @(@{ hint = 'GEH'; endDateTime = $alt }); keyCredentials = @(@{ startDateTime = $ab.AddDays(-900); endDateTime = $alt }) }
                    @{ displayName = 'Beispiel-Ohne'; passwordCredentials = @(); keyCredentials = @() }) } }
        'policies/authorizationPolicy' { @{ allowInvitesFrom = 'everyone'; guestUserRoleId = '10dae51f-b6af-4016-8d66-8c2a99b929b3'; defaultUserRolePermissions = @{ allowedToCreateApps = $true; allowedToCreateTenants = $false; permissionGrantPoliciesAssigned = @('ManagePermissionGrantsForSelf.microsoft-user-default-legacy') } } }
        'roleManagement/directory/roleAssignments?$expand=principal' {
            $weiter = 'https://graph.microsoft.com/v1.0/roleManagement/directory/roleAssignments?$expand=principal&$skiptoken=2'; if ($script:lage.Graph.Fremd) { $weiter = $script:lage.Graph.Fremd }
            @{ '@odata.nextLink' = $weiter; value = @(
                    New-Rollenzeile Global 1 'a.beispiel@muster.example' @{ onPremisesSyncEnabled = $true }
                    New-Rollenzeile Global 2 'notfall1@muster.example'
                    New-Rollenzeile Sicherheit 3 'g.gast_fremd.example#EXT#@muster.example' @{ userType = 'Guest' }
                    New-Rollenzeile Exchange 4 '' @{} 'group') } }
        '*roleAssignments*skiptoken=2' {
            @{ value = @(
                    New-Rollenzeile Anwendungen 5 '' @{} 'servicePrincipal'
                    New-Rollenzeile Helpdesk 6 '' @{ userPrincipalName = $null; accountEnabled = $null; userType = $null }
                    New-Rollenzeile Leser 7 'z.leser@muster.example'
                    New-Rollenzeile Benutzer 8 'v.einheit@muster.example' @{} 'user' '/administrativeUnits/x'
                    New-Rollenzeile Helpdesk 9 'u.unauffaellig@muster.example') } }
        'roleManagement/directory/roleEligibilitySchedules?$expand=principal' {
            @{ value = @(
                    New-Rollenzeile Global 1 'a.beispiel@muster.example' @{ onPremisesSyncEnabled = $true }
                    New-Rollenzeile Global 10 'd.abruf@muster.example' @{ accountEnabled = $false }) } }
        default { throw "Unerwartete Abfrage $Pfad" }
    }
}
function Invoke-MgGraphRequest { [CmdletBinding()] param($Method, $Uri, $OutputType)
    $script:graphrufe += "$Method $Uri"
    $pfad = "$Uri" -replace '^/v1\.0/', ''
    foreach ($k in $script:lage.Graph.Status.Keys) { if ($pfad -like "*$k*") { $PSCmdlet.ThrowTerminatingError((New-Fehler 'Graph' 'InvalidOperation' ([Graphfehler]::new($script:lage.Graph.Status[$k])))) } }
    Get-Graphdaten $pfad
}

# --- Eingaben, Prozesse und Fenster ---
$script:ausgabe = @(); $script:prozesse = @()
function Write-Host { [CmdletBinding()] param([Parameter(Position = 0)]$Object, $ForegroundColor) $script:ausgabe += "$Object" }
function Read-Host { [CmdletBinding()] param([Parameter(Position = 0)]$Prompt)
    $script:ausgabe += "$Prompt"; $a, $rest = $script:lage.Antworten; $script:lage.Antworten = @($rest); "$a" }
function Start-Process { [CmdletBinding()] param($FilePath, $ArgumentList, $Verb) $script:prozesse += New-Objekt @{ Datei = $FilePath; Argumente = "$ArgumentList"; Verb = "$Verb" } }
function Get-Ausgabe { $a = $script:ausgabe -join "`n"; $script:ausgabe = @(); $a }
function Get-Prozesse { $a = $script:prozesse; $script:prozesse = @(); $a }

# Ein Element des Fensters, das sich Eigenschaften merkt und Ereignisse auslösen lässt
function New-Element([string]$Name) {
    $o = New-Objekt @{ Name = $Name; Text = ''; Content = ''; Visibility = ''; IsEnabled = $true; IsChecked = $false; Foreground = ''; Background = ''; BorderBrush = ''; Fill = ''; Source = $null; Tag = ''; Handler = @{}; Teile = @{}; Children = (New-Object Collections.ArrayList); Offen = $true; Dispatcher = $null }
    $o.Dispatcher = New-Objekt @{ Zeichnet = 0 }
    $o.Dispatcher | Add-Member ScriptMethod Invoke { $this.Zeichnet++ }
    foreach ($e in 'Click', 'Checked', 'Unchecked', 'Closing', 'TextChanged', 'LostFocus') { $o | Add-Member ScriptMethod "Add_$e" ([scriptblock]::Create("`$this.Handler['$e'] = `$args[0]")) }
    $o | Add-Member ScriptMethod FindName { if (-not $this.Teile.ContainsKey($args[0])) { $this.Teile[$args[0]] = New-Element $args[0] }; $this.Teile[$args[0]] }
    $o | Add-Member ScriptMethod Close { $this.Offen = $false }
    $o | Add-Member ScriptMethod ShowDialog { }
    $o
}

Export-ModuleMember -Function *
