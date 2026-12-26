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
# Start
# =====================================================================

function Start-Sammler {
    Write-Host "Assessment Assistent, Sammler $script:Version"
}

# Mit «.» geladen startet nichts. So laden die Tests das Skript.
if ($MyInvocation.InvocationName -ne '.') { Start-Sammler }
