<#
.SYNOPSIS
    Assessment Assistent, Sammler. Liest nur.
.DESCRIPTION
    Der Sammler ändert und installiert nichts und überträgt keine gesammelten Daten. Einzige Ausnahme:
    Auf Klick im Fenster legt er auf dem Verwaltungsserver seine eigene geplante Aufgabe an, ändert,
    startet oder entfernt sie. Ihre Auswahl steht in zeitplan.json neben dem Skript.
    Ins Internet geht er nur im Modus «Entra ID», mit lesenden Abfragen an Microsoft nach
    Ihrer Anmeldung. Betriebsdaten von Citrix fragt er im internen Netz beim Delivery
    Controller ab, nur lesend. Er schreibt nur in den Zielordner:
      1. ein ZIP mit den gelesenen Daten. Sie geben es selbst von Hand weiter.
      2. einen Testbericht ohne Namen und Werte.
    Vor dem Start zeigt er, was er liest, und wartet auf Ihre Bestätigung.
.PARAMETER Modus
    Worker, Verwaltungsserver oder EntraId. Ohne Angabe wählen Sie im Fenster.
.PARAMETER Tage
    Zeitraum der Ereignisse, 1 bis 30 Tage. Standard 14. Gilt auch für andere Systeme.
.PARAMETER Vermutung
    Nur intern, zusammen mit den Modi «Ziel» und «Vorab»: So liest der Verwaltungsserver ein anderes System.
.PARAMETER Bereiche
    Nur intern, zusammen mit dem Modus «Ziel»: nur diese Bereiche lesen, mit Komma getrennt.
.PARAMETER Worker
    Namen weiterer Worker. Von ihnen werden nur Ereignisse gelesen.
.PARAMETER Systeme
    Namen anderer Server und Worker, die der Sammler von hier aus liest, nur im Modus Verwaltungsserver.
    Nötig sind WinRM und Administratorrechte auf diesen Systemen.
.PARAMETER SystemeSuchen
    Im Textmodus Server und Worker aus Active Directory und Citrix vorschlagen und auswählen.
.PARAMETER DieserServer
    Auch den Server lesen, auf dem der Sammler läuft, nur im Modus Verwaltungsserver. Sonst wird er nicht ausgewertet.
.PARAMETER DeliveryController
    Name eines Delivery Controllers, nur im Modus Verwaltungsserver. Ohne Angabe wird Citrix nicht gelesen.
.PARAMETER Containerfreigabe
    Freigabe der FSLogix-Container, zum Beispiel \\server\freigabe$, nur im Modus Verwaltungsserver.
    Ohne Angabe werden keine Container gezählt.
.PARAMETER OhneActiveDirectory
    Active Directory nicht lesen, nur im Modus Verwaltungsserver. Sonst stehen Namen auffälliger Konten im ZIP.
.PARAMETER Gruppenrichtlinien
    Auch die Gruppenrichtlinien lesen, nur im Modus Verwaltungsserver. Die App nennt damit, welche Richtlinie eine Einstellung von Defender oder FSLogix setzt.
.PARAMETER VorabPruefen
    Im Textmodus vor dem Lesen prüfen, was erreichbar ist, nur im Modus Verwaltungsserver. Danach fragt der Sammler, ob er lesen soll.
.PARAMETER OhneAuftrag
    Einen Auftrag für die Kontrolle nach dem Beheben (kontrolle.json neben dem Skript) nicht verwenden.
.PARAMETER Geplant
    Nur für die geplante Aufgabe: liest ohne Fenster und ohne Rückfrage, was in zeitplan.json neben dem Skript steht.
.PARAMETER Zielordner
    Bestehender Ordner für die Ausgabe. Standard: Ordner des Skripts.
.PARAMETER Textmodus
    Ohne Fenster arbeiten.
.EXAMPLE
    .\Sammler.ps1 -Modus Worker -Tage 14 -Textmodus
.EXAMPLE
    .\Sammler.ps1 -Modus Verwaltungsserver -Systeme ctx-w001,files01 -Textmodus
#>
# Urheberhinweis: offen
param(
    [ValidateSet('Worker', 'Verwaltungsserver', 'EntraId', 'Ziel', 'Vorab')][string]$Modus,
    [ValidateRange(1, 30)][int]$Tage = 14,
    [ValidateSet('', 'Worker', 'Server')][string]$Vermutung,
    [string]$Bereiche,
    [string[]]$Worker,
    [string[]]$Systeme,
    [switch]$SystemeSuchen,
    [switch]$DieserServer,
    [string]$DeliveryController,
    [string]$Containerfreigabe,
    [switch]$OhneActiveDirectory,
    [switch]$Gruppenrichtlinien,
    [switch]$VorabPruefen,
    [switch]$OhneAuftrag,
    [switch]$Geplant,
    [string]$Zielordner = $PSScriptRoot,
    [switch]$Textmodus
)

Set-StrictMode -Version 1
$ErrorActionPreference = 'Stop'
$script:Version = '1.29'
# PowerShell legt beim Suchen nach Befehlen eine Zwischendatei im Profil an. Auf einem anderen System darf nichts zurückbleiben.
# «NUL» schaltet sie ab, nur für diesen Lauf (Microsoft, about_Environment_Variables, PSModuleAnalysisCachePath).
if ($Modus -in 'Ziel', 'Vorab') { $env:PSModuleAnalysisCachePath = 'NUL' }
# Für Datumswerte: Andere Regionen von Windows rechnen mit einem eigenen Kalender, zum Beispiel mit dem Jahr 2570
$script:Fest = [cultureinfo]::InvariantCulture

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
$script:Allgemein = 'Administrator', 'Administrators', 'Admin', 'User', 'Benutzer', 'System', 'Service', 'Guest', 'Gast', 'Default', 'Public',
    'Temp', 'Tmp', 'Java', 'Citrix', 'FSLogix', 'Microsoft', 'Windows', 'Office', 'Outlook', 'Teams', 'Edge', 'Chrome', 'Defender', 'Software', 'Program', 'Profile', 'Profiles', 'Data', 'Daten', 'Apps', 'Install', 'Test', 'Demo'

# Ein einfaches Wort als Kontoname kommt auch in Einstellungen und Programmnamen vor. Es zählt nur in einem Pfad und nach der Domäne.
function Get-OhneEigenenNamen([string]$Text) {
    $n = "$env:USERNAME"
    if ($n.Length -lt 3 -or $script:Allgemein -contains $n) { return $Text }
    $wort = $n -notmatch '[._]|\d{4}'
    $n = [regex]::Escape($n)
    if ($wort) { return $Text -replace "(?i)(?<=[\\/])(?<!</)$n(?=$|[\\/\s`"'<&;,)\]])", '[Benutzer]' }
    $Text -replace "(?i)(?<!\w)$n(?!\w)", '[Benutzer]'
}

function Get-OhneKonten([string]$Text) {
    foreach ($m in [regex]::Matches($Text, 'S-1-(5-21|12-1)(-\d+)+')) {
        $sid = $m.Value
        if ($sid -match '^S-1-5-21-\d+-\d+-\d+-(\d{1,3})$') { $ersatz = 'S-1-5-21-Domaene-' + $Matches[1] }
        else { $ersatz = Get-KontoNummer $sid }
        $Text = $Text -replace ([regex]::Escape($sid) + '(?![\d-])'), $ersatz
    }
    $Text = $Text -replace '(?i)([\\/]Users[\\/])(?!(Public|Default|All Users)[\\/]|[%*])[^\\/:*?"<>|;,]+', '$1[Benutzer]'
    $Text = $Text -replace '[\w.+-]+@[\w-]+(\.[\w-]+)+', '[Adresse]'
    # FSLogix Cloud Cache kann Speicherschlüssel enthalten
    $Text = $Text -replace '(?is)(connectionString\s*=).*', '$1[entfernt]'
    $Text -replace '(?i)\b(AccountKey|SharedAccessKey|SharedAccessSignature|password|pwd|sig)\s*=\s*[^;&\s]+', '$1=[entfernt]'
}

function Get-Bereinigt([string]$Text) {
    if (-not $Text) { return $Text }
    Get-OhneEigenenNamen (Get-OhneKonten $Text)
}

function Get-Dateiname($Wert) { (Get-Bereinigt "$Wert") -replace '^.*[\\/]', '' }

# Wandelt einen Wert so um, dass PowerShell 5.1 ihn sauber als JSON schreibt
function Get-Einfach($Wert) {
    if ($null -eq $Wert) { return $null }
    foreach ($typ in [bool], [byte], [uint16], [int], [uint32], [long], [uint64]) { if ($Wert -is $typ) { return $Wert } }
    if ($Wert -is [datetime]) { return $Wert.ToString('yyyy-MM-ddTHH\:mm\:ss', $script:Fest) }
    Get-Bereinigt "$Wert"
}

$script:Verwaltungsfelder = 'PSPath', 'PSParentPath', 'PSChildName', 'PSDrive', 'PSProvider', 'PSComputerName', 'PSShowComputerName'
# Binärwerte aus der Registry können SIDs enthalten. Mit -Zahlenliste gelten kurze als Liste von Zahlen, zum Beispiel die Stufen der ASR-Regeln.
function Get-Eigenschaften($Objekt, [string[]]$Ohne, [switch]$Zahlenliste) {
    $r = [ordered]@{}
    foreach ($p in $Objekt.PSObject.Properties) {
        if ($p.Name -like 'Cim*' -or $script:Verwaltungsfelder -contains $p.Name -or $Ohne -contains $p.Name) { continue }
        $v = $p.Value
        if ($v -is [byte[]] -and -not ($Zahlenliste -and $v.Length -le 64)) { $r[$p.Name] = 'Binärwert, ' + $v.Length + ' Bytes' }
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

# Unter diesen Schlüsseln ist der Name jedes Werts ein Pfad: Ausschlüsse, geschützte Ordner und erlaubte Programme
function Test-Pfadliste([string]$Schluessel) { $Schluessel -match '\\(Exclusions\\.*|ProtectedFolders|AllowedApplications|ASROnlyExclusions)$' }

# Woher ein Wert kommt: Namen der Werte, die eine Richtlinie oder Intune setzt. Ihr Inhalt bleibt weg.
# Leer, wenn ein Schlüssel nicht lesbar ist: «Keine Richtlinie» wäre dann geraten.
function Get-Herkunft {
    $r = [ordered]@{ Richtlinie = @(); Mdm = @(); AusschluesseRichtlinie = @(); AusschluesseMdm = @() }
    $ort = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender'; $gesperrt = @()
    if (-not (Test-Path -LiteralPath $ort)) { return $r }
    $schluessel = @(Get-Item -LiteralPath $ort) + @(Get-ChildItem -LiteralPath $ort -Recurse -ErrorAction SilentlyContinue -ErrorVariable gesperrt)
    if ($gesperrt.Count) { return }
    foreach ($k in $schluessel) {
        $unter = $k.Name -replace '^.*?\\Policies\\Microsoft\\Windows Defender\\?', ''; $werte = [ordered]@{}
        try { $gelesen = Get-ItemProperty -LiteralPath $k.PSPath } catch { return }
        if ($gelesen) { foreach ($p in $gelesen.PSObject.Properties) { if ($script:Verwaltungsfelder -notcontains $p.Name) { $werte[$p.Name] = "$($p.Value)" } } }
        # Ausschlüsse stehen als Name des Werts da, bei Intune alle in einem Text
        if ($unter -like 'Exclusions\*') {
            if ($werte.Count) { $r.Richtlinie += $unter; $r.AusschluesseRichtlinie += @($werte.Keys | Sort-Object | ForEach-Object { Get-Bereinigt $_ }) }
        }
        elseif ($unter -eq 'Policy Manager') {
            foreach ($n in $werte.Keys) {
                $r.Mdm += Get-Bereinigt $n
                if ($n -match '^Excluded(Paths|Extensions|Processes)$') { $r.AusschluesseMdm += @($werte[$n] -split '\|' | Where-Object { $_ } | ForEach-Object { Get-Bereinigt $_ }) }
                if ($n -eq 'AttackSurfaceReductionRules') { foreach ($e in $werte[$n] -split '\|') { if ($e -match '^\s*\{?([0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12})\}?\s*=') { $r.Mdm += "$n\$($Matches[1])" } } }
            }
        }
        elseif (Test-Pfadliste $unter) { if ($werte.Count) { $r.Richtlinie += $unter } }
        else { foreach ($n in $werte.Keys) { $r.Richtlinie += Get-Bereinigt ("$unter\$n" -replace '^\\', '') } }
    }
    $r
}

# Diese Befehle stammen aus Modulen und sehen die Vorgabe «Stop» dieses Skripts nicht, wenn es direkt am Prompt startet.
# Darum steht sie bei jedem einzeln. Sonst bliebe ein verweigerter Zugriff ohne Meldung und sähe aus wie «aus».
function Read-Defender {
    $daten = [ordered]@{}; $nicht = @(); $gruende = @(); $anzahl = 0
    foreach ($teil in 'Einstellungen', 'Zustand') {
        try {
            if ($teil -eq 'Einstellungen') { $alle = Get-Eigenschaften (Get-MpPreference -ErrorAction Stop) @('ComputerID') -Zahlenliste }
            else { $alle = Get-Eigenschaften (Get-MpComputerStatus -ErrorAction Stop) @('ComputerID') }
        }
        catch { $nicht += $teil; $gruende += Get-Grund $_; continue }
        # Defender zeigt Verborgenes als Text «N/A: …». Das ist kein Wert.
        $sichtbar = [ordered]@{}
        foreach ($name in $alle.Keys) {
            if ("$($alle[$name])" -like 'N/A:*') { $nicht += "$teil/$name" } else { $sichtbar[$name] = $alle[$name] }
        }
        # Auch andere Felder können verborgen sein, zum Beispiel zum überwachten Ordnerzugriff. Sie stehen nur unter «NichtLesbar».
        # Der Grund steht gleich hier: Die App ordnet Gründe und fehlende Teile nach der Reihenfolge zu.
        if ($nicht -like "$teil/*Exclusion*") { $gruende += 'Ausschlüsse fehlen: Administratorrechte nötig oder per Richtlinie verborgen' }
        $daten[$teil] = $sichtbar; $anzahl += $sichtbar.Count
    }
    if ($daten.Count -eq 0) { return New-NichtGelesen $gruende[0] }
    # Fehlt die Herkunft, ist trotzdem jeder Wert gelesen
    $herkunft = Get-Herkunft; if ($herkunft) { $daten['Herkunft'] = $herkunft } else { $nicht += 'Herkunft' }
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
function Get-Schluesselname([string]$Name) { (Get-OhneKonten $Name) -replace '^(HKEY_LOCAL_MACHINE|HKLM:)', 'HKLM' }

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
            # Mehrere Produkte stehen in einem Text, mit Komma getrennt
            if ($office['ProductReleaseIds']) { $office['ProductReleaseIds'] = @($office['ProductReleaseIds'] -split ',' | ForEach-Object { $_.Trim() }) }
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
                    # Windows Installer schreibt das Datum als 20261214, andere Programme teils frei
                    $seit = ''; if ("$($v.InstallDate)" -match '^(20\d\d)(0[1-9]|1[0-2])(0[1-9]|[12]\d|3[01])$') { $seit = $Matches[1] + '-' + $Matches[2] + '-' + $Matches[3] }
                    $programme += [ordered]@{ Name = Get-Einfach $v.DisplayName; Version = Get-Einfach $v.DisplayVersion
                        Hersteller = Get-Einfach $v.Publisher; Bit32 = ($wurzel -like '*WOW6432*'); InstalliertAm = $seit }
                }
            }
            catch { $fehlt++ }
        }
        $fehlt += @($gesperrt).Count
    }
    if ($fehlt) { $nicht += 'Programme'; $gruende += "$fehlt installierte Programme nicht lesbar" }
    $daten = [ordered]@{ Windows = $windows; Geraet = $geraet; Office = $office; Programme = $programme }
    try { $daten.Updates = @(Get-CimInstance -ClassName Win32_QuickFixEngineering | ForEach-Object { "$($_.HotFixID)" } | Where-Object { $_ -match '^KB\d+$' } | Sort-Object -Unique) }
    catch { $nicht += 'Updates'; $gruende += 'Updates: ' + (Get-Grund $_) }
    New-Ergebnis $daten $programme.Count $nicht ($gruende -join '. ')
}

# =====================================================================
# Lesen: Zertifikate, Teams und Edge, Dienste und Autostart
# =====================================================================

# Name aus «CN=…». Der ganze Text ohne CN kann Personen und Abteilungen nennen.
# Uhrzeit eines Domänencontrollers in UTC, zum Beispiel «20270104081200.0Z». Sonst fragt der Sammler dabei nichts.
function Get-Verzeichniszeit { "$(([adsi]'LDAP://RootDSE').currentTime)" }

# Eigene Uhr gegen den Domänencontroller, in Sekunden. Negativ heisst: geht nach.
function Get-Uhrabweichung {
    $r = @{ Sekunden = $null; Grund = 'Domänencontroller antwortet nicht' }
    try {
        $vor = (Get-Date).ToUniversalTime(); $text = Get-Verzeichniszeit; $dauer = ((Get-Date).ToUniversalTime() - $vor).TotalSeconds
        if ($text -match '^(\d{4})(\d\d)(\d\d)(\d\d)(\d\d)(\d\d)') {
            $dort = ([datetime]"$($Matches[1])-$($Matches[2])-$($Matches[3])T$($Matches[4]):$($Matches[5]):$($Matches[6])Z").ToUniversalTime()
            $r.Sekunden = [int](($vor - $dort).TotalSeconds + $dauer / 2); $r.Grund = ''
        }
    }
    catch { $g = Get-Grund $_; if ($g -match 'Constrained') { $r.Grund = $g } }
    $r
}

# Richtlinien, die Windows auf diesem Computer angewendet hat, nur ihre Kennung. Leer heisst in einer Domäne: nicht protokolliert, nicht «keine».
function Get-AngewendeteRichtlinien {
    $alle = @(Get-CimInstance -Namespace 'root\rsop\computer' -ClassName RSOP_GPO | Where-Object { $_.enabled -and -not $_.accessDenied -and $_.filterAllowed } | ForEach-Object { "$($_.guidName)" })
    @($alle | Where-Object { $_ -match '^\{?([0-9A-Fa-f]{8}(-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12})\}?$' } | ForEach-Object { $_.Trim('{', '}').ToLower() } | Sort-Object -Unique)
}

# Ein Moment, kein Verlauf. Ein anderes System fragt den Domänencontroller nicht selbst, dort gilt $OhneUhr.
function Read-Zustand([bool]$OhneUhr) {
    $nicht = @(); $gruende = @(); $platten = @()
    $daten = [ordered]@{ GelesenAm = Get-Einfach (Get-Date); Systemlaufwerk = "$env:SystemDrive"; Laufwerke = $null; Neustart = $null; Uhr = $null; Auslagerung = $null; ArbeitsspeicherMB = $null; Richtlinien = $null }
    try {
        $platten = @(Get-CimInstance -ClassName Win32_LogicalDisk -Filter 'DriveType=3'); $lesbar = @($platten | Where-Object { $_.Size })
        $daten.Laufwerke = @($lesbar | ForEach-Object { [ordered]@{ Buchstabe = "$($_.DeviceID)"; GroesseMB = Get-Megabyte $_.Size; FreiMB = Get-Megabyte $_.FreeSpace } })
        $ohne = @($platten | Where-Object { -not $_.Size } | ForEach-Object { "$($_.DeviceID)" })
        if ($ohne.Count) { $nicht += 'Laufwerke'; $gruende += "Laufwerk $($ohne -join ', ') gesperrt oder ohne Dateisystem" }
    }
    catch { $nicht += 'Laufwerke'; $gruende += 'Laufwerke: ' + (Get-Grund $_) }
    try {
        # Umbenannte Dateien zählen nicht: Sie warten auf vielen Systemen dauernd auf den nächsten Start
        $wegen = @(if (Test-Path -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired') { 'Windows Update' }
            if (Test-Path -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending') { 'Windows-Komponenten' })
        $daten.Neustart = [ordered]@{ Aussteht = [bool]$wegen.Count; Gruende = $wegen }
    }
    catch { $nicht += 'Neustart'; $gruende += 'Neustart: ' + (Get-Grund $_) }
    try {
        $feste = @(Get-CimInstance -ClassName Win32_PageFileSetting | Where-Object { $_.MaximumSize })
        $daten.Auslagerung = @(Get-CimInstance -ClassName Win32_PageFileUsage | ForEach-Object {
                $name = "$($_.Name)"; $fest = @($feste | Where-Object { "$($_.Name)" -eq $name })[0]; $menge = $_.AllocatedBaseSize; if ($fest) { $menge = $fest.MaximumSize }
                [ordered]@{ Laufwerk = $name -replace '^([A-Za-z]:).*$', '$1'; Fest = [bool]$fest; GroesseMB = [long]$menge; HoechstMB = [long]$_.PeakUsage }
            })
    }
    catch { $nicht += 'Auslagerung'; $gruende += 'Auslagerungsdatei: ' + (Get-Grund $_) }
    try { $daten.ArbeitsspeicherMB = Get-Megabyte ((Get-CimInstance -ClassName Win32_OperatingSystem).TotalVisibleMemorySize * 1024) }
    catch { $nicht += 'ArbeitsspeicherMB'; $gruende += 'Arbeitsspeicher: ' + (Get-Grund $_) }
    # Ohne Domäne gibt es keine Uhr zum Vergleichen. Das ist keine Lücke.
    $domaene = $true; try { $domaene = [bool](Get-CimInstance -ClassName Win32_ComputerSystem).PartOfDomain } catch { $null = $_ }
    if ($domaene) {
        try { $daten.Richtlinien = @(Get-AngewendeteRichtlinien); if (-not $daten.Richtlinien.Count) { $daten.Richtlinien = $null; $nicht += 'Richtlinien'; $gruende += 'Angewendete Gruppenrichtlinien: Windows hat sie nicht festgehalten' } }
        catch { $nicht += 'Richtlinien'; $gruende += 'Angewendete Gruppenrichtlinien: ' + (Get-Grund $_) }
    }
    if ($domaene -and -not $OhneUhr) {
        $uhr = Get-Uhrabweichung
        if ($uhr.Grund) { $nicht += 'Uhr'; $gruende += "Uhrzeit: $($uhr.Grund)" } else { $daten.Uhr = [ordered]@{ AbweichungSekunden = $uhr.Sekunden } }
    }
    New-Ergebnis $daten $platten.Count $nicht ($gruende -join '. ')
}
# Abgerundet: Ein fast volles Laufwerk soll nicht besser aussehen, als es ist
function Get-Megabyte($Bytes) { $n = [uint64]$Bytes; [long](($n - $n % 1048576) / 1048576) }

# Einzige Stelle, die eine Verbindung nur zum Messen öffnet. Sie sendet nichts und schliesst sofort. Ziel ist immer eine Adresse, die vorher geprüft ist.
# Liefert Millisekunden oder $null, wenn niemand antwortet.
function Measure-Verbindung([string]$Ip, [int]$Port) {
    $adresse = [Net.IPAddress]$Ip; $kanal = New-Object -TypeName Net.Sockets.TcpClient -ArgumentList $adresse.AddressFamily
    $uhr = [Diagnostics.Stopwatch]::StartNew()
    try { if ($kanal.ConnectAsync($adresse, $Port).Wait(3000)) { [Math]::Round($uhr.Elapsed.TotalMilliseconds, 1) } } catch { $null = $_ } finally { $kanal.Close() }
}
# Mittlerer von drei Werten. Ein verlorenes Paket ist kein Ausfall, erst der zweite Versuch entscheidet.
function Get-Portstand([string]$Ip, [int]$Port) {
    $werte = @(); $fehler = 0
    while ($werte.Count -lt 3 -and $fehler -lt 2) { $ms = Measure-Verbindung $Ip $Port; if ($null -eq $ms) { $fehler++ } else { $werte += $ms } }
    $mitte = $null; if ($werte.Count) { $mitte = @($werte | Sort-Object)[$(if ($werte.Count -eq 3) { 1 } else { 0 })] }
    [ordered]@{ Port = $Port; Erreichbar = [bool]$werte.Count; Millisekunden = $mitte }
}

# Adresse eines Ziels im Netz des Kunden, sonst der Grund. Namen der eigenen Domäne dürfen daneben eine öffentliche IPv6-Adresse haben.
function Get-Zieladresse([string]$Name, [string]$Domaene) {
    if (Test-PrivateAdresse $Name) { return @{ Ip = $Name; Grund = '' } }
    $eigene = $Name -notmatch '\.' -or ($Domaene -and $Name.ToUpper().EndsWith(".$Domaene".ToUpper()))
    $alle = @(); if ($Name -notmatch '^[\d.]+$|:') { $alle = @(Get-Adressen $Name); if (-not $alle.Count) { return @{ Ip = ''; Grund = 'Name nicht gefunden' } } }
    if (-not (Test-NurPrivat $alle $eigene)) { return @{ Ip = ''; Grund = 'Zeigt auf eine Adresse im Internet und wird nicht geprüft' } }
    @{ Ip = @(@($alle | Where-Object { $_ -match '^\d+(\.\d+){3}$' }) + $alle)[0]; Grund = '' }
}

function Get-Registrywert([string]$Pfad, [string]$Name) { if (Test-Path -LiteralPath $Pfad) { (Get-ItemProperty -LiteralPath $Pfad).$Name } }

# Delivery Controller, wie sie Citrix beim Worker einträgt: mit Leerzeichen getrennt, Gruppen in Klammern. Eine Richtlinie geht vor.
function Get-Controllerliste {
    $port = 80; $namen = @()
    foreach ($wurzel in 'HKLM:\SOFTWARE\Policies\Citrix\VirtualDesktopAgent', 'HKLM:\SOFTWARE\Citrix\VirtualDesktopAgent', 'HKLM:\SOFTWARE\WOW6432Node\Citrix\VirtualDesktopAgent') {
        $namen = @("$(Get-Registrywert $wurzel 'ListOfDDCs')" -split '[\s(),;]+' | Where-Object { $_ -match '^[A-Za-z0-9][A-Za-z0-9._-]{0,253}$' } | Select-Object -Unique)
        if (-not $namen.Count) { continue }
        $eigener = "$(Get-Registrywert $wurzel 'ControllerRegistrarPort')"; if ($eigener -match '^\d{1,5}$' -and [int]$eigener -ge 1 -and [int]$eigener -le 65535) { $port = [int]$eigener }
        break
    }
    # Mit WebSocket meldet sich der VDA laut Citrix nur noch über 443
    if ("$(Get-Registrywert 'HKLM:\SYSTEM\CurrentControlSet\Services\CitrixBrokerAgent\WebSocket' 'Enabled')" -eq '1') { $port = 443 }
    @{ Namen = $namen; Port = $port }
}

# Nur die Namen der Server aus den Pfaden der Container. Der Pfad dahinter kann Personen nennen und bleibt weg.
function Get-Profilserver {
    $namen = @(foreach ($wurzel in 'HKLM:\SOFTWARE\FSLogix\Profiles', 'HKLM:\SOFTWARE\Policies\FSLogix\ODFC') {
            if ("$(Get-Registrywert $wurzel 'Enabled')" -ne '1') { continue }
            $orte = @(Get-Registrywert $wurzel 'CCDLocations'); if (-not "$orte") { $orte = @(Get-Registrywert $wurzel 'VHDLocations') }
            [regex]::Matches(($orte -join ';'), '(?:^|[;=|"\s])\\\\([A-Za-z0-9][A-Za-z0-9._-]{0,253})\\') | ForEach-Object { $_.Groups[1].Value }
        })
    @($namen | Select-Object -Unique)
}

# Domänencontroller, den Windows gerade nutzt. Zu anderen Domänen kann es weitere Einträge geben.
function Get-GenutzterDc([string]$Domaene) {
    $alle = @(Get-CimInstance -ClassName Win32_NTDomain | Where-Object { "$($_.DomainControllerName)" -match '[A-Za-z0-9]' })
    @(@($alle | Where-Object { $Domaene -and "$($_.DomainName)" -eq ($Domaene -split '\.')[0] }) + @($alle | Where-Object { $_.ClientSiteName }) + $alle)[0]
}

$script:MaxController = 6; $script:MaxProfilserver = 3
# Was dieser Worker erreicht und wie lange der Aufbau einer Verbindung dauert. Ob die Rechte auf der Freigabe reichen, prüft er nicht.
function Read-Verbindung {
    $nicht = @(); $gruende = @(); $domaene = ''; $standort = $null; $plan = @(); $dc = $null
    $computer = Get-CimInstance -ClassName Win32_ComputerSystem; if ($computer.PartOfDomain) { $domaene = "$($computer.Domain)" }
    if ($domaene) {
        try {
            $dc = Get-GenutzterDc $domaene
            if ($dc) {
                $standort = Get-Einfach $dc.ClientSiteName; $ports = @(88, 389); if ($dc.DSGlobalCatalogFlag) { $ports += 3268 }
                $plan += @{ Art = 'Domaene'; Name = "$($dc.DomainControllerName)".Trim('\'); Standort = Get-Einfach $dc.DcSiteName; Ports = $ports; Grund = '' }
            }
            else { $nicht += 'Domaene'; $gruende += 'Domänencontroller: Windows nennt keinen' }
        }
        catch { $nicht += 'Domaene'; $gruende += 'Domänencontroller: ' + (Get-Grund $_) }
    }
    try {
        $c = Get-Controllerliste; $nr = 0
        foreach ($n in $c.Namen) { $nr++; $plan += @{ Art = 'Controller'; Name = $n; Standort = $null; Ports = @($c.Port); Grund = $(if ($nr -gt $script:MaxController) { "Nicht geprüft, höchstens $script:MaxController Delivery Controller" } else { '' }) } }
    }
    catch { $nicht += 'Controller'; $gruende += 'Delivery Controller: ' + (Get-Grund $_) }
    try {
        $nr = 0; $eigene = @(); if ($domaene) { $eigene = @($domaene, @($domaene -split '\.')[0]); if ($dc) { $eigene += "$($dc.DomainName)" } }
        foreach ($n in Get-Profilserver) {
            $grund = ''
            # Unter dem Namen der Domäne antwortet irgendein Domänencontroller, nicht der Server mit den Containern
            if ($eigene -contains $n) { $grund = 'Namensraum der Domäne, der Dateiserver dahinter ist nicht erkennbar' }
            else { $nr++; if ($nr -gt $script:MaxProfilserver) { $grund = "Nicht geprüft, höchstens $script:MaxProfilserver Freigaben" } }
            $plan += @{ Art = 'Profil'; Name = $n; Standort = $null; Ports = @(445); Grund = $grund }
        }
    }
    catch { $nicht += 'Profil'; $gruende += 'Profilfreigabe: ' + (Get-Grund $_) }
    $ziele = @(foreach ($z in $plan) {
            Send-Fortschritt 'Liest'; if ($script:Abbruch) { break }
            $ip = ''; $grund = $z.Grund; if (-not $grund) { $a = Get-Zieladresse $z.Name $domaene; $ip = $a.Ip; $grund = $a.Grund }
            $staende = @()
            if ($ip) {
                try { $staende = @(foreach ($p in $z.Ports) { Get-Portstand $ip $p }) }
                catch { $grund = Get-Grund $_; $staende = @(); if ($grund -match 'Constrained') { throw } }
            }
            [ordered]@{ Art = $z.Art; Name = Get-Systemname $z.Name; Standort = $z.Standort; Grund = $grund; Ports = $staende }
        })
    New-Ergebnis ([ordered]@{ GelesenAm = Get-Einfach (Get-Date); InDomaene = [bool]$domaene; Standort = $standort; Ziele = $ziele }) $ziele.Count $nicht ($gruende -join '. ')
}

# Windows LAPS nimmt seine Einstellungen aus dem ersten Ort, an dem eine steht, und mischt nie. Erst wenn dort überall nichts steht, zählt die alte Fassung.
function Get-LapsStand {
    foreach ($ort in 'HKLM:\SOFTWARE\Microsoft\Policies\LAPS', 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\LAPS', 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\LAPS\Config') {
        if (-not (Test-Path -LiteralPath $ort)) { continue }
        $werte = Get-ItemProperty -LiteralPath $ort
        if (-not $werte -or -not @($werte.PSObject.Properties | Where-Object { $_.Name -notlike 'PS*' }).Count) { continue }
        switch ("$($werte.BackupDirectory)") { '1' { return 'Entra ID' } '2' { return 'Active Directory' } }
        return 'Nicht eingerichtet'
    }
    if ("$(Get-Registrywert 'HKLM:\SOFTWARE\Policies\Microsoft Services\AdmPwd' 'AdmPwdEnabled')" -eq '1') { return 'Alte Fassung' }
    'Nicht eingerichtet'
}

function Get-Druckdienst {
    $d = @(Get-CimInstance -ClassName Win32_Service -Filter "Name='Spooler'")[0]
    if (-not $d) { return 'Fehlt' }
    if ("$($d.State)" -eq 'Running') { return 'Läuft' }
    if ("$($d.StartMode)" -eq 'Disabled') { 'Aus' } else { 'Startet bei Bedarf' }
}

# Wie Windows selbst abgesichert ist. Jeder Teil steht für sich: Fehlt einer, bleiben die anderen gelesen.
function Read-Absicherung {
    $nicht = @(); $gruende = @()
    $daten = [ordered]@{ InDomaene = $null; Domaenencontroller = $null; SmbServer = $null; Smb1Teil = $null; SmbClient = $null; LmStufe = $null; Firewall = $null; Laps = $null; Ldap = $null; Druckdienst = $null }
    $titel = @{ InDomaene = 'Domäne'; Domaenencontroller = 'Art des Servers'; SmbServer = 'SMB-Server'; Smb1Teil = 'Windows-Teil SMB 1'; SmbClient = 'SMB-Client'; LmStufe = 'LAN-Manager-Stufe'; Ldap = 'LDAP'
        Laps = 'LAPS' }
    foreach ($teil in @($daten.Keys)) {
        # Nur auf Domänencontrollern, sonst bleibt es leer und ist keine Lücke
        if ($teil -in 'Ldap', 'Druckdienst' -and $daten.Domaenencontroller -ne $true) { continue }
        # Ist SMB 1 schon im Dienst aus, spielt der Teil von Windows keine Rolle. Die Abfrage dauert einige Sekunden.
        if ($teil -eq 'Smb1Teil' -and $daten.SmbServer -and $daten.SmbServer.Smb1 -eq $false) { continue }
        try {
            $daten[$teil] = switch ($teil) {
                'InDomaene' { [bool](Get-CimInstance -ClassName Win32_ComputerSystem).PartOfDomain }
                'Domaenencontroller' { "$(Get-Registrywert 'HKLM:\SYSTEM\CurrentControlSet\Control\ProductOptions' 'ProductType')" -eq 'LanmanNT' }
                'SmbServer' { $s = Get-SmbServerConfiguration -ErrorAction Stop; if (-not $s) { throw 'Leer' }; [ordered]@{ Smb1 = [bool]$s.EnableSMB1Protocol; Signatur = [bool]$s.RequireSecuritySignature } }
                # Neuere Versionen teilen SMB 1 in Server und Client. Nur der Server nimmt Verbindungen an, der Sammelteil ist auch mit dem Client allein ein.
                'Smb1Teil' { $f = @(Get-CimInstance -ClassName Win32_OptionalFeature -Filter "Name='SMB1Protocol' OR Name='SMB1Protocol-Server'"); if (-not $f.Count) { throw 'Leer' }; $nur = @($f | Where-Object { $_.Name -eq 'SMB1Protocol-Server' }); if ($nur.Count) { $f = $nur }
                    @($f | Where-Object { $_.InstallState -eq 1 }).Count -gt 0 }
                'SmbClient' { $s = Get-SmbClientConfiguration -ErrorAction Stop; if (-not $s) { throw 'Leer' }; [ordered]@{ Signatur = [bool]$s.RequireSecuritySignature } }
                'LmStufe' { Get-Registrywert 'HKLM:\SYSTEM\CurrentControlSet\Control\Lsa' 'LmCompatibilityLevel' }
                # «ActiveStore» ist, was wirklich gilt: Richtlinien und lokale Einstellung zusammen
                'Firewall' { $f = [ordered]@{}; foreach ($p in @(Get-NetFirewallProfile -PolicyStore ActiveStore -ErrorAction Stop)) { $f["$($p.Name)"] = "$($p.Enabled)" -eq 'True' }; if (-not $f.Count) { throw 'KeinProfil' }; $f }
                'Laps' { Get-LapsStand }
                'Ldap' { $ort = 'HKLM:\SYSTEM\CurrentControlSet\Services\NTDS\Parameters'
                    [ordered]@{ Erzwungen = Get-Registrywert $ort 'LDAPServerEnforceIntegrity'; Integritaet = Get-Registrywert $ort 'LDAPServerIntegrity'; Kanalbindung = Get-Registrywert $ort 'LdapEnforceChannelBinding' } }
                'Druckdienst' { Get-Druckdienst }
            }
        }
        catch { $nicht += $teil; $gruende += $(if ($titel[$teil]) { $titel[$teil] } else { $teil }) + ': ' + (Get-Grund $_) }
    }
    New-Ergebnis $daten @($daten.Keys | Where-Object { $null -ne $daten[$_] }).Count $nicht ($gruende -join '. ')
}

function Get-Herausgeber([string]$Text) {
    if ($Text -notmatch '(?i)(?:^|,\s*)CN=(?:"([^"]*)"|([^,]+))') { return '[Name]' }
    Get-Bereinigt "$($Matches[1])$($Matches[2])".Trim()
}

# Nur Namen von Computern bleiben. «hans.beispiel.firma» sieht gleich aus: Ohne Serverzweck zählt nur der eigene Name.
function Get-Zertifikatname([string]$Text, [string[]]$Zwecke) {
    $name = Get-Herausgeber $Text
    if ($name -eq '[Adresse]') { return $name }
    if ($Zwecke -contains '1.3.6.1.5.5.7.3.4') { return '[Person]' }
    if ($name -notmatch '^[A-Za-z0-9*][A-Za-z0-9._*-]*$') { return '[Name]' }
    if ($Zwecke -contains '1.3.6.1.5.5.7.3.1' -or @($name -split '\.')[0] -eq $env:COMPUTERNAME) { return $name }
    '[Name]'
}

# Nur der öffentliche Teil aus dem Speicher des Computers. Der Speicher der Benutzer bleibt unberührt.
function Read-Zertifikate {
    try {
        $liste = @(foreach ($z in @(Get-ChildItem -LiteralPath 'Cert:\LocalMachine\My')) {
                $zwecke = @($z.EnhancedKeyUsageList | ForEach-Object { "$($_.ObjectId)" })
                [ordered]@{ Name = Get-Zertifikatname $z.Subject $zwecke; Herausgeber = Get-Herausgeber $z.Issuer; GueltigBis = Get-Einfach $z.NotAfter; Zwecke = $zwecke; SelbstSigniert = ("$($z.Subject)" -eq "$($z.Issuer)") }
            })
    }
    catch { return New-NichtGelesen (Get-Grund $_) }
    foreach ($z in $liste) { if ($z.SelbstSigniert) { $z.Herausgeber = $z.Name } }
    New-Ergebnis ([ordered]@{ Zertifikate = $liste }) $liste.Count @() ''
}

function Read-TeamsEdge {
    $daten = [ordered]@{}; $nicht = @(); $gruende = @(); $anzahl = 0
    # Neues Teams ist ein Paket pro Benutzer. Ohne Administrator wäre die Liste nicht vollständig.
    try { $daten.Teams = @(Get-AppxPackage -AllUsers -Name MSTeams -ErrorAction Stop | ForEach-Object { "$($_.Version)" } | Sort-Object -Unique); $anzahl += $daten.Teams.Count }
    catch { $nicht += 'Teams'; $gruende += 'Teams: ' + (Get-Grund $_) }
    $pfad = 'HKLM:\SOFTWARE\Policies\Microsoft\Edge'; $edge = [ordered]@{}
    try {
        if (Test-Path -LiteralPath $pfad) {
            $w = Get-ItemProperty -LiteralPath $pfad
            foreach ($n in 'StartupBoostEnabled', 'BackgroundModeEnabled') { if ($null -ne $w.$n) { $edge[$n] = Get-Einfach $w.$n } }
        }
        $daten.EdgeRichtlinien = $edge; $anzahl += $edge.Count
    }
    catch { $nicht += 'EdgeRichtlinien'; $gruende += 'Edge: ' + (Get-Grund $_) }
    if ($daten.Count -eq 0) { return New-NichtGelesen ($gruende -join '. ') }
    New-Ergebnis $daten $anzahl $nicht ($gruende -join '. ')
}

# Dateiname eines Befehls, ohne Pfad und Parameter. Parameter enthalten Namen und Kennwörter: Was nicht eindeutig ein Pfad ist, bleibt weg.
function Get-Befehlsdatei([string]$Befehl) {
    $endung = '\.(?:exe|com|cmd|bat|vbs|js|ps1|dll)'; $wort = '[^\s\\/:*?"<>|,]+'
    $ordner = '(?:[A-Za-z]:|%\w+%|\\)(?:\\[^\\/:*?"<>|]+)*?\\'
    $datei = ''
    if ($Befehl -match "(?i)^\s*`"((?:$ordner[^\\/:*?`"<>|]+|$wort)$endung)`"") { $datei = $Matches[1] }
    elseif ($Befehl -match "(?i)^\s*((?:$ordner)?$wort$endung)(?=[\s,]|$)") { $datei = $Matches[1] }
    # Eine Endung mitten im Text heisst: Dahinter begannen schon die Parameter
    if (-not $datei -or $datei -match "(?i)$endung[\s,]") { return 'nicht erkannt' }
    Get-Dateiname $datei
}

function Read-Ballast {
    $daten = [ordered]@{}; $nicht = @(); $gruende = @(); $anzahl = 0
    try {
        $dienste = [ordered]@{}
        foreach ($d in @(Get-CimInstance -ClassName Win32_Service)) {
            # Dienste pro Benutzer tragen einen Sitzungsanhang und kommen mehrfach vor
            $name = Get-Bereinigt ("$($d.Name)" -replace '_[0-9a-f]{4,}$', '')
            if (-not $dienste[$name]) { $dienste[$name] = [ordered]@{ Name = $name; Start = "$($d.StartMode)"; Laeuft = $false } }
            if ("$($d.State)" -eq 'Running') { $dienste[$name].Laeuft = $true }
        }
        $daten.Dienste = @($dienste.Values); $anzahl += $dienste.Count
    }
    catch { $nicht += 'Dienste'; $gruende += 'Dienste: ' + (Get-Grund $_) }
    # Eigene Aufgaben ausserhalb von «\Microsoft\» nennen oft Personen und Firmen und werden nicht gelesen
    try {
        $daten.Aufgaben = @(Get-ScheduledTask -TaskPath '\Microsoft\*' -ErrorAction Stop | Where-Object { "$($_.State)" -ne 'Disabled' } | ForEach-Object { Get-Bereinigt "$($_.TaskName)" } | Sort-Object -Unique)
        $anzahl += $daten.Aufgaben.Count
    }
    catch { $nicht += 'Aufgaben'; $gruende += 'Aufgaben: ' + (Get-Grund $_) }
    try {
        $autostarts = @(foreach ($pfad in 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run') {
                if (-not (Test-Path -LiteralPath $pfad)) { continue }
                $w = Get-ItemProperty -LiteralPath $pfad
                if (-not $w) { continue }
                foreach ($p in $w.PSObject.Properties) {
                    if ($script:Verwaltungsfelder -notcontains $p.Name) { [ordered]@{ Name = Get-Bereinigt $p.Name; Datei = Get-Befehlsdatei "$($p.Value)" } }
                }
            })
        $daten.Autostarts = $autostarts; $anzahl += $autostarts.Count
    }
    catch { $nicht += 'Autostarts'; $gruende += 'Autostart: ' + (Get-Grund $_) }
    if ($daten.Count -eq 0) { return New-NichtGelesen ($gruende -join '. ') }
    New-Ergebnis $daten $anzahl $nicht ($gruende -join '. ')
}

# =====================================================================
# Lesen: Ereignisse
# =====================================================================

$script:LogDefender = 'Microsoft-Windows-Windows Defender/Operational'
$script:LogFSLogix = 'Microsoft-FSLogix-Apps/Operational'
$script:Protokolle = 'Application', 'System', $script:LogDefender, $script:LogFSLogix
$script:MaxProQuelle = 5000
$script:MaxWeitere = 20000
$script:MaxZeitpunkte = 20
$script:MaxLaeufe = 250

# Feste Liste. «Art» bestimmt, welche Felder übernommen werden. «Zahl» heisst: nur zählen.
# Einstellungen aus Gruppenrichtlinien melden sich je Bereich unter einer eigenen Quelle. Namen laut Microsoft.
$script:Einstellungsquellen = @('Environment', 'Local Users and Groups', 'Device Settings', 'Network Options', 'Drive Maps', 'Folders', 'Network Shares', 'Files', 'Data Sources', 'Ini Files', 'Services', 'Folder Options',
    'Scheduled Tasks', 'Registry', 'Applications', 'Printers', 'Shortcuts', 'Internet Settings', 'Start Menu Settings', 'Regional Options', 'Power Options' | ForEach-Object { "Group Policy $_" })
$script:Ereignisliste = @(
    @{ Quelle = 'Application Error'; Protokoll = 'Application'; Ids = @(1000); Art = 'Absturz' }
    @{ Quelle = 'Windows Error Reporting'; Protokoll = 'Application'; Ids = @(1001); Art = 'Zahl' }
    @{ Quelle = '.NET Runtime'; Protokoll = 'Application'; Ids = @(1026); Art = 'DotNet' }
    @{ Quelle = 'Outlook'; Protokoll = 'Application'; Ids = @(45, 59); Art = 'Addin' }
    @{ Quelle = 'Outlook'; Protokoll = 'Application'; Ids = @(63); Art = 'Zahl'; NurFehler = $true }
    @{ Quelle = 'Microsoft Office 16'; Protokoll = 'Application'; Ids = @(63); Art = 'Zahl'; NurFehler = $true }
    @{ Quelle = 'Microsoft-Windows-User Profiles Service'; Protokoll = 'Application'; Ids = @(1511, 1530, 1542); Art = 'Profil' }
    # Eine Abfrage für alle Bereiche: Windows erlaubt in einer Abfrage nicht beliebig viele Quellen, und 21 Abfragen dauern über das Netz lange
    @{ Quelle = 'Group Policy Registry'; Quellen = $script:Einstellungsquellen; Protokoll = 'Application'; Ids = @(4098, 8192, 8194); Art = 'Einstellung' }
    @{ Quelle = 'Citrix Desktop Service'; Protokoll = 'Application'; Ids = @(1001, 1002, 1017, 1022); Art = 'Zahl' }
    @{ Quelle = 'Microsoft-Windows-Kernel-Power'; Protokoll = 'System'; Ids = @(41); Art = 'Neustart' }
    @{ Quelle = 'EventLog'; Protokoll = 'System'; Ids = @(6008); Art = 'Zahl' }
    # Starts des Systems: Damit erkennt die App, was kurz nach einem Start geschah
    @{ Quelle = 'EventLog'; Protokoll = 'System'; Ids = @(6005); Art = 'Zahl' }
    @{ Quelle = 'Microsoft-Windows-WER-SystemErrorReporting'; Protokoll = 'System'; Ids = @(1001); Art = 'Bluescreen' }
    @{ Quelle = 'Service Control Manager'; Protokoll = 'System'; Ids = @(7000, 7001, 7009, 7011, 7022, 7031, 7034); Art = 'Dienst' }
    @{ Quelle = 'Microsoft-Windows-Resource-Exhaustion-Detector'; Protokoll = 'System'; Ids = @(2004); Art = 'Speicher' }
    @{ Quelle = 'Microsoft-Windows-GroupPolicy'; Protokoll = 'System'; Ids = @(1058, 1129); Art = 'Richtlinie' }
    @{ Quelle = 'NETLOGON'; Protokoll = 'System'; Ids = @(5719); Art = 'Netlogon' }
    @{ Quelle = 'disk'; Protokoll = 'System'; Ids = @(153); Art = 'Datentraeger' }
    @{ Quelle = 'Ntfs'; Protokoll = 'System'; Ids = @(55); Art = 'Dateisystem' }
    @{ Quelle = 'Microsoft-Windows-Ntfs'; Protokoll = 'System'; Ids = @(55); Art = 'Dateisystem' }
    @{ Quelle = 'Microsoft-Windows-Windows Defender'; Protokoll = $script:LogDefender; Ids = @(1008, 1116, 1117, 1118, 1119, 2001, 2003, 3002, 5001, 5007, 5008, 5010, 5012, 5013); Art = 'Defender' }
    @{ Quelle = 'Microsoft-FSLogix-Apps'; Protokoll = $script:LogFSLogix; Ids = @(26); Art = 'FSLogix' }
)

# Meldet den laufenden Schritt. Fenster und Textmodus setzen $script:Melder.
# Antwortet der Melder mit $true, bricht der Lauf nach diesem Schritt ab.
$script:Melder = $null; $script:Abbruch = $false; $script:Bereich = ''
function Send-Fortschritt([string]$Text, $Ergebnis) {
    if ($script:Melder -and (& $script:Melder $script:Bereich $Text $Ergebnis) -eq $true) { $script:Abbruch = $true }
}

function Get-Stufe($Level) {
    switch ([int]$Level) { 1 { 'Kritisch' } 2 { 'Fehler' } 3 { 'Warnung' } default { 'Information' } }
}

# Ohne lesbaren ältesten Eintrag gilt ein Protokoll als nicht lesbar:
# Windows meldet fehlende Rechte teils als «keine Ereignisse».
# Das erste Ereignis einer Abfrage. Kann Windows dessen Text nicht darstellen, kommt es trotzdem: Der Text wird nie gebraucht.
function Get-ErstesEreignis([hashtable]$Abfrage) {
    $fehler = @(); $e = @(Get-WinEvent @Abfrage -MaxEvents 1 -ErrorAction SilentlyContinue -ErrorVariable fehler)
    if ($e.Count) { return $e[0] }
    foreach ($f in $fehler) { if ("$($f.FullyQualifiedErrorId)" -notmatch 'NoEventMessage') { throw $f } }
    $null
}

function Get-Protokollstand([string]$Name, [hashtable]$Ziel) {
    $r = @{ Name = $Name; Lesbar = $false; Grund = ''; Aeltester = $null }
    try { $l = Get-WinEvent @Ziel -ListLog $Name }
    catch { $r.Grund = Get-Grund $_; return $r }
    if ($l.IsEnabled -eq $false) { $r.Grund = 'Protokoll ist ausgeschaltet'; return $r }
    try { $r.Aeltester = (Get-ErstesEreignis ($Ziel + @{ LogName = $Name; Oldest = $true })).TimeCreated; $r.Lesbar = $true }
    catch {
        if ("$($_.FullyQualifiedErrorId)" -notmatch 'NoMatchingEventsFound') { $r.Grund = Get-Grund $_ }
        elseif ($l.RecordCount -eq 0) { $r.Lesbar = $true }
        else { $r.Grund = 'Einträge nicht lesbar, vermutlich fehlt ein Recht' }
    }
    $r
}

# So viele der gewählten Tage deckt das Protokoll ab. Leer ohne Einträge.
function Get-TageGelesen($Stand, [int]$Tage, $SeitStart) {
    if (-not $Stand.Aeltester) { return $null }
    $jetzt = Get-Date; $ab = $jetzt.AddDays(-1 * $Tage)
    foreach ($z in $Stand.Aeltester, $SeitStart) { if ($z -and $z -gt $ab) { $ab = $z } }
    [int](($jetzt - $ab).TotalDays * 10) / 10
}

function Get-LetzterStart([hashtable]$Ziel) {
    try {
        if ($Ziel.Count -eq 0) { return (Get-CimInstance -ClassName Win32_OperatingSystem).LastBootUpTime }
        # 6005: Der Ereignisprotokolldienst wurde gestartet, also kurz nach dem Start des Systems
        (Get-ErstesEreignis ($Ziel + @{ LogName = 'System'; FilterXPath = "*[System[Provider[@Name='EventLog'] and EventID=6005]]" })).TimeCreated
    }
    catch { $null }
}

# Ein Worker ohne dauerhafte Festplatte beginnt nach jedem Start wieder mit den Protokollen seines Abbilds. Deren alte Einträge
# sagen nichts über die Tage dazwischen. Erkannt wird das daran, dass der letzte Eintrag vor dem Start den Namen eines anderen
# Computers trägt, auch wenn das Abbild erst am Vorabend erneuert wurde. Mit demselben Namen war das System nur ausgeschaltet: Dann
# zählt alles. Ist ein Name nicht lesbar, entscheidet, ob «System» am Tag vor dem Start einen Eintrag hat. Ohne gilt es als Abbild:
# lieber zu kurz als zu lang ausgewiesen.
function Get-StartNachLuecke($Start, $System, [int]$Tage, [hashtable]$Ziel) {
    $jetzt = Get-Date
    if (-not $Start -or $Start -lt $jetzt.AddDays(-1 * $Tage) -or -not $System.Lesbar -or -not $System.Aeltester -or $System.Aeltester -ge $Start) { return $null }
    # Die ersten Einträge eines Starts entstehen kurz vor dem gemeldeten Zeitpunkt
    $bis = [long]($jetzt - $Start).TotalMilliseconds + 600000; $von = $bis + 86400000
    $gleich = Test-GleicherName $bis $Ziel
    if ($null -ne $gleich) { if ($gleich) { return $null } else { return $Start } }
    try { $null = Get-ErstesEreignis ($Ziel + @{ LogName = 'System'; FilterXPath = "*[System[TimeCreated[timediff(@SystemTime) >= $bis and timediff(@SystemTime) <= $von]]]" }); $null }
    catch { if ("$($_.FullyQualifiedErrorId)" -match 'NoMatchingEventsFound') { $Start } else { $null } }
}

# Trägt das letzte Ereignis vor dem Start denselben Computernamen wie das neuste? Leer, wenn einer nicht lesbar ist. Die Namen werden nur verglichen.
function Test-GleicherName([long]$Bis, [hashtable]$Ziel) {
    try {
        $alt = "$((Get-ErstesEreignis ($Ziel + @{ LogName = 'System'; FilterXPath = "*[System[TimeCreated[timediff(@SystemTime) >= $Bis]]]" })).MachineName)"
        $neu = "$((Get-ErstesEreignis ($Ziel + @{ LogName = 'System' })).MachineName)"
        if ($alt -and $neu) { (Get-Systemname $alt) -eq (Get-Systemname $neu) } else { $null }
    }
    catch { $null }
}

function Get-Feld($Ereignis, [int]$Nr) {
    $p = @($Ereignis.Properties)
    if ($Nr -lt $p.Count) { return $p[$Nr].Value }
    $null
}

# Windows beschreibt zu jeder Quelle die Felder ihrer Ereignisse. Über den Namen findet sich das Feld in jeder Fassung.
$script:Feldnummern = @{}; $script:Feldziel = @{}
function Get-Feldnummern([string]$Quelle, [hashtable]$Ziel) {
    $r = @{}
    try {
        foreach ($e in @((Get-WinEvent @Ziel -ListProvider $Quelle).Events)) {
            $namen = @{}; $nr = 0
            foreach ($t in @([regex]::Matches("$($e.Template)", '<data name="([^"]+)"'))) { $namen[$t.Groups[1].Value] = $nr; $nr++ }
            $r["$($e.Id)|$($e.Version)"] = $namen
        }
    }
    catch { $r = @{} }
    $r
}
# Leer, wenn Windows das Feld nicht kennt
function Get-Feldwert($Ereignis, [string]$Name) {
    $q = "$($Ereignis.ProviderName)"
    if (-not $script:Feldnummern.ContainsKey($q)) { $script:Feldnummern[$q] = Get-Feldnummern $q $script:Feldziel }
    $namen = $script:Feldnummern[$q]["$($Ereignis.Id)|$($Ereignis.Version)"]
    if ($namen -and $namen.ContainsKey($Name)) { return Get-Feld $Ereignis $namen[$Name] }
    $null
}

function Get-Dienstfehler($Wert) { if ("$Wert" -match '^%%(\d{1,5})$') { return $Matches[1] }; '' }

# Der Name der Stufe steht in der Sprache von Windows. In anderen Sprachen als Deutsch und Englisch hilft die Nummer.
# Microsoft dokumentiert die 4 einmal als «High» und einmal als «Severe»: Sie gilt als «hoch», also mindestens so schwer.
function Get-Fundstufe([string]$Name, [string]$Nummer) {
    switch -Regex ($Name) { '^(Low|Niedrig)$' { return 'niedrig' } '^(Moderate|Mittel)$' { return 'mittel' } '^(High|Hoch)$' { return 'hoch' } '^(Severe|Schwerwiegend)$' { return 'schwerwiegend' } }
    switch ($Nummer) { '1' { return 'niedrig' } '2' { return 'mittel' } '3' { return 'hoch' } '4' { return 'hoch' } '5' { return 'schwerwiegend' } }
    ''
}
# Nummern laut Microsoft, Klasse MSFT_MpPreference
function Get-Fundaktion([string]$Nummer) {
    switch ($Nummer) { '1' { 'Bereinigen' } '2' { 'Quarantäne' } '3' { 'Entfernen' } '6' { 'Zulassen' } '9' { 'keine' } '10' { 'Blockieren' } default { 'andere' } }
}

function Get-Versionsnummer($Wert) { if ("$Wert" -replace ',\s*', '.' -match '^\d+(\.\d+){0,3}') { return $Matches[0] }; '' }

# Teilt den Grund ein, aus dem Outlook ein Add-in abgeschaltet hat. Der Text selbst wird nicht übernommen.
function Get-Abschaltgrund([string]$Text) {
    if ($Text -notmatch '(?im)^[^:\r\n]*(Reason|Grund)[^:\r\n]*:\s*([^\r\n]+)') { return 'nicht eingeordnet' }
    $t = $Matches[2]
    if ($t -match '(?i)crash|absturz|abgestürzt') { return 'Absturz' }
    if ($t -match '(?i)slow|langsam') { return 'langsam' }
    'nicht eingeordnet'
}

# Datei und Ladezeit eines Add-ins. Outlook schreibt die Bezeichnungen in seiner Sprache, deshalb entscheidet der Wert.
function Get-Addinangaben([string]$Text) {
    $a = @{ Pfad = ''; Ms = 0 }
    foreach ($zeile in $Text -split '\r?\n') {
        if ($zeile -match '(?i)^\s*Name\s*:') { continue }
        if ($zeile -match '(?i)\([^)]*mil+i[^)]*\)\s*:\s*(\d{1,9})\s*$' -or $zeile -match '(?i)^\s*(?:Boot Time|Time Taken)[^:]*:\s*(\d{1,9})') { $a.Ms = [int]$Matches[1]; continue }
        if ($zeile -notmatch '^[^:]{1,60}:\s*(.+?)\s*$') { continue }
        $wert = $Matches[1] -replace '"', '' -replace '\|vstolocal$', ''
        if (-not $a.Pfad -and $wert -match '(?i)^(?:[a-z]:\\|\\\\|%\w+%\\|file:/)|\.(?:dll|exe|ocx|vsto|manifest)$') { $a.Pfad = $wert }
    }
    $a
}

# Liefert zu einem Ereignis eine oder mehrere Zeilen mit bereinigten Feldern. Freitext wird nie übernommen.
function Get-Zeilen($Ereignis, [string]$Art) {
    $z = @{ Programm = ''; Modul = ''; Code = ''; Textklasse = ''; Ms = 0; ProgrammVersion = ''; ModulVersion = ''; Name = ''; Datei = ''; Grund = ''; Pfad = ''; Einstufung = '' }
    switch ($Art) {
        'Absturz' {
            $z.Programm = Get-Dateiname (Get-Feld $Ereignis 0); $z.Modul = Get-Dateiname (Get-Feld $Ereignis 3)
            $z.ProgrammVersion = Get-Versionsnummer (Get-Feld $Ereignis 1); $z.ModulVersion = Get-Versionsnummer (Get-Feld $Ereignis 4)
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
            # 7001 nennt zuerst den Dienst, auf den gewartet wird
            if ($Ereignis.Id -eq 7000) { $z.Code = Get-Dienstfehler (Get-Feld $Ereignis 1) }
            if ($Ereignis.Id -eq 7001) { $z.Name = (Get-Bereinigt "$(Get-Feld $Ereignis 1)") -replace '_[0-9a-f]{4,}$', ''; $z.Code = Get-Dienstfehler (Get-Feld $Ereignis 2) }
        }
        'Neustart' {
            $code = Get-Feldwert $Ereignis 'BugcheckCode'; $knopf = Get-Feldwert $Ereignis 'PowerButtonTimestamp'
            if ($null -ne $code) {
                if ($code -ne 0) { $z.Grund = 'Bluescreen'; $z.Code = '0x{0:X8}' -f $code }
                elseif ($knopf) { $z.Grund = 'Einschaltknopf' }
                else { $z.Grund = 'keine Angabe' }
            }
        }
        'Richtlinie' {
            $code = Get-Feldwert $Ereignis 'ErrorCode'
            if ("$code" -match '^\d+$') { $z.Code = "$code" }
            if ($Ereignis.Id -eq 1058 -and $z.Code) { $z.Grund = 'Benutzer'; if ("$($Ereignis.UserId)" -eq 'S-1-5-18') { $z.Grund = 'Computer' } }
        }
        'Einstellung' {
            # Das zweite Feld ist der Name der Einstellung. Er kann ein Laufwerk, ein Pfad oder ein Konto sein und bleibt weg.
            $z.Programm = "$($Ereignis.ProviderName)" -replace '^Group Policy ', ''
            # 8192 und 8194 zählen nur, ihre Felder stehen an anderer Stelle
            if ($Ereignis.Id -ne 4098) { return $z }
            switch -Regex ("$(Get-Feld $Ereignis 0)") { '^comp' { $z.Grund = 'Computer' } '^(user|benutzer)' { $z.Grund = 'Benutzer' } }
            if ("$(Get-Feld $Ereignis 2)" -match '^(.+?)\s*\{[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}\}$') { $z.Name = Get-Bereinigt $Matches[1] }
            if ("$(Get-Feld $Ereignis 3)" -match '^0x([0-9a-fA-F]{8})\b') { $z.Code = '0x' + $Matches[1].ToUpper() }
        }
        'Speicher' { $z.Name = @(foreach ($nr in 1..3) { Get-Dateiname (Get-Feldwert $Ereignis "Process_${nr}_Name") }) -ne '' -join ', ' }
        'Profil' {
            if ($Ereignis.Id -eq 1530) {
                # Der Text nennt auch SID und Pfad. Übernommen wird nur der Dateiname in der Klammer.
                $dateien = @([regex]::Matches("$(Get-Feldwert $Ereignis 'Detail')", '\((\\Device\\[^\r\n]+?\.\w{2,4})\)') | ForEach-Object { Get-Dateiname $_.Groups[1].Value })
                $z.Name = @($dateien | Sort-Object -Unique | Select-Object -First 3) -join ', '
            }
        }
        'Datentraeger' { if ("$(Get-Feld $Ereignis 0)" -match 'Harddisk(\d{1,4})\\') { $z.Name = "Datenträger $($Matches[1])" } }
        'Dateisystem' { if ("$(Get-Feldwert $Ereignis 'DriveName')" -match '^[A-Za-z]:$') { $z.Name = $Matches[0].ToUpper() } }
        'Defender' {
            if ("$(Get-Feldwert $Ereignis 'Error Code')" -match '^0x([0-9a-fA-F]{8})$' -and $Matches[1] -ne '00000000') { $z.Code = '0x' + $Matches[1].ToUpper() }
            switch ($Ereignis.Id) {
                2001 { $z.Grund = 'Signaturen' }
                2003 { $z.Grund = 'Engine' }
                3002 { if ("$(Get-Feldwert $Ereignis 'Feature Name')" -match '^[\w ,-]{1,60}$') { $z.Name = Get-Bereinigt $Matches[0] } }
                5013 {
                    # «Schlüssel\Name = Wert». Ausschlüsse, geschützte Ordner und erlaubte Programme tragen einen Pfad im Namen.
                    $wert = "$(Get-Feldwert $Ereignis 'Value')"
                    if ($wert -match '(?i)exclusion') { $z.Name = 'Ausschluss' }
                    elseif ($wert -match '^HK[^=:%]*[^=:%\\]\\(\w+)\s*=' -and $wert -notmatch '(?i)folders\\|applications\\|^[^=]*\\\\') { $z.Name = $Matches[1] }
                }
                { $_ -in 1008, 1116, 1117, 1118, 1119 } {
                    # So benennt Microsoft einen Fund: «Art:Plattform/Familie». Alles andere könnte ein Pfad sein.
                    if ("$(Get-Feldwert $Ereignis 'Threat Name')" -match '^[A-Za-z]{3,}:\w+/[\w.!@&#-]+$') { $z.Name = $Matches[0] }
                    $z.Einstufung = Get-Fundstufe "$(Get-Feldwert $Ereignis 'Severity Name')" "$(Get-Feldwert $Ereignis 'Severity ID')"
                    if ($Ereignis.Id -ne 1116) {
                        $aktion = Get-Feldwert $Ereignis 'Action ID'; if ($null -eq $aktion) { $aktion = Get-Feldwert $Ereignis 'Cleaning Action Index' }
                        if ($null -ne $aktion) { $z.Grund = Get-Fundaktion "$aktion" }
                    }
                }
            }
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
            $abschnitte = @("$(Get-Feld $Ereignis 0)" -split '(?im)^\s*ProgID\s*:'); $teile = @($abschnitte | Select-Object -Skip 1)
            if ($teile.Count -eq 0) { $z.Textklasse = 'nicht erkannt'; return $z }
            # Bei 45 steht der Name vor dem ProgID, bei 59 danach
            $namensmuster = '(?im)^\s*Name\s*:\s*([^\r\n]+)'; $davor = $abschnitte[0] -match $namensmuster; $nr = -1
            foreach ($teil in $teile) {
                $nr++; $name = ''; $grund = ''
                $beiName = $teil; if ($davor) { $beiName = $abschnitte[$nr] }
                if ($beiName -match $namensmuster) { $name = Get-Bereinigt $Matches[1].Trim() }
                # Bei 45 folgt schon der Name des nächsten Add-ins
                $eigen = $teil; if ($davor) { $eigen = @($teil -split '(?im)^\s*Name\s*:')[0] }
                $angaben = Get-Addinangaben $eigen; $pfad = $angaben.Pfad
                if ($Ereignis.Id -eq 59) { $grund = Get-Abschaltgrund $teil }
                @{ Programm = (Get-Bereinigt ($teil -replace '(?s)[\r\n].*$', '').Trim()); Modul = ''; Code = ''; Textklasse = ''; Ms = $angaben.Ms
                    ProgrammVersion = ''; ModulVersion = ''; Name = $name; Datei = Get-Dateiname $pfad; Grund = $grund; Pfad = $pfad; Einstufung = '' }
            }
            return
        }
    }
    $z
}

# Version und Hersteller der Dateien von Add-ins. Nur auf Laufwerken des gelesenen Systems, nie auf Freigaben.
# Der Pfad kann einen Benutzernamen enthalten und bleibt deshalb im Speicher.
function Get-Addindateien([string[]]$Pfade) {
    $gesehen = @{}
    foreach ($p in $Pfade) {
        $a = [ordered]@{ Datei = Get-Dateiname $p; Version = ''; Hersteller = '' }
        try { $i = (Get-Item -LiteralPath $p).VersionInfo; $a.Version = Get-Versionsnummer $i.FileVersion; $a.Hersteller = Get-Bereinigt "$($i.CompanyName)".Trim() }
        catch { $a.Version = ''; $a.Hersteller = '' }
        $k = "$($a.Datei)|$($a.Version)|$($a.Hersteller)"
        if (-not $gesehen[$k]) { $gesehen[$k] = 1; $a }
    }
}

# Liest ein Protokoll und ruft pro Ereignis $Aktion auf. Liefert Anzahl und Grund einer Lücke.
# Was vor $Seit liegt, stammt aus dem Abbild und zählt nur unter «Vorher»: Sonst käme es auf jedem Worker nochmals vor.
function Read-Protokoll([hashtable]$Ziel, [string]$Protokoll, [string]$Bedingung, [int]$Tage, [int]$Max, $Seit, [scriptblock]$Aktion, [hashtable]$SchonGezaehlt = @{}) {
    $r = @{ Anzahl = 0; Grund = ''; Leer = $false; Vorher = 0; Unlesbar = 0 }; $fehler = @(); $gelesen = 0
    $xpath = "*[System[$Bedingung and TimeCreated[timediff(@SystemTime) <= $([long]$Tage * 86400000)]]]"
    # Die ersten Einträge eines Starts entstehen kurz vor dem gemeldeten Zeitpunkt
    $grenze = $null; if ($Seit) { $grenze = $Seit.AddDays(-10 / 1440) }
    try {
        # Ein einzelnes Ereignis, das Windows nicht darstellen kann, darf das Lesen nicht beenden
        Get-WinEvent @Ziel -LogName $Protokoll -FilterXPath $xpath -MaxEvents $Max -ErrorAction SilentlyContinue -ErrorVariable fehler | ForEach-Object {
            $gelesen++
            # Das Fenster bleibt auch bei Tausenden Einträgen bedienbar
            if ($gelesen % 200 -eq 0) { Send-Fortschritt "Zählt Einträge in «$Protokoll»" }
            if ($grenze -and $_.TimeCreated -lt $grenze) { if (-not $SchonGezaehlt["$($_.ProviderName)|$($_.Id)"]) { $r.Vorher++ } }
            else {
                $r.Anzahl++
                try { & $Aktion $_ } catch { $r.Unlesbar++ }
            }
        }
    }
    catch { $fehler = @($_) }
    # Fehlt nur der Text eines Ereignisses, kommt es trotzdem mit allen Feldern
    foreach ($f in $fehler) {
        $id = "$($f.FullyQualifiedErrorId)"
        if ($id -match 'NoEventMessage') { continue }
        if ($id -match 'NoMatchingEventsFound') { $r.Leer = $true } elseif (-not $r.Grund) { $r.Grund = Get-Grund $f }
    }
    if (-not $r.Grund -and $gelesen -ge $Max) { $r.Grund = "Abgeschnitten nach $Max Einträgen" }
    if (-not $r.Grund -and $r.Unlesbar) { $r.Grund = "$($r.Unlesbar) von $($r.Anzahl) Ereignissen nicht verständlich" }
    $r
}

# Bei der Umstellung auf Winterzeit kommt eine Stunde zweimal vor. Zeiten darin lassen sich nicht vergleichen.
function Get-DoppelteStunden([datetime]$Von, [datetime]$Bis) {
    $u = $Von.ToUniversalTime(); $ende = $Bis.ToUniversalTime(); $davor = ''
    while ($u -le $ende) {
        $stunde = $u.ToLocalTime().ToString('yyyy-MM-ddTHH', $script:Fest); if ($stunde -eq $davor) { "${stunde}:00:00" }
        $davor = $stunde; $u = $u.AddDays(1 / 24)
    }
}

# Wann der Computer seine Richtlinien im Hintergrund aktualisiert hat. Davor lässt sich nichts vergleichen: «AeltesterEintrag».
function Read-Richtlinienlaeufe([hashtable]$Ziel, [int]$Tage, $Seit) {
    $l = [ordered]@{ Gelesen = $false; Grund = ''; AeltesterEintrag = $null; Zeitpunkte = @() }
    $s = Get-Protokollstand $script:LogGpo $Ziel
    if (-not $s.Lesbar) { $l.Grund = $s.Grund; return $l }
    $zeiten = @{ Liste = @() }
    $r = Read-Protokoll $Ziel $script:LogGpo "Provider[@Name='Microsoft-Windows-GroupPolicy'] and (EventID=4006)" $Tage $script:MaxLaeufe $Seit { param($e) $zeiten.Liste += $e.TimeCreated }
    $abgeschnitten = $r.Grund -like 'Abgeschnitten*'
    if ($r.Grund -and -not $abgeschnitten) { $l.Grund = $r.Grund; return $l }
    $liste = @($zeiten.Liste | Sort-Object -Descending)
    $ab = $s.Aeltester; if ($Seit -and $ab -lt $Seit) { $ab = $Seit }
    if ($abgeschnitten -and $liste.Count) { $ab = $liste[-1] }
    $l.Gelesen = $true; $l.AeltesterEintrag = Get-Einfach $ab; $l.Zeitpunkte = @($liste | ForEach-Object { Get-Einfach $_ })
    $l
}

# Je Stunde der Ortszeit. So zählt die App ein Ereignis, das an mehreren Abenden gelesen wird, nur einmal.
function Add-Stunde($Gruppe, [datetime]$Zeit) { $Gruppe.JeStunde[$Zeit.ToString('yyyy-MM-ddTHH', $script:Fest)] += 1 }

function Read-Ereignis([int]$Tage, [string]$Computer) {
    $ziel = @{}
    if ($Computer) {
        $ziel = @{ ComputerName = $Computer }
        $netz = Get-Netzfehler $Computer 'Worker'; if ($netz) { return New-NichtGelesen $netz }
    }
    $script:Feldnummern = @{}; $script:Feldziel = $ziel
    $jetzt = Get-Date; $von = $jetzt.AddDays(-1 * $Tage)
    $luecken = @(); $quellen = @(); $staende = [ordered]@{}; $gruppen = [ordered]@{}; $benutzer = @{}; $weitere = [ordered]@{}; $anzahl = 0; $pfade = @{}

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
    $lesbar = @($staende.Values | Where-Object { $_.Lesbar })
    if (-not $lesbar) { return New-NichtGelesen ($luecken -join '. ') }
    # Ein Worker kann als Name und als Adresse in der Liste stehen. Das neuste Ereignis nennt seinen Namen, ältere evtl. noch den des Images.
    $heisst = ''
    if ($Computer) { try { $heisst = Get-Systemname (Get-ErstesEreignis ($ziel + @{ LogName = $lesbar[0].Name })).MachineName } catch { $heisst = '' } }

    $start = Get-LetzterStart $ziel; $seit = Get-StartNachLuecke $start $staende['System'] $Tage $ziel; $vorher = @{}

    foreach ($q in $script:Ereignisliste) {
        if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
        $namen = @($q.Quelle); $anzeige = $q.Quelle; $fremd = @{ Anzahl = 0 }
        if ($q.Quellen) { $namen = $q.Quellen; $anzeige = 'Einstellungen aus Gruppenrichtlinien' }
        $eintraege = @(foreach ($n in $namen) { [ordered]@{ Quelle = $n; Protokoll = $q.Protokoll; Ids = $q.Ids; Gelesen = $true; Grund = '' } })
        $quellen += $eintraege
        if (-not $staende[$q.Protokoll].Lesbar) { foreach ($eintrag in $eintraege) { $eintrag.Gelesen = $false; $eintrag.Grund = $staende[$q.Protokoll].Grund }; continue }
        Send-Fortschritt "Liest «$anzeige»"

        $bedingung = "Provider[@Name='$($q.Quelle)'] and (" + (@($q.Ids | ForEach-Object { "EventID=$_" }) -join ' or ') + ')'
        if ($q.Quellen) { $bedingung = '(' + (@($q.Ids | ForEach-Object { "EventID=$_" }) -join ' or ') + ')' }
        if ($q.NurFehler) { $bedingung += ' and Level=2' }
        $r = Read-Protokoll $ziel $q.Protokoll $bedingung $Tage $script:MaxProQuelle $seit {
            param($e)
            $quelle = $q.Quelle
            if ($q.Quellen) { $quelle = "$($e.ProviderName)"; if ($q.Quellen -notcontains $quelle) { $fremd.Anzahl++; return } }
            $stufe = Get-Stufe $e.Level
            foreach ($z in @(Get-Zeilen $e $q.Art)) {
                $k = ($quelle, $e.Id, $stufe, $z.Programm, $z.Modul, $z.Code, $z.Textklasse, $z.ProgrammVersion, $z.ModulVersion, $z.Datei, $z.Grund, $z.Einstufung) -join '|'
                # Der Name eines Add-ins hängt schon am Programm
                if ($q.Art -ne 'Addin') { $k += "|$($z.Name)" }
                if (-not $gruppen[$k]) {
                    $gruppen[$k] = [ordered]@{ Quelle = $quelle; Id = [int]$e.Id; Protokoll = $q.Protokoll; Stufe = $stufe; Programm = $z.Programm; Modul = $z.Modul
                        Code = $z.Code; Textklasse = $z.Textklasse; Anzahl = 0; AnzahlBenutzer = 0; MaxMillisekunden = 0; Erste = $e.TimeCreated; Letzte = $e.TimeCreated
                        ProgrammVersion = $z.ProgrammVersion; ModulVersion = $z.ModulVersion; Name = $z.Name; Datei = $z.Datei; Grund = $z.Grund; Einstufung = $z.Einstufung; Zeitpunkte = @(); JeStunde = @{} }
                    $benutzer[$k] = @{}
                }
                $g = $gruppen[$k]; $g.Anzahl++; Add-Stunde $g $e.TimeCreated
                if ($e.TimeCreated -lt $g.Erste) { $g.Erste = $e.TimeCreated }
                if ($e.TimeCreated -gt $g.Letzte) { $g.Letzte = $e.TimeCreated }
                if ($g.Zeitpunkte.Count -lt $script:MaxZeitpunkte -or $e.TimeCreated -gt $g.Zeitpunkte[-1]) {
                    $g.Zeitpunkte = @($g.Zeitpunkte + @($e.TimeCreated) | Sort-Object -Descending | Select-Object -First $script:MaxZeitpunkte)
                }
                if ($z.Pfad -match '^[A-Za-z]:\\') { $pfade[$z.Pfad] = 1 }
                if ($z.Ms -gt $g.MaxMillisekunden) { $g.MaxMillisekunden = $z.Ms }
                # Benutzer nur zählen, die SID wird nicht übernommen
                if ("$($e.UserId)" -match '^S-1-(5-21|12-1)-') { $benutzer[$k]["$($e.UserId)"] = 1; $g.AnzahlBenutzer = $benutzer[$k].Count }
            }
        }
        $anzahl += $r.Anzahl - $fremd.Anzahl; $vorher[$q.Protokoll] += $r.Vorher
        if ($r.Leer) {
            # Null Ereignisse zählen nur, wenn es die Quelle auf diesem System gibt
            try { $null = Get-WinEvent @ziel -ListProvider $q.Quelle }
            catch { foreach ($eintrag in $eintraege) { $eintrag.Gelesen = $false; $eintrag.Grund = 'Quelle auf diesem System nicht vorhanden' } }
        }
        elseif ($r.Grund) {
            foreach ($eintrag in $eintraege) { $eintrag.Gelesen = $r.Grund -match '^Abgeschnitten|nicht verständlich$'; $eintrag.Grund = $r.Grund }
            $luecken += "${anzeige}: $($r.Grund)"
        }
    }

    # Alle übrigen Warnungen und Fehler: nur Quelle, ID, Stufe, Anzahl und Zeitpunkte
    $fest = @{}; foreach ($q in $quellen) { foreach ($id in $q.Ids) { $fest["$($q.Quelle)|$id"] = 1 } }
    foreach ($s in $staende.Values) {
        if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
        if (-not $s.Lesbar) { continue }
        Send-Fortschritt "Zählt Warnungen und Fehler in «$($s.Name)»"
        $r = Read-Protokoll $ziel $s.Name '(Level=1 or Level=2 or Level=3)' $Tage $script:MaxWeitere $seit {
            param($e)
            if ($fest.ContainsKey("$($e.ProviderName)|$($e.Id)")) { return }
            $k = ($s.Name, $e.ProviderName, $e.Id, $e.Level) -join '|'
            if (-not $weitere[$k]) { $weitere[$k] = [ordered]@{ Quelle = Get-Bereinigt "$($e.ProviderName)"; Id = [int]$e.Id; Protokoll = $s.Name; Stufe = Get-Stufe $e.Level; Anzahl = 0; Erste = $e.TimeCreated; Letzte = $e.TimeCreated; Zeitpunkte = @(); JeStunde = @{} } }
            $w = $weitere[$k]; $w.Anzahl++; Add-Stunde $w $e.TimeCreated
            if ($e.TimeCreated -lt $w.Erste) { $w.Erste = $e.TimeCreated }
            if ($e.TimeCreated -gt $w.Letzte) { $w.Letzte = $e.TimeCreated }
            if ($w.Zeitpunkte.Count -lt $script:MaxZeitpunkte -or $e.TimeCreated -gt $w.Zeitpunkte[-1]) {
                $w.Zeitpunkte = @($w.Zeitpunkte + @($e.TimeCreated) | Sort-Object -Descending | Select-Object -First $script:MaxZeitpunkte)
            }
        } $fest
        $vorher[$s.Name] += $r.Vorher
        if ($r.Grund) { $s.Grund = "Weitere Warnungen und Fehler: $($r.Grund)"; $luecken += "$($s.Name): $($r.Grund)" }
    }
    foreach ($w in $weitere.Values) { $anzahl += $w.Anzahl }

    $protokolle = @(foreach ($s in $staende.Values) {
            [ordered]@{ Name = $s.Name; Lesbar = $s.Lesbar; Grund = $s.Grund; AeltesterEintrag = Get-Einfach $s.Aeltester; TageGelesen = Get-TageGelesen $s $Tage $seit; SeitStart = [bool]($seit -and $s.Aeltester -and $s.Aeltester -lt $seit); VorStart = [int]$vorher[$s.Name] }
        })
    foreach ($g in @($gruppen.Values) + @($weitere.Values)) { $g.Erste = Get-Einfach $g.Erste; $g.Letzte = Get-Einfach $g.Letzte }
    foreach ($g in @($gruppen.Values) + @($weitere.Values)) {
        $g.Zeitpunkte = @($g.Zeitpunkte | ForEach-Object { Get-Einfach $_ })
        $stunden = [ordered]@{}; foreach ($h in @($g.JeStunde.Keys | Sort-Object)) { $stunden[$h] = $g.JeStunde[$h] }; $g.JeStunde = $stunden
    }
    # Dateien liegen auf dem gelesenen System. Von einem weiteren Worker kommen nur die Ereignisse.
    $addins = @(); if (-not $Computer) { $addins = @(Get-Addindateien @($pfade.Keys | Sort-Object)) }
    $daten = [ordered]@{ TageGewaehlt = $Tage; Von = Get-Einfach $von; Bis = Get-Einfach $jetzt; LetzterStart = Get-Einfach $start; DoppelteStunden = @(Get-DoppelteStunden $von $jetzt)
        Protokolle = $protokolle; Quellen = $quellen; Gruppen = @($gruppen.Values); Richtlinienlaeufe = Read-Richtlinienlaeufe $ziel $Tage $seit; Addins = $addins; Weitere = @($weitere.Values) }
    $e = New-Ergebnis $daten $anzahl @() ($luecken -join '. ')
    $e.Heisst = $heisst
    $e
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

# Schliesst jemand die Konsole während des Lesens, räumt niemand mehr auf. Gelöscht wird der Rest nicht: Er könnte zu einem anderen Lauf gehören.
function Get-Resthinweis([string]$Zielordner) {
    $n = @(Get-ChildItem -LiteralPath $Zielordner -Directory -Filter 'Sammler-Arbeit_*' -ErrorAction SilentlyContinue).Count
    if ($n) { "Im Zielordner liegt noch «Sammler-Arbeit_…» mit gelesenen Daten aus einem abgebrochenen Lauf. Läuft kein anderer Sammler, löschen Sie den Ordner bitte von Hand." }
}

# Freier Name im Zielordner: zuerst mit Datum, dann mit Uhrzeit, dann mit Nummer
function Get-FreierName([string]$Zielordner, [string]$Name, [datetime]$Zeit, [string]$Endung) {
    $tag = $Zeit.ToString('yyyy-MM-dd', $script:Fest); $namen = @("${Name}_$tag", "${Name}_${tag}_$($Zeit.ToString('HHmmss', $script:Fest))")
    $namen += 2..99 | ForEach-Object { "$($namen[1])_$_" }
    foreach ($n in $namen) { $pfad = Join-Path $Zielordner "$n.$Endung"; if (-not (Test-Path -LiteralPath $pfad)) { return $pfad } }
    throw 'Kein freier Dateiname im Zielordner'
}

# Prüfsummen, ZIP und Testbericht. Vorhandene Dateien werden nie überschrieben.
function Write-Paket([string]$Zielordner, [string]$System, [datetime]$Zeit, [string]$Bericht) {
    $wurzel = (Get-Item -LiteralPath $script:Arbeit).FullName
    $summen = foreach ($d in @(Get-ChildItem -LiteralPath $wurzel -Recurse -File)) {
        (Get-FileHash -LiteralPath $d.FullName -Algorithm SHA256 -ErrorAction Stop).Hash + '  ' + ($d.FullName.Substring($wurzel.Length + 1) -replace '\\', '/')
    }
    Write-Datei 'pruefsummen.txt' $summen
    $zip = Get-FreierName $Zielordner $System $Zeit 'zip'
    # Eckige Klammern im Ordnernamen wären hier sonst Platzhalter: Das ZIP bliebe leer oder käme in einen anderen Ordner
    Compress-Archive -LiteralPath @(Get-ChildItem -LiteralPath $wurzel | ForEach-Object { $_.FullName }) -DestinationPath ($zip -replace '([\[\]`])', '`$1') -ErrorAction Stop
    # Ab hier liegt das ZIP im Zielordner. Was jetzt noch scheitert, darf es nicht verschweigen.
    $r = @{ Zip = $zip; Sha256 = ''; Testbericht = ''; Hinweis = '' }
    try { $r.Sha256 = (Get-FileHash -LiteralPath $zip -Algorithm SHA256 -ErrorAction Stop).Hash } catch { $r.Hinweis = "Die Prüfsumme des ZIP liess sich nicht berechnen: $(Get-Grund $_). " }
    try {
        $text = Get-FreierName $Zielordner 'Testbericht' $Zeit 'txt'
        Set-Content -LiteralPath $text -Value $Bericht -Encoding UTF8
        $r.Testbericht = $text
    }
    catch { $r.Hinweis += "Der Testbericht liess sich nicht schreiben: $(Get-Grund $_). " }
    $r
}

# =====================================================================
# Lesen: Gruppenrichtlinien
# =====================================================================

# Namen der Werte, die eine Richtlinie unter diesem Schlüssel setzt, auch in Schlüsseln darunter
function Get-GpoWerte($Id, [string]$Schluessel) {
    try { $eintraege = @(Get-GPRegistryValue -Guid $Id -Key $Schluessel) }
    # So meldet Windows, dass die Richtlinie dort nichts setzt
    catch { if ("$($_.CategoryInfo.Reason)" -eq 'ArgumentException') { return }; throw }
    foreach ($e in $eintraege) {
        $felder = @($e.PSObject.Properties | ForEach-Object { $_.Name }); $ort = "$($e.FullKeyPath)" -replace '^HKEY_LOCAL_MACHINE\\', ''
        if ($felder -contains 'HasValue' -and $e.HasValue) {
            if ("$($e.PolicyState)" -eq 'Delete') { continue }
            if (Test-Pfadliste $ort) { $ort } else { "$ort\$($e.ValueName)" }
        }
        elseif ("HKLM\$ort" -ne $Schluessel) { Get-GpoWerte $Id "HKLM\$ort" }
    }
}
# Dasselbe für Einstellungen der Registry (Group Policy Preferences), aus der Datei Registry.xml der Richtlinie.
# Zwischen «Registry» und «Properties» können weitere Elemente stehen, zum Beispiel die Reihenfolge.
function Get-GpoVorgaben([string]$Xml) {
    foreach ($m in [regex]::Matches($Xml, '<(?:\w+:)?Registry\b([^>]*)(?<!/)>(?:(?!</?(?:\w+:)?Registry\b)[\s\S])*?<(?:\w+:)?Properties\b([^>]*)>')) {
        $kopf = $m.Groups[1].Value; $p = $m.Groups[2].Value
        if ($kopf -match '\bdisabled="1"' -or $p -match '\baction="D"' -or $p -notmatch '\bhive="HKEY_LOCAL_MACHINE"') { continue }
        if ($p -notmatch '\bkey="(SOFTWARE\\(?:Policies\\)?(?:FSLogix|Microsoft\\Windows Defender)\b[^"]*)"') { continue }
        $ort = $Matches[1]; if ($p -match '\bname="([^"]+)"') { $name = $Matches[1]; if (Test-Pfadliste $ort) { $ort } else { "$ort\$name" } }
    }
}

# Setzt die Richtlinie für den Computer etwas in der Registry? Es zählt nur, was in SYSVOL wirklich aufgelistet ist:
# Ein Ordner ohne Leserecht bricht ab und gilt nie als leer.
function Get-GpoDateien([string]$Ordner) {
    $r = @{ Werte = $false; Vorgaben = '' }
    if (@(Get-ChildItem -LiteralPath $Ordner -Directory | Where-Object { $_.Name -eq 'Machine' }).Count) {
        $inhalt = @(Get-ChildItem -LiteralPath "$Ordner\Machine" | ForEach-Object { "$($_.Name)" }); $r.Werte = $inhalt -contains 'Registry.pol'
        if ($inhalt -contains 'Preferences' -and @(Get-ChildItem -LiteralPath "$Ordner\Machine\Preferences" | Where-Object { $_.Name -eq 'Registry' }).Count) { $r.Vorgaben = "$Ordner\Machine\Preferences\Registry\Registry.xml" }
    }
    $r
}

# Liest je Richtlinie nur, welche Werte zu Defender und FSLogix sie setzt. Kein voller Bericht: Er dauert lange, und die App braucht ihn nicht.
function Read-Gpo {
    try { Import-Module -Name GroupPolicy; $alle = @(Get-GPO -All) }
    catch { return New-NichtGelesen (Get-Grund $_) }
    $basis = "\\$env:USERDNSDOMAIN\SYSVOL\$env:USERDNSDOMAIN\Policies"; $ordner = @(); $sysvol = ''
    try { $ordner = @(Get-ChildItem -LiteralPath $basis -Directory | Where-Object { $_.Name -like '{*}' } | ForEach-Object { "$($_.Name)" }) }
    catch { $sysvol = Get-Grund $_ }
    $ok = 0; $nr = 0; $gruende = @{}; $luecken = @(); $richtlinien = @()
    foreach ($g in $alle) {
        if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
        $nr++; Send-Fortschritt "Liest Richtlinie $nr von $($alle.Count)"
        $id = "$($g.Id)".Trim('{', '}').ToLower()
        try {
            # Ohne Blick in SYSVOL wird jede Richtlinie befragt. Die Einstellungen der Registry fehlen dann.
            $da = @{ Werte = $true; Vorgaben = '' }
            if (-not $sysvol) {
                if ($ordner -notcontains "{$id}") { $gruende['Ordner in SYSVOL fehlt'] = 1; continue }
                $da = Get-GpoDateien "$basis\{$id}"
            }
            $werte = @(if ($da.Werte) { foreach ($ort in 'Policies\Microsoft\Windows Defender', 'FSLogix', 'Policies\FSLogix') { Get-GpoWerte $g.Id "HKLM\SOFTWARE\$ort" } }
                if ($da.Vorgaben) { Get-GpoVorgaben (Get-Content -LiteralPath $da.Vorgaben -Raw -Encoding UTF8) })
            $werte = @($werte | ForEach-Object { Get-Bereinigt $_ } | Sort-Object -Unique)
            if ($werte.Count) { $richtlinien += [ordered]@{ Id = $id; Name = Get-Bereinigt "$($g.DisplayName)"; Werte = $werte } }
            $ok++
        }
        catch { $gruende[(Get-Grund $_)] = 1 }
    }
    if ($ok -lt $alle.Count) { $luecken += "$($alle.Count - $ok) von $($alle.Count) nicht lesbar: " + (@($gruende.Keys | Sort-Object) -join ', ') }
    # Richtlinien ohne Leserecht fehlen in Get-GPO teils ohne Meldung. Die Ordner in SYSVOL zeigen die Lücke.
    if ($sysvol) { $luecken += "SYSVOL nicht lesbar, Einstellungen der Registry fehlen: $sysvol" }
    elseif ($ordner.Count -gt $alle.Count) { $luecken += "SYSVOL enthält $($ordner.Count - $alle.Count) Ordner mehr als gelistete Richtlinien: Leserecht fehlt oder Ordner verwaist" }
    $daten = [ordered]@{ Richtlinien = $richtlinien; Lueckenhaft = [bool]$luecken.Count }; $nicht = @()
    if ($alle.Count -and -not $ok) { $daten = $null; $nicht = @('Richtlinien') }
    New-Ergebnis $daten $ok $nicht ($luecken -join '. ')
}

# =====================================================================
# Lesen: Active Directory. Nur Suchen, keine Änderung. Kontonamen kommen nur hier ins ZIP, und nur von auffälligen Konten
# =====================================================================

$script:MaxKonten = 5000
$script:MaxNamen = 500
$script:Bit = 'userAccountControl:1.2.840.113556.1.4.803:'
$script:Aktiv = "(!($script:Bit=2))"
$script:Benutzer = '(sAMAccountType=805306368)'
$script:Kontofelder = 'distinguishedname', 'samaccountname', 'objectsid', 'objectclass', 'useraccountcontrol', 'serviceprincipalname', 'grouptype', 'member'

# Domäne des Kontos, das den Sammler startet. «Ebene» ist die Funktionsebene, 6 heisst 2012 R2.
function Get-Verzeichniswurzel {
    $w = [adsi]'LDAP://RootDSE'
    @{ Domaene = "$($w.defaultNamingContext)"; Stamm = "$($w.rootDomainNamingContext)"; Ebene = [int]"$($w.domainFunctionality)" }
}

# Einzige Suche im Verzeichnis. Liefert pro Eintrag nur die verlangten Felder, jedes als Liste.
function Find-Eintraege([string]$Basis, [string]$Filter, [string[]]$Felder, [switch]$NurBasis, [int]$Hoechstens) {
    # Die Feldliste geht beim Erstellen mit. Nachträglich sperrt sie der Constrained Language Mode, und das Verzeichnis würde alle Felder schicken.
    $wurzel = [adsi]('LDAP://' + ($Basis -replace '/', '\/'))
    $s = New-Object -TypeName System.DirectoryServices.DirectorySearcher -ArgumentList $wurzel, $Filter, $Felder
    if ($NurBasis) { $s.SearchScope = 'Base' }
    if ($Hoechstens) { $s.SizeLimit = $Hoechstens } else { $s.PageSize = 500 }
    foreach ($r in $s.FindAll()) {
        $e = @{}
        foreach ($n in $r.Properties.PropertyNames) {
            if ($Felder -notcontains $n -and $n -notlike 'member;range=*') { continue }
            $werte = @(); foreach ($w in $r.Properties[$n]) { $werte += , $w }
            $e["$n"] = $werte
        }
        $e
    }
}

function Get-Sidtext([byte[]]$b) {
    $t = "S-1-$($b[7])"
    for ($i = 8; $i + 3 -lt $b.Length; $i += 4) { $t += '-' + ([long]$b[$i] + 256 * [long]$b[$i + 1] + 65536 * [long]$b[$i + 2] + 16777216 * [long]$b[$i + 3]) }
    $t
}

# Eine Liste, die nur 0 enthält, gilt in PowerShell als «falsch». Der Wert 0 darf nicht als fehlend zählen.
function Get-Erster($Werte) { foreach ($w in $Werte) { return $w } }

function Get-Domaenenteil([string]$Dn) { if ($Dn -match '(?i)(?:^|,)(DC=[^,]+(?:,DC=[^,]+)*)$') { $Matches[1] } }
function Get-Domaenenname([string]$Dn) { $Dn -replace '(?i)DC=', '' -replace ',', '.' }

function Get-Konto([hashtable]$Eintrag, [string]$Domaene) {
    $dn = "$($Eintrag.distinguishedname)"; $klassen = @($Eintrag.objectclass); $sid = ''
    if ($Eintrag.objectsid) { $sid = Get-Sidtext $Eintrag.objectsid[0] }
    $name = "$($Eintrag.samaccountname)"; $teil = "$(Get-Domaenenteil $dn)"
    if (-not $name) { $name = "Fremdes Konto (Kennung $($sid -replace '^S-1-5-21-.*-', ''))" }
    elseif ($teil -ne $Domaene) { $name = ((Get-Domaenenname $teil) -replace '\..*$', '').ToUpper() + '\' + $name }
    $uac = Get-Erster $Eintrag.useraccountcontrol; if ($null -ne $uac) { $uac = [long]$uac }
    $art = 'Konto'; if ($klassen -contains 'group') { $art = 'Gruppe' } elseif ($klassen -contains 'computer') { $art = 'Computer' } elseif ($klassen -contains 'contact') { $art = 'Kontakt' }
    # Verteilerlisten geben ihren Mitgliedern keine Rechte
    if ($art -eq 'Gruppe' -and $Eintrag.grouptype -and [long]$Eintrag.grouptype[0] -gt 0) { $art = 'Verteiler' }
    @{ Dn = $dn; Name = $name; Sid = $sid; Rid = ($sid -replace '^.*-', ''); Uac = $uac; Art = $art; Spn = [bool]$Eintrag.serviceprincipalname }
}

# Zahl und Namen eines Befunds. Die einzige Stelle, an der Kontonamen ins Ergebnis kommen.
function Get-Kontoliste($Konten) {
    $namen = @($Konten | Where-Object { $_ } | ForEach-Object { $z = ''; if ($null -ne $_.Uac -and $_.Uac -band 2) { $z = ' (deaktiviert)' }; "$($_.Name)$z$($_.Zusatz)" } | Sort-Object -Unique)
    [ordered]@{ Anzahl = $namen.Count; Namen = @($namen | Select-Object -First $script:MaxNamen) }
}

# Direkte Mitglieder einer Gruppe, auch über die primäre Gruppe. «Luecken» zählt, was nicht lesbar war.
function Get-Gruppe([string]$Dn, [string]$Domaene) {
    # Erst merken, wenn sie ganz gelesen ist. Sonst gälte eine Gruppe, die einmal nicht antwortet, später als leer.
    if (-not $script:Gruppen.ContainsKey($Dn)) { $script:Gruppen[$Dn] = Read-Gruppe $Dn $Domaene }
    $script:Gruppen[$Dn]
}

function Read-Gruppe([string]$Dn, [string]$Domaene) {
    $r = @{ Mitglieder = @(); Luecken = 0 }
    $g = @(Find-Eintraege $Dn '(objectClass=group)' $script:Kontofelder -NurBasis)[0]
    if (-not $g) { $r.Luecken++; return $r }
    # Grosse Gruppen liefert das Verzeichnis in Stücken: «member;range=0-1499», das letzte endet auf «*»
    $dns = @($g.member | Where-Object { $_ }); $teil = $g
    while ($dns.Count -le $script:MaxKonten) {
        $feld = @($teil.Keys | Where-Object { $_ -like 'member;range=*' })[0]
        if (-not $feld) { break }
        $dns += @($teil[$feld])
        if ($feld -notmatch '-(\d+)$') { break }
        $teil = @(Find-Eintraege $Dn '(objectClass=group)' "member;range=$([int]$Matches[1] + 1)-*" -NurBasis)[0]
        if (-not $teil) { $r.Luecken++; break }
    }
    if ($dns.Count -gt $script:MaxKonten) { $r.Luecken += $dns.Count - $script:MaxKonten }
    foreach ($m in @($dns | Select-Object -First $script:MaxKonten)) {
        if ($script:Abbruch) { return $r }
        if (-not $script:Eintraege.ContainsKey($m)) {
            if ($script:Eintraege.Count % 50 -eq 0) { Send-Fortschritt "Liest Gruppen, bisher $($script:Eintraege.Count) Mitglieder" }
            $script:Eintraege[$m] = $null
            try { $e = @(Find-Eintraege $m '(objectClass=*)' $script:Kontofelder -NurBasis)[0]; if ($e) { $script:Eintraege[$m] = Get-Konto $e $Domaene } } catch { $null = $_ }
        }
        if ($script:Eintraege[$m]) { $r.Mitglieder += $script:Eintraege[$m] } else { $r.Luecken++ }
    }
    if ("$(Get-Sidtext $g.objectsid[0])" -match '^S-1-5-21-.*-(\d+)$') {
        foreach ($e in @(Find-Eintraege (Get-Domaenenteil $Dn) "(primaryGroupID=$($Matches[1]))" $script:Kontofelder)) { $r.Mitglieder += Get-Konto $e $Domaene }
    }
    $r
}

# Alle Konten einer Gruppe, auch über Gruppen in Gruppen. Jede Gruppe wird nur einmal besucht.
function Get-Mitglieder([string]$Basis, [string]$Sid, [string]$Domaene) {
    $r = @{ Konten = @{}; Luecken = 0 }
    $g = @(Find-Eintraege $Basis "(objectSid=$Sid)" @('distinguishedname'))[0]
    if (-not $g) { $r.Luecken++; return $r }
    $offen = @("$($g.distinguishedname)"); $gesehen = @{ $offen[0] = $true }
    while ($offen.Count -and -not $script:Abbruch) {
        $naechste = @()
        foreach ($dn in $offen) {
            try { $gruppe = Get-Gruppe $dn $Domaene } catch { $r.Luecken++; continue }
            $r.Luecken += $gruppe.Luecken
            foreach ($m in $gruppe.Mitglieder) {
                if ($m.Art -eq 'Gruppe') { if (-not $gesehen.ContainsKey($m.Dn)) { $gesehen[$m.Dn] = $true; $naechste += $m.Dn } }
                elseif ($m.Art -in 'Konto', 'Computer') { $r.Konten[$m.Dn] = $m }
            }
        }
        $offen = $naechste
    }
    $r
}

# Richtlinien mit einem gespeicherten Kennwort. Der Wert wird weder übernommen noch angezeigt.
function Get-Kennwortrichtlinien([string]$Domaene) {
    $name = Get-Domaenenname $Domaene; $gesperrt = @(); $r = @{ Namen = @(); Luecken = 0 }; $kennungen = @{}; $nr = 0
    foreach ($d in @(Get-ChildItem -Path "\\$name\SYSVOL\$name\Policies" -Recurse -File -Filter '*.xml' -ErrorAction SilentlyContinue -ErrorVariable gesperrt)) {
        if ($nr++ % 50 -eq 0) { Send-Fortschritt "Prüft Dateien in SYSVOL, bisher $($nr - 1)" }
        if ($script:Abbruch) { return $r }
        try { if ("$(Get-Content -LiteralPath $d.FullName -Raw)" -match '(?i)\bcpassword\s*=\s*"[^"]+"' -and $d.FullName -match '(?i)\\Policies\\(\{[0-9A-F-]{36}\})\\') { $kennungen[$Matches[1].ToUpper()] = $true } }
        catch { $r.Luecken++ }
    }
    $r.Luecken += @($gesperrt).Count
    foreach ($k in $kennungen.Keys) {
        $g = @(Find-Eintraege $Domaene "(&(objectClass=groupPolicyContainer)(cn=$k))" @('displayname'))[0]
        $r.Namen += @{ Name = $(if ($g -and $g.displayname) { Get-Bereinigt "$($g.displayname)" } else { 'Ordner ohne Richtlinie' }) }
    }
    $r
}

# Führt eine Prüfung aus. Was scheitert, steht als nicht lesbar im Ergebnis und gilt nie als «null Konten».
function Invoke-Adteil([hashtable]$Stand, [string]$Pfad, [string]$Titel, [scriptblock]$Aktion) {
    if ($script:Abbruch) { return }
    $grund = 'Angabe nicht lesbar'; $wert = $null
    try { $wert = & $Aktion } catch { $grund = Get-Grund $_ }
    $luecken = 0; if ($wert -is [hashtable]) { $luecken = $wert.Luecken; $wert = Get-Kontoliste $wert.Konten }
    if ($null -ne $wert -and $luecken) {
        $was = Get-Anzahltext $luecken 'Eintrag war' 'Einträge waren'
        if ($wert.Anzahl) { $Stand.Gruende += "${Titel}: $was nicht lesbar, es sind mindestens $($wert.Anzahl)" } else { $grund = "$was nicht lesbar"; $wert = $null }
    }
    if ($null -eq $wert) { $Stand.Nicht += $Pfad; $Stand.Gruende += "${Titel}: $grund"; return }
    $teile = $Pfad -split '/'; $Stand.Anzahl++
    if ($teile.Count -eq 1) { $Stand.Daten[$Pfad] = $wert } else { $Stand.Daten[$teile[0]][$teile[1]] = $wert }
}

$script:OhneVerzeichnis = 'Active Directory antwortet nicht. Bitte auf einem Server der Domäne und mit einem Konto der Domäne starten'
function Get-Verzeichnisgrund($Fehler) { $g = Get-Grund $Fehler; if ($g -match '^Anderer|^Nicht vorhanden') { $g = $script:OhneVerzeichnis }; $g }

function Read-Ad {
    $script:Gruppen = @{}; $script:Eintraege = @{}
    try { $w = Get-Verzeichniswurzel } catch { return New-NichtGelesen (Get-Verzeichnisgrund $_) }
    $dom = $w.Domaene; if (-not $dom) { return New-NichtGelesen $script:OhneVerzeichnis }
    $stand = @{ Nicht = @(); Gruende = @(); Anzahl = 0
        Daten = [ordered]@{ Domaene = Get-Domaenenname $dom; Gruppen = [ordered]@{}; Konten = [ordered]@{}; Richtlinien = [ordered]@{} } }
    try { $kopf = @(Find-Eintraege $dom '(objectClass=domainDNS)' @('objectsid', 'ms-ds-machineaccountquota', 'minpwdlength', 'msds-logontimesyncinterval') -NurBasis)[0]; $sid = Get-Sidtext $kopf.objectsid[0] }
    catch { return New-NichtGelesen (Get-Grund $_) }
    $jetzt = Get-Date

    Invoke-Adteil $stand 'KrbtgtTage' 'Kennwort von krbtgt' {
        $k = @(Find-Eintraege $dom "(objectSid=$sid-502)" @('pwdlastset'))[0]
        if ($k.pwdlastset -and [long]$k.pwdlastset[0] -gt 0) { ($jetzt.ToUniversalTime() - [datetime]::FromFileTimeUtc([long]$k.pwdlastset[0])).Days }
    }
    Invoke-Adteil $stand 'Computerkontingent' 'Computer in die Domäne aufnehmen' { Get-Erster $kopf.'ms-ds-machineaccountquota' }
    Invoke-Adteil $stand 'Mindestlaenge' 'Mindestlänge der Kennwörter' { Get-Erster $kopf.minpwdlength }
    Invoke-Adteil $stand 'GastAktiv' 'Gastkonto' { $g = @(Find-Eintraege $dom "(objectSid=$sid-501)" @('useraccountcontrol'))[0]; if ($g.useraccountcontrol) { -not ([long]$g.useraccountcontrol[0] -band 2) } }

    # Organisations- und Schema-Admins gibt es nur in der Stammdomäne
    $stammSid = $sid; $stammGrund = ''; $stammEbene = $null
    if ($w.Stamm -ne $dom) {
        try { $s = @(Find-Eintraege $w.Stamm '(objectClass=domainDNS)' @('objectsid', 'msds-behavior-version') -NurBasis)[0]; $stammSid = Get-Sidtext $s.objectsid[0]; $stammEbene = Get-Erster $s.'msds-behavior-version' } catch { $stammSid = ''; $stammGrund = "Die Stammdomäne antwortet nicht. $(Get-Grund $_)" }
    }
    $hoch = @{ Konten = @{}; Luecken = 0 }
    foreach ($g in @{ Pfad = 'OrganisationsAdmins'; Titel = 'Organisations-Admins'; Sid = "$stammSid-519"; Basis = $w.Stamm; Ohne = '500' }, @{ Pfad = 'SchemaAdmins'; Titel = 'Schema-Admins'; Sid = "$stammSid-518"; Basis = $w.Stamm },
        @{ Pfad = 'DomaenenAdmins'; Titel = 'Domänen-Admins'; Sid = "$sid-512"; Basis = $dom; Ohne = '500' }, @{ Titel = 'Administratoren'; Sid = 'S-1-5-32-544'; Basis = $dom }) {
        if ($script:Abbruch) { break }
        if (-not $stammSid -and $g.Basis -eq $w.Stamm) { $stand.Nicht += "Gruppen/$($g.Pfad)"; $stand.Gruende += "$($g.Titel): $stammGrund"; continue }
        try { $m = Get-Mitglieder $g.Basis $g.Sid $dom } catch { $m = @{ Konten = @{}; Luecken = 1 } }
        foreach ($k in $m.Konten.Values) { $hoch.Konten[$k.Dn] = $k }
        $hoch.Luecken += $m.Luecken
        if ($g.Pfad) { Invoke-Adteil $stand "Gruppen/$($g.Pfad)" $g.Titel { @{ Konten = @($m.Konten.Values | Where-Object { -not $g.Ohne -or $_.Rid -ne $g.Ohne }); Luecken = $m.Luecken } } }
    }
    Invoke-Adteil $stand 'Gruppen/Operatoren' 'Operatoren' {
        $alle = @{}; $luecken = 0
        foreach ($g in @('548', 'Konten-Operatoren'), @('549', 'Server-Operatoren'), @('550', 'Druck-Operatoren'), @('551', 'Sicherungs-Operatoren')) {
            $m = Get-Mitglieder $dom "S-1-5-32-$($g[0])" $dom; $luecken += $m.Luecken
            foreach ($k in $m.Konten.Values) { if (-not $alle.ContainsKey($k.Dn)) { $alle[$k.Dn] = @{ Name = $k.Name; Uac = $k.Uac; In = @() } }; $alle[$k.Dn].In += $g[1] }
        }
        @{ Konten = @($alle.Values | ForEach-Object { $_.Zusatz = " ($($_.In -join ', '))"; $_ }); Luecken = $luecken }
    }

    if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }

    # Sind Merkmale verborgen, findet eine Suche nichts. Das wäre keine gute Nachricht, sondern eine Lücke.
    $merkmale = $false; try { $merkmale = [bool]@(Find-Eintraege $dom "(objectSid=$sid-502)" @('useraccountcontrol'))[0].useraccountcontrol } catch { $null = $_ }
    foreach ($p in @('Delegierung', 'Uneingeschränkte Delegierung', "(&($script:Bit=524288)$script:Aktiv(!(primaryGroupID=516))(!(primaryGroupID=521)))"),
        @('OhneVorauthentifizierung', 'Ohne Kerberos-Vorauthentifizierung', "(&$script:Benutzer($script:Bit=4194304)$script:Aktiv)"),
        @('OhneSicheresKennwort', 'Ohne sicheres Kennwort', "(&$script:Benutzer(|($script:Bit=32)($script:Bit=128))$script:Aktiv)")) {
        Send-Fortschritt "Sucht Konten: $($p[1])"
        if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
        Invoke-Adteil $stand "Konten/$($p[0])" $p[1] { if ($merkmale) { @{ Konten = @(Find-Eintraege $dom $p[2] $script:Kontofelder | ForEach-Object { Get-Konto $_ $dom }); Luecken = 0 } } }
    }
    Send-Fortschritt 'Sucht Konten ohne Anmeldung'
    if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
    Invoke-Adteil $stand 'Konten/Unbenutzt' 'Unbenutzte Konten' {
        # Das Verzeichnis führt die letzte Anmeldung verzögert nach. Erst nach dieser Zeit sind 90 Tage sicher vorbei. 0 heisst: gar nicht.
        $nach = Get-Erster $kopf.'msds-logontimesyncinterval'; if ($null -eq $nach) { $nach = 14 }
        if ($merkmale -and $nach -gt 0 -and @(Find-Eintraege $dom "(&$script:Benutzer(lastLogonTimestamp=*))" @('distinguishedname') -Hoechstens 1).Count) {
            $ab = $jetzt.AddDays(-90 - $nach)
            $filter = "(&$script:Benutzer$script:Aktiv(whenCreated<=$($ab.ToUniversalTime().ToString('yyyyMMddHHmmss', $script:Fest)).0Z)(|(!(lastLogonTimestamp=*))(lastLogonTimestamp<=$($ab.ToFileTimeUtc()))))"
            @{ Konten = @(Find-Eintraege $dom $filter $script:Kontofelder | ForEach-Object { Get-Konto $_ $dom }); Luecken = 0 }
        }
    }
    # Computerkonten haben immer einen Dienstprinzipalnamen und ein zufälliges Kennwort
    $aktive = @($hoch.Konten.Values | Where-Object { $_.Art -eq 'Konto' -and $null -ne $_.Uac -and -not ($_.Uac -band 2) })
    $verborgen = $hoch.Luecken + @($hoch.Konten.Values | Where-Object { $null -eq $_.Uac }).Count
    if ($stammGrund) { $verborgen++ }
    Invoke-Adteil $stand 'Konten/Spn' 'Dienstprinzipalnamen' { @{ Konten = @($aktive | Where-Object { $_.Spn }); Luecken = $verborgen } }
    Invoke-Adteil $stand 'Konten/Delegierbar' 'Delegierbare Konten mit hohen Rechten' {
        $geschuetzt = @{}; $luecken = $verborgen
        # «Protected Users» nimmt nur Konten der eigenen Domäne auf. Für Konten der Stammdomäne zählt deren Gruppe.
        $orte = @(@{ Basis = $dom; Sid = $sid; Ebene = $w.Ebene })
        if ($w.Stamm -ne $dom -and $stammSid) { if ($null -eq $stammEbene) { $luecken++ } else { $orte += @{ Basis = $w.Stamm; Sid = $stammSid; Ebene = [int]$stammEbene } } }
        foreach ($o in $orte) {
            if ($o.Ebene -lt 6) { continue }
            $m = Get-Mitglieder $o.Basis "$($o.Sid)-525" $dom; $luecken += $m.Luecken
            foreach ($k in $m.Konten.Keys) { $geschuetzt[$k] = 1 }
        }
        @{ Konten = @($aktive | Where-Object { -not ($_.Uac -band 1048576) -and -not $geschuetzt.ContainsKey($_.Dn) }); Luecken = $luecken }
    }
    Send-Fortschritt 'Prüft Dateien in SYSVOL'
    Invoke-Adteil $stand 'Richtlinien/Kennwort' 'Kennwörter in Richtlinien (SYSVOL)' { $r = Get-Kennwortrichtlinien $dom; @{ Konten = $r.Namen; Luecken = $r.Luecken } }

    $script:Gruppen = @{}; $script:Eintraege = @{}
    if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
    New-Ergebnis $stand.Daten $stand.Anzahl $stand.Nicht ($stand.Gruende -join '. ')
}

# =====================================================================
# Lesen: Entra ID. Nur im Modus «Entra ID», nur GET, nur an Microsoft Graph, nur mit der Anmeldung des Kunden
# =====================================================================

$script:MaxGraphseiten = 100
$script:Anmeldung = $null
$script:Angemeldet = $false
# Rollen mit hohen Rechten nach Microsoft. Dieselbe Liste steht in der App (listen/entra-rollen.yaml)
$script:GlobalerAdmin = '62e90394-69f5-4237-9190-012177145e10'
$script:HoheRollen = $script:GlobalerAdmin, '9b895d92-2cd3-44c7-9d02-a6ac2d5ea5c3', 'c4e39bd9-1100-46d3-8c65-fb160da0071f', 'b0f54661-2d74-4c50-afa3-1ec803f12efe',
    '158c047a-c907-4556-b7ef-446551a6b5f7', 'b1be1c3e-b65d-4f19-8427-f6fa0d97feb9', '29232cdf-9323-42fd-ade2-1d097af3e4de', '729827e3-9c14-49f7-bb1b-9608f156bbb8', '966707d0-3269-4727-9be2-8c3a10f19b9d',
    '7be44c8a-adaf-4e2a-84d6-ab2649e08a13', 'e8611ab8-c189-46e8-94e1-60213ab1f814', '194ae4cb-b126-40b2-bd5b-6091b380977d', 'f28a1f50-f6e7-4571-818b-6a12f2af6b6c', 'fe930be7-5e62-47db-91af-98c3a49a38b1'

# Meldet sich nur für diesen Prozess an und fordert keine Rechte an. Es gilt, was der Kunde vorher zugestimmt hat.
function Connect-Mandant {
    $r = @{ MandantId = ''; Rechte = @(); Modul = ''; Grund = '' }
    try { $r.Modul = "$((Get-Erster (Import-Module -Name Microsoft.Graph.Authentication -MinimumVersion 2.0.0 -PassThru)).Version)" }
    catch {
        $r.Grund = Get-Grund $_
        if ("$($_.FullyQualifiedErrorId)" -match 'ModuleNotFound|ModuleWithVersionNotFound') { $r.Grund = 'Das Modul «Microsoft.Graph.Authentication» ab Version 2 fehlt. Der Sammler installiert es nicht' }
        return $r
    }
    # Das Modul merkt sich eine Anmeldung in dieser Datei und löscht sie beim Abmelden. Eine fremde bleibt so unberührt.
    if ($env:USERPROFILE -and (Test-Path -LiteralPath (Join-Path (Join-Path $env:USERPROFILE '.mg') 'mg.authrecord.json'))) {
        $r.Grund = 'Dieses Windows-Konto ist schon bei Microsoft Graph PowerShell angemeldet. Der Sammler würde diese Anmeldung am Ende löschen. Bitte zuerst Disconnect-MgGraph ausführen oder ein anderes Windows-Konto verwenden'; return $r
    }
    Send-Fortschritt 'Wartet auf die Anmeldung'
    if ($script:Abbruch) { $r.Grund = 'Abgebrochen'; return $r }
    $script:Angemeldet = $true; $k = $null
    try { $null = Connect-MgGraph -ContextScope Process -NoWelcome; $k = Get-MgContext } catch { $k = $null }
    if (-not $k -or -not $k.TenantId) { $r.Grund = 'Die Anmeldung bei Microsoft wurde abgebrochen oder ist gescheitert. Verlangte das Fenster eine Genehmigung, fehlt die Zustimmung des Administrators'; return $r }
    $r.MandantId = "$($k.TenantId)"; $r.Rechte = @($k.Scopes)
    $r
}

function Disconnect-Mandant {
    if ($script:Angemeldet) { try { $null = Disconnect-MgGraph } catch { $script:Angemeldet = $false } }
    $script:Angemeldet = $false; $script:Anmeldung = $null
}

# Einzige Stelle mit einer Verbindung ins Internet
function Get-Graph([string]$Pfad) {
    $adresse = "/v1.0/$Pfad"; $zeilen = @(); $seite = 0
    while ($adresse) {
        if ($seite -ge $script:MaxGraphseiten) { throw 'ZuVieleSeiten' }
        $seite++
        Send-Fortschritt 'Fragt Microsoft ab'
        if ($script:Abbruch) { throw 'Abgebrochen' }
        $r = Invoke-MgGraphRequest -Method GET -Uri $adresse -OutputType Hashtable
        if (-not $r.ContainsKey('value')) { return $r }
        $zeilen += @($r['value'])
        $weiter = "$($r['@odata.nextLink'])"; $adresse = ''
        if ($weiter) {
            if ($weiter -notmatch '^https://graph\.microsoft\.com(/v1\.0/\S+)$') { throw 'FremdeFolgeseite' }
            $adresse = $Matches[1]
        }
    }
    @{ value = $zeilen }
}

function Get-Graphgrund($Fehler) {
    $id = "$($Fehler.FullyQualifiedErrorId)"; $code = 0
    if ($id -eq 'Abgebrochen') { return $id }
    if ($id -eq 'ZuVieleSeiten') { return "Mehr als $script:MaxGraphseiten Seiten, nicht gelesen" }
    if ($id -eq 'FremdeFolgeseite') { return 'Die Folgeseite führt nicht zu Microsoft Graph und wurde nicht gelesen' }
    if ($Fehler.Exception.Response.StatusCode) { $code = [int]$Fehler.Exception.Response.StatusCode }
    if ($code -in 401, 403) { return 'Zugriff verweigert, Rolle oder Lizenz fehlt' }
    if ($code -eq 429) { return 'Microsoft nimmt vorübergehend keine Abfragen mehr an' }
    if ($code) { return "Microsoft meldet Fehler $code" }
    Get-Grund $Fehler
}

# Leer, wenn die Anmeldung steht und der Kunde dem Recht zugestimmt hat. Sonst, warum nichts abgefragt wird.
function Get-Anmeldehindernis([string]$Recht, [string]$Muster) {
    if (-not $script:Anmeldung) { $script:Anmeldung = Connect-Mandant }
    if ($script:Anmeldung.Grund) { return $script:Anmeldung.Grund }
    if (@($script:Anmeldung.Rechte -match $Muster).Count -eq 0) { return "Die Zustimmung zum Recht «$Recht» fehlt" }
    ''
}

# Liest mehrere Angaben mit einer Abfrage. Was fehlt, steht als nicht lesbar im Ergebnis.
function Invoke-Entrateil([hashtable]$Stand, [string[]]$Felder, [string]$Titel, [scriptblock]$Aktion) {
    if ($script:Abbruch) { return }
    $grund = 'Angabe nicht lesbar'; $werte = @{}
    try { $werte = & $Aktion } catch { $grund = Get-Graphgrund $_ }
    $fehlt = @()
    foreach ($f in $Felder) { if ($null -eq $werte[$f]) { $fehlt += $f } else { $Stand.Daten[$f] = $werte[$f]; $Stand.Anzahl++ } }
    if ($fehlt.Count) { $Stand.Nicht += $fehlt; $Stand.Gruende += "${Titel}: $grund" }
}

function Test-Gesetzt($Wert) {
    if ($Wert -is [hashtable]) { foreach ($k in $Wert.Keys) { if ($k -notlike '*@odata*' -and (Test-Gesetzt $Wert[$k])) { return $true } }; return $false }
    @($Wert | Where-Object { $null -ne $_ -and "$_" -ne '' }).Count -gt 0
}

function Get-Werte($Liste) { @($Liste | Where-Object { $null -ne $_ -and "$_" -ne '' } | ForEach-Object { "$_" }) }

# Nennt nur die Art einer Einschränkung. Was der Sammler nicht kennt, heisst «Andere» und fällt nie still weg.
function Get-Bedingungsarten($Bedingungen) {
    $arten = @()
    foreach ($k in $Bedingungen.Keys) {
        $w = $Bedingungen[$k]
        if ($k -in 'users', 'clientAppTypes', 'authenticationFlows' -or $k -like '*@odata*') { continue }
        if ($k -eq 'applications') { if (Test-Gesetzt $w['applicationFilter']) { $arten += 'Andere' }; continue }
        if (-not (Test-Gesetzt $w)) { continue }
        if ($k -eq 'locations') { if ((Get-Werte $w.includeLocations) -contains 'All' -and @(Get-Werte $w.excludeLocations).Count -eq 0) { continue }; $arten += 'Orte' }
        elseif ($k -eq 'platforms') { if ((Get-Werte $w.includePlatforms) -contains 'all' -and @(Get-Werte $w.excludePlatforms).Count -eq 0) { continue }; $arten += 'Plattformen' }
        elseif ($k -eq 'devices') { $arten += 'Geräte' }
        elseif ($k -like '*RiskLevels') { $arten += 'Risiko' }
        else { $arten += 'Andere' }
    }
    @($arten | Select-Object -Unique)
}

# Lässt die Stärke nur Verfahren zu, die sich nicht abfischen lassen? Leer, wenn Microsoft die Verfahren nicht nennt.
$script:Resistente = 'windowsHelloForBusiness', 'fido2', 'x509CertificateMultiFactor'
function Get-Resistenz($Staerke) {
    if ("$($Staerke.id)" -eq '00000000-0000-0000-0000-000000000004') { return $true }
    $erlaubt = @(Get-Werte $Staerke.allowedCombinations); if (-not $erlaubt.Count) { return }
    @($erlaubt | Where-Object { $script:Resistente -notcontains $_ }).Count -eq 0
}

# Von Ausnahmen kommt nur die Zahl ins ZIP, nie eine Kennung oder ein Name
function Get-Zugriffsrichtlinie($Richtlinie) {
    $c = $Richtlinie.conditions; $u = $c.users; $a = $c.applications; $g = $Richtlinie.grantControls
    $keine = 'All', 'None', 'GuestsOrExternalUsers'
    $verfahren = @(); if ($c.authenticationFlows) { $verfahren = @(Get-Werte ("$($c.authenticationFlows.transferMethods)" -split '\s*,\s*' | Where-Object { $_ -ne 'none' })) }
    $verlangt = @(); $verknuepfung = ''; $staerke = $false; $resistent = $false
    if ($g) {
        $verlangt = @(Get-Werte $g.builtInControls); $verknuepfung = "$($g.operator)"
        if (Test-Gesetzt $g.termsOfUse) { $verlangt += 'termsOfUse' }
        if (Test-Gesetzt $g.customAuthenticationFactors) { $verlangt += 'custom' }
        # Eine eigene Stärke kann auch ein einzelnes Verfahren zulassen
        if ($g.authenticationStrength) { if ("$($g.authenticationStrength.requirementsSatisfied)" -match 'mfa') { $staerke = $true } else { $verlangt += 'strength' }; $resistent = Get-Resistenz $g.authenticationStrength }
    }
    [ordered]@{
        Name = Get-Bereinigt "$($Richtlinie.displayName)"; Zustand = "$($Richtlinie.state)"; Alle = (Get-Werte $u.includeUsers) -contains 'All'
        Rollen = @(Get-Werte $u.includeRoles); OhneRollen = @(Get-Werte $u.excludeRoles)
        Benutzer = @(Get-Werte $u.includeUsers | Where-Object { $keine -notcontains $_ }).Count; Gruppen = @(Get-Werte $u.includeGroups).Count
        Gaeste = ((Get-Werte $u.includeUsers) -contains 'GuestsOrExternalUsers') -or (Test-Gesetzt $u.includeGuestsOrExternalUsers)
        OhneBenutzer = @(Get-Werte $u.excludeUsers | Where-Object { $keine -notcontains $_ }).Count; OhneGruppen = @(Get-Werte $u.excludeGroups).Count
        OhneGaeste = ((Get-Werte $u.excludeUsers) -contains 'GuestsOrExternalUsers') -or (Test-Gesetzt $u.excludeGuestsOrExternalUsers)
        AlleAnwendungen = (Get-Werte $a.includeApplications) -contains 'All'; OhneAnwendungen = @(Get-Werte $a.excludeApplications | Where-Object { $_ -ne 'None' }).Count
        Programme = @(Get-Werte $c.clientAppTypes); Verfahren = $verfahren; Bedingungen = @(Get-Bedingungsarten $c)
        Verknuepfung = $verknuepfung; Verlangt = $verlangt; Staerke = $staerke; Resistent = $resistent
    }
}

function Read-Entra {
    $hindernis = Get-Anmeldehindernis 'Policy.Read.All' '^Policy\.Read\.All$'
    if ($hindernis) { return New-NichtGelesen $hindernis }
    $stand = @{ Nicht = @(); Gruende = @(); Anzahl = 0; Daten = [ordered]@{ MandantId = $script:Anmeldung.MandantId; Modul = $script:Anmeldung.Modul } }
    Invoke-Entrateil $stand 'Sicherheitsstandards' 'Sicherheitsstandards' { @{ Sicherheitsstandards = (Get-Graph 'policies/identitySecurityDefaultsEnforcementPolicy').isEnabled } }
    Invoke-Entrateil $stand 'Richtlinien' 'Bedingter Zugriff' { $r = Get-Graph 'identity/conditionalAccess/policies'; @{ Richtlinien = @(foreach ($p in $r.value) { Get-Zugriffsrichtlinie $p }) } }
    Invoke-Entrateil $stand 'Sms', 'Anruf', 'Umstellung' 'Anmeldeverfahren' {
        $r = Get-Graph 'policies/authenticationMethodsPolicy'; $w = @{ Umstellung = "$($r.policyMigrationState)" }
        foreach ($v in $r.authenticationMethodConfigurations) { if ($v.id -eq 'Sms') { $w.Sms = $v.state -eq 'enabled' } elseif ($v.id -eq 'Voice') { $w.Anruf = $v.state -eq 'enabled' } }
        $w
    }
    Invoke-Entrateil $stand 'AppsRegistrieren', 'MandantenErstellen', 'Zustimmung', 'Einladen', 'Gastrolle' 'Rechte von Benutzern und Gästen' {
        $r = Get-Graph 'policies/authorizationPolicy'; $b = $r.defaultUserRolePermissions
        @{ AppsRegistrieren = $b.allowedToCreateApps; MandantenErstellen = $b.allowedToCreateTenants; Einladen = $r.allowInvitesFrom; Gastrolle = $r.guestUserRoleId
            Zustimmung = $(if ($b -and $null -ne $b.permissionGrantPoliciesAssigned) { , @(Get-Werte $b.permissionGrantPoliciesAssigned) }) }
    }
    if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
    New-Ergebnis $stand.Daten $stand.Anzahl $stand.Nicht ($stand.Gruende -join '. ')
}

# Nennt nur Konten mit Namen, die eine Regel betrifft: globale Administratoren, Gäste und synchronisierte Konten. Die übrigen erhalten eine Nummer.
function Get-Rolleninhaber($Zeile, [bool]$Abrufbar) {
    $p = $Zeile.principal; $art = 'Unbekannt'; $aktiv = $null; $gast = $null; $sync = $null; $name = Get-KontoNummer "$($Zeile.principalId)"
    if ($p) { switch ("$($p['@odata.type'])") { '#microsoft.graph.user' { $art = 'Benutzer' } '#microsoft.graph.group' { $art = 'Gruppe' } '#microsoft.graph.servicePrincipal' { $art = 'Anwendung' } } }
    $ganz = "$($Zeile.directoryScopeId)" -eq '/'
    # Ohne Leserecht liefert Microsoft nur die Kennung. Ein leeres Feld heisst dann nicht «nein».
    if ($art -eq 'Benutzer' -and $p.userPrincipalName) {
        if ($null -ne $p.accountEnabled) { $aktiv = [bool]$p.accountEnabled }
        if ($p.userType) { $gast = $p.userType -eq 'Guest' }
        # Bei Konten, die nie synchronisiert wurden, ist das Feld da, aber leer
        if ($p.ContainsKey('onPremisesSyncEnabled')) { $sync = [bool]$p.onPremisesSyncEnabled }
        if ($ganz -and ($gast -or $sync -or $Zeile.roleDefinitionId -eq $script:GlobalerAdmin)) { $name = "$($p.userPrincipalName)" }
    }
    [ordered]@{ Rolle = "$($Zeile.roleDefinitionId)"; Art = $art; Name = $name; Aktiv = $aktiv; Gast = $gast; Synchronisiert = $sync; Abrufbar = $Abrufbar; Mandantweit = $ganz }
}

function Read-EntraRollen {
    $hindernis = Get-Anmeldehindernis 'RoleManagement.Read.Directory' '^RoleManagement\.Read(Write)?\.(Directory|All)$'
    if ($hindernis) { return New-NichtGelesen $hindernis }
    $gruende = @(); $abrufbare = @(); $gelesen = $true; $schon = @{}; $liste = @()
    try { $feste = @((Get-Graph 'roleManagement/directory/roleAssignments?$expand=principal').value) } catch { return New-NichtGelesen (Get-Graphgrund $_) }
    try { $abrufbare = @((Get-Graph 'roleManagement/directory/roleEligibilitySchedules?$expand=principal').value) } catch { $gelesen = $false; $gruende += "Abrufbare Rollen (Privileged Identity Management): $(Get-Graphgrund $_)" }
    if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
    foreach ($teil in @{ Zeilen = $feste; Abrufbar = $false }, @{ Zeilen = $abrufbare; Abrufbar = $true }) {
        foreach ($z in $teil.Zeilen) {
            if (-not $z -or $script:HoheRollen -notcontains $z.roleDefinitionId) { continue }
            $k = Get-Rolleninhaber $z $teil.Abrufbar
            $schluessel = "$($k.Rolle) $($z.principalId) $($k.Mandantweit)"
            # Steht eine abrufbare Rolle auch in der festen Liste, ist sie vermutlich gerade abgerufen, also nicht dauerhaft
            if (-not $schon.ContainsKey($schluessel)) { $schon[$schluessel] = $k; $liste += $k } elseif ($k.Abrufbar) { $schon[$schluessel].Abrufbar = $true }
        }
    }
    $verborgen = @($liste | Where-Object { $_.Art -eq 'Unbekannt' -or ($_.Art -eq 'Benutzer' -and $null -eq $_.Aktiv) } | ForEach-Object { $_.Name } | Select-Object -Unique).Count
    if ($verborgen) { $gruende += "$(Get-Anzahltext $verborgen 'Konto' 'Konten') ohne lesbare Angaben" }
    New-Ergebnis ([ordered]@{ AbrufbareGelesen = $gelesen; Zuweisungen = @($liste) }) $liste.Count @() ($gruende -join '. ')
}

# Anwendungen mit gültigem Geheimnis oder Zertifikat. Ins ZIP kommen nur Name, Zahl und Dauer. Kennung, Hinweis und Schlüssel bleiben weg.
function Read-EntraAnwendungen {
    $hindernis = Get-Anmeldehindernis 'Application.Read.All' '^(Application\.Read(Write)?|Directory\.Read(Write)?)\.All$'
    if ($hindernis) { return New-NichtGelesen "$hindernis. Dieses Recht ist freiwillig" }
    try { $alle = @((Get-Graph 'applications?$select=displayName,passwordCredentials,keyCredentials&$top=999').value) } catch { return New-NichtGelesen (Get-Graphgrund $_) }
    if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
    $jetzt = Get-Date; $liste = @()
    foreach ($a in $alle) {
        if (-not $a) { continue }
        $geheim = @($a.passwordCredentials | Where-Object { $_ -and (-not $_.endDateTime -or [datetime]$_.endDateTime -gt $jetzt) }).Count; $tage = $null
        foreach ($z in @($a.keyCredentials | Where-Object { $_ -and $_.startDateTime -and $_.endDateTime -and [datetime]$_.endDateTime -gt $jetzt })) {
            $n = [int]([datetime]$z.endDateTime - [datetime]$z.startDateTime).TotalDays; if ($null -eq $tage -or $n -gt $tage) { $tage = $n }
        }
        if ($geheim -or $null -ne $tage) { $liste += [ordered]@{ Name = Get-Bereinigt "$($a.displayName)"; Geheimnisse = $geheim; ZertifikatTage = $tage } }
    }
    New-Ergebnis ([ordered]@{ Gezaehlt = $alle.Count; Anwendungen = $liste }) $alle.Count @() ''
}

# =====================================================================
# Lesen: Citrix Monitor Service. Nur GET, nur zum Delivery Controller im Netz des Kunden
# =====================================================================

$script:MaxSeiten = 1000
$script:MaxWorker = 500
$script:Guid = '^[0-9A-Fa-f]{8}(-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12}$'

# Adressen von Citrix Cloud liegen im Internet
function Test-CitrixCloud([string]$Name) { $Name -match '(^|\.)(cloud\.com|cloud\.us|citrix\.com|citrix\.jp|citrixworkspacesapi\.net)\.?$' }

# Ein Name im Internet wäre sonst schnell getippt: nur kurze Namen, die eigene Domäne und private Adressen
function Test-ImNetz([string]$Name) {
    if ($Name -match '^(10|172\.(1[6-9]|2\d|3[01])|192\.168)(\.\d{1,3}){2,3}$' -and $Name -match '^\d+(\.\d+){3}$') { return $true }
    if ($Name -notmatch '\.') { return ($Name -match '[A-Za-z]' -and $Name -notmatch '^0x[0-9a-f]+$') }
    [bool]($env:USERDNSDOMAIN -and $Name.ToUpper().EndsWith(".$env:USERDNSDOMAIN".ToUpper()))
}

# Private Adressen, das eigene Gerät und Adressen, die nur im selben Netzabschnitt gelten. Alles andere kann im Internet liegen.
function Test-PrivateAdresse([string]$Ip) {
    if ($Ip -match '^\d{1,3}(\.\d{1,3}){3}$') { return $Ip -match '^(10|127|172\.(1[6-9]|2\d|3[01])|192\.168)\.' }
    $Ip -match '^(f[cd][0-9a-f]{2}|fe[89ab][0-9a-f]):[0-9a-f:]*(%\w+)?$' -or $Ip -eq '::1'
}

# Adressen, die DNS zu einem Namen nennt. Leer, wenn es den Namen nicht gibt.
function Get-Adressen([string]$Name) {
    try { @(Resolve-DnsName -Name $Name | Where-Object { "$($_.Type)" -match '^A(AAA)?$' } | ForEach-Object { "$($_.IPAddress)" }) } catch { @() }
}

# Viele Firmen geben ihren Servern neben der privaten IPv4-Adresse eine öffentliche IPv6-Adresse. Gibt es eine IPv4-Adresse,
# entscheidet deshalb bei Namen der eigenen Domäne sie. Bei allen anderen muss jede Adresse privat sein.
function Test-NurPrivat([string[]]$Adressen, [bool]$Eigene) {
    $v4 = @($Adressen | Where-Object { $_ -match '^\d{1,3}(\.\d{1,3}){3}$' }); if ($Eigene -and $v4.Count) { $Adressen = $v4 }
    @($Adressen).Count -gt 0 -and @($Adressen | Where-Object { -not (Test-PrivateAdresse $_) }).Count -eq 0
}

# Leer heisst erlaubt. Eine Freigabe darf anders heissen als die eigene Domäne, wenn ihr Name nur auf private Adressen zeigt.
function Get-Netzfehler([string]$Name, [string]$Was) {
    if ($Was -ne 'Freigabe' -and -not (Test-ImNetz $Name)) { return "«$Name» steht nicht im Netz des Kunden. Bitte den vollen Namen in der eigenen Domäne, den kurzen Namen ohne Domäne oder eine private IP-Adresse angeben." }
    if (Test-PrivateAdresse $Name) { return '' }
    $adressen = @()
    if ($Name -notmatch '^[\d.]+$') { $adressen = @(Get-Adressen $Name) }
    if (Test-NurPrivat $adressen (Test-ImNetz $Name)) { return '' }
    if ($Name -match '\.core\.') { return "Azure Files liest der Sammler nur über einen privaten Endpunkt. «$Name» zeigt ins Internet oder liess sich nicht auflösen." }
    "Der Sammler liest nur im Netz des Kunden. «$Name» zeigt ins Internet oder liess sich nicht auflösen."
}

# Gilt nur für diesen Prozess: kein Umweg über einen Proxy, und TLS 1.2 auch auf älteren Systemen
function Set-Direktverbindung {
    [Net.WebRequest]::DefaultWebProxy = $null
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor 3072
}

# Einzige Stelle mit Netzzugriff
function Get-CitrixSeite([string]$Basis, [string]$Abfrage) {
    # Ab PowerShell 6 zwei eigene Schalter. Die Anmeldung mit dem Windows-Konto schickt auch über HTTP kein Kennwort.
    $direkt = @{}; if ($PSVersionTable.PSVersion.Major -ge 6) { $direkt = @{ NoProxy = $true; AllowUnencryptedAuthentication = ($Basis -like 'http:*') } }
    foreach ($versuch in 1, 2) {
        try { $r = Invoke-WebRequest -Uri "$Basis$Abfrage" -Method Get -UseBasicParsing -UseDefaultCredentials -MaximumRedirection 0 -TimeoutSec 60 @direkt; break }
        catch {
            if ($versuch -eq 2 -or $_.Exception.Response.StatusCode -ne 429) { throw }
            Start-Sleep -Seconds 10
        }
    }
    if ($r.StatusCode -ne 200) { throw 'MaximumRedirectExceeded' }
    # Windows PowerShell liest ohne Angabe des Servers nicht als UTF-8. Umlaute gingen sonst verloren.
    [Text.Encoding]::UTF8.GetString($r.RawContentStream.ToArray()) -replace '^\uFEFF', ''
}

$script:HttpsAbbruch = 'Der Delivery Controller bricht die Verbindung ab'; $script:OhneMonitor = 'Citrix Monitor Service auf diesem System nicht vorhanden'
function Get-Netzgrund($Fehler) {
    $code = 0; if ($Fehler.Exception.Response.StatusCode) { $code = [int]$Fehler.Exception.Response.StatusCode }
    $art = "$($Fehler.FullyQualifiedErrorId) $($Fehler.Exception.Status) $($Fehler.Exception.HttpRequestError)"
    if ($code -in 401, 403) { return 'Leserolle in Citrix fehlt' }
    if ($code -eq 404) { return $script:OhneMonitor }
    if ($code -eq 429) { return 'Der Delivery Controller nimmt vorübergehend keine Abfragen mehr an' }
    if (($code -ge 300 -and $code -lt 400) -or $art -match 'MaximumRedirect') { return 'Der Delivery Controller leitet um. Umleitungen werden nicht verfolgt' }
    if ($code) { return "Der Delivery Controller meldet Fehler $code" }
    if ($art -match 'TrustFailure|SecureChannel|SecureConnection') { return 'Dem Zertifikat des Delivery Controllers wird nicht vertraut, oder es nennt einen anderen Namen. Bitte den vollen Namen aus dem Zertifikat angeben. Was sonst hilft, steht in LIESMICH.txt unter «Delivery Controller»' }
    if ($art -match 'NameResolution') { return 'Delivery Controller nicht gefunden' }
    if ($art -match 'ConnectFailure|ConnectionError') { return 'Delivery Controller nicht erreichbar' }
    if ($art -match 'SendFailure|ReceiveFailure|ConnectionClosed|KeepAliveFailure') { return $script:HttpsAbbruch }
    if ($art -match 'Timeout') { return 'Delivery Controller antwortet nicht rechtzeitig' }
    Get-Grund $Fehler
}

# Liest alle Seiten einer Liste. Was bis zu einem Fehler gelesen wurde, bleibt, zusammen mit dem Grund.
function Get-CitrixListe([string]$Basis, [string]$Abfrage, [string]$Titel) {
    $r = @{ Zeilen = @(); Grund = '' }; $seite = 0; $menge = $Abfrage -replace '\W.*$', ''
    while ($Abfrage) {
        if ($seite -ge $script:MaxSeiten) { $r.Grund = "${Titel}: abgeschnitten nach $seite Seiten, $($r.Zeilen.Count) Einträge gelesen"; break }
        $seite++
        Send-Fortschritt "Liest $Titel, Seite $seite"
        if ($script:Abbruch) { break }
        try { $antwort = ConvertFrom-Json (Get-CitrixSeite $Basis $Abfrage) } catch { $r.Grund = "${Titel}: $(Get-Netzgrund $_)"; break }
        $r.Zeilen += @($antwort.value)
        $weiter = "$($antwort.'@odata.nextLink')"; $Abfrage = ''
        if ($weiter) {
            # Citrix nennt sich dort oft anders als angegeben. Gelesen wird nur der Teil nach «Data/», immer beim gleichen Server.
            if ($weiter -match "^(?:https?://[^/?#]+/Citrix/Monitor/OData/v4/Data/)?($menge(?:\(\))?\?\S+)$") { $Abfrage = $Matches[1] }
            else { $r.Grund = "${Titel}: Folgeseite nicht erkannt und nicht gelesen" }
        }
    }
    $r
}

function Get-Zehntel($Zahl) { [long]($Zahl * 10) / 10 }
function Get-Median($Werte) {
    $s = @($Werte | Sort-Object)
    if (-not $s.Count) { return $null }
    $m = ($s.Count - $s.Count % 2) / 2
    if ($s.Count % 2) { return [long]$s[$m] }
    [long](($s[$m - 1] + $s[$m]) / 2)
}
# Wert, den neun von zehn nicht überschreiten
function Get-P90($Werte) {
    $s = @($Werte | Sort-Object)
    if (-not $s.Count) { return $null }
    # Aufrunden ohne [math], das der Constrained Language Mode sperrt
    $n = $s.Count * 9 + 9; [long]$s[($n - $n % 10) / 10 - 1]
}
function Get-Hoechster($Werte) {
    $h = $null
    foreach ($w in $Werte) { if ($null -ne $w -and ($null -eq $h -or $w -gt $h)) { $h = $w } }
    $h
}

# Früheste und späteste Zeit, in Ortszeit
function Get-Spanne($Zeiten) {
    $s = @($Zeiten | Sort-Object); if (-not $s.Count) { return $null, $null }
    Get-Einfach $s[0].ToLocalTime(); Get-Einfach $s[-1].ToLocalTime()
}

# Mit Beginn und Ende, sonst eine fertige Dauer in Millisekunden
$script:Phasen = @(
    @{ Name = 'Brokering'; Dauer = 'BrokeringDuration' }
    @{ Name = 'Start der Maschine'; Feld = 'VMStart' }
    @{ Name = 'HDX-Verbindung'; Feld = 'Hdx' }
    @{ Name = 'Authentifizierung'; Dauer = 'AuthenticationDuration' }
    @{ Name = 'Gruppenrichtlinien'; Feld = 'Gpo' }
    @{ Name = 'Anmeldeskripte'; Feld = 'LogOnScripts' }
    @{ Name = 'Profil laden'; Feld = 'ProfileLoad' }
    @{ Name = 'Interaktive Sitzung'; Feld = 'Interactive' }
)
function Get-Phasenfelder($Phase) { if ($Phase.Dauer) { $Phase.Dauer } else { "$($Phase.Feld)StartDate"; "$($Phase.Feld)EndDate" } }
function Get-Phasendauern($Phase, $Verbindungen) {
    $von, $bis = @(Get-Phasenfelder $Phase)
    foreach ($v in $Verbindungen) {
        $ms = $v.$von
        if ($bis) { $ms = $null; if ($v.$von -and $v.$bis) { $ms = ([datetime]$v.$bis - [datetime]$v.$von).TotalMilliseconds } }
        if ($null -ne $ms -and $ms -ge 0) { [long]$ms }
    }
}

function Get-Workerstunden($Werte) {
    $proStunde = @{}
    foreach ($w in $Werte) {
        # Citrix liefert UTC
        $h = ([datetime]$w.SummaryDate).ToLocalTime().Hour
        $speicher = $null; if ($null -ne $w.AvgUsedMemory -and $w.AvgTotalMemory -gt 0) { $speicher = 100 * $w.AvgUsedMemory / $w.AvgTotalMemory }
        if (-not $proStunde.ContainsKey($h)) { $proStunde[$h] = @() }
        $proStunde[$h] += @{ Cpu = $w.AvgPercentCpu; Speicher = $speicher }
    }
    foreach ($h in @($proStunde.Keys | Sort-Object)) {
        $r = [ordered]@{ Stunde = $h; Anzahl = $proStunde[$h].Count }
        foreach ($art in 'Cpu', 'Speicher') {
            $zahlen = @($proStunde[$h] | ForEach-Object { $_[$art] } | Where-Object { $null -ne $_ })
            $summe = 0; foreach ($z in $zahlen) { $summe += $z }
            $r[$art] = $null; $r["${art}Max"] = $null
            if ($zahlen.Count) { $r[$art] = [int]($summe / $zahlen.Count); $r["${art}Max"] = [int](Get-Hoechster $zahlen) }
        }
        $r
    }
}

$script:NurImNetz = 'Der Delivery Controller muss im Netz des Kunden stehen. Bitte den vollen Namen in der eigenen Domäne, den kurzen Namen ohne Domäne oder eine private IP-Adresse angeben.'

# Prüft den Namen und liest, welche Felder diese Version kennt
function Get-Citrixzugang([string]$Controller) {
    if (Test-CitrixCloud $Controller) { return @{ Grund = 'Citrix Cloud liegt im Internet und wird nicht abgefragt' } }
    if (-not (Test-ImNetz $Controller)) { return @{ Grund = $script:NurImNetz } }
    $netz = Get-Netzfehler $Controller 'Controller'; if ($netz) { return @{ Grund = $netz } }
    try { Set-Direktverbindung } catch { return @{ Grund = Get-Grund $_ } }

    # Zuerst verschlüsselt. Ab Werk bietet Citrix den Monitor Service aber nur über HTTP an: Auf Port 443 antwortet dann niemand,
    # die Verbindung bricht ab, oder der Controller kennt die Adresse nicht. Nie bei einem Fehler mit dem Zertifikat.
    $basis = "https://$Controller/Citrix/Monitor/OData/v4/Data/"; $schema = $null
    try {
        try { $schema = [xml](Get-CitrixSeite $basis '$metadata') }
        catch {
            if ((Get-Netzgrund $_) -notin 'Delivery Controller nicht erreichbar', $script:HttpsAbbruch, $script:OhneMonitor) { throw }
            $basis = $basis -replace '^https', 'http'
            $schema = [xml](Get-CitrixSeite $basis '$metadata')
        }
    }
    catch { return @{ Grund = Get-Netzgrund $_ } }
    $kennt = @{}
    foreach ($s in $schema.Edmx.DataServices.Schema) { foreach ($t in $s.EntityType) { if ($t.Name) { $kennt[$t.Name] = @($t.Property | ForEach-Object { $_.Name }) } } }
    @{ Grund = ''; Basis = $basis; Kennt = $kennt }
}

# Maschinen aus Gruppen mit mehreren Sitzungen. Persönliche Arbeitsplätze heissen oft wie ihre Benutzer und werden nur gezählt.
# Mit -FuerSuche nennt «Ausschluss» ihre Namen, damit sie nicht über das Active Directory doch in die Vorschläge kommen.
function Get-CitrixMaschinen([string]$Basis, $Kennt, [switch]$FuerSuche) {
    $r = @{ Maschinen = @(); Einzeln = 0; Ausschluss = @(); Gruppen = @{}; Grund = '' }
    if ($Kennt['DesktopGroup'] -notcontains 'SessionSupport') { $r.Grund = 'Diese Version von Citrix nennt nicht, welche Gruppen mehrere Sitzungen erlauben. Worker nicht gelesen'; return $r }
    if ($script:Abbruch) { return $r }
    $aktiv = ''; if ($Kennt['DesktopGroup'] -contains 'LifecycleState') { $aktiv = '$filter=LifecycleState%20eq%200&' }
    $liste = Get-CitrixListe $Basis "DesktopGroups?$aktiv`$select=Id,Name,SessionSupport" 'Bereitstellungsgruppen'; $r.Grund = $liste.Grund
    $aktiv = ''; if ($Kennt['Machine'] -contains 'LifecycleState') { $aktiv = '%20and%20LifecycleState%20eq%200' }
    foreach ($g in $liste.Zeilen) {
        if ("$($g.Id)" -notmatch $script:Guid) { continue }
        $mehrere = "$($g.SessionSupport)" -in '2', 'MultiSession'; $felder = 'Id'; if ($mehrere -or $FuerSuche) { $felder = 'Id,DnsName' }
        $r.Gruppen["$($g.Id)"] = @{ Art = $(if ($mehrere) { 'Mehrere' } else { 'Persönlich' }); Name = $(if ($mehrere) { Get-Bereinigt "$($g.Name)" }) }
        $teil = Get-CitrixListe $Basis "Machines?`$filter=DesktopGroupId%20eq%20$($g.Id)$aktiv&`$select=$felder" 'Maschinen'
        if ($script:Abbruch) { break }
        if ($teil.Grund) { $r.Grund = $teil.Grund }
        if (-not $mehrere) {
            $r.Einzeln += $teil.Zeilen.Count
            if ($FuerSuche) { $r.Ausschluss += @($teil.Zeilen | Where-Object { $_.DnsName } | ForEach-Object { Get-Systemname "$($_.DnsName)" }) }
            continue
        }
        foreach ($m in $teil.Zeilen) { if ($m.DnsName -and "$($m.Id)" -match $script:Guid) { $r.Maschinen += @{ Id = "$($m.Id)"; Name = Get-Systemname "$($m.DnsName)"; Adresse = "$($m.DnsName)"; Gruppe = Get-Bereinigt "$($g.Name)" } } }
    }
    $r
}

# Tagessummen von Citrix, ohne Benutzer. Ausfälle von Maschinen bleiben weg: Dort nennt Citrix Höchstwerte statt Summen.
function Read-CitrixVerbindungen([string]$Basis, $Kennt, [string]$Ab, $Gruppen) {
    $r = @{ Daten = $null; Nicht = @('Verbindungen'); Grund = '' }; $tage = "Granularity%20eq%201440%20and%20SummaryDate%20ge%20$Ab"
    $felder = 'SummaryDate', 'DesktopGroupId', 'FailureCategory', 'FailureCode', 'FailureCount'
    if (@($felder + 'Granularity' | Where-Object { $Kennt['FailureLogSummary'] -notcontains $_ }).Count) { $r.Grund = 'Diese Version von Citrix nennt keine gescheiterten Verbindungen'; return $r }
    $fehler = Get-CitrixListe $Basis "FailureLogSummaries?`$filter=$tage&`$select=$($felder -join ',')" 'Gescheiterte Verbindungen'
    # Halb gelesen sähe es besser aus, als es ist
    if ($fehler.Grund) { $r.Grund = $fehler.Grund; return $r }
    $anmeldungen = @{ Zeilen = @(); Grund = 'Anzahl Verbindungen: Diese Version von Citrix nennt sie nicht' }; $felder = 'SummaryDate', 'DesktopGroupId', 'TotalLogOnCount'
    if (-not @($felder + 'Granularity' | Where-Object { $Kennt['SessionActivitySummary'] -notcontains $_ }).Count) {
        $anmeldungen = Get-CitrixListe $Basis "SessionActivitySummaries?`$filter=$tage&`$select=$($felder -join ',')" 'Anzahl Verbindungen'
    }
    $gezaehlt = -not $anmeldungen.Grund
    if ($gezaehlt -and -not ($fehler.Zeilen.Count + $anmeldungen.Zeilen.Count)) { $r.Grund = 'Keine Tageswerte zu Verbindungen gespeichert'; return $r }

    # Gruppen, die es nicht mehr gibt, bleiben ohne Namen: Es könnten persönliche Arbeitsplätze sein
    $summen = @{}; $gesamt = 0; $zeiten = @(); $unklar = @(); $ohneArt = 0
    foreach ($z in @($fehler.Zeilen) + @($anmeldungen.Zeilen | Where-Object { $gezaehlt })) {
        $g = $Gruppen["$($z.DesktopGroupId)"]; if (-not $g) { $g = @{ Art = 'Unbekannt'; Name = '' } }
        $schluessel = "$($g.Art) $($g.Name)"
        if (-not $summen.ContainsKey($schluessel)) { $summen[$schluessel] = @{ Art = $g.Art; Name = $g.Name; Anmeldungen = 0; Fehler = @{} } }
        $s = $summen[$schluessel]; $tag = $null; if ($z.SummaryDate) { $tag = [datetime]$z.SummaryDate; $zeiten += $tag }
        if ($null -ne $z.TotalLogOnCount) { if ($z.TotalLogOnCount -gt 0) { $s.Anmeldungen += $z.TotalLogOnCount; $gesamt += $z.TotalLogOnCount }; continue }
        if ("$($z.FailureCategory)" -in '2', 'Machine' -or ($null -ne $z.FailureCount -and -not ($z.FailureCount -gt 0))) { continue }
        # Citrix kennt die Art selbst nicht: nicht mitgezählt, aber genannt
        if ("$($z.FailureCategory)" -in '0', 'Unknown') { $ohneArt += $z.FailureCount; continue }
        # Was sich nicht zuordnen lässt, darf nicht still fehlen: Der Anteil sähe sonst besser aus, als er ist
        if ("$($z.FailureCategory)" -notin '1', 'Connection' -or $null -eq $z.FailureCount -or "$($z.FailureCode)" -notmatch '^\d{1,6}$') { $unklar += (@($z.FailureCategory, $z.FailureCode, $z.FailureCount) | ForEach-Object { if ("$_" -match '^\w{1,40}$') { "$_" } else { '?' } }) -join '/'; continue }
        $code = [int]$z.FailureCode
        if (-not $s.Fehler.ContainsKey($code)) { $s.Fehler[$code] = @{ Anzahl = 0; Letztes = $null } }
        $f = $s.Fehler[$code]; $f.Anzahl += $z.FailureCount; if ($tag -and (-not $f.Letztes -or $tag -gt $f.Letztes)) { $f.Letztes = $tag }
    }
    if ($unklar.Count) { $r.Grund = "Gescheiterte Verbindungen: Angaben von Citrix nicht verständlich, Art/Code/Anzahl zum Beispiel $($unklar[0])"; return $r }
    $zeilen = @(foreach ($schluessel in @($summen.Keys | Sort-Object)) {
            $s = $summen[$schluessel]; $z = [ordered]@{ Art = $s.Art }; if ($s.Name) { $z.Gruppe = $s.Name }
            $z.Anmeldungen = $(if ($gezaehlt) { $s.Anmeldungen })
            $z.Fehler = @($s.Fehler.Keys | Sort-Object | ForEach-Object { [ordered]@{ Code = $_; Anzahl = $s.Fehler[$_].Anzahl; Letztes = $(if ($s.Fehler[$_].Letztes) { Get-Einfach $s.Fehler[$_].Letztes }) } })
            $z
        })
    $r.Nicht = @(); if (-not $gezaehlt) { $r.Nicht = @('Verbindungen/Anmeldungen'); $r.Grund = $anmeldungen.Grund }
    if ($ohneArt) { $r.Nicht += 'Verbindungen/OhneArt'; $r.Grund = @(@($r.Grund, "Gescheiterte Verbindungen: $ohneArt ohne Angabe der Art, nicht mitgezählt") | Where-Object { $_ }) -join '. ' }
    $von = $null; $bis = $null; if ($zeiten.Count) { $von, $bis = Get-Spanne $zeiten }
    $r.Daten = [ordered]@{ Von = $von; Bis = $bis; Anmeldungen = $(if ($gezaehlt) { $gesamt }); Gruppen = $zeilen }
    $r
}

function Read-Citrix([string]$Controller) {
    $zugang = Get-Citrixzugang $Controller; if ($zugang.Grund) { return New-NichtGelesen $zugang.Grund }
    $basis = $zugang.Basis; $kennt = $zugang.Kennt

    $jetzt = Get-Date; $ab = $jetzt.Date.AddDays(-30)
    $abText = $ab.ToUniversalTime().ToString('yyyy-MM-ddTHH\:mm\:ss', $script:Fest) + 'Z'
    $gruende = @(); $nicht = @(); $ohneFeld = @()

    # Gesamtdauer aus den Sitzungen, Phasen aus deren Verbindungen ohne Wiederverbindungen
    $sitzungen = Get-CitrixListe $basis "Sessions?`$filter=StartDate%20ge%20$abText&`$select=StartDate,LogOnDuration&`$orderby=StartDate%20desc" 'Anmeldungen'
    $gruende += $sitzungen.Grund
    $gueltig = @($sitzungen.Zeilen | Where-Object { $null -ne $_.LogOnDuration -and $_.LogOnDuration -ge 0 })
    $dauern = @($gueltig | ForEach-Object { $_.LogOnDuration }); $zeiten = @($gueltig | Where-Object { $_.StartDate } | ForEach-Object { [datetime]$_.StartDate })
    $bekannt = @($script:Phasen | Where-Object { @(Get-Phasenfelder $_ | Where-Object { $kennt['Connection'] -notcontains $_ }).Count -eq 0 })
    $felder = @('IsReconnect') + @($bekannt | ForEach-Object { Get-Phasenfelder $_ })
    $verbindungen = @{ Zeilen = @(); Grund = '' }
    if (-not $script:Abbruch) { $verbindungen = Get-CitrixListe $basis "Connections?`$filter=CreatedDate%20ge%20$abText&`$select=$($felder -join ',')&`$orderby=CreatedDate%20desc" 'Phasen der Anmeldung' }
    $gruende += $verbindungen.Grund
    $erste = @($verbindungen.Zeilen | Where-Object { $_.IsReconnect -ne $true })
    $phasen = @(foreach ($p in $script:Phasen) {
            $ms = @()
            if (@($bekannt | ForEach-Object { $_.Name }) -contains $p.Name) { $ms = @(Get-Phasendauern $p $erste) }
            else { $nicht += "Anmeldung/$($p.Name)"; $ohneFeld += $p.Name }
            [ordered]@{ Name = $p.Name; Anzahl = $ms.Count; MedianMs = Get-Median $ms }
        })
    if ($ohneFeld.Count) { $gruende += "Diese Version von Citrix liefert keine Werte zu: $($ohneFeld -join ', ')" }

    $worker = @(); $gelesen = 0; $messzeiten = @()
    $park = Get-CitrixMaschinen $basis $kennt; $maschinen = $park.Maschinen; $einzeln = $park.Einzeln; $luecke = $park.Grund
    # Stunden, in denen die Maschine aus war, drücken sonst den Schnitt
    $an = ''; if ($kennt['ResourceUtilizationSummary'] -contains 'UptimeInMinutes') { $an = '%20and%20UptimeInMinutes%20gt%200' }
    foreach ($m in @($maschinen | Sort-Object { $_.Name })) {
        if ($script:Abbruch) { break }
        $grund = "Grenze von $script:MaxWorker Workern erreicht"
        if ($gelesen -lt $script:MaxWorker) {
            $liste = Get-CitrixListe $basis "ResourceUtilizationSummary?`$filter=MachineId%20eq%20$($m.Id)%20and%20Granularity%20eq%2060%20and%20SummaryDate%20ge%20$abText$an&`$select=SummaryDate,AvgPercentCpu,AvgUsedMemory,AvgTotalMemory,TotalSessionCount" "Auslastung $($gelesen + 1) von $($maschinen.Count)"
            $grund = $liste.Grund -replace '^[^:]*: ', ''
        }
        # Halb gelesene Worker sähen ruhiger aus, als sie sind
        if ($grund) { $luecke = "Auslastung: $gelesen von $($maschinen.Count) Workern gelesen. $grund"; break }
        $gelesen++
        if (-not $liste.Zeilen.Count) { continue }
        $messzeiten += @($liste.Zeilen | ForEach-Object { [datetime]$_.SummaryDate })
        $stunden = @(Get-Workerstunden $liste.Zeilen)
        $worker += [ordered]@{ Name = $m.Name; Gruppe = $m.Gruppe; SitzungenMax = Get-Hoechster @($liste.Zeilen | ForEach-Object { $_.TotalSessionCount })
            CpuMax = Get-Hoechster @($stunden | ForEach-Object { $_.CpuMax }); SpeicherMax = Get-Hoechster @($stunden | ForEach-Object { $_.SpeicherMax }); Stunden = $stunden }
    }
    $tage = @{ Daten = $null; Nicht = @(); Grund = '' }; if (-not $script:Abbruch) { $tage = Read-CitrixVerbindungen $basis $kennt $abText $park.Gruppen }
    if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
    $gruende += $luecke; $gruende += $tage.Grund; $nicht += $tage.Nicht

    $daten = [ordered]@{ Von = Get-Einfach $ab; Bis = Get-Einfach $jetzt; Verschluesselt = ($basis -like 'https:*') }
    # Citrix behält je nach Lizenz nur wenige Tage. Gezeigt wird, was wirklich gelesen wurde.
    if ($messzeiten.Count) { $daten.AuslastungVon, $daten.AuslastungBis = Get-Spanne $messzeiten }
    if ($einzeln) { $daten.Einzelplaetze = $einzeln }
    if ($dauern.Count) { $von, $bis = Get-Spanne $zeiten; $daten.Anmeldung = [ordered]@{ Von = $von; Bis = $bis; Anzahl = $dauern.Count; MedianMs = Get-Median $dauern; P90Ms = Get-P90 $dauern; Phasen = $phasen } }
    else { $nicht += 'Anmeldung'; if (-not $sitzungen.Grund) { $gruende += 'Keine Anmeldungen in den letzten 30 Tagen' } }
    if ($worker.Count) { $daten.Worker = $worker }
    else {
        $nicht += 'Worker'
        if (-not $luecke) { if ($einzeln -and -not $maschinen.Count) { $gruende += 'Nur persönliche Arbeitsplätze gefunden. Sie werden gezählt, ihre Auslastung wird nicht gelesen' } else { $gruende += 'Keine Stundenwerte zur Auslastung gespeichert' } }
    }
    if ($tage.Daten) { $daten.Verbindungen = $tage.Daten }
    New-Ergebnis $daten ($dauern.Count + $worker.Count) $nicht (@($gruende | Where-Object { $_ }) -join '. ')
}

# =====================================================================
# Lesen: FSLogix-Container auf der Freigabe. Nur Zahlen, nie Namen, SIDs oder Pfade
# =====================================================================

function Get-EigeneSid { [Security.Principal.WindowsIdentity]::GetCurrent().User.Value }

# Sagt, ob es zu einer SID ein Konto gibt. Jeder andere Fehler als «unbekannt» bricht ab.
function Test-Konto([string]$Sid) {
    try { $null = ([Security.Principal.SecurityIdentifier]$Sid).Translate([Security.Principal.NTAccount]); $true }
    catch { if ("$($_.FullyQualifiedErrorId)" -match 'IdentityNotMapped') { $false } else { throw } }
}

# Sucht im Verzeichnis selbst. «Translate» kann auch aus einem Zwischenspeicher von Windows antworten.
function Find-Verzeichniskonto([string]$Sid) { $null -ne ([adsisearcher]"(objectSid=$Sid)").FindOne() }

# Laufwerk und Freigabe stimmen nur überein, wenn die Angabe genau die Freigabe eines Servers ist
function Get-Platzhindernis([string]$Freigabe) {
    if ($Freigabe -match '^\\\\[^\\]+\\[^\\]+\\') { return 'Unterordner können auf einem anderen Laufwerk liegen. Bitte die Freigabe ohne Unterordner angeben' }
    $server = @($Freigabe -split '\\')[2]
    if ($server -in $env:USERDNSDOMAIN, $env:USERDOMAIN) { return 'Die Angabe ist ein Namensraum der Domäne. Bitte die Freigabe auf dem Server angeben' }
    ''
}

function Get-Freigabeplatz([string]$Freigabe) {
    $l = (New-Object -ComObject Scripting.FileSystemObject).GetDrive(($Freigabe -replace '^(\\\\[^\\]+\\[^\\]+).*$', '$1'))
    @{ FreiGB = (Get-Zehntel ($l.AvailableSpace / 1GB)); GesamtGB = (Get-Zehntel ($l.TotalSize / 1GB)) }
}

# Das Verzeichnis antwortet nur dann verlässlich, wenn es das eigene Konto und das feste Konto «krbtgt» (502) kennt
function Test-Verzeichnis([string]$Eigene) { (Find-Verzeichniskonto $Eigene) -and (Find-Verzeichniskonto ($Eigene -replace '-\d+$', '-502')) }

function Get-Freigabeserver([string]$Freigabe) { @($Freigabe -replace '^\\\\', '' -split '\\')[0] }

function Read-Container([string]$Freigabe) {
    $netz = Get-Netzfehler (Get-Freigabeserver $Freigabe) 'Freigabe'; if ($netz) { return New-NichtGelesen $netz }
    $ebene = @($Freigabe); $dateien = @(); $gesperrt = 0; $gruende = @(); $nicht = @()
    # Direkt in der Freigabe und in höchstens zwei Ebenen von Ordnern
    foreach ($tiefe in 0, 1, 2) {
        $naechste = @(); $nr = 0
        foreach ($o in $ebene) {
            $nr++
            if ($nr % 50 -eq 1) { Send-Fortschritt "Zählt Container, bisher $($dateien.Count)" }
            if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
            $fehler = @()
            if ($tiefe -eq 0) { try { $inhalt = @(Get-ChildItem -LiteralPath $o -Force) } catch { return New-NichtGelesen (Get-Grund $_) } }
            else { $inhalt = @(Get-ChildItem -LiteralPath $o -Force -ErrorAction SilentlyContinue -ErrorVariable fehler) }
            if (@($fehler).Count) { $gesperrt++ }
            foreach ($i in $inhalt) {
                if ($i.PSIsContainer) { $naechste += $i.FullName }
                elseif ($i.Name -match '\.vhdx?$') {
                    $sid = ''; if ($i.FullName.Substring($Freigabe.Length) -match '(?:^|[\\_])(S-1-5-21-\d+-\d+-\d+-\d+)(?=[\\_.]|$)') { $sid = $Matches[1] }
                    $dateien += @{ GB = $i.Length / 1GB; Zeit = $i.LastWriteTime; Sid = $sid }
                }
            }
        }
        $ebene = $naechste
    }

    # Verwaist heisst: Konto der eigenen Domäne, das weder das Verzeichnis noch Windows kennt. Alles andere ist nicht prüfbar.
    $antwortet = $false; $domaene = ''; $gibtEs = @{}; $grund = ''
    try { $eigene = Get-EigeneSid; $domaene = $eigene -replace '\d+$', ''; $antwortet = Test-Verzeichnis $eigene } catch { $grund = Get-Grund $_ }
    $verwaist = @(); $unklar = 0; $nr = 0
    foreach ($d in $dateien) {
        $nr++
        if ($nr % 50 -eq 1) { Send-Fortschritt "Prüft Konten, $nr von $($dateien.Count)" }
        if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
        if (-not $antwortet -or -not $d.Sid -or -not "$($d.Sid)".StartsWith($domaene)) { $unklar++; continue }
        try {
            if (-not $gibtEs.ContainsKey($d.Sid)) { $gibtEs[$d.Sid] = (Find-Verzeichniskonto $d.Sid) -or (Test-Konto $d.Sid) }
            if (-not $gibtEs[$d.Sid]) { $verwaist += $d }
        }
        catch { $antwortet = $false; $unklar++; $grund = Get-Grund $_ }
    }
    # Fiel das Verzeichnis unterwegs aus, sähe jedes Konto verwaist aus
    if ($antwortet) { try { $antwortet = Test-Verzeichnis $eigene } catch { $antwortet = $false; $grund = Get-Grund $_ } }

    $klassen = [ordered]@{ Bis5 = 0; Bis15 = 0; Bis30 = 0; Ueber30 = 0 }; $summe = 0; $alt = 0; $grenze = (Get-Date).AddDays(-90)
    foreach ($d in $dateien) {
        $summe += $d.GB; if ($d.Zeit -lt $grenze) { $alt++ }
        $k = 'Ueber30'; if ($d.GB -le 5) { $k = 'Bis5' } elseif ($d.GB -le 15) { $k = 'Bis15' } elseif ($d.GB -le 30) { $k = 'Bis30' }
        $klassen[$k]++
    }
    $daten = [ordered]@{ Anzahl = $dateien.Count; GroesseGB = (Get-Zehntel $summe); Klassen = $klassen; Ohne90Tage = $alt; Verwaist = $null; KontoNichtPruefbar = $dateien.Count; FreiGB = $null; GesamtGB = $null }
    if ($gesperrt) { $gruende += "$gesperrt Ordner nicht lesbar"; $nicht += 'Ordner' }
    if ($ebene.Count) { $gruende += "$($ebene.Count) tiefere Ordner nicht gelesen" }
    if (-not $dateien.Count) { $gruende += 'Keine Container auf der Freigabe gefunden' }
    if ($antwortet) {
        $summe = 0; foreach ($d in $verwaist) { $summe += $d.GB }
        $daten.Verwaist = [ordered]@{ Anzahl = $verwaist.Count; GroesseGB = (Get-Zehntel $summe) }; $daten.KontoNichtPruefbar = $unklar
    }
    else { $nicht += 'Verwaist'; $gruende += 'Konten nicht geprüft: Das Verzeichnis antwortet nicht' + $(if ($grund) { ". $grund" }) }
    $grund = Get-Platzhindernis $Freigabe
    if (-not $grund) { try { $platz = Get-Freigabeplatz $Freigabe; $daten.FreiGB = $platz.FreiGB; $daten.GesamtGB = $platz.GesamtGB } catch { $grund = Get-Grund $_ } }
    if ($grund) { $nicht += 'FreiGB'; $gruende += "Freier Platz nicht prüfbar: $grund" }
    New-Ergebnis $daten $dateien.Count $nicht ($gruende -join '. ')
}

# =====================================================================
# Lesen: Dauer der Gruppenrichtlinien bei der Anmeldung
# =====================================================================

$script:LogGpo = 'Microsoft-Windows-GroupPolicy/Operational'

function Read-Anmeldung([int]$Tage) {
    $stand = Get-Protokollstand $script:LogGpo @{}
    if (-not $stand.Lesbar) { return New-NichtGelesen $stand.Grund }
    $anbieter = "Provider[@Name='Microsoft-Windows-GroupPolicy'] and "
    $seit = Get-StartNachLuecke (Get-LetzterStart @{}) (Get-Protokollstand 'System' @{}) $Tage @{}
    # 8001: Richtlinien bei der Anmeldung eines Benutzers fertig, Sekunden an erster Stelle. Der Benutzer steht an dritter und wird nie gelesen.
    $laeufe = @{}; $gesamt = @{ Ms = @() }
    $r = Read-Protokoll @{} $script:LogGpo "$anbieter(EventID=8001)" $Tage $script:MaxProQuelle $seit {
        param($e) $laeufe["$($e.ActivityId)"] = $true; $gesamt.Ms += [long](Get-Feld $e 0) * 1000
    }
    # 5016: eine Erweiterung fertig, Millisekunden an erster, Name an dritter Stelle. Nur Läufe einer Anmeldung zählen.
    $erweiterungen = @{}
    $r2 = Read-Protokoll @{} $script:LogGpo "$anbieter(EventID=5016)" $Tage $script:MaxWeitere $seit {
        param($e)
        if (-not $laeufe.ContainsKey("$($e.ActivityId)")) { return }
        $n = Get-Bereinigt "$(Get-Feld $e 2)"
        if (-not $erweiterungen.ContainsKey($n)) { $erweiterungen[$n] = @() }
        $erweiterungen[$n] += [long](Get-Feld $e 0)
    }
    if ($script:Abbruch) { return New-NichtGelesen 'Abgebrochen' }
    $gruende = @($r.Grund, $r2.Grund | Where-Object { $_ }); if (-not $gesamt.Ms.Count -and -not $r.Grund) { $gruende += 'Keine Anmeldung im Zeitraum' }
    $liste = @(foreach ($n in $erweiterungen.Keys) { [ordered]@{ Name = $n; Anzahl = $erweiterungen[$n].Count; MedianMs = Get-Median $erweiterungen[$n] } })
    New-Ergebnis ([ordered]@{ TageGelesen = Get-TageGelesen $stand $Tage $seit; Anzahl = $gesamt.Ms.Count; MedianMs = Get-Median $gesamt.Ms
            Erweiterungen = @($liste | Sort-Object { -1 * $_.MedianMs }) }) $gesamt.Ms.Count @() ($gruende -join '. ')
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

# Leerzeichen am Rand und Rückstriche am Ende gehören nicht zum Namen
function Get-Angabe([string]$Text) { $Text.Trim() -replace '\\+$', '' }

function Get-Auftragsfehler([hashtable]$Auftrag) {
    if (-not $Auftrag.Zielordner -or -not (Test-Path -LiteralPath $Auftrag.Zielordner)) { return 'Der Zielordner existiert nicht.' }
    foreach ($w in $Auftrag.Worker) { if ($w -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,253}$') { return "«$w» ist kein gültiger Name eines Workers." }
        if ($w -match '^(localhost(\..*)?|127\..*)$') { return "«$w» ist dieses System. Bitte nur weitere Worker angeben." }
        $netz = Get-Netzfehler $w 'Worker'; if ($netz) { return $netz } }
    if ($Auftrag.Modus -ne 'Verwaltungsserver') { return '' }
    $n = @($Auftrag.Systeme | Where-Object { $_ }).Count
    if ($n -gt $script:MaxSysteme) { return "Es sind höchstens $script:MaxSysteme Systeme pro Lauf möglich, gewählt sind $n." }
    foreach ($s in $Auftrag.Systeme) { $fehler = Get-Namensfehler $s.Name; if ($fehler) { return $fehler } }
    $c = $Auftrag.DeliveryController; $f = $Auftrag.Containerfreigabe
    if ($c -and $c -notmatch '^[A-Za-z0-9][A-Za-z0-9.-]{0,253}$') { return 'Beim Delivery Controller bitte nur den Namen angeben, zum Beispiel ddc01.firma.example.' }
    if ($c -and (Test-CitrixCloud $c)) { return 'Der Delivery Controller muss im Netz des Kunden stehen. Citrix Cloud liegt im Internet und wird nicht abgefragt.' }
    if ($c -and -not (Test-ImNetz $c)) { return $script:NurImNetz }
    if ($c) { $netz = Get-Netzfehler $c 'Controller'; if ($netz) { return $netz } }
    if ($f -and ($f -notmatch '^\\\\[A-Za-z0-9][A-Za-z0-9._-]*(\\[^\\/:*?"<>|]+)+$' -or $f -match '\\\.\.?(\\|$)')) { return 'Die Freigabe der Container bitte als \\server\freigabe angeben.' }
    if ($f) { $netz = Get-Netzfehler (Get-Freigabeserver $f) 'Freigabe'; if ($netz) { return $netz } }
    if (-not $c -and -not $f -and $Auftrag.ActiveDirectory -eq $false -and -not $Auftrag.Gruppenrichtlinien -and -not (Test-Zentral $Auftrag)) { return 'Bitte mindestens einen Bereich wählen.' }
    ''
}

# Liest der Verwaltungsserver andere Systeme oder sich selbst? Dann nennt das ZIP zu jeder Zeile die Rolle.
function Test-Zentral([hashtable]$Auftrag) { $Auftrag.Modus -eq 'Verwaltungsserver' -and ($Auftrag.Systeme.Count -gt 0 -or [bool]$Auftrag.Dieser) }

# Eine Kontrolle nach dem Beheben liest nur einzelne Bereiche. Ohne Angabe gelten alle.
function Test-Gewuenscht([string]$Bereich, $Nur) { -not @($Nur | Where-Object { $_ }).Count -or $Nur -contains $Bereich }

function Get-Schritte([hashtable]$Auftrag) {
    $eigenes = Get-Systemname $env:COMPUTERNAME
    if ($Auftrag.Modus -eq 'EntraId') {
        $alle = @{ System = 'Mandant'; Bereich = 'entra'; Recht = 'Rolle «Globaler Leser» und Zustimmung zu Policy.Read.All'; Lesen = { Read-Entra } },
        @{ System = 'Mandant'; Bereich = 'entra-rollen'; Recht = 'Rolle «Globaler Leser» und Zustimmung zu RoleManagement.Read.Directory'; Lesen = { Read-EntraRollen } },
        @{ System = 'Mandant'; Bereich = 'entra-anwendungen'; Recht = 'Rolle «Globaler Leser» und freiwillige Zustimmung zu Application.Read.All'; Lesen = { Read-EntraAnwendungen } }
        $alle | Where-Object { Test-Gewuenscht $_.Bereich $Auftrag.Nur }
        return
    }
    if ($Auftrag.Modus -eq 'Verwaltungsserver') {
        if ($Auftrag.Gruppenrichtlinien) { @{ System = $eigenes; Bereich = 'gpo'; Recht = 'Leserecht auf alle Gruppenrichtlinien und SYSVOL, Funktion «Gruppenrichtlinienverwaltung»'; Lesen = { Read-Gpo } } }
        if ($Auftrag.ActiveDirectory -ne $false) { @{ System = $eigenes; Bereich = 'ad'; Recht = 'Konto der Domäne, Leserecht auf SYSVOL'; Lesen = { Read-Ad } } }
        if ($Auftrag.DeliveryController) { @{ System = $eigenes; Bereich = 'citrix'; Recht = 'Rolle «Read Only Administrator» in Citrix'; Lesen = { Read-Citrix $Auftrag.DeliveryController } } }
        if ($Auftrag.Containerfreigabe) { @{ System = $eigenes; Bereich = 'container'; Recht = 'Leserecht auf die Freigabe und alle Ordner der Container'; Lesen = { Read-Container $Auftrag.Containerfreigabe } } }
        return
    }
    $log = 'Gruppe «Ereignisprotokollleser» oder Administrator'
    @{ System = $eigenes; Bereich = 'defender'; Recht = 'Lokaler Administrator'; Lesen = { Read-Defender } }
    @{ System = $eigenes; Bereich = 'fslogix'; Recht = 'Leserecht auf die Registry'; Lesen = { Read-FSLogix } }
    @{ System = $eigenes; Bereich = 'version'; Recht = 'Leserecht auf die Registry'; Lesen = { Read-Version } }
    @{ System = $eigenes; Bereich = 'zustand'; Recht = 'Lokaler Administrator, für die Uhrzeit ein Konto der Domäne'; Lesen = { Read-Zustand ([bool]$Auftrag.Ziel) } }
    @{ System = $eigenes; Bereich = 'zertifikate'; Recht = 'Leserecht auf den Zertifikatspeicher des Computers'; Lesen = { Read-Zertifikate } }
    @{ System = $eigenes; Bereich = 'teams-edge'; Recht = 'Lokaler Administrator'; Lesen = { Read-TeamsEdge } }
    @{ System = $eigenes; Bereich = 'ballast'; Recht = 'Lokaler Administrator'; Lesen = { Read-Ballast } }
    @{ System = $eigenes; Bereich = 'anmeldung'; Recht = $log; Lesen = { Read-Anmeldung $Auftrag.Tage } }
    @{ System = $eigenes; Bereich = 'verbindung'; Recht = 'Leserecht auf die Registry, Netz zu den Zielen'; Lesen = { Read-Verbindung } }
    @{ System = $eigenes; Bereich = 'absicherung'; Recht = 'Lokaler Administrator'; Lesen = { Read-Absicherung } }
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
    if ($e.Heisst) { $e.System = $e.Heisst }
    $e.Millisekunden = [int]((Get-Date) - $start).TotalMilliseconds
    $e
}

# =====================================================================
# Andere Systeme lesen, vom Verwaltungsserver aus
# =====================================================================

# Worker, Server oder Arbeitsplatz. Persönliche Arbeitsplätze heissen oft wie ihre Benutzer und werden nur gezählt.
function Get-Rolle([string]$Vermutung) {
    $w = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    # «ServerRdsh» ist Windows 11 für mehrere Sitzungen
    if ("$($w.InstallationType)" -eq 'Client' -and "$($w.EditionID)" -ne 'ServerRdsh') { return 'Arbeitsplatz' }
    $vda = Test-Path -LiteralPath 'HKLM:\SOFTWARE\Citrix\VirtualDesktopAgent'
    if ($vda -and (Test-Einzelplatz)) { return 'Arbeitsplatz' }
    if ($Vermutung -eq 'Worker' -or $vda) { return 'Worker' }
    'Server'
}
# Windows Server als Arbeitsplatz für eine Person («Server VDI»): Laut Citrix lässt sich der Agent dafür nur ohne die Rolle Remotedesktopdienste installieren.
function Test-Einzelplatz {
    try { "$((Get-CimInstance -Namespace 'root/CIMv2/TerminalServices' -ClassName Win32_TerminalServiceSetting).TerminalServerMode)" -eq '0' } catch { $false }
}

# Leer auf einem Citrix-Worker. Sonst würde ein Verwaltungsserver unbemerkt als Worker bewertet.
function Get-Workerhinweis {
    if (Test-Path -LiteralPath 'HKLM:\SOFTWARE\Citrix\VirtualDesktopAgent') { return '' }
    "$env:COMPUTERNAME ist vermutlich kein Citrix-Worker. Der Virtual Delivery Agent ist nicht installiert. Um Worker von hier aus zu lesen, wählen Sie «Verwaltungsserver» und dort die Systeme."
}

# So lange ohne Anmeldung an der Domäne heisst vermutlich ausser Betrieb: 90 Tage und 14 Tage Verzögerung. Erfahrungswert fleXunite.
$script:Stilltage = 104

# Name, unter dem ein System angesprochen wird. Ausserhalb der eigenen Domäne nur der kurze.
function Get-Ansprechname([string]$Dns, [string]$Name) { if ($Dns -and (Test-ImNetz $Dns)) { $Dns } else { $Name } }

# Aktive Computerkonten mit Windows Server in der Domäne des Kontos
function Get-Verzeichnisserver([string]$Domaene) {
    $grenze = (Get-Date).AddDays(-1 * $script:Stilltage).ToFileTimeUtc()
    foreach ($e in @(Find-Eintraege $Domaene "(&(sAMAccountType=805306369)(operatingSystem=*Server*)$script:Aktiv)" @('samaccountname', 'dnshostname', 'operatingsystem', 'lastlogontimestamp', 'primarygroupid'))) {
        $dns = "$(Get-Erster $e.dnshostname)"; $kurz = "$(Get-Erster $e.samaccountname)" -replace '\$$', ''
        $name = Get-Systemname $(if ($dns) { $dns } else { $kurz }); $hinweise = @(); $zuletzt = Get-Erster $e.lastlogontimestamp
        if ($name -notmatch '^[A-Za-z0-9][A-Za-z0-9_-]*$') { continue }
        if ("$(Get-Erster $e.primarygroupid)" -in '516', '521') { $hinweise += 'Domänencontroller, braucht hohe Rechte' }
        if ($zuletzt -and [long]$zuletzt -lt $grenze) { $hinweise += 'vermutlich ausser Betrieb' }
        @{ Name = $name; Adresse = Get-Ansprechname $dns $name; System = "$(Get-Erster $e.operatingsystem)"; Rolle = 'Server'; Gruppe = ''; Hinweis = $hinweise -join '. ' }
    }
}

# Vorschläge aus Active Directory und vom Delivery Controller. Fällt eine Quelle aus, bleibt die andere, mit Grund.
function Find-Systeme([hashtable]$Auftrag) {
    $gefunden = @{}; $r = @{ Systeme = @(); Arbeitsplaetze = 0; Gruende = @() }
    try {
        $dom = (Get-Verzeichniswurzel).Domaene
        if ($dom) { foreach ($s in @(Get-Verzeichnisserver $dom)) { $gefunden[$s.Name] = $s } } else { $r.Gruende += $script:OhneVerzeichnis }
    }
    catch { $g = Get-Verzeichnisgrund $_; if ($g -notlike 'Active Directory*') { $g = "Active Directory: $g" }; $r.Gruende += $g }
    if ($Auftrag.DeliveryController) {
        $zugang = Get-Citrixzugang $Auftrag.DeliveryController; $grund = $zugang.Grund
        if (-not $grund) {
            $park = Get-CitrixMaschinen $zugang.Basis $zugang.Kennt -FuerSuche:($gefunden.Count -gt 0); $grund = $park.Grund; $r.Arbeitsplaetze = $park.Einzeln
            foreach ($n in $park.Ausschluss) { $gefunden[$n] = $null }
            foreach ($m in $park.Maschinen) {
                $s = $gefunden[$m.Name]; if (-not $s) { $s = @{ Name = $m.Name; Adresse = Get-Ansprechname $m.Adresse $m.Name; System = ''; Hinweis = '' } }
                $s.Rolle = 'Worker'; $s.Gruppe = $m.Gruppe; $gefunden[$m.Name] = $s
            }
        }
        if ($grund) { $r.Gruende += "Citrix: $grund" }
    }
    $r.Systeme = @($gefunden.Values | Where-Object { $_ -and $_.Name -ne (Get-Systemname $env:COMPUTERNAME) } | Sort-Object { $_.Rolle -ne 'Worker' }, { $_.Name })
    $r
}

# Läuft auf dem anderen System, nur im Speicher, oder hier für «Dieser Server». Bereinigt wird schon hier. Zurück geht ein einziger Text.
function Read-Ziel([int]$Tage, [string]$Vermutung, [string]$Nur) {
    $rolle = Get-Rolle $Vermutung; $name = ''; $bereiche = @(); $gewuenscht = @($Nur -split ',' | Where-Object { $_ })
    if ($rolle -ne 'Arbeitsplatz') {
        $name = Get-Systemname $env:COMPUTERNAME
        $Auftrag = @{ Modus = 'Worker'; Tage = $Tage; Worker = @(); Ziel = $true }
        $bereiche = @(foreach ($s in @(Get-Schritte $Auftrag | Where-Object { ($rolle -eq 'Worker' -or $script:Serverbereiche -contains $_.Bereich) -and (Test-Gewuenscht $_.Bereich $gewuenscht) })) {
                Send-Fortschritt 'Liest'; if ($script:Abbruch) { break }
                $e = Invoke-Bereich $s $s.Lesen; $inhalt = ''
                if ($e.Daten) { $inhalt = ConvertTo-Json -InputObject $e.Daten -Depth 8 }
                [ordered]@{ Bereich = $e.Bereich; Status = $e.Status; Grund = $e.Grund; NichtLesbar = @($e.NichtLesbar); Anzahl = $e.Anzahl; Millisekunden = $e.Millisekunden; Inhalt = $inhalt }
            })
    }
    ConvertTo-Json -InputObject ([ordered]@{ System = $name; Rolle = $rolle; Administrator = Test-Administrator; Uhr = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH\:mm\:ssZ', $script:Fest); Bereiche = $bereiche }) -Depth 4 -Compress
}
$script:Serverbereiche = 'defender', 'version', 'zustand', 'zertifikate', 'absicherung', 'ereignis'

# Einzige Stelle, die auf einem anderen System etwas startet: dieses Skript, mit dem angemeldeten Konto, ohne dort eine Datei abzulegen
function Start-Ziel([string]$Name, [string]$Vermutung, [int]$Tage, [ValidateSet('Ziel', 'Vorab')][string]$Art = 'Ziel', [string]$Nur) {
    $option = New-PSSessionOption -NoMachineProfile -OpenTimeout 30000 -CancelTimeout 10000 -ProxyAccessType NoProxyServer
    Invoke-Command -ComputerName $Name -FilePath $script:Skript -ArgumentList $Art, $Tage, $Vermutung, $Nur -SessionOption $option -AsJob
}
function Stop-Ziel($Job, [switch]$Laeuft) { try { if ($Laeuft) { Stop-Job -Job $Job } } catch { $null = $_ }; try { Remove-Job -Job $Job -Force } catch { $null = $_ } }
function Receive-Ziel($Job) { @(Receive-Job -Job $Job) }

$script:MaxGleichzeitig = 8
$script:MaxZielminuten = 15
$script:MaxSysteme = 500
$script:Zielrecht = 'Administrator auf diesem System, WinRM über Port 5985'
$script:Unverstaendlich = 'Antwort nicht verständlich'

# Leer heisst gültig. IP-Adressen gehen nur mit HTTPS oder geänderten Einstellungen von Windows.
function Get-Namensfehler([string]$Name) {
    if ($Name -match '^[\d.]+$|:') { return "Bitte den Namen angeben, keine IP-Adresse: «$Name»." }
    if ($Name -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,253}$') { return "«$Name» ist kein gültiger Name eines Systems." }
    if ($Name -match '^localhost(\..*)?$' -or (Get-Systemname $Name) -eq (Get-Systemname $env:COMPUTERNAME)) { return "«$Name» ist dieser Server. Ihn liest das Häkchen «Dieser Server», im Textmodus «-DieserServer»." }
    ''
}

# Kein Text von Windows, er nennt Systeme und Konten
function Get-Zielgrund($Fehler) {
    $id = "$($Fehler.FullyQualifiedErrorId)"
    if ($id -match 'AccessDenied|LogonFailure') { return 'Zugriff verweigert, Administratorrechte auf diesem System fehlen' }
    if ($id -match 'ComputerNotFound|NameNotResolved') { return 'Name nicht gefunden' }
    if ($id -match 'NetworkPathNotFound|CannotConnect|OperationTimeout|HttpError') { return 'Antwortet nicht: ausgeschaltet, oder die Firewall lässt WinRM nicht zu' }
    if ($id -match 'ServerNotTrusted|AuthenticationFailed') { return 'Anmeldung nicht möglich: Das System gehört nicht zur Domäne, oder Kerberos kennt diesen Namen nicht' }
    $g = Get-Grund $Fehler
    if ($g -like 'Anderer Fehler*') { $g = "Verbindung nicht möglich oder abgebrochen ($($g -replace '^Anderer Fehler \((.*)\)$', '$1'))" }
    $g
}

# Wer auf WinRM nicht antwortet, läuft vielleicht trotzdem. Ein Ping sagt es, höchstens eine Sekunde lang.
function Test-Antwort([string]$Name) {
    if ($Name -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,253}$') { return $false }
    try { $a = @(Get-CimInstance -ClassName Win32_PingStatus -Filter "Address='$Name' AND Timeout=1000")[0]; $null -ne $a -and "$($a.StatusCode)" -eq '0' } catch { $false }
}
$script:WinrmZu = 'WinRM antwortet nicht: Das System ist eingeschaltet, Port 5985 ist aber zu'
$script:KeineAntwort = 'System antwortet gar nicht: ausgeschaltet, oder die Firewall sperrt alles'
function Get-Verbindungsgrund($Fehler, [string]$Adresse) {
    $g = Get-Zielgrund $Fehler
    if ($g -notlike 'Antwortet nicht:*' -or -not $Adresse) { return $g }
    if (Test-Antwort $Adresse) { $script:WinrmZu } else { $script:KeineAntwort }
}

# Leer heisst: darf verbunden werden
function Get-Zielhindernis([string]$Name) {
    if (-not (Test-ImNetz $Name)) { return 'Steht nicht im Netz des Kunden' }
    $adressen = @(Get-Adressen $Name)
    if (-not $adressen.Count) { return 'Name nicht gefunden' }
    if (-not (Test-NurPrivat $adressen $true)) { return 'Zeigt auf eine Adresse im Internet und wird nicht gelesen' }
    ''
}

# Ein ausgeschalteter Arbeitsplatz sagt nicht, was er ist. Ohne Beleg aus dem Verzeichnis käme er mit Namen ins ZIP.
function Test-Serverkonto([string]$Name) {
    try { $e = @(Find-Eintraege (Get-Verzeichniswurzel).Domaene "(&(sAMAccountType=805306369)(sAMAccountName=$(Get-Systemname $Name)$))" @('operatingsystem'))[0]; "$(Get-Erster $e.operatingsystem)" -match 'Server|multi-session' } catch { $false }
}

# Antwort eines Systems. Geprüft wird sie, bevor daraus Dateinamen entstehen.
function Get-Zielantwort($Texte) {
    $gueltig = @(Get-Leseliste 'Worker' | ForEach-Object { $_.Bereich })
    try { $a = ConvertFrom-Json "$(@($Texte)[0])" } catch { return $null }
    if ("$($a.Rolle)" -eq 'Arbeitsplatz') { return $a }
    if ("$($a.Rolle)" -notin 'Worker', 'Server' -or "$($a.System)" -notmatch '^[A-Za-z0-9][A-Za-z0-9_-]{0,62}$' -or -not @($a.Bereiche).Count) { return $null }
    foreach ($b in @($a.Bereiche)) { if ($gueltig -notcontains $b.Bereich -or "$($b.Status)" -notin 'gelesen', 'teilweise', 'nicht gelesen') { return $null } }
    $a
}

# Alle Bereiche einer Rolle mit demselben Grund, für ein System ohne Antwort
function Get-Zielluecken([string]$System, [string]$Rolle, [string]$Grund, [string]$Recht, $Nur) {
    foreach ($b in @(Get-Leseliste 'Worker')) {
        if (-not (Test-Gewuenscht $b.Bereich $Nur)) { continue }
        if ($Rolle -ne 'Worker' -and $script:Serverbereiche -notcontains $b.Bereich) { continue }
        $e = New-NichtGelesen $Grund; $e.System = $System; $e.Bereich = $b.Bereich; $e.Rolle = $Rolle; $e.Recht = $Recht; $e.Millisekunden = 0; $e
    }
}

# Uhr eines anderen Systems gegen den Domänencontroller. $Ende ist der Moment, in dem seine Antwort fertig war, $Eigene die Abweichung dieses Servers.
function Get-Zieluhr($Antwort, $Ende, [hashtable]$Eigene) {
    if ($Eigene.Grund) { return $Eigene }
    try { if ($Antwort.Uhr -and $Ende) { return @{ Sekunden = [int]((([datetime]$Antwort.Uhr).ToUniversalTime() - $Ende.ToUniversalTime()).TotalSeconds + $Eigene.Sekunden); Grund = '' } } } catch { $null = $_ }
    @{ Sekunden = $null; Grund = 'liess sich nicht vergleichen' }
}
# Setzt die Uhr in den Bereich «zustand» ein. Neu zusammengesetzt, weil der eingeschränkte Sprachmodus fremde Objekte nicht ändern lässt.
function Get-MitUhr($Zeile, [hashtable]$Uhr) {
    if ($Zeile.Bereich -ne 'zustand' -or -not $Zeile.Inhalt) { return $Zeile }
    $daten = [ordered]@{}; foreach ($p in (ConvertFrom-Json "$($Zeile.Inhalt)").PSObject.Properties) { $daten[$p.Name] = $p.Value }
    $daten.GelesenAm = Get-Einfach $daten.GelesenAm
    $r = @{}; foreach ($k in 'Bereich', 'Status', 'Grund', 'NichtLesbar', 'Anzahl', 'Millisekunden') { $r[$k] = $Zeile.$k }
    if ($Uhr.Grund) { $r.Status = 'teilweise'; $r.NichtLesbar = @($Zeile.NichtLesbar | Where-Object { $_ }) + 'Uhr'; $r.Grund = @(@("$($Zeile.Grund)", "Uhrzeit: $($Uhr.Grund)") | Where-Object { $_ }) -join '. ' }
    else { $daten.Uhr = [ordered]@{ AbweichungSekunden = $Uhr.Sekunden } }
    $r.Inhalt = ConvertTo-Json -InputObject $daten -Depth 8
    $r
}

# Setzt den Stand eines Systems für Fenster und Textmodus und liefert, was davon ins ZIP kommt
function Complete-Ziel([hashtable]$Ziel, $Antwort, [string]$Grund, [string[]]$Schon, $Ende, [hashtable]$Eigenuhr) {
    $Ziel.Fertig = $true; $Ziel.Stand = 'Nicht gelesen'; $Ziel.Detail = $Grund; $recht = $script:Zielrecht; if ($Ziel.Eigen) { $recht = 'Lokaler Administrator' }
    if (-not $Grund) {
        if (-not $Antwort) { $Grund = $script:Unverstaendlich; $Ziel.Detail = $Grund }
        elseif ("$($Antwort.Rolle)" -eq 'Arbeitsplatz') { $script:Arbeitsplaetze++; $Ziel.Rolle = 'Arbeitsplatz'; $Ziel.Detail = 'Persönlicher Arbeitsplatz, wird nur gezählt'; return }
        else {
            $name = Get-Systemname "$($Antwort.System)"; $Ziel.Rolle = "$($Antwort.Rolle)"
            if (-not $Ziel.Eigen -and $name -eq (Get-Systemname $env:COMPUTERNAME)) { $Ziel.Stand = 'Übersprungen'; $Ziel.Detail = 'Das ist dieser Server'; return }
            if ($Schon -contains $name) { $Ziel.Stand = 'Übersprungen'; $Ziel.Detail = "Gleiches System wie $name"; return }
            # Eine Kontrolle ersetzt nur einzelne Bereiche. Ist das System nicht mehr dasselbe, passen sie nicht zum Rest der Akte.
            if ($Ziel.Nur -and ($name -ne $Ziel.Name -or $Ziel.Rolle -ne $Ziel.Vermutung)) {
                $grund = "In der Akte ein $($Ziel.Vermutung), jetzt ein $($Ziel.Rolle). Bitte ganz neu lesen"; if ($name -ne $Ziel.Name) { $grund = 'Unter diesem Namen antwortet ein anderes System' }
                $Ziel.Rolle = $Ziel.Vermutung; $Ziel.Detail = $grund
                return Get-Zielluecken $Ziel.Name $Ziel.Rolle $grund $recht $Ziel.Nur
            }
            $uhr = Get-Zieluhr $Antwort $Ende $Eigenuhr; $alle = @($Antwort.Bereiche | ForEach-Object { Get-MitUhr $_ $uhr }); $gelesen = @($alle | Where-Object { $_.Status -ne 'nicht gelesen' }); $luecken = @($alle | Where-Object { $_.Status -ne 'gelesen' })
            $titel = @{}; foreach ($b in @(Get-Leseliste 'Worker')) { $titel[$b.Bereich] = $b.Titel }
            $Ziel.Detail = "$($gelesen.Count) von $($alle.Count) Bereichen"
            if (-not $luecken.Count) { $Ziel.Stand = 'Gelesen' }
            else { if ($gelesen.Count) { $Ziel.Stand = 'Teilweise gelesen' }; $Ziel.Detail += '. ' + (@($luecken | ForEach-Object { "$($titel["$($_.Bereich)"]): $($_.Grund)" }) -join '. ') }
            foreach ($b in $alle) {
                $daten = $null; if ($b.Bereich -eq 'ereignis' -and $b.Inhalt) { try { $daten = ConvertFrom-Json "$($b.Inhalt)" } catch { $daten = $null } }
                @{ System = $name; Bereich = "$($b.Bereich)"; Rolle = $Ziel.Rolle; Status = "$($b.Status)"; Grund = "$($b.Grund)"; NichtLesbar = @($b.NichtLesbar | Where-Object { $_ }); Anzahl = [int]$b.Anzahl; Millisekunden = [int]$b.Millisekunden; Recht = $recht; Daten = $daten; Inhalt = "$($b.Inhalt)" }
            }
            return
        }
    }
    $Ziel.Fehlt = -not $Ziel.Eigen # Nochmals verbinden hilft nur bei anderen Systemen
    $name = Get-Systemname $Ziel.Name; if ($Schon -contains $name) { return }
    if (-not $Ziel.Bestaetigt -and -not (Test-Serverkonto $Ziel.Name)) { $script:Unbekannte++; return }
    Get-Zielluecken $name $Ziel.Rolle $Grund $recht $Ziel.Nur
}

# Liest viele Systeme, höchstens acht gleichzeitig, auf Wunsch zuerst dieses hier, ohne Verbindung. $script:Ziele zeigt den Stand jedes Systems.
function Read-Ziele($Systeme, [int]$Tage, [bool]$Dieser, [hashtable]$Eigen) {
    $script:Ziele = @(); $script:Arbeitsplaetze = 0; $script:Unbekannte = 0; $namen = @()
    if ($Dieser) {
        $name = Get-Systemname $env:COMPUTERNAME; $rolle = $Eigen.Rolle; if (-not $rolle) { $rolle = Get-Rolle '' }; $namen += $name
        $script:Ziele += @{ Name = $name; Adresse = ''; Rolle = $rolle; Vermutung = "$($Eigen.Rolle)"; Nur = $Eigen.Bereiche; Bestaetigt = $true; Eigen = $true; Stand = 'Wartet'; Detail = ''; Seit = $null; Job = $null; Fertig = $false; Fehlt = $false }
    }
    foreach ($s in $Systeme) {
        $name = Get-Systemname $s.Name; if ($namen -contains $name) { continue }; $namen += $name
        $adresse = $s.Adresse; if (-not $adresse) { $adresse = $s.Name }; $rolle = 'Server'; if ($s.Rolle -eq 'Worker') { $rolle = 'Worker' }
        $script:Ziele += @{ Name = $name; Adresse = $adresse; Rolle = $rolle; Vermutung = $rolle; Nur = $s.Bereiche; Bestaetigt = [bool]$s.Bestaetigt; Stand = 'Wartet'; Detail = ''; Seit = $null; Job = $null; Fertig = $false; Fehlt = $false }
    }
    $script:Bereich = 'ziele'; $ergebnisse = @(); $eigenuhr = @{ Grund = 'nicht verglichen' }; if (@($script:Ziele | Where-Object { Test-Gewuenscht 'zustand' $_.Nur }).Count) { $eigenuhr = Get-Uhrabweichung }
    try {
        while (-not $script:Abbruch) {
            foreach ($z in $script:Ziele) {
                if ($z.Fertig -or $script:Abbruch) { continue }
                $antwort = $null; $grund = ''; $ende = $null
                if ($z.Eigen) {
                    $z.Stand = 'Liest'; $z.Seit = Get-Date
                    try { $text = Read-Ziel $Tage $z.Vermutung ($z.Nur -join ','); $ende = Get-Date; $antwort = Get-Zielantwort $text } catch { $grund = Get-Zielgrund $_ }
                    if ($script:Abbruch) { continue }
                }
                elseif (-not $z.Job) {
                    if (@($script:Ziele | Where-Object { $_.Job }).Count -ge $script:MaxGleichzeitig) { continue }
                    $grund = Get-Zielhindernis $z.Adresse
                    if (-not $grund) {
                        try { $z.Job = Start-Ziel $z.Adresse $z.Vermutung $Tage 'Ziel' ($z.Nur -join ','); $z.Seit = Get-Date; $z.Stand = 'Liest'; continue }
                        catch { $grund = Get-Verbindungsgrund $_ $z.Adresse }
                    }
                }
                elseif ("$($z.Job.State)" -in 'NotStarted', 'Running') {
                    if (((Get-Date) - $z.Seit).TotalMinutes -lt $script:MaxZielminuten) { continue }
                    $grund = "Nach $script:MaxZielminuten Minuten abgebrochen"; Stop-Ziel $z.Job -Laeuft
                }
                else {
                    $ende = $z.Job.PSEndTime
                    try { $antwort = Get-Zielantwort (Receive-Ziel $z.Job) } catch { $grund = Get-Verbindungsgrund $_ $z.Adresse }
                    Stop-Ziel $z.Job
                }
                $z.Job = $null
                $schon = @($ergebnisse | ForEach-Object { $_.System } | Select-Object -Unique)
                $ergebnisse += @(Complete-Ziel $z $antwort $grund $schon $ende $eigenuhr)
                Send-Fortschritt '' $z
            }
            if (-not @($script:Ziele | Where-Object { -not $_.Fertig }).Count) { break }
            Send-Fortschritt 'Liest'
            if (-not $script:Abbruch) { Start-Sleep -Milliseconds 300 }
        }
    }
    finally { foreach ($z in $script:Ziele) { if ($z.Job) { Stop-Ziel $z.Job -Laeuft; $z.Job = $null } } }
    $ergebnisse
}

# =====================================================================
# Vorab-Prüfung: Was ist erreichbar? Liest keine Einstellungen und schreibt keine Datei
# =====================================================================

# Läuft auf dem anderen System, nur im Speicher
function Read-Vorabziel([string]$Vermutung) {
    ConvertTo-Json -InputObject ([ordered]@{ Rolle = Get-Rolle $Vermutung; Administrator = Test-Administrator; Sprachmodus = "$($ExecutionContext.SessionState.LanguageMode)" }) -Compress
}

$script:MaxVorabsekunden = 30
function New-Vorabzeile([string]$Name, [string]$Art, [string]$Feld) { @{ Name = $Name; Art = $Art; Feld = $Feld; Adresse = ''; Vermutung = ''; Stand = 'Wartet'; Detail = ''; Seit = $null; Job = $null; Fertig = $false; Offen = $false } }
function Set-Vorab([hashtable]$Zeile, [string]$Stand, [string]$Detail) {
    $Zeile.Stand = $Stand; $Zeile.Detail = $Detail; $Zeile.Fertig = $true; $Zeile.Offen = $Stand -in 'Geht nicht', 'Teilweise'; $Zeile.Job = $null
}
# Was zu tun ist, statt nur der Grund
function Get-Vorabrat([string]$Grund) {
    if ($Grund -eq $script:WinrmZu) { return 'Eingeschaltet, aber WinRM antwortet nicht. Port 5985 in der Firewall öffnen lassen.' }
    if ($Grund -eq $script:KeineAntwort) { return 'Antwortet gar nicht. Zuerst nachsehen, ob das System läuft. Sonst sperrt die Firewall alles.' }
    if ($Grund -like 'Zugriff verweigert*') { return 'Ihr Konto ist dort nicht Administrator.' }
    "$Grund."
}

# Alles, was dieser Lauf braucht und nicht auf diesem Server selbst liegt
function Get-Vorabliste([hashtable]$Auftrag) {
    if ($Auftrag.Dieser) { New-Vorabzeile (Get-Systemname $env:COMPUTERNAME) 'Dieser' 'Dieser' }
    $schon = @()
    foreach ($s in $Auftrag.Systeme) {
        $name = Get-Systemname $s.Name; if ($schon -contains $name) { continue }; $schon += $name
        $z = New-Vorabzeile $name $(if ($s.Rolle -eq 'Worker') { 'Worker' } else { 'Server' }) 'Systeme'; $z.Vermutung = $z.Art; $z.Adresse = $(if ($s.Adresse) { $s.Adresse } else { $s.Name }); $z
    }
    if ($Auftrag.DeliveryController) { New-Vorabzeile "Delivery Controller $($Auftrag.DeliveryController)" '' 'Controller' }
    if ($Auftrag.Containerfreigabe) { New-Vorabzeile $Auftrag.Containerfreigabe 'Freigabe' 'Freigabe' }
    if ($Auftrag.ActiveDirectory -ne $false) { New-Vorabzeile 'Active Directory' '' 'Verzeichnis' }
    if ($Auftrag.Gruppenrichtlinien) { New-Vorabzeile 'Gruppenrichtlinien' '' 'Richtlinien' }
}

function Test-Vorabquelle([hashtable]$Zeile, [hashtable]$Auftrag) {
    if ($Zeile.Feld -eq 'Dieser') {
        if (Test-Administrator) { Set-Vorab $Zeile 'Bereit' '' } else { Set-Vorab $Zeile 'Teilweise' 'Der Sammler läuft nicht als Administrator. Einzelne Angaben fehlen dann.' }
    }
    elseif ($Zeile.Feld -eq 'Controller') {
        $c = Get-Citrixzugang $Auftrag.DeliveryController; $grund = $c.Grund
        if (-not $grund) { try { $null = Get-CitrixSeite $c.Basis 'DesktopGroups?$top=1&$select=Id' } catch { $grund = Get-Netzgrund $_ } }
        if ($grund) { Set-Vorab $Zeile 'Geht nicht' "$grund." } else { Set-Vorab $Zeile 'Bereit' 'Rolle in Citrix reicht aus' }
    }
    elseif ($Zeile.Feld -eq 'Freigabe') {
        try { $null = @(Get-ChildItem -LiteralPath $Auftrag.Containerfreigabe -Directory | Select-Object -First 1); Set-Vorab $Zeile 'Bereit' '' }
        catch {
            $grund = Get-Grund $_
            if ($grund -like 'Zugriff verweigert*') { Set-Vorab $Zeile 'Teilweise' 'Erreichbar, aber das Leserecht fehlt. Ohne Recht zählt der Sammler keine Container.' }
            else { Set-Vorab $Zeile 'Geht nicht' 'Nicht erreichbar. Name des Servers und der Freigabe prüfen.' }
        }
    }
    elseif ($Zeile.Feld -eq 'Verzeichnis') {
        $da = $false; try { $da = [bool](Get-Verzeichniswurzel).Domaene } catch { $null = $_ }
        if ($da) { Set-Vorab $Zeile 'Bereit' '' } else { Set-Vorab $Zeile 'Geht nicht' 'Antwortet nicht. Der Sammler braucht ein Konto der Domäne und einen erreichbaren Domänencontroller.' }
    }
    else {
        try { Import-Module -Name GroupPolicy; Set-Vorab $Zeile 'Bereit' '' }
        catch { Set-Vorab $Zeile 'Geht nicht' 'Die Funktion «Gruppenrichtlinienverwaltung» fehlt auf diesem Server.' }
    }
}

function Complete-Vorabziel([hashtable]$Zeile, $Texte) {
    try { $a = ConvertFrom-Json "$(@($Texte)[0])" } catch { $a = $null }
    if (-not $a -or "$($a.Rolle)" -notin 'Worker', 'Server', 'Arbeitsplatz') { Set-Vorab $Zeile 'Geht nicht' "$script:Unverstaendlich."; return }
    if ($a.Rolle -eq 'Arbeitsplatz') { Set-Vorab $Zeile 'Übersprungen' 'Persönlicher Arbeitsplatz, wird nur gezählt'; return }
    $Zeile.Art = "$($a.Rolle)"
    if (-not $a.Administrator) { Set-Vorab $Zeile 'Teilweise' 'Ihr Konto ist dort nicht Administrator. Einzelne Angaben fehlen dann.' }
    elseif ("$($a.Sprachmodus)" -ne 'FullLanguage') { Set-Vorab $Zeile 'Bereit' 'PowerShell läuft dort eingeschränkt, einzelne Angaben können fehlen' }
    else { Set-Vorab $Zeile 'Bereit' '' }
}

# Prüft alle Zeilen in $script:Vorab, die noch nicht fertig sind. $Fortschritt liefert $true für «Abbrechen».
function Read-Vorab([hashtable]$Auftrag, [scriptblock]$Fortschritt) {
    $script:Melder = $Fortschritt; $script:Abbruch = $false; $script:Bereich = 'vorab'
    $ziele = @($script:Vorab | Where-Object { $_.Feld -eq 'Systeme' })
    try {
        while (-not $script:Abbruch -and @($ziele | Where-Object { -not $_.Fertig }).Count) {
            foreach ($z in $ziele) {
                if ($z.Fertig -or $script:Abbruch) { continue }
                if (-not $z.Job) {
                    if (@($ziele | Where-Object { $_.Job }).Count -ge $script:MaxGleichzeitig) { continue }
                    $grund = Get-Zielhindernis $z.Adresse
                    if (-not $grund) {
                        try { $z.Job = Start-Ziel $z.Adresse $z.Vermutung 1 'Vorab'; $z.Seit = Get-Date; $z.Stand = 'Prüft'; continue }
                        catch { $grund = Get-Verbindungsgrund $_ $z.Adresse }
                    }
                    Set-Vorab $z 'Geht nicht' (Get-Vorabrat $grund)
                }
                elseif ("$($z.Job.State)" -in 'NotStarted', 'Running') {
                    if (((Get-Date) - $z.Seit).TotalSeconds -lt $script:MaxVorabsekunden) { continue }
                    Stop-Ziel $z.Job -Laeuft; $z.Job = $null
                    if (Test-Antwort $z.Adresse) { Set-Vorab $z 'Geht nicht' "Eingeschaltet, aber keine Antwort innert $script:MaxVorabsekunden Sekunden." } else { Set-Vorab $z 'Geht nicht' (Get-Vorabrat $script:KeineAntwort) }
                }
                else {
                    $grund = ''; $texte = $null
                    try { $texte = Receive-Ziel $z.Job } catch { $grund = Get-Verbindungsgrund $_ $z.Adresse }
                    Stop-Ziel $z.Job
                    if ($grund) { Set-Vorab $z 'Geht nicht' (Get-Vorabrat $grund) } else { Complete-Vorabziel $z $texte }
                }
                Send-Fortschritt '' $z
            }
            Send-Fortschritt 'Prüft'
            if (-not $script:Abbruch -and @($ziele | Where-Object { -not $_.Fertig }).Count) { Start-Sleep -Milliseconds 300 }
        }
        foreach ($z in $script:Vorab) {
            if ($z.Fertig -or $script:Abbruch) { continue }
            $z.Stand = 'Prüft'; $z.Seit = Get-Date; Send-Fortschritt 'Prüft'
            if (-not $script:Abbruch) { Test-Vorabquelle $z $Auftrag; Send-Fortschritt '' $z }
        }
    }
    finally { foreach ($z in $ziele) { if ($z.Job) { Stop-Ziel $z.Job -Laeuft; $z.Job = $null } }; $script:Melder = $null }
    -not $script:Abbruch
}

function Get-Vorabtitel {
    $n = @($script:Vorab | Where-Object { $_.Offen }).Count
    if ($n -eq 0) { 'Vorab geprüft: alles bereit' } elseif ($n -eq 1) { 'Vorab geprüft: 1 Punkt ist offen' } else { "Vorab geprüft: $n Punkte sind offen" }
}
$script:Vorabhinweis = 'Die Prüfung meldet sich auf jedem System einmal kurz an und liest keine Einstellungen aus. Dort entstehen Einträge im Ereignisprotokoll wie bei jeder Anmeldung. Protokolliert Windows dort Skripte, steht auch der Text des Sammlers darin.'

# Volle Angabe und kurzer Servername, für die letzte Sicherung im Testbericht
function Get-Angabenamen([hashtable]$Auftrag) {
    $c = "$($Auftrag.DeliveryController)"; $f = "$($Auftrag.Containerfreigabe)"
    $c; $f; @($c -split '\.')[0]; @($f -replace '^\\\\', '' -split '[\\.]')[0]
}

function Get-Testbericht([hashtable]$Auftrag, $Bereiche, [bool]$Admin, [int]$Sekunden) {
    $b = @("Assessment Assistent, Sammler $script:Version, Testbericht ohne Namen und Werte", '')
    $b += "Modus: $($Auftrag.Modus)"
    if ($Auftrag.Kontrolle) { $b += 'Kontrolle nach dem Beheben: nur einzelne Bereiche' }
    $b += 'Als Administrator gestartet: ' + $(if ($Admin) { 'ja' } else { 'nein' })
    $b += "PowerShell: $($PSVersionTable.PSVersion.Major).$($PSVersionTable.PSVersion.Minor)" + $(if ($env:PROCESSOR_ARCHITEW6432) { ', 32 Bit auf 64-Bit-Windows (bitte 64 Bit verwenden)' })
    $b += "Sprachmodus: $($ExecutionContext.SessionState.LanguageMode)"
    try { $b += 'Execution Policy: ' + ((Get-ExecutionPolicy -List | ForEach-Object { "$($_.Scope)=$($_.ExecutionPolicy)" }) -join ', ') } catch { $b += 'Execution Policy: ' + (Get-Grund $_) }
    $b += "Laufzeit: $Sekunden s"
    if (Test-Zentral $Auftrag) {
        if ($script:Arbeitsplaetze) { $b += "Persönliche Arbeitsplätze, nicht gelesen: $script:Arbeitsplaetze" }
        if ($script:Unbekannte) { $b += "Ohne Antwort und keinem Server zuzuordnen: $script:Unbekannte" }
    }
    $b += @('', 'Bereiche:'); $systeme = @(); $nummer = @{}
    foreach ($e in $Bereiche) {
        if ($systeme -notcontains $e.System) { $systeme += $e.System; $nummer[$e.System] = $systeme.Count }
        $name = $e.Bereich; if ($e.Rolle) { $name += ", $($e.Rolle) $($nummer[$e.System])" } elseif ($systeme.Count -gt 1) { $name += ", Worker $($systeme.Count)" }
        $b += "[$($e.Status)] ${name}: $($e.Anzahl) Einträge, $($e.Millisekunden) ms"
        if ($e.Grund) { $b += "    Grund: $($e.Grund)" }
        if ($e.Status -ne 'gelesen' -and $e.Grund -match 'recht|rolle|lesbar|Modul|Zugriff|erreichbar') { $b += "    Vermutlich nötig: $($e.Recht)" }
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
    foreach ($n in @($env:COMPUTERNAME, $env:USERNAME, $env:USERDNSDOMAIN, $env:USERDOMAIN) + @($systeme | Where-Object { $_ -ne 'Mandant' }) + @($Auftrag.Worker) + @($Auftrag.Systeme | Where-Object { $_ } | ForEach-Object { $_.Name; $_.Adresse }) + @(Get-Angabenamen $Auftrag)) {
        # Nur das eigene Konto darf ein gewöhnliches Wort sein, zum Beispiel «Administrator». Namen von Systemen und Domäne fallen immer weg
        if ("$n".Length -ge 3 -and ($n -ne $env:USERNAME -or $script:Allgemein -notcontains $n)) { $text = $text -replace ('(?i)(?<!\w)' + [regex]::Escape($n) + '(?!\w)'), '[entfernt]' }
    }
    $text
}

# Der gemeinsame Ablauf für Fenster und Textmodus.
# $Fortschritt erhält Bereich, Text und am Ende eines Schritts das Ergebnis. Antwortet er mit $true, wird abgebrochen.
function Start-Lesen([hashtable]$Auftrag, [scriptblock]$Fortschritt) {
    $script:Melder = $Fortschritt; $script:Abbruch = $false; $script:Konten = @{}; $script:Rest = ''; $paket = $null
    $beginn = Get-Date; $admin = Test-Administrator; $bereiche = @()
    $script:Arbeit = Join-Path $Auftrag.Zielordner "Sammler-Arbeit_$($beginn.ToString('yyyyMMdd-HHmmss', $script:Fest))"
    New-Arbeitsordner $script:Arbeit
    $zentral = Test-Zentral $Auftrag; $mitRolle = $zentral -or $Auftrag.Kontrolle
    try {
        if ($zentral) {
            foreach ($e in @(Read-Ziele $Auftrag.Systeme $Auftrag.Tage ([bool]$Auftrag.Dieser) $Auftrag.Eigen)) {
                if ($e.Inhalt) { Write-Datei "systeme/$($e.System)/$($e.Bereich).json" $e.Inhalt }
                $bereiche += $e
            }
            if ($script:Abbruch) { return @{ Abgebrochen = $true; Zip = ''; Sha256 = ''; Testbericht = ''; Bereiche = $bereiche } }
        }
        foreach ($s in @(Get-Schritte $Auftrag)) {
            $script:Bereich = $s.Bereich
            Send-Fortschritt 'Liest'
            if (-not $script:Abbruch) {
                $e = Invoke-Bereich $s $s.Lesen; if ($mitRolle) { $e.Rolle = $Auftrag.Modus }
                # Derselbe Worker unter einem zweiten Namen zählt nur einmal
                if (@($bereiche | Where-Object { $_.System -eq $e.System -and $_.Bereich -eq $e.Bereich })) { continue }
                if ($e.Daten) { Write-Json "systeme/$($e.System)/$($e.Bereich).json" $e.Daten }
                $bereiche += $e
                Send-Fortschritt '' $e
            }
            if ($script:Abbruch) { return @{ Abgebrochen = $true; Zip = ''; Sha256 = ''; Testbericht = ''; Bereiche = $bereiche } }
        }
        # Ein ZIP ohne ein einziges System nähme die App nicht an
        if (-not @($bereiche).Count) { return @{ Abgebrochen = $true; Meldung = 'Kein System gelesen, es gibt nichts weiterzugeben. Bitte Namen und Netz prüfen, zum Beispiel mit «Vorab prüfen».'; Zip = ''; Sha256 = ''; Testbericht = ''; Bereiche = @() } }
        $ende = Get-Date
        Write-Json 'sammler.json' ([ordered]@{ Format = $(if ($Auftrag.Kontrolle) { 4 } elseif ($zentral -and $Auftrag.Dieser) { 3 } elseif ($zentral) { 2 } else { 1 }); Version = $script:Version; Modus = $Auftrag.Modus; Beginn = Get-Einfach $beginn; Ende = Get-Einfach $ende; Administrator = $admin; Tage = $Auftrag.Tage })
        Write-Json 'bereiche.json' @(foreach ($e in $bereiche) { $z = [ordered]@{ System = $e.System; Bereich = $e.Bereich; Status = $e.Status; Grund = $e.Grund; NichtLesbar = $e.NichtLesbar }; if ($mitRolle) { $z.Rolle = $e.Rolle }; $z })
        $bericht = Get-Testbericht $Auftrag $bereiche $admin ([int]($ende - $beginn).TotalSeconds)
        Write-Datei 'protokoll.txt' $bericht
        $paket = Write-Paket $Auftrag.Zielordner $(if ($Auftrag.Modus -eq 'EntraId') { 'EntraID' } else { Get-Systemname $env:COMPUTERNAME }) $beginn $bericht
        $paket.Abgebrochen = $false; $paket.Bereiche = $bereiche
        $paket
    }
    finally {
        Disconnect-Mandant
        try { Remove-Arbeitsordner }
        catch { $script:Rest = "Der Arbeitsordner «$(Split-Path $script:Arbeit -Leaf)» liess sich nicht entfernen. Bitte löschen Sie ihn von Hand."; if ($paket) { $paket.Hinweis += $script:Rest } }
        $script:Melder = $null
    }
}

# =====================================================================
# Texte für Fenster und Textmodus
# =====================================================================

# Ohne Auftrag die ganze Liste, sonst nur, was dieser Lauf liest
# «6 Worker, 3 Server»
function Get-Systemzahl($Systeme) {
    $w = @($Systeme | Where-Object { $_.Rolle -eq 'Worker' }).Count; $s = @($Systeme | Where-Object { $_ }).Count - $w
    @($(if ($w) { "$w Worker" }), $(if ($s) { "$s Server" }) | Where-Object { $_ }) -join ', '
}
function Get-Systemtext([int]$Anzahl) { if ($Anzahl -eq 1) { '1 System' } else { "$Anzahl Systemen" } }

# Was auf den anderen Systemen nötig ist und dort entsteht
function Get-Zielhinweis($Systeme) {
    $n = @($Systeme | Where-Object { $_ }).Count; $wo = "den $n Systemen"; if ($n -eq 1) { $wo = 'dem gewählten System' }
    "Nötig ist ein Konto mit Administratorrechten auf $wo. Dort entstehen Einträge im Ereignisprotokoll wie bei jeder Anmeldung. Protokolliert Windows dort Skripte, steht auch der Text des Sammlers darin."
}

# Was vor dem Start beim Kunden zu melden ist. Leer, wenn weder andere Systeme noch Active Directory gelesen werden.
function Get-Starthinweis([hashtable]$Auftrag) {
    if ($Auftrag.Modus -ne 'Verwaltungsserver') { return '' }
    $teile = @()
    if ($Auftrag.Systeme.Count) { $teile += Get-Zielhinweis $Auftrag.Systeme }
    if ($Auftrag.ActiveDirectory -ne $false) { $teile += 'Active Directory: Der Sammler fragt Administratorgruppen und auffällige Konten in kurzer Folge ab. Das kann wie ein Angriff aussehen und einen Alarm auslösen.' }
    if ($teile.Count) { $teile += 'Bitte informieren Sie das Sicherheitsteam vor dem Start.' }
    $teile -join ' '
}

# Zeilen der anderen Systeme in der Leseliste
function Get-Zielliste($Systeme) {
    $w = @($Systeme | Where-Object { $_.Rolle -eq 'Worker' }).Count; $s = @($Systeme | Where-Object { $_ }).Count - $w
    if ($w) { @{ Ziel = $true; Bereich = 'ziele-worker'; Titel = "$w Worker"; Beschreibung = 'Defender, FSLogix, Versionen, Zustand, Zertifikate, Teams und Edge, Dienste und Autostart, Gruppenrichtlinien bei der Anmeldung, Verbindungen, Absicherung, Ereignisse'; Quellen = 'PowerShell-Remoting (WinRM)', 'dieselben Befehle wie auf', 'dem Worker selbst' } }
    if ($s) { @{ Ziel = $true; Bereich = 'ziele-server'; Titel = "$s Server"; Beschreibung = 'Defender, Versionen, Zustand, Zertifikate, Absicherung und Ereignisse. Erkennt der Sammler dort einen Citrix-Worker, liest er ihn als Worker'; Quellen = @('PowerShell-Remoting (WinRM)') } }
}

# Zeile des eigenen Servers. Was er ist, weiss der Sammler hier schon vor dem Lesen.
function Get-Eigenzeile {
    $text = 'Defender, Versionen, Zustand, Zertifikate, Absicherung und Ereignisse'; $rolle = Get-Rolle ''
    if ($rolle -eq 'Worker') { $text = 'Ein Citrix-Worker. Defender, FSLogix, Versionen, Zustand, Zertifikate, Teams und Edge, Dienste und Autostart, Gruppenrichtlinien bei der Anmeldung, Verbindungen, Absicherung, Ereignisse' }
    elseif ($rolle -eq 'Arbeitsplatz') { $text = 'Ein persönlicher Arbeitsplatz. Er wird nur gezählt und nicht gelesen' }
    @{ Ziel = $true; Bereich = 'ziel-eigen'; Titel = 'Dieser Server'; Beschreibung = $text; Quellen = 'dieselben Befehle wie im', 'Modus «Citrix-Worker»' }
}

function Get-Leseliste([string]$Modus, [hashtable]$Auftrag) {
    if ($Modus -eq 'EntraId') {
        $alle = @{ Bereich = 'entra'; Titel = 'Einstellungen des Mandanten'; Laufend = 'Einstellungen des Mandanten werden gelesen'; Beschreibung = 'Sicherheitsstandards, bedingter Zugriff, Anmeldeverfahren, Rechte von Benutzern und Gästen'; Quellen = 'Invoke-MgGraphRequest, nur GET', 'Policy.Read.All' },
        @{ Bereich = 'entra-rollen'; Titel = 'Administratoren'; Laufend = 'Administratoren werden gelesen'; Beschreibung = 'Wer eine Administratorrolle hat, ob Gast oder aus dem lokalen Verzeichnis. Namen dieser Konten kommen ins ZIP'; Quellen = 'Invoke-MgGraphRequest, nur GET', 'RoleManagement.Read.Directory' },
        @{ Bereich = 'entra-anwendungen'; Titel = 'Anwendungen'; Laufend = 'Anwendungen werden gelesen'; Beschreibung = 'Freiwillig. Namen der Anwendungen, Zahl ihrer Geheimnisse und Gültigkeit ihrer Zertifikate. Keine Geheimnisse, keine Schlüssel'; Quellen = 'Invoke-MgGraphRequest, nur GET', 'Application.Read.All' }
        $alle | Where-Object { Test-Gewuenscht $_.Bereich $Auftrag.Nur }
        return
    }
    if ($Modus -eq 'Verwaltungsserver') {
        if ($Auftrag.Dieser) { Get-Eigenzeile }
        if ($Auftrag.Systeme.Count) { Get-Zielliste $Auftrag.Systeme }
        if (-not $Auftrag -or $Auftrag.Gruppenrichtlinien) { @{ Bereich = 'gpo'; Titel = 'Gruppenrichtlinien'; Laufend = 'Gruppenrichtlinien werden gelesen'; Beschreibung = 'Nur Name und Kennung der Richtlinien, die etwas zu Defender oder FSLogix setzen, und welche Werte. Die App nennt damit, welche Richtlinie eine Einstellung setzt'; Quellen = 'Get-GPO', 'Get-GPRegistryValue', 'Registry.xml in SYSVOL' } }
        if (-not $Auftrag -or $Auftrag.ActiveDirectory -ne $false) { @{ Bereich = 'ad'; Titel = 'Active Directory'; Laufend = 'Active Directory wird gelesen'; Beschreibung = 'Kennwortregeln, Administratorgruppen und auffällige Konten der Domäne. Namen der auffälligen Konten kommen ins ZIP, Kennwörter nie'; Quellen = 'LDAP-Suche, nur lesend', 'Suche nach «cpassword»', 'in SYSVOL' } }
        if (-not $Auftrag -or $Auftrag.DeliveryController) { @{ Bereich = 'citrix'; Titel = 'Citrix'; Laufend = 'Citrix wird gelesen'; Beschreibung = 'Anmeldedauer, Auslastung und gescheiterte Verbindungen der letzten 30 Tage. Namen der Bereitstellungsgruppen, keine Benutzernamen'; Quellen = 'Invoke-WebRequest, nur GET', 'an den Delivery Controller' } }
        if (-not $Auftrag -or $Auftrag.Containerfreigabe) { @{ Bereich = 'container'; Titel = 'FSLogix-Container'; Laufend = 'FSLogix-Container werden gezählt'; Beschreibung = 'Nur Zahlen: Anzahl, Grösse, letzte Änderung, freier Platz. Keine Ordner- und Dateinamen'; Quellen = 'Get-ChildItem auf der Freigabe', 'Abgleich der Konten im Verzeichnis' } }
        return
    }
    @{ Bereich = 'defender'; Titel = 'Defender'; Laufend = 'Defender wird gelesen'; Beschreibung = 'Einstellungen, Ausschlüsse und Schutzstatus, und ob eine Richtlinie sie setzt'; Quellen = 'Get-MpPreference', 'Get-MpComputerStatus', 'HKLM\SOFTWARE\Policies\Microsoft\Windows Defender' }
    @{ Bereich = 'fslogix'; Titel = 'FSLogix'; Laufend = 'FSLogix wird gelesen'; Beschreibung = 'Werte zu Profilen und Office-Container'; Quellen = 'HKLM\SOFTWARE\FSLogix', 'HKLM\SOFTWARE\Policies\FSLogix' }
    @{ Bereich = 'version'; Titel = 'Versionen'; Laufend = 'Versionen werden gelesen'; Beschreibung = 'Windows-Build, installierte Updates und Programme mit Version und Installationsdatum'; Quellen = 'Registry, nur lesend', 'Get-CimInstance' }
    @{ Bereich = 'zustand'; Titel = 'Zustand'; Laufend = 'Zustand wird gelesen'; Beschreibung = 'Freier Platz der Laufwerke, ausstehender Neustart, Uhrzeit, Auslagerungsdatei, Arbeitsspeicher und Kennung der angewendeten Gruppenrichtlinien. Fragt den Domänencontroller nach der Uhrzeit'; Quellen = 'Get-CimInstance', 'Registry, nur lesend', 'LDAP, nur die Uhrzeit' }
    @{ Bereich = 'zertifikate'; Titel = 'Zertifikate'; Laufend = 'Zertifikate werden gelesen'; Beschreibung = 'Zertifikate des Computers: Name, Herausgeber, Ablauf und Zweck. Keine Schlüssel'; Quellen = 'Get-ChildItem', 'Cert:\LocalMachine\My' }
    @{ Bereich = 'teams-edge'; Titel = 'Teams und Edge'; Laufend = 'Teams und Edge werden gelesen'; Beschreibung = 'Version von Teams und zwei Richtlinien von Edge'; Quellen = 'Get-AppxPackage', 'HKLM\SOFTWARE\Policies\Microsoft\Edge' }
    @{ Bereich = 'ballast'; Titel = 'Dienste und Autostart'; Laufend = 'Dienste und Autostart werden gelesen'; Beschreibung = 'Dienste, Aufgaben von Windows und Programme im Autostart. Nur Namen, keine Pfade und Parameter'; Quellen = 'Get-CimInstance', 'Get-ScheduledTask', 'Registry, nur lesend' }
    @{ Bereich = 'anmeldung'; Titel = 'Gruppenrichtlinien bei der Anmeldung'; Laufend = 'Dauer der Gruppenrichtlinien wird gelesen'; Beschreibung = 'Nur die Dauer und der Name der Erweiterung. Keine Benutzernamen'; Quellen = 'Get-WinEvent', 'GroupPolicy/Operational, 8001 und 5016', 'Get-CimInstance' }
    @{ Bereich = 'verbindung'; Titel = 'Verbindungen'; Laufend = 'Verbindungen werden gemessen'; Beschreibung = 'Baut je drei kurze Verbindungen zu Delivery Controllern, Domänencontroller und Profilfreigabe auf, sendet darüber nichts und misst die Dauer. Eine Überwachung im Netz kann das melden. Nur private Adressen'; Quellen = 'Get-CimInstance', 'Registry, nur lesend', 'TCP-Verbindung zu höchstens 10 Zielen' }
    @{ Bereich = 'absicherung'; Titel = 'Absicherung'; Laufend = 'Absicherung wird gelesen'; Beschreibung = 'SMB, veraltete Anmeldungen, Windows-Firewall und LAPS, auf Domänencontrollern auch LDAP und Druckdienst. Nur Einstellungen, keine Kennwörter und keine Regeln der Firewall'; Quellen = 'Get-SmbServerConfiguration', 'Get-SmbClientConfiguration', 'Get-NetFirewallProfile', 'Get-CimInstance', 'Registry, nur lesend' }
    @{ Bereich = 'ereignis'; Titel = 'Ereignisse'; Laufend = 'Ereignisse werden gelesen'; Beschreibung = 'Abstürze, Neustarts, Dienste und FSLogix. Add-ins von Outlook: Name, Datei, Version und Hersteller. Defender: Name des Funds, Aktion und Fehlercode, ohne Datei. Gruppenrichtlinien: Zeitpunkte der Aktualisierung und Name der Richtlinie, deren Einstellung nicht übernommen wurde. Benutzer werden nur gezählt. Andere Warnungen und Fehler: nur Quelle, ID, Anzahl und Zeitpunkte'; Quellen = 'Get-WinEvent', 'nach fester Ereignisliste', 'Get-CimInstance' }
}

function Get-Anzahltext([int]$Anzahl, [string]$Eins, [string]$Viele) {
    if ($Anzahl -eq 1) { return "1 $Eins" }
    "$Anzahl $Viele"
}

# Ein Eintrag pro Bereich, auch wenn er von mehreren Workern stammt
# Was im ZIP steht. Kontonamen nennt der Satz nur, wenn wirklich welche darin sind.
# Sätze, die im Fenster und im Textmodus gleich lauten
function Get-Listentitel([string]$Modus, $Systeme) { if ($Modus -eq 'EntraId') { 'Das wird in Entra ID gelesen' } elseif ($Modus -eq 'Verwaltungsserver' -and $Systeme.Count) { "Das wird von $env:COMPUTERNAME aus gelesen" } else { "Das wird auf $env:COMPUTERNAME gelesen" } }
# Ereignisse gibt es nur von Workern. Ob andere Systeme Worker sind, zeigt sich teils erst beim Lesen.
function Test-Zeitraum([hashtable]$Auftrag) { $Auftrag.Modus -eq 'Verwaltungsserver' -and ($Auftrag.Systeme.Count -gt 0 -or ($Auftrag.Dieser -and (Get-Rolle '') -eq 'Worker')) }
function Get-Netzsatz([string]$Modus) { if ($Modus -eq 'EntraId') { 'Internet: nur Abfragen an Microsoft' } else { 'Kein Internetzugriff in diesem Modus' } }
$script:Anmeldetext = 'Nach «Lesen starten» öffnet sich die Anmeldung von Microsoft. Nötig ist ein Konto mit der Rolle «Globaler Leser». Der Sammler speichert weder Kennwort noch Anmeldung und meldet sich am Ende ab. Das Modul von Microsoft legt dabei eine Datei in Ihrem Profil an und löscht sie beim Abmelden.'

function Get-Inhaltssatz($Bereiche) {
    $rollen = @($Bereiche | Where-Object { $_.Bereich -eq 'entra-rollen' })
    if ($rollen.Count) {
        if ($rollen[0].Anzahl) { return 'Es enthält Einstellungen des Mandanten und Namen von Konten.' }
        return 'Es enthält Einstellungen des Mandanten.'
    }
    foreach ($b in @($Bereiche | Where-Object { $_.Bereich -eq 'ad' -and $_.Daten })) {
        foreach ($teil in $b.Daten.Gruppen, $b.Daten.Konten) { foreach ($liste in $teil.Values) { if ($liste.Anzahl) { return 'Es enthält Servernamen, Einstellungen und Namen von Konten.' } } }
    }
    'Es enthält Servernamen und Einstellungen.'
}

function Get-Zusammenfassung($Bereiche, [string]$Bereich) {
    $alle = @($Bereiche | Where-Object { $_.Bereich -eq $Bereich })
    $gelesen = @($alle | Where-Object { $_.Status -ne 'nicht gelesen' }); $luecken = @($alle | Where-Object { $_.Status -ne 'gelesen' })
    $r = @{ Status = 'Gelesen'; Grund = '' }
    if ($gelesen.Count -eq 0) { $r.Status = 'Nicht gelesen' } elseif ($luecken.Count) { $r.Status = 'Teilweise gelesen' }
    if ($alle.Count -eq 1) {
        $r.Text = Get-Anzahltext $alle[0].Anzahl 'Eintrag' 'Einträge'
        if ($luecken.Count) { $r.Grund = $alle[0].Grund; $r.Text = $r.Grund }
        return $r
    }
    $r.Text = "von $($alle.Count) Workern"
    if ($gelesen.Count -lt $alle.Count) { $r.Text = "von $($gelesen.Count) von $($alle.Count) Workern" }
    $r.Grund = @($luecken | ForEach-Object { "$($_.System): $($_.Grund)" }) -join '. '
    if ($r.Grund) { $r.Text += ". $($r.Grund)" }
    $r
}

function Get-Abschluss([hashtable]$Auftrag, $Bereiche) {
    $zentral = Test-Zentral $Auftrag
    $luecken = @(if ($zentral) { $script:Ziele | Where-Object { $_.Stand -in 'Nicht gelesen', 'Teilweise gelesen' } | ForEach-Object { "$($_.Name): $($_.Detail)" } }
        foreach ($b in @(Get-Leseliste $Auftrag.Modus $Auftrag | Where-Object { -not $_.Ziel })) {
            $z = Get-Zusammenfassung $Bereiche $b.Bereich
            if ($z.Grund) { "$($b.Titel): $($z.Grund)" }
        })
    $r = @{ Titel = 'Fertig.'; Satz = 'Alle Bereiche wurden gelesen.' }
    if ($luecken.Count) { $r.Satz = $luecken[0]; $r.Titel = 'Fertig. ' + $(if ($luecken.Count -eq 1) { 'Eine Angabe fehlt.' } else { "$($luecken.Count) Angaben fehlen." }) }
    if ($zentral) {
        $alle = @($script:Ziele | Where-Object { $_.Stand -ne 'Übersprungen' }); $gelesen = @($alle | Where-Object { $_.Stand -in 'Gelesen', 'Teilweise gelesen' })
        $r.Satz = "$($gelesen.Count) von $(Get-Systemtext $alle.Count) gelesen. Das ZIP enthält alles, was lesbar war."
    }
    $r
}

# Mit -File übergibt Windows eine Liste als einen einzigen Text
function Get-Workerliste([string[]]$Worker) { @("$($Worker -join ',')" -split '[,;\s]+' | Where-Object { $_ }) }

# Namen von Hand. Ob es Server oder Worker sind, zeigt sich erst beim Lesen.
# Beim Neustart als Administrator nennt «NAME:Worker» auch die Rolle eines bestätigten Systems.
function Get-Startsysteme([string[]]$Namen) {
    foreach ($s in @(Get-Handsysteme $Namen)) {
        if ($s.Name -cmatch '^(.+):(Worker|Server)\z') { $s.Name = $Matches[1]; $s.Adresse = $Matches[1]; $s.Rolle = $Matches[2]; $s.Bestaetigt = $true }
        $s
    }
}
function Get-Handsysteme([string[]]$Namen) { @(Get-Workerliste $Namen | ForEach-Object { @{ Name = $_; Adresse = $_; System = ''; Rolle = 'Server'; Gruppe = ''; Hinweis = ''; Bestaetigt = $false } }) }

# «1,3-8» oder «alle». Was nicht ganz stimmt, ergibt nichts, damit niemand das Falsche liest.
function Get-Auswahl([string]$Eingabe, [int]$Anzahl) {
    if ($Eingabe.Trim() -eq 'alle') { if ($Anzahl) { return 1..$Anzahl } else { return } }
    $nummern = @()
    foreach ($t in @($Eingabe -replace '\s*-\s*', '-' -split '[,;\s]+' | Where-Object { $_ })) {
        if ($t -notmatch '^(\d{1,4})(?:-(\d{1,4}))?$') { return }
        $von = [int]$Matches[1]; $bis = $von; if ($Matches[2]) { $bis = [int]$Matches[2] }
        if ($von -lt 1 -or $bis -gt $Anzahl -or $bis -lt $von) { return }
        $nummern += $von..$bis
    }
    $nummern | Sort-Object -Unique
}

$script:Stillsatz = "Seit über $script:Stilltage Tagen keine Anmeldung in der Domäne, Erfahrungswert fleXunite."
function Get-Arbeitsplatzsatz([int]$Anzahl) {
    if ($Anzahl -eq 1) { return '1 persönlicher Arbeitsplatz ist nur gezählt und steht nicht zur Wahl, weil der Name oft eine Person nennt.' }
    "$Anzahl persönliche Arbeitsplätze sind nur gezählt und stehen nicht zur Wahl, weil ihre Namen oft Personen nennen."
}

# =====================================================================
# Kontrolle nach dem Beheben: Auftrag aus der App
# =====================================================================

$script:Auftragsname = 'kontrolle.json'

# So viel kann der Sammler je Rolle lesen
function Get-Rollenbereiche([string]$Rolle) {
    if ($Rolle -eq 'Worker') { Get-Leseliste 'Worker' | ForEach-Object { $_.Bereich } }
    elseif ($Rolle -eq 'Server') { $script:Serverbereiche }
    elseif ($Rolle -eq 'Verwaltungsserver') { 'ad' }
    elseif ($Rolle -eq 'EntraId') { Get-Leseliste 'EntraId' | ForEach-Object { $_.Bereich } }
}

function Test-Fremdfeld($Objekt, [string[]]$Erlaubt) { @($Objekt.PSObject.Properties | Where-Object { $Erlaubt -cnotcontains $_.Name }).Count -gt 0 }

# Liest den Auftrag neben dem Skript. Ausgeführt wird daraus nichts: Es zählen nur Namen, bekannte Bereiche und Tage. Im Zweifel gilt er ganz als ungültig.
function Read-Kontrolle([string]$Ordner) {
    $pfad = Join-Path $Ordner $script:Auftragsname
    if (-not (Test-Path -LiteralPath $pfad)) { return }
    if ((Get-Item -LiteralPath $pfad).Length -gt 1MB) { return @{ Fehler = 'Die Datei ist grösser als 1 MB.' } }
    try { $k = ConvertFrom-Json (Get-Content -LiteralPath $pfad -Raw -Encoding UTF8) } catch { return @{ Fehler = 'Die Datei ist nicht lesbar.' } }
    if ("$($k.Format)" -notmatch '^\d+\z') { return @{ Fehler = 'Die Datei ist kein Auftrag der App.' } }
    if ("$($k.Format)" -ne '1') { return @{ Fehler = 'Der Auftrag stammt aus einer neueren App. Bitte den Sammler neu herunterladen.' } }
    if (Test-Fremdfeld $k 'Format', 'Erstellt', 'Modus', 'Tage', 'Systeme') { return @{ Fehler = 'Die Datei enthält unbekannte Angaben.' } }
    if ("$($k.Erstellt)" -notmatch '^(\d{4})-(\d\d)-(\d\d)\z') { return @{ Fehler = 'Das Datum fehlt.' } }
    $r = @{ Fehler = ''; Erstellt = "$($Matches[3]).$($Matches[2]).$($Matches[1])"; Modus = "$($k.Modus)"; Tage = 0; Systeme = @() }
    if ($r.Modus -cnotin 'Verwaltungsserver', 'EntraId') { return @{ Fehler = 'Der Modus ist unbekannt.' } }
    if ("$($k.Tage)" -notmatch '^([1-9]|[12]\d|30)\z') { return @{ Fehler = 'Die Anzahl Tage ist ungültig.' } }
    $r.Tage = [int]"$($k.Tage)"; $n = @($k.Systeme | Where-Object { $_ }).Count
    if (-not $n) { return @{ Fehler = 'Er nennt keine Systeme.' } }
    if ($n -gt $script:MaxSysteme) { return @{ Fehler = "Er nennt mehr als $script:MaxSysteme Systeme." } }
    $schon = @{}
    foreach ($s in $k.Systeme) {
        if (Test-Fremdfeld $s 'Name', 'Rolle', 'Bereiche') { return @{ Fehler = 'Die Datei enthält unbekannte Angaben.' } }
        $name = "$($s.Name)"; $rolle = "$($s.Rolle)"; $erlaubt = @(Get-Rollenbereiche $rolle); $bereiche = @($s.Bereiche | ForEach-Object { "$_" })
        if ($name -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,253}\z' -or $name -match '^([\d.]+|localhost(\..*)?)\z') { return @{ Fehler = 'Ein Name ist ungültig.' } }
        if ($rolle -cnotin 'Worker', 'Server', 'Verwaltungsserver', 'EntraId' -or ($rolle -eq 'EntraId') -ne ($r.Modus -eq 'EntraId')) { return @{ Fehler = 'Eine Rolle ist ungültig.' } }
        if (-not $bereiche.Count -or @($bereiche | Where-Object { $erlaubt -cnotcontains $_ }).Count) { return @{ Fehler = 'Ein Bereich ist unbekannt.' } }
        if ($schon.ContainsKey("$(Get-Systemname $name)|$rolle")) { return @{ Fehler = 'Ein System steht doppelt darin.' } }
        $schon["$(Get-Systemname $name)|$rolle"] = $true
        $r.Systeme += @{ Name = $name; Rolle = $rolle; Bereiche = $bereiche }
    }
    if ($r.Modus -eq 'EntraId' -and $r.Systeme.Count -ne 1) { return @{ Fehler = 'Er nennt mehr als einen Mandanten.' } }
    $r
}

# Macht aus dem Auftrag, was von hier aus zu lesen ist. Was von hier aus nicht geht, steht als Satz in «Auslassung».
function Get-Kontrollauftrag([hashtable]$Kontrolle, [hashtable]$Auftrag) {
    $r = @{ Modus = $Kontrolle.Modus; Tage = $Kontrolle.Tage; Worker = @(); Systeme = @(); Dieser = $false; Eigen = @{}; ActiveDirectory = $false; Gruppenrichtlinien = $false; DeliveryController = ''; Containerfreigabe = ''
        Zielordner = $Auftrag.Zielordner; Vorab = $Auftrag.Vorab; Kontrolle = $Kontrolle; Ohne = $Auftrag; Auslassung = @(); Fehler = '' }
    if ($Kontrolle.Modus -eq 'EntraId') { $r.Nur = $Kontrolle.Systeme[0].Bereiche; return $r }
    $eigenes = Get-Systemname $env:COMPUTERNAME; $worker = (Get-Rolle '') -eq 'Worker'; $schon = @(); $uebrige = @()
    foreach ($s in $Kontrolle.Systeme) {
        $name = Get-Systemname $s.Name
        if ($s.Rolle -eq 'Verwaltungsserver') {
            if ($name -eq $eigenes) { $r.ActiveDirectory = $true } else { $r.Auslassung += "Active Directory gehört in der Akte zu $name. Für diese Kontrolle starten Sie den Sammler mit dem Auftrag dort." }
            continue
        }
        if ($schon -contains $name) { $r.Auslassung += "$name steht in der Akte als Worker und als Server. Gelesen wird es nur als $(@($Kontrolle.Systeme | Where-Object { (Get-Systemname $_.Name) -eq $name -and $_.Rolle -ne 'Verwaltungsserver' })[0].Rolle)."; continue }
        $schon += $name
        if ($name -eq $eigenes) { $r.Dieser = $true; $r.Eigen = @{ Rolle = $s.Rolle; Bereiche = $s.Bereiche } }
        elseif ($worker) { $uebrige += $name }
        else { $r.Systeme += @{ Name = $name; Adresse = $s.Name; System = ''; Rolle = $s.Rolle; Gruppe = ''; Hinweis = ''; Bestaetigt = $true; Bereiche = $s.Bereiche } }
    }
    if ($uebrige.Count) { $r.Auslassung += "Nicht in diesem Lauf: $($uebrige -join ', '). $eigenes ist ein Citrix-Worker und liest nur sich selbst. Für die übrigen starten Sie den Sammler mit dem Auftrag auf dem Verwaltungsserver." }
    if (-not $r.Systeme.Count -and -not $r.Dieser -and -not $r.ActiveDirectory) { $r.Fehler = $r.Auslassung -join ' ' }
    $r
}

# Liegt ein Auftrag neben dem Skript, gilt er, ausser jemand hat beim Start selbst gewählt. Gelesen wird auch dann erst nach der Bestätigung.
function Get-MitKontrolle([hashtable]$Auftrag, [string]$Ordner, [bool]$Ohne) {
    if ($Ohne) { return $Auftrag }
    $k = Read-Kontrolle $Ordner
    if (-not $k) { return $Auftrag }
    if ($Auftrag.Modus -or $Auftrag.Systeme.Count -or $Auftrag.SystemeSuchen -or $Auftrag.Dieser -or $Auftrag.Worker.Count -or $Auftrag.DeliveryController -or $Auftrag.Containerfreigabe -or $null -ne $Auftrag.ActiveDirectory -or $Auftrag.Gruppenrichtlinien) {
        Write-Host "Der Auftrag «$script:Auftragsname» wird nicht verwendet, weil Sie beim Start selbst gewählt haben."; return $Auftrag
    }
    $grund = $k.Fehler
    if (-not $grund) { $r = Get-Kontrollauftrag $k $Auftrag; if (-not $r.Fehler) { return $r }; $grund = $r.Fehler }
    $Auftrag.Hinderung = "Der Auftrag «$script:Auftragsname» wird nicht verwendet. $grund"
    $Auftrag
}

$script:Kontrolltitel = 'Kontrolle nach dem Beheben'
function Get-Kontrolluntertitel([hashtable]$Auftrag) { "Auftrag aus der App vom $($Auftrag.Kontrolle.Erstellt). Gelesen wird nur, was die Kontrolle braucht." }

# Je System, was dieser Lauf davon liest
function Get-Kontrollsysteme([hashtable]$Auftrag) {
    if ($Auftrag.Modus -eq 'EntraId') { @{ Name = 'Mandant'; Bereiche = $Auftrag.Nur; Moeglich = @(Get-Rollenbereiche 'EntraId') }; return }
    if ($Auftrag.Dieser -or $Auftrag.ActiveDirectory) {
        $b = @(); $m = @(); if ($Auftrag.Dieser) { $b += $Auftrag.Eigen.Bereiche; $m += Get-Rollenbereiche $Auftrag.Eigen.Rolle }; if ($Auftrag.ActiveDirectory) { $b += 'ad'; $m += 'ad' }
        @{ Name = "$(Get-Systemname $env:COMPUTERNAME) (dieser Rechner)"; Bereiche = $b; Moeglich = $m }
    }
    foreach ($s in $Auftrag.Systeme) { @{ Name = $s.Name; Bereiche = $s.Bereiche; Moeglich = @(Get-Rollenbereiche $s.Rolle) } }
}

# Systeme mit denselben Bereichen stehen in einer Zeile
function Get-Kontrollzeilen([hashtable]$Auftrag) {
    $zeilen = @()
    foreach ($s in @(Get-Kontrollsysteme $Auftrag)) {
        $titel = foreach ($b in @(Get-Leseliste 'Worker') + @(Get-Leseliste 'Verwaltungsserver') + @(Get-Leseliste 'EntraId')) {
            if ($s.Bereiche -notcontains $b.Bereich) { continue }
            if ($b.Bereich -eq 'ereignis') { "Ereignisse der letzten $(if ($Auftrag.Tage -eq 1) { '24 Stunden' } else { "$($Auftrag.Tage) Tage" })" } else { $b.Titel }
        }
        $text = $titel -join ', '; $gleich = @($zeilen | Where-Object { $_.Bereiche -eq $text })
        if ($gleich.Count) { $gleich[0].Namen += ", $($s.Name)" } else { $zeilen += @{ Namen = $s.Name; Bereiche = $text } }
    }
    $zeilen
}

# Alles, was vor dem Start zu wissen ist
function Get-Kontrollhinweise([hashtable]$Auftrag) {
    $systeme = @(Get-Kontrollsysteme $Auftrag); $n = @($systeme | ForEach-Object { $_.Bereiche } | Select-Object -Unique).Count; $m = @($systeme | ForEach-Object { $_.Moeglich } | Select-Object -Unique).Count
    $zahl = "$n statt $m Bereiche"; if ($n -eq $m) { $zahl = Get-Anzahltext $n 'Bereich' 'Bereiche' }
    "$(Get-Anzahltext $systeme.Count 'System' 'Systeme'), $zahl. Alles Übrige in der Akte bleibt, wie es ist."
    $Auftrag.Auslassung
    if ($Auftrag.ActiveDirectory -or $Auftrag.Nur -contains 'entra-rollen') { 'Namen auffälliger Konten oder von Administratoren kommen ins ZIP, Kennwörter nie.' }
    $start = Get-Starthinweis $Auftrag; if ($start) { $start }
    if ($Auftrag.Modus -eq 'EntraId') { $script:Anmeldetext }
}

# =====================================================================
# Zeitplan: die einzige Änderung am System, nur auf Klick
# =====================================================================

$script:Aufgabenname = 'fleXunite Sammler'
$script:Plandatei = 'zeitplan.json'
$script:Zeitplan = $null; $script:Planseite = ''
$script:Wochentage = @{ Kurz = 'Mo'; Lang = 'Montag'; Englisch = 'Monday'; Bit = 2 }, @{ Kurz = 'Di'; Lang = 'Dienstag'; Englisch = 'Tuesday'; Bit = 4 }, @{ Kurz = 'Mi'; Lang = 'Mittwoch'; Englisch = 'Wednesday'; Bit = 8 }, @{ Kurz = 'Do'; Lang = 'Donnerstag'; Englisch = 'Thursday'; Bit = 16 },
@{ Kurz = 'Fr'; Lang = 'Freitag'; Englisch = 'Friday'; Bit = 32 }, @{ Kurz = 'Sa'; Lang = 'Samstag'; Englisch = 'Saturday'; Bit = 64 }, @{ Kurz = 'So'; Lang = 'Sonntag'; Englisch = 'Sunday'; Bit = 1 }

function Get-Kontosid([string]$Konto) { try { ([Security.Principal.NTAccount]$Konto).Translate([Security.Principal.SecurityIdentifier]).Value } catch { '' } }

# Eine Freigabe oder ein Wechseldatenträger ist beim nächsten Lauf vielleicht nicht da, und andere könnten dort das Skript austauschen
function Get-Laufwerksfehler([string]$Ordner) {
    if ($Ordner -match '^([A-Za-z]:)\\' -and @(Get-CimInstance -ClassName Win32_LogicalDisk -Filter 'DriveType=3' | Where-Object { $_.DeviceID -eq $Matches[1] }).Count) { return '' }
    'Der Sammler muss auf einem festen Laufwerk dieses Servers liegen.'
}

# Kürzel der Rechte in SDDL für Dateien und Ordner (Microsoft, ACE Strings). Unbekannte gelten als Vollzugriff.
$script:Rechtekuerzel = @{ CC = 0x1; DC = 0x2; LC = 0x4; SW = 0x8; RP = 0x10; WP = 0x20; DT = 0x40; LO = 0x80; CR = 0x100; SD = 0x10000; RC = 0x20000; WD = 0x40000; WO = 0x80000
    GA = 0x10000000; GX = 0x20000000; GW = 0x40000000; GR = 0x0; FA = 0x1F01FF; FR = 0x120089; FW = 0x120116; FX = 0x1200A0 }
# Anlegen, Ändern, Löschen, Rechte und Besitz übernehmen. Für Ordner darüber zählt nur, ob man darin etwas löschen, umbenennen oder Rechte ändern kann.
$script:Schreibmaske = 0x500D0156; $script:Darueber = 0x100D0040

# Liest Besitzer und Erlaubnisse aus dem Text von Get-Acl. Der ist in jeder Sprache von Windows gleich. Ist er nicht ganz verständlich, kommt nichts zurück.
function Get-Zugriffe([string]$Sddl) {
    if ($Sddl -notmatch '^O:(.+?)G:.+?D:([A-Z]*)((\([^()]*\))+)(S:.*)?\z' -or $Matches[2] -match 'NO') { return }
    $besitzer = $Matches[1]; $teile = @($Matches[3].Trim('()') -split '\)\(')
    $r = @(@{ Wer = $besitzer; Maske = 0x10000000; Erbt = $false })
    foreach ($t in $teile) {
        $f = $t -split ';'
        if ($f.Count -ne 6) { return }
        if ($f[0] -eq 'D') { continue }
        if ($f[0] -ne 'A') { return }
        $m = [long]0
        if ($f[2] -match '^0x[0-9a-fA-F]{1,8}\z') { $m = [long]$f[2] }
        else { foreach ($k in @($f[2] -split '(..)' | Where-Object { $_ })) { if ($script:Rechtekuerzel.ContainsKey($k)) { $m = $m -bor $script:Rechtekuerzel[$k] } else { $m = $m -bor 0x10000000 }; if ($k -eq 'GR') { $m = $m -bor 1 } } }
        $r += @{ Wer = $f[5]; Maske = $m; Erbt = $f[1] -match 'IO' }
    }
    $r
}

# SYSTEM, Administratoren, Domänen- und Organisations-Admins, TrustedInstaller und «Ersteller» dürfen
function Test-Verwalter([string]$Wer, [string[]]$Erlaubt) { $Wer -in 'SY', 'BA', 'DA', 'EA', 'LA', 'CO', 'OW' -or $Erlaubt -contains $Wer -or $Wer -match '^S-1-(5-18|5-32-544|3-0|3-4|5-80-956008885-3418522649-1831038044-1853292631-2271478464|5-21-\d+-\d+-\d+-(500|512|519))\z' }
function Get-Werdarf([string]$Wer) {
    switch -Regex ($Wer) { '^(BU|S-1-5-32-545)\z' { return 'Benutzer' } '^(AU|S-1-5-11)\z' { return 'alle angemeldeten Benutzer' } '^(WD|S-1-1-0)\z' { return 'Jeder' } '^(IU|S-1-5-4)\z' { return 'angemeldete Personen' } }
    'ein anderes Konto'
}

# Die Aufgabe läuft mit hohen Rechten auf allen gewählten Systemen. Wer Skript oder Ordner ändern kann, hätte diese Rechte auch.
# Offen heisst: Es ist belegt, dass andere etwas ändern können. Sonst liess es sich vielleicht nur nicht lesen.
function Get-Ordnerschutz([string]$Ordner, [string[]]$Erlaubt) {
    $r = @{ Fehler = Get-Laufwerksfehler $Ordner; Warnung = ''; Offen = $false }; if ($r.Fehler) { return $r }
    $orte = @($Ordner, (Join-Path $Ordner 'Sammler.ps1'), (Join-Path $Ordner $script:Plandatei) | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { @{ Pfad = $_; Maske = $script:Schreibmaske; Oben = $false } })
    $oben = Split-Path $Ordner -Parent
    while ($oben) {
        # Die Wurzel eines Laufwerks lässt sich weder löschen noch umbenennen, das Recht dazu stört dort nicht
        $weiter = Split-Path $oben -Parent; $maske = $script:Darueber; if (-not $weiter) { $maske = $maske -band -bnot 0x10000 }
        $orte += @{ Pfad = $oben; Maske = $maske; Oben = $true }; $oben = $weiter
    }
    $leser = @()
    foreach ($o in $orte) {
        $wo = 'Den Ordner des Sammlers'; if ($o.Oben) { $wo = "Den Ordner darüber ($($o.Pfad))" }
        try {
            if ("$((Get-Item -LiteralPath $o.Pfad -Force).Attributes)" -match 'ReparsePoint') { $r.Fehler = 'Der Ordner des Sammlers ist eine Verknüpfung auf einen anderen Ordner. Bitte den Sammler in einen gewöhnlichen Ordner legen.'; return $r }
            $zugriffe = @(Get-Zugriffe (Get-Acl -LiteralPath $o.Pfad).Sddl)
        }
        catch { $zugriffe = @() }
        if (-not $zugriffe.Count) { $r.Fehler = 'Die Rechte am Ordner des Sammlers sind nicht lesbar. Ohne sie lässt sich nicht sagen, ob er geschützt ist.'; return $r }
        foreach ($z in $zugriffe) {
            if ((Test-Verwalter $z.Wer $Erlaubt) -or ($o.Oben -and $z.Erbt)) { continue }
            if ($z.Maske -band $o.Maske) { $r.Fehler = "$wo dürfen nicht nur Administratoren ändern, sondern auch: $(Get-Werdarf $z.Wer). $(if ($o.Oben) { 'Bitte den Sammler in einen anderen Ordner legen, zum Beispiel direkt auf C:.' } else { 'Die Kurzanleitung nennt den Befehl für einen geschützten Ordner.' })"; $r.Offen = $true; return $r }
            if (-not $o.Oben -and $z.Maske -band 1 -and $z.Wer -notmatch '^(AC|S-1-15-2-\d+)\z') { $leser += Get-Werdarf $z.Wer }
        }
    }
    if ($leser.Count) { $r.Warnung = "Die ZIP dort lesen können auch: $(@($leser | Select-Object -Unique) -join ', '). Sie enthalten Kontonamen und Schwachstellen." }
    $r
}

# Zuerst daneben, dann darüber: Ist der Datenträger voll, bleibt die alte Auswahl ganz. Kopiert statt verschoben, damit der Besitzer der Datei gleich bleibt.
function Write-Zeitplan([string]$Ordner, [string]$Text) {
    $pfad = Join-Path $Ordner $script:Plandatei; $neu = "$pfad.neu"
    try { Set-Content -LiteralPath $neu -Value $Text -Encoding UTF8; Copy-Item -LiteralPath $neu -Destination $pfad -Force }
    finally { if (Test-Path -LiteralPath $neu) { Remove-Item -LiteralPath $neu } }
}
function Remove-Zeitplandatei([string]$Ordner) { $p = Join-Path $Ordner $script:Plandatei; if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p } }

# Was der geplante Lauf liest. Ausgeführt wird daraus nichts, und im Zweifel gilt die Datei ganz als ungültig.
function Read-Zeitplan([string]$Ordner) {
    $pfad = Join-Path $Ordner $script:Plandatei
    if (-not (Test-Path -LiteralPath $pfad)) { return }
    $falsch = @{ Fehler = "Die Datei «$script:Plandatei» ist ungültig. Bitte den Zeitplan neu einrichten."; Auftrag = $null; Konto = ''; Letzter = $null; Eingerichtet = '' }
    if ((Get-Item -LiteralPath $pfad).Length -gt 1MB) { return $falsch }
    try { $p = ConvertFrom-Json (Get-Content -LiteralPath $pfad -Raw -Encoding UTF8) } catch { return $falsch }
    if ("$($p.Format)" -ne '1' -or (Test-Fremdfeld $p 'Format', 'Konto', 'Tage', 'Systeme', 'DieserServer', 'DeliveryController', 'Containerfreigabe', 'ActiveDirectory', 'Gruppenrichtlinien', 'Letzter', 'Eingerichtet')) { return $falsch }
    if ("$($p.Tage)" -notmatch '^([1-9]|[12]\d|30)\z' -or "$($p.Konto)" -match '[\r\n]' -or "$($p.Eingerichtet)" -notmatch '^(S-1-[0-9-]{1,180})?\z') { return $falsch }
    foreach ($b in 'DieserServer', 'ActiveDirectory', 'Gruppenrichtlinien') { if ($p.$b -isnot [bool]) { return $falsch } }
    if ("$($p.DeliveryController)" -notmatch '^([A-Za-z0-9][A-Za-z0-9.-]{0,253})?\z' -or "$($p.Containerfreigabe)" -notmatch '^(\\\\[^/:*?"<>|\r\n]+)?\z' -or @($p.Systeme | Where-Object { $_ }).Count -gt $script:MaxSysteme) { return $falsch }
    $a = @{ Modus = 'Verwaltungsserver'; Tage = [int]"$($p.Tage)"; Worker = @(); Systeme = @(); Dieser = $p.DieserServer; DeliveryController = "$($p.DeliveryController)"; Containerfreigabe = "$($p.Containerfreigabe)"
        ActiveDirectory = $p.ActiveDirectory; Gruppenrichtlinien = $p.Gruppenrichtlinien; Zielordner = $Ordner }
    foreach ($s in $p.Systeme) {
        if (-not $s -or (Test-Fremdfeld $s 'Name', 'Rolle', 'Bestaetigt') -or "$($s.Name)" -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,253}\z' -or "$($s.Rolle)" -cnotin 'Worker', 'Server' -or $s.Bestaetigt -isnot [bool]) { return $falsch }
        $a.Systeme += @{ Name = Get-Systemname "$($s.Name)"; Adresse = "$($s.Name)"; System = ''; Rolle = "$($s.Rolle)"; Gruppe = ''; Hinweis = ''; Bestaetigt = $s.Bestaetigt }
    }
    $l = $null
    if ($p.Letzter) {
        if ((Test-Fremdfeld $p.Letzter 'Beginn', 'Erfolg', 'Text') -or $p.Letzter.Erfolg -isnot [bool]) { return $falsch }
        # PowerShell 7 macht aus dem Text schon beim Lesen ein Datum
        try { $l = @{ Beginn = [datetime]$p.Letzter.Beginn; Erfolg = $p.Letzter.Erfolg; Text = "$($p.Letzter.Text)" } } catch { return $falsch }
    }
    @{ Fehler = ''; Auftrag = $a; Konto = "$($p.Konto)"; Letzter = $l; Eingerichtet = "$($p.Eingerichtet)" }
}

# Eingerichtet: die SID der Person, die den Zeitplan eingeschaltet hat. Sie darf den Ordner ändern.
function ConvertTo-Zeitplan([hashtable]$Auftrag, [string]$Konto, $Letzter, [string]$Eingerichtet) {
    $d = [ordered]@{ Format = 1; Konto = $Konto; Tage = $Auftrag.Tage; DieserServer = [bool]$Auftrag.Dieser; DeliveryController = "$($Auftrag.DeliveryController)"; Containerfreigabe = "$($Auftrag.Containerfreigabe)"
        ActiveDirectory = $Auftrag.ActiveDirectory -ne $false; Gruppenrichtlinien = [bool]$Auftrag.Gruppenrichtlinien
        Systeme = @(foreach ($s in $Auftrag.Systeme) { [ordered]@{ Name = $(if ($s.Adresse) { $s.Adresse } else { $s.Name }); Rolle = $s.Rolle; Bestaetigt = [bool]$s.Bestaetigt } }) }
    if ($Eingerichtet) { $d.Eingerichtet = $Eingerichtet }
    if ($Letzter) { $d.Letzter = [ordered]@{ Beginn = $Letzter.Beginn.ToString('yyyy-MM-ddTHH:mm:ss', $script:Fest); Erfolg = $Letzter.Erfolg; Text = $Letzter.Text } }
    ConvertTo-Json -InputObject $d -Depth 4
}

# Legt die Aufgabe an oder ersetzt die eigene. Ein Kennwort kommt nirgends vor: «Password» heisst bei einem verwalteten Dienstkonto, dass Windows es selbst abruft.
function Set-Aufgabe([string[]]$Tage, [string]$Uhrzeit, [string]$Konto, [string]$Ordner) {
    $argumente = '-NoProfile -NonInteractive '; if ("$(Get-ExecutionPolicy -Scope Process)" -eq 'Bypass') { $argumente += '-ExecutionPolicy Bypass ' }
    $argumente += "-File `"$(Join-Path $Ordner 'Sammler.ps1')`" -Geplant"
    $aktion = New-ScheduledTaskAction -Execute "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -Argument $argumente -ErrorAction Stop
    $ausloeser = New-ScheduledTaskTrigger -Weekly -DaysOfWeek @($script:Wochentage | Where-Object { $Tage -contains $_.Kurz } | ForEach-Object { $_.Englisch }) -At $Uhrzeit -ErrorAction Stop
    # Ohne Zeitzone gilt die Uhr des Servers, auch nach der Zeitumstellung
    $ausloeser.StartBoundary = "$((Get-Date).ToString('yyyy-MM-dd', $script:Fest))T${Uhrzeit}:00"
    $wer = $Konto; $art = 'Password'; if (-not $Konto) { $wer = "$env:USERDOMAIN\$env:USERNAME"; $art = 'Interactive' }
    $prinzipal = New-ScheduledTaskPrincipal -UserId $wer -LogonType $art -RunLevel Highest -ErrorAction Stop
    $regeln = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ErrorAction Stop
    $null = Register-ScheduledTask -TaskName $script:Aufgabenname -TaskPath '\' -Action $aktion -Trigger $ausloeser -Principal $prinzipal -Settings $regeln -Description 'Liest nach Zeitplan und legt ein ZIP im Ordner des Sammlers ab. Ändern und entfernen im Fenster des Sammlers.' -Force -ErrorAction Stop
}
function Remove-Aufgabe { Unregister-ScheduledTask -TaskName $script:Aufgabenname -TaskPath '\' -Confirm:$false -ErrorAction Stop }
function Start-Aufgabe { Start-ScheduledTask -TaskName $script:Aufgabenname -TaskPath '\' -ErrorAction Stop }

# Stand: aus, an, fremd (gleicher Name, nicht vom Sammler) oder unbekannt (ohne Administratorrechte zeigt Windows die Aufgabe nicht)
function Get-Zeitplan([string]$Ordner) {
    $r = @{ Stand = 'aus'; Ordner = $Ordner; Tage = @(); Uhrzeit = ''; Konto = ''; Benutzer = ''; Laeuft = $false; Gesperrt = $false; Naechster = $null; LetzterStart = $null; Code = 0; Plan = $null }
    try { $a = Get-ScheduledTask -TaskName $script:Aufgabenname -TaskPath '\' -ErrorAction Stop }
    catch { if ("$($_.CategoryInfo.Category)" -ne 'ObjectNotFound' -or -not (Test-Administrator)) { $r.Stand = 'unbekannt' }; return $r }
    if (@($a.Actions).Count -ne 1 -or "$($a.Actions[0].Execute)" -notmatch '\\powershell\.exe\z' -or "$($a.Actions[0].Arguments)" -notmatch ' -File "([^"]+)[\\/]Sammler\.ps1" -Geplant\z') { $r.Stand = 'fremd'; return $r }
    $r.Stand = 'an'; $r.Ordner = $Matches[1]; $t = @($a.Triggers)[0]
    $r.Tage = @($script:Wochentage | Where-Object { [int]"0$($t.DaysOfWeek)" -band $_.Bit } | ForEach-Object { $_.Kurz })
    if ("$($t.StartBoundary)" -match 'T(\d\d:\d\d)') { $r.Uhrzeit = $Matches[1] }
    $r.Laeuft = "$($a.State)" -in 'Running', '4', 'Queued', '2'; $r.Benutzer = "$($a.Principal.UserId)"; $r.Gesperrt = "$($a.State)" -in 'Disabled', '1'
    try {
        $i = Get-ScheduledTaskInfo -TaskName $script:Aufgabenname -TaskPath '\' -ErrorAction Stop; $r.Code = [long]$i.LastTaskResult; $r.Naechster = $i.NextRunTime
        # Vor dem ersten Lauf steht dort der 30.11.1999
        if ($i.LastRunTime -and $i.LastRunTime.Year -gt 2000) { $r.LetzterStart = $i.LastRunTime }
    }
    catch { $null = $_ }
    $r.Plan = Read-Zeitplan $r.Ordner
    if (-not $r.Plan) { $r.Plan = @{ Fehler = "Die Datei «$script:Plandatei» fehlt. Bitte den Zeitplan neu einrichten oder entfernen."; Auftrag = $null; Konto = ''; Letzter = $null } }
    $r.Konto = $r.Plan.Konto
    $r
}

$script:Fremdaufgabe = "In der Aufgabenplanung gibt es schon eine Aufgabe «$script:Aufgabenname», die nicht vom Sammler stammt. Er rührt sie nicht an."

# Wer den Ordner ändern darf: die einrichtende Person und das gewählte Konto. Ein leerer Name heisst eigenes Konto.
function Get-Planerlaubt([string]$Konto) {
    $r = @{ Fehler = ''; Erlaubt = @(Get-EigeneSid) }; if (-not $Konto) { return $r }
    if ($Konto -notmatch '^[^\\/"\[\]:;|=,+*?<>\s]+\\[^\\/"\[\]:;|=,+*?<>\s]+\$\z') { $r.Fehler = 'Bitte das Dienstkonto mit Domäne angeben. Der Name endet mit $, zum Beispiel FIRMA\svc-sammler$.'; return $r }
    $sid = Get-Kontosid $Konto; if ($sid) { $r.Erlaubt += $sid } else { $r.Fehler = "Das Dienstkonto «$Konto» wurde nicht gefunden." }
    $r
}

# Prüft alles, bevor sich etwas ändert. Liefert den Grund, wenn es nicht geht, sonst einen leeren Text.
function Save-Zeitplan([hashtable]$Auftrag, [string[]]$Tage, [string]$Uhrzeit, [string]$Konto, [string]$Ordner) {
    if (-not (Test-Administrator)) { return 'Zum Einrichten muss der Sammler als Administrator laufen.' }
    if ($Auftrag.Modus -ne 'Verwaltungsserver' -or $Auftrag.Kontrolle) { return 'Den Zeitplan gibt es nur im Modus «Verwaltungsserver».' }
    if (-not @($script:Wochentage | Where-Object { $Tage -contains $_.Kurz }).Count) { return 'Bitte mindestens einen Wochentag wählen.' }
    if ($Uhrzeit -notmatch '^([01]\d|2[0-3]):[0-5]\d\z') { return 'Bitte die Uhrzeit als Stunden und Minuten angeben, zum Beispiel 20:00.' }
    $wer = Get-Planerlaubt $Konto; if ($wer.Fehler) { return $wer.Fehler }
    $alt = Get-Zeitplan $Ordner
    if ($alt.Stand -eq 'fremd') { return $script:Fremdaufgabe }
    if ($alt.Stand -eq 'unbekannt') { return 'Die Aufgabenplanung ist nicht lesbar.' }
    $schutz = Get-Ordnerschutz $Ordner $wer.Erlaubt; if ($schutz.Fehler) { return $schutz.Fehler }
    $pfad = Join-Path $Ordner $script:Plandatei; $vorher = $null
    try {
        if (Test-Path -LiteralPath $pfad) { $vorher = (Get-Content -LiteralPath $pfad -Raw -Encoding UTF8).TrimEnd() }
        $letzter = $null; if ($alt.Stand -eq 'an') { $letzter = $alt.Plan.Letzter }
        Write-Zeitplan $Ordner (ConvertTo-Zeitplan $Auftrag $Konto $letzter (Get-EigeneSid))
        Set-Aufgabe $Tage $Uhrzeit $Konto $Ordner
    }
    catch {
        $grund = Get-Grund $_
        try { if ($vorher) { Write-Zeitplan $Ordner $vorher } else { Remove-Zeitplandatei $Ordner } } catch { $null = $_ }
        return "Der Zeitplan liess sich nicht anlegen: $grund.$(if ($Konto) { ' Darf dieser Server das Dienstkonto verwenden?' })"
    }
    # Nach dem Umzug in einen anderen Ordner braucht der alte seine Datei nicht mehr
    if ($alt.Stand -eq 'an' -and $alt.Ordner -ne $Ordner) { try { Remove-Zeitplandatei $alt.Ordner } catch { $null = $_ } }
    ''
}

function Remove-Zeitplan([string]$Ordner) {
    $z = Get-Zeitplan $Ordner
    if ($z.Stand -eq 'fremd') { return $script:Fremdaufgabe }
    if ($z.Stand -ne 'an') { return 'Es gibt keinen Zeitplan, den der Sammler entfernen könnte.' }
    try { Remove-Aufgabe } catch { return "Der Zeitplan liess sich nicht entfernen: $(Get-Grund $_)." }
    try { Remove-Zeitplandatei $z.Ordner } catch { return "Die Aufgabe ist entfernt. Die Datei «$script:Plandatei» löschen Sie bitte von Hand." }
    ''
}

# Rechte ändern sich auch nach dem Einschalten, zum Beispiel wenn jemand eine neue Version aus einem offenen Ordner hierher verschiebt
function Get-Plangefahr([hashtable]$Zeitplan) {
    if ($Zeitplan.Stand -ne 'an' -or $Zeitplan.Plan.Fehler) { return '' }
    if ($Zeitplan.Keys -notcontains 'Gefahr') {
        $wer = @(Get-EigeneSid) + @($Zeitplan.Plan.Eingerichtet | Where-Object { $_ }); $sid = 'x'; $Zeitplan.Gefahr = ''
        if ($Zeitplan.Konto) { $sid = Get-Kontosid $Zeitplan.Konto; $wer += $sid }
        # Antwortet die Domäne nicht, liesse sich das Dienstkonto nicht von einem fremden unterscheiden
        if ($sid) { $Zeitplan.Gefahr = (Get-Ordnerschutz $Zeitplan.Ordner $wer).Fehler }
    }
    $Zeitplan.Gefahr
}

# «8 von 9 Systemen gelesen. Nicht gelesen: 1. …»
function Get-Laufergebnis([hashtable]$Auftrag, $Paket) {
    if ($Paket.Abgebrochen) { return @{ Erfolg = $false; Text = "$($Paket.Meldung)" } }
    $bereiche = @(Get-Leseliste $Auftrag.Modus $Auftrag | Where-Object { -not $_.Ziel }); $fehlt = @($bereiche | Where-Object { (Get-Zusammenfassung $Paket.Bereiche $_.Bereich).Status -eq 'Nicht gelesen' } | ForEach-Object { $_.Titel })
    $ohne = ''; if ($fehlt.Count) { $ohne = "Ohne Ergebnis: $($fehlt -join ', ')." }
    $teil = @($bereiche | Where-Object { (Get-Zusammenfassung $Paket.Bereiche $_.Bereich).Status -eq 'Teilweise gelesen' } | ForEach-Object { $_.Titel }); if ($teil.Count) { $ohne = "$ohne Mit Lücken: $($teil -join ', ').".Trim() }
    $r = @{ Erfolg = $fehlt.Count -lt $bereiche.Count; Text = "$ohne $((Get-Abschluss $Auftrag $Paket.Bereiche).Satz)".Trim() }
    if (Test-Zentral $Auftrag) {
        $r.Erfolg = $true
        $alle = @($script:Ziele | Where-Object { $_.Stand -ne 'Übersprungen' }); $n = @($alle | Where-Object { $_.Stand -in 'Gelesen', 'Teilweise gelesen' }).Count
        $luecken = @($alle | Where-Object { $_.Stand -eq 'Teilweise gelesen' }).Count
        $r.Text = "$n von $(Get-Systemtext $alle.Count) gelesen$(if ($luecken) { ", davon $luecken mit Lücken" })."; if ($n -lt $alle.Count) { $r.Text += " Nicht gelesen: $($alle.Count - $n)." }
        if ($luecken -or $n -lt $alle.Count) { $r.Text += ' Die Gründe stehen im Testbericht.' }
        if ($ohne) { $r.Text += " $ohne" }
        if ($alle.Count -and -not $n) { $r.Erfolg = $false }
    }
    if ($Paket.Hinweis) { $r.Text += " $($Paket.Hinweis.Trim())" }
    $r
}

# Lauf der geplanten Aufgabe: kein Fenster, keine Frage, keine Kontrolle. Liefert den Code für die Aufgabenplanung, 0 heisst Daten gelesen und ZIP geschrieben.
function Start-Geplant([string]$Ordner) {
    $plan = Read-Zeitplan $Ordner; if (-not $plan -or $plan.Fehler) { return 1 }
    $beginn = Get-Date
    # Ein Dienstkonto bekommt diese Angabe beim Start durch die Aufgabenplanung vielleicht nicht. Gilt nur für diesen Lauf.
    if (-not $env:USERDNSDOMAIN) { try { $c = Get-CimInstance -ClassName Win32_ComputerSystem; if ($c.PartOfDomain) { $env:USERDNSDOMAIN = "$($c.Domain)" } } catch { $null = $_ } }
    try {
        $fehler = ''; if ($plan.Eingerichtet) { $s = Get-Ordnerschutz $Ordner @((Get-EigeneSid), $plan.Eingerichtet); if ($s.Offen) { $fehler = "Nichts gelesen, weil der Ordner nicht mehr geschützt ist. $($s.Fehler)" } }
        if (-not $fehler) { $fehler = Get-Auftragsfehler $plan.Auftrag }
        if ($fehler) { $e = @{ Erfolg = $false; Text = $fehler } } else { $e = Get-Laufergebnis $plan.Auftrag (Start-Lesen $plan.Auftrag $null) }
    }
    catch { $e = @{ Erfolg = $false; Text = "Das Lesen ist abgebrochen: $(Get-Grund $_)." } }
    # Während des Laufs kann jemand den Zeitplan geändert oder entfernt haben. Dann gilt das Neue.
    try {
        $plan = Read-Zeitplan $Ordner
        if ($plan -and -not $plan.Fehler) { Write-Zeitplan $Ordner (ConvertTo-Zeitplan $plan.Auftrag $plan.Konto @{ Beginn = $beginn; Erfolg = $e.Erfolg; Text = $e.Text } $plan.Eingerichtet) }
    }
    catch { return 1 }
    if ($e.Erfolg) { 0 } else { 1 }
}

function Get-Tagname([datetime]$Zeit) { ($script:Wochentage | Where-Object { $_.Englisch -eq "$($Zeit.DayOfWeek)" }).Lang }
function Get-Zeittext([datetime]$Zeit) { "$(Get-Tagname $Zeit), $($Zeit.ToString('dd\.MM\.yyyy, HH\:mm', $script:Fest))" }

# Startet die Aufgabe gar nicht, steht in der Datei noch das alte Ergebnis. Darum zählt zuerst, was Windows meldet.
function Get-Letzterlauf([hashtable]$Zeitplan) {
    if ($Zeitplan.Laeuft) { return @{ Art = 'laeuft'; Titel = 'Läuft gerade'; Text = 'Das Ergebnis steht hier, sobald der Lauf fertig ist.' } }
    $l = $Zeitplan.Plan.Letzter; $start = $Zeitplan.LetzterStart
    if (-not $l -and -not $start) { return @{ Art = 'nie'; Titel = 'Noch keiner'; Text = 'Ob die Rechte des Kontos reichen, zeigt «Jetzt einmal laufen lassen».' } }
    # 0 und 1 meldet der Sammler selbst, 267011 heisst noch nie gelaufen
    if ($l -and $Zeitplan.Code -in 0, 1, 267009, 267011 -and (-not $start -or ($start - $l.Beginn).TotalSeconds -le 120)) { return @{ Art = $(if ($l.Erfolg) { 'gut' } else { 'schlecht' }); Titel = Get-Zeittext $l.Beginn; Text = $l.Text; Luecken = $l.Erfolg -and $l.Text -match 'Nicht gelesen:|Ohne Ergebnis:|mit Lücken' } }
    if (-not $start) { $start = $l.Beginn }
    $text = switch ($Zeitplan.Code) {
        { -not $Zeitplan.Konto -and $_ -in 2147943645, 2147946720 } { 'Das Konto war zur gewählten Zeit auf diesem Server nicht angemeldet.'; break }
        3221225786 { 'Der Lauf wurde abgebrochen, weil jemand sein Fenster geschlossen hat.' }
        2147943785 { 'Dem Konto fehlt auf diesem Server das Recht «Anmelden als Stapelverarbeitungsauftrag».' }
        2147943726 { 'Windows hat die Anmeldung des Kontos verweigert. Darf dieser Server das Dienstkonto verwenden?' }
        267014 { 'Der Lauf wurde abgebrochen, zum Beispiel durch einen Neustart.' }
        4294770688 { 'Das Skript des Sammlers liegt nicht mehr im Ordner.' }
        default { if ($Zeitplan.Plan.Fehler) { $Zeitplan.Plan.Fehler } else { "Der Lauf endete ohne Ergebnis (Code 0x$($Zeitplan.Code.ToString('X'))). Darf das Konto im Ordner des Sammlers schreiben, und lässt die Execution Policy das Skript zu?" } }
    }
    @{ Art = 'schlecht'; Titel = Get-Zeittext $start; Text = $text }
}

# =====================================================================
# Textmodus
# =====================================================================

# Zeigt die Vorschläge mit Nummern und liefert die gewählten Systeme
function Select-Systeme([hashtable]$Auftrag) {
    Write-Host ''; Write-Host 'Sucht Server und Worker in Active Directory und Citrix. Gelesen werden nur Computernamen und Betriebssysteme.'
    $v = Find-Systeme $Auftrag; $alle = @($v.Systeme)
    foreach ($g in $v.Gruende) { Write-Host "  $g" }
    for ($i = 0; $i -lt $alle.Count; $i++) {
        $s = $alle[$i]; $art = $s.Rolle; if ($s.Gruppe) { $art += " «$($s.Gruppe)»" }
        Write-Host ("  $("$($i + 1)".PadLeft(3))  $($s.Name)  $art  $($s.System)  $($s.Hinweis)".TrimEnd())
    }
    if ($v.Arbeitsplaetze) { Write-Host "  $(Get-Arbeitsplatzsatz $v.Arbeitsplaetze)" }
    if (@($alle | Where-Object { $_.Hinweis -match 'ausser Betrieb' }).Count) { Write-Host "  Ausser Betrieb: $script:Stillsatz" }
    if (-not $alle.Count) { Write-Host '  Keine Vorschläge gefunden. Mit -Systeme geben Sie Namen von Hand an.'; return }
    while ($true) {
        $eingabe = Read-Host 'Nummern wählen, zum Beispiel 1,3-8, oder «alle» (leer: keine anderen Systeme)'
        if (-not "$eingabe".Trim()) { return }
        $nummern = @(Get-Auswahl $eingabe $alle.Count)
        if ($nummern.Count) { foreach ($n in $nummern) { $s = $alle[$n - 1]; $s.Bestaetigt = $true; $s }; return }
        Write-Host "Bitte Nummern von 1 bis $($alle.Count) angeben."
    }
}

# Was dieser Lauf liest, von wo und wie
function Show-Leseliste([hashtable]$Auftrag) {
    if ($Auftrag.Modus -eq 'Worker') { $hinweis = Get-Workerhinweis; if ($hinweis) { Write-Host $hinweis; Write-Host '' } }
    Write-Host "$(Get-Listentitel $Auftrag.Modus $Auftrag.Systeme):"
    foreach ($b in @(Get-Leseliste $Auftrag.Modus $Auftrag)) {
        Write-Host "  $($b.Titel): $($b.Beschreibung)"
        Write-Host "      $($b.Quellen -join ', ')"
    }
    if ($Auftrag.Modus -eq 'Worker') {
        Write-Host "  Ereignisse der letzten $($Auftrag.Tage) Tage"
        if ($Auftrag.Worker.Count) { Write-Host "  Ereignisse auch von: $($Auftrag.Worker -join ', ')" }
    }
    if ($Auftrag.Modus -eq 'Verwaltungsserver') {
        if ($Auftrag.Systeme.Count) {
            Write-Host "  Andere Systeme: $(@($Auftrag.Systeme | ForEach-Object { $_.Name }) -join ', ')"
        }
        $start = Get-Starthinweis $Auftrag; if ($start) { Write-Host "  $start" }
        if (Test-Zeitraum $Auftrag) { Write-Host "  Ereignisse der Worker: letzte $($Auftrag.Tage) Tage" }
        if ($Auftrag.DeliveryController) { Write-Host "  Delivery Controller: $($Auftrag.DeliveryController)" }
        if ($Auftrag.Containerfreigabe) { Write-Host "  Freigabe der Container: $($Auftrag.Containerfreigabe)" }
        if (-not $Auftrag.Vorab) { Write-Host '  Vorab prüfen, was erreichbar ist: mit -VorabPruefen starten.' }
    }
    if ($Auftrag.Modus -eq 'EntraId') { Write-Host ('  ' + ($script:Anmeldetext -replace '«Lesen starten»', 'dem Start')) }
}

function Show-Text([hashtable]$Auftrag) {
    Write-Host ''
    Write-Host "Assessment Assistent, Sammler $script:Version"
    Write-Host 'Er ändert und installiert nichts und überträgt keine gesammelten Daten.'
    if ($Auftrag.Hinderung) { Write-Host $Auftrag.Hinderung; Write-Host 'Es wurde nichts gelesen. Ohne den Auftrag geht es mit -OhneAuftrag.'; return }
    if (-not $Auftrag.Modus) {
        switch (Read-Host 'Modus wählen: 1 Citrix-Worker, 2 Verwaltungsserver, 3 Entra ID') { '1' { $Auftrag.Modus = 'Worker' } '2' { $Auftrag.Modus = 'Verwaltungsserver' } '3' { $Auftrag.Modus = 'EntraId' } default { Write-Host 'Abgebrochen. Es wurde nichts gelesen und nichts geschrieben.'; return } }
    }
    if ($Auftrag.Modus -eq 'Verwaltungsserver' -and -not $Auftrag.Kontrolle) {
        if (-not $Auftrag.DeliveryController) { $Auftrag.DeliveryController = Get-Angabe (Read-Host 'Delivery Controller (leer: Citrix wird nicht gelesen)') }
        if (-not $Auftrag.Containerfreigabe) { $Auftrag.Containerfreigabe = Get-Angabe (Read-Host 'Freigabe der Container, zum Beispiel \\server\freigabe$ (leer: Container werden nicht gelesen)') }
        if ($null -eq $Auftrag.ActiveDirectory) { $Auftrag.ActiveDirectory = (Read-Host 'Active Directory lesen, mit Kontonamen? Enter heisst ja, N heisst nein') -match '^\s*(j|ja)?\s*$' }
        if ($null -eq $Auftrag.Gruppenrichtlinien) { $Auftrag.Gruppenrichtlinien = (Read-Host 'Gruppenrichtlinien lesen? Die App nennt damit, welche Richtlinie eine Einstellung von Defender oder FSLogix setzt. J heisst ja, Enter heisst nein') -match '^\s*(j|ja)\s*$' }
        if ($Auftrag.SystemeSuchen) { $Auftrag.Systeme = @(@($Auftrag.Systeme) + @(Select-Systeme $Auftrag) | Where-Object { $_ }) }
        elseif (-not $Auftrag.Systeme.Count) { Write-Host 'Andere Server und Worker lesen: mit -SystemeSuchen oder -Systeme name1,name2 starten.' }
        if (-not $Auftrag.Dieser) { Write-Host 'Diesen Server mitlesen: mit -DieserServer starten.' }
    }
    $fehler = Get-Auftragsfehler $Auftrag
    if ($fehler) { Write-Host $fehler; return }

    Write-Host ''
    if ($Auftrag.Kontrolle) {
        Write-Host $script:Kontrolltitel; Write-Host (Get-Kontrolluntertitel $Auftrag)
        foreach ($z in @(Get-Kontrollzeilen $Auftrag)) { Write-Host "  $($z.Namen): $($z.Bereiche)" }
        foreach ($h in @(Get-Kontrollhinweise $Auftrag)) { Write-Host "  $($h -replace '«Lesen starten»', 'dem Start')" }
    }
    else { Show-Leseliste $Auftrag }
    Write-Host "$(Get-Netzsatz $Auftrag.Modus)."
    Write-Host "Ausgabe: $($Auftrag.Zielordner)"
    $rest = Get-Resthinweis $Auftrag.Zielordner; if ($rest) { Write-Host $rest }
    Write-Host ''
    if ($Auftrag.Vorab) {
        if ((Read-Host "$script:Vorabhinweis Mit J vorab prüfen, Enter überspringt") -match '^\s*[jJ]\s*$') {
            $script:Vorab = @(Get-Vorabliste $Auftrag)
            $null = Read-Vorab $Auftrag { param($Bereich, $Text, $Ergebnis) if ($Ergebnis) { Write-Host "  [$($Ergebnis.Stand)] $(@($Ergebnis.Name, $Ergebnis.Detail | Where-Object { $_ }) -join ', ')" }; $false }
            Write-Host "$(Get-Vorabtitel). Gelesen ist noch nichts."
            Write-Host ''
        }
    }
    $antwort = Read-Host $(if ($Auftrag.Kontrolle) { 'Mit J starten, mit A den Auftrag weglassen und alles selbst wählen, alles andere bricht ab' } else { 'Mit J starten, alles andere bricht ab' })
    if ($Auftrag.Kontrolle -and $antwort -match '^\s*a\s*$') { Show-Text $Auftrag.Ohne; return }
    if ($antwort -notmatch '^\s*[jJ]\s*$') { Write-Host 'Abgebrochen. Es wurde nichts gelesen und nichts geschrieben.'; return }

    try {
        $e = Start-Lesen $Auftrag {
            param($Bereich, $Text, $Ergebnis)
            if ($Ergebnis -and $Bereich -eq 'ziele') { Write-Host "  [$($Ergebnis.Stand)] $($Ergebnis.Name), $($Ergebnis.Detail)" }
            elseif ($Ergebnis) { Write-Host ('  [{0}] {1}, {2}' -f $Ergebnis.Status, $Bereich, $Ergebnis.System) }
            $false
        }
    }
    catch { Write-Host "Der Lauf ist gescheitert, es wurde kein ZIP geschrieben: $(Get-Grund $_). $script:Rest"; return }

    if ($e.Meldung) { Write-Host "Es wurde kein ZIP geschrieben. $($e.Meldung) $script:Rest".Trim(); return }
    $ende = Get-Abschluss $Auftrag $e.Bereiche
    Write-Host ''
    Write-Host $ende.Titel
    if (Test-Zentral $Auftrag) { Write-Host "  $($ende.Satz)" }
    foreach ($b in @(Get-Leseliste $Auftrag.Modus $Auftrag | Where-Object { -not $_.Ziel })) {
        $z = Get-Zusammenfassung $e.Bereiche $b.Bereich
        Write-Host "  $($b.Titel): $($z.Status), $($z.Text)"
    }
    Write-Host ''
    Write-Host "Geben Sie dieses ZIP von Hand an fleXunite weiter. $(Get-Inhaltssatz $e.Bereiche)"
    Write-Host "  $($e.Zip)"
    if ($e.Sha256) { Write-Host "  Prüfsumme (SHA-256): $($e.Sha256)" }
    if ($e.Testbericht) { Write-Host "  Testbericht ohne Namen und Werte: $($e.Testbericht)" }
    if ($e.Hinweis) { Write-Host "  $($e.Hinweis)" }
}

# =====================================================================
# Fenster
# =====================================================================

$script:Zusagesatz = 'Ändert nichts      Installiert nichts      Überträgt keine gesammelten Daten'; $script:Fusssatz = 'Noch wird nichts davon gelesen.'
function Get-Fensteraufbau {
    (@'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="fleXunite Sammler" Width="900" Height="740" MinWidth="780" MinHeight="560" WindowStartupLocation="CenterScreen"
        Background="#0B0E09" Foreground="#EDF1E8" FontFamily="Segoe UI" FontSize="14" UseLayoutRounding="True">
  <Window.Resources>
    <Style x:Key="Fokus">
      <Setter Property="Control.Template"><Setter.Value><ControlTemplate>
        <Rectangle Margin="-3" Stroke="#EDF1E8" StrokeThickness="2" RadiusX="6" RadiusY="6"/>
      </ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style TargetType="Button">
      <Setter Property="Foreground" Value="#EDF1E8"/><Setter Property="Background" Value="Transparent"/><Setter Property="BorderBrush" Value="#47523C"/>
      <Setter Property="Padding" Value="17,7"/><Setter Property="Margin" Value="12,0,0,0"/><Setter Property="Cursor" Value="Hand"/>
      <Setter Property="FocusVisualStyle" Value="{StaticResource Fokus}"/>
      <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
        <Border x:Name="Rahmen" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="4" Padding="{TemplateBinding Padding}">
          <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Rahmen" Property="BorderBrush" Value="#92D93F"/></Trigger>
          <Trigger Property="IsEnabled" Value="False"><Setter TargetName="Rahmen" Property="Opacity" Value="0.4"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style x:Key="Haupt" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
      <Setter Property="Background" Value="#92D93F"/><Setter Property="BorderBrush" Value="#92D93F"/><Setter Property="Foreground" Value="#0A0E06"/><Setter Property="FontWeight" Value="SemiBold"/>
    </Style>
    <Style x:Key="Verweis" TargetType="Button">
      <Setter Property="Foreground" Value="#92D93F"/><Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource Fokus}"/>
      <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
        <TextBlock Text="{Binding Content, RelativeSource={RelativeSource TemplatedParent}}" Foreground="{TemplateBinding Foreground}" TextDecorations="Underline"/>
      </ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style TargetType="RadioButton">
      <Setter Property="Foreground" Value="#92D93F"/><Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource Fokus}"/>
      <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="RadioButton">
        <Border x:Name="Feld" Background="Transparent" Padding="18,7"><ContentPresenter VerticalAlignment="Center"/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property="IsChecked" Value="True"><Setter TargetName="Feld" Property="Background" Value="#92D93F"/><Setter Property="Foreground" Value="#0A0E06"/><Setter Property="FontWeight" Value="SemiBold"/></Trigger>
          <Trigger Property="IsEnabled" Value="False"><Setter Property="Foreground" Value="#9AA58D"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style TargetType="CheckBox">
      <Setter Property="Foreground" Value="#EDF1E8"/><Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource Fokus}"/>
      <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox">
        <StackPanel Orientation="Horizontal" Background="Transparent">
          <Border x:Name="Kasten" Width="18" Height="18" CornerRadius="3" BorderThickness="1" BorderBrush="#9AA58D" Background="Transparent">
            <Path x:Name="Haken" Data="M 4,9 L 7,12 L 13,5" Stroke="#0A0E06" StrokeThickness="2" Visibility="Hidden"/>
          </Border>
          <ContentPresenter Margin="12,0,0,0" VerticalAlignment="Center"/>
        </StackPanel>
        <ControlTemplate.Triggers>
          <Trigger Property="IsChecked" Value="True"><Setter TargetName="Kasten" Property="Background" Value="#92D93F"/><Setter TargetName="Kasten" Property="BorderBrush" Value="#92D93F"/><Setter TargetName="Haken" Property="Visibility" Value="Visible"/></Trigger>
          <Trigger Property="IsChecked" Value="{x:Null}"><Setter TargetName="Kasten" Property="Background" Value="#92D93F"/><Setter TargetName="Kasten" Property="BorderBrush" Value="#92D93F"/><Setter TargetName="Haken" Property="Data" Value="M 4,8 L 12,8"/><Setter TargetName="Haken" Property="Visibility" Value="Visible"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style x:Key="Wochentag" TargetType="CheckBox">
      <Setter Property="Foreground" Value="#C6CEBB"/><Setter Property="Cursor" Value="Hand"/><Setter Property="Margin" Value="0,0,6,0"/><Setter Property="FocusVisualStyle" Value="{StaticResource Fokus}"/>
      <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox">
        <Border x:Name="Tagfeld" Width="44" Height="34" CornerRadius="4" BorderThickness="1" BorderBrush="#47523C" Background="Transparent"><ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Tagfeld" Property="BorderBrush" Value="#92D93F"/></Trigger>
          <Trigger Property="IsChecked" Value="True"><Setter TargetName="Tagfeld" Property="Background" Value="#92D93F"/><Setter TargetName="Tagfeld" Property="BorderBrush" Value="#92D93F"/><Setter Property="Foreground" Value="#0A0E06"/><Setter Property="FontWeight" Value="SemiBold"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style x:Key="Punkt" TargetType="RadioButton">
      <Setter Property="Foreground" Value="#EDF1E8"/><Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource Fokus}"/>
      <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="RadioButton">
        <StackPanel Orientation="Horizontal" Background="Transparent">
          <Border x:Name="Ring" Width="18" Height="18" CornerRadius="9" BorderThickness="1" BorderBrush="#9AA58D" Background="Transparent"><Ellipse x:Name="Kern" Width="8" Height="8" Fill="#0A0E06" Visibility="Hidden"/></Border>
          <ContentPresenter Margin="12,0,0,0" VerticalAlignment="Center"/>
        </StackPanel>
        <ControlTemplate.Triggers>
          <Trigger Property="IsChecked" Value="True"><Setter TargetName="Ring" Property="Background" Value="#92D93F"/><Setter TargetName="Ring" Property="BorderBrush" Value="#92D93F"/><Setter TargetName="Kern" Property="Visibility" Value="Visible"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style TargetType="TextBox">
      <Setter Property="Background" Value="#141910"/><Setter Property="Foreground" Value="#EDF1E8"/><Setter Property="BorderBrush" Value="#47523C"/><Setter Property="CaretBrush" Value="#EDF1E8"/><Setter Property="Padding" Value="5,2"/>
    </Style>
  </Window.Resources>
  <Grid>
    <Grid.RowDefinitions><RowDefinition Height="Auto"/><RowDefinition Height="*"/><RowDefinition Height="Auto"/><RowDefinition Height="Auto"/></Grid.RowDefinitions>
    <Rectangle Grid.RowSpan="2" IsHitTestVisible="False">
      <Rectangle.Fill><RadialGradientBrush Center="0.85,0" GradientOrigin="0.85,0" RadiusX="0.6" RadiusY="0.35"><GradientStop Color="#233414" Offset="0"/><GradientStop Color="#000B0E09" Offset="1"/></RadialGradientBrush></Rectangle.Fill>
    </Rectangle>

    <DockPanel Grid.Row="0" Margin="32,20,32,0">
      <StackPanel DockPanel.Dock="Right" VerticalAlignment="Top" Margin="24,4,0,0">
        <Image x:Name="Logo" Width="129" AutomationProperties.Name="fleXunite"/>
        <TextBlock x:Name="Fassung" Text="Version {VERSION}" Foreground="#9AA58D" FontSize="12.5" HorizontalAlignment="Right" Margin="0,6,0,0"/>
      </StackPanel>
      <StackPanel>
        <TextBlock x:Name="Titel" FontSize="27" FontWeight="SemiBold" TextWrapping="Wrap"/>
        <TextBlock x:Name="Untertitel" Foreground="#C6CEBB" TextWrapping="Wrap" Margin="0,6,0,0" Visibility="Collapsed"/>
        <StackPanel x:Name="Auswahl" Margin="0,10,0,0">
          <Border BorderBrush="#92D93F" BorderThickness="1" CornerRadius="4" HorizontalAlignment="Left">
            <StackPanel Orientation="Horizontal">
              <RadioButton x:Name="ModusVerwaltung" GroupName="Modus" Content="Verwaltungsserver"/>
              <RadioButton x:Name="ModusWorker" GroupName="Modus" Content="Citrix-Worker"/>
              <RadioButton x:Name="ModusEntra" GroupName="Modus" Content="Entra ID"/>
            </StackPanel>
          </Border>
          <Border x:Name="Workerkasten" BorderBrush="#FFBA4A" BorderThickness="3,0,0,0" Padding="12,2,0,2" Margin="0,12,0,0" Visibility="Collapsed">
            <TextBlock Foreground="#C6CEBB" TextWrapping="Wrap"><Run x:Name="Workerkopf" FontWeight="SemiBold" Foreground="#FFBA4A"/><Run x:Name="Workerrest"/></TextBlock>
          </Border>
          <StackPanel x:Name="Zeitraum" Margin="0,12,0,0">
            <StackPanel Orientation="Horizontal">
              <TextBlock Text="Ereignisse der letzten" VerticalAlignment="Center"/>
              <TextBox x:Name="Tage" Width="36" Margin="7,0" TextAlignment="Center" MaxLength="2" AutomationProperties.Name="Anzahl Tage"/>
              <TextBlock Text="Tage" VerticalAlignment="Center" Margin="0,0,28,0"/>
              <TextBlock x:Name="WorkerText" VerticalAlignment="Center" Margin="0,0,6,0"/>
              <Button x:Name="WorkerAendern" Style="{StaticResource Verweis}" Content="ändern" VerticalAlignment="Center"/>
            </StackPanel>
            <StackPanel x:Name="WorkerFeld" Margin="0,10,0,0" Visibility="Collapsed">
              <TextBlock Text="Namen weiterer Worker, mit Komma getrennt. Von ihnen werden nur Ereignisse gelesen." Foreground="#C6CEBB" Margin="0,0,0,4"/>
              <TextBox x:Name="Worker" AutomationProperties.Name="Weitere Worker"/>
            </StackPanel>
          </StackPanel>
          <TextBlock x:Name="Mandant" Margin="0,12,0,0" Foreground="#C6CEBB" TextWrapping="Wrap" Visibility="Collapsed"/>
          <Grid x:Name="Verwaltung" Margin="0,12,0,0" Visibility="Collapsed">
            <Grid.ColumnDefinitions><ColumnDefinition Width="Auto"/><ColumnDefinition Width="330"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
            <Grid.RowDefinitions><RowDefinition Height="Auto"/><RowDefinition Height="8"/><RowDefinition Height="Auto"/><RowDefinition Height="Auto"/><RowDefinition Height="Auto"/><RowDefinition Height="8"/><RowDefinition Height="Auto"/><RowDefinition Height="8"/><RowDefinition Height="Auto"/><RowDefinition Height="8"/><RowDefinition Height="Auto"/><RowDefinition Height="10"/><RowDefinition Height="Auto"/></Grid.RowDefinitions>
            <TextBlock Text="Server und Worker" VerticalAlignment="Center" Margin="0,0,24,0"/>
            <StackPanel Grid.Column="1" Orientation="Horizontal">
              <TextBlock x:Name="SystemeText" FontWeight="SemiBold" VerticalAlignment="Center" Margin="0,0,8,0"/>
              <Button x:Name="SystemeAendern" Style="{StaticResource Verweis}" Content="auswählen" VerticalAlignment="Center" AutomationProperties.Name="Server und Worker auswählen"/>
            </StackPanel>
            <TextBlock Grid.Column="2" Text="leer: keine anderen Systeme" Foreground="#9AA58D" VerticalAlignment="Center" TextWrapping="Wrap" Margin="12,0,0,0"/>
            <TextBlock Grid.Row="2" Text="Dieser Server" VerticalAlignment="Center" Margin="0,0,24,8"/>
            <CheckBox x:Name="Dieser" Grid.Row="2" Grid.Column="1" Margin="0,0,0,8" AutomationProperties.Name="Diesen Server mitlesen"/>
            <TextBlock Grid.Row="2" Grid.Column="2" Text="aus: er wird nicht ausgewertet" Foreground="#9AA58D" VerticalAlignment="Center" TextWrapping="Wrap" Margin="12,0,0,8"/>
            <TextBlock x:Name="ZielTageText" Grid.Row="3" Text="Ereignisse der Worker" VerticalAlignment="Center" Margin="0,0,24,8" Visibility="Collapsed"/>
            <StackPanel x:Name="ZielTageFeld" Grid.Row="3" Grid.Column="1" Orientation="Horizontal" Margin="0,0,0,8" Visibility="Collapsed">
              <TextBlock Text="letzte" VerticalAlignment="Center"/>
              <TextBox x:Name="ZielTage" Width="36" Margin="7,0" TextAlignment="Center" MaxLength="2" AutomationProperties.Name="Anzahl Tage für andere Systeme"/>
              <TextBlock Text="Tage" VerticalAlignment="Center"/>
            </StackPanel>
            <TextBlock Grid.Row="4" Text="Delivery Controller" VerticalAlignment="Center" Margin="0,0,24,0"/>
            <TextBox x:Name="Controller" Grid.Row="4" Grid.Column="1" Padding="6,4" MaxLength="254" AutomationProperties.Name="Delivery Controller"/>
            <TextBlock Grid.Row="4" Grid.Column="2" Text="leer: Citrix wird nicht gelesen" Foreground="#9AA58D" VerticalAlignment="Center" TextWrapping="Wrap" Margin="12,0,0,0"/>
            <TextBlock Grid.Row="6" Text="Freigabe der Container" VerticalAlignment="Center" Margin="0,0,24,0"/>
            <TextBox x:Name="Freigabe" Grid.Row="6" Grid.Column="1" Padding="6,4" MaxLength="254" AutomationProperties.Name="Freigabe der Container"/>
            <TextBlock Grid.Row="6" Grid.Column="2" Text="leer: Container werden nicht gelesen" Foreground="#9AA58D" VerticalAlignment="Center" TextWrapping="Wrap" Margin="12,0,0,0"/>
            <TextBlock Grid.Row="8" Text="Active Directory" VerticalAlignment="Center" Margin="0,0,24,0"/>
            <CheckBox x:Name="Verzeichnis" Grid.Row="8" Grid.Column="1" Content="lesen, mit Kontonamen" AutomationProperties.Name="Active Directory lesen, mit Kontonamen"/>
            <TextBlock Grid.Row="8" Grid.Column="2" Text="aus: Active Directory wird nicht gelesen" Foreground="#9AA58D" VerticalAlignment="Center" TextWrapping="Wrap" Margin="12,0,0,0"/>
            <TextBlock Grid.Row="10" Text="Gruppenrichtlinien" VerticalAlignment="Center" Margin="0,0,24,0"/>
            <CheckBox x:Name="Richtlinien" Grid.Row="10" Grid.Column="1" Content="lesen" AutomationProperties.Name="Gruppenrichtlinien lesen"/>
            <TextBlock Grid.Row="10" Grid.Column="2" Text="Die App nennt damit, welche Richtlinie Defender oder FSLogix einstellt" Foreground="#9AA58D" VerticalAlignment="Center" TextWrapping="Wrap" Margin="12,0,0,0"/>
            <Border Grid.Row="12" Grid.ColumnSpan="3" BorderBrush="#363F2D" BorderThickness="0,1,0,0"/>
            <TextBlock Grid.Row="12" Text="Zeitplan" Foreground="#92D93F" Margin="0,10,24,0"/>
            <StackPanel Grid.Row="12" Grid.Column="1" Margin="0,10,0,0" Orientation="Horizontal">
              <TextBlock x:Name="PlanStand" FontWeight="SemiBold" Margin="0,0,8,0"/>
              <Button x:Name="PlanOeffnen" Style="{StaticResource Verweis}" Content="einrichten" VerticalAlignment="Top" AutomationProperties.Name="Zeitplan einrichten oder ansehen"/>
            </StackPanel>
            <TextBlock x:Name="PlanHinweis" Grid.Row="12" Grid.Column="2" Foreground="#9AA58D" TextWrapping="Wrap" Margin="12,10,0,0"/>
          </Grid>
        </StackPanel>
      </StackPanel>
    </DockPanel>

    <DockPanel x:Name="Systemwahl" Grid.Row="1" Margin="32,16,32,0" Visibility="Collapsed">
      <TextBlock x:Name="Wahlmeldung" DockPanel.Dock="Top" Foreground="#FFBA4A" TextWrapping="Wrap" Margin="0,0,0,10" Visibility="Collapsed"/>
      <DockPanel DockPanel.Dock="Top" Margin="0,0,0,12">
        <TextBlock x:Name="Gewaehlt" DockPanel.Dock="Right" FontWeight="SemiBold" VerticalAlignment="Center"/>
        <StackPanel Orientation="Horizontal">
          <Grid Width="250">
            <TextBox x:Name="Filter" Padding="6,5" MaxLength="100" AutomationProperties.Name="Namen suchen"/>
            <TextBlock x:Name="FilterText" Text="Namen suchen" Foreground="#9AA58D" Margin="10,0,0,0" VerticalAlignment="Center" IsHitTestVisible="False"/>
          </Grid>
          <Button x:Name="AlleWorker" Content="Alle Worker wählen" Padding="13,5"/>
          <Button x:Name="AuswahlLeeren" Content="Auswahl leeren" Padding="13,5"/>
        </StackPanel>
      </DockPanel>
      <Grid DockPanel.Dock="Top" Margin="8,0,0,4">
        <Grid.ColumnDefinitions><ColumnDefinition Width="300"/><ColumnDefinition Width="230"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
        <TextBlock Text="System" Foreground="#9AA58D"/><TextBlock Grid.Column="1" Text="Betriebssystem" Foreground="#9AA58D"/><TextBlock Grid.Column="2" Text="Hinweis" Foreground="#9AA58D"/>
      </Grid>
      <TextBlock x:Name="Wahlhinweis" DockPanel.Dock="Bottom" Foreground="#9AA58D" FontSize="13" TextWrapping="Wrap" Margin="0,10,0,0"/>
      <StackPanel DockPanel.Dock="Bottom" Orientation="Horizontal" Margin="0,12,0,0">
        <Grid Width="300">
          <TextBox x:Name="WeitereNamen" Padding="6,5" AutomationProperties.Name="Weitere Namen, mit Komma getrennt"/>
          <TextBlock x:Name="WeitereText" Text="Weitere Namen, mit Komma getrennt" Foreground="#9AA58D" Margin="10,0,0,0" VerticalAlignment="Center" IsHitTestVisible="False"/>
        </Grid>
        <Button x:Name="Hinzufuegen" Content="Hinzufügen" Padding="13,5"/>
      </StackPanel>
      <ScrollViewer VerticalScrollBarVisibility="Auto"><StackPanel x:Name="Systemliste"/></ScrollViewer>
    </DockPanel>

    <ScrollViewer x:Name="PlanInhalt" Grid.Row="1" Margin="32,16,32,0" VerticalScrollBarVisibility="Auto" Visibility="Collapsed">
      <StackPanel>
        <StackPanel x:Name="PlanEinrichten" Visibility="Collapsed">
          <Border BorderBrush="#363F2D" BorderThickness="0,0,0,1" Padding="0,11"><DockPanel><TextBlock DockPanel.Dock="Left" Width="200" Text="Wochentage"/><StackPanel>
            <StackPanel Orientation="Horizontal">
              <CheckBox x:Name="PlanMo" Style="{StaticResource Wochentag}" Content="Mo" AutomationProperties.Name="Montag"/>
              <CheckBox x:Name="PlanDi" Style="{StaticResource Wochentag}" Content="Di" AutomationProperties.Name="Dienstag"/>
              <CheckBox x:Name="PlanMi" Style="{StaticResource Wochentag}" Content="Mi" AutomationProperties.Name="Mittwoch"/>
              <CheckBox x:Name="PlanDo" Style="{StaticResource Wochentag}" Content="Do" AutomationProperties.Name="Donnerstag"/>
              <CheckBox x:Name="PlanFr" Style="{StaticResource Wochentag}" Content="Fr" AutomationProperties.Name="Freitag"/>
              <CheckBox x:Name="PlanSa" Style="{StaticResource Wochentag}" Content="Sa" AutomationProperties.Name="Samstag"/>
              <CheckBox x:Name="PlanSo" Style="{StaticResource Wochentag}" Content="So" AutomationProperties.Name="Sonntag"/>
            </StackPanel>
            <TextBlock x:Name="PlanAnzahl" Foreground="#C6CEBB" Margin="0,5,0,0"/>
          </StackPanel></DockPanel></Border>
          <Border BorderBrush="#363F2D" BorderThickness="0,0,0,1" Padding="0,11"><DockPanel><TextBlock DockPanel.Dock="Left" Width="200" Text="Uhrzeit"/><StackPanel>
            <StackPanel Orientation="Horizontal">
              <TextBox x:Name="PlanUhrzeit" Width="60" Padding="6,4" TextAlignment="Center" MaxLength="5" AutomationProperties.Name="Uhrzeit"/>
              <TextBlock x:Name="PlanUhr" Foreground="#9AA58D" VerticalAlignment="Center" Margin="8,0,0,0"/>
            </StackPanel>
            <TextBlock x:Name="PlanLoeschen" Foreground="#C6CEBB" TextWrapping="Wrap" Margin="0,5,0,0" Text="Werden die Protokolle jede Nacht gelöscht? Dann täglich und kurz vor dem Löschen lesen."/>
          </StackPanel></DockPanel></Border>
          <Border BorderBrush="#363F2D" BorderThickness="0,0,0,1" Padding="0,11"><DockPanel><TextBlock DockPanel.Dock="Left" Width="200" Text="Gelesen wird"/><StackPanel>
            <TextBlock x:Name="PlanAuswahl" FontWeight="SemiBold" TextWrapping="Wrap"/>
            <TextBlock x:Name="PlanAuswahlText" Foreground="#C6CEBB" TextWrapping="Wrap" Margin="0,4,0,0"/>
            <Button x:Name="PlanBisher" Style="{StaticResource Verweis}" Content="bisherige Auswahl verwenden" HorizontalAlignment="Left" Margin="0,4,0,0" Visibility="Collapsed"/>
          </StackPanel></DockPanel></Border>
          <Border BorderBrush="#363F2D" BorderThickness="0,0,0,1" Padding="0,11"><DockPanel><TextBlock DockPanel.Dock="Left" Width="200" Text="Konto"/><StackPanel>
            <StackPanel Orientation="Horizontal">
              <RadioButton x:Name="PlanDienst" GroupName="Plankonto" Style="{StaticResource Punkt}" Content="Verwaltetes Dienstkonto (gMSA)" VerticalAlignment="Center"/>
              <TextBox x:Name="PlanKonto" Width="230" Padding="6,4" Margin="8,0,0,0" MaxLength="120" AutomationProperties.Name="Name des Dienstkontos mit Domäne"/>
            </StackPanel>
            <TextBlock Text="Läuft auch, wenn niemand angemeldet ist. Windows verwaltet das Kennwort." Foreground="#C6CEBB" TextWrapping="Wrap" Margin="30,4,0,10"/>
            <RadioButton x:Name="PlanMein" GroupName="Plankonto" Style="{StaticResource Punkt}" Content="Mein Konto"/>
            <TextBlock x:Name="PlanMeinText" Foreground="#C6CEBB" TextWrapping="Wrap" Margin="30,4,0,0"/>
          </StackPanel></DockPanel></Border>
          <Border Padding="0,11"><DockPanel><TextBlock DockPanel.Dock="Left" Width="200" Text="Ablage"/><StackPanel>
            <TextBlock x:Name="PlanOrdner" FontFamily="Consolas" TextWrapping="Wrap"/>
            <TextBlock x:Name="PlanSchutz" TextWrapping="Wrap" Margin="0,5,0,0"/>
          </StackPanel></DockPanel></Border>
          <Border BorderBrush="#FFBA4A" BorderThickness="3,0,0,0" Padding="12,2,0,2" Margin="0,4,0,8">
            <TextBlock Foreground="#C6CEBB" TextWrapping="Wrap" Text="Der Sammler legt dafür eine Aufgabe in der Aufgabenplanung und die Datei «zeitplan.json» in seinem Ordner an. Sonst ändert er nichts. Jeder Lauf legt ein ZIP ab, auch mit Kontonamen. Alte ZIP löschen Sie von Hand."/>
          </Border>
        </StackPanel>
        <StackPanel x:Name="PlanAktiv" Visibility="Collapsed">
          <Border BorderBrush="#363F2D" BorderThickness="0,0,0,1" Padding="0,11"><DockPanel><TextBlock DockPanel.Dock="Left" Width="200" Text="Letzter Lauf"/><StackPanel>
            <StackPanel Orientation="Horizontal">
              <TextBlock x:Name="PlanLetzter" FontWeight="SemiBold"/>
              <TextBlock x:Name="PlanErfolg" FontWeight="SemiBold" Margin="9,0,0,0"/>
            </StackPanel>
            <TextBlock x:Name="PlanLetzterText" Foreground="#C6CEBB" TextWrapping="Wrap" Margin="0,5,0,0"/>
          </StackPanel></DockPanel></Border>
          <Border BorderBrush="#363F2D" BorderThickness="0,0,0,1" Padding="0,11"><DockPanel><TextBlock DockPanel.Dock="Left" Width="200" Text="Gelesen wird"/><StackPanel>
            <TextBlock x:Name="PlanGelesen" TextWrapping="Wrap"/>
          </StackPanel></DockPanel></Border>
          <Border BorderBrush="#363F2D" BorderThickness="0,0,0,1" Padding="0,11"><DockPanel><TextBlock DockPanel.Dock="Left" Width="200" Text="Konto"/><StackPanel>
            <TextBlock x:Name="PlanKontotext" TextWrapping="Wrap"/>
          </StackPanel></DockPanel></Border>
          <Border Padding="0,11"><DockPanel><TextBlock DockPanel.Dock="Left" Width="200" Text="Ablage"/><StackPanel>
            <TextBlock x:Name="PlanAblage" FontFamily="Consolas" TextWrapping="Wrap"/>
            <TextBlock x:Name="PlanZip" Foreground="#C6CEBB" TextWrapping="Wrap" Margin="0,5,0,0"/>
            <Button x:Name="PlanZeigen" Style="{StaticResource Verweis}" Content="Ordner öffnen" HorizontalAlignment="Left" Margin="0,5,0,0"/>
          </StackPanel></DockPanel></Border>
          <StackPanel Orientation="Horizontal" Margin="0,6,0,14">
            <Button x:Name="PlanJetzt" Content="Jetzt einmal laufen lassen" Margin="0"/>
            <Button x:Name="PlanWeg" Content="Zeitplan ausschalten und entfernen"/>
          </StackPanel>
          <Border BorderBrush="#92D93F" BorderThickness="3,0,0,0" Padding="12,2,0,2" Margin="0,0,0,8">
            <TextBlock x:Name="PlanNotiz" Foreground="#C6CEBB" TextWrapping="Wrap"/>
          </Border>
        </StackPanel>
      </StackPanel>
    </ScrollViewer>

    <ScrollViewer x:Name="Inhalt" Grid.Row="1" Margin="32,20,32,0" VerticalScrollBarVisibility="Auto">
      <StackPanel>
        <Grid x:Name="Zielkopf" Margin="0,0,0,6" Visibility="Collapsed">
          <Grid.ColumnDefinitions><ColumnDefinition Width="200"/><ColumnDefinition Width="80"/><ColumnDefinition Width="170"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
          <TextBlock Text="System" Foreground="#9AA58D"/><TextBlock Grid.Column="1" Text="Art" Foreground="#9AA58D"/><TextBlock x:Name="ZielkopfStand" Grid.Column="2" Text="Stand" Foreground="#9AA58D"/><TextBlock x:Name="ZielkopfDetail" Grid.Column="3" Text="Einzelheiten" Foreground="#9AA58D"/>
        </Grid>
        <Grid x:Name="Kontrollkopf" Margin="0,0,0,6" Visibility="Collapsed">
          <Grid.ColumnDefinitions><ColumnDefinition Width="220"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
          <TextBlock Text="System" Foreground="#9AA58D"/><TextBlock Grid.Column="1" Text="Bereiche" Foreground="#9AA58D"/>
        </Grid>
        <Grid x:Name="Spaltenkopf" Margin="0,0,0,8">
          <Grid.ColumnDefinitions><ColumnDefinition Width="30"/><ColumnDefinition Width="*"/><ColumnDefinition Width="260"/></Grid.ColumnDefinitions>
          <TextBlock Grid.Column="1" Text="Bereich" Foreground="#9AA58D"/>
          <TextBlock x:Name="SpalteRechts" Grid.Column="2" Foreground="#9AA58D"/>
        </Grid>
        <StackPanel x:Name="Liste"/>
        <TextBlock x:Name="Danach" Foreground="#9AA58D" TextWrapping="Wrap" Margin="0,12,0,0" Visibility="Collapsed"/>
        <StackPanel x:Name="Vorabknoepfe" Orientation="Horizontal" Margin="0,16,0,12" Visibility="Collapsed">
          <Button x:Name="OffenePruefen" Content="Offene nochmals prüfen" Margin="0" Padding="13,5"/>
          <Button x:Name="OffeneAbwaehlen" Content="Offene abwählen" Padding="13,5"/>
        </StackPanel>
        <Button x:Name="Nochmals" Content="Fehlende Systeme nochmals lesen" HorizontalAlignment="Left" Margin="0,16,0,0" Padding="13,5" Visibility="Collapsed"/>
        <Border x:Name="Zielkasten" BorderBrush="#92D93F" BorderThickness="3,0,0,0" Padding="12,2,0,2" Margin="0,4,0,8" Visibility="Collapsed">
          <TextBlock x:Name="Zielhinweis" Foreground="#C6CEBB" TextWrapping="Wrap"/>
        </Border>
        <Button x:Name="KontrolleWeg" Style="{StaticResource Verweis}" Content="Auftrag nicht verwenden und alles wählen" HorizontalAlignment="Left" Margin="0,8,0,12" Visibility="Collapsed"/>
        <TextBox x:Name="Bericht" Visibility="Collapsed" IsReadOnly="True" FontFamily="Consolas" FontSize="13" TextWrapping="Wrap" Padding="12" AutomationProperties.Name="Testbericht"/>
      </StackPanel>
    </ScrollViewer>

    <Border Grid.Row="2" Margin="32,12,32,0" BorderBrush="#363F2D" BorderThickness="0,1,0,0" Padding="0,11,0,14">
      <Grid>
        <DockPanel x:Name="Zusage">
          <TextBlock x:Name="KeinInternet" DockPanel.Dock="Right" Text="Kein Internetzugriff in diesem Modus"/>
          <TextBlock x:Name="Zusagesatz" FontWeight="SemiBold" Text="{ZUSAGE}"/>
        </DockPanel>
        <StackPanel x:Name="Weitergabe" Visibility="Collapsed">
          <TextBlock TextWrapping="Wrap"><Run FontWeight="SemiBold" Text="Geben Sie dieses ZIP von Hand an fleXunite weiter."/><Run Text=" "/><Run x:Name="Inhaltssatz" Text="Es enthält Servernamen und Einstellungen."/></TextBlock>
          <TextBox x:Name="ZipPfad" IsReadOnly="True" BorderThickness="0" Background="Transparent" FontFamily="Consolas" Padding="0" Margin="0,3,0,0" TextWrapping="Wrap" AutomationProperties.Name="Pfad des ZIP"/>
          <TextBlock Text="Prüfsumme (SHA-256)" Foreground="#9AA58D" Margin="0,8,0,0"/>
          <TextBox x:Name="Pruefsumme" IsReadOnly="True" BorderThickness="0" Background="Transparent" FontFamily="Consolas" Padding="0" AutomationProperties.Name="Prüfsumme"/>
        </StackPanel>
      </Grid>
    </Border>

    <Border Grid.Row="3" Background="#181D14" Padding="32,14">
      <DockPanel>
        <StackPanel DockPanel.Dock="Right" Orientation="Horizontal">
          <Button x:Name="BerichtAnsehen" Content="Testbericht ansehen" Visibility="Collapsed"/>
          <Button x:Name="Abbrechen" Content="Abbrechen"/>
          <Button x:Name="Zurueck" Content="Zurück" Visibility="Collapsed"/>
          <Button x:Name="Uebernehmen" Style="{StaticResource Haupt}" Content="Auswahl übernehmen" Visibility="Collapsed"/>
          <Button x:Name="Schliessen" Content="Schliessen" Visibility="Collapsed"/>
          <Button x:Name="VorabPruefen" Content="Vorab prüfen" IsEnabled="False" Visibility="Collapsed"/>
          <Button x:Name="PlanEin" Style="{StaticResource Haupt}" Content="Zeitplan einschalten" IsEnabled="False" Visibility="Collapsed"/>
          <Button x:Name="PlanAendern" Style="{StaticResource Haupt}" Content="Zeitplan ändern" Visibility="Collapsed"/>
          <Button x:Name="Starten" Style="{StaticResource Haupt}" Content="Lesen starten" IsEnabled="False"/>
          <Button x:Name="OrdnerOeffnen" Style="{StaticResource Haupt}" Content="Ordner öffnen" Visibility="Collapsed"/>
        </StackPanel>
        <StackPanel VerticalAlignment="Center">
          <CheckBox x:Name="Geprueft" Content="Ich habe die Liste geprüft."/>
          <CheckBox x:Name="PlanDarf" Content="Der Sammler darf diese Aufgabe anlegen." Visibility="Collapsed"/>
          <TextBlock x:Name="Fusstext" Text="{FUSS}" Foreground="#9AA58D" Visibility="Collapsed"/>
          <TextBlock x:Name="Meldung" Foreground="#FFBA4A" TextWrapping="Wrap" AutomationProperties.LiveSetting="Assertive"/>
        </StackPanel>
      </DockPanel>
    </Border>
  </Grid>
</Window>
'@) -replace '\{VERSION\}', $script:Version -replace '\{ZUSAGE\}', $script:Zusagesatz -replace '\{FUSS\}', $script:Fusssatz
}

# Eine Zeile der Liste: Kreis mit Linie, Bereich, rechts die Quellen oder der Stand
function Get-Zeilenaufbau([hashtable]$Bereich, [bool]$Letzte) {
    $linie = '<Rectangle Width="2" Fill="#363F2D" Margin="8,18,0,0" HorizontalAlignment="Left"/>'
    if ($Letzte) { $linie = '' }
    @"
<Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" MinHeight="76">
  <Grid.ColumnDefinitions><ColumnDefinition Width="30"/><ColumnDefinition Width="*"/><ColumnDefinition Width="260"/></Grid.ColumnDefinitions>
  $linie
  <Border x:Name="Kreis" Width="18" Height="18" Margin="0,3,0,0" CornerRadius="9" BorderThickness="2" BorderBrush="#6F7D60" Background="#0B0E09" HorizontalAlignment="Left" VerticalAlignment="Top">
    <TextBlock x:Name="Zeichen" FontSize="10" FontWeight="Bold" Foreground="#0A0E06" HorizontalAlignment="Center" VerticalAlignment="Center"/>
  </Border>
  <StackPanel Grid.Column="1" Margin="0,0,24,16">
    <TextBlock Text="$($Bereich.Titel)" FontSize="17" FontWeight="SemiBold"/>
    <TextBlock Text="$($Bereich.Beschreibung)" Foreground="#C6CEBB" TextWrapping="Wrap"/>
  </StackPanel>
  <Border x:Name="Quellen" Grid.Column="2" Background="#171D14" CornerRadius="3" Padding="10,7" Margin="0,0,0,12" VerticalAlignment="Top">
    <TextBlock Text="$($Bereich.Quellen -join '&#10;')" FontFamily="Consolas" FontSize="12" LineHeight="19" Foreground="#DCE8C8" TextWrapping="Wrap"/>
  </Border>
  <StackPanel x:Name="Stand" Grid.Column="2" Margin="0,0,0,12" Visibility="Collapsed">
    <TextBlock x:Name="Status" Text="Wartet" Foreground="#9AA58D" FontWeight="SemiBold" TextWrapping="Wrap"/>
    <TextBlock x:Name="Detail" TextWrapping="Wrap"/>
    <Button x:Name="AlsAdmin" Visibility="Collapsed" HorizontalAlignment="Left" Margin="0" Cursor="Hand" Background="Transparent" BorderThickness="0" Padding="0" Foreground="#92D93F">
      <TextBlock Text="Als Administrator neu starten" TextDecorations="Underline"/>
    </Button>
  </StackPanel>
</Grid>
"@
}

# Zeilen der Systemwahl und der Ergebnisse. Namen kommen erst danach dazu, sie könnten Zeichen von XML enthalten.
function Get-Wahlzeile([bool]$Gruppe) {
    $grund = 'Transparent'; $dick = 'Normal'; if ($Gruppe) { $grund = '#171D14'; $dick = 'SemiBold' }
    @"
<Border xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" Background="$grund" BorderBrush="#232A1C" BorderThickness="0,1,0,0" Padding="8,6">
  <Grid>
    <Grid.ColumnDefinitions><ColumnDefinition Width="300"/><ColumnDefinition Width="230"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
    <CheckBox x:Name="Wahl" VerticalAlignment="Top"><TextBlock x:Name="Name" FontWeight="$dick" TextWrapping="Wrap" MaxWidth="255"/></CheckBox>
    <TextBlock x:Name="System" Grid.Column="1" Foreground="#9AA58D" TextWrapping="Wrap"/>
    <TextBlock x:Name="Zahl" Grid.Column="1" Foreground="#9AA58D"/>
    <TextBlock x:Name="Hinweis" Grid.Column="2" Foreground="#FFBA4A" TextWrapping="Wrap"/>
  </Grid>
</Border>
"@
}
function Get-Kontrollreihe {
    @'
<Border xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" BorderBrush="#363F2D" BorderThickness="0,1,0,0" Padding="0,9">
  <Grid>
    <Grid.ColumnDefinitions><ColumnDefinition Width="220"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
    <TextBlock x:Name="Namen" FontWeight="SemiBold" TextWrapping="Wrap" Margin="0,0,16,0"/>
    <TextBlock x:Name="Bereiche" Grid.Column="1" TextWrapping="Wrap"/>
  </Grid>
</Border>
'@
}
function Get-Ergebniszeile {
    @'
<Border xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" BorderBrush="#363F2D" BorderThickness="0,1,0,0" Padding="0,6">
  <Grid>
    <Grid.ColumnDefinitions><ColumnDefinition Width="200"/><ColumnDefinition Width="80"/><ColumnDefinition Width="170"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
    <TextBlock x:Name="Name" Margin="8,0,8,0" FontWeight="SemiBold" TextWrapping="Wrap"/>
    <TextBlock x:Name="Art" Grid.Column="1" Foreground="#9AA58D"/>
    <TextBlock x:Name="Stand" Grid.Column="2" Foreground="#9AA58D" FontWeight="SemiBold"/>
    <TextBlock x:Name="Detail" Grid.Column="3" Foreground="#C6CEBB" TextWrapping="Wrap"/>
    <Button x:Name="Anzeigen" Grid.Column="3" HorizontalAlignment="Left" Margin="0" Cursor="Hand" Background="Transparent" BorderThickness="0" Padding="0" Foreground="#92D93F" Visibility="Collapsed">
      <TextBlock Text="anzeigen" TextDecorations="Underline"/>
    </Button>
  </Grid>
</Border>
'@
}

function ConvertTo-Element([string]$Xaml) { [Windows.Markup.XamlReader]::Parse($Xaml) }

# Scheitert ohne Desktop, ohne WPF und im Constrained Language Mode. Dann übernimmt der Textmodus.
function New-Fenster {
    Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
    $f = ConvertTo-Element (Get-Fensteraufbau)
    $bild = [Windows.Media.Imaging.BitmapImage]::new()
    $bild.BeginInit(); $bild.StreamSource = [IO.MemoryStream]::new([Convert]::FromBase64String($script:Logo)); $bild.EndInit()
    $f.FindName('Logo').Source = $bild
    # Titelleiste und Taskleiste. Ohne Symbol bliebe das von PowerShell, mehr nicht.
    try { $f.Icon = [Windows.Media.Imaging.BitmapFrame]::Create([IO.MemoryStream]::new([Convert]::FromBase64String($script:Symbol))) } catch { $null = $_ }
    $f
}

function Get-Teil([string]$Name) { $script:Fenster.FindName($Name) }
function Show-Teil($Teil, [bool]$Sichtbar) { $Teil.Visibility = $(if ($Sichtbar) { 'Visible' } else { 'Collapsed' }) }

function Show-Liste {
    $liste = Get-Teil 'Liste'; $liste.Children.Clear(); $script:Zeilen = @{}
    $alle = @(Get-Leseliste $script:Auftrag.Modus $script:Auftrag)
    foreach ($b in $alle) {
        $zeile = ConvertTo-Element (Get-Zeilenaufbau $b ($b.Bereich -eq $alle[-1].Bereich))
        $script:Zeilen[$b.Bereich] = @{ Zeile = $zeile; Titel = $b.Laufend; Name = $b.Titel; Ziel = $b.Ziel }
        $zeile.FindName('AlsAdmin').Add_Click({
                try { Start-AlsAdministrator $script:Auftrag; $script:Fenster.Close() }
                catch { (Get-Teil 'Meldung').Text = 'Der Neustart als Administrator wurde nicht erlaubt.' }
            })
        $null = $liste.Children.Add($zeile)
    }
}

function Set-Modus([string]$Modus) {
    $script:Auftrag.Modus = $Modus
    Show-Liste
    $n = $script:Auftrag.Systeme.Count
    (Get-Teil 'SystemeText').Text = $(if ($n) { Get-Systemzahl $script:Auftrag.Systeme } else { 'keine gewählt' }); (Get-Teil 'SystemeAendern').Content = $(if ($n) { 'ändern' } else { 'auswählen' })
    $zeitraum = Test-Zeitraum $script:Auftrag; $start = Get-Starthinweis $script:Auftrag; Show-Teil (Get-Teil 'Zielkasten') ([bool]$start)
    foreach ($t in 'ZielTageText', 'ZielTageFeld') { Show-Teil (Get-Teil $t) $zeitraum }
    $hinweis = ''; if ($Modus -eq 'Worker') { $hinweis = Get-Workerhinweis }
    $kopf, $rest = $hinweis -split '(?<=\.)(?= )', 2; (Get-Teil 'Workerkopf').Text = "$kopf"; (Get-Teil 'Workerrest').Text = "$rest"; Show-Teil (Get-Teil 'Workerkasten') ([bool]$hinweis)
    (Get-Teil 'Zielhinweis').Text = $start
    Show-Teil (Get-Teil 'Zeitraum') ($Modus -eq 'Worker'); Show-Teil (Get-Teil 'Verwaltung') ($Modus -eq 'Verwaltungsserver'); Show-Teil (Get-Teil 'Mandant') ($Modus -eq 'EntraId')
    (Get-Teil 'Titel').Text = Get-Listentitel $Modus $script:Auftrag.Systeme; (Get-Teil 'KeinInternet').Text = Get-Netzsatz $Modus
    (Get-Teil 'Geprueft').IsChecked = $false; (Get-Teil 'Starten').IsEnabled = $false; (Get-Teil 'VorabPruefen').IsEnabled = $false
    Show-Teil (Get-Teil 'VorabPruefen') ($Modus -eq 'Verwaltungsserver')
    if ($Modus -eq 'Verwaltungsserver' -and -not $script:Auftrag.Kontrolle) { Show-Planzeile }
    if ($script:Auftrag.Kontrolle) { Show-Kontrolle }
}

# Der Auftrag aus der App tritt an die Stelle der Auswahl
function Show-Kontrolle {
    $liste = Get-Teil 'Liste'; $liste.Children.Clear()
    foreach ($z in @(Get-Kontrollzeilen $script:Auftrag)) {
        $zeile = ConvertTo-Element (Get-Kontrollreihe); $zeile.FindName('Namen').Text = $z.Namen; $zeile.FindName('Bereiche').Text = $z.Bereiche
        $null = $liste.Children.Add($zeile)
    }
    foreach ($t in 'Auswahl', 'Spaltenkopf') { Show-Teil (Get-Teil $t) $false }
    foreach ($t in 'Untertitel', 'Kontrollkopf', 'Zielkasten', 'KontrolleWeg') { Show-Teil (Get-Teil $t) $true }
    (Get-Teil 'Titel').Text = $script:Kontrolltitel; (Get-Teil 'Untertitel').Text = Get-Kontrolluntertitel $script:Auftrag
    (Get-Teil 'Zielhinweis').Text = @(Get-Kontrollhinweise $script:Auftrag) -join "`n"
}

function Remove-Kontrolle {
    foreach ($t in 'Untertitel', 'Kontrollkopf', 'KontrolleWeg') { Show-Teil (Get-Teil $t) $false }
    foreach ($t in 'Auswahl', 'Spaltenkopf') { Show-Teil (Get-Teil $t) $true }
    (Get-Teil 'Meldung').Text = ''; Set-Angaben $script:Auftrag.Ohne
}

# Ein ausgefülltes oder geleertes Feld ändert die Liste. Dann muss sie neu geprüft werden.
function Update-Angaben {
    $vorher = @(Get-Leseliste $script:Auftrag.Modus $script:Auftrag).Count
    $script:Auftrag.DeliveryController = Get-Angabe (Get-Teil 'Controller').Text; $script:Auftrag.Containerfreigabe = Get-Angabe (Get-Teil 'Freigabe').Text
    $script:Auftrag.ActiveDirectory = [bool](Get-Teil 'Verzeichnis').IsChecked; $script:Auftrag.Gruppenrichtlinien = [bool](Get-Teil 'Richtlinien').IsChecked
    $script:Auftrag.Dieser = [bool](Get-Teil 'Dieser').IsChecked
    if (@(Get-Leseliste $script:Auftrag.Modus $script:Auftrag).Count -ne $vorher) { Set-Modus $script:Auftrag.Modus }
}

function Show-Workerzahl {
    $n = @(Get-Workerliste (Get-Teil 'Worker').Text).Count
    (Get-Teil 'WorkerText').Text = $(if ($n) { 'Ereignisse auch von ' + (Get-Anzahltext $n 'weiteren Worker' 'weiteren Workern') } else { 'Nur dieser Worker' })
}

function Show-Fenster([hashtable]$Auftrag) {
    Initialize-Fenster $Auftrag
    $script:Gezeigt = $true
    $null = $script:Fenster.ShowDialog()
}

# Füllt die Felder. Jedes davon meldet eine Änderung und liest dann alle, darum gelten die Angaben erst am Schluss.
function Set-Angaben([hashtable]$Auftrag) {
    if (-not $Auftrag.Systeme) { $Auftrag.Systeme = @() }
    if (-not $Auftrag.Modus) { $Auftrag.Modus = 'Worker' }
    $Auftrag.Dieser = [bool]$Auftrag.Dieser; $script:Auftrag = @{} + $Auftrag
    (Get-Teil 'Tage').Text = "$($Auftrag.Tage)"; (Get-Teil 'ZielTage').Text = "$($Auftrag.Tage)"
    (Get-Teil 'Worker').Text = $Auftrag.Worker -join ', '
    (Get-Teil 'Controller').Text = "$($Auftrag.DeliveryController)"; (Get-Teil 'Freigabe').Text = "$($Auftrag.Containerfreigabe)"
    (Get-Teil 'Verzeichnis').IsChecked = ($Auftrag.ActiveDirectory -ne $false); (Get-Teil 'Richtlinien').IsChecked = [bool]$Auftrag.Gruppenrichtlinien
    (Get-Teil 'Dieser').IsChecked = $Auftrag.Dieser
    (Get-Teil 'ModusWorker').IsChecked = ($Auftrag.Modus -eq 'Worker'); (Get-Teil 'ModusVerwaltung').IsChecked = ($Auftrag.Modus -eq 'Verwaltungsserver'); (Get-Teil 'ModusEntra').IsChecked = ($Auftrag.Modus -eq 'EntraId')
    $script:Auftrag = $Auftrag
    Set-Modus $Auftrag.Modus
    Show-Workerzahl
}

function Initialize-Fenster([hashtable]$Auftrag) {
    $script:Fenster = New-Fenster; $script:Auftrag = $Auftrag; $script:Laeuft = $false; $script:Wunsch = $false; $script:Vorabansicht = $false; $script:Planseite = ''; $script:Zeitplan = $null
    (Get-Teil 'Mandant').Text = $script:Anmeldetext
    (Get-Teil 'SpalteRechts').Text = 'So wird gelesen'
    $script:Vorschlaege = $null; (Get-Teil 'Dieser').Content = "$env:COMPUTERNAME mitlesen"
    # Ohne Angaben gestartet, und hier läuft ein Zeitplan: Seine Auswahl steht im Fenster
    $plan = $null; $script:Planauswahl = $false; if (-not $Auftrag.Kontrolle) { $plan = Read-Zeitplan (Get-Sammlerordner) }
    if ($plan -and $plan.Auftrag) {
        # Ohne Aufgabe ist die Datei nur ein Rest. Ohne Administratorrechte bleibt das offen.
        $script:Zeitplan = Get-Zeitplan (Get-Sammlerordner)
        if ($script:Zeitplan.Stand -ne 'unbekannt' -and ($script:Zeitplan.Stand -ne 'an' -or $script:Zeitplan.Ordner -ne (Get-Sammlerordner))) { $plan = $null }
    }
    # Der Neustart als Administrator nennt nur Namen. Was der Zeitplan über sie weiss, gilt weiter.
    if ($plan -and $plan.Auftrag -and $Auftrag.Modus -eq 'Verwaltungsserver') {
        $Auftrag.Systeme = @(foreach ($s in $Auftrag.Systeme) { $name = Get-Systemname $s.Name; $b = @($plan.Auftrag.Systeme | Where-Object { $_.Name -eq $name }); if ($b.Count) { $b[0] } else { $s } })
    }
    if ($plan -and $plan.Auftrag -and -not $Auftrag.Modus) { $script:Planauswahl = $true; $Auftrag = @{} + $plan.Auftrag + @{ Hinderung = $Auftrag.Hinderung }; $Auftrag.Zielordner = $script:Auftrag.Zielordner }
    Set-Angaben $Auftrag

    (Get-Teil 'ModusWorker').Add_Checked({ Set-Modus 'Worker' })
    (Get-Teil 'ModusVerwaltung').Add_Checked({ Set-Modus 'Verwaltungsserver' })
    (Get-Teil 'ModusEntra').Add_Checked({ Set-Modus 'EntraId' })
    (Get-Teil 'WorkerAendern').Add_Click({ $f = Get-Teil 'WorkerFeld'; Show-Teil $f ("$($f.Visibility)" -ne 'Visible'); Show-Workerzahl })
    (Get-Teil 'Controller').Add_TextChanged({ Update-Angaben }); (Get-Teil 'Freigabe').Add_TextChanged({ Update-Angaben })
    (Get-Teil 'Verzeichnis').Add_Checked({ Update-Angaben }); (Get-Teil 'Verzeichnis').Add_Unchecked({ Update-Angaben })
    (Get-Teil 'Richtlinien').Add_Checked({ Update-Angaben }); (Get-Teil 'Richtlinien').Add_Unchecked({ Update-Angaben })
    (Get-Teil 'Dieser').Add_Checked({ Update-Angaben }); (Get-Teil 'Dieser').Add_Unchecked({ Update-Angaben })
    (Get-Teil 'Geprueft').Add_Checked({ foreach ($t in 'Starten', 'VorabPruefen') { (Get-Teil $t).IsEnabled = $true } })
    (Get-Teil 'Geprueft').Add_Unchecked({ foreach ($t in 'Starten', 'VorabPruefen') { (Get-Teil $t).IsEnabled = $false } })
    (Get-Teil 'Starten').Add_Click({ Invoke-Fensterlauf })
    (Get-Teil 'SystemeAendern').Add_Click({ Open-Systemwahl }); (Get-Teil 'Zurueck').Add_Click({ if ($script:Planseite) { Close-Plan } elseif ($script:Vorabansicht) { Close-Vorab } else { Close-Systemwahl } }); (Get-Teil 'Uebernehmen').Add_Click({ Save-Systemwahl })
    (Get-Teil 'AlleWorker').Add_Click({ foreach ($s in $script:Vorschlaege.Systeme) { if ($s.Rolle -eq 'Worker') { $s.Gewaehlt = $true } }; Show-Wahlstand })
    (Get-Teil 'AuswahlLeeren').Add_Click({ foreach ($s in $script:Vorschlaege.Systeme) { $s.Gewaehlt = $false }; Show-Wahlstand })
    (Get-Teil 'Filter').Add_TextChanged({ Show-Teil (Get-Teil 'FilterText') (-not (Get-Teil 'Filter').Text); Show-Wahlstand })
    (Get-Teil 'WeitereNamen').Add_TextChanged({ Show-Teil (Get-Teil 'WeitereText') (-not (Get-Teil 'WeitereNamen').Text) })
    (Get-Teil 'Hinzufuegen').Add_Click({ Add-Handsysteme })
    (Get-Teil 'Nochmals').Add_Click({ Restart-Fehlende }); (Get-Teil 'KontrolleWeg').Add_Click({ Remove-Kontrolle })
    (Get-Teil 'VorabPruefen').Add_Click({ Open-Vorab }); (Get-Teil 'OffenePruefen').Add_Click({ Restart-Vorab }); (Get-Teil 'OffeneAbwaehlen').Add_Click({ Clear-Offene })
    (Get-Teil 'PlanOeffnen').Add_Click({ Open-Plan }); (Get-Teil 'PlanEin').Add_Click({ Save-Plan }); (Get-Teil 'PlanAendern').Add_Click({ Edit-Plan }); (Get-Teil 'PlanJetzt').Add_Click({ Invoke-Planlauf }); (Get-Teil 'PlanWeg').Add_Click({ Remove-Plan })
    foreach ($t in $script:Wochentage) { (Get-Teil "Plan$($t.Kurz)").Add_Click({ Show-Planzahl }) }
    (Get-Teil 'PlanDarf').Add_Checked({ (Get-Teil 'PlanEin').IsEnabled = $true }); (Get-Teil 'PlanDarf').Add_Unchecked({ (Get-Teil 'PlanEin').IsEnabled = $false })
    (Get-Teil 'PlanKonto').Add_LostFocus({ Show-Planschutz }); (Get-Teil 'PlanDienst').Add_Checked({ Show-Planschutz }); (Get-Teil 'PlanMein').Add_Checked({ Show-Planschutz })
    (Get-Teil 'PlanBisher').Add_Click({ Use-Planauswahl; Show-Planauswahl; Show-Planseite 'einrichten'; (Get-Teil 'Titel').Text = 'Zeitplan ändern' }); (Get-Teil 'PlanZeigen').Add_Click({ Open-Zielordner $script:Zeitplan.Ordner })
    (Get-Teil 'Abbrechen').Add_Click({ if ($script:Laeuft) { Request-Abbruch } else { $script:Fenster.Close() } })
    (Get-Teil 'Schliessen').Add_Click({ $script:Fenster.Close() })
    (Get-Teil 'BerichtAnsehen').Add_Click({ Show-Bericht })
    (Get-Teil 'OrdnerOeffnen').Add_Click({ Open-Zielordner $script:Auftrag.Zielordner })
    $script:Fenster.Add_Closing({ param($Absender, $Angaben) if ($script:Laeuft) { $Angaben.Cancel = $true; Request-Abbruch } })
    (Get-Teil 'Meldung').Text = "$($Auftrag.Hinderung)"
}

# --- Zeitplan ---

function Get-Sammlerordner { Split-Path $script:Skript -Parent }

# «Montag bis Freitag», «Montag und Mittwoch», «Täglich»
function Get-Tagetext([string[]]$Tage) {
    $namen = @(); $nummern = @(); $i = 0
    foreach ($t in $script:Wochentage) { if ($Tage -contains $t.Kurz) { $namen += $t.Lang; $nummern += $i }; $i++ }
    if ($namen.Count -eq 7) { return 'Täglich' }
    if ($namen.Count -lt 2) { return "$namen" }
    if ($namen.Count -gt 2 -and $nummern[-1] - $nummern[0] -eq $namen.Count - 1) { return "$($namen[0]) bis $($namen[-1])" }
    "$($namen[0..($namen.Count - 2)] -join ', ') und $($namen[-1])"
}
function Get-Plantext { if ($script:Zeitplan.Tage.Count) { "$(Get-Tagetext $script:Zeitplan.Tage) um $($script:Zeitplan.Uhrzeit)" } else { 'Eigene Zeiten in der Aufgabenplanung' } }

# «6 Worker, 3 Server, Citrix, Active Directory»
function Get-Auswahltext([hashtable]$Auftrag) {
    $teile = @()
    if ($Auftrag.Systeme.Count) { $teile += Get-Systemzahl $Auftrag.Systeme }
    if ($Auftrag.Dieser) { $teile += 'dieser Server' }
    if ($Auftrag.DeliveryController) { $teile += 'Citrix' }
    if ($Auftrag.Containerfreigabe) { $teile += 'Container' }
    if ($Auftrag.ActiveDirectory -ne $false) { $teile += 'Active Directory' }
    if ($Auftrag.Gruppenrichtlinien) { $teile += 'Gruppenrichtlinien' }
    $teile -join ', '
}
function Test-GleicheAuswahl([hashtable]$Eine, [hashtable]$Andere) {
    $texte = foreach ($a in $Eine, $Andere) { $b = @{} + $a; $b.Systeme = @($a.Systeme | Sort-Object { $(if ($_.Adresse) { $_.Adresse } else { $_.Name }) }); ConvertTo-Zeitplan $b '' $null }
    $texte[0] -eq $texte[1]
}

# ZIP dieses Sammlers in der Ablage. Das Datum steht im Namen.
function Get-Ablagetext([string]$Ordner) {
    try { $zip = @(Get-ChildItem -LiteralPath $Ordner -Filter '*.zip' -ErrorAction Stop | Where-Object { $_.Name -match '_\d{4}-\d\d-\d\d(_\d{6}(_\d+)?)?\.zip\z' }) } catch { return 'Die Ablage ist nicht lesbar.' }
    if (-not $zip.Count) { return 'Noch keine ZIP.' }
    $mb = 0; foreach ($d in $zip) { $mb += $d.Length / 1MB }; $mb = $(if ($mb -lt 1) { 'weniger als 1' } else { $mb.ToString('0') })
    $alt = @($zip | ForEach-Object { if ($_.Name -match '_(\d{4})-(\d\d)-(\d\d)(_\d{6}(_\d+)?)?\.zip\z') { "$($Matches[1])$($Matches[2])$($Matches[3])" } } | Sort-Object)[0]
    "$($zip.Count) ZIP, zusammen $mb MB. Das älteste ist vom $($alt -replace '(\d{4})(\d\d)(\d\d)', '$3.$2.$1')."
}

# Zeile auf der Startseite. Die Aufgabenplanung fragt sie nur einmal, nicht bei jedem Tastendruck in einem Feld.
function Show-Planzeile {
    if (-not $script:Zeitplan) { $script:Zeitplan = Get-Zeitplan (Get-Sammlerordner) }
    $z = $script:Zeitplan; $stand = 'aus'; $link = 'einrichten'; $hinweis = 'Liest diese Auswahl regelmässig von selbst'; $farbe = '#9AA58D'
    if ($z.Stand -eq 'an') {
        $stand = Get-Plantext; $link = 'ansehen'; $l = Get-Letzterlauf $z
        $hinweis = switch ($l.Art) { 'gut' { "Letzter Lauf$(if ($l.Luecken) { ' mit Lücken' }): $($l.Titel)" } 'laeuft' { 'Läuft gerade' } 'nie' { 'Noch kein Lauf' } default { 'Der letzte Lauf ist gescheitert' } }
        if ($l.Art -eq 'schlecht' -or $l.Luecken) { $farbe = '#FFBA4A' }
        if (Get-Plangefahr $z) { $hinweis = 'Der Ordner des Sammlers ist nicht mehr geschützt'; $farbe = '#FFBA4A' }
        if ($z.Gesperrt) { $hinweis = 'In der Aufgabenplanung deaktiviert'; $farbe = '#FFBA4A' }
    }
    elseif ($z.Stand -eq 'fremd') { $stand = 'nicht möglich'; $link = ''; $hinweis = $script:Fremdaufgabe; $farbe = '#FFBA4A' }
    elseif ($z.Stand -eq 'unbekannt') {
        $stand = 'nicht lesbar'; $link = ''; $hinweis = 'Die Aufgabenplanung antwortet nicht.'
        if (-not (Test-Administrator)) { $stand = 'nur als Administrator'; $link = 'neu starten'; $hinweis = 'Zum Ansehen und Einrichten startet der Sammler als Administrator neu' }
    }
    (Get-Teil 'PlanStand').Text = $stand; (Get-Teil 'PlanOeffnen').Content = $link; Show-Teil (Get-Teil 'PlanOeffnen') ([bool]$link)
    (Get-Teil 'PlanHinweis').Text = $hinweis; (Get-Teil 'PlanHinweis').Foreground = $farbe
}

# Seite: leer für die Startseite, sonst «einrichten» oder «aktiv»
function Show-Planseite([string]$Seite) {
    $script:Planseite = $Seite; $offen = [bool]$Seite
    foreach ($t in 'PlanInhalt', 'Zurueck', 'Untertitel') { Show-Teil (Get-Teil $t) $offen }
    foreach ($t in 'Auswahl', 'Inhalt', 'Geprueft', 'Starten', 'VorabPruefen', 'Abbrechen') { Show-Teil (Get-Teil $t) (-not $offen) }
    foreach ($t in 'PlanEinrichten', 'PlanDarf', 'PlanEin') { Show-Teil (Get-Teil $t) ($Seite -eq 'einrichten') }
    foreach ($t in 'PlanAktiv', 'PlanAendern', 'Fusstext') { Show-Teil (Get-Teil $t) ($Seite -eq 'aktiv') }
    (Get-Teil 'Fusstext').Text = $(if ($offen) { "Aufgabe «$script:Aufgabenname» in der Aufgabenplanung" } else { $script:Fusssatz })
    (Get-Teil 'Zusagesatz').Text = $(if ($offen) { 'Legt nur die eigene Aufgabe an      Überträgt keine gesammelten Daten' } else { $script:Zusagesatz })
    (Get-Teil 'Meldung').Text = ''
}
function Close-Plan { Show-Planseite ''; Set-Modus $script:Auftrag.Modus }

function Open-Plan {
    if ($script:Zeitplan.Stand -eq 'an') { Show-Planstand; return }
    if ($script:Zeitplan.Stand -eq 'unbekannt') {
        # Zuerst die Felder übernehmen, damit der Neustart sie kennt
        if (-not (Test-Fensterauftrag)) { return }
        try { Start-AlsAdministrator $script:Auftrag; $script:Fenster.Close() } catch { (Get-Teil 'Meldung').Text = 'Der Neustart als Administrator wurde nicht erlaubt.' }
        return
    }
    if (Test-Fensterauftrag) { Show-Planwahl }
}

function Get-Gewaehltetage { $script:Wochentage | Where-Object { (Get-Teil "Plan$($_.Kurz)").IsChecked } | ForEach-Object { $_.Kurz } }
function Show-Planzahl { $n = @(Get-Gewaehltetage).Count; (Get-Teil 'PlanAnzahl').Text = $(if ($n -eq 0) { 'kein Tag gewählt' } elseif ($n -eq 1) { 'einmal pro Woche' } else { "$n-mal pro Woche" }) }
function Get-Plankonto { if ((Get-Teil 'PlanMein').IsChecked) { '' } else { "$((Get-Teil 'PlanKonto').Text)".Trim() } }

function Show-Planschutz {
    $teil = Get-Teil 'PlanSchutz'; $teil.Foreground = '#C6CEBB'
    if (-not (Get-Teil 'PlanMein').IsChecked -and (Get-Plankonto) -notmatch '\\.') { $teil.Text = 'Ob der Ordner geschützt ist, zeigt sich, sobald das Dienstkonto eingetragen ist.'; return }
    $e = Get-Planerlaubt (Get-Plankonto); $s = @{ Fehler = $e.Fehler; Warnung = '' }; if (-not $e.Fehler) { $s = Get-Ordnerschutz (Get-Sammlerordner) $e.Erlaubt }
    if ($s.Fehler) { $teil.Text = $s.Fehler; $teil.Foreground = '#FFBA4A' }
    elseif ($s.Warnung) { $teil.Text = "Geschützt vor Änderungen. $($s.Warnung)"; $teil.Foreground = '#FFBA4A' }
    else { $teil.Text = 'Geschützt: Nur Administratoren und das gewählte Konto können hier etwas ändern.'; $teil.Foreground = '#92D93F' }
}

function Show-Planauswahl {
    $a = $script:Auftrag; (Get-Teil 'PlanAuswahl').Text = Get-Auswahltext $a; $text = 'So wie auf der Seite davor gewählt.'
    if (Test-Zeitraum $a) { $text = "So wie auf der Seite davor gewählt, Ereignisse der letzten $($a.Tage) Tage." }
    $alt = $script:Zeitplan.Plan.Auftrag; $anders = $alt -and -not (Test-GleicheAuswahl $a $alt)
    if ($anders) { $text += " Bisher im Zeitplan: $(Get-Auswahltext $alt), $($alt.Tage) Tage." }
    (Get-Teil 'PlanAuswahlText').Text = $text; Show-Teil (Get-Teil 'PlanBisher') ([bool]$anders)
}

# Übernimmt die Auswahl des Zeitplans in die Felder der Startseite
function Use-Planauswahl { $script:Planauswahl = $true; $a = @{} + $script:Zeitplan.Plan.Auftrag; $a.Zielordner = $script:Auftrag.Zielordner; Set-Angaben $a }

function Show-Planwahl {
    $z = $script:Zeitplan; $tage = 'Mo', 'Di', 'Mi', 'Do', 'Fr'; $zeit = '20:00'; $mein = $false; $konto = "$env:USERDOMAIN\"
    if ($z.Stand -eq 'an') { if ($z.Tage.Count) { $tage = $z.Tage; $zeit = $z.Uhrzeit }; if (-not $z.Plan.Fehler) { $mein = -not $z.Konto }; if ($z.Konto) { $konto = $z.Konto } }
    foreach ($t in $script:Wochentage) { (Get-Teil "Plan$($t.Kurz)").IsChecked = $tage -contains $t.Kurz }
    (Get-Teil 'PlanUhrzeit').Text = $zeit; (Get-Teil 'PlanKonto').Text = $konto; (Get-Teil 'PlanDienst').IsChecked = -not $mein; (Get-Teil 'PlanMein').IsChecked = $mein
    (Get-Teil 'PlanUhr').Text = "Zeit von $env:COMPUTERNAME"; (Get-Teil 'PlanMeinText').Text = "Läuft nur, solange $env:USERDOMAIN\$env:USERNAME auf $env:COMPUTERNAME angemeldet ist. Dabei ist ein leeres Fenster offen, bitte nicht schliessen. Gut zum Ausprobieren."
    (Get-Teil 'PlanOrdner').Text = Get-Sammlerordner; (Get-Teil 'PlanDarf').IsChecked = $false; (Get-Teil 'PlanEin').IsEnabled = $false
    (Get-Teil 'Titel').Text = $(if ($z.Stand -eq 'an') { 'Zeitplan ändern' } else { 'Zeitplan einrichten' }); (Get-Teil 'Untertitel').Text = "Windows startet den Sammler zu diesen Zeiten auf $env:COMPUTERNAME, ohne Rückfrage."
    Show-Planzahl; Show-Planauswahl; Show-Planschutz; Show-Planseite 'einrichten'
}

function Save-Plan {
    $zeit = "$((Get-Teil 'PlanUhrzeit').Text)".Trim() -replace '^(\d{1,2})[.:](\d\d)$', '$1:$2' -replace '^(\d):', '0$1:'
    $fehler = Save-Zeitplan $script:Auftrag @(Get-Gewaehltetage) $zeit (Get-Plankonto) (Get-Sammlerordner)
    if ($fehler) { (Get-Teil 'Meldung').Text = $fehler; return }
    $script:Zeitplan = $null; $script:Planauswahl = $true; Show-Planstand
}

function Show-Planstand {
    $z = Get-Zeitplan (Get-Sammlerordner); $script:Zeitplan = $z
    # Inzwischen anderswo entfernt
    if ($z.Stand -ne 'an') { Close-Plan; return }
    $l = Get-Letzterlauf $z; $text = Get-Plantext
    (Get-Teil 'Titel').Text = $(if ($z.Gesperrt) { 'Zeitplan ist deaktiviert' } else { 'Zeitplan ist eingeschaltet' })
    if ($z.Gesperrt) { $text += '. Jemand hat die Aufgabe in der Aufgabenplanung deaktiviert. «Zeitplan ändern» schaltet sie wieder ein.' }
    elseif ($z.Naechster) { $text += ", nächster Lauf am $((Get-Zeittext $z.Naechster) -replace ', \d\d:\d\d$', '')." } else { $text += '.' }
    (Get-Teil 'Untertitel').Text = $text
    (Get-Teil 'PlanLetzter').Text = $l.Titel; (Get-Teil 'PlanLetzterText').Text = $l.Text
    (Get-Teil 'PlanErfolg').Text = switch ($l.Art) { 'gut' { "$([char]0x2713) ZIP geschrieben$(if ($l.Luecken) { ', mit Lücken' })" } 'schlecht' { 'gescheitert' } default { '' } }; (Get-Teil 'PlanErfolg').Foreground = $(if ($l.Art -eq 'gut' -and -not $l.Luecken) { '#92D93F' } else { '#FFBA4A' })
    (Get-Teil 'PlanGelesen').Text = $(if ($z.Plan.Auftrag) { Get-Auswahltext $z.Plan.Auftrag } else { $z.Plan.Fehler })
    (Get-Teil 'PlanKontotext').Text = $(if ($z.Konto) { $z.Konto } else { "$($z.Benutzer), nur solange dieses Konto angemeldet ist" })
    (Get-Teil 'PlanAblage').Text = $z.Ordner; (Get-Teil 'PlanZip').Text = Get-Ablagetext $z.Ordner
    (Get-Teil 'PlanJetzt').Content = $(if ($z.Laeuft) { 'Stand aktualisieren' } else { 'Jetzt einmal laufen lassen' })
    $notiz = "«Entfernen» löscht die Aufgabe und «$script:Plandatei». Die ZIP bleiben liegen."
    if ($z.Ordner -ne (Get-Sammlerordner)) { $notiz = "Die Aufgabe startet den Sammler in $($z.Ordner), nicht diesen hier. «Zeitplan ändern» stellt sie auf diesen Ordner um.`n$notiz" }
    $farbe = '#C6CEBB'; $rest = ''; if (-not $z.Laeuft) { $rest = Get-Resthinweis $z.Ordner }; $gefahr = Get-Plangefahr $z
    if ($rest) { $notiz = "$($rest -replace 'Im Zielordner', 'In der Ablage')`n$notiz"; $farbe = '#FFBA4A' }
    if ($gefahr) { $notiz = "Der Ordner ist nicht mehr geschützt, geplante Läufe lesen darum vielleicht nichts mehr. $gefahr`n$notiz"; $farbe = '#FFBA4A' }
    (Get-Teil 'PlanNotiz').Text = $notiz; (Get-Teil 'PlanNotiz').Foreground = $farbe; Show-Planseite 'aktiv'
}

function Invoke-Planlauf {
    # «Stand aktualisieren» startet nie. Und inzwischen kann jemand die Aufgabe ersetzt haben.
    $fehler = ''; if (-not $script:Zeitplan.Laeuft -and (Get-Zeitplan (Get-Sammlerordner)).Stand -eq 'an') { try { Start-Aufgabe } catch { $fehler = "Der Lauf liess sich nicht starten: $(Get-Grund $_)." } }
    Show-Planstand; (Get-Teil 'Meldung').Text = $fehler
}

function Edit-Plan {
    # Ist im Fenster noch nichts gewählt, wäre der neue Zeitplan leer, ohne dass es jemand wollte. Kam die Auswahl schon aus dem Zeitplan, gilt, was seither geändert ist.
    Update-Angaben; $a = $script:Auftrag; $leer = -not (Test-Zentral $a) -and -not $a.DeliveryController -and -not $a.Containerfreigabe -and -not $a.Gruppenrichtlinien
    if ($script:Zeitplan.Plan.Auftrag -and $leer -and -not $script:Planauswahl) { Use-Planauswahl }
    if (-not (Test-Fensterauftrag)) { $grund = (Get-Teil 'Meldung').Text; Close-Plan; (Get-Teil 'Meldung').Text = $grund; return }
    Show-Planwahl
}

function Remove-Plan {
    $lief = (Get-Zeitplan (Get-Sammlerordner)).Laeuft; $fehler = Remove-Zeitplan (Get-Sammlerordner); $script:Zeitplan = $null
    if ($fehler) { $script:Zeitplan = Get-Zeitplan (Get-Sammlerordner); if ($script:Zeitplan.Stand -eq 'an') { Show-Planstand } else { Close-Plan }; (Get-Teil 'Meldung').Text = $fehler; return }
    Close-Plan; (Get-Teil 'Meldung').Text = "Der Zeitplan ist entfernt. Die ZIP bleiben liegen.$(if ($lief) { ' Der begonnene Lauf liest vielleicht noch fertig und legt dann noch ein ZIP ab.' })"
}

# --- Server und Worker auswählen ---

function Show-Systemwahl([bool]$Offen) {
    foreach ($t in 'Systemwahl', 'Zurueck', 'Uebernehmen', 'Fusstext', 'Untertitel') { Show-Teil (Get-Teil $t) $Offen }
    foreach ($t in 'Auswahl', 'Inhalt', 'Geprueft', 'Starten', 'VorabPruefen', 'Abbrechen') { Show-Teil (Get-Teil $t) (-not $Offen) }
    (Get-Teil 'Meldung').Text = ''
}

# Erst dieser Klick fragt ab, was im Verzeichnis und beim Delivery Controller steht
function Open-Systemwahl {
    Update-Angaben
    $controller = $script:Auftrag.DeliveryController
    if (-not $script:Vorschlaege -or $script:Vorschlaege.Gruende.Count -or $script:Vorschlaege.Controller -ne $controller) {
        (Get-Teil 'Titel').Text = 'Server und Worker werden gesucht'; (Get-Teil 'Untertitel').Text = 'Gelesen werden nur Computernamen und Betriebssysteme.'
        foreach ($t in 'Auswahl', 'Inhalt', 'Geprueft', 'Starten', 'VorabPruefen') { Show-Teil (Get-Teil $t) $false }; Show-Teil (Get-Teil 'Untertitel') $true
        Update-Fenster
        $script:Laeuft = $true; $script:Wunsch = $false; $script:Abbruch = $false; $script:Melder = { Update-Fenster; $script:Wunsch }
        try { $v = Find-Systeme $script:Auftrag } catch { $v = @{ Systeme = @(); Arbeitsplaetze = 0; Gruende = @(Get-Grund $_) } }
        $script:Laeuft = $false; $script:Melder = $null; $script:Abbruch = $false; (Get-Teil 'Abbrechen').IsEnabled = $true
        if ($script:Wunsch) { $script:Wunsch = $false; Close-Systemwahl; return }
        $v.Controller = $controller; foreach ($s in $v.Systeme) { $s.Bestaetigt = $true }; $script:Vorschlaege = $v
    }
    # Früher Gewähltes, das die Suche nicht nennt, steht unter «Von Hand ergänzt»
    $gewaehlt = @{}; foreach ($s in $script:Auftrag.Systeme) { $gewaehlt[(Get-Systemname $s.Name)] = $s }
    foreach ($s in $script:Vorschlaege.Systeme) { $s.Gewaehlt = $gewaehlt.ContainsKey($s.Name); $gewaehlt[$s.Name] = $null }
    foreach ($n in @($gewaehlt.Keys)) { if ($gewaehlt[$n]) { Add-Vorschlag $gewaehlt[$n] } }
    Show-Systemwahl $true
    $quellen = 'aus Active Directory'; if ($controller) { $quellen += " und vom Delivery Controller $controller" }
    (Get-Teil 'Titel').Text = 'Welche Systeme sollen gelesen werden?'; (Get-Teil 'Untertitel').Text = "Vorschläge $quellen. Bis hier wurden nur Computernamen und Betriebssysteme gelesen."
    (Get-Teil 'Wahlmeldung').Text = $script:Vorschlaege.Gruende -join '. '; Show-Teil (Get-Teil 'Wahlmeldung') ($script:Vorschlaege.Gruende.Count -gt 0)
    $hinweise = @(); if ($script:Vorschlaege.Arbeitsplaetze) { $hinweise += Get-Arbeitsplatzsatz $script:Vorschlaege.Arbeitsplaetze }
    if (@($script:Vorschlaege.Systeme | Where-Object { $_.Hinweis -match 'ausser Betrieb' }).Count) { $hinweise += "* $script:Stillsatz" }
    (Get-Teil 'Wahlhinweis').Text = $hinweise -join "`n"
    Show-Wahlliste
}

function Add-Vorschlag([hashtable]$System) {
    $script:Vorschlaege.Systeme = @($script:Vorschlaege.Systeme) + @{ Name = Get-Systemname $System.Name; Adresse = $System.Adresse; System = 'unbekannt'; Rolle = $System.Rolle; Gruppe = ''; Hinweis = ''; Bestaetigt = [bool]$System.Bestaetigt; Gewaehlt = $true; VonHand = $true }
}

function Get-Wahlgruppe([hashtable]$System) {
    if ($System.VonHand) { return 'Von Hand ergänzt' }
    if ($System.Rolle -eq 'Worker') { return "Citrix-Worker «$($System.Gruppe)»" }
    'Server'
}

function Show-Wahlliste {
    $liste = Get-Teil 'Systemliste'; $liste.Children.Clear(); $script:Wahlzeilen = @{}; $script:Gruppenzeilen = @()
    $alle = @($script:Vorschlaege.Systeme); $titel = @($alle | Where-Object { $_.Rolle -eq 'Worker' -and -not $_.VonHand } | ForEach-Object { Get-Wahlgruppe $_ } | Sort-Object -Unique) + 'Server' + 'Von Hand ergänzt'
    foreach ($t in $titel) {
        $teil = @($alle | Where-Object { (Get-Wahlgruppe $_) -eq $t }); if (-not $teil.Count) { continue }
        $kopf = ConvertTo-Element (Get-Wahlzeile $true); $kopf.FindName('Name').Text = $t; $k = $kopf.FindName('Wahl'); $k.Tag = $t
        $k.Add_Click({ param($Absender) Switch-Gruppe $Absender.Tag })
        $script:Gruppenzeilen += @{ Titel = $t; Zeile = $kopf; Systeme = $teil }; $null = $liste.Children.Add($kopf)
        foreach ($s in $teil) {
            $zeile = ConvertTo-Element (Get-Wahlzeile $false); $zeile.FindName('Name').Text = $s.Name; $zeile.FindName('System').Text = $s.System
            $zeile.FindName('Hinweis').Text = $s.Hinweis -replace '(ausser Betrieb)', '$1 *'
            $k = $zeile.FindName('Wahl'); $k.Tag = $s.Name
            $k.Add_Click({ param($Absender) foreach ($s in $script:Vorschlaege.Systeme) { if ($s.Name -eq $Absender.Tag) { $s.Gewaehlt = -not $s.Gewaehlt } }; Show-Wahlstand })
            $script:Wahlzeilen[$s.Name] = $zeile; $null = $liste.Children.Add($zeile)
        }
    }
    Show-Wahlstand
}

function Test-Sichtbar([hashtable]$System) { $f = "$((Get-Teil 'Filter').Text)".Trim(); -not $f -or $System.Name -match [regex]::Escape($f) }

# Häkchen, Zahlen und Suche. Die Zeilen selbst bleiben.
function Show-Wahlstand {
    foreach ($s in $script:Vorschlaege.Systeme) { $z = $script:Wahlzeilen[$s.Name]; $z.FindName('Wahl').IsChecked = [bool]$s.Gewaehlt; Show-Teil $z (Test-Sichtbar $s) }
    foreach ($g in $script:Gruppenzeilen) {
        $n = @($g.Systeme | Where-Object { $_.Gewaehlt }).Count; $alle = @($g.Systeme).Count
        $haken = $null; if ($n -eq 0) { $haken = $false } elseif ($n -eq $alle) { $haken = $true }
        $g.Zeile.FindName('Wahl').IsChecked = $haken; $g.Zeile.FindName('Zahl').Text = "$n von $alle gewählt"
        Show-Teil $g.Zeile (@($g.Systeme | Where-Object { Test-Sichtbar $_ }).Count -gt 0)
    }
    $alle = @($script:Vorschlaege.Systeme); (Get-Teil 'Gewaehlt').Text = "$(@($alle | Where-Object { $_.Gewaehlt }).Count) von $($alle.Count) gewählt"
}

# Wählt alle sichtbaren Systeme der Gruppe. Sind sie schon alle gewählt, nimmt der Klick sie zurück.
function Switch-Gruppe([string]$Titel) {
    $g = @($script:Gruppenzeilen | Where-Object { $_.Titel -eq $Titel })[0]; $sichtbar = @($g.Systeme | Where-Object { Test-Sichtbar $_ })
    $neu = @($sichtbar | Where-Object { -not $_.Gewaehlt }).Count -gt 0
    foreach ($s in $sichtbar) { $s.Gewaehlt = $neu }
    Show-Wahlstand
}

function Add-Handsysteme {
    $meldung = Get-Teil 'Meldung'; $meldung.Text = ''; $neue = @(Get-Handsysteme (Get-Teil 'WeitereNamen').Text)
    foreach ($s in $neue) { $fehler = Get-Namensfehler $s.Name; if ($fehler) { $meldung.Text = $fehler; return } }
    foreach ($s in $neue) {
        $schon = @($script:Vorschlaege.Systeme | Where-Object { $_.Name -eq (Get-Systemname $s.Name) })
        if ($schon.Count) { $schon[0].Gewaehlt = $true } else { Add-Vorschlag $s }
    }
    (Get-Teil 'WeitereNamen').Text = ''
    Show-Wahlliste
}

function Save-Systemwahl {
    $gewaehlt = @($script:Vorschlaege.Systeme | Where-Object { $_.Gewaehlt })
    if ($gewaehlt.Count -gt $script:MaxSysteme) { (Get-Teil 'Meldung').Text = "Es sind höchstens $script:MaxSysteme Systeme pro Lauf möglich, gewählt sind $($gewaehlt.Count)."; return }
    $script:Auftrag.Systeme = $gewaehlt
    Close-Systemwahl
}
function Close-Systemwahl { Show-Systemwahl $false; Set-Modus $script:Auftrag.Modus }

# --- Stand der anderen Systeme ---

function New-Ergebniszeile([string]$Name, [string]$Art) {
    $z = ConvertTo-Element (Get-Ergebniszeile); $z.FindName('Name').Text = $Name; $z.FindName('Art').Text = $Art
    $null = (Get-Teil 'Liste').Children.Add($z); $r = @{ Name = $Name; Zeile = $z; Bild = '' }; $script:Ergebniszeilen += $r; $r
}
function Set-Ergebnis([hashtable]$Zeile, [string]$Stand, [string]$Detail, [string]$Art) {
    $bild = "$Stand|$Detail|$Art"; if ($Zeile.Bild -eq $bild) { return }
    $Zeile.Bild = $bild; $farbe = '#9AA58D'; $zeichen = ''
    if ($Stand -in 'Gelesen', 'Bereit') { $farbe = '#92D93F'; $zeichen = "$([char]0x2713) " } elseif ($Stand -in 'Liest', 'Prüft') { $farbe = '#92D93F' } elseif ($Stand -in 'Nicht gelesen', 'Teilweise gelesen', 'Geht nicht', 'Teilweise') { $farbe = '#FFBA4A'; $zeichen = '! ' }
    $s = $Zeile.Zeile.FindName('Stand'); $s.Text = "$zeichen$Stand"; $s.Foreground = $farbe
    $Zeile.Zeile.FindName('Detail').Text = $Detail; $Zeile.Zeile.FindName('Art').Text = $Art
}
function Get-Dauertext([int]$Sekunden) {
    if ($Sekunden -lt 10) { return '' }
    if ($Sekunden -lt 60) { return "seit $([int]($Sekunden / 10 - 0.5) * 10) Sekunden" }
    'seit ' + (Get-Anzahltext ([int]($Sekunden / 60 - 0.5)) 'Minute' 'Minuten')
}

function Show-Zielstand {
    if (-not $script:Ergebniszeilen.Count) { foreach ($z in $script:Ziele) { $null = New-Ergebniszeile $z.Name $z.Rolle } }
    for ($i = 0; $i -lt $script:Ziele.Count; $i++) {
        $z = $script:Ziele[$i]; $detail = $z.Detail; if ($z.Stand -eq 'Liest') { $detail = Get-Dauertext ([int]((Get-Date) - $z.Seit).TotalSeconds) }
        Set-Ergebnis $script:Ergebniszeilen[$i] $z.Stand $detail $z.Rolle
    }
    if (-not $script:Wunsch) {
        $n = @($script:Ziele | Where-Object { $_.Fertig }).Count
        (Get-Teil 'Untertitel').Text = "$n von $(Get-Systemtext $script:Ziele.Count) $(if ($n -eq 1) { 'ist' } else { 'sind' }) fertig. Bei Abbruch wird kein ZIP geschrieben."
    }
    Update-Fenster
}

# Zuerst, was fehlt. Ganz gelesene Systeme stehen in einer Zeile, bis man sie anzeigen lässt.
function Show-Zielergebnis([bool]$Alle) {
    (Get-Teil 'Liste').Children.Clear(); $script:Ergebniszeilen = @()
    foreach ($s in 'Nicht gelesen', 'Teilweise gelesen', 'Übersprungen') { foreach ($z in @($script:Ziele | Where-Object { $_.Stand -eq $s })) { Set-Ergebnis (New-Ergebniszeile $z.Name) $z.Stand $z.Detail $z.Rolle } }
    $ganz = @($script:Ziele | Where-Object { $_.Stand -eq 'Gelesen' })
    if ($Alle) { foreach ($z in $ganz) { Set-Ergebnis (New-Ergebniszeile $z.Name) $z.Stand $z.Detail $z.Rolle } }
    elseif ($ganz.Count) {
        $weitere = ''; if ($ganz.Count -lt $script:Ziele.Count) { $weitere = 'weitere' }
        $r = New-Ergebniszeile $(if ($ganz.Count -eq 1) { "1 $(if ($weitere) { 'weiteres ' })System" } else { "$($ganz.Count) $(if ($weitere) { 'weitere ' })Systeme" }); Set-Ergebnis $r 'Gelesen' '' ''
        $k = $r.Zeile.FindName('Anzeigen'); Show-Teil $k $true; $k.Add_Click({ Show-Zielergebnis $true })
    }
    foreach ($b in @(Get-Leseliste $script:Laufauftrag.Modus $script:Laufauftrag | Where-Object { -not $_.Ziel })) {
        $e = Get-Zusammenfassung $script:Fertig $b.Bereich; Set-Ergebnis (New-Ergebniszeile $b.Titel) $e.Status $e.Text ''
    }
}

# Liest nur, was gar nicht geantwortet hat, in ein zweites ZIP
function Restart-Fehlende {
    $fehlt = @($script:Ziele | Where-Object { $_.Fehlt } | ForEach-Object { @{ Name = $_.Name; Adresse = $_.Adresse; Rolle = $_.Vermutung; Bestaetigt = $_.Bestaetigt; Bereiche = $_.Nur } }); $alt = $script:Laufauftrag
    Start-Fensterlauf @{ Modus = 'Verwaltungsserver'; Tage = $alt.Tage; Worker = @(); Zielordner = $alt.Zielordner; ActiveDirectory = $false; Systeme = $fehlt; Kontrolle = $alt.Kontrolle }
}

function Request-Abbruch {
    $script:Wunsch = $true
    (Get-Teil 'Abbrechen').IsEnabled = $false
    (Get-Teil 'Untertitel').Text = 'Wird nach dem laufenden Schritt abgebrochen. Es wird kein ZIP geschrieben.'
}

# Zeichnet das Fenster neu und nimmt Klicks an, während derselbe Thread liest
function Update-Fenster { $null = $script:Fenster.Dispatcher.Invoke([Action] {}, [Windows.Threading.DispatcherPriority]::Background) }

function Set-Kreis($Zeile, [string]$Farbe, [string]$Zeichen) {
    $k = $Zeile.FindName('Kreis'); $k.Background = $Farbe; $k.BorderBrush = $Farbe
    $Zeile.FindName('Zeichen').Text = $Zeichen
}

function Show-Stand($Zeile, $Zusammenfassung) {
    $farbe = '#92D93F'; $zeichen = [string][char]0x2713
    if ($Zusammenfassung.Status -ne 'Gelesen') { $farbe = '#FFBA4A'; $zeichen = '!' }
    Set-Kreis $Zeile $farbe $zeichen
    $s = $Zeile.FindName('Status'); $s.Text = $Zusammenfassung.Status; $s.Foreground = $farbe
    $Zeile.FindName('Detail').Text = $Zusammenfassung.Text
}

# Übernimmt die Angaben aus dem Fenster. Ein Fehler steht danach unten im Fenster.
function Test-Fensterauftrag {
    $meldung = Get-Teil 'Meldung'; $meldung.Text = ''
    $auftrag = $script:Auftrag; $tage = "$((Get-Teil 'Tage').Text)".Trim()
    if ($auftrag.Modus -eq 'Worker') {
        if ($tage -notmatch '^([1-9]|[12]\d|30)$') { $meldung.Text = 'Bitte 1 bis 30 Tage angeben.'; return $false }
        $auftrag.Tage = [int]$tage
        $auftrag.Worker = @(Get-Workerliste (Get-Teil 'Worker').Text)
    }
    elseif ($auftrag.Modus -eq 'Verwaltungsserver') {
        Update-Angaben
        if (Test-Zeitraum $auftrag) {
            $tage = "$((Get-Teil 'ZielTage').Text)".Trim(); if ($tage -notmatch '^([1-9]|[12]\d|30)$') { $meldung.Text = 'Bitte 1 bis 30 Tage angeben.'; return $false }
            $auftrag.Tage = [int]$tage
        }
    }
    $fehler = Get-Auftragsfehler $auftrag
    if ($fehler) { $meldung.Text = $fehler; return $false }
    $true
}

function Invoke-Fensterlauf {
    if ($script:Vorabansicht) { Close-Vorab }
    if (Test-Fensterauftrag) { Start-Fensterlauf $script:Auftrag }
}

# --- Vorab prüfen ---

function Show-Vorabansicht([bool]$Offen) {
    $script:Vorabansicht = $Offen
    foreach ($t in 'Untertitel', 'Zielkopf', 'Zielkasten') { Show-Teil (Get-Teil $t) $Offen }
    foreach ($t in 'Auswahl', 'Spaltenkopf', 'VorabPruefen') { Show-Teil (Get-Teil $t) (-not $Offen) }
    foreach ($t in 'Vorabknoepfe', 'Zurueck', 'Kontrollkopf', 'KontrolleWeg') { Show-Teil (Get-Teil $t) $false }
    foreach ($t in 'Geprueft', 'Starten', 'Abbrechen') { Show-Teil (Get-Teil $t) $true }
    (Get-Teil 'ZielkopfStand').Text = $(if ($Offen) { 'Ergebnis' } else { 'Stand' }); (Get-Teil 'ZielkopfDetail').Text = $(if ($Offen) { 'Was zu tun ist' } else { 'Einzelheiten' })
    (Get-Teil 'Starten').Content = 'Lesen starten'; (Get-Teil 'Meldung').Text = ''
}
function Close-Vorab { Show-Vorabansicht $false; $script:Ergebniszeilen = @(); Set-Modus $script:Auftrag.Modus }

function Open-Vorab {
    if (-not (Test-Fensterauftrag)) { return }
    $script:Vorab = @(Get-Vorabliste $script:Auftrag); Invoke-Vorab
}
function Restart-Vorab {
    foreach ($z in $script:Vorab) { if ($z.Offen) { $z.Fertig = $false; $z.Offen = $false; $z.Stand = 'Wartet'; $z.Detail = '' } }
    Invoke-Vorab
}

function Show-Vorabstand {
    if (-not $script:Ergebniszeilen.Count) { foreach ($z in $script:Vorab) { $null = New-Ergebniszeile $z.Name $z.Art } }
    for ($i = 0; $i -lt $script:Vorab.Count; $i++) {
        $z = $script:Vorab[$i]; $detail = $z.Detail; if ($z.Stand -eq 'Prüft') { $detail = Get-Dauertext ([int]((Get-Date) - $z.Seit).TotalSeconds) }
        Set-Ergebnis $script:Ergebniszeilen[$i] $z.Stand $detail $z.Art
    }
    Update-Fenster
}

function Invoke-Vorab {
    Show-Vorabansicht $true; (Get-Teil 'Zielhinweis').Text = $script:Vorabhinweis
    foreach ($t in 'Geprueft', 'Starten') { Show-Teil (Get-Teil $t) $false }
    (Get-Teil 'Titel').Text = 'Vorab-Prüfung läuft'; (Get-Teil 'Untertitel').Text = 'Es wird nichts gelesen und nichts geschrieben.'
    (Get-Teil 'Liste').Children.Clear(); $script:Ergebniszeilen = @()
    $script:Laeuft = $true; $script:Wunsch = $false; $fertig = $false; $fehler = ''
    try { $fertig = Read-Vorab $script:Auftrag { Show-Vorabstand; $script:Wunsch } } catch { $fehler = "Die Vorab-Prüfung ist gescheitert: $(Get-Grund $_)" }
    $script:Laeuft = $false; $script:Wunsch = $false; $script:Abbruch = $false; (Get-Teil 'Abbrechen').IsEnabled = $true
    if (-not $fertig) { Close-Vorab; (Get-Teil 'Meldung').Text = $(if ($fehler) { $fehler } else { 'Die Vorab-Prüfung wurde abgebrochen.' }); return }
    Show-Vorabergebnis $false
}

# Zuerst, was offen ist. Bereite Systeme stehen in einer Zeile, bis man sie anzeigen lässt.
function Show-Vorabergebnis([bool]$Alle) {
    $offen = @($script:Vorab | Where-Object { $_.Offen }); $bereit = @($script:Vorab | Where-Object { -not $_.Offen -and $_.Feld -eq 'Systeme' -and $_.Stand -eq 'Bereit' -and -not $_.Detail })
    (Get-Teil 'Titel').Text = Get-Vorabtitel
    (Get-Teil 'Untertitel').Text = 'Gelesen ist noch nichts. ' + $(if ($offen.Count) { 'Sie können die Punkte beheben und nochmals prüfen oder trotzdem starten.' } else { 'Sie können jetzt starten.' })
    (Get-Teil 'Liste').Children.Clear(); $script:Ergebniszeilen = @()
    foreach ($z in $offen) { Set-Ergebnis (New-Ergebniszeile $z.Name) $z.Stand $z.Detail $z.Art }
    if ($Alle -or $bereit.Count -eq 1) { foreach ($z in $bereit) { Set-Ergebnis (New-Ergebniszeile $z.Name) $z.Stand $z.Detail $z.Art } }
    elseif ($bereit.Count) {
        $r = New-Ergebniszeile (Get-Systemzahl @($bereit | ForEach-Object { @{ Rolle = $_.Art } })); Set-Ergebnis $r 'Bereit' '' ''
        $k = $r.Zeile.FindName('Anzeigen'); Show-Teil $k $true; $k.Add_Click({ Show-Vorabergebnis $true })
    }
    foreach ($z in $script:Vorab) { if (-not $z.Offen -and ($z.Feld -ne 'Systeme' -or $z.Stand -ne 'Bereit' -or $z.Detail)) { Set-Ergebnis (New-Ergebniszeile $z.Name) $z.Stand $z.Detail $z.Art } }
    Show-Teil (Get-Teil 'Vorabknoepfe') ($offen.Count -gt 0); Show-Teil (Get-Teil 'Abbrechen') $false
    foreach ($t in 'Zurueck', 'Geprueft', 'Starten') { Show-Teil (Get-Teil $t) $true }
    (Get-Teil 'Geprueft').IsChecked = $true; (Get-Teil 'Starten').IsEnabled = $true; (Get-Teil 'Starten').Content = $(if ($offen.Count) { 'Trotzdem lesen' } else { 'Lesen starten' })
}

# Nimmt aus dem Auftrag, was die Prüfung als offen zeigt
function Clear-Offene {
    $offen = @($script:Vorab | Where-Object { $_.Offen }); $weg = @($offen | Where-Object { $_.Feld -eq 'Systeme' } | ForEach-Object { $_.Name })
    $script:Vorab = @($script:Vorab | Where-Object { -not $_.Offen })
    $script:Auftrag.Systeme = @($script:Auftrag.Systeme | Where-Object { $weg -notcontains (Get-Systemname $_.Name) })
    $felder = @($offen | ForEach-Object { $_.Feld })
    foreach ($t in 'Controller', 'Freigabe') { if ($felder -contains $t) { (Get-Teil $t).Text = '' } }
    foreach ($t in 'Dieser', 'Verzeichnis', 'Richtlinien') { if ($felder -contains $t) { (Get-Teil $t).IsChecked = $false } }
    Update-Angaben
    if (-not $script:Vorab.Count) { Close-Vorab; (Get-Teil 'Meldung').Text = 'Alles ist abgewählt. Bitte wählen Sie mindestens einen Bereich.'; return }
    # Die Änderungen haben die Leseliste neu gezeichnet, darum die ganze Ansicht nochmals
    Show-Vorabansicht $true; (Get-Teil 'Zielhinweis').Text = $script:Vorabhinweis; Show-Vorabergebnis $false
}

function Start-Fensterlauf([hashtable]$auftrag) {
    $meldung = Get-Teil 'Meldung'; $meldung.Text = ''; $script:Laufauftrag = $auftrag; $script:Wunsch = $false; $script:Ergebniszeilen = @()
    $zentral = Test-Zentral $auftrag
    if ($auftrag.Kontrolle) { Show-Liste }
    foreach ($t in 'Kontrollkopf', 'KontrolleWeg', 'Zielkasten', 'Nochmals', 'VorabPruefen', 'Schliessen', 'BerichtAnsehen', 'OrdnerOeffnen', 'Weitergabe', 'Bericht') { Show-Teil (Get-Teil $t) $false }
    Show-Teil (Get-Teil 'Zusage') $true; Show-Teil (Get-Teil 'Liste') $true; Show-Teil (Get-Teil 'Abbrechen') $true; (Get-Teil 'Abbrechen').IsEnabled = $true; (Get-Teil 'BerichtAnsehen').Content = 'Testbericht ansehen'
    if ($zentral) {
        (Get-Teil 'Titel').Text = 'Server und Worker werden gelesen'; (Get-Teil 'Liste').Children.Clear()
        $danach = @(Get-Leseliste $auftrag.Modus $auftrag | Where-Object { -not $_.Ziel } | ForEach-Object { $_.Titel }) -join ', '
        (Get-Teil 'Danach').Text = "Danach: $danach"; Show-Teil (Get-Teil 'Danach') ([bool]$danach)
    }
    Show-Teil (Get-Teil 'Zielkopf') $zentral; Show-Teil (Get-Teil 'Spaltenkopf') (-not $zentral)
    Show-Teil (Get-Teil 'Auswahl') $false; Show-Teil (Get-Teil 'Geprueft') $false; Show-Teil (Get-Teil 'Starten') $false; Show-Teil (Get-Teil 'KeinInternet') $false
    Show-Teil (Get-Teil 'Untertitel') $true
    (Get-Teil 'SpalteRechts').Text = 'Stand'
    foreach ($z in $script:Zeilen.Values) { Show-Teil $z.Zeile.FindName('Quellen') $false; Show-Teil $z.Zeile.FindName('Stand') $true }
    $script:Laeuft = $true; $script:Fertig = @()
    try { $e = Start-Lesen $auftrag { param($Bereich, $Text, $Ergebnis) Show-Fortschritt $Bereich $Text $Ergebnis; $script:Wunsch } }
    catch { $e = $null; $meldung.Text = "Der Lauf ist gescheitert: $(Get-Grund $_)" }
    if (-not $script:Rest) { $script:Rest = "$(Get-Resthinweis $auftrag.Zielordner)" }
    if ($script:Rest) { $meldung.Text = "$($meldung.Text) $script:Rest".Trim() }
    $script:Laeuft = $false

    Show-Teil (Get-Teil 'Abbrechen') $false; Show-Teil (Get-Teil 'Schliessen') $true; Show-Teil (Get-Teil 'Danach') $false
    if (-not $e -or $e.Abgebrochen) {
        (Get-Teil 'Titel').Text = 'Abgebrochen'
        if ($e.Meldung) { (Get-Teil 'Titel').Text = 'Kein System gelesen'; $meldung.Text = "$($e.Meldung) $($meldung.Text)".Trim() }
        (Get-Teil 'Untertitel').Text = 'Es wurde kein ZIP geschrieben.' + $(if (-not $script:Rest) { ' Es blieben keine Dateien zurück.' })
        return
    }
    $ende = Get-Abschluss $auftrag $e.Bereiche
    (Get-Teil 'Titel').Text = $ende.Titel; (Get-Teil 'Untertitel').Text = $ende.Satz; (Get-Teil 'SpalteRechts').Text = 'Ergebnis'
    if ($zentral) { Show-Zielergebnis $false; Show-Teil (Get-Teil 'Nochmals') (@($script:Ziele | Where-Object { $_.Fehlt }).Count -gt 0) }
    (Get-Teil 'ZipPfad').Text = $e.Zip; (Get-Teil 'Pruefsumme').Text = $e.Sha256; (Get-Teil 'Inhaltssatz').Text = Get-Inhaltssatz $e.Bereiche
    $script:Testbericht = $e.Testbericht; if ($e.Hinweis) { $meldung.Text = $e.Hinweis }
    Show-Teil (Get-Teil 'Zusage') $false; Show-Teil (Get-Teil 'Weitergabe') $true; Show-Teil (Get-Teil 'BerichtAnsehen') ([bool]$e.Testbericht); Show-Teil (Get-Teil 'OrdnerOeffnen') $true
    $defender = @($e.Bereiche | Where-Object { $_.Bereich -eq 'defender' -and $_.Status -eq 'teilweise' })
    if ($defender.Count -and $script:Zeilen['defender'] -and -not (Test-Administrator)) { Show-Teil $script:Zeilen['defender'].Zeile.FindName('AlsAdmin') $true }
}

function Show-Fortschritt([string]$Bereich, [string]$Text, $Ergebnis) {
    if ($Bereich -eq 'ziele') { Show-Zielstand; return }
    if ($script:Ergebniszeilen.Count) { Show-Eigenerstand $Bereich $Text $Ergebnis; return }
    $z = $script:Zeilen[$Bereich]
    if ($Ergebnis) { $script:Fertig += $Ergebnis; Show-Stand $z.Zeile (Get-Zusammenfassung $script:Fertig $Bereich) }
    else {
        Set-Kreis $z.Zeile '#1D2A10' ''
        $z.Zeile.FindName('Kreis').BorderBrush = '#92D93F'
        $s = $z.Zeile.FindName('Status'); $s.Text = $Text; $s.Foreground = '#92D93F'
        (Get-Teil 'Titel').Text = $z.Titel
    }
    if (-not $script:Wunsch) {
        $n = @($script:Fertig | ForEach-Object { $_.Bereich } | Where-Object { $Ergebnis -or $_ -ne $Bereich } | Select-Object -Unique).Count
        (Get-Teil 'Untertitel').Text = "$n von $($script:Zeilen.Count) Bereichen $(if ($n -eq 1) { 'ist' } else { 'sind' }) fertig. Bei Abbruch wird kein ZIP geschrieben."
    }
    Update-Fenster
}

# Die eigenen Bereiche folgen nach den anderen Systemen, in derselben Tabelle
function Show-Eigenerstand([string]$Bereich, [string]$Text, $Ergebnis) {
    $name = $script:Zeilen[$Bereich].Name; $r = @($script:Ergebniszeilen | Where-Object { $_.Name -eq $name })[0]; if (-not $r) { $r = New-Ergebniszeile $name }
    if ($Ergebnis) { $script:Fertig += $Ergebnis; $e = Get-Zusammenfassung $script:Fertig $Bereich; Set-Ergebnis $r $e.Status $e.Text '' }
    else {
        Set-Ergebnis $r 'Liest' $(if ($Text -ne 'Liest') { $Text }) ''; (Get-Teil 'Titel').Text = $script:Zeilen[$Bereich].Titel; Show-Teil (Get-Teil 'Danach') $false
        if (-not $script:Wunsch) { (Get-Teil 'Untertitel').Text = "$(if ($script:Laufauftrag.Systeme.Count) { 'Die anderen Systeme sind' } else { 'Dieser Server ist' }) fertig. Bei Abbruch wird kein ZIP geschrieben." }
    }
    Update-Fenster
}

function Show-Bericht {
    $b = Get-Teil 'Bericht'; $zeigen = "$($b.Visibility)" -ne 'Visible'
    if ($zeigen) { $b.Text = Get-Content -LiteralPath $script:Testbericht -Raw -Encoding UTF8 }
    Show-Teil $b $zeigen; Show-Teil (Get-Teil 'Liste') (-not $zeigen); Show-Teil (Get-Teil 'Zielkopf') (-not $zeigen -and $script:Ergebniszeilen.Count -gt 0); Show-Teil (Get-Teil 'Spaltenkopf') (-not $zeigen -and -not $script:Ergebniszeilen.Count)
    Show-Teil (Get-Teil 'Nochmals') (-not $zeigen -and $script:Ergebniszeilen.Count -and @($script:Ziele | Where-Object { $_.Fehlt }).Count -gt 0)
    (Get-Teil 'BerichtAnsehen').Content = $(if ($zeigen) { 'Ergebnis ansehen' } else { 'Testbericht ansehen' })
}

# =====================================================================
# Start
# =====================================================================

function Open-Zielordner([string]$Ordner) { Start-Process -FilePath 'explorer.exe' -ArgumentList "`"$Ordner`"" }

# Startet den Sammler neu und lässt Windows nach Administratorrechten fragen.
# Die Execution Policy bleibt, wie sie für diesen Aufruf gilt.
function Start-AlsAdministrator([hashtable]$Auftrag) {
    $argumente = '-NoProfile'
    if ("$(Get-ExecutionPolicy -Scope Process)" -eq 'Bypass') { $argumente += ' -ExecutionPolicy Bypass' }
    $argumente += " -File `"$script:Skript`" -Modus $($Auftrag.Modus) -Tage $($Auftrag.Tage)"
    if ($Auftrag.Worker.Count) { $argumente += " -Worker $($Auftrag.Worker -join ',')" }
    $verwaltung = $Auftrag.Modus -eq 'Verwaltungsserver'
    if ($verwaltung -and $Auftrag.Systeme.Count) { $argumente += " -Systeme $(@($Auftrag.Systeme | ForEach-Object { "$(if ($_.Adresse) { $_.Adresse } else { $_.Name })$(if ($_.Bestaetigt) { ":$(if ($_.Rolle -eq 'Worker') { 'Worker' } else { 'Server' })" })" }) -join ',')" }
    if ($verwaltung -and $Auftrag.Dieser) { $argumente += ' -DieserServer' }
    if ($verwaltung -and $Auftrag.DeliveryController) { $argumente += " -DeliveryController $($Auftrag.DeliveryController)" }
    if ($verwaltung -and $Auftrag.Containerfreigabe) { $argumente += " -Containerfreigabe `"$($Auftrag.Containerfreigabe)`"" }
    if ($verwaltung -and $Auftrag.ActiveDirectory -eq $false) { $argumente += ' -OhneActiveDirectory' }
    if ($verwaltung -and $Auftrag.Gruppenrichtlinien) { $argumente += ' -Gruppenrichtlinien' }
    # Ein Rückstrich vor dem Anführungszeichen würde es aufheben
    $argumente += " -Zielordner `"$($Auftrag.Zielordner -replace '(\\+)$', '$1$1')`""
    Start-Process -FilePath 'powershell.exe' -ArgumentList $argumente -Verb RunAs
}

function Start-Sammler([hashtable]$Auftrag, [bool]$OhneFenster) {
    # Mit 32 Bit zeigt Windows eine andere Registry. FSLogix und Programme sähen dann aus wie nicht installiert.
    if ($env:PROCESSOR_ARCHITEW6432) {
        Write-Host 'Diese PowerShell läuft mit 32 Bit und sieht nicht alle Einstellungen. Es wurde nichts gelesen.'
        Write-Host 'Bitte Sammler-starten.cmd verwenden oder eine PowerShell mit 64 Bit öffnen.'
        return
    }
    if (($Auftrag.Systeme.Count -or $Auftrag.SystemeSuchen) -and $Auftrag.Modus -ne 'Verwaltungsserver') { Write-Host 'Andere Systeme liest der Sammler nur im Modus «Verwaltungsserver». Es wurde nichts gelesen.'; return }
    if ($Auftrag.Vorab -and $Auftrag.Modus -ne 'Verwaltungsserver') { Write-Host '«-VorabPruefen» gibt es nur im Modus «Verwaltungsserver». Es wurde nichts gelesen.'; return }
    if ($Auftrag.Dieser -and $Auftrag.Modus -ne 'Verwaltungsserver') { Write-Host '«-DieserServer» gibt es nur im Modus «Verwaltungsserver». Es wurde nichts gelesen.'; return }
    if (-not $OhneFenster) {
        $script:Gezeigt = $false
        try { Show-Fenster $Auftrag; return }
        catch {
            if ($script:Gezeigt) { Write-Host "Das Fenster wurde mit einem Fehler beendet: $(Get-Grund $_)"; return }
            Write-Host "Das Fenster startet nicht: $(Get-Grund $_). Weiter im Textmodus."
        }
    }
    Show-Text $Auftrag
}

# Symbol der App, ICO mit 16, 24, 32 und 48 Bildpunkten, aus installer/symbole
$script:Symbol = @'
AAABAAQAEBAAAAAAIABBAgAARgAAABgYAAAAACAAdgMAAIcCAAAgIAAAAAAgAOkDAAD9BQAAMDAAAAAAIAANBgAA5gkAAIlQTkcNChoKAAAADUlIRFIAAAAQAAAAEAgGAAAAH/P/YQAAAghJREFU
eJylk89LVFEUxz/nvnd5rzeKw7jQhcEMQxHuo1Uh2CZ/UO1ahNCmXVi2iKhWbdqkLqfcRJsE21krN5GL8B8wUmpAAnHhMOL4cHrz7mnxdEZDF+GBA3fxPV+43885ACFQESMNz5fU80WNLwoca+OL
elmnYqQBVA5mqfwr/o+uiBhpqVO5cCUvg9cKkuw7kqbjy/vfJPsOABsahiYGsIHBhobVrzVdX6mrGFHfGLzUweDVAndeXmSvnhDXW3z7uNk2CCKP8akSUd4nl7fMP1+T9ZW6GAM+B5U0XTa806JR
S2jupYgAAs29lN1aAtLRHpY5ahDvtNjdTugrR4w9KqEK6mB0skh/OaKx/Yd4p3XMgMNAbGi0q2A1l7d660lZF9yIjkwW9caDoi64Eb39tKy5vNWuglUbmqNBnpzw6GRR5zaHdW5zWMcelk4l4XNK
qWt/GVU9TdYJ0YaGIPJQB9fvn+fuq0u8m/qOqnJvZhAbeiy92UAMNOO0Tcj3fCFtKUMTA4w/LrG7ndBfjvjw7AefZ6sZxnMZxss3++jutSy+rrL0dgPPlw4FGxiiHp/uXsvWr5jF6SoiIAY+zVTZ
+hnT3WuJenxsYE74QmDI5W2bS5DzMlwH765CNpzL2+MGzpECsrpck/kXa+1VbsZpW9SMUxanq51VXq4poM5lGM90THDGc/4Lb80YfnahYnAAAAAASUVORK5CYIKJUE5HDQoaCgAAAA1JSERSAAAA
GAAAABgIBgAAAOB3PfgAAAM9SURBVHicvZbLbxxFEMZ/1dOz692dtUlsHBJHeZhIMVKICcoFDvwL3OCEIqQIYQE55JATR05RkkN4KoqEeJxy4w/IhQNcIqJYVjDIIGLZcSC2idmdfc505TDtzY5t
LAMyJZU06p76vpqvqroHMisDl4BFIAX0X3rqMS55TAAi4CagCGoCybuRvwU0Rja9j/T2b3psLvuFDuD+Q/br7jyWApcFeCjCXlWkPGTl0IkqLlUARIQkcfx2+y/SROm3wApHTg1irUE12zOBMD9T
o7GWqAiqyqoAagLBpcrEy3u48M1p2nECIthQqC13eP+V72k8ShDJwFWh/JTlg29fojpSIOkqqFKsWC6+eovZ7/5kHdP2Z+VSpR0nPYI0FNpNh7DZBGg3HYU46RGsY/Sb3RQl0nMx2Xd2Ow4xXlVA
DHQ7DlVFjNDLQPqevZkcvoANhSDM5HGpUhmy7D9WQR2I8aQOnhmvUB60mQx9MbIdQdJVaisd6qtd6isd0kQZiCxT108yNhHhUsWlyoHjFaauP0+pakkTpe5jaiudTK4NovRWAisMRJlqqsq+8TJv
fXaC0cNllheaXHntNuqU8zdeZORQieX5JtemZngwF2dSKbTqSa7jcgRb2dhzEee+muTpwyUWZ+ug2dryfJOrb9xh4W59u/DNBP0aisnqsG+8zLtfTDJ8cACA1fstPjpzhwdzDUwgqHsCoRvSNezA
skHykf5R3U4idyDRgeMVzn39AqNHStz/KUYVxiYqPLyXSbT44z+QaGORR4/6Ih8tsbrQ5srrP6AOzt84xcjBEn/ca3Dt7Rl+/7WBeG23LPL6WD97eoh3Pj9Ju5EiwEDVUhq0PFpq8+GZJwUdm4h4
78tJ9uwv0qwltGoJChTLAR+/Oc0vt9Z6R0WuBjYUqsMFor0h0XCBwAqtWsonZ6dZuFvHBIIJhMXZOp+enaZVTwisEPmY6nABG+YnLUegmg1b2lWSrmICIV7rsvRzjBhQp6hTxMDSXEy8lmACycVs
30XqWbyrU0SEsGhyXaMOwoJBxLeo9nueIHfYmUAoVvySP647TbdlmylQLBmKFUvQd1ybIC/Rrl84sMtXJvwPlz7s4m/LY7zhGAcilxvJAAAAAElFTkSuQmCCiVBORw0KGgoAAAANSUhEUgAAACAA
AAAgCAYAAABzenr0AAADsElEQVR4nM2Xu28cVRTGf3f2jtdrZ50QsECAdo2I8w/QU20MCjQ8JCsFZdZxQ0SD7DgUDqRBSBSUscvEiFeBEFXsOk26NLYjEFmJ8FjZ2GvH3p2ZeyjuzG52HrubhzBH
upqZM/ec78x37zlnLoCDlQIwD9wBmoAB5CkNE/q8E2IUQswIm5eBW08RsN+4FWICMALcDl94gFEKyRr9nPexNSGGhJgjAHOhovUfMhBhzSlgHTgVrYlSUChqUCRF4KDhI5LyDngEWxNq76qQEq0U
iEBhTPPxD69x7KSL7wmRXruKvS2Pz9+9zcGu39ZHwI9p62tAx79i9BmX4rNJJyL2fZY8hq3WKX4IfMH3pMtJpO8nj2qbGoBS3aOtoz8DigzbDLvUAEQ6wyrsvaMVXjPcP8rq2/eA1zQ4OdWen+or
Jk6aMqcV2lXk3M7VbxqKz7m8txAlTPS5oLCg78y9SnHcxWsZtBvzodMpSDAgAvvbHkqB74vFcOD4+BCH+wGVagmAlcsb9msBEwjTi5NMzZZp1FvkR3M06i1MYEnSWrG/7aWy8DCRVhHLZeUolIK3
P3qFMzMl/vmjyYkX8ty8do+VhQ0Apq9MMnWh3H63ulTjxy9+QQxIey3Sa0gqAw92/USkX3+ygVJQqdogpmZKtA4MYoQ3Z8ts3bfga8s1blxaT6U7TRIMRCwkZqEQI5y7epozMyV2/mxRGNMobMDH
n8+zeu0e1+fXUU7oNuZ5oCXoFarjKEwgvH/5FJVqiYOGZaowpllbqvHN4iZOzgaatevjkpoF/cQYSbBkTAdxQGygRyHqVthUM4EwfWWSN2bL7PzVYmTMmj/Y9Tn74QTusMPKwoZdAjXYEmQWom4F
CGGqXSizfb/JyRfz/PzVb4gR3ro4wdbvTSrnSyA2RQeVRACpaQicvTjB1Gwn1W4u1fh2cRMAd9ihct5mR6VaQgR++vJXWwFN7zRsb8LUlhovRHsBxfEh1pZrXJ9f7ypE5z47TaVaolFvMTyaY+fv
lq0D2EKU1cpTGYhaqucJTjj5cC8gfyzH6nKNG2GqiREkZCmi/fUPXuJwL2D0hItSYATcHq08NQuilhp4navOOzTqHt99uknEqUQ/WOFu+/7qXRp1D513umx9TzLbcWoAiXYcXo0vuENOhN+R8N7N
OxhfumzirTkuA7Xj9jPZbbU9jwzbDLvUAKJ2DJ3N2aulPomtBvyHA+lqx7H/uqyW+gS2/pH/lsMRH0zgf3A0gyM+nB7p8fxfj7DtO7cUtFcAAAAASUVORK5CYIKJUE5HDQoaCgAAAA1JSERSAAAA
MAAAADAIBgAAAFcC+YcAAAXUSURBVHic7ZrfbxVFFMc/Z3bvpa20GmgltoQEDQEa3/WhBWPkFYkmRgsp1gd9EmkIMYGYmBCNCZD6bCI1GBEIhsgzD9hojX8ALUQNiUEaKDRSCqX7Y8aHnd1ue3f3
3uutlhq+yTS3d/fOfr87Z77n7MzCPJzU513AOeA6EABmmVpgOZyznLK4LvjieeDiMhKu1i5ajgtExB92ANP2xNA2/QiQ1ik+xnLcsVjEVuCePcF/BEjntZjbPcsZAAVcWgHkF4u4BCgBdgLf26FS
pCBKUAqMAYR8GNChKTihEsqRqn2KgNZgdEXfMddXXWCAeXUL+9CGUNfFq2bUK3gRYr4DAtwAnrFfCIAoMBo2vfAU3dvWMPcgRFT27VIK5mY1P5y8jv+wNrWlJsX2/vWsalbonJ8YbVjV4jA2MsWv
v/yVcEoJEGDCBdbZLxOGogSjDVu3reGtTzYzPenhuJUCjAG3JEzf9vj57A38hxoRG3IZiI+VmxQ7D2ykrb1M4Bsk496EgaGto8ypw1etAEmHUvyLdS6L4j4N70HI9KTHzG0PVSBgZsrPJZ0FY2Bm
ykcgV4AOTMKhAMotOipKcFxB2ZZFRLkSTcg6oRzbr52sWXBcyQ3dpJ+6r/yI4bEASOWJGiOpaKLXi4YFxBNZByZJPnmIjwW+wSnJkoioKsCY/CYCoa9pXVvizSObk/OzRIiAsUP0xsebaF1bIvTn
bTevVUNVF3JLglOSJA/E0WJMRF6UMPcgpHd3JyKG4cHxKJpSYSI2vIw29B/dwva965m54yXe7pSUFTgfhaFEI1vNhQoFeLMh07c9Zqb8eauUSIVyhLaOEnP3oyw9PenR09cFCMODYwiCyLyCNPk4
MRptWPWEw/Rtn9A3iCIpaOJSw5stzAMxnWyUmhTlZmdBMRWFR+Thrx96jt49XQmhOHv+eOoGw/vHECVRQRZWko/P/en0Dc4d+Y3Qj8qbdNiIErzZsLBEKRRQDSLw9tBWevryRQD0H9vC9v5K8qNn
Jzixbyyr2qwZhSFEUcVrg3x4/zgg9PR1JgSnJz1693TizYbo0PDS3vXcvZUi327Jv3856krl+6pJ/uRSbGwEQDAYBoa6F4jQoaGp1UWA2ZkApSrvfEy6ETttSMC8CFucD3XTuycSoazDGECpSFBb
R5nRMxN8ue9yctVGc0HDAiC2yYjw7s8207u7i7mZILHAyG1cRs9O8PXB8ST8/pNEViviuaIDkzlvYjdaqhIiRsMC4ruvtaH/2BZ2vLeBWXv3tTZobRAlzM4EvPzOegY+78ZYFUVlR61oSEA6dPqP
Wqu85SUx37zapXm1iw4NSgl3b3n09HUyMNRt41YaFlEsQCKSmU1JZoZVsVU+HSWpkW/+pK2jTBiYxGITEfFI2ISX1apVuMV5wBTMcHvxvAw7enqCkwevAFBuciryRE9fJ2D4anD830tkhaWEI+z6
8NlK8qkkFbtQnJErRXRhNHz36e/2GXiJSgnlRvX9K+9uYOeBjfnFXHspWXKpTFKkus5OdkkxN+lHxVuKjQ4Nq9eUuHD8Ghe/+CPhVNcIlJsd2trLAJnldEze6DT5yiQlElnr8OAYYOjp60rK6bn7
IS1PupXltB3NcnPFSnrtAow2BL4h9LP9Oya/qsVh9MwEJz7IzrDxQ44Aw/vHMUZ48bV1C0ZvMXQQXbva/Khqo7kuZOsvp6S4N+Vz6tAVjM5/3k0/qZ3+6Cr37vg4JTUvLs+FqmBJElngGWurxbVN
/PCvXMld0KoXS1JKJERqcUO7LLsU5OHxutDyo6oLhYHJ9F+IYlrLP1vr12HUrw7yF3fDoLoLuWTszMQotzi0dSzMA4sFuCWJ/LuOmBaB1WtKtNawvF5uKcwD2gVusmiDI1Y9PjLFt4ev1rTB4dl0
X9WFAO+h5sLxazVtcIyPTCX/pw9brjcBzhONwnJuaNfbAsv5vLDCN/lghW+zxopW9Eb3/+JVgxX9ssdiEbCCXrf5G03aAfbbb2nmAAAAAElFTkSuQmCC
'@

# fleXunite-Logo, PNG
$script:Logo = @'
iVBORw0KGgoAAAANSUhEUgAAAQQAAAA1CAMAAACQh2WEAAAAwFBMVEUAAAD///////+R2D7///////////+Y40GV3kD///////////+O1Tx//39/vz9//z6R2D6R2D+q/1X//wCP1T2S
2UKqqlWU2kKS2EF/fwBVqlWT2kCW4TyR1z5/1Cp//wCK1jZmzDOVyjSS2D6/vz8A/wCS2ECT2kB/f39/1FV//1WZmTOPzzqZzGaW0kuZ4UWq1FWh70ai8UUAAAAAAAAAAAAAAAAAAAAA
AAAAAAAAAAAAAAAAAAAAAAAAAAAAAABRBstCAAAAQHRSTlMA/QT9ailL/fjQsZIzAgQEy7EDAUQ4A0ZuAgOaEXIGAhEFBowEAbLPAgYGBTAFEUYG//8AAAAAAAAAAAAAAAAAzSHT0AAA
Ba1JREFUeNrtmtti2ygQhjEWkgWxnTb2JmnXyTbZds/H93+4FYjDAAMGS7bbbecqUmT49WmAmQFCrmC33VLbavk9uSNfpX2D8HlDoMD8O4UNrJ09XhBCpcp8U988YUBAmTNFhNqLIkAv
N8b2+5uLQaBA5mQETb8AxqRnUH3RlEBYk5uVsWX3hnyXeXReCI3TPHFU8cViMoSltSyEtecJP5wDwinThGvoAhB+IzvL4FwQThtW/cUgbMluGC/OzgCBkrZR1la1wxaXgmAZdKOdB4L+
pn2FbwAIvbZzQdjI6VMNg1tlP91Oh9DGEPgUCC341TQIzyiEH8m+UwxWO/I419refLYQyAs6FrQfDAyeZwtw2DgBNPTSEOLVx4Ow6m4Gz88x+DApqDn2wDEIoXy1nloIIHlIQdDrb7gO
exCW3SqmMDCwY2EbJSxYEhOt+a7vxOP6LwMBCRcS8uUtO6zIEU8wyiKiA4TOzPgohQ3G4BQfoMdTHesJCRcI5Y/jSb+uaNz4QiFID2kFlwsIFy0F7QwQzIS/XCEUcD8gVHfoIh13bxzk
ds2Xisa+h67di3hzAm2VmSVyvIJth/LH+wvU8CVS3hPwMcGwITpGAj4FOx90u2GNyM1G/j275nM/v+mZ9Qu4OjTYywjz6NB0KH/8iBUQKNKJACnm3WjG7yEF4wfdMGNuyUkQSJDfaFV+
nIBCaOwIiv6tva0cwjCTiPhJHifa24jCB+0H4Rip8oQwtB9/UuAJo/7hhZLyKyBgjchmKE2shfKdnzabzZO9/t2fLSsgiLhzvYiVQsjIL4YAe+CDRUMOiQyl90tzTLbkRAh9YqyXzgnw
f30oX0gzt7jQFq8OAzAwkKRYMwdjOaz1/+Xh/rA7oOtFHQQlr2lZC2ZHtR54ENgo376gMtVORj4tjhOcNzETcVA3Z6WjQxU5JBhUQtCZsZuZ2ghCMk7Iyi+NGN1VS0z0ZtUylIJfN8AY
1EFoTTxo3lELgxBSEeMR+YW5g12Jehg58UyGJSmAbCKaD2ohcBetMDCcy7JIXL4w8oshmF/A7YkmPR4khQdXR+seyC9kEgRmFyEKx2EpBEx+a8dDEQRqxXglK5bL1rZrD8LzZhoECp7g
1RBoVn4hBHth0wtpIhKY8YRpEDjix8UQjsgvhsAWGcMhzOoJM0FA7YwQfiUHzxOergmBXQeCjBT81WHz1UGQDLogTpB5hLS7LxWCvaCYJWvrSy9ivP6c0KTUl0HoQWRx1GzUvHw9PBxe
x9xh+V7Z6/s9+flqEKZUm62YJusASC1N1Zo6l0d03b/35G3YcwOW9HZ2CAXyqyJGAfd+ma3/JWuqch74W1Mw08PeQaBRPu5Sg1khZOXX5g4LR9ATk60rv8CdaB9C73KdcA6bFUJWfikE
G3gKtxMQ+PKjMltjlDXVra0vvOkQCMTLCLWL8vkgIFkkKr90B8p1ZucWlqiqIPXEd+tPCQgirBbwxYyegGxZxvJpOQRXmulbJmsQVr7Styb7W21IHeld0hMYrBu1rQgqqZMgqDIg50Fl
iauqCZRfvhfphlVY8lMOB3agkDpSCoJL75C2p0Pwaoxp+RUbsolyrf5RvBcJayhpCJ42/TaTITTl1WbzzqUQ8Gb0b/xd6bCOlISAaGN0KgRK8W2ajPzyrXnks3HTdXg+4Q/iQ/iUghCc
nOtZbcQYnVQJdbqPmJZfcT5BbpbC4cTdxmj+pMrgCf901u4BBHWG0t8XK4bQp6rNw+vyeC9SPi0S8t1mbutng5RFd8G2bi8aBo5M5M8sfST7v+6t/emdU1K7zapJvVHsq2Hh1rL8aO4e
Lp469Yld6UE+LTnxkTnjYQ9NnHCYM3HugBacO5h8VDspP30EFL0LD4VUnF5bv3X2ETlSC1tMnlRBhdG8eOynsfwTDwKffKy37tud5zj7mTqbDOH/YF8yhP8A8E5d+O+eeggAAAAASUVO
RK5CYII=
'@

$script:Skript = $PSCommandPath
# Mit «.» geladen startet nichts. So laden die Tests das Skript.
if ($Modus -eq 'Ziel') { Read-Ziel $Tage $Vermutung $Bereiche }
elseif ($Modus -eq 'Vorab') { Read-Vorabziel $Vermutung }
elseif ($Geplant) { exit (Start-Geplant $PSScriptRoot) }
elseif ($MyInvocation.InvocationName -ne '.') {
    if (-not $Modus -and ($Systeme -or $SystemeSuchen -or $DieserServer)) { $Modus = 'Verwaltungsserver' }
    $auftrag = @{ Modus = $Modus; Systeme = @(Get-Startsysteme $Systeme); SystemeSuchen = [bool]$SystemeSuchen; Dieser = [bool]$DieserServer; Tage = $Tage; Worker = @(Get-Workerliste $Worker); Zielordner = $Zielordner
        DeliveryController = Get-Angabe $DeliveryController; Containerfreigabe = Get-Angabe $Containerfreigabe
        ActiveDirectory = $(if ($OhneActiveDirectory) { $false }); Gruppenrichtlinien = $(if ($Gruppenrichtlinien) { $true }); Vorab = [bool]$VorabPruefen }
    Start-Sammler (Get-MitKontrolle $auftrag $PSScriptRoot $OhneAuftrag) $Textmodus
}
