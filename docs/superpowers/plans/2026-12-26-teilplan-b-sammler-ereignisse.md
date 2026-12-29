# Teilplan B: Sammler und Ereignisse (Etappen 4 und 5)

> **Nachtrag 28.12.2026:** Die Startanleitung ist nicht mehr Teil des Repositorys. Massgebend sind die Regeln in `regeln/ereignisse/`.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ein Sammler, den der Kunde selbst startet, liefert Einstellungen und Ereignisse als ZIP, und die App zeigt daraus auffällige Ereignisse, auf Klick mit KI-Hinweis zu Ereignissen ohne geprüfte Regel.

**Architecture:** `sammler/Sammler.ps1` ist eine einzige lesbare Datei. Lesen, Bereinigen und Schreiben sind getrennte Funktionen, Fenster und Textmodus rufen denselben Ablauf auf. Die App wertet Ereignisse mit einer zweiten Regelart im bestehenden Regelordner aus. Der KI-Dienst ist ein eigener, austauschbarer Baustein ausserhalb des Vergleichs.

**Tech Stack:** Windows PowerShell 5.1, WPF, .NET 10, SQLite, offizielles SDK `Anthropic` 13.25.0, PowerShell 7.6.11 als Testlaufzeit unter Linux

**Spec:** `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`, Abschnitte 6, 8, 9, 13, 14 und 21. Liste der Ereignisse: `docs/Assessment-Assistent-Startanleitung.md`, Teil E

**Mockups:** `docs/mockups/sammler-gui/` (freigegeben), dazu neu `docs/mockups/app/`: `sammler-bereitstellen.png`, `ereignisse.png`, `ki-hinweis.png`, `einstellungen-ereignisse-ki.png`

**Lieferung:** zwei Pull Requests. Tasks 1 bis 8 sind Etappe 4, Tasks 9 bis 14 Etappe 5.

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.» Er schreibt nur in den gewählten Zielordner. In den Modi dieses Plans gibt es keine Verbindung ins Internet
- Eine `.ps1`-Datei, lauffähig mit Windows PowerShell 5.1, UTF-8 mit BOM, CRLF, ohne Zusatzmodule aus dem Internet
- «Der Vergleich ist reine Logik ohne KI.» Gleiche Eingabe, gleicher Regelstand und gleiche Einstellungen ergeben das gleiche Ergebnis
- «Jede Regel braucht eine öffentliche Herstellerquelle und ein Prüfdatum.»
- Eigene Schwellenwerte heissen überall «Erfahrungswert fleXunite»
- Aus Ereignissen gelangen keine Meldungstexte, Benutzernamen und Dokumentnamen ins ZIP. Das Protokoll «Microsoft Office Alerts» wird nicht gelesen
- Die App schreibt «auffällig in Verbindung mit», nie «verursacht durch»
- An den KI-Dienst gehen nur Quelle und ID, nur auf Klick. Jeder Hinweis trägt «KI-Vermutung, nicht geprüft»
- Der KI-Schlüssel steht nie in Repository, Datenbank, Akte, Export, Protokoll, Fehlermeldung oder Befehlszeile
- Nur erfundene Daten. Deutsch mit Schweizer Rechtschreibung, die Oberfläche nutzt «Sie»

## Entscheide in diesem Plan (Annahmen, gelten mit der Freigabe als bestätigt)

| Punkt | Entscheid | Grund |
|---|---|---|
| Umfang der Ereignisse | Feste Liste aus Teil E mit Einzelheiten. Dazu alle übrigen Warnungen und Fehler aus denselben vier Protokollen, aber nur Quelle, ID, Stufe und Anzahl | Guy will auch Ereignisse ohne Regel sehen. Die Leseliste im Fenster nennt diesen Zusatz |
| Weitere Worker | Nur Ereignisse, mit `Get-WinEvent -ComputerName` im Netz des Kunden | Steht im freigegebenen Mockup. Nicht erreichbar heisst «nicht gelesen» |
| Textmodus | Parameter `-Textmodus`. Startet das Fenster nicht, wechselt der Sammler von selbst | Vorschlag aus Konzept Abschnitt 6 |
| Abbruch | Wirkt nach dem laufenden Leseschritt. Der eigene Arbeitsordner wird entfernt, es entsteht kein ZIP | Ein einzelner Thread bleibt für den Kunden lesbar |
| Startdatei | `Sammler-starten.cmd` umgeht die Execution Policy nur für diesen Aufruf. Beim Paket «Kunde signiert selbst» fehlt die Umgehung | Entscheid Guy vom 26.12.2026 für den Versuch, hier übernommen. Vorgaben per Gruppenrichtlinie, AppLocker und WDAC gelten weiter |
| Schwelle | Ab 3 Workern oder 10-mal. Ausnahme «ab 1» für Defender-Ausfälle, Schadsoftware, Bluescreen und beschädigte Dateisysteme oder Profile | Bei diesen Ereignissen genügt ein einzelnes. Auch «ab 1» trägt «Erfahrungswert fleXunite» |
| Kurzer Zeitraum | Ohne Treffer bleibt das Ergebnis «erfüllt», mit dem Vermerk «gelesen 9 von 14 Tagen» | Konzept Abschnitt 9: hinweisen, nicht hochrechnen |
| FSLogix-ID 26 | Noch keine Regel. Der bekannte harmlose Text wird ausgefiltert, der Rest steht unter «Ohne geprüfte Regel» | Für die übrigen Texte fehlt die Herstellerquelle |
| Quellennamen an die KI | Quellen ausserhalb von Windows, Office und Citrix brauchen eine Bestätigung. Kommt der Name des Kunden oder eines Systems vor, wird nichts gesendet | Offener Punkt aus Konzept Abschnitt 21 |
| Zustimmung des Kunden | Einmal pro Akte bestätigen, jederzeit widerrufbar | Konzept Abschnitt 21 |

## Geklärte Ereignis-IDs (Quellen am 26.12.2026 gelesen)

| ID | Ergebnis | Quelle |
|---|---|---|
| 6008, 1001 (WER-SystemErrorReporting) | belegt | [Microsoft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/performance/troubleshoot-unexpected-reboots-system-event-logs) |
| 153, 55 | belegt | [Microsoft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/backup-and-storage/troubleshoot-data-corruption-and-disk-errors) |
| 1542 | belegt | [Microsoft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/user-profiles-and-logon/desktop-location-unavailable) |
| 1530 | belegt. Microsoft nennt das Verhalten vorgesehen und rät, das genannte Programm zu untersuchen | [Microsoft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/user-profiles-and-logon/event-1530-application-log) |
| 1002 (Application Hang) | **offen**, nur Forenbeiträge gefunden. Keine Regel, erscheint unter «Ohne geprüfte Regel» | – |

## Was Guy tun muss

1. Erledigt: Anbieter und Modell für die KI-Hinweise: Anthropic, Claude Opus 5.6 (bestätigt, Guy, 26.12.2026)
2. **Vor der Abnahme von Etappe 4:** Zahlung bei [GitHub](https://github.com/settings/billing) klären. Erst dann läuft der Sammler auf einem echten Windows
3. **Vor dem ersten KI-Hinweis:** Konto bei Anthropic und Schlüssel erstellen, in der App eintragen
4. **Vor dem ersten Lauf beim Kunden:** schriftliche Erlaubnis, Wortlaut des Urheberhinweises
5. **Fachlich prüfen:** die Regeln aus Task 11

## Was offen bleibt

- Fenster, Defender-Befehle, echte Ereignistexte und Rechte sind ohne Windows nicht prüfbar. Die Tests hier nutzen Attrappen
- FSLogix, Citrix VDA, Domäne und Constrained Language Mode zeigt erst der Test beim Kunden
- Nicht in diesem Plan: Abfragen an Active Directory (Etappe 9), Entra ID (Etappe 10), Regeln zu Defender und FSLogix (Regelrecherche), Kachel «Stabilität» in der Kundenakte und Übernahme in den Bericht (Etappe 6), Ladezeiten der Add-ins (Outlook 45 wird gelesen, aber nicht bewertet)

## Review Focus

- Ein Worker liefert nur Ereignisse, weil er aus der Ferne gelesen wurde: Regeln zu Defender und FSLogix dürfen deshalb nicht auf «nicht prüfbar» kippen (Task 6)
- Fehlende Rechte sehen bei Windows teils aus wie «keine Ereignisse»: Das muss «nicht gelesen» ergeben, nicht «erfüllt» (Task 4)
- Dasselbe Problem schreibt mehrere Ereignisse, etwa 41 und 6008 oder 1000 und 1026: nicht doppelt zählen (Task 10)
- Ein Protokoll hat Zehntausende Einträge: Der Sammler bleibt bedienbar und meldet «teilweise» (Task 4)
- Ein Benutzername steckt in einem Pfad, Modulnamen oder Dienstnamen: Er darf nicht ins ZIP und nicht an die KI (Tasks 2 und 13)

---

# Etappe 4: Sammler

### Task 1: Gerüst und Nachweis «liest nur»

**Files:**
- Create: `sammler/Sammler.ps1`, `sammler/tests/Test-Sammler.ps1`, `sammler/tests/Attrappen.psm1`, `sammler/tests/Befehle.psd1`, `.gitattributes`, `tests/sammler.sh`
- Modify: `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md` (Entscheide oben als «bestätigt» nachtragen)

**Interfaces:**
- Produces: `param([ValidateSet('Worker','Verwaltungsserver')][string]$Modus, [ValidateRange(1,30)][int]$Tage = 14, [string[]]$Worker, [string]$Zielordner = $PSScriptRoot, [switch]$Textmodus)`. Mit `.` geladen startet nichts, so laden die Tests das Skript
- `tests/sammler.sh` installiert PowerShell 7.6.11 als dotnet-Tool in einen temporären Ordner und startet `Test-Sammler.ps1`, danach nochmals mit `-Eingeschraenkt` (Constrained Language Mode). Version 7.7.1 liess sich so nicht installieren
- `.gitattributes`: `sammler/*.ps1` und `*.cmd` mit `text eol=crlf`

- [ ] **Step 1: Failing tests schreiben.** Der Test zerlegt das Skript mit `[System.Management.Automation.Language.Parser]` und prüft:

| Test | Erwartung |
|---|---|
| `Nur erlaubte Befehle` | Jeder `CommandAst` steht in `Befehle.psd1` oder ist eine Funktion des Skripts. Unbekannt oder berechnet (`& $x`) ist ein Fehler, ausser `& $Aktion` in `Invoke-Bereich` |
| `Schreibende Befehle nur beim Ausgeben` | `Set-Content`, `New-Item`, `Remove-Item`, `Compress-Archive` nur in `Write-Json`, `New-Arbeitsordner`, `Remove-Arbeitsordner`, `Write-Paket` |
| `Start-Process nur zweimal` | nur in `Start-AlsAdministrator` und `Open-Zielordner` |
| `Kein .NET-Aufruf ausserhalb der Liste` | Typen nur aus der Liste in `Befehle.psd1`. `System.Net`, `System.IO.File`, `Invoke-Expression`, `Invoke-WebRequest`, `Invoke-Command` fehlen dort |
| `Syntax von 5.1` | kein `??`, `?.`, `&&`, ternärer Operator oder `ForEach-Object -Parallel` |
| `BOM und CRLF` | die ersten drei Bytes sind EF BB BF, kein einzelnes LF |
| `Gegenprobe` | Ein Beispieltext mit `Set-ItemProperty`, `[IO.File]::Delete` und `& $x` fällt in jeder Prüfung durch |

- [ ] **Step 2: Rot sehen.** Run: `bash tests/sammler.sh` · Expected: Fehler, weil `Sammler.ps1` fehlt
- [ ] **Step 3: Gerüst schreiben.** Kopf mit Zweck, Parametern und «Liest nur», leere Funktion `Start-Sammler`. Der Urheberhinweis bleibt als «offen» markiert
- [ ] **Step 4: Grün sehen.** Run: `bash tests/sammler.sh` · Expected: `0 Fehler`, zweimal
- [ ] **Step 5: Commit** `Sammler: Gerüst und Nachweis, dass er nur liest`

### Task 2: Bereinigen und Gründe

**Files:** Modify: `sammler/Sammler.ps1` · Test: `sammler/tests/Test-Sammler.ps1`

**Interfaces:**
- Produces: `Get-Bereinigt([string]$Text) : string`, `Get-Dateiname($Wert) : string`, `Get-GpoBereinigt([string]$Xml) : string`, `Get-Einfach($Wert)`, `Get-Eigenschaften($Objekt, [string[]]$Ohne)`, `Get-Grund($Fehler) : string`. `Get-Grund` gibt nur feste Texte, Fehlerart und Code zurück, nie die Meldung

- [ ] **Step 1: Failing tests schreiben**

| Eingabe | Erwartung |
|---|---|
| `C:\Users\erika.muster\AppData\x.dll` | `C:\Users\[Benutzer]\AppData\x.dll` |
| `D:\Profile\erika.muster\x` bei `USERNAME` = `erika.muster` | `erika.muster` kommt nicht mehr vor |
| `S-1-5-21-1-2-3-1105` zweimal, dann `-1106` | `Konto-1`, `Konto-1`, `Konto-2` |
| `S-1-5-21-1-2-3-512` | `S-1-5-21-Domaene-512` |
| `erika@muster.example` | `[Adresse]` |
| `connectionString=…AccountKey=abc` | kein Teil des Schlüssels bleibt |
| GPO-XML mit `cpassword`, `userName`, Mitgliedern lokaler Gruppen | Werte `[entfernt]`, XML bleibt gültig |
| Fehler mit HRESULT `0x80070005` und Servername in der Meldung | `Zugriff verweigert, Recht fehlt`, kein Servername |

- [ ] **Step 2: Rot sehen**, Expected: Funktionen unbekannt
- [ ] **Step 3: Umsetzen.** Muster und Fehlercodes aus `versuche/sammler/Sammler-Versuch.ps1` (Branch `claude/project-thread-qv8h4h`) als Vorlage lesen, neu schreiben
- [ ] **Step 4: Grün sehen**, beide Sprachmodi · **Step 5: Commit**

### Task 3: Defender, FSLogix, Versionen

**Files:** Modify: `sammler/Sammler.ps1` · Test: `sammler/tests/Test-Sammler.ps1`, `sammler/tests/Attrappen.psm1`

**Interfaces:**
- Produces: `Read-Defender`, `Read-FSLogix`, `Read-Version`, jede liefert `@{ Daten; Status; Grund; NichtLesbar; Anzahl }`

```
defender.json  { "Einstellungen": { …Get-MpPreference }, "Zustand": { …Get-MpComputerStatus } }   ohne ComputerID
fslogix.json   { "HKLM\\SOFTWARE\\FSLogix\\Profiles": { "Enabled": 1 } }                           ohne «Sessions»
version.json   { "Windows": { "ProductName", "DisplayVersion", "Build": "10.0.20348.2849", "InstallationType" },
                 "Geraet": { "InDomaene": true, "InEntra": false },
                 "Office": { "VersionToReport", "UpdateChannel", … }, "Programme": [ { "Name", "Version", "Hersteller", "Bit32" } ] }
```

- `InDomaene` aus `Win32_ComputerSystem.PartOfDomain`, `InEntra` aus vorhandenem Unterschlüssel von `HKLM\SYSTEM\CurrentControlSet\Control\CloudDomainJoin\JoinInfo`. Nicht lesbar heisst `null`. Die Verlässlichkeit des Registry-Schlüssels ist **offen** bis zum Test

- [ ] **Step 1: Failing tests schreiben**
  - ohne Administratorrechte (`N/A: Must be an administrator…`): `Status` = `teilweise`, `NichtLesbar` enthält `Einstellungen/ExclusionPath`, der Platzhaltertext steht nicht in den Daten
  - FSLogix nicht installiert: `nicht gelesen`, Grund `FSLogix nicht installiert`
  - ein gesperrter FSLogix-Schlüssel: `teilweise`, der Schlüssel steht in `NichtLesbar`
  - `Sessions` und SIDs kommen in keiner Ausgabe vor
  - eine Liste mit einem Eintrag bleibt im JSON eine Liste
- [ ] **Step 2: Rot sehen** · **Step 3: Umsetzen** · **Step 4: Grün sehen**, beide Sprachmodi · **Step 5: Commit**

### Task 4: Ereignisse

**Files:** Modify: `sammler/Sammler.ps1` · Test: `sammler/tests/Test-Sammler.ps1`, `sammler/tests/Attrappen.psm1`

**Interfaces:**
- Produces: `Read-Ereignis([int]$Tage, [string]$Computer)`, leerer Computer = eigenes System

```
ereignis.json
{ "TageGewaehlt": 14, "Von": "…", "Bis": "…", "LetzterStart": "…",
  "Protokolle": [ { "Name": "Application", "Lesbar": true, "Grund": "", "AeltesterEintrag": "…", "TageGelesen": 9.4 } ],
  "Quellen":    [ { "Quelle": "Application Error", "Protokoll": "Application", "Ids": [1000], "Gelesen": true, "Grund": "" } ],
  "Gruppen":    [ { "Quelle": "Application Error", "Id": 1000, "Protokoll": "Application", "Stufe": "Fehler", "Programm": "OUTLOOK.EXE", "Modul": "beispiel-addin.dll",
                    "Code": "0xC0000005", "Textklasse": "", "Anzahl": 23, "AnzahlBenutzer": 4, "MaxMillisekunden": 0, "Erste": "…", "Letzte": "…" } ],
  "Weitere":    [ { "Quelle": "Application Hang", "Id": 1002, "Protokoll": "Application", "Stufe": "Fehler", "Anzahl": 7 } ] }
```

- `Quelle` ist immer der Anbietername von Windows, zum Beispiel `Microsoft-Windows-Kernel-Power`
- Protokolle: `Application`, `System`, `Microsoft-Windows-Windows Defender/Operational`, `Microsoft-FSLogix-Apps/Operational`
- Feste Liste: alle IDs aus Teil E ausser 1002. 63 nur Stufe Fehler. 1002 läuft unter `Weitere`
- `Stufe`: `Kritisch`, `Fehler`, `Warnung` oder `Information`
- `Weitere`: Stufen 1 bis 3 (`Kritisch`, `Fehler`, `Warnung`) ohne die feste Liste. Nur Quelle, ID und Stufe lesen, nie `Message`
- Grenze: 5000 Einträge je Quelle der festen Liste, 20 000 je Protokoll für `Weitere`

- [ ] **Step 1: Failing tests schreiben**
  - `Absturz mit Programm, Modul und Code`: Gruppe wie oben, kein Pfad
  - `Text der .NET-Ausnahme`: Programm und Ausnahmetyp ja, `Lohnliste.xlsx` nein
  - `NETLOGON 5719`: Bytes `E5 00 00 C0` ergeben Code `0xC00000E5`
  - `FSLogix 26`: Text zu Gruppen-SIDs ergibt Textklasse `Gruppen-SIDs des Computers`, alles andere `nicht eingeordnet`, ohne Text
  - `Dienst pro Benutzer`: `Beispieldienst_1a2b3c` wird `Beispieldienst`
  - `Fehlendes Recht`: Protokoll mit unbekannter Anzahl Einträge und Antwort «keine Ereignisse» gilt als nicht lesbar
  - `Leeres Protokoll`: 0 Einträge und lesbar, `TageGelesen` ist `null`, kein Fehler
  - `Kurzer Zeitraum`: ältester Eintrag vor 9 Tagen ergibt `TageGelesen` zwischen 8.9 und 9.1, mit Punkt auch bei deutscher Ländereinstellung
  - `Grenze erreicht`: Bereich `teilweise`, Grund `Abgeschnitten nach 5000 Einträgen`
  - `Unbekannter Anbieter`: `Quellen.Gelesen` = `false`, Grund `Quelle auf diesem System nicht vorhanden`
  - `Weitere ohne Text`: Der Meldungstext der Attrappe (`GEHEIM`) steht in keiner Datei
  - `Weiterer Worker nicht erreichbar`: Bereich `ereignis` dieses Systems `nicht gelesen`, die übrigen Systeme bleiben gelesen
- [ ] **Step 2: Rot sehen** · **Step 3: Umsetzen** mit `-FilterXPath` und Gruppieren je Durchgang · **Step 4: Grün sehen**, beide Sprachmodi · **Step 5: Commit**

### Task 5: Gruppenrichtlinien

**Files:** Modify: `sammler/Sammler.ps1` · Test: `sammler/tests/Test-Sammler.ps1`, `sammler/tests/Attrappen.psm1`

**Interfaces:**
- Produces: `Read-Gpo`, schreibt `systeme/<System>/gpo/<Guid>.xml`, liefert dasselbe Ergebnis wie Task 3 ohne `Daten`

- [ ] **Step 1: Failing tests schreiben:** Modul fehlt ergibt `nicht gelesen`, Grund `Modul fehlt`. Eine von drei GPO gesperrt ergibt `teilweise`, Grund `1 von 3 nicht lesbar`. Mehr Ordner in SYSVOL als gelistete GPO ergibt `teilweise`. Jede abgelegte Datei ist gültiges XML in UTF-8
- [ ] **Step 2: Rot sehen** · **Step 3: Umsetzen** · **Step 4: Grün sehen** · **Step 5: Commit**

### Task 6: ZIP, Testbericht und Vertrag mit der App

**Files:**
- Modify: `sammler/Sammler.ps1`, `src/AssessmentAssistent/Regeln/Bewerter.cs`, `src/AssessmentAssistent/Import/Importe.cs`
- Create: `tests/AssessmentAssistent.Tests/SammlerVertragTests.cs`
- Modify: `tests/sammler.sh`, `tests/AssessmentAssistent.Tests/{BewerterTests,ImportTests}.cs`

**Interfaces:**
- Consumes: ZIP-Format Version 1 (Gesamtplan, Abschnitt 4), `SammlerZip.Lesen(Stream)`
- Produces: `Start-Lesen([hashtable]$Auftrag, [scriptblock]$Fortschritt) : hashtable` mit `Zip`, `Sha256`, `Testbericht`, `Bereiche`, `Abgebrochen`. `$Fortschritt` erhält Bereich und Stand und gibt `$true` zurück, wenn abgebrochen werden soll
- Dateiname `<System>_<Datum>.zip`, bei Gleichheit mit Uhrzeit. Ein vorhandenes ZIP wird nie überschrieben
- Testbericht: pro Bereich Stand, Grund, fehlendes Recht, Laufzeit, Anzahl. Dazu PowerShell-Version, Sprachmodus, Execution Policy, gelesene Tage

- [ ] **Step 1: Failing tests im Skript schreiben:** Testbericht enthält weder Computer-, Domänen- noch Benutzername noch einen Wert der Attrappen. Weitere Worker heissen dort `Worker 2`, `Worker 3`. Abbruch nach dem ersten Bereich hinterlässt weder ZIP noch Arbeitsordner. Ein Fehler in einem Bereich beendet den Lauf nicht
- [ ] **Step 2: Failing tests in der App schreiben**

```csharp
[Fact] public void Zip_des_Sammlers_laesst_sich_lesen()       // Kategorie «Sammlervertrag», Ordner aus SAMMLER_ZIPS
// Worker: Modus "Worker", Systeme CTX-W001 und CTX-W002, CTX-W002 nur mit Bereich "ereignis"
// Verwaltungsserver: Bereich "gpo", drei Dateien unter gpo/

[Fact] public void Nur_fuer_Ereignisse_gelesene_Worker_zaehlen_bei_anderen_Regeln_nicht_mit()
// CTX-W001 erfüllt DEF-001, CTX-W002 hat nur "ereignis" => Status.Erfuellt, Geprueft == 1

[Fact] public void Fehlt_der_Bereich_auf_allen_Workern_bleibt_die_Regel_nicht_pruefbar()

[Fact] public void Rueckfrage_nennt_Bereiche_die_beim_Ersetzen_wegfallen()
// Ersetzt == ["CTX-W002 (danach ohne defender, fslogix, version)"]
```

- [ ] **Step 3: Rot sehen.** Run: `bash tests/sammler.sh` und `dotnet test --filter "FullyQualifiedName~BewerterTests|FullyQualifiedName~ImportTests"`
- [ ] **Step 4: Umsetzen.** `tests/sammler.sh` legt die ZIP der Attrappen ab und ruft `dotnet test --filter Category=Sammlervertrag` auf. Ohne `SAMMLER_ZIPS` wird der Vertragstest sichtbar übersprungen, nicht als bestanden gezählt
- [ ] **Step 5: Grün sehen**, ganze Testreihe und `bash tests/sammler.sh` · **Step 6: Commit**

### Task 7: Fenster und Textmodus

**Files:** Modify: `sammler/Sammler.ps1` · Test: `sammler/tests/Test-Sammler.ps1`

**Interfaces:**
- Consumes: `Start-Lesen`
- Produces: `Get-Leseliste([string]$Modus) : hashtable[]` mit `Bereich`, `Beschreibung`, `Quellen`. Fenster und Textmodus zeigen dieselbe Liste. `Show-Fenster`, `Show-Text`, `Start-AlsAdministrator`, `Open-Zielordner`

Texte nach den drei Mockups. Zusätzlich beim Bereich Ereignisse: «Andere Warnungen und Fehler: nur Quelle, ID und Anzahl». Der Knopf «Entra ID» ist sichtbar, aber gesperrt: «Folgt in einer späteren Version». Logo als verkleinertes PNG in Base64 am Ende der Datei, höchstens 8 KB (heute 18 KB). Zwischen zwei Leseschritten zeichnet sich das Fenster neu (`Dispatcher.Invoke` mit Priorität `Background`)

- [ ] **Step 1: Failing tests schreiben:** Textmodus ohne `J` liest und schreibt nichts. Schlägt das Fenster fehl, läuft der Textmodus und nennt den Grund. Jeder in `Read-*` benutzte lesende Befehl steht in der Leseliste. `Tage` 0 und 31 werden abgelehnt. Das XAML ist gültiges XML und enthält jeden Namen, den das Skript sucht. «Lesen starten» ist ohne Häkchen gesperrt
- [ ] **Step 2: Rot sehen** · **Step 3: Umsetzen** · **Step 4: Grün sehen** · **Step 5: Commit**

### Task 8: Paket in der App und Lauf auf Windows

**Files:**
- Create: `src/AssessmentAssistent/Sammler/Sammlerpaket.cs`, `src/AssessmentAssistent/Api/SammlerApi.cs`, `src/AssessmentAssistent/wwwroot/js/06-sammler.js`, `sammler/{Sammler-starten.cmd,LIESMICH.txt,SIGNIEREN.txt}`, `tests/sammler-windows.ps1`, `tests/AssessmentAssistent.Tests/SammlerpaketTests.cs`
- Modify: `src/AssessmentAssistent/{Program.cs,AssessmentAssistent.csproj}`, `src/AssessmentAssistent/Akten/Einstellungen.cs`, `wwwroot/{index.html,js/02-rahmen.js,js/05-einstellungen.js}`, `Dockerfile`, `.github/workflows/test.yml`, `tests/ui/durchlauf.js`

**Interfaces:**

```csharp
public enum Signaturart { Unsigniert, KundeSigniert }
public sealed record Paketangaben(string Version, Signaturart Signatur, string Sha256);
public sealed class Sammlerpaket(string ordner) { public Paketangaben Angaben(Signaturart art); public byte[] Zip(Signaturart art); }
```

- `GET /api/sammler` liefert `Paketangaben`, `GET /api/sammler/paket` das ZIP, `PUT /api/einstellungen/signatur`

- [ ] **Step 1: Failing tests schreiben:** Die angezeigte Prüfsumme ist die von `Sammler.ps1` im ZIP, Byte für Byte gleich wie im Repository. «Kunde signiert selbst» enthält `SIGNIEREN.txt`, und die Startdatei enthält kein `Bypass`. «Zertifikat» wird mit 400 abgelehnt. Die Version stammt aus dem Skript. Durchlauf: Seite «Sammler bereitstellen» nach Mockup, Paket laden, Signatur ändern
- [ ] **Step 2: Rot sehen** · **Step 3: Umsetzen** · **Step 4: Grün sehen:** ganze Testreihe, Durchlauf, `tests/container.sh`
- [ ] **Step 5: Lauf auf Windows einrichten.** `tests/sammler-windows.ps1` läuft auf `windows-latest` mit `powershell.exe` 5.1: Tests mit Attrappen, danach ein echter Lauf im Textmodus auf dem leeren Rechner von GitHub. Geprüft wird: Bereiche `defender`, `version` und `ereignis` haben einen Stand, `Get-FileHash` stimmt, `SammlerZip` liest das ZIP, das Fenster lässt sich erzeugen. Vom Lauf wird nur der Testbericht als Datei behalten
- [ ] **Step 6: Commit, Pull Request.** Bis die Zahlung bei GitHub klappt, bleibt der Lauf auf Windows **offen** und steht so im Pull Request

---

# Etappe 5: Ereignisse

### Task 9: Regelart «Ereignis»

**Files:** Modify: `src/AssessmentAssistent/Regeln/{Regel,RegelLader}.cs`, `src/AssessmentAssistent/Akten/Einstellungen.cs` · Test: `RegelLaderTests.cs`

**Interfaces:**

```csharp
public sealed record EreignisId(string Quelle, int Id);
public enum Zaehlweise { Summe, Hoechste }
public enum Geraeteart { NurEntra, Server2025 }
/// <param name="AbEinem">Ein einzelnes Ereignis genügt. Sonst gelten die Schwellen aus den Einstellungen.</param>
/// <param name="NichtNeben">Zählt nicht, wenn dasselbe Programm auf demselben Worker auch hier vorkommt.</param>
public sealed record Ereignisbedingung(IReadOnlyList<EreignisId> Ereignisse, bool AbEinem, Zaehlweise Zaehlweise, EreignisId? NichtNeben);
/// <summary>Bekannte harmlose Ereignisse, mit Quelle des Herstellers.</summary>
public sealed record Ausnahme(string Id, EreignisId Ereignis, string? Code, string? Textklasse, Geraeteart? NurAuf, string Quelle, DateOnly GeprueftAm);
```

- `Regel` erhält am Ende `Ereignisbedingung? Ereignis = null`, `Pruefung` wird `Bedingung?`. Genau eines von beiden ist gesetzt. `Regelsatz` erhält `IReadOnlyList<Ausnahme> Ausnahmen`
- `Schwellen` zieht nach `Regeln/`, damit der Vergleich nicht von der Datenbank abhängt

```yaml
id: EVT-001                       # Ausnahme: art: ausnahme, dazu code, textklasse, nur_auf
bereich: ereignis
gilt_fuer: citrix-worker
ereignis: [Application Error/1000]
ab: schwelle                      # schwelle | 1
zaehlweise: summe                 # summe | hoechste
```

- [ ] **Step 1: Failing tests schreiben:** gültige Regel und Ausnahme werden geladen. Abgelehnt mit Grund werden `pfad` bei `bereich: ereignis`, `ereignis` bei anderem Bereich, `ereignis: Application Error` ohne ID, `ab: 5`, eine Ausnahme ohne `quelle`. Eine gespeicherte Bewertung aus Etappe 4 ohne das neue Feld bleibt lesbar. Ereignisregeln haben immer `Erfahrungswert == true`
- [ ] **Step 2: Rot sehen** · **Step 3: Umsetzen** · **Step 4: Grün sehen**, ganze Testreihe · **Step 5: Commit**

### Task 10: Auswertung mit den fünf Fallen

**Files:** Create: `src/AssessmentAssistent/Regeln/Ereignisse.cs`, `tests/AssessmentAssistent.Tests/EreignisseTests.cs` · Modify: `Regeln/Bewerter.cs`, `Akten/Bewertungen.cs`, `Demo/DemoDaten.cs`

**Interfaces:**

```csharp
public sealed record Auffaelligkeit(string Programm, string Modul, string Code, int Anzahl, int Worker);
public sealed record Zeitraum(string System, DateTime? AeltesterEintrag, DateTime? LetzterStart, double? TageGelesen, int TageGewaehlt);
public sealed record OhneRegel(string Quelle, int Id, string Stufe, int Anzahl, int Worker);
public static class Ereignisse
{
    public static Ergebnis Pruefe(Regel regel, IReadOnlyList<Ausnahme> ausnahmen, IReadOnlyList<SystemDaten> worker, Schwellen schwellen);
    public static IReadOnlyList<Zeitraum> Zeitraeume(IReadOnlyList<SystemDaten> worker);
    public static IReadOnlyList<OhneRegel> OhneGeprueft(Regelsatz satz, IReadOnlyList<SystemDaten> worker);
}
public static IReadOnlyList<Ergebnis> Bewerte(Regelsatz satz, IReadOnlyList<SystemDaten> systeme, Schwellen schwellen);   // Bewerter
```

- «Gleiches Ereignis» heisst gleiches Programm und gleiches Modul. Unterschiedliche Codes zählen zusammen, angezeigt wird der häufigste, bei Gleichstand der kleinste
- `Ergebnis` erhält am Ende `IReadOnlyList<Auffaelligkeit>? Auffaellig = null`. `Gelesen` lautet zum Beispiel `OUTLOOK.EXE, auffällig in Verbindung mit beispiel-addin.dll: 23-mal auf 4 Workern`
- `OhneGeprueft` nimmt aus `Gruppen` und `Weitere` alles ohne Regel und ohne zutreffende Ausnahme, nur Stufen `Kritisch`, `Fehler` und `Warnung`. Entfällt eine Regel mangels Quelle, erscheinen ihre Ereignisse von selbst dort
- Reihenfolge überall: Anzahl absteigend, dann Name

- [ ] **Step 1: Failing tests schreiben**

| Test | Lage | Erwartung |
|---|---|---|
| `Drei_Worker_genuegen` | je 1 Absturz auf 3 Workern | abweichend, Betroffen 3 |
| `Zehn_auf_einem_Worker_genuegen` | 10 auf einem | abweichend |
| `Darunter_kein_Befund` | 9 auf 2 Workern | erfüllt, Gelesen `9-mal auf 2 Workern, unter der Schwelle` |
| `Andere_Module_zaehlen_nicht_zusammen` | je 5 mit zwei Modulen auf 2 Workern | erfüllt |
| `Geaenderte_Schwelle_gilt` | 5 Abstürze, Schwelle 5 | abweichend |
| `Kurzer_Zeitraum_steht_dabei` | 9.4 von 14 Tagen, keine Treffer | erfüllt, Grund `CTX-W002: gelesen 9 von 14 Tagen` |
| `Protokoll_nicht_lesbar` | Quelle auf 1 von 2 Workern nicht gelesen, keine Treffer | nicht prüfbar mit Grund |
| `Treffer_trotz_Luecke` | wie oben, aber 10 Treffer auf dem anderen | abweichend, Lücke bleibt sichtbar |
| `Neustart_nicht_doppelt` | Worker mit 4-mal 41 und 4-mal 6008, zweiter mit 5 und 5 | Anzahl 9, erfüllt |
| `Net_Absturz_nicht_doppelt` | 1000 und 1026 für `beispiel.exe` auf demselben Worker | 1026 zählt dort nicht |
| `Fehlerbericht_zaehlt_nicht` | 1001 Windows Error Reporting, Stufe Information | weder Befund noch unter «Ohne geprüfte Regel» |
| `FSLogix_harmlos_nur_ohne_Domaene` | Textklasse Gruppen-SIDs, `InEntra` true, `InDomaene` false | verschwindet. Mit `InDomaene` true oder `null` bleibt sie unter «Ohne geprüfte Regel» |
| `Netlogon_harmlos_nur_auf_2025` | Code `0xC00000E5`, Build 26100 | zählt nicht. Mit Build 20348 zählt er |
| `Reihenfolge_ist_egal` | Systeme und Gruppen vertauscht | gleiches Ergebnis als JSON |

- [ ] **Step 2: Rot sehen** · **Step 3: Umsetzen** · **Step 4: Grün sehen**, ganze Testreihe · **Step 5: Commit**

### Task 11: Geprüfte Ereignisregeln

**Files:** Create: `regeln/ereignisse/*.yaml` · Modify: `regeln/STAND` (auf `0.1`), `regeln/LIESMICH.md`, `docs/Assessment-Assistent-Startanleitung.md` (Stand der IDs) · Test: `tests/AssessmentAssistent.Tests/EreignisregelnTests.cs`

Quellen: Links aus Teil E und aus der Tabelle oben. Vor dem Schreiben jede Seite nochmals öffnen und lesen, `geprueft_am` ist dieser Tag. Belegt die Seite die Aussage nicht, entfällt die Regel, und die ID steht als «offen» im Pull Request.

| Regel | Ereignisse | Schwere | Ab |
|---|---|---|---|
| EVT-001 Programm stürzt ab | Application Error/1000 | hoch | Schwelle |
| EVT-002 .NET-Anwendung stürzt ab | .NET Runtime/1026, nicht neben 1000 | hoch | Schwelle |
| EVT-003 Outlook hat ein Add-in abgeschaltet | Outlook/59 | hoch | Schwelle |
| EVT-004 Web-Add-in mit Fehler | Outlook/63, Microsoft Office 16/63 | mittel | Schwelle |
| EVT-010 Anmeldung mit temporärem Profil | User Profiles Service/1511 | hoch | Schwelle |
| EVT-011 Profil beim Abmelden noch in Gebrauch | User Profiles Service/1530 | tief | Schwelle |
| EVT-012 Registry-Datei des Profils nicht ladbar | User Profiles Service/1542 | hoch | 1 |
| EVT-020 Unerwarteter Neustart | Kernel-Power/41, EventLog/6008, höchste Zahl | hoch | Schwelle |
| EVT-021 Bluescreen | WER-SystemErrorReporting/1001 | hoch | 1 |
| EVT-022 Dienst unerwartet beendet | Service Control Manager/7031, 7034 | hoch | Schwelle |
| EVT-023 Dienst startet nicht oder antwortet nicht | Service Control Manager/7000, 7001, 7009, 7011, 7022, höchste Zahl | mittel | Schwelle |
| EVT-024 Virtueller Speicher knapp | Resource-Exhaustion-Detector/2004 | hoch | Schwelle |
| EVT-025 Zugriff auf Datenträger wiederholt | disk/153 | hoch | Schwelle |
| EVT-026 Dateisystem beschädigt | Ntfs/55, Microsoft-Windows-Ntfs/55 | hoch | 1 |
| EVT-030 Gruppenrichtlinie nicht lesbar | GroupPolicy/1058 | hoch | Schwelle |
| EVT-031 Kein Netz zum Domänencontroller | GroupPolicy/1129, NETLOGON/5719, höchste Zahl | mittel | Schwelle |
| EVT-040 Schadsoftware erkannt | Windows Defender/1116 | hoch | 1 |
| EVT-041 Aktion gegen Schadsoftware fehlgeschlagen | Windows Defender/1008, 1118, 1119 | hoch | 1 |
| EVT-042 Signaturen nicht aktualisiert | Windows Defender/2001, 2003 | mittel | Schwelle |
| EVT-043 Echtzeitschutz ausgefallen oder ausgeschaltet | Windows Defender/3002, 5001, 5008, 5010, 5012 | hoch | 1 |
| EVT-044 Manipulationsschutz hat eine Änderung blockiert | Windows Defender/5013 | mittel | Schwelle |
| EVT-050 VDA erreicht keinen Delivery Controller | Citrix Desktop Service/1001, 1002, 1017, 1022, höchste Zahl | hoch | Schwelle |
| Ausnahme AUS-001 | FSLogix 26, Gruppen-SIDs, Gerät nur in Entra ID | – | – |
| Ausnahme AUS-002 | NETLOGON 5719, Code 0xC00000E5, Server 2025 | – | – |

- [ ] **Step 1: Failing tests schreiben:** Alle Dateien laden ohne Fehler. Jede Quelle liegt auf `learn.microsoft.com`, `docs.microsoft.com`, `technet.microsoft.com`, `support.microsoft.com` oder `support.citrix.com`. Jede ID einer Regel steht in der festen Liste des Sammlers. Kein Text enthält «verursacht»
- [ ] **Step 2: Rot sehen** · **Step 3: Regeln schreiben**, Begründung und Massnahme je ein Satz in eigenen Worten · **Step 4: Grün sehen** · **Step 5: Commit**

### Task 12: Seite «Ereignisse» und Schwellen

**Files:** Create: `src/AssessmentAssistent/Api/{EreignisApi,EinstellungenApi}.cs`, `wwwroot/js/07-ereignisse.js`, `demo/regeln/EVT-*.yaml` · Modify: `wwwroot/{index.html,app.css}`, `wwwroot/js/{02,03,04,05}-*.js`, `demo/daten/*.json`, `tests/ui/{durchlauf.js,zip-erzeugen.js}` · Test: `EreignisseTests.cs`, `DemoTests.cs`

**Interfaces:**
- `GET /api/akten/{id}/ereignisse` liefert `{ zeitraeume, schwellen, auffaellig, ohneRegel }`. `schwellen` sind die der gespeicherten Bewertung. `GET` und `PUT /api/einstellungen/schwellen`

- [ ] **Step 1: Failing tests schreiben:** Schwellen ändern lässt eine bewertete Akte unverändert, erst «Neu bewerten» wirkt. Schwelle 0 ergibt 400. Demo «Muster AG» zeigt 23 Abstürze auf 4 Workern und 2 Worker mit kürzerem Zeitraum. Demo-Regeln tragen die Kennzeichnung «Beispiel, keine geprüfte Regel». Durchlauf: Seite nach Mockup, Klick auf ein Ereignis öffnet den passenden Befund, ein Ereignis ohne Regel mit Quelle `<img src=x onerror=alert(1)>` erscheint als Text
- [ ] **Step 2: Rot sehen** · **Step 3: Umsetzen.** Der Befund einer Ereignisregel zeigt statt der Einstellung die Liste `Auffaellig` · **Step 4: Grün sehen:** Testreihe, Durchlauf mit Bildern, Vergleich mit den Mockups · **Step 5: Commit**

### Task 13: KI-Dienst und Schlüssel

**Files:** Create: `src/AssessmentAssistent/Ki/{IKiDienst,KiDienst,Quellenpruefung}.cs`, `tests/AssessmentAssistent.Tests/KiTests.cs` · Modify: `Updates/Schluesselablage.cs` (zieht nach `Start/`), `Program.cs`, `AssessmentAssistent.csproj`, `docker/{docker-compose.yml,LIESMICH.md}`, `tests/AssessmentAssistent.Tests/SchluesselablageTests.cs`

**Interfaces:**

```csharp
public sealed record KiAntwort(string Ursache, string Empfehlung, string Modell);
public interface IKiDienst { Task<KiAntwort> Frage(EreignisId ereignis, CancellationToken ct); }
public enum Quellenurteil { Bekannt, Bestaetigen, Gesperrt }
public static class Quellenpruefung { public static Quellenurteil Pruefe(string quelle, string kunde, IEnumerable<string> systeme); }
```

- Schlüsselablage je Dienst mit eigenem Muster und Ablageort: `github` wie bisher, `ki` mit `^sk-ant-[A-Za-z0-9_-]{20,250}\z`. Im Container Secret `ki_schluessel`. Das Muster gilt für Anthropic und ändert sich mit dem Anbieter
- Bekannt sind Quellen, die mit `Microsoft-` oder `Citrix` beginnen, und die Namen der festen Liste samt `Application Hang`. Gesperrt ist eine Quelle, die den Namen des Kunden oder eines Systems enthält, ohne Rücksicht auf Gross- und Kleinschreibung
- Anfrage über das offizielle SDK: Schlüssel und Adresse `https://api.anthropic.com` ausdrücklich gesetzt, Umgebungsvariablen des SDK wirken nicht. Aufwand `low`, höchstens 4000 Token, 60 Sekunden, Antwort nach festem JSON-Schema mit `ursache` und `empfehlung`, `Fallbacks` auf `default`
- Anweisung an das Modell: Deutsch mit Schweizer Rechtschreibung, je höchstens zwei Sätze, Unsicherheit benennen, keine Links und keine Befehle, die etwas ändern. Ist das Ereignis unbekannt, das sagen

- [ ] **Step 1: Failing tests schreiben**, mit nachgestelltem HTTP
  - `Uebertragen_werden_nur_Quelle_und_ID`: Der Inhalt der Anfrage ist bis auf Quelle und ID für zwei Ereignisse gleich. Kundenname, Systeme und Zahlen der Akte kommen nicht vor
  - Schlüssel geht nur an `api.anthropic.com`, auch wenn `ANTHROPIC_BASE_URL` gesetzt ist
  - 401: `Der KI-Dienst lehnt den Schlüssel ab.` · 429 und 529: `Der KI-Dienst ist ausgelastet. Bitte später nochmals versuchen.` · kein Netz: `Der KI-Dienst ist nicht erreichbar.` · abgelehnt, abgeschnitten oder nicht im Schema: `Der KI-Dienst hat keinen brauchbaren Hinweis geliefert.`
  - Der Schlüssel steht in keiner Meldung, Antwort und Protokollzeile
  - `Quellenpruefung`: `Microsoft-Windows-DistributedCOM` bekannt, `Beispiel-Fachanwendung` bestätigen, `MusterAG-Schnittstelle` bei Kunde «Muster AG» gesperrt (Vergleich ohne Leer- und Satzzeichen und ohne Rechtsform)
- [ ] **Step 2: Rot sehen** · **Step 3: Umsetzen.** Vorher Skill `claude-api` lesen · **Step 4: Grün sehen**, ganze Testreihe · **Step 5: Commit**

### Task 14: KI-Hinweise in der Akte

**Files:** Create: `src/AssessmentAssistent/Akten/KiHinweise.cs`, `src/AssessmentAssistent/Api/KiApi.cs` · Modify: `Akten/{Datenbank.cs,Schema.sql}`, `wwwroot/js/{05-einstellungen,07-ereignisse}.js`, `tests/ui/durchlauf.js`, `README.md` · Test: `KiTests.cs`, `SicherungTests.cs`

**Interfaces:**
- `Schemastand = 2`: Spalte `akte.ki_erlaubt INTEGER NOT NULL DEFAULT 0`, Tabelle `ki_hinweis(id, akte_id ON DELETE CASCADE, quelle, ereignis_id, ursache, empfehlung, modell, am, uebernommen, UNIQUE(akte_id, quelle, ereignis_id))`. `Datenbank.Anlegen` hebt Stand 1 in einer Transaktion auf 2
- `PUT /api/akten/{id}/ki-zustimmung { erteilt }`, `POST /api/akten/{id}/ki-hinweise { quelle, id, nameGeprueft }`, `PUT …/ki-hinweise/{nr} { uebernommen }`, `DELETE …/ki-hinweise/{nr}`, `PUT` und `DELETE /api/ki/schluessel`

- [ ] **Step 1: Failing tests schreiben**
  - 409 ohne Zustimmung, ohne Schlüssel, im Demo-Modus, bei abgeschlossener Akte und bei gesperrter Quelle. Der nachgestellte Dienst wird dabei nie gerufen
  - 400, wenn Quelle und ID nicht unter «Ohne geprüfte Regel» dieser Akte stehen. So lässt sich kein freier Text senden
  - 409 bei unbekannter Quelle ohne `nameGeprueft`
  - Ein vorhandener Hinweis wird nicht nochmals abgefragt. Zwei gleichzeitige Klicks ergeben eine Anfrage
  - Hinweise ändern weder Zahlen noch Vorschlag der Befunde
  - Kunde löschen entfernt auch die Hinweise. Widerruf der Zustimmung sperrt neue Abfragen, vorhandene Hinweise bleiben
  - Datenbank mit Stand 1 und einer Akte wird gehoben, die Akte bleibt. Bricht das Heben ab, bleibt Stand 1
  - Durchlauf: Zustimmung, Anzeige der übertragenen Angaben, Hinweis mit «KI-Vermutung, nicht geprüft», übernehmen, verwerfen, HTML in der Antwort erscheint als Text
- [ ] **Step 2: Rot sehen** · **Step 3: Umsetzen** nach `ki-hinweis.png` und `einstellungen-ereignisse-ki.png`. «In den Bericht übernehmen» merkt den Hinweis vor, der Bericht folgt in Etappe 6 · **Step 4: Grün sehen:** Testreihe, Durchlauf, `tests/container.sh` · **Step 5: Commit, Pull Request**

---

## Abnahme

- [ ] Etappe 4: Sammler läuft auf dem Windows-Rechner von GitHub mit PowerShell 5.1, Fenster lässt sich erzeugen (**offen**, bis die Zahlung klappt)
- [ ] Etappe 4: Guy sieht das Fenster auf einem eigenen Windows an und vergleicht mit den Mockups
- [ ] Etappe 5: Guy prüft die Ereignisregeln fachlich
- [ ] Etappe 5: ein echter KI-Hinweis mit Guys Schlüssel zu `Application Hang/1002`
- [ ] Test beim Kunden zuerst auf einem einzelnen Testsystem. Nur der Testbericht kommt zurück
