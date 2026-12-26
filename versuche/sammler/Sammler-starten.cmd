@echo off
rem Startet den Wegwerf-Versuch des Sammlers (liest nur).
rem Muss im gleichen Ordner liegen wie Sammler-Versuch.ps1.
rem Aendert keine Execution Policy und fordert keine Administratorrechte an.
setlocal
title Assessment Assistent - Sammler (Versuch)

set "SKRIPT=%~dp0Sammler-Versuch.ps1"
if not exist "%SKRIPT%" (
    echo Sammler-Versuch.ps1 fehlt. Beide Dateien in den gleichen Ordner legen.
    echo Aus einem ZIP zuerst entpacken.
    goto ende
)

rem Immer Windows PowerShell 5.1 mit 64 Bit verwenden
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if exist "%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe" set "PS=%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe"

set "ADMIN=nein"
whoami /groups | findstr /c:"S-1-16-12288" /c:"S-1-16-16384" >nul && set "ADMIN=ja"

echo Assessment Assistent, Sammler (Versuch)
echo Als Administrator gestartet: %ADMIN%
echo.
echo   1  Worker
echo   2  Verwaltungsserver
echo   3  Abbrechen
echo.
choice /c 123 /n /m "Auswahl (1, 2 oder 3): "
if errorlevel 3 goto ende
if errorlevel 2 goto verwaltung
if errorlevel 1 goto worker
goto ende

:worker
set "MODUS=Worker"
goto start

:verwaltung
set "MODUS=Verwaltungsserver"

:start
echo.
"%PS%" -NoProfile -File "%SKRIPT%" -Modus %MODUS%
if errorlevel 1 (
    echo.
    echo Das Skript wurde blockiert oder mit einem Fehler beendet.
    echo Bitte nur die Art der Blockade notieren, nichts umgehen.
)

:ende
echo.
pause
endlocal
