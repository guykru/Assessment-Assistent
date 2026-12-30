# Ursache von Abstürzen eingrenzen: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ein Befund zu einem Absturz zeigt Zeitpunkte, Einzelheiten, Hinweise auf die Ursache und die nächsten Schritte, bei Outlook bis zum verdächtigen Add-in.

**Architecture:** Der Sammler ergänzt Felder im Bereich `ereignis` und `version`, das Format des ZIP bleibt. Die App rechnet die Eingrenzung bei der Bewertung in einer eigenen reinen Klasse und speichert sie im `Ergebnis`. Die Oberfläche zeigt sie im Befund.

**Tech Stack:** .NET 10, JavaScript ohne Rahmenwerk, PowerShell 5.1. Keine neuen Pakete

**Spec:** `docs/superpowers/specs/2026-12-30-ereignis-details-design.md`

**Voraussetzung:** Der Branch `claude/project-thread-f4wkfq` ist in main. Zuerst main in diesen Branch holen. «weniger als 1 Tag» kommt von dort.

**Lieferung:** ein Branch, ein Pull Request, ein Commit pro Task

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.»
- «Der Vergleich ist reine Logik ohne KI.»
- «Aus Ereignisprotokollen keine Benutzernamen und Dokumentnamen übernehmen.» Von Pfaden bleibt nur der Dateiname
- «Eigene Schwellenwerte immer als «Erfahrungswert fleXunite» ausweisen.»
- Jeder Code in der Liste braucht `quelle` und `stand_der_quelle`. Die Seite vor dem Eintragen lesen
- Nie «verursacht durch», immer «wahrscheinlich beteiligt, nicht bewiesen»
- Nur erfundene Daten. Windows PowerShell 5.1 und Constrained Language Mode
- Schweizer Rechtschreibung

## Review Focus

- ZIP von einem älteren Sammler ohne neue Felder: Import und Bewertung laufen, die Hinweise fehlen ohne Fehler (Task 3)
- Ein Add-in liegt im Profil eines Benutzers: Der Name des Benutzers steht nirgends im ZIP (Task 1)
- Alle Worker stürzen ab: kein Vergleich, der Grund steht da, kein Verdacht aus dem Vergleich (Task 3)
- Zwei Add-ins mit direktem Hinweis: beide erscheinen (Task 3)
- Bluescreen in den ersten Stunden eines kurz gelesenen Workers: bleibt «abweichend» (Task 2)

### Task 1: Sammler liest Einzelheiten

**Files:** Modify `sammler/Sammler.ps1` (`Get-Zeilen`, `Read-Ereignis`, `Read-Version`, Beschreibungen vor dem Start, Version), `sammler/LIESMICH.txt`. Test `sammler/tests/Attrappen.psm1`, `sammler/tests/Test-Sammler.ps1`, `tests/sammler-windows.ps1`

**Interfaces:** Produces im ZIP
- `ereignis.Gruppen[]`: neu `Zeitpunkte` (höchstens 20, neuste zuerst), `ProgrammVersion`, `ModulVersion`, `Name`, `Datei`, `Grund`. Die beiden Versionen, `Datei` und `Grund` gehören zum Schlüssel der Gruppe
- `ereignis.Addins[]`: `Datei`, `Version`, `Hersteller`
- `ereignis.Weitere[]`: neu `Erste`, `Letzte`
- `version.Programme[]`: neu `InstalliertAm` («2026-12-14» oder leer)

- [ ] **Step 1:** Tests mit Attrappen. 25 Abstürze ergeben 20 `Zeitpunkte`, der erste ist gleich `Letzte`. Ereignis 1000 mit `OUTLOOK.EXE`, `16.0.1`, `beispiel-addin.dll`, `1.0` ergibt `ProgrammVersion` «16.0.1» und `ModulVersion` «1.0». Ereignis 45 mit `Location: C:\Users\erika.muster\AppData\beispiel-addin.dll` ergibt `Datei` «beispiel-addin.dll», und «erika.muster» steht nirgends in der Ausgabe. `Disable Reason: This add-in caused Outlook to crash.` ergibt `Grund` «Absturz», `... to close slowly.` ergibt «langsam», `Etwas anderes.` ergibt «nicht eingeordnet». `InstallDate` «20261214» ergibt «2026-12-14», «gestern» ergibt leer
- [ ] **Step 2:** `bash tests/sammler.sh`, erwartet: die neuen Tests scheitern
- [ ] **Step 3:** Umsetzen. Felder von Ereignis 1000: 1 ist die Version des Programms, 4 die des Moduls. `Grund`: `(?i)crash|absturz|abgestürzt` heisst «Absturz», `(?i)slow|langsam` heisst «langsam». `Addins` über `Get-Item` und `VersionInfo`, nur ohne `-Computer`; der Pfad bleibt im Speicher. Nicht lesbare Dateien ergeben leere Felder, keine Lücke. Vor dem Start steht neu: «Add-ins von Outlook: Name, Datei, Version und Hersteller»
- [ ] **Step 4:** Test bestanden, auch im eingeschränkten Sprachmodus. Commit

### Task 2: Ab 7 gelesenen Tagen erfüllt

**Files:** Modify `Regeln/Regel.cs` (`Schwellen`), `Regeln/Ereignisse.cs`, `Akten/Einstellungen.cs`, `Api/EinstellungenApi.cs`, `Berichte/Vorgabetext.cs`, `wwwroot/js/07-ereignisse.js` (`bereichSchwellen`). Test `EreignisseTests.cs`, `EreignisApiTests.cs`

**Interfaces:** Produces `Schwellen.MindestensTage` als `int?`, letzter Parameter, Vorgabe `null`. `Einstellungen.Lesen` setzt 7, wenn nichts gespeichert ist. `null` steht nur in Bewertungen von früher und heisst: ohne diese Schwelle bewertet

- [ ] **Step 1:** Tests mit 30 gewählten Tagen. Kein Ereignis, 6,9 Tage: «NichtPruefbar», Grund «zu wenig gelesen: 6 von 30 Tagen». 7,0 Tage: «Erfuellt». Gewählt 3, gelesen 3: «Erfuellt». 0,5 Tage mit einem Bluescreen: «Abweichend». 0,5 Tage mit 2 Abstürzen unter der Schwelle: «NichtPruefbar». Eingabe 0 oder 31 in den Einstellungen: Ablehnung 400 «Die Mindestdauer muss zwischen 1 und 30 Tagen liegen.»
- [ ] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --filter "EreignisseTests|EreignisApiTests"`, erwartet: scheitert
- [ ] **Step 3:** Umsetzen. Es gilt das Kleinere von `MindestensTage` und den gewählten Tagen, gemessen am kürzesten Protokoll der Regel. Bestehende Tests mit kurzem Zeitraum anpassen, nicht löschen
- [ ] **Step 4:** Test bestanden, danach alle Tests der App. Commit

### Task 3: Eingrenzung

**Files:** Create `Regeln/Eingrenzung.cs`. Modify `Regeln/Bewerter.cs` (`Ergebnis`), `Regeln/Ereignisse.cs`. Test: Create `EingrenzungTests.cs`

**Interfaces:**
- Consumes: Felder aus Task 1, `Schwellen.MindestensTage`
- Produces:
  - `enum Hinweisart { Direkt, Indirekt, Offen, Keiner }`, `record Hinweis(Hinweisart Art, string Text)`
  - `record Verdacht(string Name, string Datei, string Version, string Hersteller, IReadOnlyList<Hinweis> Hinweise)`
  - `record Workerzeile(string System, int Abstuerze, string Addin, string Office, string Windows)`
  - `record Eingrenzungsbild(string Programm, IReadOnlyList<Verdacht> Verdaechtige, IReadOnlyList<Hinweis> Offen, IReadOnlyList<Workerzeile> Vergleich, string OhneVergleich, IReadOnlyList<string> Schritte)`
  - `static Eingrenzungsbild? Eingrenzung.Outlook(IReadOnlyList<SystemDaten> worker, Schwellen schwellen)`
  - `record Vorkommen(string System, string Programm, string Modul, string Code, int Anzahl, int Benutzer, DateTime? Erstes, DateTime? Letztes, IReadOnlyList<DateTime> Zeitpunkte)`
  - `Ergebnis.Eingrenzung` und `Ergebnis.Vorkommen`, beide `init`, nicht geschrieben, wenn leer

- [ ] **Step 1:** Tests mit vier Workern wie in Bild 4: ein Verdächtiger «Beispiel Archiv», Version 3.1.0, Hinweise wörtlich wie im Bild, Vergleich mit 8, 6, 0, 0. Wie in Bild 5: kein Verdächtiger, `Offen` nennt ntdll.dll und «Muster PDF». Dazu: Modul `beispiel-archiv.dll` ohne Ereignis 45 ergibt keinen Verdächtigen und «Add-ins nicht protokolliert». Installiert 8 Tage vor dem ersten Absturz: kein Hinweis zur Installation. Alle vier stürzen ab: `OhneVergleich` ist «Kein Worker ohne Abstürze». Worker ohne Abstürze nur 2 Tage gelesen: er zählt nicht zum Vergleich. ZIP ohne neue Felder: kein Fehler. Zwei Add-ins mit direktem Hinweis: beide, das häufigere zuerst. Kein Absturz von Outlook: `null`
- [ ] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --filter EingrenzungTests`, erwartet: scheitert
- [ ] **Step 3:** Umsetzen nach Abschnitt «Wie die App eingrenzt». Dateinamen ohne Gross- und Kleinschreibung vergleichen. `mscoree.dll` und Module von Windows gelten nie als Datei eines Add-ins. Das Programm zum Add-in ist das mit gleichem Hersteller und gleicher Version, sonst bleibt das Datum leer
- [ ] **Step 4:** Test bestanden, danach alle Tests der App. Commit

### Task 4: Liste der Codes

**Files:** Create `listen/codes.yaml`. Modify `Auswertungen/Listen.cs`, `Api/BefundApi.cs`, `listen/LIESMICH.md`. Test `ListenTests.cs`

**Interfaces:** Produces `record Codeeintrag(string Art, string Code, string Name, string Text, string Quelle, DateOnly GeprueftAm)`, Art «bluescreen» oder «absturz», `Listen.Codes`, `Listen.Code(string art, string code)`. In den Antworten von `/befunde` je Vorkommen `Ursache`

- [ ] **Step 1:** Tests: `Code("bluescreen", "0x0000009f")` und `"0x9F"` liefern beide DRIVER_POWER_STATE_FAILURE. Unbekannter Code liefert `null`. Eintrag ohne `quelle` verhindert das Laden mit der ID im Text
- [ ] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --filter ListenTests`, erwartet: scheitert
- [ ] **Step 3:** Umsetzen. Bluescreen: 0x0A, 0x1E, 0x3B, 0x50, 0x7E, 0x9F, 0xD1, 0xEF, 0x133, 0x139, ausgehend von der [Übersicht](https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-code-reference2). Absturz: 0xC0000005, 0xC0000374. Was sich nicht belegen lässt, bleibt weg
- [ ] **Step 4:** Test bestanden. Commit

### Task 5: Anzeige

**Files:** Modify `wwwroot/js/04-befunde.js`, `07-ereignisse.js`, `app.css`, `Api/EreignisApi.cs`, `demo/daten/muster-ag.json`. Test `tests/ui/durchlauf.js`, `DemoTests.cs`

- [ ] **Step 1:** Demo «Muster AG» um den Fall aus Bild 4 ergänzen. Tests der Oberfläche: Der Befund zeigt «Wahrscheinlich beteiligt, nicht bewiesen», «Beispiel Archiv» und vier Zeilen im Vergleich. Ein erfüllter Befund zu Ereignissen enthält kein Element `.schwere.hoch` und zeigt «nicht aufgetreten». Unbekannter Code: «Zu diesem Code ist keine Ursache hinterlegt.» Alter Befund ohne `vorkommen` zeigt die bisherige Ansicht. Die Präsentation nennt «Beispiel Archiv» nicht
- [ ] **Step 2:** `node tests/ui/durchlauf.js`, erwartet: scheitert
- [ ] **Step 3:** Umsetzen nach den fünf Bildern. Ereignisse ohne Regel zeigen neu «Zuletzt»
- [ ] **Step 4:** Test bestanden, auch bei 560 Pixeln Breite ohne seitliches Rollen der Seite. Commit

### Task 6: Abschluss

- [ ] Gesamtkonzept Abschnitt 6 und 9, `README.md` und `docs/ABNAHME.md` nachführen. Dort offen: Wortlaut von Ereignis 59 am ersten echten ZIP prüfen
- [ ] Alle Tests: App, Sammler, Oberfläche. Bilder mit Demo-Daten
- [ ] Pull Request öffnen. Den Merge entscheidet Guy per Karte
- [ ] Nach dem Merge: neue App-Version (Mac) und neuen Sammler zusammen bereitstellen. Vorher nichts davon (Guy, 30.12.2026: «sammler erst bereitstellen wenn alles erledigt ist»)
