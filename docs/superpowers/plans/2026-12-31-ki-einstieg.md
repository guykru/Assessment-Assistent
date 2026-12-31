# KI einfacher finden: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ein Reiter «KI» in der Kundenakte zeigt, was zum Einschalten fehlt, und führt mit einem Klick zu jeder Vorschau.

**Architecture:** Eine neue lesende Klasse `KiEinstieg` sammelt Stand, Befunde und Ereignisse aus vorhandenen Klassen. Ein neuer Endpunkt setzt beide Zustimmungen in einem Schritt. Die Oberfläche bekommt einen Zustimmungskasten, den Reiter, Befund und «Ereignisse» gemeinsam nutzen. Senden bleibt unverändert.

**Tech Stack:** .NET 10, SQLite, JavaScript ohne Rahmenwerk. Keine neuen Pakete, Schemastand bleibt 10

**Spec:** `docs/superpowers/specs/2026-12-31-ki-einstieg-design.md`, Bilder `docs/mockups/app/ki-einstieg-1` bis `-4`

**Lieferung:** Beginn nach dem Merge von PR 45, Branch neu ab main, eigener Pull Request. Ein Commit pro Task. Der erste enthält Konzept, Plan und Bilder

## Global Constraints

- Keine Übertragung ohne Vorschau, Häkchen, Schlüssel und passende Zustimmung. Die Prüfungen in `KiAnalysen` und `KiHinweise` bleiben unverändert
- Beide Zustimmungen bleiben getrennte Spalten mit eigenem Datum. Kein Häkchen ist vorab gesetzt, ausser es ist schon gespeichert
- Keine echte KI-Anfrage in Tests, nur erfundene Daten
- Schweizer Rechtschreibung, App-Texte mit «Sie». «KI-Vermutung, nicht geprüft» bleibt überall

## Review Focus

- Eine Zustimmung bleibt, die andere ändert sich: Das Datum der unveränderten bleibt stehen (Task 1)
- Akte abgeschlossen: Widerruf geht, Erteilen nicht, auch nicht zusammen mit einem Widerruf (Task 1)
- Akzeptierter oder nicht mehr abweichender Befund mit Analyse bleibt auffindbar, zählt aber nicht in der Zahl (Task 2)
- Sprung aus dem Reiter öffnet die Vorschau, überträgt aber nichts. Neu laden derselben Adresse auch nicht (Task 4)
- 390 Pixel Breite: sechs Reiter ohne waagrechtes Scrollen der Seite (Task 3)

### Task 1: Beide Zustimmungen in einem Schritt

**Files:** Create `src/AssessmentAssistent/Akten/KiZustimmungen.cs`. Modify `Api/KiApi.cs`, Registrierung neben `KiHinweise`. Test `tests/AssessmentAssistent.Tests/KiZustimmungenTests.cs`

**Interfaces:** Produces `KiZustimmungen.Setze(long akteId, bool hinweis, bool analyse)` und `PUT /api/akten/{id}/ki-zustimmungen` mit `{ hinweis, analyse }`, Antwort 204. `SetzeZustimmung` in `KiHinweise` und `KiAnalysen` samt den zwei alten Endpunkten entfallen am Ende von Task 4, bis dahin bleiben sie.

- [ ] Tests schreiben: `Beide_in_einem_Schritt` (beide erlaubt, beide Daten gesetzt); `Unveraenderte_behaelt_ihr_Datum`; `Widerruf_loescht_das_Datum`; `Abgeschlossene_Akte_nimmt_nur_Widerruf` (409, bei gemischter Eingabe bleibt alles wie zuvor); `Unbekannte_Akte` (404)
- [ ] `dotnet test tests/AssessmentAssistent.Tests --filter KiZustimmungen`, erwartet: rot
- [ ] Umsetzen: eine Schreibtransaktion, nur geänderte Spalten schreiben
- [ ] Derselbe Lauf grün, Commit

### Task 2: Was der Reiter zeigt

**Files:** Create `src/AssessmentAssistent/Akten/KiEinstieg.cs`. Modify `Api/KiApi.cs`, `Akten/Uebersicht.cs` (`Aktenkopf` bekommt `int Ki`). Test `KiEinstiegTests.cs`, `UebersichtTests.cs`

**Interfaces:** Consumes `Angaben.Moeglich(Ergebnis)`, `Bearbeitungen.Befunde(id)`, `KiHinweise.Offene(id)`. Produces `GET /api/akten/{id}/ki`:

```csharp
public sealed record KiBefund(string RegelId, string Titel, string Schwere, int Anzahl, int Systeme, bool Moeglich, bool Akzeptiert, DateTime? AnalyseVom);
// Antwort: { Akte, SchluesselVorhanden, SchluesselAenderbar, Demo, Befunde: KiBefund[], Ereignisse: OffenesEreignis[] }
```

- [ ] Tests schreiben: `Nur_abweichende_Befunde_zu_Ereignissen`; `Nach_Schwere_dann_Anzahl`; `Akzeptierter_ohne_Analyse_fehlt`; `Analyse_bleibt_auffindbar_wenn_der_Befund_nicht_mehr_abweicht` (`Moeglich` falsch); `Kopf_zaehlt_dieselben` (Zahl im Kopf = Befunde mit `Moeglich` und nicht `Akzeptiert`); `Ohne_Daten_leer`; `Schluessel_nie_in_der_Antwort`
- [ ] Mit `--filter "KiEinstieg|Uebersicht"` rot sehen, umsetzen, grün, Commit

### Task 3: Reiter mit Einrichten und Bereit

**Files:** Create `wwwroot/js/15-ki.js` (`seiteKi`, `zustimmungskasten`), Modify `index.html` (Skript nach `14-systeme.js`), `02-rahmen.js` (Adresse `/akte/:id/ki`), `03-aktenkopf.js` (Reiter «KI» zwischen Systeme und Bericht), `07-ereignisse.js` (Schlüsselfeld aus `bereichKi` herauslösen), Stildatei. Test `tests/ui/ki-einstieg.js`, eingebunden wie `ki-analyse.js`, läuft auch mit `NUR=ki`

**Interfaces:** Produces `zustimmungskasten(akte, fertig, abbrechen)` und `schluesselfeld(fertig)`. `fertig` läuft nach dem Speichern.

- [ ] Durchlauf schreiben: Reiter ohne Schlüssel zeigt Schritt 1 mit Feld; Schlüssel eintragen; «Zustimmung liegt vor» ist ohne Häkchen gesperrt und keines ist gesetzt; nur «Befunde analysieren» wählen; Liste erscheint, bei den Ereignissen steht der Satz mit «Zustimmung ändern»; zweite Zustimmung ergänzen; widerrufen. Bei 390 Pixel kein waagrechtes Scrollen. `kiAnfragen.length` bleibt 0
- [ ] `cd tests/ui; NUR=ki node durchlauf.js` rot sehen, umsetzen nach Bild 1 bis 3, grün, Commit

### Task 4: Direkt zur Vorschau, Zustimmung im Befund

**Files:** Modify `07-ki-analyse.js`, `07-ereignisse.js`, `04-befunde.js` (Angabe `ki` in der Adresse), `14-systeme.js`, `Api/KiApi.cs`, `KiHinweise.cs`, `KiAnalysen.cs`, `Demo/DemoDaten.cs`. Test `ki-einstieg.js`, `ki-analyse.js`, `durchlauf.js`, betroffene xUnit-Tests

- [ ] Durchlauf ergänzen: «Analysieren» öffnet den Befund, Fokus auf der Vorschau, 0 Anfragen; danach «Übertragen», genau 1 Anfrage; zurück im Reiter steht «Ansehen» mit Datum. «Erklären» zeigt `Quelle` und `ID`, danach die Antwort. Im Befund ohne Zustimmung: Kasten, bestätigen, Vorschau erscheint
- [ ] Rot sehen, umsetzen: Adresse `befunde?befund=X&ki=vorschau`, nach dem Öffnen durch `befunde?befund=X` ersetzt. `uebertragung` und `hinweis` aus `07-ereignisse.js` wiederverwenden. Kasten in Befund und «Ereignisse»
- [ ] «Verwalten»: Karte `karteKi` durch eine Zeile mit Link ersetzen, `karteKiUebertragungen` in den Reiter verschieben. Verweise «unter Verwalten» in Texten anpassen
- [ ] Alte Endpunkte und beide `SetzeZustimmung` entfernen, Tests auf `KiZustimmungen` umstellen
- [ ] Grün, Commit

### Task 5: Sonderfälle, Texte, Abschluss

**Files:** Modify `15-ki.js`, `05-einstellungen.js`, `README.md`, `docs/ABNAHME.md`, Konzept KI-Analyse (Ort der Zustimmung), Bilder unter `docs/bilder/ki/`

- [ ] Durchlauf ergänzen: keine Daten, abgeschlossene Akte (kein «Analysieren», Widerruf geht), Demo-Modus (gesperrt, Beispiel sichtbar). Rot, umsetzen, grün
- [ ] Texte nachführen, neue Bilder erzeugen und ansehen
- [ ] Einmal ganz: `dotnet test`, `node durchlauf.js`. Erwartet: 0 fehlgeschlagen. Sammler unverändert, `tests/sammler.sh` entfällt lokal, GitHub prüft ihn
- [ ] Commit, Push, Pull Request, Übernahme per Karte
