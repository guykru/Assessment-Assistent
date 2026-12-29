# Zentral scannen: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ein Lauf auf dem Management-Server liest alle ausgewählten Server und Worker und schreibt ein ZIP.

**Architecture:** Der Sammler schickt sich selbst mit `Invoke-Command -FilePath` an die Ziele und läuft dort im internen Modus «Ziel» im Speicher. Jedes Ziel liefert seine Bereiche als fertigen JSON-Text zurück. In der App trägt jedes System eine eigene Rolle statt nur den Modus des ZIP.

**Tech Stack:** Windows PowerShell 5.1, .NET 10, SQLite, JavaScript ohne Rahmenwerk. Keine neuen Pakete

**Spec:** `docs/superpowers/specs/2026-12-29-zentrales-scannen-design.md`

**Mockups (mit diesem Plan zur Freigabe):** `docs/mockups/sammler-gui/7-systeme-auswaehlen.png`, `8-vor-dem-start.png`, `9-waehrend-des-lesens.png`, `10-fertig.png`, `docs/mockups/app/server-und-worker.png`

**Lieferung:** ein Branch, ein Pull Request, ein Commit pro Task

**Stand:** von Guy freigegeben am 29.12.2026, Bau mit Opus 5.6

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.»
- «Einzige Verbindung ins Internet: lesende Abfragen an Microsoft im Modus «Entra ID».»
- «Der Vergleich ist reine Logik ohne KI.» «Eigene Schwellenwerte immer als «Erfahrungswert fleXunite» ausweisen.»
- Eine lesbare `.ps1`-Datei, Windows PowerShell 5.1, Tests auch im Constrained Language Mode
- 8 Systeme gleichzeitig, 15 Minuten pro System, 500 Systeme pro Lauf, Hinweis ab 104 Tagen ohne Anmeldung
- Der Sammler ändert weder WinRM noch Firewall noch `TrustedHosts` und fragt nach keinem Kennwort
- Persönliche Arbeitsplätze nie mit Namen. Nur erfundene Daten in Tests und Bildern
- Schweizer Rechtschreibung, die Oberfläche nutzt «Sie»

## Review Focus

1. Ein Ziel hängt mitten im Lesen: Nach 15 Minuten gilt es als «nicht gelesen», die anderen laufen weiter (Task 3)
2. Derselbe Server steht als kurzer Name, voller Name und Clustername in der Auswahl: Er zählt einmal (Task 3)
3. Active Directory oder Delivery Controller antwortet nicht: Die Liste zeigt die andere Quelle und den Grund, Ergänzen von Hand geht weiter (Task 2)
4. Abbruch während acht laufender Ziele: Auf keinem läuft danach noch etwas, kein ZIP, kein Arbeitsordner (Task 3)
5. Eine Akte aus der Zeit vor der Rolle, auch als weitergegebene `.akte`: gleiche Befunde wie vorher (Task 5)

---

### Task 1: Ein Ziel lesen, auf echtem Windows belegt

**Files:** Modify `sammler/Sammler.ps1`, `sammler/tests/Befehle.psd1`, `Attrappen.psm1`, `Test-Sammler.ps1`, `tests/sammler-windows.ps1`

**Interfaces:** Produces
- `Read-Ziel([int]$Tage, [string]$Vermutung) -> string` läuft auf dem Ziel. JSON mit `System`, `Rolle` (`Worker`|`Server`|`Arbeitsplatz`), `Administrator`, `Bereiche` (Liste aus `Bereich`, `Status`, `Grund`, `NichtLesbar`, `Anzahl`, `Millisekunden`, `Inhalt` als JSON-Text oder leer)
- `Get-Rolle([string]$Vermutung) -> string`: `Worker` bei vorhandenem Schlüssel `HKLM:\SOFTWARE\Citrix\VirtualDesktopAgent` oder Vermutung `Worker`, `Arbeitsplatz` bei `InstallationType` = `Client` und `EditionID` ungleich `ServerRdsh`, sonst `Server`. `Arbeitsplatz` geht vor
- `Start-Ziele($Ziele, [int]$Tage)`: einzige Stelle mit `Invoke-Command`. `-ComputerName`, `-FilePath $script:Skript`, `-ArgumentList 'Ziel', $Tage, $Vermutung`, `-AsJob`, `-ThrottleLimit 8`, `-SessionOption` mit `NoMachineProfile`, `OpenTimeout` 30000, `ProxyAccessType NoProxyServer`. Ein Aufruf je Vermutung

- [ ] Tests: `Get-Rolle` für VDA-Schlüssel, Server, Windows-Client, `ServerRdsh`. `Read-Ziel` liefert beim Worker die acht Bereiche `defender, fslogix, version, zertifikate, teams-edge, ballast, anmeldung, ereignis`, beim Server genau `defender, version, zertifikate`, beim Arbeitsplatz keine Bereiche und keinen Namen. Die Ausgabe enthält weder erfundenen Benutzernamen noch SID
- [ ] Test `Befehle.psd1`: `Invoke-Command` und `New-PSSessionOption` nur in `Start-Ziele`. Der bisherige Ausschluss gilt überall sonst weiter
- [ ] `bash tests/sammler.sh` rot
- [ ] Umsetzen. `Modus` erhält den internen Wert `Ziel`, der `Read-Ziel` ausgibt und weder Fenster noch Datei öffnet
- [ ] `bash tests/sammler.sh` grün
- [ ] In `tests/sammler-windows.ps1` (nur Rechner von GitHub): lokales Administratorkonto ohne Profil anlegen, damit über WinRM `localhost` lesen. Prüfen: `defender` und `version` haben einen Stand, unter `C:\Users` ist kein Ordner neu, nach dem Lauf läuft kein `wsmprovhost` mehr. Das Konto am Schluss löschen
- [ ] **Halt:** Entsteht ein Profilordner, hier stoppen und Guy fragen. Erst danach weiter
- [ ] Commit

### Task 2: Vorschläge suchen

**Files:** Modify `sammler/Sammler.ps1`, `Attrappen.psm1`, `Test-Sammler.ps1`

**Interfaces:**
- Consumes `Find-Eintraege`, `Get-CitrixListe`, `Get-Netzfehler`, `Get-Systemname`
- Produces `Find-Systeme([hashtable]$Auftrag) -> @{ Systeme; Arbeitsplaetze = [int]; Gruende = [string[]] }`. Jedes System: `@{ Name; Adresse; System; Rolle; Gruppe; Hinweis }`, sortiert Worker vor Server, dann Name
- Produces `Get-CitrixMaschinen([string]$Basis, $Kennt) -> @{ Maschinen; Einzeln; Grund }`, aus `Read-Citrix` herausgelöst und von beiden benutzt

- [ ] Tests: AD-Filter verlangt aktives Konto und `operatingSystem=*Server*`. Domänencontroller (`primaryGroupID` 516 oder 521) trägt «Domänencontroller, braucht hohe Rechte». 105 Tage ohne Anmeldung ergibt «vermutlich ausser Betrieb», 103 Tage nicht. Ein Worker aus Citrix und AD steht einmal, mit Gruppe und Betriebssystem. Maschinen einer Gruppe mit Einzelsitzung erhöhen nur `Arbeitsplaetze` und stehen auch dann nicht in der Liste, wenn das AD sie nennt. Der eigene Server fehlt
- [ ] Tests zu Ausfällen: AD antwortet nicht, Citrix schon, und umgekehrt. Beide fehlen: leere Liste mit zwei Gründen, kein Abbruch
- [ ] Rot, umsetzen, grün. Die bisherigen Tests zu `Read-Citrix` bleiben unverändert grün
- [ ] Commit

### Task 3: Viele Systeme lesen, ein ZIP schreiben

**Files:** Modify `sammler/Sammler.ps1`, `Attrappen.psm1`, `Test-Sammler.ps1`, `Befehle.psd1`

**Interfaces:**
- Consumes `Start-Ziele`, `Find-Systeme`
- Produces `Read-Ziele($Ziele, [int]$Tage) -> Liste von Bereichsergebnissen`, gleiche Form wie `Invoke-Bereich`, zusätzlich `Rolle`
- Produces Auftragsfeld `Systeme` (Liste aus `Name`, `Rolle`). `sammler.json` mit `Format: 2`, sobald Ziele gewählt sind. Jede Zeile in `bereiche.json` mit `Rolle`

- [ ] Tests: 3 Ziele, eines antwortet nicht, ergibt ein ZIP mit Format 2, zwei Systemen mit Daten und einem mit allen Bereichen seiner vermuteten Rolle «nicht gelesen». Ohne Ziele bleibt `sammler.json` byteweise in der Form von Format 1
- [ ] Tests zu Gründen, ohne Meldungstext von Windows: keine Verbindung ergibt «Antwortet nicht: ausgeschaltet, oder die Firewall lässt WinRM nicht zu», verweigert ergibt «Zugriff verweigert, Administratorrechte auf diesem System fehlen», unbekannter Name «Name nicht gefunden», Zeitüberschreitung «Nach 15 Minuten abgebrochen»
- [ ] Tests zum Rand: Name mit öffentlicher Adresse wird nie an `Start-Ziele` übergeben. IP-Adresse in der Auswahl ergibt «Bitte den Namen angeben, keine IP-Adresse». Mehr als 500 Systeme werden vor dem Start abgelehnt. Ein Arbeitsplatz steht nicht im ZIP, der Testbericht nennt nur die Anzahl. Zwei Namen für dasselbe System zählen einmal. Abbruch ruft für jeden offenen Auftrag `Stop-Job` und `Remove-Job` auf und hinterlässt keine Datei
- [ ] Rot, umsetzen, grün. Alle 300 Millisekunden nach fertigen Aufträgen sehen und dabei das Fenster bedienen. `Receive-Job`, `Stop-Job`, `Remove-Job` nur in `Read-Ziele` erlauben
- [ ] Commit

### Task 4: Fenster, Textmodus und Anleitung

**Files:** Modify `sammler/Sammler.ps1`, `sammler/LIESMICH.txt`, `wwwroot/js/06-sammler.js`, `Test-Sammler.ps1`, `tests/sammler-windows.ps1`

**Interfaces:** Consumes `Find-Systeme`, `Read-Ziele`. Produces Parameter `-Systeme [string[]]` und `-SystemeSuchen`, Funktion `Get-Auswahl([string]$Eingabe, [int]$Anzahl) -> int[]`

- [ ] Tests: `Get-Auswahl '1,3-5' 6` ergibt `1,3,4,5`, `alle` ergibt alle, `0`, `7`, `5-3` und Text ergeben eine leere Liste mit erneuter Frage. `-Systeme` im Modus «Worker» wird abgelehnt. Neustart als Administrator behält Systeme und Tage. Eine geänderte Auswahl nimmt «Ich habe die Liste geprüft» zurück
- [ ] Rot, umsetzen, grün. Vier Ansichten nach den Mockups 7 bis 10. «Fehlende Systeme nochmals lesen» startet einen Lauf nur mit den Systemen ohne Antwort und ohne AD, Citrix, Container und Gruppenrichtlinien
- [ ] `LIESMICH.txt` und Seite «Sammler bereitstellen»: Voraussetzungen (WinRM, Port 5985, Administratorrechte), empfohlenes Konto, Spuren auf den Zielen, Hinweis an das Sicherheitsteam, Weg ohne WinRM über den Modus «Citrix-Worker»
- [ ] Bild jeder Ansicht im Windows-Lauf von GitHub ablegen und neben das Mockup halten
- [ ] Commit

### Task 5: Rolle in der App

**Files:** Modify `Import/SammlerZip.cs`, `Import/Importe.cs`, `Regeln/SystemDaten.cs`, `Akten/Schema.sql`, `Akten/Datenbank.cs`, `Akten/Bewertungen.cs`, `wwwroot/js/03-kunden.js`. Test `SammlerZipTests.cs`, `ImportTests.cs`, `ImportEntfernenTests.cs`, `AktenweitergabeTests.cs`, `SammlerVertragTests.cs`

**Interfaces:** Spalte `system.rolle TEXT` (leer: Modus des Imports), `user_version = 7`. `SystemDaten.Modus` liefert die Rolle: `Worker`, `Server`, `Verwaltungsserver`, `EntraId`. `Importzeile.Systeme` wird zur Liste aus `Name`, `Rolle`, `Grund`

- [ ] Tests: Format 2 mit 2 Workern, 1 Server und 1 Verwaltungsserver ergibt vier Systeme mit richtiger Rolle. Format 2 ohne `Rolle` oder mit unbekannter Rolle wird abgelehnt, Format 3 mit der Meldung zur neueren Version. Ein Worker aus Format 2 ersetzt denselben aus Format 1 nach Rückfrage. Wechselt ein System zwischen Worker und Server, wird es ebenfalls ersetzt, der gleichnamige Verwaltungsserver bleibt. Ein zentrales ZIP mit Worker erfüllt «ZIP Worker» und setzt den Stand auf «In Bewertung»
- [ ] Test: Datenbank und `.akte` mit Stand 6 öffnen sich und ergeben dieselben Befunde
- [ ] Rot, umsetzen, grün. Anzeige «Importierte Daten» nach Mockup, mit Systemen ohne Antwort und Grund
- [ ] Commit

### Task 6: Regeln und Auswertungen für Server

**Files:** Modify `Regeln/Regel.cs`, `RegelLader.cs`, `Bewerter.cs`, `Schutzregeln.cs`, `Auswertungen/Umgebungsbild.cs`, `Berichte/`, `wwwroot/js/04-befunde.js`, `09-umgebung.js`, 20 Dateien unter `regeln/`, `regeln/STAND`, `regeln/LIESMICH.md`, `demo/daten/muster-ag.json`. Test `BewerterTests.cs`, `RegelLaderTests.cs`, `EinstellungsregelnTests.cs`, `UmgebungsauswertungTests.cs`, `UnterschiedeTests.cs`, `BerichtsinhaltTests.cs`

**Interfaces:** `gilt_fuer` als Text oder Liste, neuer Wert `server`. `Regel.GiltFuer` wird `IReadOnlyList<string>`, gespeicherte Bewertungen mit einem Text bleiben lesbar

- [ ] Tests: Genau DEF-001 bis 005, DEF-007 bis 020 und VER-001 gelten für `citrix-worker` und `server`, sonst keine. Eine Abweichung auf 1 Worker und 1 Server nennt beide getrennt. Eine FSLogix-Regel bleibt neben einem Server ohne Lücke. Worker-Vergleich, Teams, Ballast und Stabilität sind mit und ohne Server gleich. Support-Ende und Zertifikate zählen beide, die Spalte heisst dann «Systeme»
- [ ] Test: Eine Akte ohne Server ergibt denselben Bericht wie vorher, ausser geänderten Regeltexten
- [ ] Rot, umsetzen, grün. In den 20 Regeln «Worker» durch «System» ersetzen, wo der Text beide meint. In `regeln/LIESMICH.md` als «offen» führen, bis Guy sie bestätigt
- [ ] Commit

### Task 7: Abschluss

- [ ] Konzept vom 26.12. (Abschnitte 6, 7, 8), Gesamtplan und `docs/ABNAHME.md` nachführen. Neue Abnahmepunkte: zentraler Lauf an echter Domäne, zuerst ein System, dann mehrere. Vorher und nachher vergleichen, auch `C:\Users` auf den Zielen
- [ ] `dotnet test`, `bash tests/sammler.sh`, `tests/ui/durchlauf.js`, `tests/container.sh` und der Windows-Lauf bei GitHub grün
- [ ] Bilder gegen die fünf Mockups halten, Pull Request fertig beschreiben
- [ ] Guy an eine unabhängige Prüfung erinnern, nicht selbst starten

## Was Guy tun muss

1. Konzept, Plan und Mockups freigeben
2. Die 20 auf Server ausgeweiteten Regeln fachlich bestätigen, spätestens vor dem Merge
3. Den zentralen Lauf auf Testsystemen eines Kunden prüfen, nach schriftlicher Erlaubnis. Sie muss die Ziele nennen
