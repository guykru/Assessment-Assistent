<#
.SYNOPSIS
    Assessment Assistent, Sammler. Liest nur.
.DESCRIPTION
    Der Sammler ändert und installiert nichts und überträgt keine gesammelten Daten.
    Er baut keine Verbindung ins Internet auf. Er schreibt nur in den Zielordner:
      1. ein ZIP mit den gelesenen Daten. Sie geben es selbst von Hand weiter.
      2. einen Testbericht ohne Namen und Werte.
    Vor dem Start zeigt er, was er liest, und wartet auf Ihre Bestätigung.
.PARAMETER Modus
    Worker oder Verwaltungsserver. Ohne Angabe wählen Sie im Fenster.
.PARAMETER Tage
    Zeitraum der Ereignisse, 1 bis 30 Tage. Standard 14.
.PARAMETER Worker
    Namen weiterer Worker. Von ihnen werden nur Ereignisse gelesen.
.PARAMETER Zielordner
    Bestehender Ordner für die Ausgabe. Standard: Ordner des Skripts.
.PARAMETER Textmodus
    Ohne Fenster arbeiten.
.EXAMPLE
    .\Sammler.ps1 -Modus Worker -Tage 14 -Textmodus
#>
# Urheberhinweis: offen
param(
    [ValidateSet('Worker', 'Verwaltungsserver')][string]$Modus,
    [ValidateRange(1, 30)][int]$Tage = 14,
    [string[]]$Worker,
    [string]$Zielordner = $PSScriptRoot,
    [switch]$Textmodus
)

Set-StrictMode -Version 1
$ErrorActionPreference = 'Stop'
$script:Version = '1.0'

# =====================================================================
# Bereinigen: Personen, SIDs, Pfade, Schlüssel
# =====================================================================

# Domänen-SIDs mit RID ab 1000 gehören zu Personen, Computern oder eigenen Gruppen.
# Sie werden durch Nummern ersetzt. Eingebaute Konten (RID unter 1000) bleiben erkennbar.
$script:Konten = @{}
function Get-KontoNummer([string]$Sid) {
    if (-not $script:Konten.ContainsKey($Sid)) { $script:Konten[$Sid] = 'Konto-' + ($script:Konten.Count + 1) }
    $script:Konten[$Sid]
}

# Diese Kontonamen nennen keine Person und kommen in Texten von Windows vor
$script:Allgemein = 'Administrator', 'Administrators', 'Admin', 'User', 'Benutzer', 'System', 'Service', 'Guest', 'Gast', 'Default', 'Public'

# Im XML dürfen Element- und Attributnamen nicht ersetzt werden, auch wenn ein Konto gleich heisst
function Get-OhneEigenenNamen([string]$Text, [switch]$InXml) {
    $n = "$env:USERNAME"
    if ($n.Length -lt 3 -or $script:Allgemein -contains $n) { return $Text }
    $n = [regex]::Escape($n)
    if ($InXml) { return $Text -replace "(?i)(?<![\w<:]|</)$n(?![\w=:])", '[Benutzer]' }
    $Text -replace "(?i)(?<!\w)$n(?!\w)", '[Benutzer]'
}

function Get-OhneKonten([string]$Text) {
    foreach ($m in [regex]::Matches($Text, 'S-1-(5-21|12-1)(-\d+)+')) {
        $sid = $m.Value
        if ($sid -match '^S-1-5-21-\d+-\d+-\d+-(\d{1,3})$') { $ersatz = 'S-1-5-21-Domaene-' + $Matches[1] }
        else { $ersatz = Get-KontoNummer $sid }
        $Text = $Text -replace ([regex]::Escape($sid) + '(?![\d-])'), $ersatz
    }
    $Text = $Text -replace '(?i)(\\Users\\)(?!Public\\|Default\\|All Users\\|[%*])[^\\/:*?"<>|;,]+', '$1[Benutzer]'
    $Text = $Text -replace '[\w.+-]+@[\w-]+(\.[\w-]+)+', '[Adresse]'
    # FSLogix Cloud Cache kann Speicherschlüssel enthalten
    $Text = $Text -replace '(?is)(connectionString\s*=).*', '$1[entfernt]'
    $Text -replace '(?i)\b(AccountKey|SharedAccessKey|SharedAccessSignature|password|pwd|sig)\s*=[^;&\s]+', '$1=[entfernt]'
}

function Get-Bereinigt([string]$Text) {
    if (-not $Text) { return $Text }
    Get-OhneEigenenNamen (Get-OhneKonten $Text)
}

function Get-Dateiname($Wert) { (Get-Bereinigt "$Wert") -replace '^.*[\\/]', '' }

# Berichte von Get-GPOReport: Kennwörter und Personen entfernen, eingebaute Gruppen behalten
function Get-GpoBereinigt([string]$Xml) {
    $Xml = $Xml -replace '(?i)\b(cpassword|userName|runAs|accountName|password)="[^"]+"', '$1="[entfernt]"'
    $Xml = $Xml -replace '(<(?:\w+:)?(?:FilterUser|Member)\b[^>]*?\bname=")[^"]*', '$1[entfernt]'
    $Xml = $Xml -replace '(<(?:\w+:)?(?:Author|UserId|RunAs)\b[^>/]*>)(?!NT AUTHORITY\\|S-1-5-\d+<)[^<]+', '$1[entfernt]'
    $Xml = Get-OhneEigenenNamen (Get-OhneKonten $Xml) -InXml
    # Name direkt nach einer ersetzten SID
    $Xml = $Xml -replace '(<(?:\w+:)?SID\b[^>]*>Konto-\d+</(?:\w+:)?SID>\s*<(?:\w+:)?Name\b[^>]*>)[^<]*', '$1[entfernt]'
    $Xml -replace '(<\?xml[^>]*encoding=")[^"]*', '$1utf-8'
}

# Wandelt einen Wert so um, dass PowerShell 5.1 ihn sauber als JSON schreibt
function Get-Einfach($Wert) {
    if ($null -eq $Wert) { return $null }
    foreach ($typ in [bool], [byte], [uint16], [int], [uint32], [long], [uint64]) { if ($Wert -is $typ) { return $Wert } }
    if ($Wert -is [datetime]) { return $Wert.ToString('yyyy-MM-ddTHH\:mm\:ss') }
    Get-Bereinigt "$Wert"
}

$script:Verwaltungsfelder = 'PSPath', 'PSParentPath', 'PSChildName', 'PSDrive', 'PSProvider', 'PSComputerName', 'PSShowComputerName'
function Get-Eigenschaften($Objekt, [string[]]$Ohne) {
    $r = [ordered]@{}
    foreach ($p in $Objekt.PSObject.Properties) {
        if ($p.Name -like 'Cim*' -or $script:Verwaltungsfelder -contains $p.Name -or $Ohne -contains $p.Name) { continue }
        $v = $p.Value
        if ($v -is [byte[]]) { $r[$p.Name] = 'Binärwert, ' + $v.Length + ' Bytes' }
        elseif ($v -is [array]) { $r[$p.Name] = @($v | ForEach-Object { Get-Einfach $_ }) }
        else { $r[$p.Name] = Get-Einfach $v }
    }
    $r
}

# =====================================================================
# Gründe: nur feste Texte, Fehlerart und Fehlercode
# =====================================================================

# Meldungen von Windows können Namen und Pfade enthalten und werden deshalb nie übernommen.
function Get-Grund($Fehler) {
    $id = "$($Fehler.FullyQualifiedErrorId)"; $art = "$($Fehler.CategoryInfo.Reason)"; $kat = "$($Fehler.CategoryInfo.Category)"
    $code = ''
    if ($id -match '(?i)HRESULT (0x[0-9a-f]{8})') { $code = $Matches[1] }
    elseif ($Fehler.Exception.HResult) { $code = '0x{0:x8}' -f $Fehler.Exception.HResult }
    if ($id -match 'ConstrainedLanguage|TypeConstrained|InConstrained|CannotDefineNewType') { return 'Durch Constrained Language Mode blockiert' }
    if ($kat -eq 'PermissionDenied' -or $art -match 'UnauthorizedAccess|SecurityException' -or $code -eq '0x80070005') { return 'Zugriff verweigert, Recht fehlt' }
    if ($code -eq '0x800106ba') { return 'Defender-Dienst läuft nicht oder ist nicht installiert' }
    if ($id -match 'Modules_ModuleNotFound') { return 'Modul fehlt' }
    if ($art -eq 'CommandNotFoundException') { return 'Befehl fehlt, Modul oder Funktion nicht installiert' }
    if ($id -match 'NoMatchingLogsFound') { return 'Protokoll nicht vorhanden' }
    if ($kat -eq 'ObjectNotFound') { return 'Nicht vorhanden' }
    'Anderer Fehler (Art ' + ($art -replace '[^A-Za-z]', '') + ', Code ' + $code + ')'
}

# =====================================================================
# Lesen: Defender, FSLogix, Versionen
# =====================================================================

# Ergebnis eines Bereichs. Fehlt etwas, wird aus «gelesen» «teilweise».
# NichtLesbar nennt Einstellungen, die nicht sichtbar waren. Sie gelten nie als «nicht gesetzt».
function New-Ergebnis($Daten, [int]$Anzahl, [string[]]$NichtLesbar, [string]$Grund) {
    $status = 'gelesen'
    if ($Grund) { $status = 'teilweise' }
    @{ Daten = $Daten; Status = $status; Grund = $Grund; NichtLesbar = @($NichtLesbar | Where-Object { $_ }); Anzahl = $Anzahl }
}
function New-NichtGelesen([string]$Grund) {
    @{ Daten = $null; Status = 'nicht gelesen'; Grund = $Grund; NichtLesbar = @(); Anzahl = 0 }
}

function Read-Defender {
    $daten = [ordered]@{}; $nicht = @(); $gruende = @(); $anzahl = 0
    foreach ($teil in 'Einstellungen', 'Zustand') {
        try {
            if ($teil -eq 'Einstellungen') { $alle = Get-Eigenschaften (Get-MpPreference) @('ComputerID') }
            else { $alle = Get-Eigenschaften (Get-MpComputerStatus) @('ComputerID') }
        }
        catch { $nicht += $teil; $gruende += Get-Grund $_; continue }
        # Defender zeigt Verborgenes als Text «N/A: …». Das ist kein Wert.
        $sichtbar = [ordered]@{}
        foreach ($name in $alle.Keys) {
            if ("$($alle[$name])" -like 'N/A:*') { $nicht += "$teil/$name" } else { $sichtbar[$name] = $alle[$name] }
        }
        $daten[$teil] = $sichtbar; $anzahl += $sichtbar.Count
    }
    if ($daten.Count -eq 0) { return New-NichtGelesen $gruende[0] }
    if ($nicht -like '*/*') { $gruende += 'Ausschlüsse fehlen: Administratorrechte nötig oder per Richtlinie verborgen' }
    New-Ergebnis $daten $anzahl $nicht ($gruende -join '. ')
}

function Read-FSLogix {
    $daten = [ordered]@{}; $nicht = @(); $anzahl = 0; $gefunden = $false
    foreach ($wurzel in 'HKLM:\SOFTWARE\FSLogix', 'HKLM:\SOFTWARE\Policies\FSLogix') {
        if (-not (Test-Path -LiteralPath $wurzel)) { continue }
        $gefunden = $true; $gesperrt = @()
        $schluessel = @(Get-Item -LiteralPath $wurzel) + @(Get-ChildItem -LiteralPath $wurzel -Recurse -ErrorAction SilentlyContinue -ErrorVariable gesperrt)
        foreach ($g in $gesperrt) { $nicht += "$($g.TargetObject)" }
        foreach ($k in $schluessel) {
            # «Sessions» enthält Angaben zu angemeldeten Benutzern
            if ($k.Name -match '\\Sessions(\\|$)') { continue }
            try {
                $werte = [ordered]@{}; $gelesen = Get-ItemProperty -LiteralPath $k.PSPath
                if ($gelesen) { $werte = Get-Eigenschaften $gelesen @() }
                $daten[(Get-Schluesselname $k.Name)] = $werte; $anzahl += $werte.Count
            }
            catch { $nicht += $k.Name }
        }
    }
    if (-not $gefunden) { return New-NichtGelesen 'FSLogix nicht installiert' }
    $nicht = @($nicht | Where-Object { $_ -notmatch '\\Sessions(\\|$)' } | ForEach-Object { Get-Schluesselname $_ })
    $grund = ''
    if ($nicht.Count) { $grund = "$($nicht.Count) Registry-Schlüssel nicht lesbar" }
    New-Ergebnis $daten $anzahl $nicht $grund
}
function Get-Schluesselname([string]$Name) { (Get-Bereinigt $Name) -replace '^(HKEY_LOCAL_MACHINE|HKLM:)', 'HKLM' }

function Read-Version {
    $nicht = @(); $gruende = @()
    try { $w = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' }
    catch { return New-NichtGelesen (Get-Grund $_) }
    $windows = [ordered]@{ ProductName = Get-Einfach $w.ProductName; DisplayVersion = Get-Einfach $w.DisplayVersion
        Build = "10.0.$($w.CurrentBuild).$($w.UBR)"; InstallationType = Get-Einfach $w.InstallationType }

    $geraet = [ordered]@{ InDomaene = $null; InEntra = $null }
    try { $geraet.InDomaene = [bool](Get-CimInstance -ClassName Win32_ComputerSystem).PartOfDomain }
    catch { $nicht += 'Geraet/InDomaene'; $gruende += 'Mitgliedschaft in der Domäne: ' + (Get-Grund $_) }
    try {
        $join = 'HKLM:\SYSTEM\CurrentControlSet\Control\CloudDomainJoin\JoinInfo'
        $geraet.InEntra = [bool]((Test-Path -LiteralPath $join) -and @(Get-ChildItem -LiteralPath $join).Count)
    }
    catch { $nicht += 'Geraet/InEntra'; $gruende += 'Mitgliedschaft in Entra ID: ' + (Get-Grund $_) }

    $office = [ordered]@{}
    $pfad = 'HKLM:\SOFTWARE\Microsoft\Office\ClickToRun\Configuration'
    if (Test-Path -LiteralPath $pfad) {
        try {
            $c = Get-ItemProperty -LiteralPath $pfad
            foreach ($n in 'VersionToReport', 'Platform', 'UpdateChannel', 'CDNBaseUrl', 'UpdatesEnabled', 'SharedComputerLicensing', 'ProductReleaseIds') { $office[$n] = Get-Einfach $c.$n }
        }
        catch { $nicht += 'Office'; $gruende += 'Office: ' + (Get-Grund $_) }
    }

    $programme = @(); $fehlt = 0
    foreach ($wurzel in 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall') {
        if (-not (Test-Path -LiteralPath $wurzel)) { continue }
        $gesperrt = @()
        foreach ($k in @(Get-ChildItem -LiteralPath $wurzel -ErrorAction SilentlyContinue -ErrorVariable gesperrt)) {
            try {
                $v = Get-ItemProperty -LiteralPath $k.PSPath
                if ($v.DisplayName) {
                    $programme += [ordered]@{ Name = Get-Einfach $v.DisplayName; Version = Get-Einfach $v.DisplayVersion
                        Hersteller = Get-Einfach $v.Publisher; Bit32 = ($wurzel -like '*WOW6432*') }
                }
            }
            catch { $fehlt++ }
        }
        $fehlt += @($gesperrt).Count
    }
    if ($fehlt) { $nicht += 'Programme'; $gruende += "$fehlt installierte Programme nicht lesbar" }
    New-Ergebnis ([ordered]@{ Windows = $windows; Geraet = $geraet; Office = $office; Programme = $programme }) $programme.Count $nicht ($gruende -join '. ')
}

# =====================================================================
# Start
# =====================================================================

function Start-Sammler {
    Write-Host "Assessment Assistent, Sammler $script:Version"
}

# Mit «.» geladen startet nichts. So laden die Tests das Skript.
if ($MyInvocation.InvocationName -ne '.') { Start-Sammler }
