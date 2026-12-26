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
# Lesen: Ereignisse
# =====================================================================

$script:LogDefender = 'Microsoft-Windows-Windows Defender/Operational'
$script:LogFSLogix = 'Microsoft-FSLogix-Apps/Operational'
$script:Protokolle = 'Application', 'System', $script:LogDefender, $script:LogFSLogix
$script:MaxProQuelle = 5000
$script:MaxWeitere = 20000

# Feste Liste. «Art» bestimmt, welche Felder übernommen werden. «Zahl» heisst: nur zählen.
$script:Ereignisliste = @(
    @{ Quelle = 'Application Error'; Protokoll = 'Application'; Ids = @(1000); Art = 'Absturz' }
    @{ Quelle = 'Windows Error Reporting'; Protokoll = 'Application'; Ids = @(1001); Art = 'Zahl' }
    @{ Quelle = '.NET Runtime'; Protokoll = 'Application'; Ids = @(1026); Art = 'DotNet' }
    @{ Quelle = 'Outlook'; Protokoll = 'Application'; Ids = @(45, 59); Art = 'Addin' }
    @{ Quelle = 'Outlook'; Protokoll = 'Application'; Ids = @(63); Art = 'Zahl'; NurFehler = $true }
    @{ Quelle = 'Microsoft Office 16'; Protokoll = 'Application'; Ids = @(63); Art = 'Zahl'; NurFehler = $true }
    @{ Quelle = 'Microsoft-Windows-User Profiles Service'; Protokoll = 'Application'; Ids = @(1511, 1530, 1542); Art = 'Zahl' }
    @{ Quelle = 'Citrix Desktop Service'; Protokoll = 'Application'; Ids = @(1001, 1002, 1017, 1022); Art = 'Zahl' }
    @{ Quelle = 'Microsoft-Windows-Kernel-Power'; Protokoll = 'System'; Ids = @(41); Art = 'Zahl' }
    @{ Quelle = 'EventLog'; Protokoll = 'System'; Ids = @(6008); Art = 'Zahl' }
    @{ Quelle = 'Microsoft-Windows-WER-SystemErrorReporting'; Protokoll = 'System'; Ids = @(1001); Art = 'Bluescreen' }
    @{ Quelle = 'Service Control Manager'; Protokoll = 'System'; Ids = @(7000, 7001, 7009, 7011, 7022, 7031, 7034); Art = 'Dienst' }
    @{ Quelle = 'Microsoft-Windows-Resource-Exhaustion-Detector'; Protokoll = 'System'; Ids = @(2004); Art = 'Zahl' }
    @{ Quelle = 'Microsoft-Windows-GroupPolicy'; Protokoll = 'System'; Ids = @(1058, 1129); Art = 'Zahl' }
    @{ Quelle = 'NETLOGON'; Protokoll = 'System'; Ids = @(5719); Art = 'Netlogon' }
    @{ Quelle = 'disk'; Protokoll = 'System'; Ids = @(153); Art = 'Zahl' }
    @{ Quelle = 'Ntfs'; Protokoll = 'System'; Ids = @(55); Art = 'Zahl' }
    @{ Quelle = 'Microsoft-Windows-Ntfs'; Protokoll = 'System'; Ids = @(55); Art = 'Zahl' }
    @{ Quelle = 'Microsoft-Windows-Windows Defender'; Protokoll = $script:LogDefender; Ids = @(1008, 1116, 1118, 1119, 2001, 2003, 3002, 5001, 5007, 5008, 5010, 5012, 5013); Art = 'Zahl' }
    @{ Quelle = 'Microsoft-FSLogix-Apps'; Protokoll = $script:LogFSLogix; Ids = @(26); Art = 'FSLogix' }
)

# Meldet den laufenden Schritt. Fenster und Textmodus setzen $script:Melder.
# Antwortet der Melder mit $true, bricht der Lauf nach diesem Schritt ab.
$script:Melder = $null; $script:Abbruch = $false
function Send-Fortschritt([string]$Text, $Ergebnis) {
    if ($script:Melder -and (& $script:Melder $script:Bereich $Text $Ergebnis) -eq $true) { $script:Abbruch = $true }
}

function Get-Stufe($Level) {
    switch ([int]$Level) { 1 { 'Kritisch' } 2 { 'Fehler' } 3 { 'Warnung' } default { 'Information' } }
}

# Ohne lesbaren ältesten Eintrag gilt ein Protokoll als nicht lesbar:
# Windows meldet fehlende Rechte teils als «keine Ereignisse».
function Get-Protokollstand([string]$Name, [hashtable]$Ziel) {
    $r = @{ Name = $Name; Lesbar = $false; Grund = ''; Aeltester = $null }
    try { $l = Get-WinEvent @Ziel -ListLog $Name }
    catch { $r.Grund = Get-Grund $_; return $r }
    if ($l.IsEnabled -eq $false) { $r.Grund = 'Protokoll ist ausgeschaltet'; return $r }
    try { $r.Aeltester = (Get-WinEvent @Ziel -LogName $Name -MaxEvents 1 -Oldest).TimeCreated; $r.Lesbar = $true }
    catch {
        if ("$($_.FullyQualifiedErrorId)" -notmatch 'NoMatchingEventsFound') { $r.Grund = Get-Grund $_ }
        elseif ($l.RecordCount -eq 0) { $r.Lesbar = $true }
        else { $r.Grund = 'Einträge nicht lesbar, vermutlich fehlt ein Recht' }
    }
    $r
}

function Get-LetzterStart([hashtable]$Ziel) {
    try {
        if ($Ziel.Count -eq 0) { return (Get-CimInstance -ClassName Win32_OperatingSystem).LastBootUpTime }
        # 6005: Der Ereignisprotokolldienst wurde gestartet, also kurz nach dem Start des Systems
        (Get-WinEvent @Ziel -LogName 'System' -FilterXPath "*[System[Provider[@Name='EventLog'] and EventID=6005]]" -MaxEvents 1).TimeCreated
    }
    catch { $null }
}

function Get-Feld($Ereignis, [int]$Nr) {
    $p = @($Ereignis.Properties)
    if ($Nr -lt $p.Count) { return $p[$Nr].Value }
    $null
}

# Liefert zu einem Ereignis eine oder mehrere Zeilen mit bereinigten Feldern. Freitext wird nie übernommen.
function Get-Zeilen($Ereignis, [string]$Art) {
    $z = @{ Programm = ''; Modul = ''; Code = ''; Textklasse = ''; Ms = 0 }
    switch ($Art) {
        'Absturz' {
            $z.Programm = Get-Dateiname (Get-Feld $Ereignis 0); $z.Modul = Get-Dateiname (Get-Feld $Ereignis 3)
            $c = Get-Feld $Ereignis 6
            if ($c -is [string]) { $c = $c -replace '^0x', '' } elseif ($null -ne $c) { $c = '{0:x8}' -f $c }
            if ($c -match '^[0-9a-fA-F]{1,8}$') { $z.Code = '0x' + $c.ToUpper().PadLeft(8, '0') }
        }
        'DotNet' {
            $t = "$(Get-Feld $Ereignis 0)"
            if ($t -match '(?im)^\s*(Application|Anwendung)\s*:\s*([^\r\n]+)') { $z.Programm = Get-Dateiname $Matches[2].Trim() }
            if ($t -match '([A-Za-z_]\w*(\.\w+)+Exception)\b') { $z.Code = $Matches[1] }
            if (-not $z.Programm) { $z.Textklasse = 'nicht erkannt' }
        }
        'Bluescreen' { if ("$(Get-Feld $Ereignis 0)" -match '^(0x[0-9a-fA-F]{8,16})') { $z.Code = $Matches[1] } }
        'Dienst' {
            $nr = 0; if ($Ereignis.Id -eq 7009 -or $Ereignis.Id -eq 7011) { $nr = 1 }
            # Dienste pro Benutzer tragen einen Sitzungsanhang
            $z.Programm = (Get-Bereinigt "$(Get-Feld $Ereignis $nr)") -replace '_[0-9a-f]{4,}$', ''
        }
        'Netlogon' {
            foreach ($p in @($Ereignis.Properties)) {
                $b = $p.Value
                if ($b -is [byte[]] -and $b.Length -ge 4) { $z.Code = '0x{0:X2}{1:X2}{2:X2}{3:X2}' -f $b[3], $b[2], $b[1], $b[0] }
            }
        }
        'FSLogix' {
            $t = (@($Ereignis.Properties) | ForEach-Object { "$($_.Value)" }) -join ' '
            $z.Textklasse = 'nicht eingeordnet'
            if ($t -match "computer's group SIDs") { $z.Textklasse = 'Gruppen-SIDs des Computers' }
            if ($t -match '0x[0-9a-fA-F]{8}\b') { $z.Code = $Matches[0] }
        }
        'Addin' {
            # Pro Add-in ein Abschnitt, der bis zum nächsten ProgID reicht
            $teile = @("$(Get-Feld $Ereignis 0)" -split '(?im)^\s*ProgID\s*:' | Select-Object -Skip 1)
            if ($teile.Count -eq 0) { $z.Textklasse = 'nicht erkannt'; return $z }
            foreach ($teil in $teile) {
                $ms = 0; if ($teil -match '(?im)^\s*(Boot Time|Time Taken)[^:\r\n]*:\s*(\d{1,9})') { $ms = [int]$Matches[2] }
                @{ Programm = (Get-Bereinigt ($teil -replace '(?s)[\r\n].*$', '').Trim()); Modul = ''; Code = ''; Textklasse = ''; Ms = $ms }
            }
            return
        }
    }
    $z
}

# Liest ein Protokoll und ruft pro Ereignis $Aktion auf. Liefert Anzahl und Grund einer Lücke.
function Read-Protokoll([hashtable]$Ziel, [string]$Protokoll, [string]$Bedingung, [int]$Tage, [int]$Max, [scriptblock]$Aktion) {
    $r = @{ Anzahl = 0; Grund = ''; Leer = $false }
    $xpath = "*[System[$Bedingung and TimeCreated[timediff(@SystemTime) <= $([long]$Tage * 86400000)]]]"
    try {
        Get-WinEvent @Ziel -LogName $Protokoll -FilterXPath $xpath -MaxEvents $Max | ForEach-Object {
            $r.Anzahl++
            # Das Fenster bleibt auch bei Tausenden Einträgen bedienbar
            if ($r.Anzahl % 200 -eq 0) { Send-Fortschritt "Zählt Einträge in «$Protokoll»" }
            & $Aktion $_
        }
        if ($r.Anzahl -ge $Max) { $r.Grund = "Abgeschnitten nach $Max Einträgen" }
    }
    catch {
        if ("$($_.FullyQualifiedErrorId)" -match 'NoMatchingEventsFound') { $r.Leer = $true } else { $r.Grund = Get-Grund $_ }
    }
    $r
}

function Read-Ereignis([int]$Tage, [string]$Computer) {
    $ziel = @{}; if ($Computer) { $ziel = @{ ComputerName = $Computer } }
    $jetzt = Get-Date; $von = $jetzt.AddDays(-1 * $Tage)
    $luecken = @(); $quellen = @(); $staende = [ordered]@{}; $gruppen = [ordered]@{}; $benutzer = @{}; $weitere = [ordered]@{}; $anzahl = 0

    foreach ($p in $script:Protokolle) {
        $s = $staende[$p] = Get-Protokollstand $p $ziel
        if ($s.Lesbar -or $s.Grund -eq 'Protokoll nicht vorhanden') { continue }
        # Antwortet ein anderes System schon beim ersten Protokoll nicht, dauert jeder weitere Versuch lange
        if ($Computer -and $staende.Count -eq 1) {
            if ($s.Grund -like 'Anderer Fehler*') { return New-NichtGelesen 'System nicht erreichbar: Name, Netz oder Firewall prüfen' }
            return New-NichtGelesen $s.Grund
        }
        $luecken += "${p}: $($s.Grund)"
    }
    if (-not @($staende.Values | Where-Object { $_.Lesbar })) { return New-NichtGelesen ($luecken -join '. ') }

    foreach ($q in $script:Ereignisliste) {
        if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
        $eintrag = [ordered]@{ Quelle = $q.Quelle; Protokoll = $q.Protokoll; Ids = $q.Ids; Gelesen = $true; Grund = '' }
        $quellen += $eintrag
        if (-not $staende[$q.Protokoll].Lesbar) { $eintrag.Gelesen = $false; $eintrag.Grund = $staende[$q.Protokoll].Grund; continue }
        Send-Fortschritt "Liest «$($q.Quelle)»"

        $bedingung = "Provider[@Name='$($q.Quelle)'] and (" + (@($q.Ids | ForEach-Object { "EventID=$_" }) -join ' or ') + ')'
        if ($q.NurFehler) { $bedingung += ' and Level=2' }
        $r = Read-Protokoll $ziel $q.Protokoll $bedingung $Tage $script:MaxProQuelle {
            param($e)
            $stufe = Get-Stufe $e.Level
            foreach ($z in @(Get-Zeilen $e $q.Art)) {
                $k = ($q.Quelle, $e.Id, $stufe, $z.Programm, $z.Modul, $z.Code, $z.Textklasse) -join '|'
                if (-not $gruppen.Contains($k)) {
                    $gruppen[$k] = [ordered]@{ Quelle = $q.Quelle; Id = [int]$e.Id; Protokoll = $q.Protokoll; Stufe = $stufe; Programm = $z.Programm; Modul = $z.Modul
                        Code = $z.Code; Textklasse = $z.Textklasse; Anzahl = 0; AnzahlBenutzer = 0; MaxMillisekunden = 0; Erste = $e.TimeCreated; Letzte = $e.TimeCreated }
                    $benutzer[$k] = @{}
                }
                $g = $gruppen[$k]; $g.Anzahl++
                if ($e.TimeCreated -lt $g.Erste) { $g.Erste = $e.TimeCreated }
                if ($e.TimeCreated -gt $g.Letzte) { $g.Letzte = $e.TimeCreated }
                if ($z.Ms -gt $g.MaxMillisekunden) { $g.MaxMillisekunden = $z.Ms }
                # Benutzer nur zählen, die SID wird nicht übernommen
                if ("$($e.UserId)" -match '^S-1-(5-21|12-1)-') { $benutzer[$k]["$($e.UserId)"] = 1; $g.AnzahlBenutzer = $benutzer[$k].Count }
            }
        }
        $anzahl += $r.Anzahl
        if ($r.Leer) {
            # Null Ereignisse zählen nur, wenn es die Quelle auf diesem System gibt
            try { $null = Get-WinEvent @ziel -ListProvider $q.Quelle }
            catch { $eintrag.Gelesen = $false; $eintrag.Grund = 'Quelle auf diesem System nicht vorhanden' }
        }
        elseif ($r.Grund) {
            $eintrag.Gelesen = $r.Grund -like 'Abgeschnitten*'; $eintrag.Grund = $r.Grund
            $luecken += "$($q.Quelle): $($r.Grund)"
        }
    }

    # Alle übrigen Warnungen und Fehler: nur Quelle, ID, Stufe und Anzahl
    $fest = @{}; foreach ($q in $script:Ereignisliste) { foreach ($id in $q.Ids) { $fest["$($q.Quelle)|$id"] = 1 } }
    foreach ($s in $staende.Values) {
        if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
        if (-not $s.Lesbar) { continue }
        Send-Fortschritt "Zählt Warnungen und Fehler in «$($s.Name)»"
        $r = Read-Protokoll $ziel $s.Name '(Level=1 or Level=2 or Level=3)' $Tage $script:MaxWeitere {
            param($e)
            if ($fest.ContainsKey("$($e.ProviderName)|$($e.Id)")) { return }
            $k = ($s.Name, $e.ProviderName, $e.Id, $e.Level) -join '|'
            if (-not $weitere.Contains($k)) { $weitere[$k] = [ordered]@{ Quelle = Get-Bereinigt "$($e.ProviderName)"; Id = [int]$e.Id; Protokoll = $s.Name; Stufe = Get-Stufe $e.Level; Anzahl = 0 } }
            $weitere[$k].Anzahl++
        }
        if ($r.Grund) { $s.Grund = "Weitere Warnungen und Fehler: $($r.Grund)"; $luecken += "$($s.Name): $($r.Grund)" }
    }
    foreach ($w in $weitere.Values) { $anzahl += $w.Anzahl }

    $protokolle = @(foreach ($s in $staende.Values) {
            $gelesen = $null
            if ($s.Aeltester) {
                $ab = $von; if ($s.Aeltester -gt $von) { $ab = $s.Aeltester }
                $gelesen = [int](($jetzt - $ab).TotalDays * 10) / 10
            }
            [ordered]@{ Name = $s.Name; Lesbar = $s.Lesbar; Grund = $s.Grund; AeltesterEintrag = Get-Einfach $s.Aeltester; TageGelesen = $gelesen }
        })
    foreach ($g in $gruppen.Values) { $g.Erste = Get-Einfach $g.Erste; $g.Letzte = Get-Einfach $g.Letzte }
    $daten = [ordered]@{ TageGewaehlt = $Tage; Von = Get-Einfach $von; Bis = Get-Einfach $jetzt; LetzterStart = Get-Einfach (Get-LetzterStart $ziel)
        Protokolle = $protokolle; Quellen = $quellen; Gruppen = @($gruppen.Values); Weitere = @($weitere.Values) }
    New-Ergebnis $daten $anzahl @() ($luecken -join '. ')
}

# =====================================================================
# Schreiben: nur in den Zielordner
# =====================================================================

function New-Arbeitsordner([string]$Pfad) { $null = New-Item -ItemType Directory -Path $Pfad }

# Schreibt eine Datei in den eigenen Arbeitsordner. $Pfad ist relativ und nutzt Schrägstriche.
function Write-Datei([string]$Pfad, $Inhalt) {
    $ziel = Join-Path $script:Arbeit $Pfad
    $ordner = Split-Path $ziel -Parent
    if (-not (Test-Path -LiteralPath $ordner)) { New-Arbeitsordner $ordner }
    Set-Content -LiteralPath $ziel -Value $Inhalt -Encoding UTF8
}
function Write-Json([string]$Pfad, $Daten) { Write-Datei $Pfad (ConvertTo-Json -InputObject $Daten -Depth 8) }

# Entfernt nur den Ordner, den dieser Lauf selbst angelegt hat
function Remove-Arbeitsordner {
    if ($script:Arbeit -and (Test-Path -LiteralPath $script:Arbeit)) { Remove-Item -LiteralPath $script:Arbeit -Recurse }
    $script:Arbeit = $null
}

# Freier Name im Zielordner: zuerst mit Datum, dann mit Uhrzeit, dann mit Nummer
function Get-FreierName([string]$Zielordner, [string]$Name, [datetime]$Zeit, [string]$Endung) {
    $tag = $Zeit.ToString('yyyy-MM-dd'); $namen = @("${Name}_$tag", "${Name}_${tag}_$($Zeit.ToString('HHmmss'))")
    $namen += 2..99 | ForEach-Object { "$($namen[1])_$_" }
    foreach ($n in $namen) { $pfad = Join-Path $Zielordner "$n.$Endung"; if (-not (Test-Path -LiteralPath $pfad)) { return $pfad } }
    throw 'Kein freier Dateiname im Zielordner'
}

# Prüfsummen, ZIP und Testbericht. Vorhandene Dateien werden nie überschrieben.
function Write-Paket([string]$Zielordner, [string]$System, [datetime]$Zeit, [string]$Bericht) {
    $wurzel = (Get-Item -LiteralPath $script:Arbeit).FullName
    $summen = foreach ($d in @(Get-ChildItem -LiteralPath $wurzel -Recurse -File)) {
        (Get-FileHash -LiteralPath $d.FullName -Algorithm SHA256).Hash + '  ' + ($d.FullName.Substring($wurzel.Length + 1) -replace '\\', '/')
    }
    Write-Datei 'pruefsummen.txt' $summen
    $zip = Get-FreierName $Zielordner $System $Zeit 'zip'
    Compress-Archive -Path (Join-Path $wurzel '*') -DestinationPath $zip
    $text = Get-FreierName $Zielordner 'Testbericht' $Zeit 'txt'
    Set-Content -LiteralPath $text -Value $Bericht -Encoding UTF8
    @{ Zip = $zip; Sha256 = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash; Testbericht = $text }
}

# =====================================================================
# Lesen: Gruppenrichtlinien
# =====================================================================

function Read-Gpo([string]$System) {
    try { Import-Module -Name GroupPolicy; $alle = @(Get-GPO -All) }
    catch { return New-NichtGelesen (Get-Grund $_) }
    $ok = 0; $gruende = @{}; $luecken = @()
    foreach ($g in $alle) {
        if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
        Send-Fortschritt "Liest Richtlinie $($ok + 1) von $($alle.Count)"
        try {
            $xml = Get-GpoBereinigt (Get-GPOReport -Guid $g.Id -ReportType Xml)
            $null = [xml]$xml   # nur gültiges XML ablegen
            Write-Datei "systeme/$System/gpo/$($g.Id).xml" $xml
            $ok++
        }
        catch { $gruende[(Get-Grund $_)] = 1 }
    }
    if ($ok -lt $alle.Count) { $luecken += "$($alle.Count - $ok) von $($alle.Count) nicht lesbar: " + (@($gruende.Keys | Sort-Object) -join ', ') }
    # Richtlinien ohne Leserecht fehlen in Get-GPO teils ohne Meldung. Die Ordner in SYSVOL zeigen die Lücke.
    try {
        $ordner = @(Get-ChildItem -Path "\\$env:USERDNSDOMAIN\SYSVOL\$env:USERDNSDOMAIN\Policies" -Directory | Where-Object { $_.Name -like '{*}' }).Count
        if ($ordner -gt $alle.Count) { $luecken += "SYSVOL enthält $($ordner - $alle.Count) Ordner mehr als gelistete Richtlinien: Leserecht fehlt oder Ordner verwaist" }
    }
    catch { $luecken += 'Abgleich mit SYSVOL nicht möglich: ' + (Get-Grund $_) }
    New-Ergebnis $null $ok @() ($luecken -join '. ')
}

# =====================================================================
# Ablauf: ein Lauf vom Lesen bis zum ZIP
# =====================================================================

function Test-Administrator {
    # Integritätsstufe «High» oder «System». Geht auch bei Constrained Language Mode.
    try { [bool]("$(whoami /groups)" -match 'S-1-16-(12288|16384)\b') } catch { $false }
}

# Gleicher Name wie auf dem System selbst: ohne Domäne, gross. IP-Adressen bleiben.
function Get-Systemname([string]$Name) {
    if ($Name -match '^[\d.]+$') { return $Name }
    ($Name -split '\.')[0].ToUpper()
}

function Get-Auftragsfehler([hashtable]$Auftrag) {
    if (-not $Auftrag.Zielordner -or -not (Test-Path -LiteralPath $Auftrag.Zielordner)) { return 'Der Zielordner existiert nicht.' }
    foreach ($w in $Auftrag.Worker) { if ($w -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,253}$') { return "«$w» ist kein gültiger Name eines Workers." } }
    ''
}

function Get-Schritte([hashtable]$Auftrag) {
    $eigenes = Get-Systemname $env:COMPUTERNAME
    if ($Auftrag.Modus -eq 'Verwaltungsserver') {
        return @{ System = $eigenes; Bereich = 'gpo'; Recht = 'Leserecht auf alle Gruppenrichtlinien, Funktion «Gruppenrichtlinienverwaltung»'; Lesen = { Read-Gpo $s.System } }
    }
    $log = 'Gruppe «Ereignisprotokollleser» oder Administrator'
    @{ System = $eigenes; Bereich = 'defender'; Recht = 'Lokaler Administrator'; Lesen = { Read-Defender } }
    @{ System = $eigenes; Bereich = 'fslogix'; Recht = 'Leserecht auf die Registry'; Lesen = { Read-FSLogix } }
    @{ System = $eigenes; Bereich = 'version'; Recht = 'Leserecht auf die Registry'; Lesen = { Read-Version } }
    @{ System = $eigenes; Bereich = 'ereignis'; Recht = $log; Lesen = { Read-Ereignis $Auftrag.Tage '' } }
    $schon = @($eigenes)
    foreach ($w in $Auftrag.Worker) {
        $name = Get-Systemname $w
        if ($schon -contains $name) { continue }
        $schon += $name
        @{ System = $name; Bereich = 'ereignis'; Computer = $w; Recht = "$log auf diesem Worker, Firewallregel «Remote-Ereignisprotokollverwaltung»"; Lesen = { Read-Ereignis $Auftrag.Tage $s.Computer } }
    }
}

# Führt einen Schritt aus. Ein Fehler wird zum Grund und beendet den Lauf nicht.
function Invoke-Bereich([hashtable]$Schritt, [scriptblock]$Aktion) {
    $start = Get-Date
    try { $e = & $Aktion } catch { $e = New-NichtGelesen (Get-Grund $_) }
    foreach ($k in 'System', 'Bereich', 'Recht') { $e[$k] = $Schritt[$k] }
    $e.Millisekunden = [int]((Get-Date) - $start).TotalMilliseconds
    $e
}

function Get-Testbericht([hashtable]$Auftrag, $Bereiche, [bool]$Admin, [int]$Sekunden) {
    $b = @("Assessment Assistent, Sammler $script:Version, Testbericht ohne Namen und Werte", '')
    $b += "Modus: $($Auftrag.Modus)"
    $b += 'Als Administrator gestartet: ' + $(if ($Admin) { 'ja' } else { 'nein' })
    $b += "PowerShell: $($PSVersionTable.PSVersion.Major).$($PSVersionTable.PSVersion.Minor)" + $(if ($env:PROCESSOR_ARCHITEW6432) { ', 32 Bit auf 64-Bit-Windows (bitte 64 Bit verwenden)' })
    $b += "Sprachmodus: $($ExecutionContext.SessionState.LanguageMode)"
    try { $b += 'Execution Policy: ' + ((Get-ExecutionPolicy -List | ForEach-Object { "$($_.Scope)=$($_.ExecutionPolicy)" }) -join ', ') } catch { $b += 'Execution Policy: ' + (Get-Grund $_) }
    $b += "Laufzeit: $Sekunden s"
    $b += @('', 'Bereiche:'); $systeme = @()
    foreach ($e in $Bereiche) {
        if ($systeme -notcontains $e.System) { $systeme += $e.System }
        $name = $e.Bereich; if ($systeme.Count -gt 1) { $name += ", Worker $($systeme.Count)" }
        $b += "[$($e.Status)] ${name}: $($e.Anzahl) Einträge, $($e.Millisekunden) ms"
        if ($e.Grund) { $b += "    Grund: $($e.Grund)" }
        if ($e.Status -ne 'gelesen' -and $e.Grund -match 'recht|lesbar|Modul|Zugriff|erreichbar') { $b += "    Vermutlich nötig: $($e.Recht)" }
        if ($e.Bereich -ne 'ereignis' -or -not $e.Daten) { continue }
        $b += "    Gewählt: $($e.Daten.TageGewaehlt) Tage. Tatsächlich lesbar:"
        foreach ($p in $e.Daten.Protokolle) {
            $t = 'leer'; if (-not $p.Lesbar) { $t = "nicht lesbar, $($p.Grund)" } elseif ($null -ne $p.TageGelesen) { $t = "$($p.TageGelesen) Tage" }
            $b += "      $($p.Name): $t"
        }
        foreach ($q in $e.Daten.Quellen) { if ($q.Grund -and $q.Grund -ne 'Protokoll nicht vorhanden') { $b += "      $($q.Quelle): $($q.Grund)" } }
    }
    $text = $b -join "`r`n"
    # Letzte Sicherung: eigene Namen dürfen nie im Bericht stehen
    foreach ($n in @($env:COMPUTERNAME, $env:USERNAME, $env:USERDNSDOMAIN, $env:USERDOMAIN) + $systeme + @($Auftrag.Worker)) {
        if ("$n".Length -ge 3) { $text = $text -replace ('(?i)(?<!\w)' + [regex]::Escape($n) + '(?!\w)'), '[entfernt]' }
    }
    $text
}

# Der gemeinsame Ablauf für Fenster und Textmodus.
# $Fortschritt erhält Bereich, Text und am Ende eines Schritts das Ergebnis. Antwortet er mit $true, wird abgebrochen.
function Start-Lesen([hashtable]$Auftrag, [scriptblock]$Fortschritt) {
    $script:Melder = $Fortschritt; $script:Abbruch = $false; $script:Konten = @{}
    $beginn = Get-Date; $admin = Test-Administrator; $bereiche = @()
    $script:Arbeit = Join-Path $Auftrag.Zielordner "Sammler-Arbeit_$($beginn.ToString('yyyyMMdd-HHmmss'))"
    New-Arbeitsordner $script:Arbeit
    try {
        foreach ($s in @(Get-Schritte $Auftrag)) {
            $script:Bereich = $s.Bereich
            Send-Fortschritt 'Liest'
            if (-not $script:Abbruch) {
                $e = Invoke-Bereich $s $s.Lesen
                if ($e.Daten) { Write-Json "systeme/$($e.System)/$($e.Bereich).json" $e.Daten }
                $bereiche += $e
                Send-Fortschritt '' $e
            }
            if ($script:Abbruch) { return @{ Abgebrochen = $true; Zip = ''; Sha256 = ''; Testbericht = ''; Bereiche = $bereiche } }
        }
        $ende = Get-Date
        Write-Json 'sammler.json' ([ordered]@{ Format = 1; Version = $script:Version; Modus = $Auftrag.Modus; Beginn = Get-Einfach $beginn; Ende = Get-Einfach $ende; Administrator = $admin; Tage = $Auftrag.Tage })
        Write-Json 'bereiche.json' @(foreach ($e in $bereiche) { [ordered]@{ System = $e.System; Bereich = $e.Bereich; Status = $e.Status; Grund = $e.Grund; NichtLesbar = $e.NichtLesbar } })
        $bericht = Get-Testbericht $Auftrag $bereiche $admin ([int]($ende - $beginn).TotalSeconds)
        Write-Datei 'protokoll.txt' $bericht
        $paket = Write-Paket $Auftrag.Zielordner (Get-Systemname $env:COMPUTERNAME) $beginn $bericht
        $paket.Abgebrochen = $false; $paket.Bereiche = $bereiche
        $paket
    }
    finally { Remove-Arbeitsordner; $script:Melder = $null }
}

# =====================================================================
# Start
# =====================================================================

function Start-Sammler {
    Write-Host "Assessment Assistent, Sammler $script:Version"
}

# Mit «.» geladen startet nichts. So laden die Tests das Skript.
if ($MyInvocation.InvocationName -ne '.') { Start-Sammler }
