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

$stand = Get-Pruefstand
Write-Host "`n$($stand.Anzahl) Prüfungen, $($stand.Fehler) Fehler"
if ($stand.Fehler) { exit 1 }
