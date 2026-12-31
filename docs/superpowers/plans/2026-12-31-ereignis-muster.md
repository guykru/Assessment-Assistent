# Muster in Ereignissen: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Befunde und Ereignisliste nennen Muster, verbinden Dienstabbrüche mit der Aktualisierung der Gruppenrichtlinien und melden nicht übernommene Einstellungen (4098).

**Architecture:** Der Sammler liefert drei zusätzliche Angaben im Bereich `ereignis`. Die neue reine Klasse `Zeitmuster` rechnet Muster aus Zeitpunkten. `Bewerter` und `OhneGeprueft` speichern sie im Ergebnis, die Oberfläche zeigt sie nur an.

**Tech Stack:** .NET 10, JavaScript ohne Rahmenwerk, PowerShell 5.1. Keine neuen Pakete

**Spec:** `docs/superpowers/specs/2026-12-31-ereignis-muster-design.md`

**Lieferung:** ein Branch, ein Pull Request, ein Commit pro Task. Beginn nach dem Merge von PR 41, weil beide dieselben Dateien ändern. Danach App und Sammler 1.13

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.»
- «Der Vergleich ist reine Logik ohne KI.»
- «Aus Ereignisprotokollen keine Benutzernamen und Dokumentnamen übernehmen.» Vom Ereignis 4098 nur Bereich, Computer oder Benutzer, Name der Richtlinie, Code
- «Eigene Schwellenwerte immer als «Erfahrungswert fleXunite» ausweisen.»
- Nie «verursacht durch», immer «wahrscheinlich beteiligt, nicht bewiesen»
- Status, Anzahl und Schwellen bestehender Befunde bleiben gleich
- Nur erfundene Daten. Windows PowerShell 5.1 und Constrained Language Mode. Schweizer Rechtschreibung

## Review Focus

- ZIP von Sammler 1.12 und älter: Bewertung läuft, Muster aus vorhandenen Zeitpunkten, kein Bezug zu Richtlinien (Task 3)
- Umstellung auf Winterzeit: Zeitpunkte der doppelten Stunde zählen nicht (Task 3)
- Protokoll der Richtlinien reicht 2 Tage zurück, Ereignisse 14: ältere Zeitpunkte zählen weder als Treffer noch als Fehlschlag (Task 3)
- Domänencontroller mit Aktualisierung alle 5 Minuten: kein Bezug (Task 3)
- Einstellung heisst wie ein Benutzer oder Pfad: steht nirgends im ZIP (Task 1)

### Task 1: Sammler 1.13 liest Aktualisierungen, 4098 und mehr Zeitpunkte

**Files:** Modify `sammler/Sammler.ps1` (`$script:Ereignisliste`, `Get-Zeilen`, `Read-Ereignis`, Beschreibung vor dem Start, Version), `sammler/LIESMICH.txt`. Test `sammler/tests/Attrappen.psm1`, `sammler/tests/Test-Sammler.ps1`, `tests/sammler-windows.ps1`

**Interfaces:** Produces im Bereich `ereignis`:
- `Richtlinienlaeufe`: `{ Gelesen: bool, Grund: string, AeltesterEintrag: Zeit oder null, Zeitpunkte: Zeit[] }`, neuste zuerst, höchstens 250
- `Gruppen[]` zu 4098: `Quelle` = Windows-Quelle, `Id` 4098, `Programm` = Bereich ohne «Group Policy » (z. B. `Drive Maps`), `Name` = Richtlinie ohne GUID, `Grund` = `Computer` oder `Benutzer`, `Code` = `0x80070005`
- `Quellen[]`: ein Eintrag je Quelle von 4098, `Ids` = 4098
- `Weitere[].Zeitpunkte`: höchstens 20, neuste zuerst

- [ ] **Step 1:** Tests mit Attrappen, Felder von 4098 in der Reihenfolge der Herstellerseite (Art, Name der Einstellung, Richtlinie, Code). `user`, `erika.muster`, `Muster Laufwerke {11111111-2222-3333-4444-555555555555}`, `0x80070005 Zugriff verweigert` ergibt Programm `Drive Maps`, Name `Muster Laufwerke`, Grund `Benutzer`, Code `0x80070005`. In keiner Ausgabe steht «erika». Code `abc` ergibt leeren Code. Eine fremde Quelle mit ID 4098 bleibt unter `Weitere`. 300 Ereignisse 4006 ergeben die neusten 250. Ausgeschaltetes Protokoll ergibt `Gelesen` false mit Grund, der übrige Bereich bleibt lesbar. 30 gleiche Ereignisse unter `Weitere` ergeben die neusten 20 Zeitpunkte
- [ ] **Step 2:** `bash tests/sammler.sh`, erwartet: die neuen Tests scheitern
- [ ] **Step 3:** Umsetzen. 4098 mit einer einzigen Abfrage (`EventID=4098`), danach nach Quelle zuordnen, damit weit entfernte Worker nicht 21 Abfragen brauchen. Ob es die Quellen gibt, prüft bei null Treffern allein «Group Policy Registry». Zeitpunkte vor dem letzten Start wie bisher über `Read-Protokoll` und `$seit` auslassen
- [ ] **Step 4:** `tests/sammler-windows.ps1`: Beschreibung von 4006 aus `Get-WinEvent -ListProvider 'Microsoft-Windows-GroupPolicy'` enthält «periodic» und «computer». Die 21 Quellen sind registriert, eine fehlende Quelle im Lauf ausgeben. Enthält 4006 die Wörter nicht, den Bezug zu Richtlinien (Task 3, Task 5) weglassen und Guy melden
- [ ] **Step 5:** Tests bestanden, auch im eingeschränkten Sprachmodus. Commit

### Task 2: Regeln EVT-032 und EVT-132 mit Fehlercodes

**Files:** Create `regeln/ereignisse/EVT-032.yaml`, `EVT-132.yaml`. Modify `listen/codes.yaml`, `listen/LIESMICH.md`, `regeln/STAND`, die Klasse `Codeeintrag`, `src/AssessmentAssistent/Api/BefundApi.cs` (`Codeart`, `Codename`). Test `tests/AssessmentAssistent.Tests/EreignisregelnTests.cs`, `ListenTests.cs`

**Interfaces:** Consumes `Gruppen[]` zu 4098. Produces `Codeeintrag.Einstellung = "einstellung"`

- [ ] **Step 1:** Tests. 12-mal `Drive Maps` auf 3 Workern ergibt bei EVT-032 «abweichend», EVT-132 bleibt «nicht anwendbar». Sammler 1.12 ohne Quelle 4098 ergibt «nicht prüfbar». Die Codes 0x80070002, 0x80070003, 0x80070005 und 0x80070035 haben Titel, Text, Schritte, Quelle und Stand. Das Ereignis erscheint nicht mehr unter «Ohne geprüfte Regel»
- [ ] **Step 2:** `dotnet test --filter "EreignisregelnTests|ListenTests"`, erwartet: rot
- [ ] **Step 3:** Umsetzen. Titel «Einstellung aus einer Gruppenrichtlinie nicht übernommen», Schwere mittel, `ab: schwelle`. Quelle und Stand aus dem Konzept. Quellen der Codes vor dem Eintragen lesen, ohne passende Seite den Code weglassen. Regelstand erhöhen
- [ ] **Step 4:** Test grün. Commit

### Task 3: Muster rechnen

**Files:** Create `src/AssessmentAssistent/Regeln/Zeitmuster.cs`. Test `tests/AssessmentAssistent.Tests/ZeitmusterTests.cs`

**Interfaces:** Produces
```csharp
public enum Musterart { Richtlinien, Abstand, Start, Benutzer, Ueberall }
/// <param name="Minuten">Nur bei Abstand, gerundet auf 5, unter 10 Minuten auf 1.</param>
public sealed record Muster(Musterart Art, int Minuten, int Treffer, int Vergleichbar);
public sealed record Musterquelle(string System, int Anzahl, int Benutzer, int NachStart, IReadOnlyList<DateTime> Zeitpunkte);
public static class Zeitmuster
{
    public static IReadOnlyList<Muster> Rechne(IReadOnlyList<Musterquelle> quellen, IReadOnlyList<SystemDaten> systeme, bool server);
    public static (int Treffer, int Vergleichbar) NachRichtlinien(string system, IReadOnlyList<DateTime> zeitpunkte, IReadOnlyList<SystemDaten> systeme);
}
```
`Rechne` erhält je System eine Quelle und liefert alle zutreffenden Muster in der Reihenfolge des Konzepts. Die Anzeige kürzt auf zwei.

- [ ] **Step 1:** Tests, je einer:
  - Abstände 101, 96, 108, 93, 112, 99 Minuten: `Abstand`, 100
  - Abstände 10, 300, 45, 700, 20, 90: kein `Abstand`. Fünf Zeitpunkte im gleichen Abstand: kein `Abstand`
  - 100 Minuten mit einer Lücke von 9 Stunden über Nacht bei 12 Zeitpunkten: `Abstand`, 100
  - Zwei Systeme mit 60 und 100 Minuten: kein `Abstand`
  - 3 von 4 Zeitpunkten 1 Minute nach einem Lauf: `Richtlinien`, Treffer 3, Vergleichbar 4. Ein Zeitpunkt 1 Minute vor dem Lauf zählt nicht. 2 von 2: kein Muster
  - Läufe erst ab gestern, Zeitpunkte von letzter Woche: nicht vergleichbar
  - Läufe alle 5 Minuten: kein `Richtlinien`
  - Zeitpunkt in einer Stunde aus `DoppelteStunden`: nicht vergleichbar
  - Ohne `Richtlinienlaeufe`: kein `Richtlinien`, `Abstand` bleibt
  - Anzahl und Benutzer je 4, 3 und 5 auf drei Workern: `Benutzer`. Bei Benutzer 0 oder bei Servern nicht
  - 4, 5 und 6 Ereignisse auf allen drei gelesenen Workern: `Ueberall`. 2, 5 und 6: nicht. Drei von vier Workern: nicht
- [ ] **Step 2:** `dotnet test --filter ZeitmusterTests`, erwartet: rot
- [ ] **Step 3:** Umsetzen mit den Schwellen des Konzepts als benannte Konstanten. Ausreisser wie Nachtpausen gehören zu den 20 %, die danebenliegen dürfen
- [ ] **Step 4:** Test grün. Commit

### Task 4: Muster im Ergebnis und in der Schnittstelle

**Files:** Modify `src/AssessmentAssistent/Regeln/Bewerter.cs` (`Auffaelligkeit`), `Ereignisse.cs` (`Pruefe`, `OhneRegel`, `OhneGeprueft`), `Zusammenhang.cs`, `Api/EreignisApi.cs`, `Api/BefundApi.cs`, KI-Hinweise nur falls sie `OhneRegel` neu aufbauen. Test `EreignisseTests.cs`, `ZusammenhangTests.cs`, `EreignisApiTests.cs`, `KiHinweiseTests.cs`

**Interfaces:** Consumes `Zeitmuster`. Produces
- `Auffaelligkeit` und `OhneRegel` mit `IReadOnlyList<Muster>? Muster = null`
- `Zusammenhangsbild` mit `Richtlinienbezug? Richtlinien = null`
- `public sealed record Richtlinienbezug(int Treffer, int Vergleichbar, int Minuten, DateTime Von, DateTime Bis, IReadOnlyList<Zeitstrahl> Systeme);`
- `public sealed record Zeitstrahl(string System, IReadOnlyList<DateTime> Laeufe, IReadOnlyList<DateTime> Ereignisse);`

- [ ] **Step 1:** Tests. EVT-022 mit Muster `Richtlinien` ergibt `Richtlinienbezug`, die 12 Stunden enden zur vollen Stunde nach dem neusten Treffer, höchstens 5 Systeme mit den meisten Treffern. Outlook-Abstürze mit demselben Muster ergeben keinen `Richtlinienbezug`, aber das Muster. Gespeicherte Bewertungen ohne das Feld lassen sich lesen. `OhneRegel` nennt `Abstand`. Eine KI-Anfrage enthält weiterhin nur Quelle und ID
- [ ] **Step 2:** `dotnet test --filter "EreignisseTests|ZusammenhangTests|EreignisApiTests|KiHinweiseTests"`, erwartet: die neuen Tests rot
- [ ] **Step 3:** Umsetzen. `Richtlinienbezug` nur bei Regeln mit Service Control Manager 7000, 7001, 7022 oder 7034
- [ ] **Step 4:** Test grün. Commit

### Task 5: Anzeige

**Files:** Modify `wwwroot/js/04-ereignisbefund.js`, `wwwroot/js/07-ereignisse.js`, `wwwroot/app.css`, Daten der Demo. Test `tests/ui/durchlauf.js`

**Interfaces:** Consumes die Felder aus Task 4. Produces `mustertext(muster, wort)` in `01-grundlagen.js`: höchstens zwei Texte aus der Tabelle des Konzepts, mit Komma verbunden

- [ ] **Step 1:** Durchlauf erweitern: Befund «Dienst unerwartet beendet» zeigt «Wahrscheinlich beteiligt, nicht bewiesen», «Aktualisierung der Gruppenrichtlinien», einen Zeitstrahl mit Tabelle für Vorlesehilfen und drei Schritte. Seite «Ereignisse» zeigt «Alle rund 100 Minuten» in beiden Listen. Befund EVT-032 zeigt «Zugriff verweigert» und die Richtlinie. Bei 390 Pixel Breite ragt nichts hinaus
- [ ] **Step 2:** Durchlauf, erwartet: rot
- [ ] **Step 3:** Umsetzen nach den drei Bildern. Zeitstrahl als SVG: Strich für die Aktualisierung, Punkt für das Ereignis, dazu Legende. Jede Schwelle nennt «Erfahrungswert fleXunite», der Abstand von 90 bis 120 Minuten nennt die Seite von Microsoft. Eigene Texte für EVT-032: Bereiche auf Deutsch (z. B. «Laufwerke (Drive Maps)»), unbekannte Bereiche unverändert
- [ ] **Step 4:** Durchlauf grün, Bilder mit den Mockups vergleichen. Commit

### Task 6: Unterlagen und Abschluss

**Files:** Modify `README.md`, `docs/ABNAHME.md`, Konzept Abschnitt zu Ereignissen, `tests/AssessmentAssistent.Tests/SammlerVertragTests.cs`

- [ ] **Step 1:** Vertragstest: Die App liest `Richtlinienlaeufe`, 4098 und `Weitere[].Zeitpunkte` aus einem Lauf des echten Sammlers
- [ ] **Step 2:** `docs/ABNAHME.md`: 4098 mit echtem Benutzer, Bezug zu Richtlinien an einem echten Worker, Lesedauer vorher und nachher
- [ ] **Step 3:** Ganze Prüfung einmal: `dotnet test`, `bash tests/sammler.sh`, Durchlauf, danach Windows-Lauf bei GitHub
- [ ] **Step 4:** Pull Request. Guy bestätigt EVT-032 und EVT-132 vor dem Merge. An die unabhängige Prüfung erinnern
