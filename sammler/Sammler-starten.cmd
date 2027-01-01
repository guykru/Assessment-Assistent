@echo off
rem Startet den Sammler. Er liest nur, aendert nichts und uebertraegt keine gesammelten Daten.
rem Ausnahme: seine eigene geplante Aufgabe, nur auf Klick im Fenster. Siehe LIESMICH.txt.
rem Muss im gleichen Ordner liegen wie Sammler.ps1. Fordert keine Administratorrechte an.
rem Die Startart gilt nur fuer diesen einen Aufruf. Am System wird nichts geaendert.
rem Vorgaben per Gruppenrichtlinie, AppLocker und WDAC gelten weiterhin.
setlocal
title fleXunite Sammler

set "SKRIPT=%~dp0Sammler.ps1"
if not exist "%SKRIPT%" (
    echo Sammler.ps1 fehlt. Bitte das ZIP zuerst ganz entpacken.
    goto ende
)

rem Immer Windows PowerShell 5.1 mit 64 Bit verwenden
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if exist "%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe" set "PS=%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe"

echo Das Fenster des Sammlers oeffnet sich. Dieses Fenster bitte offen lassen.
"%PS%" -NoProfile -ExecutionPolicy Bypass -File "%SKRIPT%" %*
if errorlevel 1 (
    echo.
    echo Das Skript wurde blockiert oder mit einem Fehler beendet.
    echo Bitte die Art der Blockade notieren: Gruppenrichtlinie, AppLocker oder WDAC.
)

:ende
echo.
pause
endlocal
