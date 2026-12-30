# Übrige Ereignisse: Umsetzungsplan (Paket 2)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Jeder Befund zu Ereignissen nennt mögliche Ursache, gemeinsame Ursache und genaue Schritte.

**Architecture:** Der Sammler füllt bestehende Felder der Gruppe (`Code`, `Grund`, `Name`) und ein neues (`Einstufung`). Die App rechnet Ursache und Zusammenhang bei der Bewertung in einer neuen reinen Klasse und speichert sie im `Ergebnis`. Die Oberfläche zeigt sie mit den Bausteinen aus Paket 1.

**Tech Stack:** .NET 10, JavaScript ohne Rahmenwerk, PowerShell 5.1. Keine neuen Pakete

**Spec:** `docs/superpowers/specs/2026-12-30-uebrige-ereignisse-design.md`

**Lieferung:** ein Branch, ein Pull Request, ein Commit pro Task. Danach App und Sammler 1.9

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.»
- «Der Vergleich ist reine Logik ohne KI.»
- «Aus Ereignisprotokollen keine Benutzernamen und Dokumentnamen übernehmen.» Auch keine Pfade, Konten und Namen von Richtlinien
- «Eigene Schwellenwerte immer als «Erfahrungswert fleXunite» ausweisen.»
- Jeder Eintrag in `listen/codes.yaml` braucht `quelle` und `stand_der_quelle`. Die Seite vor dem Eintragen lesen
- Nie «verursacht durch», immer «wahrscheinlich beteiligt, nicht bewiesen»
- `Programm` und `Modul` bleiben, wie sie sind: Sie bestimmen, was zusammen gezählt wird. Status und Anzahl aller Befunde bleiben gleich
- Nur erfundene Daten. Windows PowerShell 5.1 und Constrained Language Mode. Schweizer Rechtschreibung

## Review Focus

- ZIP von Sammler 1.8 und älter: Bewertung läuft, der Befund sagt «Einzelheiten fehlen» (Task 2)
- Defender meldet einen Fund in `C:\Users\erika.muster\...`: Weder Name noch Pfad steht im ZIP (Task 1)
- Fund bereinigt, später derselbe Fund erneut: gilt wieder als «nicht bereinigt», bis eine Aktion danach gelingt (Task 3)
- Auslöser kommt nach dem Ereignis oder auf einem anderen Worker: kein Zusammenhang (Task 3)
- Mehr als 20 Vorkommen: Der Text sagt «von den letzten 20» statt der ganzen Anzahl (Task 3)

### Task 1: Sammler liest die Einzelheiten

**Files:** Modify `sammler/Sammler.ps1` (`$script:Ereignisliste`, `Get-Zeilen`, `Read-Ereignis`, Beschreibung vor dem Start, Version 1.9), `sammler/LIESMICH.txt`. Test `sammler/tests/Attrappen.psm1`, `sammler/tests/Test-Sammler.ps1`, `tests/sammler-windows.ps1`

**Interfaces:** Produces in `ereignis.Gruppen[]`, alles Teil des Schlüssels der Gruppe:

| Ereignis | `Code` | `Grund` | `Name` | `Einstufung` |
|---|---|---|---|---|
| 41 | `0x0000009F` oder leer | `Bluescreen`, `Einschaltknopf`, `keine Angabe` | | |
| 7000, 7001 | `1069` | | bei 7001 der andere Dienst | |
| 1058 | `5` | `Computer`, `Benutzer` | | |
| 2004, 1530 | | | Dateinamen, höchstens 3, mit Komma | |
| 153, 55 | | | `Datenträger 2`, `C:` | |
| 1116 bis 1119, 1008 | `0x80508022` | `Quarantäne`, `Entfernen`, `Bereinigen`, `Zulassen`, `Blockieren`, `andere` | Fund | `niedrig`, `mittel`, `hoch`, `schwerwiegend` |
| 2001, 2003, 3002 | Fehlercode | Update: `Engine` oder `Signaturen` | bei 3002 die Funktion | |
| 5013 | | | Einstellung oder `Ausschluss` | |

Neu in der Liste: `EventLog` 6005 und Defender 1117. Dazu `Get-Feldnummern([string]$Quelle, [int]$Id, [hashtable]$Ziel)`: Hashtable Feldname zu Nummer aus `(Get-WinEvent -ListProvider).Events[].Template`, ein Aufruf je Quelle. Fehlt der Name, bleibt das Feld leer

- [ ] **Step 1:** Tests mit Attrappen. 41 mit `BugcheckCode` 159 ergibt `0x0000009F` und «Bluescreen», mit 0 und `PowerButtonTimestamp` 131728546170882432 «Einschaltknopf», mit 0 und 0 «keine Angabe». 7000 mit `%%1069` ergibt «1069». 1530 mit `\Device\HarddiskVolume1\Users\erika.muster\beispiel.exe` ergibt «beispiel.exe». 1116 mit Fund `Trojan:Win32/Beispiel.A` und Pfad `C:\Users\erika.muster\geheim.docx` übernimmt nur Fund und Stufe. Fund `C:\Users\erika.muster` ergibt leeren `Name`. 5013 mit einem Wert unter `Exclusions\Paths` ergibt «Ausschluss». In keiner Ausgabe steht «erika.muster», «geheim» oder eine SID. Fehlt ein Feldname: leer, keine Lücke
- [ ] **Step 2:** `bash tests/sammler.sh`, erwartet: die neuen Tests scheitern
- [ ] **Step 3:** Umsetzen. Aktion und Stufe über die Nummern der Felder, nicht über den übersetzten Text. Keine Methodenaufrufe auf Ereignissen, sonst scheitert der eingeschränkte Sprachmodus
- [ ] **Step 4:** `tests/sammler-windows.ps1`: Auf Windows gibt es die Feldnamen `BugcheckCode`, `PowerButtonTimestamp`, `Threat Name`, `Severity ID`, `Action ID`, `Error Code`, `ErrorCode`. Wo ein Name fehlt, den Plan mit einer Notiz anpassen und das Feld weglassen
- [ ] **Step 5:** Test bestanden, auch im eingeschränkten Sprachmodus. Commit

### Task 2: Codes mit Titel und Schritten

**Files:** Modify `listen/codes.yaml`, `Auswertungen/Listen.cs` (`Codeeintrag`), `Api/BefundApi.cs`. Test `ListenTests.cs`, `EreignisApiTests.cs`

**Interfaces:** Produces `Codeeintrag` neu mit `string Titel` und `IReadOnlyList<string> Schritte` (beide dürfen leer sein). Neue Werte für `art`: `dienst`, `richtlinie`, `netzanmeldung`, `defender`, `neustart`. `Listen.Code(art, code)` bleibt

Einträge: Dienst 1053, 1058, 1064, 1067, 1068, 1069, 1070, 1075, 1079. Richtlinie 3, 5, 53. Defender 0x80508007, 0x8050800C, 0x80508020, 0x80508022, 0x80508023, 0x80508024, 0x80508025, 0x80508026, 0x80508027, 0x80508029, 0x80508030, 0x80508031, 0x80501004. Neustart `Bluescreen`, `Einschaltknopf`, `keine Angabe`. Netzanmeldung nur Codes, zu denen Microsoft eine Bedeutung nennt

- [ ] **Step 1:** Tests. Jeder neue Eintrag hat Titel, Text, mindestens einen Schritt, `https`-Quelle und Datum. `Code("dienst", "1069")` nennt «Anmeldung des Dienstkontos fehlgeschlagen». Unbekannter Code ergibt null. Doppelte Einträge: Ablehnung beim Laden. Ein ZIP von 1.8 ergibt `EinzelheitenFehlen` true
- [ ] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --filter "ListenTests|EreignisApiTests"`, erwartet: scheitert
- [ ] **Step 3:** Umsetzen, jede Quelle vorher lesen
- [ ] **Step 4:** Test bestanden. Commit

### Task 3: Ursache und Zusammenhang

**Files:** Create `Regeln/Zusammenhang.cs`. Modify `Regeln/Ereignisse.cs` (`Vorkommen` neu mit `Grund`, `Name`, `Einstufung`), `Regeln/Bewerter.cs`. Test Create `ZusammenhangTests.cs`

**Interfaces:** Produces
- `record Ausloeser(string RegelId, int Treffer, int Bekannt, IReadOnlyList<Ablaufschritt> Ablauf)`, `record Ablaufschritt(DateTime Zeit, string Ereignis, int Id, bool Selbst)`
- `record Fund(string Name, string Einstufung, IReadOnlyList<string> Worker, DateTime? Zuletzt, bool Bereinigt, string Aktion, string Code)`
- `record Zusammenhangsbild(IReadOnlyList<Ausloeser> Ausloeser, int NachStart, int Bekannt, IReadOnlyList<Fund> Funde)`
- `Zusammenhang.Rechne(Regel regel, IReadOnlyList<Regel> alle, IReadOnlyList<SystemDaten> worker)`, liefert null ohne Vorkommen
- `Ergebnis.Zusammenhang`

- [ ] **Step 1:** Tests. VDA 1022 um 06:04 und 5719 um 06:02 auf demselben Worker, 2 von 3-mal: Auslöser EVT-031 mit 2 von 3. Abstand 10:00 Minuten zählt, 10:01 nicht. Auslöser danach oder auf anderem Worker: keiner. 1 von 1: kein Auslöser, aber beim Zeitpunkt genannt. Ein Paar, das nicht in der Liste steht: keiner. Start 06:01 und Ereignis 06:06 zählt als «nach dem Start», 06:07 nicht. Fund mit 1117 danach: bereinigt. Fund, 1117, Fund: nicht bereinigt. Fund auf zwei Workern, einer offen: nicht bereinigt. Status und Anzahl der Demo-Akte sind vor und nach dem Umbau gleich
- [ ] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --filter ZusammenhangTests`, erwartet: scheitert
- [ ] **Step 3:** Umsetzen. Die Paare stehen als Tabelle in `Zusammenhang.cs`, wie im Konzept
- [ ] **Step 4:** Test bestanden, danach alle Tests der App. Commit

### Task 4: Anzeige

**Files:** Modify `wwwroot/js/04-ereignisbefund.js`, `app.css`, `Api/BefundApi.cs`, `demo/daten/muster-ag.json`. Test `tests/ui/durchlauf.js`

- [ ] **Step 1:** Durchlauf ergänzen: Neustart, Dienst, VDA und Schadsoftware zeigen, was die Bilder 6 bis 9 zeigen. Der Link führt zum anderen Befund. Fehlt dieser Befund in der Akte oder ist er erfüllt, steht der Text ohne Link. Alte ZIP: «Einzelheiten fehlen, mit Sammler 1.9 neu lesen». Kein waagrechtes Scrollen bei 400, 560 und 960 px
- [ ] **Step 2:** `node tests/ui/durchlauf.js`, erwartet: scheitert
- [ ] **Step 3:** Umsetzen. Reihenfolge: Kopfzeile, Ursache, Zeitpunkte, nächste Schritte, Warum wichtig, Angaben. Alle Werte über `h(...)`, nie als HTML
- [ ] **Step 4:** Durchlauf grün, Bilder mit den Entwürfen vergleichen. Commit

### Task 5: Unterlagen und Abschluss

**Files:** Modify Gesamtkonzept (Abschnitte 6 und 9), `README.md`, `docs/ABNAHME.md` (Felder am echten Worker prüfen)

- [ ] **Step 1:** Unterlagen nachführen
- [ ] **Step 2:** Alle Tests der App, `bash tests/sammler.sh`, `node tests/ui/durchlauf.js`, erwartet: alles grün
- [ ] **Step 3:** Selbstdurchsicht, Pull Request, Merge per Karte. Danach App und Sammler 1.9 bereitstellen. Die unabhängige Prüfung schlägt der Plan nach Paket 3 vor, über alles zusammen
