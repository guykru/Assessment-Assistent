# Ereignisse über mehrere Abende Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Die App zählt die Ereignisse vieler Abende in einer Akte zusammen, ohne etwas doppelt zu zählen, und zeigt Lücken als Lücken.

**Architecture:** Jeder Import legt die Ereignisse jedes Systems zusätzlich als «Abend» ab. Beim Lesen der Akte baut `Ereignisverlauf` aus den Abenden eines Systems ein einziges Ereignis-JSON in der bekannten Form. Regeln, Berichte, Präsentation und KI-Analyse arbeiten damit ohne eigenen Umbau. Der Sammler liefert dazu die Anzahl pro Stunde.

**Tech Stack:** .NET 10, SQLite, JavaScript ohne Bibliotheken, PowerShell 5.1

**Spec:** `docs/superpowers/specs/2027-01-02-ereignisse-verlauf-design.md`

## Global Constraints

- Nichts doppelt: Pro Stunde gilt die höchste Zahl aller Abende. Die Summe ist eher zu tief, nie zu hoch.
- Nicht gelesene Zeit ist eine Lücke, nie null Ereignisse.
- Zeitraum 7, 14 oder 30 Tage, ab Werk 14, pro Akte. Aufbewahrung 30 Tage vor dem neusten Abend.
- Ein System mit nur einem Abend verhält sich Wert für Wert wie heute.
- Der Sammler liest nur, keine Namen und Texte zusätzlich. Der Vergleich bleibt reine Logik.
- Texte der App beim «Sie», Schweizer Rechtschreibung.
- Beginn erst, wenn die Behebungen der laufenden Prüfung der App in main sind. Danach main übernehmen und diesen Plan gegen den neuen Code prüfen. Schemastand, Sammler- und Regelversion richten sich nach main.

## Review Focus

- ZIP in beliebiger Reihenfolge importiert: gleiches Ergebnis wie nach Datum (Task 3).
- Worker, deren Protokolle mit jedem Neustart neu beginnen: Tage zählen weiter zusammen, Muster «kurz nach dem Start» kennt alle Starts (Task 2).
- Quelle nur an einem Teil der Abende lesbar oder abgeschnitten: kein falsches «kein Ereignis» (Task 2).
- Neustes ZIP entfernt: Das System fehlt wie heute, seine früheren Abende zählen ab dem nächsten Import wieder. Die Rückfrage sagt es (Task 3).
- Akte aus einer älteren App und Übergabe als Datei: bisherige Ereignisse werden zum ersten Abend, Zeitraum und Abende kommen mit (Task 3).

---

### Task 1: Sammler liefert die Anzahl pro Stunde

**Files:** Modify `sammler/Sammler.ps1` (`Read-Ereignis`, Zeitplanfenster, Version), `sammler/LIESMICH.txt`; Test `sammler/tests/Test-Sammler.ps1`, `sammler/tests/Zeitplanfenster.ps1`

**Produces:** In `Gruppen[]` und `Weitere[]` neu `JeStunde`: Objekt von Ortszeit `yyyy-MM-ddTHH` zu Anzahl, zum Beispiel `{"2026-12-10T14": 3}`.

- [ ] Test zuerst: Attrappe mit 3 Ereignissen um 14 Uhr und 1 um 15 Uhr ergibt genau diese zwei Einträge, die Summe ist `Anzahl`, auch bei mehr als 20 Ereignissen. Test rot
- [ ] Zählen in beiden Schleifen von `Read-Ereignis`. Test grün
- [ ] Hinweis im Zeitplanfenster und in LIESMICH: «Werden die Protokolle jede Nacht gelöscht? Dann täglich und kurz vor dem Löschen lesen.» LIESMICH nennt alle ZIP statt des neusten. Test auf den Text
- [ ] Committen

### Task 2: Abende zusammenzählen

**Files:** Create `src/AssessmentAssistent/Regeln/Ereignisverlauf.cs`; Modify `Ereignisse.cs`, `Zusammenhang.cs`; Test `tests/AssessmentAssistent.Tests/EreignisverlaufTests.cs`

**Produces:** `sealed record Abend(string Beginn, JsonElement Daten)`; `static JsonElement Ereignisverlauf.Zusammen(IReadOnlyList<Abend> abende, DateTime ende, int tage)`; `static IReadOnlyList<Lesezeit> Ereignisverlauf.Gelesen(JsonElement daten)` mit `Lesezeit(DateTime Von, DateTime Bis)`. Das Ergebnis enthält alle bisherigen Felder, dazu `Abende` (Lesezeiten), `Starts` (alle letzten Starts) und je Quelle `TageGelesen`.

Festlegungen:

- Lesezeit eines Protokolls: vom spätesten aus `Von`, `AeltesterEintrag` und, bei `SeitStart`, `LetzterStart` bis `Bis`. `TageGelesen` ist die Länge der Vereinigung dieser Zeiten im Zeitraum, auf Zehntel. `TageGewaehlt` ist der Zeitraum
- Gruppen sind gleich, wenn alle Felder ausser Anzahl, Benutzer, Dauer und Zeiten gleich sind. `Anzahl` ist die Summe der Stundenhöchstwerte, `AnzahlBenutzer` und `MaxMillisekunden` der höchste Wert, `Zeitpunkte` die neusten 20 ohne Wiederholung zwischen den Abenden
- Ohne `JeStunde` (Sammler 1.27 und älter): Überschneidet sich der Abend mit einem neueren, fällt er weg. Beginnt er vor dem Zeitraum und ist nicht der neuste, fällt er weg. Sonst zählt er ganz
- Quelle: gelesen, wenn mindestens ein Abend sie las. Ihre `TageGelesen` zählen nur diese Abende. «Abgeschnitten» bleibt als Grund stehen, sobald es einen zählenden Abend betrifft. `Kuerzestes` nimmt den kleineren Wert aus Protokoll und Quelle
- `SeitStart` gilt nur, wenn es für alle zählenden Abende gilt

- [ ] Tests zuerst, mit erfundenen Abenden:
  - 14 Abende ohne Überschneidung mit je 2 Ereignissen: Anzahl 28, `TageGelesen` Summe der Lesezeiten
  - 3 Abende, die je 14 Tage zurücklesen, mit denselben 5 Ereignissen: Anzahl 5
  - dieselbe Stunde mit 2 und 6: es gilt 6
  - Abend 3 von 5 fehlt: Lücke in den Lesezeiten, `TageGelesen` kleiner
  - 7 Abende zu 24 Stunden ohne Ereignis: «Erfuellt», 7 Abende zu 19 Stunden: «NichtPruefbar» mit «5 von 14 Tagen»
  - alte ZIP überschneidend und nicht überschneidend, alt und neu gemischt, Winterzeit, vertauschte Reihenfolge
  - die Fälle 2 und 3 aus «Review Focus»
- [ ] `Zusammen` umsetzen, `Ereignisse.Seit` zählt mit `JeStunde` genau statt «mindestens», `Zusammenhang.NachStart` liest `Starts`. Alle Tests zu Ereignissen grün
- [ ] Committen

### Task 3: Abende speichern und importieren

**Files:** Modify `Akten/Schema.sql`, `Akten/Datenbank.cs`, `Akten/Aktenablage.cs`, `Import/Importe.cs`, `Api/ImportApi.cs`, `Weitergabe/Aktenweitergabe.cs`; Test `VerlaufimportTests.cs`, bestehende `ImportTests`, `ImportEntfernenTests`, `KontrollimportTests`, `AktenweitergabeTests`

**Produces:** Tabelle `abend(id, import_id → import ON DELETE CASCADE, system, art, beginn, inhalt)`; Spalte `akte.ereignis_tage INTEGER NOT NULL DEFAULT 14`; `Importergebnis.Ergaenzt` (Systeme, von denen nur Ereignisse dazukamen) und `Importergebnis.NichtErreichbar`; `Aktenablage.SetzeZeitraum(long id, int tage)`

- [ ] Tests zuerst:
  - 14 ZIP in zwei Reihenfolgen: gleiche Befunde, Einstellungen vom neusten
  - älteres ZIP: ersetzt nichts, fragt nicht, `Ergaenzt` nennt das System
  - System in einem neuen ZIP ganz ohne Werte: letzter Stand bleibt, `versuch_id` und Grund gesetzt, `NichtErreichbar` nennt es
  - Abende älter als 30 Tage vor dem neusten sind gelöscht, auch im Import ohne weiteren Inhalt
  - Entfernen eines älteren und des neusten ZIP
  - Kontrolle ergänzt die Ereignisse, ersetzt andere Bereiche wie bisher
  - Zeitraum 8 wird abgelehnt, abgeschlossene Akte ebenfalls
  - Update des Schemas und Übergabe als Datei
- [ ] Umsetzen. `LiesSystem` ruft `Ereignisverlauf.Zusammen` ab zwei Abenden auf. `Aufraeumen` behält Importe mit Abenden, `Alle` zeigt sie nicht als Kontrolle. Der Parameter für «älteren Stand ersetzen» entfällt
- [ ] Dauer von 14 Importen mit je 20 Systemen messen. Über 30 Sekunden nur einmal am Schluss bewerten
- [ ] Alle Tests grün, committen

### Task 4: Import mehrerer ZIP und Seite «Ereignisse»

**Files:** Create `wwwroot/js/07-verlauf.js`; Modify `03-kunden.js`, `07-ereignisse.js`, `06-sammler.js`, `app.css`, `index.html`, `Api/EreignisApi.cs`; Test `EreignisApiTests.cs`, `tests/ui/durchlauf.js`, Demo «Muster AG» mit mehreren Abenden

**Produces:** `GET /api/akten/{id}/ereignisse` mit `verlauf`: `null` bei nur einem Abend, sonst `{ tage, von, bis, zeilen: [{ regelId, programm, modul, jeTag }], gelesen: [{ system, tage: [{ tag, stunden }], grund }], luecke }`; `PUT /api/akten/{id}/zeitraum` mit `{ tage }`, bewertet neu

- [ ] API-Tests zuerst: Summe von `jeTag` gleich Anzahl des Befunds, nicht gelesener Tag ohne Null, `luecke` nennt den Median der Stunden zwischen Lesen und Neubeginn ab 1 Stunde
- [ ] Seite nach `docs/mockups/app/verlauf-1-ereignisse.png`. Ein Tag ohne jede Lesung zeigt «–», auch in der Tabelle der Ereignisse. 30 Tage und schmale Fenster scrollen in der Tabelle
- [ ] Import nach `verlauf-2-import.png`: höchstens eine Rückfrage für alle, eine gemeinsame Meldung, Fehler je Datei bleiben sichtbar
- [ ] UI-Durchlauf grün, Bilder ansehen, committen

### Task 5: Texte, Berichte, Abschluss

**Files:** Modify `Berichte/Berichtsinhalt.cs`, `Berichte/Praesentation.cs`, `Ki/Angaben.cs`, README samt Bildern, `docs/ABNAHME.md`, Konzept des Zeitplans (Abschnitt 9)

- [ ] Test zuerst: Bericht und KI-Angaben nennen «aus 14 Abenden, 30.11. bis 13.12.2026», bei einem Abend der Text wie heute
- [ ] Texte mit «gelesenen Tagen» und «neustes ZIP» durchgehen. Regelwerk: Nur Texte prüfen, keine neue Regel. `AbdeckungTests` mit `JeStunde` grün
- [ ] Volle Tests, UI-Durchlauf, Sammlertests, Selbstdurchsicht, Pull Request, Karte zum Merge. Guy an die unabhängige Prüfung erinnern
