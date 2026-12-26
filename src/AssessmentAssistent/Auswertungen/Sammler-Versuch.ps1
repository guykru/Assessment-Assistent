<#
.SYNOPSIS
    Assessment Assistent, Wegwerf-Versuch des Sammlers (nicht für den produktiven Einsatz).
.DESCRIPTION
    Liest nur. Ändert und installiert nichts, überträgt keine gesammelten Daten und
    baut keine Verbindung ins Internet auf. Im Modus «Verwaltungsserver» fragt er
    Domänencontroller im eigenen Netz ab.

    Schreibt zwei Dateien in den Zielordner:
      1. ein ZIP mit den gelesenen Daten. Es bleibt beim Kunden bzw. bei Guy.
      2. einen Testbericht ohne Inhalte. Nur dieser darf in die Entwicklung zurück.
.PARAMETER Modus
    Worker oder Verwaltungsserver.
.PARAMETER Tage
    Zeitraum der Ereignisse, 1 bis 30 Tage. Standard 14.
.PARAMETER Zielordner
    Bestehender Ordner für die Ausgabe. Standard: Ordner des Skripts.
.EXAMPLE
    .\Sammler-Versuch.ps1 -Modus Worker
#>
param(
    [ValidateSet('Worker', 'Verwaltungsserver')][string]$Modus,
    [ValidateRange(1, 30)][int]$Tage = 14,
    [string]$Zielordner = $PSScriptRoot
)

Set-StrictMode -Version 1
$ErrorActionPreference = 'Stop'
$script:Version = 'Versuch 1'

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

function Get-Bereinigt([string]$Text) {
    if (-not $Text) { return $Text }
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
    $Text = $Text -replace '(?i)\b(AccountKey|SharedAccessKey|SharedAccessSignature|password|pwd|sig)\s*=[^;&\s]+', '$1=[entfernt]'
    $Text
}

# Berichte von Get-GPOReport: Kennwörter und Personen entfernen, eingebaute Gruppen behalten
function Get-GpoBereinigt([string]$Xml) {
    $Xml = $Xml -replace '(?i)\b(cpassword|userName|runAs|accountName|password)="[^"]+"', '$1="[entfernt]"'
    $Xml = $Xml -replace '(<(?:\w+:)?(?:FilterUser|Member)\b[^>]*?\bname=")[^"]*', '$1[entfernt]'
    $Xml = Get-Bereinigt $Xml
    # Name direkt nach einer ersetzten SID
    $Xml = $Xml -replace '(<(?:\w+:)?SID\b[^>]*>Konto-\d+</(?:\w+:)?SID>\s*<(?:\w+:)?Name\b[^>]*>)[^<]*', '$1[entfernt]'
    $Xml -replace '(<\?xml[^>]*encoding=")[^"]*', '$1utf-8'
}

# Wandelt einen Wert so um, dass PowerShell 5.1 ihn sauber als JSON schreibt
function Get-Einfach($Wert) {
    if ($null -eq $Wert) { return $null }
    if ($Wert -is [bool] -or $Wert -is [int] -or $Wert -is [long] -or $Wert -is [byte] -or $Wert -is [uint32]) { return $Wert }
    if ($Wert -is [datetime]) { return $Wert.ToString('yyyy-MM-ddTHH:mm:ss') }
    Get-Bereinigt "$Wert"
}

function Get-Eigenschaften($Objekt, [string[]]$Ohne) {
    $r = [ordered]@{}
    foreach ($p in $Objekt.PSObject.Properties) {
        if ($p.Name -like 'PS*' -or $p.Name -like 'Cim*' -or $Ohne -contains $p.Name) { continue }
        $v = $p.Value
        if ($v -is [byte[]]) { $r[$p.Name] = 'Binaerwert, ' + $v.Length + ' Bytes' }
        elseif ($v -is [array]) { $r[$p.Name] = @($v | ForEach-Object { Get-Einfach $_ }) }
        else { $r[$p.Name] = Get-Einfach $v }
    }
    $r
}

# =====================================================================
# Ablauf, Fehlergründe, Dateien
# =====================================================================

# Gibt nur feste Texte, Fehlerart und Fehlercode zurück, nie die Meldung selbst:
# Meldungen können Namen und Pfade enthalten.
function Get-Grund($Fehler) {
    $id = "$($Fehler.FullyQualifiedErrorId)"; $art = "$($Fehler.CategoryInfo.Reason)"; $kat = "$($Fehler.CategoryInfo.Category)"
    $hr = ''
    if ($id -match '(?i)HRESULT (0x[0-9a-f]{8})') { $hr = $Matches[1] }
    elseif ($Fehler.Exception.HResult) { $hr = '0x{0:x8}' -f $Fehler.Exception.HResult }
    if ($id -match 'ConstrainedLanguage|TypeConstrained|InConstrained|CannotDefineNewType') { return 'Durch Constrained Language Mode blockiert' }
    if ($kat -eq 'PermissionDenied' -or $art -match 'UnauthorizedAccess|SecurityException' -or $hr -eq '0x80070005') { return 'Zugriff verweigert, Recht fehlt' }
    if ($hr -eq '0x800106ba') { return 'Defender-Dienst läuft nicht oder ist nicht installiert (0x800106ba)' }
    if ($id -match 'Modules_ModuleNotFound') { return 'Modul fehlt' }
    if ($art -eq 'CommandNotFoundException') { return 'Befehl fehlt (Modul oder Funktion nicht installiert)' }
    if ($id -match 'NoMatchingLogsFound') { return 'Protokoll nicht vorhanden' }
    if ($art -eq 'ADServerDownException') { return 'Domänencontroller oder AD-Webdienste nicht erreichbar' }
    if ($kat -eq 'ObjectNotFound') { return 'Nicht vorhanden' }
    'Anderer Fehler (Art ' + ($art -replace '[^A-Za-z]', '') + ', Code ' + $hr + ')'
}

$script:Status = @()
function Add-Status([string]$Bereich, [string]$Status, [string]$Grund, [string]$Recht, [int]$Anzahl, [int]$Millisekunden) {
    $script:Status += @{ Bereich = $Bereich; Status = $Status; Grund = $Grund; Recht = $Recht; Anzahl = $Anzahl; Millisekunden = $Millisekunden }
    Write-Host ('  [{0}] {1}' -f $Status, $Bereich)
}

# Führt einen Bereich aus. Die Aktion liefert @{ Daten; Anzahl; Hinweis }.
# Ein Hinweis macht aus «gelesen» «teilweise».
function Invoke-Bereich([string]$Bereich, [string]$Datei, [string]$Recht, [scriptblock]$Aktion) {
    $start = Get-Date
    try {
        $e = & $Aktion
        if ($e.Daten) { Write-Json $Datei $e.Daten }
        $status = 'gelesen'
        if ($e.Hinweis) { $status = 'teilweise' }
        if ($e.NichtGelesen) { $status = 'nicht gelesen' }
        Add-Status $Bereich $status $e.Hinweis $Recht $e.Anzahl ((Get-Date) - $start).TotalMilliseconds
    }
    catch { Add-Status $Bereich 'nicht gelesen' (Get-Grund $_) $Recht 0 ((Get-Date) - $start).TotalMilliseconds }
}

function Write-Json([string]$Datei, $Daten) {
    $Daten | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $script:Arbeit $Datei) -Encoding UTF8
}

function Test-Administrator {
    # Integritätsstufe «High» oder «System». Geht auch bei Constrained Language Mode.
    try { [bool]((whoami /groups | Out-String) -match 'S-1-16-(12288|16384)\b') } catch { $false }
}

# =====================================================================
# Worker: Fenster, Defender, FSLogix, Versionen
# =====================================================================

# Nur ein Test für die spätere Bedienoberfläche. Es wird kein Fenster angezeigt.
function Read-Fenster {
    Add-Type -AssemblyName PresentationFramework
    $null = New-Object -TypeName System.Windows.Window
    @{ Anzahl = 1 }
}

function Read-Defender {
    $p = Get-Eigenschaften (Get-MpPreference) @('ComputerID')
    $s = Get-Eigenschaften (Get-MpComputerStatus) @('ComputerID')
    $hinweis = ''
    foreach ($k in $p.Keys) {
        if ($k -like '*Exclusion*' -and "$($p[$k])" -like 'N/A*') { $hinweis = 'Ausschlüsse nicht sichtbar: Administratorrechte fehlen oder per Richtlinie ausgeblendet' }
    }
    @{ Daten = [ordered]@{ Einstellungen = $p; Zustand = $s }; Anzahl = $p.Count + $s.Count; Hinweis = $hinweis }
}

function Read-FSLogix {
    $schluessel = @(); $fehlt = 0; $gefunden = $false
    foreach ($wurzel in 'HKLM:\SOFTWARE\FSLogix', 'HKLM:\SOFTWARE\Policies\FSLogix') {
        if (-not (Test-Path -LiteralPath $wurzel)) { continue }
        $gefunden = $true
        $gesperrt = @()
        $alle = @(Get-Item -LiteralPath $wurzel -ErrorAction SilentlyContinue) + @(Get-ChildItem -LiteralPath $wurzel -Recurse -ErrorAction SilentlyContinue -ErrorVariable gesperrt)
        $fehlt += @($gesperrt).Count
        foreach ($k in $alle) {
            # «Sessions» enthält Angaben zu angemeldeten Benutzern
            if (-not $k -or $k.Name -match '\\Sessions(\\|$)') { continue }
            try {
                $werte = Get-ItemProperty -LiteralPath $k.PSPath
                if ($werte) { $schluessel += [ordered]@{ Schluessel = (Get-Bereinigt $k.Name); Werte = (Get-Eigenschaften $werte @()) } }
            }
            catch { $fehlt++ }
        }
    }
    if (-not $gefunden) { return @{ Anzahl = 0; NichtGelesen = $true; Hinweis = 'FSLogix nicht installiert' } }
    $hinweis = ''
    if ($fehlt) { $hinweis = "$fehlt Registry-Schlüssel nicht lesbar" }
    @{ Daten = [ordered]@{ Schluessel = $schluessel }; Anzahl = $schluessel.Count; Hinweis = $hinweis }
}

function Read-Versionen {
    $w = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    $windows = [ordered]@{}
    foreach ($n in 'ProductName', 'EditionID', 'DisplayVersion', 'ReleaseId', 'CurrentBuild', 'UBR', 'InstallationType') { $windows[$n] = Get-Einfach $w.$n }
    $office = [ordered]@{}
    $pfad = 'HKLM:\SOFTWARE\Microsoft\Office\ClickToRun\Configuration'
    if (Test-Path -LiteralPath $pfad) {
        $c = Get-ItemProperty -LiteralPath $pfad
        foreach ($n in 'VersionToReport', 'Platform', 'UpdateChannel', 'CDNBaseUrl', 'UpdatesEnabled', 'SharedComputerLicensing', 'ProductReleaseIds') { $office[$n] = Get-Einfach $c.$n }
    }
    $programme = @(); $fehlt = 0
    foreach ($wurzel in 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall') {
        if (-not (Test-Path -LiteralPath $wurzel)) { continue }
        foreach ($k in @(Get-ChildItem -LiteralPath $wurzel -ErrorAction SilentlyContinue)) {
            try {
                $v = Get-ItemProperty -LiteralPath $k.PSPath
                if ($v.DisplayName) { $programme += [ordered]@{ Name = (Get-Einfach $v.DisplayName); Version = (Get-Einfach $v.DisplayVersion); Hersteller = (Get-Einfach $v.Publisher); Bit32 = ($wurzel -like '*WOW6432*') } }
            }
            catch { $fehlt++ }
        }
    }
    $hinweis = ''
    if ($fehlt) { $hinweis = "$fehlt Einträge nicht lesbar" }
    @{ Daten = [ordered]@{ Windows = $windows; Office = $office; Programme = $programme }; Anzahl = $programme.Count; Hinweis = $hinweis }
}

# =====================================================================
# Worker: Ereignisse nach Startanleitung, Teil E
# =====================================================================

$script:LogDefender = 'Microsoft-Windows-Windows Defender/Operational'
$script:LogFSLogix = 'Microsoft-FSLogix-Apps/Operational'
$script:MaxProQuelle = 5000

# Art bestimmt, welche Felder übernommen werden. «Zahl» heisst: nur zählen.
$script:Quellen = @(
    @{ Name = 'Application Error'; Log = 'Application'; Anbieter = @('Application Error'); Ids = @(1000); Art = 'Absturz' }
    @{ Name = 'Windows Error Reporting'; Log = 'Application'; Anbieter = @('Windows Error Reporting'); Ids = @(1001); Art = 'Zahl' }
    @{ Name = 'Application Hang'; Log = 'Application'; Anbieter = @('Application Hang'); Ids = @(1002); Art = 'Haenger' }
    @{ Name = '.NET Runtime'; Log = 'Application'; Anbieter = @('.NET Runtime'); Ids = @(1026); Art = 'DotNet' }
    @{ Name = 'Outlook-Add-ins'; Log = 'Application'; Anbieter = @('Outlook'); Ids = @(45, 59); Art = 'Addin' }
    @{ Name = 'Outlook-Web-Add-ins'; Log = 'Application'; Anbieter = @('Outlook', 'Microsoft Office 16'); Ids = @(63); Art = 'Zahl'; NurFehler = $true }
    @{ Name = 'User Profiles Service'; Log = 'Application'; Anbieter = @('Microsoft-Windows-User Profiles Service'); Ids = @(1511, 1530, 1542); Art = 'Zahl' }
    @{ Name = 'Citrix Desktop Service'; Log = 'Application'; Anbieter = @('Citrix Desktop Service'); Ids = @(1001, 1002, 1017, 1022); Art = 'Zahl' }
    @{ Name = 'FSLogix'; Log = $script:LogFSLogix; Anbieter = @('Microsoft-FSLogix-Apps'); Ids = @(26); Art = 'FSLogix' }
    @{ Name = 'Kernel-Power'; Log = 'System'; Anbieter = @('Microsoft-Windows-Kernel-Power'); Ids = @(41); Art = 'Zahl' }
    @{ Name = 'EventLog'; Log = 'System'; Anbieter = @('EventLog'); Ids = @(6008); Art = 'Zahl' }
    @{ Name = 'WER-SystemErrorReporting'; Log = 'System'; Anbieter = @('Microsoft-Windows-WER-SystemErrorReporting'); Ids = @(1001); Art = 'Bluescreen' }
    @{ Name = 'Service Control Manager'; Log = 'System'; Anbieter = @('Service Control Manager'); Ids = @(7000, 7001, 7009, 7011, 7022, 7031, 7034); Art = 'Dienst' }
    @{ Name = 'Resource-Exhaustion-Detector'; Log = 'System'; Anbieter = @('Microsoft-Windows-Resource-Exhaustion-Detector'); Ids = @(2004); Art = 'Zahl' }
    @{ Name = 'GroupPolicy'; Log = 'System'; Anbieter = @('Microsoft-Windows-GroupPolicy'); Ids = @(1058, 1129); Art = 'Zahl' }
    @{ Name = 'NETLOGON'; Log = 'System'; Anbieter = @('NETLOGON'); Ids = @(5719); Art = 'Netlogon' }
    @{ Name = 'disk und Ntfs'; Log = 'System'; Anbieter = @('disk', 'Ntfs', 'Microsoft-Windows-Ntfs'); Ids = @(153, 55); Art = 'Zahl' }
    @{ Name = 'Defender'; Log = $script:LogDefender; Anbieter = @('Microsoft-Windows-Windows Defender'); Ids = @(1008, 1116, 1118, 1119, 2001, 2003, 3002, 5001, 5007, 5008, 5010, 5012, 5013); Art = 'Zahl' }
)

# Zustand eines Protokolls. Ohne lesbaren ältesten Eintrag gilt es als nicht lesbar:
# Windows meldet fehlende Rechte teils als «keine Ereignisse».
function Get-Protokollstand([string]$Log) {
    $r = @{ Name = $Log; Lesbar = $false; Grund = ''; Aktiv = $null; Eintraege = $null; GroesseMaxMB = $null; Aeltester = $null; Leer = $false }
    try {
        $l = Get-WinEvent -ListLog $Log
        $r.Aktiv = $l.IsEnabled; $r.Eintraege = $l.RecordCount
        if ($l.MaximumSizeInBytes) { $r.GroesseMaxMB = [int]($l.MaximumSizeInBytes / 1MB) }
    }
    catch { $r.Grund = Get-Grund $_; return $r }
    try {
        $alt = Get-WinEvent -LogName $Log -MaxEvents 1 -Oldest
        $r.Aeltester = $alt.TimeCreated; $r.Lesbar = $true
    }
    catch {
        if ("$($_.FullyQualifiedErrorId)" -match 'NoMatchingEventsFound') {
            if ($r.Eintraege -eq 0) { $r.Lesbar = $true; $r.Leer = $true } else { $r.Grund = 'Einträge nicht lesbar, vermutlich fehlt ein Recht' }
        }
        else { $r.Grund = Get-Grund $_ }
    }
    if ($r.Aktiv -eq $false) { $r.Grund = 'Protokoll ist ausgeschaltet'; $r.Lesbar = $false }
    $r
}

function Get-Feld($Ereignis, [int]$Nr) {
    $p = @($Ereignis.Properties)
    if ($Nr -lt $p.Count) { return $p[$Nr].Value }
    $null
}
function Get-Dateiname($Wert) { (Get-Bereinigt "$Wert") -replace '^.*[\\/]', '' }

# Liefert zu einem Ereignis eine oder mehrere Zeilen mit bereinigten Feldern. Freitext wird nie übernommen.
function Get-Zeilen($E, [string]$Art) {
    $z = @{ Programm = ''; Modul = ''; Code = ''; Textklasse = ''; Ms = 0 }
    switch ($Art) {
        'Absturz' {
            $z.Programm = Get-Dateiname (Get-Feld $E 0); $z.Modul = Get-Dateiname (Get-Feld $E 3)
            $c = "$(Get-Feld $E 6)" -replace '^0x', ''
            if ($c -match '^[0-9a-fA-F]{1,8}$') { $z.Code = '0x' + $c.ToUpper().PadLeft(8, '0') }
        }
        'Haenger' { $z.Programm = Get-Dateiname (Get-Feld $E 0) }
        'DotNet' {
            $t = "$(Get-Feld $E 0)"
            if ($t -match '(?im)^\s*(Application|Anwendung)\s*:\s*([^\r\n]+)') { $z.Programm = Get-Dateiname $Matches[2].Trim() }
            if ($t -match '([A-Za-z_]\w*(\.\w+)+Exception)\b') { $z.Code = $Matches[1] }
            if (-not $z.Programm) { $z.Textklasse = 'Text nicht erkannt' }
        }
        'Bluescreen' { if ("$(Get-Feld $E 0)" -match '^(0x[0-9a-fA-F]{8,16})') { $z.Code = $Matches[1] } }
        'Dienst' {
            $nr = 0; if ($E.Id -eq 7009 -or $E.Id -eq 7011) { $nr = 1 }
            # Dienste pro Benutzer tragen einen Sitzungsanhang
            $z.Programm = (Get-Bereinigt "$(Get-Feld $E $nr)") -replace '_[0-9a-f]{4,}$', ''
        }
        'Netlogon' {
            foreach ($p in @($E.Properties)) {
                $b = $p.Value
                if ($b -is [byte[]] -and $b.Length -ge 4) { $z.Code = '0x{0:X2}{1:X2}{2:X2}{3:X2}' -f $b[3], $b[2], $b[1], $b[0] }
            }
        }
        'FSLogix' {
            $t = (@($E.Properties) | ForEach-Object { "$($_.Value)" }) -join ' '
            $z.Textklasse = 'nicht eingeordnet'
            if ($t -match "computer's group SIDs") { $z.Textklasse = 'Gruppen-SIDs des Computers' }
            elseif ($t -match "computer's fully qualified distinguished name") { $z.Textklasse = 'Distinguished Name des Computers' }
            if ($t -match '0x[0-9a-fA-F]{8}\b') { $z.Code = $Matches[0] }
        }
        'Addin' {
            $t = "$(Get-Feld $E 0)"
            $ids = [regex]::Matches($t, '(?im)^\s*ProgID\s*:\s*([^\r\n]+)')
            if ($ids.Count -eq 0) { $z.Textklasse = 'Text nicht erkannt'; return $z }
            # Pro Add-in ein Abschnitt, der bis zum nächsten ProgID reicht
            for ($i = 0; $i -lt $ids.Count; $i++) {
                $ende = $t.Length; if ($i + 1 -lt $ids.Count) { $ende = $ids[$i + 1].Index }
                $teil = $t.Substring($ids[$i].Index, $ende - $ids[$i].Index)
                $ms = 0; if ($teil -match '(?im)^\s*(Boot Time|Time Taken)[^:\r\n]*:\s*(\d{1,9})') { $ms = [int]$Matches[2] }
                @{ Programm = (Get-Bereinigt $ids[$i].Groups[1].Value.Trim()); Modul = ''; Code = ''; Textklasse = ''; Ms = $ms }
            }
            return
        }
    }
    $z
}

function Read-Ereignisse([int]$Tage) {
    $jetzt = Get-Date; $von = $jetzt.AddDays(-1 * $Tage)
    $start = $null
    try { $start = (Get-CimInstance -ClassName Win32_OperatingSystem).LastBootUpTime } catch { $start = $null }

    $staende = [ordered]@{}
    foreach ($log in 'Application', 'System', $script:LogDefender, $script:LogFSLogix) { $staende[$log] = Get-Protokollstand $log }

    $gruppen = [ordered]@{}; $benutzer = @{}; $quellen = @()
    foreach ($q in $script:Quellen) {
        $t0 = Get-Date; $stand = $staende[$q.Log]; $bereich = 'Ereignisse: ' + $q.Name; $recht = 'Leserecht auf das Protokoll (Gruppe «Ereignisprotokollleser» oder Administrator)'
        if (-not $stand.Lesbar) { Add-Status $bereich 'nicht gelesen' $stand.Grund $recht 0 0; $quellen += [ordered]@{ Quelle = $q.Name; Gelesen = $false; Grund = $stand.Grund }; continue }

        $xAnbieter = (@($q.Anbieter) | ForEach-Object { "@Name='$_'" }) -join ' or '
        $xIds = (@($q.Ids) | ForEach-Object { "EventID=$_" }) -join ' or '
        $stufe = ''; if ($q.NurFehler) { $stufe = ' and Level=2' }
        $xpath = "*[System[Provider[$xAnbieter] and ($xIds)$stufe and TimeCreated[timediff(@SystemTime) <= $([long]$Tage * 86400000)]]]"
        $ereignisse = @(); $grund = ''; $status = 'gelesen'
        try { $ereignisse = @(Get-WinEvent -LogName $q.Log -FilterXPath $xpath -MaxEvents $script:MaxProQuelle) }
        catch {
            if ("$($_.FullyQualifiedErrorId)" -match 'NoMatchingEventsFound') {
                # Null Ereignisse zählen nur, wenn es die Quelle auf diesem System gibt
                $da = $false
                foreach ($a in $q.Anbieter) { try { if (Get-WinEvent -ListProvider $a) { $da = $true } } catch { $null = $_ } }
                if (-not $da) { $status = 'nicht gelesen'; $grund = 'Quelle auf diesem System nicht vorhanden' }
            }
            else { $status = 'nicht gelesen'; $grund = Get-Grund $_ }
        }
        if ($ereignisse.Count -ge $script:MaxProQuelle) { $status = 'teilweise'; $grund = "Abgeschnitten nach $($script:MaxProQuelle) Einträgen" }

        $unerkannt = 0
        foreach ($e in $ereignisse) {
            foreach ($z in @(Get-Zeilen $e $q.Art)) {
                if ($z.Textklasse -like '*nicht e*') { $unerkannt++ }
                $k = ($q.Name, $e.Id, $z.Programm, $z.Modul, $z.Code, $z.Textklasse) -join '|'
                if (-not $gruppen.Contains($k)) {
                    $gruppen[$k] = [ordered]@{ Quelle = $q.Name; Protokoll = $q.Log; Id = [int]$e.Id; Programm = $z.Programm; Modul = $z.Modul; Code = $z.Code; Textklasse = $z.Textklasse
                        Anzahl = 0; AnzahlBenutzer = 0; Erste = $e.TimeCreated; Letzte = $e.TimeCreated; MaxMillisekunden = 0 }
                    $benutzer[$k] = @{}
                }
                $g = $gruppen[$k]; $g.Anzahl++
                if ($e.TimeCreated -lt $g.Erste) { $g.Erste = $e.TimeCreated }
                if ($e.TimeCreated -gt $g.Letzte) { $g.Letzte = $e.TimeCreated }
                if ($z.Ms -gt $g.MaxMillisekunden) { $g.MaxMillisekunden = $z.Ms }
                $sid = "$($e.UserId)"
                if ($sid -match '^S-1-(5-21|12-1)-') { $benutzer[$k][$sid] = 1; $g.AnzahlBenutzer = $benutzer[$k].Count }
            }
        }
        if ($unerkannt -and $status -eq 'gelesen') { $grund = "$unerkannt Texte nicht erkannt, nur gezählt"; $status = 'teilweise' }
        $quellen += [ordered]@{ Quelle = $q.Name; Gelesen = ($status -ne 'nicht gelesen'); Grund = $grund }
        Add-Status $bereich $status $grund $recht $ereignisse.Count ((Get-Date) - $t0).TotalMilliseconds
    }

    $aeltester = $null; $protokolle = @()
    foreach ($s in $staende.Values) {
        $a = $s.Aeltester
        if ($a -and (-not $aeltester -or $a -lt $aeltester)) { $aeltester = $a }
        $tageGelesen = $null; $kurz = $null
        if ($a) {
            $ab = $von; if ($a -gt $von) { $ab = $a }
            $kurz = ($a -gt $von); $tageGelesen = '{0:0.0}' -f ($jetzt - $ab).TotalDays -replace ',', '.'
        }
        $protokolle += [ordered]@{ Protokoll = $s.Name; Lesbar = $s.Lesbar; Leer = $s.Leer; Grund = $s.Grund; Aktiv = $s.Aktiv; Eintraege = $s.Eintraege; GroesseMaxMB = $s.GroesseMaxMB
            AeltesterEintrag = (Get-Einfach $a); GeleseneTage = $tageGelesen; ZeitraumVerkuerzt = $kurz }
    }
    foreach ($g in $gruppen.Values) { $g.Erste = Get-Einfach $g.Erste; $g.Letzte = Get-Einfach $g.Letzte }
    Write-Json 'ereignisse.json' ([ordered]@{ ZeitraumTage = $Tage; Von = (Get-Einfach $von); Bis = (Get-Einfach $jetzt); LetzterStart = (Get-Einfach $start); AeltesterEintrag = (Get-Einfach $aeltester)
            Protokolle = $protokolle; Quellen = $quellen; Gruppen = @($gruppen.Values) })
    $script:Zeitangaben = @{ Protokolle = $protokolle; Start = $start; Jetzt = $jetzt }
    Write-Host ''
    Write-Host ('  Ältester Eintrag auf diesem Worker: {0}' -f (Get-Einfach $aeltester))
    Write-Host ('  Letzter Start:                      {0}' -f (Get-Einfach $start))
}

# =====================================================================
# Verwaltungsserver: Gruppenrichtlinien und lokales Active Directory
# =====================================================================

function Read-Gpo {
    Import-Module -Name GroupPolicy
    $alle = @(Get-GPO -All); $ok = 0; $fehlt = 0; $gruende = @{}
    $null = New-Item -ItemType Directory -Path (Join-Path $script:Arbeit 'gpo')
    foreach ($g in $alle) {
        try {
            $xml = Get-GpoBereinigt (Get-GPOReport -Guid $g.Id -ReportType Xml)
            $null = [xml]$xml   # nur gültiges XML ablegen
            Set-Content -LiteralPath (Join-Path $script:Arbeit "gpo\$($g.Id).xml") -Value $xml -Encoding UTF8
            $ok++
        }
        catch { $fehlt++; $gruende[(Get-Grund $_)] = 1 }
    }
    $h = @()
    if ($fehlt) { $h += "$fehlt von $($alle.Count) nicht lesbar: " + (@($gruende.Keys | Sort-Object) -join '; ') }
    # GPO ohne Leserecht fehlen in Get-GPO teils ohne Meldung. Die Ordner in SYSVOL zeigen die Lücke.
    try {
        $ordner = @(Get-ChildItem -Path "\\$($env:USERDNSDOMAIN)\SYSVOL\$($env:USERDNSDOMAIN)\Policies" -Directory | Where-Object { $_.Name -like '{*}' }).Count
        if ($ordner -gt $alle.Count) { $h += "SYSVOL enthält $($ordner - $alle.Count) Ordner mehr als gelistete GPO: Leserecht fehlt oder Ordner verwaist" }
    }
    catch { $h += 'Abgleich mit SYSVOL nicht möglich: ' + (Get-Grund $_) }
    @{ Anzahl = $ok; Hinweis = ($h -join '. ') }
}

function Read-AdDomaene {
    Import-Module -Name ActiveDirectory
    $d = Get-ADDomain; $f = Get-ADForest
    @{ Daten = [ordered]@{ Domaene = "$($d.DNSRoot)"; Domaenenmodus = "$($d.DomainMode)"; Gesamtstrukturmodus = "$($f.ForestMode)"; AnzahlDomaenen = @($f.Domains).Count }; Anzahl = 1 }
}
function Read-AdKennwort {
    $p = Get-ADDefaultDomainPasswordPolicy
    @{ Daten = (Get-Eigenschaften $p @('DistinguishedName', 'objectGuid', 'objectClass', 'PropertyNames', 'AddedProperties', 'RemovedProperties', 'ModifiedProperties', 'PropertyCount')); Anzahl = 1 }
}
function Read-AdPso {
    $l = @(Get-ADFineGrainedPasswordPolicy -Filter * | Where-Object { $_ })
    if ($l.Count -eq 0) { return @{ Anzahl = 0; Hinweis = 'Keine gefunden. Ohne Leserecht ist die Antwort ebenfalls leer, deshalb nicht eindeutig' } }
    $aus = @($l | ForEach-Object { [ordered]@{ Vorrang = $_.Precedence; MinPasswordLength = $_.MinPasswordLength; MaxPasswordAge = "$($_.MaxPasswordAge)"; LockoutThreshold = $_.LockoutThreshold; ComplexityEnabled = $_.ComplexityEnabled; AnzahlZiele = @($_.AppliesTo).Count } })
    @{ Daten = [ordered]@{ Richtlinien = $aus }; Anzahl = $aus.Count }
}
function Read-AdController {
    $l = @(Get-ADDomainController -Filter * | ForEach-Object { [ordered]@{ Betriebssystem = $_.OperatingSystem; GlobalerKatalog = $_.IsGlobalCatalog; NurLesend = $_.IsReadOnly } })
    @{ Daten = [ordered]@{ Controller = $l }; Anzahl = $l.Count }
}
function Read-AdGruppen {
    $sid = "$((Get-ADDomain).DomainSID)"; $l = @(); $fehlt = 0
    $ziele = [ordered]@{ "$sid-512" = 'Domänen-Admins'; "$sid-518" = 'Schema-Admins'; "$sid-519" = 'Organisations-Admins'; 'S-1-5-32-544' = 'Administratoren'; 'S-1-5-32-548' = 'Konten-Operatoren'; 'S-1-5-32-551' = 'Sicherungs-Operatoren' }
    foreach ($k in $ziele.Keys) {
        try { $l += [ordered]@{ Gruppe = $ziele[$k]; DirekteMitglieder = @((Get-ADGroup -Identity $k -Properties member).member | Where-Object { $_ }).Count } } catch { $fehlt++ }
    }
    $hinweis = ''; if ($fehlt) { $hinweis = "$fehlt Gruppen nicht gefunden (Schema- und Organisations-Admins gibt es nur in der Stammdomäne)" }
    @{ Daten = [ordered]@{ Gruppen = $l }; Anzahl = $l.Count; Hinweis = $hinweis }
}
function Read-AdKrbtgt {
    $k = Get-ADUser -Identity "$((Get-ADDomain).DomainSID)-502" -Properties PasswordLastSet
    if (-not $k.PasswordLastSet) { return @{ Anzahl = 0; NichtGelesen = $true; Hinweis = 'Datum nicht lesbar, Recht fehlt' } }
    @{ Daten = [ordered]@{ KennwortAlterTage = [int]((Get-Date) - $k.PasswordLastSet).TotalDays }; Anzahl = 1 }
}
function Read-AdTrusts {
    $l = @(Get-ADTrust -Filter * | Where-Object { $_ } | ForEach-Object { [ordered]@{ Richtung = "$($_.Direction)"; Typ = "$($_.TrustType)"; SidFilter = $_.SIDFilteringQuarantined; SelektiveAuthentifizierung = $_.SelectiveAuthentication } })
    @{ Daten = [ordered]@{ Vertrauensstellungen = $l }; Anzahl = $l.Count }
}

# =====================================================================
# Testbericht ohne Inhalte und Start
# =====================================================================

function Get-Testbericht([string]$Modus, [int]$Tage, [bool]$Admin, [int]$Sekunden) {
    $b = @("Assessment Assistent, Testbericht ohne Inhalte ($script:Version)", '')
    $b += "Modus: $Modus"
    $b += 'Als Administrator gestartet: ' + $(if ($Admin) { 'ja' } else { 'nein' })
    $b += 'PowerShell: {0}.{1}, {2}' -f $PSVersionTable.PSVersion.Major, $PSVersionTable.PSVersion.Minor, $(if ($env:PROCESSOR_ARCHITEW6432) { '32 Bit auf 64-Bit-Windows (bitte 64 Bit verwenden)' } else { 'passende Bitbreite' })
    $b += "Sprachmodus: $($ExecutionContext.SessionState.LanguageMode)"
    try { $b += 'Execution Policy: ' + ((Get-ExecutionPolicy -List | ForEach-Object { "$($_.Scope)=$($_.ExecutionPolicy)" }) -join ', ') } catch { $b += 'Execution Policy: ' + (Get-Grund $_) }
    $b += "Laufzeit gesamt: $Sekunden s"
    if ($script:Zeitangaben) {
        $b += @('', "Zeitraum der Ereignisse: gewählt $Tage Tage, tatsächlich lesbar:")
        foreach ($p in $script:Zeitangaben.Protokolle) {
            $t = 'nicht lesbar: ' + $p.Grund
            if ($p.GeleseneTage) { $t = "$($p.GeleseneTage) Tage" + $(if ($p.ZeitraumVerkuerzt) { ' (verkürzt)' }) } elseif ($p.Lesbar) { $t = 'leer' }
            $b += "  $($p.Protokoll): $t"
        }
        if ($script:Zeitangaben.Start) { $b += '  Letzter Start vor {0:0.0} Tagen' -f ($script:Zeitangaben.Jetzt - $script:Zeitangaben.Start).TotalDays }
    }
    $b += @('', 'Bereiche:')
    foreach ($s in $script:Status) {
        $b += '[{0}] {1}: {2} Einträge, {3} ms' -f $s.Status, $s.Bereich, $s.Anzahl, $s.Millisekunden
        if ($s.Grund) { $b += "    Grund: $($s.Grund)" }
        if ($s.Status -ne 'gelesen' -and $s.Grund -match 'Recht|recht|lesbar|Modul|Constrained|Zugriff') { $b += "    Vermutlich nötig: $($s.Recht)" }
    }
    $text = $b -join "`r`n"
    # Letzte Sicherung: eigene Namen dürfen nie im Bericht stehen
    foreach ($n in $env:COMPUTERNAME, $env:USERNAME, $env:USERDNSDOMAIN, $env:USERDOMAIN) {
        if ($n -and $n.Length -ge 3) { $text = $text -replace ('(?i)(?<!\w)' + [regex]::Escape($n) + '(?!\w)'), '[entfernt]' }
    }
    $text
}

function Start-Sammler([string]$Modus, [int]$Tage, [string]$Zielordner) {
    if (-not $Modus) { $Modus = Read-Host 'Modus eingeben: Worker oder Verwaltungsserver' }
    if ('Worker', 'Verwaltungsserver' -notcontains $Modus) { Write-Host 'Unbekannter Modus. Abgebrochen.'; return }
    if (-not (Test-Path -LiteralPath $Zielordner)) { Write-Host 'Der Zielordner existiert nicht. Abgebrochen.'; return }

    Write-Host "Assessment Assistent, Sammler ($script:Version), Modus $Modus"
    Write-Host 'Dieses Skript liest nur. Es ändert und installiert nichts und überträgt keine gesammelten Daten.'
    Write-Host 'Gelesen wird:'
    if ($Modus -eq 'Worker') {
        Write-Host '  - Einstellungen und Zustand von Microsoft Defender'
        Write-Host '  - Einstellungen von FSLogix in der Registry'
        Write-Host '  - Versionen von Windows, Office und installierten Programmen'
        Write-Host "  - Ausgewählte Ereignisse der letzten $Tage Tage, gezählt und bereinigt"
        Write-Host '  - Test, ob ein Fenster möglich wäre (es wird keines angezeigt)'
    }
    else {
        Write-Host '  - Alle lesbaren Gruppenrichtlinien (Get-GPOReport)'
        Write-Host '  - Active Directory: Modus, Kennwortrichtlinien, Domänencontroller, Anzahl privilegierter Mitglieder,'
        Write-Host '    Alter des krbtgt-Kennworts, Vertrauensstellungen'
    }
    Write-Host "Ausgabe: $Zielordner"
    if ((Read-Host 'Mit J starten, alles andere bricht ab') -notmatch '^[jJ]$') { Write-Host 'Abgebrochen. Es wurde nichts gelesen und nichts geschrieben.'; return }

    $beginn = Get-Date; $stempel = $beginn.ToString('yyyyMMdd-HHmmss')
    $script:Status = @(); $script:Konten = @{}; $script:Zeitangaben = $null
    $admin = Test-Administrator
    $name = "Sammler_${Modus}_$stempel"
    $script:Arbeit = Join-Path $Zielordner $name
    $null = New-Item -ItemType Directory -Path $script:Arbeit

    if ($Modus -eq 'Worker') {
        Invoke-Bereich 'Fenster (Test für Bedienoberfläche)' '' 'Full Language Mode' { Read-Fenster }
        Invoke-Bereich 'Defender' 'defender.json' 'Lokaler Administrator (für Ausschlüsse)' { Read-Defender }
        Invoke-Bereich 'FSLogix' 'fslogix.json' 'Leserecht auf die Registry' { Read-FSLogix }
        Invoke-Bereich 'Versionen' 'versionen.json' 'Leserecht auf die Registry' { Read-Versionen }
        Read-Ereignisse $Tage
    }
    else {
        Invoke-Bereich 'Gruppenrichtlinien' '' 'Leserecht auf alle GPO, Funktion «Gruppenrichtlinienverwaltung»' { Read-Gpo }
        $rsat = 'Domänenbenutzer, Modul ActiveDirectory (RSAT)'
        Invoke-Bereich 'AD: Domäne und Gesamtstruktur' 'ad-domaene.json' $rsat { Read-AdDomaene }
        Invoke-Bereich 'AD: Kennwortrichtlinie' 'ad-kennwort.json' $rsat { Read-AdKennwort }
        Invoke-Bereich 'AD: Feinabgestufte Kennwortrichtlinien' 'ad-kennwort-fein.json' 'Leserecht auf den Password Settings Container (Standard: Domänen-Admins)' { Read-AdPso }
        Invoke-Bereich 'AD: Domänencontroller' 'ad-controller.json' $rsat { Read-AdController }
        Invoke-Bereich 'AD: Privilegierte Gruppen' 'ad-gruppen.json' $rsat { Read-AdGruppen }
        Invoke-Bereich 'AD: Alter des krbtgt-Kennworts' 'ad-krbtgt.json' $rsat { Read-AdKrbtgt }
        Invoke-Bereich 'AD: Vertrauensstellungen' 'ad-trusts.json' $rsat { Read-AdTrusts }
    }

    Write-Json 'sammler.json' ([ordered]@{ Version = $script:Version; Modus = $Modus; System = "$env:COMPUTERNAME"; Beginn = (Get-Einfach $beginn); Ende = (Get-Einfach (Get-Date)); Administrator = $admin; Sprachmodus = "$($ExecutionContext.SessionState.LanguageMode)" })
    $bericht = Get-Testbericht $Modus $Tage $admin ((Get-Date) - $beginn).TotalSeconds
    Set-Content -LiteralPath (Join-Path $script:Arbeit 'protokoll.txt') -Value $bericht -Encoding UTF8

    # Prüfsummen über alle Dateien im ZIP
    $wurzel = (Get-Item -LiteralPath $script:Arbeit).FullName
    $summen = foreach ($d in @(Get-ChildItem -LiteralPath $script:Arbeit -Recurse -File)) { (Get-FileHash -LiteralPath $d.FullName -Algorithm SHA256).Hash + '  ' + ($d.FullName.Substring($wurzel.Length + 1) -replace '\\', '/') }
    Set-Content -LiteralPath (Join-Path $script:Arbeit 'pruefsummen.txt') -Value $summen -Encoding UTF8

    $berichtDatei = Join-Path $Zielordner "Testbericht_ohne_Inhalte_${Modus}_$stempel.txt"
    Set-Content -LiteralPath $berichtDatei -Value $bericht -Encoding UTF8
    $zip = Join-Path $Zielordner "$name.zip"
    try {
        Compress-Archive -Path (Join-Path $script:Arbeit '*') -DestinationPath $zip
        Remove-Item -LiteralPath $script:Arbeit -Recurse   # nur der eigene, eben angelegte Ordner
    }
    catch { $zip = "$script:Arbeit (ZIP nicht möglich: $(Get-Grund $_))" }
    Write-Host ''
    Write-Host 'Fertig.'
    Write-Host "  Daten, NICHT in Chat oder Repository geben: $zip"
    Write-Host "  Testbericht ohne Inhalte, vor dem Senden durchlesen: $berichtDatei"
}

if ($MyInvocation.InvocationName -ne '.') { Start-Sammler -Modus $Modus -Tage $Tage -Zielordner $Zielordner }
