# Fünfte Prüfung: 37 Funde beheben

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Alle 37 Funde der Prüfung vom 28.12.2026 (3 hoch, 13 mittel, 21 tief) sind behoben oder, wo nur Guy handeln kann, vorbereitet und beschrieben.

**Architecture:** Die App erhält einen Zugangscode pro Datenordner. Der Starter meldet den Browser damit an, im Container gibt man ihn einmal ein. Alles andere sind Korrekturen an bestehenden Stellen: Sammler, Regeln, Listen, Berichte, Ablauf bei GitHub.

**Tech Stack:** .NET 10, SQLite, JavaScript ohne Rahmenwerk, PowerShell 5.1, GitHub Actions. Keine neuen Pakete

**Spec:** Prüfbericht https://claude.ai/artifact/EKDnv9ANzPQu8U4deDrWRJ und `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`

**Mockups (mit diesem Plan zur Freigabe):** `docs/mockups/app/regeln.png`, `updates-mac.png`, `zugang.png`

**Lieferung:** ein Branch, ein Pull Request, ein Commit pro Task

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.»
- «Einzige Verbindung ins Internet: lesende Abfragen an Microsoft im Modus «Entra ID».»
- «Der Vergleich ist reine Logik ohne KI.»
- «Eigene Schwellenwerte immer als «Erfahrungswert fleXunite» ausweisen.»
- «Keine Geheimnisse im Repository.» Nur erfundene Daten in Tests und Bildern
- Im Zweifel «nicht prüfbar» statt «erfüllt»
- Schon erstellte Berichte bleiben unverändert: Neue Felder fehlen im gespeicherten Inhalt, wenn sie leer sind
- Der Sammler läuft unter Windows PowerShell 5.1 und im Constrained Language Mode
- Schweizer Rechtschreibung, die Oberfläche nutzt «Sie»

## Entscheide

Von Guy bestätigt (28.12.2026): Bau mit Opus 5.6. Das Datum heisst «Stand der Quelle». Azure Files nur über einen privaten Endpunkt.

Annahmen, gelten mit der Freigabe als bestätigt:

| Punkt | Entscheid | Grund und Folge |
|---|---|---|
| Zugangscode (H2, M6) | Einmal pro Datenordner erzeugt, 128 Bit, Datei `zugangscode.txt` nur für den eigenen Benutzer. Nicht pro Start, wie im Prüfbericht vorgeschlagen | Offene Fenster und Lesezeichen überstehen Neustart und Update. Wer die Datei lesen kann, kann auch die Akten lesen |
| Zweiter Benutzer am selben Gerät | Meldung «Die App läuft schon unter einem anderen Benutzer dieses Geräts» statt dessen Akten | Zwei Benutzer gleichzeitig gehen weiterhin nicht: Der Port ist fest |
| Mac im temporären Ordner (H3) | Die App startet trotzdem und zeigt bei «Updates» die Anleitung. Der Prüfbericht schlug vor, gar nicht zu starten | Akten lassen sich auch so bearbeiten, nur Updates gehen nicht. Der Starter ersetzt eine App, die noch aus dem temporären Ordner läuft |
| EVT-010, temporäres Profil (M11) | Regel entfernen. Ereignis 1511 erscheint dann unter «Ohne geprüfte Regel» | Zwei Suchen fanden keine offizielle Seite von Microsoft dazu, nur das Wiki |
| Gruppenrichtlinien (M2) | Im Sammler wählbar, standardmässig aus | Die App bewertet sie nicht. Was nicht gelesen wird, kann keine Namen enthalten. Beim Einschalten werden zusätzlich Pfade bereinigt |
| Ausgenommene Gruppen (T15) | ENT-002 bis ENT-004 werden «nicht prüfbar», wenn eine Richtlinie ganze Gruppen ausnimmt | Der Sammler liest die Mitglieder nicht. Das trifft auch Mandanten, die ihre Notfallkonten in einer Gruppe führen |
| Anwendungen mit hohen Rechten (T14) | Neue Regel ENT-016, Schwere hoch | Quelle von Microsoft: «Workload Identities are not assigned privileged roles». Fachliche Bestätigung durch Guy nötig |
| Schwelle «10-mal» (T12) | Bleibt «im gelesenen Zeitraum». Die Tabelle im Konzept wird angeglichen | Abschnitt 9 des Konzepts sagt es schon so, die App rechnet nie hoch |
| VDA 1912 (T11) | «Älter als alle belegten Versionen», auffällig statt neutral | Eine Seite von Citrix mit dem Datum war nicht erreichbar. Für 7.15 (15.08.2022) und Office 2021 (13.10.2026) gibt es eine |
| Startanleitung (T8) | Aus dem Repository entfernen, bleibt in den Projektdateien | In der Historie bleibt sie öffentlich. Umschreiben der Historie ist nicht Teil dieses Plans |

## Was Guy tun muss

1. Plan und Mockups freigeben
2. **Mac-Abhilfe testen (geht schon mit 0.1.4):** App beenden, im Terminal `xattr -dr com.apple.quarantine "/Applications/Assessment Assistent.app"`, App öffnen. Danach zeigt `ps ax | grep AssessmentAssistent` einen Pfad mit `/Applications` statt `AppTranslocation`. Der Text der Anleitung hängt davon ab
3. **Bei GitHub (M7), nach dem Merge:** Environment `release` mit Pflicht-Freigabe und nur für Tags `v*`, Signierschlüssel dort statt im Repository ablegen, Schutz für `main`. Schritte kommen in `docs/UPDATES.md`
4. Projektanweisungen: «Prüfdatum» durch «Stand der Quelle» ersetzen
5. ENT-016 und die geänderten Texte (DEF-020, FSL-004, FSL-005, VER-001) fachlich bestätigen

## Was offen bleibt

- Notarisierung bei Apple (kostenpflichtiges Entwicklerkonto). Erst sie erspart den Befehl im Terminal
- Eine Freigabe über DFS kann auf Azure Files zeigen, ohne dass der Name es verrät. Steht in `LIESMICH.txt`
- Eine fremde Webseite kann über die Antwortzeit weiterhin vermuten, dass auf dem Port etwas läuft (T7)
- Fachliche Prüfung im Browser auf echtem Windows, in Word und im Mandanten, siehe `ABNAHME.md`

## Review Focus

1. Update von 0.1.4: Die alte App kennt keinen Zugangscode. Der Starter muss sie trotzdem beenden und ersetzen (Task 5)
2. Browser ohne Cookie, etwa ein Lesezeichen: verständliche Seite statt Fehler, kein Kundenname sichtbar (Task 5)
3. Offene Akte aus einer älteren Datenbank ohne gespeicherte Listen: Kapitel «Umgebung und Betrieb» bleibt nutzbar (Task 9)
4. DNS antwortet nicht oder nennt eine private und eine öffentliche Adresse: Der Sammler verbindet nicht (Task 1)
5. ASR-Regeln und Stufen sind verschieden lang oder fehlen: «nicht prüfbar», nie «erfüllt» (Task 6)

---

### Task 1: Sammler bleibt im Netz des Kunden (H1)

**Files:** Modify `sammler/Sammler.ps1` (`Test-ImNetz`, `Get-Auftragsfehler`, `Read-Container`, `Read-Ereignis`), `sammler/LIESMICH.txt`, Test `sammler/tests/Test-Sammler.ps1`, `Attrappen.psm1`, `Befehle.psd1`

**Interfaces:** Produces `Test-PrivateAdresse([string]$Ip) -> bool` (10/8, 172.16/12, 192.168/16, fc00::/7), `Get-Netzfehler([string]$Name, [string]$Was) -> string`, leer heisst erlaubt

- [ ] Tests: `\\konto.file.core.windows.net\profile` mit öffentlicher Adresse, ohne Antwort und mit gemischten Adressen ergibt einen Fehler. Nur `10.1.2.3` ist erlaubt. Worker `vda.example.com` ausserhalb der eigenen Domäne ergibt einen Fehler, `vda01`, `vda01.firma.example` in der Domäne und `192.168.1.5` nicht. Kurzer Name, dessen DNS-Antwort auf `core.windows.net` mit öffentlicher Adresse weist, ergibt einen Fehler
- [ ] `bash tests/sammler.sh` rot
- [ ] Umsetzen mit `Resolve-DnsName` (geht im Constrained Language Mode), Prüfung vor dem Start und nochmals direkt vor dem Verbinden. Meldung: «Azure Files liest der Sammler nur über einen privaten Endpunkt. «…» zeigt ins Internet oder liess sich nicht auflösen.»
- [ ] `bash tests/sammler.sh` grün, Commit

### Task 2: Sammler hält, was die Anleitung verspricht (M1, M2, M3, T1, T2, T3)

**Files:** Modify `sammler/Sammler.ps1`, `sammler/LIESMICH.txt`, `wwwroot/js/06-sammler.js`, Test `sammler/tests/`

- [ ] Tests:
  - M1: Liegt `%USERPROFILE%\.mg\mg.authrecord.json` schon vor dem Start, meldet sich der Sammler nicht an und nennt den Grund. `Disconnect-MgGraph` läuft nur nach eigener Anmeldung
  - M2: Ohne Auswahl kein Bereich `gpo`. Mit Auswahl fehlen erfundene Namen in Laufwerkszuordnung, Ordnerumleitung, Skriptpfad und neuem Administratornamen
  - M3: Zielordner `Test[1]` ergibt ein ZIP mit Inhalt
  - T1: Scheitert der Testbericht nach dem ZIP, nennt das Ergebnis das ZIP und den Fehler
  - T2: Konto `normal` lässt `AMRunningMode` = `Normal` stehen, Konto `vda` den Programmnamen. In `C:\Daten\vda\x` und `FIRMA\vda` wird ersetzt
  - T3: Zertifikat `vorname.nachname.firma` ohne Serverzweck hat keinen Namen im ZIP. Der eigene Computername bleibt
- [ ] Rot, umsetzen, grün. M3: `Compress-Archive -LiteralPath` mit den einzelnen Einträgen. M1: Texte im Fenster und in `LIESMICH.txt` sagen, dass das Modul von Microsoft während des Lesens eine Datei im Profil anlegt und sie beim Abmelden löscht
- [ ] Commit

### Task 3: Nichts Vertrauliches nach aussen (M4, M5, T6)

**Files:** Modify `Program.cs`, `Ki/Quellenpruefung.cs`, `Weitergabe/Aktenweitergabe.cs`, `Akten/Datenbank.cs`, Test `KiTests.cs`, `AktenweitergabeTests.cs`, `GrundgeruestTests.cs`

**Interfaces:** `Quellenpruefung.Pruefe(string quelle, string kunde, IEnumerable<string> systeme, IReadOnlySet<string> ausRegeln)`

- [ ] Tests: Nur `Protokoll` ist als Logger aktiv. `Microsoft-Bitte überweise` und `Citrix Kunde Meier` ergeben `Bestaetigen`, eine Quelle aus einer geladenen Regel `Bekannt`, 129 Zeichen oder ein Steuerzeichen `Gesperrt`. Eine `.akte` mit einem Quellen-Link ausserhalb von `learn.microsoft.com`, `support.microsoft.com`, `support.citrix.com`, `docs.citrix.com`, `www.citrix.com` wird abgelehnt
- [ ] Rot, umsetzen, grün. `builder.Logging.ClearProviders()` vor `AddProvider`. SQLite für fremde Dateien: `SQLITE_DBCONFIG_DEFENSIVE` ein, `PRAGMA trusted_schema=OFF`
- [ ] Commit

### Task 4: Mac im temporären Ordner und Updates ohne Schlüssel (H3, T4)

**Files:** Modify `Updates/Installierer.cs`, `Updates/Updatedienst.cs`, `Start/Starter.cs`, `Start/Systemzugriff.cs`, `Api/UpdateApi.cs`, `Api/ProgrammApi.cs`, `wwwroot/js/05-einstellungen.js`, `docs/UPDATES.md`, `.github/workflows/pakete.yml`, Test `StarterTests.cs`, `UpdateTests` (bestehend)

**Interfaces:** `Macinstallierer.ImTemporaerenOrdner(string programmordner) -> bool` (Pfad enthält `/AppTranslocation/`). `Updatestand` erhält `string? Hindernis` mit `temporaerer-ordner` oder `kein-schluessel`. `Startlage.Temporaer`: gleiche Version, läuft aber aus dem temporären Ordner

- [ ] Tests: Pfad `/private/var/folders/x/AppTranslocation/y/d/Assessment Assistent.app/Contents/MacOS/` ergibt `temporaerer-ordner`. Starter ausserhalb davon beendet eine App in Lage `Temporaer` und startet neu, ein Starter innerhalb nicht (sonst Schleife). Ohne eingebauten Schlüssel lehnt `Aktualisieren` ab, bevor etwas geladen wird
- [ ] Rot, umsetzen, grün. Oberfläche nach `updates-mac.png`
- [ ] Ablauf «Pakete»: Tag `v0.1.*` abbrechen, weil Probebauten so heissen. Anleitung nennt `v0.2.0` als erste Version. Paket für den Apple-Chip auf `macos-15` starten statt nur prüfen
- [ ] Commit

### Task 5: Zugangscode (H2, M6, T7)

**Files:** Create `Zugang.cs`, `wwwroot/zugang.html`, `Api/ZugangApi.cs`. Modify `Program.cs`, `NurLokal.cs`, `Start/Starter.cs`, `Start/Systemzugriff.cs`, `Api/ProgrammApi.cs`, `docker/`, `tests/container.sh`, `paket-mac.sh`, `paket-windows.ps1`, `tests/ui/durchlauf.js`, `AppFactory.cs`. Test `ZugangTests.cs`, `StarterTests.cs`

**Interfaces:** `Zugang(string datenordner)` mit `string Code`, `string Cookiewert`, `string Nachweis(string anfrage)` (HMAC-SHA256), `bool Stimmt(string? cookie)` in konstanter Zeit. `Startlage.FremderBenutzer`. `POST /api/zugang` (Formularfeld `code`). `GET /api/zustand?anfrage=<Zufall>` antwortet ohne Cookie nur mit `app`, `version`, `imContainer`, `nachweis`

- [ ] Tests: Ohne Cookie ergibt jede Adresse unter `/api` 401, ausser `zustand` und `zugang`, und `/` die Zugangsseite. `zustand` ohne Cookie nennt weder `bestand` noch `demo`. Richtiger Code setzt das Cookie (`HttpOnly`, `SameSite=Lax`, im Container 400 Tage, sonst für die Sitzung), falscher ergibt 403. `beenden` geht mit Kopfzeile `X-Zugang`. Die Datei hat unter Unix die Rechte 600. Starter: Falscher `nachweis` ergibt `FremderBenutzer`, fehlt das Feld ganz (0.1.4), gilt `AndereVersion`. Anfrage mit `Sec-Fetch-Site: cross-site` ohne Seitenaufruf bricht die Verbindung ab
- [ ] Rot, umsetzen, grün. Der Starter öffnet eine Datei `oeffnen.html` im Datenordner, die den Code per Formular an die App schickt. So steht er weder in der Adresse noch in der Befehlszeile. Nur `/api/zugang` erlaubt dafür die Herkunft `null`. Antwort mit einer Seite, die auf `/` weiterleitet
- [ ] Skripte für Container, Mac, Windows und Browser melden sich zuerst an. Alle vier grün, soweit hier möglich
- [ ] Commit

### Task 6: Regeln und Entra ID (M9, M11, T13, T14, T15, T16, T18)

**Files:** Create `Regeln/Schutzregeln.cs`, `regeln/entra/ENT-016.yaml`. Modify `Regeln/Bewerter.cs`, `Regeln/Mandant.cs`, `Regeln/RegelLader.cs`, `regeln/`, `regeln/STAND` auf 0.11, `regeln/LIESMICH.md`, Demo-Daten. Delete `regeln/ereignisse/EVT-010.yaml`. Test `EinstellungsregelnTests.cs`, `MandantTests.cs`, `EreignisregelnTests.cs`

**Interfaces:** `Schutzregeln.Ergaenze(SystemDaten) -> SystemDaten` legt `asr/<id>` = `Aus|Blockiert|Protokolliert|Warnt|Nicht eingerichtet` an (Stufen 0, 1, 2, 6, 5). Wahlfreies Regelfeld `quelle_standard`

- [ ] Tests: DEF-020 «erfüllt» nur bei Stufe 1, «abweichend» bei 0, 2, 5 und 6 oder fehlender Regel, «nicht prüfbar» bei ungleich langen Listen, «nicht anwendbar» unter Build 17763. Null globale Administratoren ergibt für ENT-006, 008 und 009 «nicht prüfbar» («Microsoft lieferte keinen globalen Administrator, das kann nicht stimmen»), ENT-007 ebenso. Eine Anwendung als globaler Administrator ergibt ENT-016 «abweichend» mit Namen. Eine ausgenommene Gruppe ergibt ENT-002 bis 004 «nicht prüfbar»
- [ ] Rot, umsetzen, grün. FSL-004 und 005: `quelle_standard: https://learn.microsoft.com/en-us/fslogix/reference-configuration-settings` (nennt 60 und 12). VER-001 zeitlos: «Der erweiterte Support für Windows Server 2016 läuft bis 12. Januar 2027.»
- [ ] Commit

### Task 7: Listen (T11, T17, T10, T21)

**Files:** Modify `listen/support-ende.yaml`, `Auswertungen/Supportende.cs`, `Auswertungen/Betrieb.cs`, `Berichte/Auswertungskapitel.cs`, `wwwroot/js/10-betrieb.js`, Test `ListenTests.cs`, `BetriebTests.cs`, `UmgebungTests` (bestehend)

- [ ] Tests: `7.15.*` ergibt Termin 15.08.2022, `1912.*` steht bei «älter als alle belegten Versionen», `2402.*` bleibt ohne Termin. `Microsoft Office Professional Plus 2021` ergibt 13.10.2026. SUP-011 bis 013 nennen die Bedingung. Grössenklassen tragen in App und Bericht «Einteilung: Erfahrungswert fleXunite». Gruppen `ä`, `b`, `Z` in fester Reihenfolge unabhängig von der Sprache
- [ ] Rot, umsetzen, grün. Hinweis: «Sicherheitsupdates bis 10.10.2028, nur für nicht verwaltete Geräte mit Updates direkt von Microsoft»
- [ ] Commit

### Task 8: Berichte (M8, M10, T9)

**Files:** Modify `Berichte/Berichtsinhalt.cs`, `Berichtstexte.cs`, `PdfBericht.cs`, `WordBericht.cs`, `Praesentation.cs`, `wwwroot/js/04-befunde.js`, `05-einstellungen.js`, `09-umgebung.js`, `11-praesentation.js`, Test `BerichtsinhaltTests.cs`, `PdfBerichtTests.cs`, `PraesentationTests.cs`

**Interfaces:** `Berichtsbereich.UnterSchwelle` (`IReadOnlyList<Regelzeile>?`, fehlt im Inhalt, wenn leer), `Regelzeile.Erfahrungswert` (fehlt, wenn falsch)

- [ ] Tests: 9 Abstürze auf 2 Workern stehen unter «Aufgetreten, aber unter der Schwelle:» mit «9-mal auf 2 Workern», nicht unter «treffen nicht zu». DEF-018 trägt «Erfahrungswert fleXunite» in allen drei Listen, auf «Eine Seite» und in der Präsentation. Berichte sagen «Stand der Quelle: 02.12.2026», nirgends «geprüft am». Ein gespeicherter Bericht von früher behält seine Prüfsumme
- [ ] Rot, umsetzen, grün. Das Feld in den Dateien heisst neu `stand_der_quelle`. In gespeicherten Bewertungen bleibt der Name `GeprueftAm`, damit alte Akten lesbar bleiben
- [ ] Commit

### Task 9: Seite «Regeln» und Listen in der Bewertung (M12, M13)

**Files:** Modify `Api/BefundApi.cs`, `Akten/Bewertungen.cs`, `Akten/Datenbank.cs`, `Akten/Schema.sql`, `Auswertungen/Listen.cs`, `Api/UmgebungApi.cs`, `Berichte/Berichtsinhalt.cs`, `wwwroot/js/03-kunden.js`, `app.css`, Test `BewertungenTests.cs`, `GrundgeruestTests.cs`, `durchlauf.js`

**Interfaces:** `GET /api/regeln` liefert alle Regeln, Ausnahmen, Listen und Fehler. Spalte `bewertung.listen` (JSON, leer bei früheren Bewertungen)

- [ ] Tests: Die Seite zeigt alle 96 Regeln (95 und ENT-016), filtert nach Bereich, sucht in ID und Titel. Eine fehlerhafte Regel steht auf «Regeln», auf der Übersicht und beim Erstellen eines Berichts. Eine geänderte Liste ändert eine bewertete Akte erst mit «Neu bewerten». Frühere Bewertungen ohne Listen nutzen die mitgelieferten
- [ ] Rot, umsetzen, grün. Oberfläche nach `regeln.png`
- [ ] Commit

### Task 10: Ablauf bei GitHub und Unterlagen (M7, T5, T8, T12, T19, T20)

**Files:** Modify `.github/workflows/`, `Dockerfile`, beide `.csproj`, `docs/UPDATES.md`, `docs/ABNAHME.md`, `CLAUDE.md`, Konzept, Gesamtplan. Create `packages.lock.json`. Delete `docs/Assessment-Assistent-Startanleitung.md`

- [ ] M7: Job `release` mit `environment: release`. Schritte für Guy in `UPDATES.md`
- [ ] T5: Lock-Dateien, Bau mit `--locked-mode`, Basis-Abbilder mit Digest. WiX bleibt fest auf 5.0.2: Für Werkzeuge kennt .NET keine Prüfsumme
- [ ] T20: Alle Tests laufen mit `TZ=UTC`, `TZ=America/Los_Angeles` und `TZ=Pacific/Auckland`. Die drei betroffenen Tests zuerst rot zeigen
- [ ] T19, T12: Konzept und Gesamtplan nachführen (Anzahl Termine, öffentlich, ohne Leseschlüssel, Schwelle, «Stand der Quelle»). Alte Teilpläne bleiben, mit einem Satz am Anfang, dass der Leseschlüssel entfallen ist
- [ ] T8: `CLAUDE.md` verweist auf das Konzept statt auf die Startanleitung
- [ ] `ABNAHME.md`: «Unabhängige Prüfung» mit Datum, Anzahl Funde und Pull Request. Neue Punkte: Mac ohne temporären Ordner, zweiter Benutzer, Environment bei GitHub
- [ ] Commit

### Task 11: Abschluss

- [ ] `dotnet test`, `bash tests/sammler.sh`, `tests/ui/durchlauf.js`, `tests/container.sh` grün
- [ ] Bilder der gebauten Seiten gegen die drei Mockups halten
- [ ] Liste aller 37 Funde mit Stelle der Behebung in den Pull Request, Label `pakete` setzen
- [ ] Guy an eine Nachprüfung erinnern, nicht selbst starten

## Zuordnung der Funde

H1: 1 · H2: 5 · H3: 4 · M1, M2, M3: 2 · M4, M5: 3 · M6: 5 · M7: 10 · M8: 8 · M9: 6 · M10: 8 · M11: 6 · M12, M13: 9 · T1, T2, T3: 2 · T4: 4 · T5: 10 · T6: 3 · T7: 5 · T8: 10 · T9: 8 · T10, T11: 7 · T12: 10 · T13 bis T16: 6 · T17: 7 · T18: 6 · T19, T20: 10 · T21: 7
