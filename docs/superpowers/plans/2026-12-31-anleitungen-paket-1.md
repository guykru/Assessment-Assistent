# Anleitungen, Paket 1: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Jeder Befund zu Ereignissen hat eine Anleitung mit Befehlen zum Kopieren und Schritten zum Abhaken.

**Architecture:** Anleitungen liegen als YAML in `anleitungen/` und werden beim Start geladen und geprüft. `Behebungen` speichert Häkchen und die früheren Werte in der Akte. Die Schritte zu bekannten Ursachen ziehen aus der Oberfläche in den Dienst, damit sie eine feste Kennung haben und abhakbar sind.

**Tech Stack:** .NET 10, SQLite, YamlDotNet, JavaScript ohne Rahmenwerk. Keine neuen Pakete. Schemastand neu 11. Sammler und Regeln unverändert

**Spec:** `docs/superpowers/specs/2026-12-31-anleitungen-design.md`, Bilder `docs/mockups/app/anleitung-1` bis `-3`

**Freigabe:** Guy per Karte, 31.12.2026, Bau mit Opus 5.6

**Lieferung:** Beginn nach dem Merge von PR 46 und des Reiters «KI», Branch neu ab main, ein Pull Request, ein Commit pro Task. Der erste enthält Konzept, Plan und Bilder

## Global Constraints

- Die App führt keinen Befehl aus. Jeder Befehl trägt «liest nur» oder «ändert»
- Ein Schritt mit «ändert» braucht `risiko` und `rueckweg`. Ohne beides startet die App nicht, wie bei einem Fehler in `listen/`
- Abgehakt heisst nie «behoben». Paket 1 zeigt höchstens «Kontrolle offen»
- Jede Anleitung nennt mindestens eine Adresse, die `Herstellerseite.Ist` erlaubt, mit `stand_der_quelle` = Tag der gelesenen Kopie
- Reihenfolge und Aufwand: «Erfahrungswert fleXunite». Von Konten speichert die App nur die Anzahl
- Schweizer Rechtschreibung, App-Texte mit «Sie», nur erfundene Daten
- Kontrolle mit Vorher und Nachher ist Paket 2, der Weg nach Herkunft Paket 3

## Review Focus

- Name aus dem ZIP mit `'`, `’`, `$( )`, Zeilenumbruch oder unsichtbarem Zeichen kommt nie in einen Befehl. Dasselbe gilt für Eingaben (Task 5)
- Name mit `*`, `?` oder `[` kommt in keinen Befehl, der ändert, sonst trifft er mehrere Dienste (Task 5)
- Anleitung ändert sich mit einer neuen Version: Häkchen zu Schritten, die es nicht mehr gibt, zählen nicht und stören nicht (Task 3)
- Neuer Import oder neue Bewertung: Häkchen und frühere Werte bleiben. Import von Hand entfernt: Seine früheren Werte sind weg (Task 2)
- Zwei Fenster haken gleichzeitig ab: Beide Häkchen bleiben (Task 2)

## Dateien

| Datei | Aufgabe |
|---|---|
| `anleitungen/*.yaml`, `anleitungen/LIESMICH.md` | Inhalte und Aufbau |
| `src/AssessmentAssistent/Anleitungen/Anleitung.cs` | Datentypen |
| `src/AssessmentAssistent/Anleitungen/AnleitungLader.cs` | Lesen und prüfen |
| `src/AssessmentAssistent/Anleitungen/ErsteSchritte.cs` | Schritte zu bekannten Ursachen, bisher in `04-ereignisbefund.js` |
| `src/AssessmentAssistent/Anleitungen/Anleitungsbild.cs` | Anleitung, erste Schritte und Häkchen zu einem Befund |
| `src/AssessmentAssistent/Akten/Behebungen.cs` | Häkchen und frühere Werte |
| `src/AssessmentAssistent/Api/AnleitungApi.cs` | Endpunkte |
| `src/AssessmentAssistent/wwwroot/js/04-anleitung.js` | Oberfläche und Einsetzen der Werte |

### Task 1: Format und Lader

**Files:** Create `Anleitung.cs`, `AnleitungLader.cs`, `anleitungen/LIESMICH.md`, `anleitungen/vda-registrierung.yaml` (EVT-050). Modify `AssessmentAssistent.csproj` (wie `listen`), `Dockerfile`, `Program.cs`. Test `AnleitungLaderTests.cs`

**Interfaces, Produces:**

```csharp
public enum Phase { Vorbereiten, Ursache, Beheben, Pruefen }
public enum Befehlsart { Liest, Aendert }
public sealed record Folge(string Wenn, string Dann, string? Weiter);          // Weiter: Kennung eines Schritts derselben Anleitung
public sealed record Eingabe(string Name, string Text);
public sealed record Anleitungsschritt(string Id, Phase Phase, string Titel, string? Text, string? Befehl, Befehlsart? Art, IReadOnlyList<Eingabe> Eingaben,
    string? Erwartet, IReadOnlyList<Folge> Folgen, string? Risiko, string? Rueckweg, string? NurFuer);   // «worker», «server» oder leer
public sealed record Anleitungsquelle(string Adresse, DateOnly Stand);
public sealed record Anleitung(string Id, IReadOnlyList<string> Regeln, string? Einleitung, string Hersteller, IReadOnlyList<Anleitungsschritt> Schritte, IReadOnlyList<Anleitungsquelle> Quellen)
{ public Anleitung FuerServer(); }                                              // wie Codeeintrag.FuerServer, lässt Schritte «worker» weg
public sealed record Anleitungen(IReadOnlyList<Anleitung> Alle) { public Anleitung? Zu(Regel regel); public static Anleitungen Laden(string ordner); }
```

Platzhalter in `befehl`: `{system}`, `{dienst}`, `{programm}` und jeder Name aus `eingaben`. Sie stehen immer allein, nie in Anführungszeichen. PowerShell, eine Zeile je Befehl.

Lesende Befehle, abschliessend: `Get-…`, `Test-NetConnection`, `Test-ComputerSecureChannel` ohne `-Repair`, `Resolve-DnsName`, `gpresult`, `w32tm /query`, `nltest /sc_query`, `nltest /dsgetdc`, `chkdsk` ohne Schalter. Dazu gilt die Sperrliste `Aendernd` aus `RegelLader`. Beides in eine gemeinsame Klasse `Lesebefehl.Ist(string)` ziehen, die auch `pruefbefehl` nutzt.

- [ ] Tests schreiben: `Mitgelieferte_laden`; `Aendern_ohne_Risiko_oder_Rueckweg`; `Aendernder_Befehl_als_liest` (`Remove-Item x`, `chkdsk C: /f`, `Test-ComputerSecureChannel -Repair`, `Get-Item x; Stop-Service y`); `Sprung_zu_unbekanntem_Schritt`; `Doppelte_Kennung`; `Unbekannter_Platzhalter`; `Platzhalter_in_Anfuehrungszeichen`; `Fremde_Quelle`; `Regel_in_zwei_Anleitungen`; `Unbekanntes_Feld`. Jeder Fehler ist eine `InvalidDataException`, die Datei und Grund nennt
- [ ] Test `Jede_Ereignisregel_hat_eine_Anleitung` schreiben, mit einer Liste der noch fehlenden Regeln im Test. Sie ist am Ende von Task 8 leer
- [ ] `dotnet test tests/AssessmentAssistent.Tests --filter AnleitungLader`, erwartet: rot
- [ ] Umsetzen, `vda-registrierung.yaml` nach Bild 2 und den Seiten CTX133769 und CTX136668
- [ ] Derselbe Lauf grün, dazu `--filter RegelLader`, Commit

### Task 2: Häkchen und frühere Werte speichern

**Files:** Create `Behebungen.cs`. Modify `Schema.sql`, `Datenbank.cs` (Schemastand 11), `Importe.cs` (Entfernen), `Aktenweitergabe.cs`. Test `BehebungenTests.cs`, `AktenweitergabeTests.cs`, `ImportEntfernenTests.cs`

```sql
CREATE TABLE IF NOT EXISTS behebung(
  akte_id INTEGER NOT NULL REFERENCES akte(id) ON DELETE CASCADE, regel_id TEXT NOT NULL, begonnen TEXT NOT NULL, PRIMARY KEY(akte_id, regel_id));
CREATE TABLE IF NOT EXISTS behebung_schritt(
  akte_id INTEGER NOT NULL, regel_id TEXT NOT NULL, schritt TEXT NOT NULL, am TEXT NOT NULL, PRIMARY KEY(akte_id, regel_id, schritt),
  FOREIGN KEY(akte_id, regel_id) REFERENCES behebung(akte_id, regel_id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS behebung_vorher(
  akte_id INTEGER NOT NULL, regel_id TEXT NOT NULL, system TEXT NOT NULL, rolle TEXT NOT NULL, wert TEXT NOT NULL, gelesen TEXT NOT NULL, import_sha256 TEXT NOT NULL,
  PRIMARY KEY(akte_id, regel_id, system, rolle), FOREIGN KEY(akte_id, regel_id) REFERENCES behebung(akte_id, regel_id) ON DELETE CASCADE);
```

`wert`: gelesener Wert, bei Ereignissen die Anzahl, bei `Einzelheiten` nur deren Anzahl. `import_sha256` statt einer Nummer: Ersetzt ein neues ZIP den Import, gibt es die Nummer nicht mehr.

**Interfaces, Produces:**

```csharp
public sealed record Vorher(string System, string Rolle, string Wert, DateTime Gelesen);
public sealed record Behebung(DateTime Begonnen, IReadOnlyDictionary<string, DateTime> Erledigt, IReadOnlyList<Vorher> Vorher);
public sealed class Behebungen(Datenbank db)
{
    public Behebung? Hole(long akteId, string regelId);
    public IReadOnlyDictionary<string, Behebung> Alle(long akteId);
    public void Setze(long akteId, string regelId, string schritt, bool erledigt);  // erstes Häkchen legt «behebung» und «vorher» an
    public void Neu(long akteId, string regelId);                                    // löscht alles zur Regel
}
```

- [ ] Tests schreiben: `Erstes_Haekchen_merkt_sich_die_Werte`; `Zweites_aendert_sie_nicht`; `Loesen_behaelt_den_Beginn`; `Neu_loescht_alles`; `Nur_bei_abweichendem_Befund` (409); `Abgeschlossene_Akte` (409); `Neuer_Import_behaelt_Haekchen_und_Werte`; `Entfernter_Import_loescht_seine_Werte`; `Konten_nur_als_Anzahl` (kein Kontoname in der Datei); `Gleichzeitig_beide_Haekchen`; `Kunde_loeschen_loescht_alles`; `Akte_mit_Schemastand_10_oeffnet`
- [ ] Weitergabe: Rundreise mit Häkchen. Abgelehnt werden ungültige Zeit, `schritt` ausserhalb `^[a-z0-9-]{1,80}$`, `import_sha256` ohne 64 Hexzeichen
- [ ] `dotnet test … --filter "Behebungen|Aktenweitergabe|ImportEntfernen"` rot, umsetzen, grün, Commit

### Task 3: Bekannte Ursachen zuerst, Anleitung zusammensetzen

**Files:** Create `ErsteSchritte.cs`, `Anleitungsbild.cs`, `AnleitungApi.cs`. Modify `BefundApi.cs`, `Program.cs`. Test `ErsteSchritteTests.cs`, `AnleitungApiTests.cs`

**Interfaces, Produces:**

```csharp
public sealed record ErsterSchritt(string Id, string Text, string? RegelId, string? Gruppe);   // RegelId: Link zum anderen Befund. Gruppe: Neustartart mit Workern
public static class ErsteSchritte { public static IReadOnlyList<ErsterSchritt> Zu(Befund befund, Listen listen, IReadOnlyDictionary<string, Befund> alle); }
public enum Fortschrittsstand { NichtBegonnen, Begonnen, KontrolleOffen }
public sealed record Fortschritt(int Erledigt, int Gesamt, Fortschrittsstand Stand);
// GET    /api/akten/{id}/anleitungen/{regelId}  → { Anleitung, Zuerst, Werte: { system, dienst, programm }, Systeme, Erledigt, Begonnen, Fortschritt }, 404 ohne Anleitung
// PUT    /api/akten/{id}/anleitungen/{regelId}/schritte/{schritt}  { erledigt } → 204, 404 bei unbekanntem Schritt
// DELETE /api/akten/{id}/anleitungen/{regelId}  → 204
// GET    /api/akten/{id}/befunde: jeder Befund bekommt «Fortschritt», leer ohne Anleitung
```

- `ErsteSchritte` übernimmt Texte und Reihenfolge aus `outlookansicht`, `schritteZurUrsache`, `richtlinienansicht`, `codeansicht`, `neustartansicht`, `fundansicht`. Der Wortlaut bleibt gleich. Kennung aus Art, Code der Liste und Nummer, zum Beispiel `zuerst-dienst-1069-1`, nie aus Text oder Namen im ZIP. Erste Schritte zählen als `Beheben`
- Gibt es keine erste Ursache, bleibt die Liste leer. Die Massnahme steht dann schon in der Anleitung
- Letzter Schritt jeder Anleitung ist fest `kontrolle`, er zählt in `Gesamt`
- `KontrolleOffen` bei Ereignissen: mindestens ein Schritt `Beheben` und einer `Pruefen` abgehakt, `kontrolle` offen

- [ ] Tests schreiben: je Quelle ein Fall mit genau den heutigen Texten (Outlook mit und ohne Verdacht, Dienst 1069, Richtlinie, Neustart mit zwei Arten, Fund offen, gemeinsame Ursache); `Kennung_ohne_Namen_aus_dem_ZIP`; `Server_bekommt_Texte_fuer_Server`; `Veraltetes_Haekchen_zaehlt_nicht`; `Kontrolle_offen_nach_Beheben_und_Pruefen`; `Nur_Ursache_abgehakt_ist_begonnen`; `Unbekannter_Schritt_404`; `Fremde_Akte_404`
- [ ] `--filter "ErsteSchritte|AnleitungApi"` rot, umsetzen, grün, Commit

### Task 4: Anleitung im Befund und Fortschritt in den Listen

**Files:** Create `04-anleitung.js`. Modify `index.html`, `04-befunde.js`, `04-ereignisbefund.js` (Schrittlisten entfernen, sobald eine Anleitung da ist), `04-aufgaben.js` (Spalte «Anleitung»), `app.css`. Test `tests/ui/anleitung.js`, eingebunden wie `ki-analyse.js`, läuft auch mit `NUR=anleitung`

**Interfaces, Produces:** `anleitungsansicht(akte, x, auswertung)` und `fortschrittstext(f)` → «nicht begonnen», «2 von 6 Schritten», «Kontrolle offen»

- Phasen als Überschriften «Bekannte Ursache», «Vorbereiten», «Ursache finden», «Beheben», «Prüfen», «Kontrolle», leere fallen weg
- «Rückgängig machen» sammelt alle `rueckweg`. Lautet einer `keiner`, steht «Lässt sich nicht rückgängig machen» vor dem Schritt
- «Warum wichtig» bleibt, die Massnahme bleibt bei eigenem Text des Beraters sichtbar
- Häkchen speichern ohne Neuaufbau der Seite, Fokus und Scrollstand bleiben. Schlägt es fehl, springt das Häkchen zurück und die Meldung steht daneben
- Nicht abweichende Befunde und Regeln ohne Anleitung sehen aus wie heute

- [ ] Durchlauf schreiben: Befund öffnen, zwei Schritte abhaken, neu laden, beide noch da, Liste zeigt die Zahl; Sprung einer Folge setzt den Fokus auf den Schritt; Auswertung klappt nach dem ersten Häkchen zu; «Von vorne beginnen» fragt nach; abgeschlossene Akte ist gesperrt; alles mit der Tastatur bedienbar; bei 390 Pixeln kein waagrechtes Scrollen
- [ ] `cd tests/ui; NUR=anleitung node durchlauf.js` rot, umsetzen nach Bild 1 und 2, grün, Commit

### Task 5: Befehle und Angaben zum Kopieren

**Files:** Modify `04-anleitung.js`, `app.css`. Test `tests/ui/anleitung.js`

**Interfaces, Produces:** `befehlstext(befehl, art, werte)` → `{ text, fehlt: [{ name, wert }] }`

- Ein Wert steht als `'Wert'` im Befehl. Nicht eingesetzt wird er, wenn er leer oder länger als 200 Zeichen ist, ein Zeichen aus `'"` oder `‘’‚‛“”„` enthält, ein Steuer- oder unsichtbares Zeichen (`\p{C}`, `\p{Zl}`, `\p{Zp}`), oder bei «ändert» eines aus `*?[]`. Dann steht `<Dienst>` im Befehl, der Wert daneben, und «Kopieren» ist gesperrt mit dem Satz «Zuerst den Platzhalter von Hand ersetzen.»
- Für «Kopieren» den Text markieren, wenn die Zwischenablage gesperrt ist
- «Angaben kopieren»: Ereignisse, Anzahl, Zeitpunkte, Versionen, Codes und abgehakte Prüfungen. Davor der Satz «Enthält Namen Ihrer Systeme. Vor dem Weitergeben prüfen.»

- [ ] Tests über `page.evaluate`: `Beispieldienst` → `'Beispieldienst'`; `a'b`, `a’b`, `a„b`, Zeilenumbruch, U+202E, leer und 201 Zeichen → Platzhalter; `$(calc)` → `'$(calc)'`; `a*` bei «liest» eingesetzt, bei «ändert» Platzhalter
- [ ] Durchlauf: Eingabe ändert den Befehl, nichts davon steht nach dem Neuladen noch da; Zwischenablage enthält genau den angezeigten Text
- [ ] Rot, umsetzen, grün, Commit

### Task 6 bis 8: Texte zu den Ereignissen

**Files:** Create je eine Datei in `anleitungen/`. Test `AnleitungLaderTests.cs`

Jede Anleitung: 2 bis 5 Prüfungen, die schnellste zuerst, jede mit `erwartet` oder `folgen`; mindestens ein Schritt `beheben` und einer `pruefen`. Jeden Befehl und jede Aussage auf der Herstellerseite nachlesen, zuerst auf der Quelle der Regel. Was dort nicht steht, fehlt in der Anleitung oder steht als «Erfahrungswert fleXunite» im Text.

| Task | Anleitung | Regeln | Prüfungen beginnen bei |
|---|---|---|---|
| 6 | `programm-absturz` | EVT-001, 101 | Modul und Version |
| 6 | `dotnet-absturz` | EVT-002, 102 | Aufrufliste im Ereignis |
| 6 | `outlook-addin` | EVT-003 | Grund der Abschaltung |
| 6 | `outlook-web-addin` | EVT-004 | Betroffenes Add-in |
| 6 | `profil-in-gebrauch` | EVT-011 | Programm, das das Profil hält |
| 6 | `profil-nicht-ladbar` | EVT-012 | Rechte an der Datei |
| 6 | `unerwarteter-neustart` | EVT-020, 120 | Stoppcode oder harter Neustart |
| 6 | `bluescreen` | EVT-021, 121 | Stoppcode und neue Treiber |
| 7 | `dienst-beendet` | EVT-022, 122 | Zustand des Dienstes |
| 7 | `dienst-startet-nicht` | EVT-023, 123 | Fehlercode, Dienstkonto |
| 7 | `speicher-knapp` | EVT-024, 124 | Grösste Verbraucher |
| 7 | `datentraeger-wiederholt` | EVT-025, 125 | Last und Controller |
| 7 | `dateisystem` | EVT-026, 126 | Sicherung, dann `chkdsk` lesend |
| 7 | `dienst-antwortet-nicht` | EVT-027, 127 | Auslastung beim Start |
| 7 | `gpo-nicht-lesbar` | EVT-030, 130 | Namensauflösung, SYSVOL |
| 7 | `kein-domaenencontroller` | EVT-031, 131 | Zeitpunkt nach dem Start |
| 7 | `gpo-einstellung` | EVT-032, 132 | Bereich, Richtlinie, Code |
| 8 | `schadsoftware` | EVT-040, 140 | Ergebnis der Bereinigung |
| 8 | `schadsoftware-aktion` | EVT-041, 141 | Signaturen, neuer Scan |
| 8 | `defender-update` | EVT-042, 142 | Quelle der Updates, Netz |
| 8 | `echtzeitschutz` | EVT-043, 143 | Zweiter Virenschutz, Richtlinie |
| 8 | `manipulationsschutz` | EVT-044, 144 | Wer die Einstellung ändert |
| 8 | `bereinigung-teilweise` | EVT-045, 145 | Schutzverlauf |
| 8 | `vda-verbindung` | EVT-051 | Netz zum Controller |

- [ ] Task 6: Texte schreiben, Regeln aus der Liste im Test streichen, `--filter AnleitungLader` grün, Commit
- [ ] Task 7: ebenso
- [ ] Task 8: ebenso, die Liste ist leer. Dazu `demo/anleitungen/` mit drei erfundenen zu DEMO-Regeln (Absturz, Dienst, VDA), `DemoTests` grün, Commit

### Task 9: Bestätigung, Unterlagen, Abschluss

**Files:** Modify `README.md`, `docs/ABNAHME.md` (drei Anleitungen am echten System), `docs/bilder/`. Create `/mnt/project-files/unterlagen/Anleitungen-Ereignisse.md`

- [ ] Alle 25 Texte in einer lesbaren Liste für Guys fachliche Bestätigung ausgeben, mit Quelle und jedem Befehl, der ändert, hervorgehoben
- [ ] Bilder der App mit Demo-Daten erzeugen und ansehen, Breiten 1280 und 390
- [ ] Einmal ganz: `dotnet test`, `node durchlauf.js`, Ausgabe in eine Datei. Erwartet: 0 fehlgeschlagen
- [ ] Commit, Push, Pull Request. Merge und Bestätigung der Texte per Karte. An die unabhängige Prüfung erinnern
