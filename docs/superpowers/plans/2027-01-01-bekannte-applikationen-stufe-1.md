# Bekannte Applikationen, Stufe 1: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Die App führt alle erkannten Applikationen in einer lokalen Datenbank und warnt pro Kunde, gegliedert nach Applikation.

**Architecture:** Eine Funktion ohne Nebenwirkungen macht aus den gelesenen Systemen eine Liste von Applikationen. Import, Einlesen und Löschen gleichen damit die Tabelle `applikation` im selben Schreibschritt ab. Die neue Seite rechnet Warnungen beim Öffnen mit der vorhandenen Programmprüfung, gespeichert wird davon nichts.

**Tech Stack:** .NET 10, SQLite, JavaScript ohne Rahmenwerk. Keine neuen Pakete

**Spec:** `docs/superpowers/specs/2027-01-01-bekannte-applikationen-design.md`

**Mockups:** `docs/mockups/app/applikationen-1-warnungen.png` bis `applikationen-4-nach-dem-import.png`

**Lieferung:** ein Branch, ein Pull Request, ein Commit pro Task. Merge entscheidet Guy per Karte

**Stand:** von Guy freigegeben am 01.01.2027, Bau mit Opus 5.6

## Global Constraints

- «Der Vergleich ist reine Logik ohne KI.» Der Sammler bleibt unverändert
- Die Tabelle `applikation` nennt weder Kunde noch System noch Version
- Keine neue Verbindung ins Internet
- «Nicht prüfbar» nie als sicher darstellen
- Tests, Demo und Bilder nur mit erfundenen Namen. Schweizer Rechtschreibung, Oberfläche «Sie»
- Befunde, Bericht und Prüfsummen bestehender Bewertungen ändern sich nicht

## Review Focus

1. Kunde gelöscht, dessen Eigenentwicklung den Firmennamen trägt: Der Name steht danach nirgends mehr in der Datei, auch nicht in freien Seiten (Task 2)
2. Zwei verschiedene Applikationen mit ähnlichem Namen werden nicht zusammengefasst, etwa «Beispiel Tool 2024» und «Beispiel Tool 2025» (Task 1)
3. Kaputte oder leere Namen und Hersteller im ZIP: Import gelingt, die Zeile fehlt (Task 1)
4. Akte ohne Bewertung oder ohne gelesene Programme: erscheint mit Grund, nicht als «ohne Warnung» (Task 3)
5. Viele Akten: Die Seite bleibt unter 2 Sekunden (Task 3)

---

### Task 1: Applikationen aus gelesenen Systemen

**Files:** Create `src/AssessmentAssistent/Sicherheit/Applikationsliste.cs`. Modify `Sicherheit/Programmpruefung.cs` (gelesene Programme, `Finde`, `Ist` und KB-Muster intern zugänglich). Test `ApplikationslisteTests.cs`

**Produces:**
- `record Applikation(string Schluessel, string Name, string Hersteller, string? ProduktId, IReadOnlyList<string> Versionen, IReadOnlyList<string> Worker, IReadOnlyList<string> Server)`
- `Applikationsliste.Aus(IReadOnlyList<SystemDaten> systeme, IReadOnlyList<Produkt> produkte) -> IReadOnlyList<Applikation>`, nach Name geordnet
- `Applikationsliste.Kurzname(string name, string version) -> string`. Entfernt `(x64)`, `(x86)`, `64-bit`, `32-bit`, eine Sprachangabe wie `(x64 de)` und die Version nur, wenn sie am Ende steht und dem Feld «Version» entspricht oder dessen Beginn ist
- `Schluessel`: Kurzname und Hersteller in Grossschreibung mit Umlauten, getrennt durch ein Zeichen, das in keinem von beiden vorkommt
- Bekannte Produkte (auch Windows, Office, Teams): `ProduktId` gesetzt, Name aus `programme.yaml`, eine Zeile pro Produkt

- [ ] Tests zu `Kurzname`: `("Beispiel Packer 4.1.0 (x64)", "4.1.0.0")` ergibt `Beispiel Packer`; `("Beispiel Tool 2024", "24.1")` bleibt; `("Beispiel 7", "7.0")` ergibt `Beispiel`; `("4.1.0", "4.1.0")` bleibt, weil sonst nichts übrig ist
- [ ] Tests zu `Aus`: gleiche Applikation auf drei Systemen mit zwei Versionen ergibt eine Zeile mit zwei Versionen und drei Namen; KB-Einträge fehlen; leerer Name fehlt; gleicher Name mit anderem Hersteller ergibt zwei Zeilen; «Beispiel Tool 2024» und «2025» ergeben zwei Zeilen; Windows erscheint als ein Produkt
- [ ] `dotnet test tests/AssessmentAssistent.Tests --filter ApplikationslisteTests` rot, umsetzen, grün, Commit

### Task 2: Datenbank und Abgleich

**Files:** Create `Akten/Applikationen.cs`. Modify `Akten/Schema.sql`, `Akten/Datenbank.cs` (Schemastand 16), `Import/Importe.cs`, `Akten/Aktenablage.cs`, `Weitergabe/Aktenweitergabe.cs`, `Program.cs`, `Demo/DemoDaten.cs`. Test `ApplikationenTests.cs`, `AktenweitergabeTests.cs`

**Produces:**
- Tabelle `applikation(schluessel TEXT PRIMARY KEY, name TEXT NOT NULL, hersteller TEXT NOT NULL, bekannt_seit TEXT NOT NULL)`
- `Applikationen.Aufnehmen(SqliteConnection v, IReadOnlyList<Applikation> gelesen, DateTime am) -> IReadOnlyList<string>`: Namen der neuen. Bestehende behalten ihr Datum
- `Applikationen.Aufraeumen(SqliteConnection v, IReadOnlyList<Produkt> produkte)`: entfernt, was in keiner Akte mehr vorkommt
- `Applikationen.Alle() -> IReadOnlyList<(string Schluessel, string Name, string Hersteller, DateTime BekanntSeit)>`
- `Applikationen.Nachholen(produkte)`: einmal beim Start, wenn die Datenbank von einem älteren Schemastand kommt
- `Importergebnis.NeueApplikationen` (`IReadOnlyList<string>`, init, leer als Vorgabe)

- [ ] Tests: Import nimmt auf und nennt die neuen, ein zweiter Import derselben Applikationen nennt keine; scheitert der Import, bleibt die Tabelle unverändert
- [ ] Test: zwei Kunden, eine gemeinsame und eine eigene Applikation. Nach dem Löschen des einen fehlt nur dessen eigene. Ihr Name steht danach nicht mehr in den Bytes der Datei
- [ ] Tests: dasselbe nach «Import entfernen», nach einem ersetzenden Import und nach einer Kontrolle; abgeschlossene Akten zählen beim Aufräumen als vorhanden
- [ ] Tests: weitergegebene Akte enthält keine Zeile aus `applikation`, Einlesen nimmt ihre Applikationen auf; Datenbank mit Stand 15 holt beim Start nach; Spaltennamen der Tabelle sind genau die vier oben
- [ ] Rot, umsetzen, grün, Commit

### Task 3: Warnungen rechnen

**Files:** Create `Sicherheit/Warnungen.cs`, `Api/ApplikationenApi.cs`. Modify `Sicherheit/Programmpruefung.cs`, `Api/ProgrammeApi.cs`, `Program.cs`. Test `WarnungenTests.cs`, `ApplikationenApiTests.cs`

**Produces:**
- `Programmpruefung.Pruefe(…, DateOnly? stichtag = null)`: ersetzt den Tag des Lesens beim Vergleich. Ohne Angabe bleibt jedes Ergebnis wie heute
- `record Warnung(string ProduktId, string Name, string Gelesen, string BehobenAb, int Luecken, int Ausgenutzt, int SeitDemLesen, IReadOnlyList<string> Worker, IReadOnlyList<string> Server, Schwere? Schwere, bool ImBefund)`. `Schwere` ist leer, solange die Frist läuft
- `record Kundenwarnungen(long AkteId, string Kunde, DateTime? DatenVom, int Applikationen, int NichtPruefbar, IReadOnlyList<Warnung> Warnungen, string? Grund)`
- `GET /api/applikationen/warnungen`, `GET /api/applikationen` (je Zeile `name`, `hersteller`, `geprueft`, `grund`, `neuste`, `bekanntSeit`, `neu`, `kunden`), `GET /api/akten/{id}/applikationen` (Zeilen der Karte in der Akte aus der letzten Bewertung)

- [ ] Tests: Lücke vom Tag nach dem Lesen zählt mit `stichtag`, steht in `SeitDemLesen` und ist nicht `ImBefund`; ohne `stichtag` bleiben Ergebnisse gleich wie vor der Änderung (bestehende Tests unverändert grün)
- [ ] Tests: Reihenfolge Kunden nach höchster Schwere, dann Name. Abgeschlossene fehlen. Ohne Liste, ohne Bewertung oder ohne gelesene Programme steht ein `Grund` und keine Entwarnung
- [ ] Tests: «Installiert bei» zählt jede Akte einmal; `neu` bis und mit 7 Tagen; Gründe «steht nicht in der Sicherheitsliste» und der Hinweis des Produkts
- [ ] Messen mit 20 erfundenen Akten zu je 50 Systemen. Über 2 Sekunden: Ergebnis im Speicher halten, bis sich Bestand oder Liste ändern
- [ ] Rot, umsetzen, grün, Commit

### Task 4: Liste mit unbekannten Produkten

**Files:** Modify `Sicherheit/Sicherheitsliste.cs`, `listen/LIESMICH.md`. Test `SicherheitslisteTests.cs`

- [ ] Test: Liste mit einem zusätzlichen Produkt `PRG-999` wird gelesen, das Produkt fehlt im Ergebnis, die übrigen sind vollständig. Der bisherige Test auf Ablehnung wird dazu umgeschrieben. Ein bekanntes Produkt mit fremder Quelle führt weiterhin zur Ablehnung
- [ ] Rot, umsetzen, grün, Commit

### Task 5: Oberfläche

**Files:** Create `wwwroot/js/16-applikationen.js`. Modify `wwwroot/index.html`, `js/02-rahmen.js`, `js/03-kunden.js`, `js/13-programme.js`, `app.css` nur falls nötig, `demo/daten/*.json`. Test `tests/ui/durchlauf.js`

- [ ] Seitenleiste «Bekannte Applikationen» zwischen «ZIP importieren» und «Regeln». Adressen `#/applikationen` (Warnungen) und `#/applikationen/alle`
- [ ] Beide Ansichten, Karte in der Akte und Meldung nach dem Import gemäss Mockups. Das Häkchen der neuen Karte setzt `nicht-geprueft` und `neuere-version` zusammen
- [ ] Demo: zwei Kunden mit Warnungen, eine Applikation nur bei einem, eine Lücke nach dem Lesetag
- [ ] Durchlauf erweitern: Kunde, darunter Applikation; Suche und Filter; nach dem Löschen eines Demo-Kunden fehlt dessen Applikation; schmales Fenster ohne seitliches Schieben; Bedienung per Tastatur
- [ ] Commit

### Task 6: Abschluss

- [ ] Prüfen: Regelwerk, Anleitungen und `listen/abdeckung.yaml` passen noch. README samt Bildern der betroffenen Seiten erneuern
- [ ] `docs/ABNAHME.md`: Zeile «Zusammenfassen der Applikationen an einer echten Akte prüfen» ergänzen, erste echte Sicherheitsliste abhaken
- [ ] Ganze Tests, Durchlauf und Container, Selbstdurchsicht mit Review Focus
- [ ] Pull Request mit Label `pakete`, Karte zum Merge an Guy mit Erinnerung an die unabhängige Prüfung
