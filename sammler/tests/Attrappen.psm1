# Ersatz für die Befehle von Windows und Hilfen für die Tests. Alle Namen, SIDs und Werte sind erfunden.
# Als Modul geladen, damit alles auch bei Constrained Language Mode voll läuft.
$script:fehler = 0; $script:anzahl = 0

function Pruefe([string]$Name, $Bedingung) {
    $script:anzahl++
    if ($Bedingung) { Microsoft.PowerShell.Utility\Write-Host "ok      $Name" }
    else { $script:fehler++; Microsoft.PowerShell.Utility\Write-Host "FEHLER  $Name" -ForegroundColor Red }
}
function Get-Pruefstand { @{ Anzahl = $script:anzahl; Fehler = $script:fehler } }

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
        foreach ($t in Find-Ast $Quelltext.Ast $art) { if ($Liste.Typen -notcontains $t.TypeName.FullName) { $t.TypeName.FullName } }
    }
    foreach ($c in Find-Ast $Quelltext.Ast 'CommandAst') {
        if ($c.GetCommandName() -eq 'New-Object' -and $Liste.Typen -notcontains "$($c.CommandElements[-1].Extent.Text)") { $c.Extent.Text }
        if ($c.GetCommandName() -eq 'Add-Type' -and $c.Extent.Text -notmatch '^Add-Type -AssemblyName \w+(, \w+)*$') { $c.Extent.Text }
    }
    foreach ($m in Find-Ast $Quelltext.Ast 'InvokeMemberExpressionAst') {
        $statisch = $m.Static
        $name = "$($m.Member.Extent.Text)"
        if ($statisch) { $name = "$($m.Expression.Extent.Text)::$name" }
        if ($Liste.Methoden -notcontains $name) { $name }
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

$env:COMPUTERNAME = 'CTX-W001'; $env:USERNAME = 'erika.muster'; $env:USERDNSDOMAIN = 'geheim.test'; $env:USERDOMAIN = 'GEHEIMDOM'

function New-Objekt([hashtable]$Werte) { [pscustomobject]$Werte }
function New-Fehler([string]$Id, [string]$Kategorie, $Ausnahme) { New-Object System.Management.Automation.ErrorRecord($Ausnahme, $Id, $Kategorie, $null) }
function New-Ausnahme([string]$Text, [int]$Code) { [Runtime.InteropServices.COMException]::new($Text, $Code) }

# Zustand des vorgetäuschten Systems. Set-Lage ohne Angabe stellt den Normalfall her.
$script:lage = @{}
function Set-Lage([hashtable]$Neu) {
    $script:lage = @{ Admin = $true; DefenderAus = $false; ZustandAus = $false; FslogixFehlt = $false; FslogixGesperrt = $false; EntraUnlesbar = $false; OfficeFehlt = $false }
    if ($Neu) { foreach ($k in $Neu.Keys) { $script:lage[$k] = $Neu[$k] } }
}
Set-Lage

function Get-MpPreference { [CmdletBinding()] param()
    if ($script:lage.DefenderAus) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'HRESULT 0x800106ba' 'NotSpecified' (New-Ausnahme 'aus auf GEHEIM' 0))) }
    $pfade = @('C:\Users\erika.muster\Werkzeug'); if (-not $script:lage.Admin) { $pfade = @('N/A: Must be an administrator to view exclusions') }
    New-Objekt @{ ExclusionPath = $pfade; DisableRealtimeMonitoring = $false; MAPSReporting = [byte]2; ComputerID = 'GEHEIM-ID'; PSComputerName = $null; CimClass = 'x' } }
function Get-MpComputerStatus { [CmdletBinding()] param()
    if ($script:lage.DefenderAus -or $script:lage.ZustandAus) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'HRESULT 0x800106ba' 'NotSpecified' (New-Ausnahme 'aus' 0))) }
    New-Objekt @{ AMRunningMode = 'Normal'; AntivirusSignatureLastUpdated = (Get-Date); ComputerID = 'GEHEIM-ID' } }
function Get-CimInstance { [CmdletBinding()] param($ClassName)
    if ($ClassName -eq 'Win32_ComputerSystem') { return New-Objekt @{ PartOfDomain = $true; UserName = 'GEHEIMDOM\erika.muster' } }
    New-Objekt @{ LastBootUpTime = (Get-Date).AddHours(-30) } }

$script:registry = @{
    'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' = @{ ProductName = 'Windows Server 2022 Standard'; DisplayVersion = '21H2'; CurrentBuild = '20348'; UBR = 2849; InstallationType = 'Server'; RegisteredOwner = 'erika.muster' }
    'HKLM:\SOFTWARE\Microsoft\Office\ClickToRun\Configuration' = @{ VersionToReport = '16.0.17928.20000'; UpdateChannel = 'http://officecdn.example/x'; ProductReleaseIds = 'O365ProPlusRetail'; EmailAddress = 'erika@muster.example' }
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall' = $null
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\A' = @{ DisplayName = 'Beispiel Virtual Delivery Agent'; DisplayVersion = '2402'; Publisher = 'Beispiel' }
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\B' = @{ NoRemove = 1 }
    'HKLM:\SOFTWARE\FSLogix' = $null
    'HKLM:\SOFTWARE\FSLogix\Profiles' = @{ Enabled = 1; VHDLocations = @('\\dateiserver\profile'); CCDLocations = 'type=azure,connectionString="AccountKey=GEHEIMSCHLUESSEL=="' }
    'HKLM:\SOFTWARE\FSLogix\Profiles\Sessions' = $null
    'HKLM:\SOFTWARE\FSLogix\Profiles\Sessions\S-1-5-21-1-2-3-1105' = @{ ProfilePath = 'C:\Users\erika.muster' }
    'HKLM:\SOFTWARE\FSLogix\Profiles\ObjectSpecific\S-1-5-21-1-2-3-1105' = @{ Enabled = 0 }
    'HKLM:\SYSTEM\CurrentControlSet\Control\CloudDomainJoin\JoinInfo' = $null
}
function Get-Sichtbar { @($script:registry.Keys | Where-Object { -not ($script:lage.FslogixFehlt -and $_ -like '*FSLogix*') -and -not ($script:lage.OfficeFehlt -and $_ -like '*Office*') } | Sort-Object) }
function New-Schluessel([string]$Pfad) { New-Objekt @{ PSPath = $Pfad; Name = $Pfad -replace '^HKLM:', 'HKEY_LOCAL_MACHINE' } }
function Test-Path { [CmdletBinding()] param($Path, $LiteralPath)
    if ("$Path$LiteralPath" -like 'HKLM:*') { return (Get-Sichtbar) -contains "$Path$LiteralPath" }
    Microsoft.PowerShell.Management\Test-Path @PSBoundParameters }
function Get-Item { [CmdletBinding()] param($LiteralPath)
    if ($LiteralPath -like 'HKLM:*') { return New-Schluessel $LiteralPath }
    Microsoft.PowerShell.Management\Get-Item @PSBoundParameters }
function Get-ItemProperty { [CmdletBinding()] param($LiteralPath)
    if ((Get-Sichtbar) -notcontains $LiteralPath) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'PathNotFound' 'ObjectNotFound' (New-Ausnahme 'fehlt' 0))) }
    $w = $script:registry[$LiteralPath]; if (-not $w) { return }
    $o = New-Objekt $w; $o | Add-Member PSPath $LiteralPath; $o }
function Get-ChildItem { [CmdletBinding()] param($Path, $LiteralPath, [switch]$Recurse, [switch]$File, [switch]$Directory)
    $p = "$Path$LiteralPath"
    if ($p -notlike 'HKLM:*') { return Microsoft.PowerShell.Management\Get-ChildItem @PSBoundParameters }
    if ($p -like '*JoinInfo' -and $script:lage.EntraUnlesbar) { $PSCmdlet.ThrowTerminatingError((New-Fehler 'x' 'PermissionDenied' ([Security.SecurityException]::new('gesperrt')))) }
    foreach ($k in Get-Sichtbar) {
        if (-not $k.StartsWith("$p\")) { continue }
        if (-not $Recurse -and $k.Substring($p.Length + 1).Contains('\')) { continue }
        if ($script:lage.FslogixGesperrt -and $k -like '*\ObjectSpecific\*') {
            $PSCmdlet.WriteError((New-Object System.Management.Automation.ErrorRecord([Security.SecurityException]::new('gesperrt'), 'x', 'PermissionDenied', 'HKEY_LOCAL_MACHINE\SOFTWARE\FSLogix\Profiles\ObjectSpecific'))); continue
        }
        New-Schluessel $k
    } }

Export-ModuleMember -Function *
