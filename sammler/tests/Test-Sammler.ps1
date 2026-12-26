# Tests zum Sammler. Alle Namen, SIDs und Werte sind erfunden.
# Start: pwsh -NoProfile -File Test-Sammler.ps1   (unter Windows auch mit powershell.exe)
# Die Befehle von Windows sind durch Attrappen ersetzt. Das ersetzt keinen Lauf auf einem echten System.
param([switch]$Eingeschraenkt)

$ErrorActionPreference = 'Stop'
$skript = Join-Path (Split-Path $PSScriptRoot -Parent) 'Sammler.ps1'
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
    Ohne 'BOM und CRLF' (Get-Schreibweise $skript)
    Ohne 'Erlaubnisliste enthält nichts Überflüssiges' (Get-Unbenutzt $q $liste)
    Pruefe 'Erlaubnisliste ohne Netz, Dateizugriff und Codeausführung' (-not (($liste.Typen + $liste.Methoden + $liste.Lesend + $liste.Hilfen + $liste.NurIn.Keys) -match 'System\.Net|IO\.File|Invoke-(Expression|WebRequest|RestMethod|Command)|WebClient|Registry'))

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
Pruefe "Geladen mit «.» startet nichts ($($ExecutionContext.SessionState.LanguageMode))" ($script:Version -match '^\d+\.\d+$')

# --- Bereinigen ---
Pruefe 'Pfad: Benutzer ersetzt' ((Get-Bereinigt 'C:\Users\erika.muster\AppData\x.dll') -eq 'C:\Users\[Benutzer]\AppData\x.dll')
Pruefe 'Pfad: Public und Platzhalter bleiben' ((Get-Bereinigt 'C:\Users\Public\x;C:\Users\*\y;C:\Users\%username%\z') -eq 'C:\Users\Public\x;C:\Users\*\y;C:\Users\%username%\z')
Pruefe 'Pfad: eigener Benutzername auch ausserhalb von C:\Users' ((Get-Bereinigt 'D:\Profile\Erika.Muster\x') -eq 'D:\Profile\[Benutzer]\x')
$env:USERNAME = 'Administrator'
Pruefe 'Eingebaute Kontonamen bleiben stehen' ((Get-Bereinigt 'Must be an Administrator') -eq 'Must be an Administrator')
$env:USERNAME = 'erika.muster'
Pruefe 'SID: gleiche Person, gleiche Nummer' ((Get-Bereinigt 'S-1-5-21-1-2-3-1105 S-1-5-21-1-2-3-1105 S-1-5-21-1-2-3-1106') -eq 'Konto-1 Konto-1 Konto-2')
Pruefe 'SID: Entra ID wird zur Nummer' ((Get-Bereinigt 'S-1-12-1-11-22-33-44') -eq 'Konto-3')
Pruefe 'SID: eingebaute Gruppe bleibt erkennbar' ((Get-Bereinigt 'S-1-5-21-1-2-3-512') -eq 'S-1-5-21-Domaene-512')
Pruefe 'Mailadresse' ((Get-Bereinigt 'an erika@muster.example gesendet') -eq 'an [Adresse] gesendet')
$t = Get-Bereinigt 'type=azure,connectionString="DefaultEndpointsProtocol=https;AccountKey=GEHEIM/abc==;x"'
Pruefe 'Speicherschlüssel in der Verbindungszeichenfolge' ($t -notmatch 'GEHEIM|abc' -and $t -match '^type=azure')
Pruefe 'Speicherschlüssel allein' ((Get-Bereinigt 'AccountKey=GEHEIM==;SharedAccessSignature=sv=1&sig=GEHEIM2') -notmatch 'GEHEIM')
Pruefe 'Dateiname ohne Pfad' ((Get-Dateiname 'C:\Users\erika.muster\beispiel.dll') -eq 'beispiel.dll' -and (Get-Dateiname $null) -eq '')

$xml = Get-GpoBereinigt '<?xml version="1.0" encoding="utf-16"?><GPO xmlns="urn:a" xmlns:t="urn:t"><Owner><t:SID>S-1-5-21-1-2-3-1105</t:SID><t:Name xmlns="urn:z">GEHEIMDOM\hans.beispiel</t:Name></Owner><G><t:SID>S-1-5-21-1-2-3-512</t:SID><t:Name>GEHEIMDOM\Domain Admins</t:Name></G><Properties cpassword="GEHEIMPW" userName="hans.beispiel"/><FilterUser bool="AND" name="GEHEIMDOM\hans.beispiel" sid="S-1-5-21-1-2-3-1106"/><Members><Member name="GEHEIMDOM\hans.beispiel" action="ADD" sid=""/></Members><Task><Author>GEHEIMDOM\hans.beispiel</Author><UserId>GEHEIMDOM\hans.beispiel</UserId></Task><Task><UserId>NT AUTHORITY\System</UserId></Task><Pfad>D:\erika.muster\x</Pfad><Q210:Value xmlns:Q210="urn:q">1</Q210:Value></GPO>'
Pruefe 'GPO: keine Kennwörter, Namen und Mitglieder' ($xml -notmatch 'GEHEIMPW|hans|erika|-1105|-1106')
Pruefe 'GPO: Gruppen und Systemkonten bleiben' ($xml -match 'Domain Admins' -and $xml -match 'NT AUTHORITY\\System')
Pruefe 'GPO: gültiges XML, als UTF-8 ausgewiesen' (([xml]$xml).GPO -and $xml -match 'encoding="utf-8"')
$env:USERNAME = 'Owner'
Pruefe 'GPO: Benutzername gleich einem Elementnamen zerstört das XML nicht' (([xml](Get-GpoBereinigt '<GPO><Owner Owner="1">x \Owner</Owner></GPO>')).GPO.Owner.Owner -eq '1')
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
function Json($Wert) { ConvertTo-Json $Wert -Depth 8 -Compress }
Set-Lage; $d = Read-Defender
Pruefe 'Defender: gelesen, ohne ComputerID und Benutzernamen' ($d.Status -eq 'gelesen' -and $d.Anzahl -eq 5 -and (Json $d.Daten) -notmatch 'GEHEIM|erika|CimClass')
Pruefe 'Defender: Ausschluss bleibt Liste' ((Json $d.Daten) -match '"ExclusionPath":\["C:\\\\Users\\\\\[Benutzer\]')
Set-Lage @{ Admin = $false }; $d = Read-Defender
Pruefe 'Defender ohne Administrator: teilweise, Ausschlüsse nicht lesbar' ($d.Status -eq 'teilweise' -and @($d.NichtLesbar) -contains 'Einstellungen/ExclusionPath' -and $d.Grund -match '^Ausschlüsse fehlen')
Pruefe 'Defender ohne Administrator: Platzhalter steht nicht in den Daten' ((Json $d.Daten) -notmatch 'N/A|ExclusionPath' -and (Json $d.Daten) -match 'DisableRealtimeMonitoring')
Set-Lage @{ ZustandAus = $true }; $d = Read-Defender
Pruefe 'Defender: nur der Zustand fehlt' ($d.Status -eq 'teilweise' -and @($d.NichtLesbar) -contains 'Zustand' -and $d.Daten.Einstellungen)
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
Set-Lage @{ EntraUnlesbar = $true; OfficeFehlt = $true }; $v = Read-Version
Pruefe 'Version: Entra ID nicht lesbar heisst null, nicht «nein»' ($null -eq $v.Daten.Geraet.InEntra -and $v.Status -eq 'teilweise' -and @($v.NichtLesbar) -contains 'Geraet/InEntra')
Pruefe 'Version: ohne Office ein leeres Objekt' ((Json $v.Daten) -match '"Office":\{\}')
Set-Lage

$stand = Get-Pruefstand
Write-Host "`n$($stand.Anzahl) Prüfungen, $($stand.Fehler) Fehler"
if ($stand.Fehler) { exit 1 }
