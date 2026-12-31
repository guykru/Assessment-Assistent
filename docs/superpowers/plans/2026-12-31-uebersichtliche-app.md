# Übersichtlichere App: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Die Kundenakte sagt in einem Satz, wie es steht, was zuerst zu tun ist und was noch fehlt.

**Architecture:** Drei neue reine Klassen (`Aufgaben`, `Fazit`, `Gruende`) rechnen beim Lesen aus der gespeicherten Bewertung, gespeichert wird davon nichts. Die Worte der Werte stehen in der Regel und reisen mit der Bewertung mit. Die Oberfläche erhält einen gemeinsamen Aktenkopf mit Reitern, bestehende Seiten ziehen darunter ein.

**Tech Stack:** .NET 10, JavaScript ohne Rahmenwerk, YAML. Keine neuen Pakete, Sammler unverändert

**Spec:** `docs/superpowers/specs/2026-12-31-uebersichtliche-app-design.md`. Bilder: `docs/mockups/app/akte-1` bis `akte-7`

**Lieferung:** ein Branch, ein Pull Request, ein Commit pro Task

**Voraussetzung:** PR 41 (Paket 3) ist in main. Der Plan nutzt daraus `Regel.Schritte`, `Regel.Aufwand`, `04-einstellungsbefund.js` (`nachWirkung`, `vergleichstabelle`, `schritteansicht`). Vor Task 1 prüfen, ob die Namen noch stimmen

## Global Constraints

- «Der Vergleich ist reine Logik ohne KI.» Fazit, Aufgaben und Gründe ebenso
- «Eigene Schwellenwerte immer als «Erfahrungswert fleXunite» ausweisen.» Gilt für Reihenfolge und Aufwand
- Status, Schwere, Schwellen und Anzahl der Befunde bleiben gleich
- «Dringend»: Status `Abweichend`, Schwere `Hoch`, nicht akzeptiert. «Offen»: Status `Abweichend`, nicht akzeptiert
- Alle bisherigen Adressen `#/akte/:id/…` bleiben gültig, auch mit `befund`, `status`, `bereich`, `schwere`, `akzeptiert`
- Jede Funktion der heutigen Kundenakte bleibt erreichbar, Tabelle «Heute, Neu unter» im Konzept
- Texte im «Sie», Schweizer Rechtschreibung, nur erfundene Daten
- Bedeutung eines Werts vor dem Eintragen auf der Seite des Herstellers lesen. Steht sie dort nicht: kein Wort eintragen, roher Wert bleibt

## Review Focus

- Nichts gelesen ausser einem Bereich, darin keine Abweichung: Das Fazit darf nicht «Keine offenen Abweichungen» sagen (Task 2)
- Alle dringenden Befunde sind akzeptiert: Fazit und Reiter zählen sie nicht, der Link «bewusst akzeptiert» bleibt (Task 1, 2)
- Bewertung aus einer früheren Version ohne `anzeige`, mit unbekannter Regel oder unbekanntem Grund: Alle Seiten zeigen sich, nichts fehlt (Task 1, 3, 4)
- FSLogix fehlt nur auf einem von vier Workern: nicht «auf keinem Worker installiert» (Task 3)
- Kundenname, Aufgabe oder Systemname mit HTML-Zeichen, dazu Breite 400: Reiter brechen um, nichts wird ausgeführt, kein waagrechtes Scrollen (Task 5)

### Task 1: Aufgaben

**Files:** Create `listen/aufgaben.yaml`, `src/AssessmentAssistent/Regeln/Aufgaben.cs`. Modify `Auswertungen/Listen.cs`. Test `AufgabenTests.cs`, `ListenTests.cs`

**Interfaces:** Produces

```csharp
// Listen.Aufgaben. Muster in Regeln: genaue Kennung geht vor «PRG-*»
public sealed record Aufgabenvorlage(string Id, string Titel, string? Wendung, IReadOnlyList<string> Regeln, Aufwand? Aufwand, IReadOnlyList<string> Schritte);
public sealed record Aufgabe(string Id, string Titel, string? Wendung, Schwere Schwere, int Dringend, Aufwand? Aufwand, IReadOnlyList<string> RegelIds, IReadOnlyList<string> Schritte);
public static class Aufgaben { public static IReadOnlyList<Aufgabe> Aus(IReadOnlyList<Befund> befunde, IReadOnlyList<Aufgabenvorlage> vorlagen); }
```

`Id` in Kleinbuchstaben und Bindestrichen, zum Beispiel `programme`. Ohne Zuordnung: `Id` = Regel-ID, `Titel` = Titel des Befunds. `RegelIds` nach Schwere, dann Kennung. Einträge nach der Tabelle «Aufgaben und ihre Regeln», je Aufgabe 2 bis 4 Schritte. Das sind Arbeitsschritte ohne Aussagen über Produkte, deshalb braucht die Datei keine Quelle. Im Kopf steht «Erfahrungswert fleXunite»

- [ ] **Step 1:** Tests. Jede Regel in `regeln/` und jedes Produkt in `listen/programme.yaml` trifft genau eine Vorlage, `PRG-001` trifft `windows-updates`. Eine Regel in zwei Vorlagen: Ablehnung beim Laden, ebenso leerer Titel oder keine Schritte. Fünf Befunde wie in Bild 2 ergeben 1 Aufgabe mit `Dringend` 4 und `Schwere.Hoch`. Akzeptierte fehlen. Erfundene Regel `XYZ-001` ergibt eine eigene Aufgabe. Reihenfolge: hoch mit 4 dringenden vor hoch mit 1, bei Gleichstand klein vor mittel, `null` zählt als mittel. Aufwand klein und gross ergibt gross, nur Ereignisse ergibt den Aufwand der Vorlage. Die Summe aller `RegelIds` ist die Anzahl offener Befunde
- [ ] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --filter "AufgabenTests|ListenTests"`, erwartet: scheitert
- [ ] **Step 3:** Umsetzen. `Listen.Aufgaben` ist `[JsonIgnore]` wie `Codes`: Es gilt immer die mitgelieferte Datei, auch für alte Bewertungen
- [ ] **Step 4:** Tests bestanden. Commit

### Task 2: Fazit und Schnittstelle des Überblicks

**Files:** Create `src/AssessmentAssistent/Akten/Fazit.cs`. Modify `Akten/Uebersicht.cs`, `Api/UebersichtApi.cs`, `Api/BefundApi.cs`. Test `FazitTests.cs`, `UebersichtTests.cs`

**Interfaces:** Consumes `Aufgaben.Aus`. Produces

```csharp
public enum Bereichslage { Gelesen, NichtGelesen, NichtInstalliert }
public sealed record Fazit(string Satz, string Fehlt, bool Dringend)
{ public static Fazit Aus(IReadOnlyList<Befund> befunde, IReadOnlyList<Aufgabe> aufgaben, IReadOnlyList<Bereichszeile> bereiche); }
```

`Bereichszeile` neu mit `Bereichslage Lage`. `GET /api/akten/{id}/uebersicht` neu mit `Fazit`, `Aufgaben`, `Offen` (Anzahl), `Systeme` (Anzahl), `Veraltet`, `Regelstand`. `GET …/befunde` neu mit `Aufgaben`

- [ ] **Step 1:** Tests, Wortlaut genau so:
  - 5 dringende, 4 in `programme`: «5 dringende Befunde. 4 davon behebt ein Update der Programme.»
  - 1 dringender: «1 dringender Befund.» 3 dringende in 3 Aufgaben: «3 dringende Befunde.»
  - 3 dringende, alle in `programme`: «3 dringende Befunde. Alle behebt ein Update der Programme.»
  - 2 von 3 in `dienste` ohne Wendung: «3 dringende Befunde. 2 davon gehören zur Aufgabe «Dienste prüfen».»
  - nur mittlere: «Nichts Dringendes. 6 Befunde bleiben zu prüfen.», bei einem «1 Befund bleibt zu prüfen.»
  - keine Abweichung, alles gelesen und geprüft: «Keine offenen Abweichungen.» Mit einer Regel «nicht prüfbar» oder einem ungelesenen Bereich: «Bisher keine offenen Abweichungen, aber nicht alles liess sich prüfen.»
  - alles «nicht prüfbar»: «Es liess sich nichts prüfen.»
  - `Fehlt`: «Active Directory und Entra ID sind noch nicht gelesen.», ein Bereich «Entra ID ist noch nicht gelesen.», keiner leer. FSLogix auf keinem Worker installiert steht nicht darin
- [ ] **Step 2:** Test scheitert, umsetzen, bestanden. Ohne Bewertung ist `Fazit` null. Commit

### Task 3: Gründe

**Files:** Create `src/AssessmentAssistent/Regeln/Gruende.cs`. Modify `Regeln/Pruefer.cs`, `Bewerter.cs`, `Ereignisse.cs`, `Sicherheit/Programmpruefung.cs` (Texte als Konstanten, Wortlaut gleich), `Api/BefundApi.cs`. Test `GruendeTests.cs`

**Interfaces:** Produces

```csharp
public enum Grundart { EntraFehlt, VerzeichnisFehlt, WorkerFehlt, Rechte, Zustimmung, NichtErreichbar, Abgebrochen, AlterSammler, ProtokollSeitStart, ProtokollKurz, ListeFehlt, FslogixFehlt, Weitere }
public enum Grundziel { Import, Anleitung, Sicherheitsliste, Keines }
public sealed record Grundgruppe(Grundart Art, string Titel, string Schritt, Grundziel Ziel, IReadOnlyList<string> Systeme, IReadOnlyList<string> RegelIds);
public static class Gruende
{
    public static Grundart Einordnen(string grund, string bereich);
    public static IReadOnlyList<Grundgruppe> Aus(IReadOnlyList<Befund> befunde, IReadOnlyList<SystemDaten> systeme);
}
```

`GET …/befunde` neu mit `Gruende`. Reihenfolge: nach Anzahl Regeln, `FslogixFehlt` danach, `Weitere` zuletzt, je Text eine Gruppe. `Schritt` ist bei `Weitere` leer

- [ ] **Step 1:** Tests. Jeder Text, den App und `sammler/Sammler.ps1` heute als Grund schreiben, steht mit erwarteter Art in einer Tabelle, auch hinter «Voraussetzung nicht prüfbar: » und «Einstellung war nicht lesbar. ». «Bereich ad wurde nicht gelesen» ergibt `VerzeichnisFehlt`, «Bereich defender wurde nicht gelesen» `Weitere`. Eine Regel mit Rechte auf 3 und Abgebrochen auf 1 System zählt nur bei `Rechte`, bei Gleichstand gilt die Reihenfolge der Aufzählung. Summe aller `RegelIds` = Anzahl «nicht prüfbar». FSLogix auf 4 von 4 Workern: «FSLogix ist auf keinem Worker installiert», auf 1 von 4: «FSLogix ist auf 1 von 4 Workern nicht installiert». Unbekannter Text: Gruppe `Weitere` mit genau diesem Text
- [ ] **Step 2:** Test scheitert, umsetzen. Protokoll seit Start erkennt `Lesedauer.SeitStart`, nicht der Text allein. Bestehende Tests zu Gründen bleiben unverändert grün. Commit

### Task 4: Worte für Werte

**Files:** Create `src/AssessmentAssistent/Regeln/Worte.cs`. Modify `Regeln/Regel.cs`, `RegelLader.cs`, `Berichte/Vorgabetext.cs`, `Berichte/Berichtsinhalt.cs`, `Api/BefundApi.cs`, `regeln/{defender,fslogix,version,ad,entra}/*.yaml`, `regeln/STAND`, `regeln/LIESMICH.md`. Test `WorteTests.cs`, `RegelLaderTests.cs`, `BerichtsinhaltTests.cs`

**Interfaces:** Produces

```yaml
anzeige:
  name: Cloudschutz
  werte: { '0': aus, '1': ein (Basic), '2': ein (Advanced) }   # wahlfrei
  einheit: [Tag, Tage]                                          # wahlfrei, nicht zusammen mit werte
  soll: ein                                                     # wahlfrei, sonst aus den Sollwerten übersetzt
```

```csharp
public sealed record Anzeige(string Name, IReadOnlyDictionary<string, string>? Werte, IReadOnlyList<string>? Einheit, string? Soll); // Regel.Anzeige, wahlfrei
public static class Worte
{
    public static string Name(Regel gespeichert, Regel? aktuell); // gespeichert, sonst aktuell, sonst letzter Teil des Pfads
    public static string Gelesen(Regel regel, string roh);        // Gross und klein egal, auch in «nicht gesetzt, Standard 0»
    public static string Soll(Regel regel);                       // nutzt Vorgabetext.Aus mit übersetzten Sollwerten
}
```

`GET …/befunde`: je Befund `Name`, `SollWorte`, `GelesenWorte`, je Eintrag in `Einzeln` `GelesenWorte`. Die rohen Felder bleiben

- [ ] **Step 1:** Tests. DEF-002: 0 ergibt «aus», Soll «ein». DEF-008: «True» ergibt «aus», Soll «ein». `nicht gesetzt, Standard 0` bei FSL-002 ergibt «nicht gesetzt, Standard nein». DEF-018: 1 ergibt «1 Tag», 5 «5 Tage», Soll «höchstens 3 Tage». Unbekannter Wert 9 bei DEF-013 bleibt «9». Regel ohne `anzeige` bleibt wie heute. Drei Systeme mit 0 und eines mit 2 ergeben «aus (3 Systeme), ein (Advanced) (1 System)». Jede Regel mit `pfad` hat `anzeige.name`. Jeder Sollwert einer Regel mit `werte` hat ein Wort. `werte` und `einheit` zusammen: Ablehnung beim Laden
- [ ] **Step 2:** Test scheitert, umsetzen, Einträge nach der Tabelle im Konzept. `SubmitSamplesConsent` vorher nachlesen. `quelle` und `stand_der_quelle` der Regeln bleiben, sie belegen das Soll
- [ ] **Step 3:** Berichte: Gelesen und Vorgabe in Worten, nur falls Guy das im Konzept bestätigt hat. Ein vor der Neubewertung erstellter Bericht gilt nicht als geändert
- [ ] **Step 4:** Regelstand um eine Nebenversion erhöhen. Tests bestanden. Commit

### Task 5: Reiter, Systeme, Verwalten, Bericht

**Files:** Create `wwwroot/js/03-aktenkopf.js`, `wwwroot/js/14-systeme.js`. Modify `02-rahmen.js`, `03-kunden.js`, `07-ereignisse.js`, `08-bericht.js`, `09-umgebung.js`, `10-betrieb.js`, `12-weitergabe.js`, `13-programme.js`, `index.html`, `app.css`, `Api/UebersichtApi.cs`. Test `tests/ui/durchlauf.js`, `UebersichtTests.cs`

**Interfaces:** Produces `aktenkopf(uebersicht, aktiv)` mit `aktiv` aus `ueberblick`, `befunde`, `systeme`, `bericht`, `verwalten`. Neue Routen `#/akte/:id/systeme` (`seiteSysteme`), `#/akte/:id/verwalten` (`seiteVerwalten`). `GET /api/akten/{id}/systeme`: je System `Name`, `Rolle`, `Betriebssystem`, `DatenVom`, `Dringend`, `Grund`

- [ ] **Step 1:** Tests der Schnittstelle. System in zwei Importen steht einmal, mit dem neueren Datum. Nicht erreichtes System steht mit `Grund` und ohne Zahl. Entra ID ist kein System. `Dringend` zählt nur Befunde mit Einzelergebnis `Abweichend` auf diesem System, ohne akzeptierte und ohne `ad` und `entra`
- [ ] **Step 2:** Durchlauf ergänzen, erwartet: scheitert. Auf allen neun Seiten einer Akte steht derselbe Kopf mit genau einem aktiven Reiter (`aria-current="page"`), Umgebung, Programme, Betrieb und Ereignisse unter «Systeme». `h1` ist der Kundenname, der Fenstertitel nennt zusätzlich die Seite. Name `<img src=x onerror=alert(1)>` erscheint als Text. Breite 400: kein waagrechtes Scrollen. Leere Akte: Reiter ohne Zahl, Hinweis «Noch nicht bewertet» mit Weg zum Import
- [ ] **Step 3:** Umsetzen nach Bild 3, 4 und 7. Bestehende Karten verschieben, nicht neu schreiben. Abgeschlossene Akte: wie heute keine ändernden Knöpfe. «Präsentation» ist ohne Auswahl gesperrt und nennt den Grund
- [ ] **Step 4:** Bestehende Schritte im Durchlauf auf die neuen Orte umstellen, keine Prüfung streichen. `BILDER=/tmp/bilder node tests/ui/durchlauf.js` grün. Commit

### Task 6: Überblick

**Files:** Modify `03-kunden.js` (`seiteAkte`), `app.css`. Test `tests/ui/durchlauf.js`

- [ ] **Step 1:** Durchlauf, erwartet: scheitert. Fazit ist der erste Inhalt nach dem Kopf. Höchstens 3 Aufgaben, der Satz «Mit diesen 3 Aufgaben sind 11 von 13 Befunden erledigt.» stimmt mit den Zahlen der Schnittstelle überein und fehlt bei 0 Aufgaben. Klick auf eine Aufgabe öffnet sie unter «Befunde». Ungelesener Bereich zeigt «noch nicht gelesen» statt Nullen, FSLogix «auf keinem Worker installiert». «Was dafür nötig ist» öffnet «Nicht prüfbar»
- [ ] **Step 2:** Umsetzen nach Bild 1. Hinweis `veraltethinweis` unter dem Fazit. Durchlauf grün. Commit

### Task 7: Befunde nach Aufgabe und nach Grund

**Files:** Create `wwwroot/js/04-aufgaben.js`. Modify `04-befunde.js`, `index.html`, `app.css`. Test `tests/ui/durchlauf.js`

**Interfaces:** Neue Parameter `ansicht` (`aufgaben`, `einzeln`), `aufgabe`, `system`. Ohne `ansicht` gilt: Bei `befund`, `bereich`, `schwere`, `akzeptiert` oder `system` «einzeln», sonst «aufgaben» bei `Abweichend` und Gründe bei `NichtPruefbar`

- [ ] **Step 1:** Durchlauf, erwartet: scheitert. Alter Link `?befund=DEF-001` öffnet genau diesen Befund. Umschalter wechselt beide Wege, die Zurück-Taste führt zurück. Aufgabe mit einem Befund zeigt dessen Schritte, Aufgabe mit fünf die Tabelle «Diese Befunde sind danach erledigt» und die Schritte der Aufgabe. «ansehen» führt zum Befund mit allen heutigen Knöpfen. Nach «Akzeptieren» fehlt er in der Aufgabe und steht unter «bewusst akzeptiert». `?system=CTX-W001&schwere=Hoch` zeigt so viele Befunde wie die Zahl unter «Systeme». Gründe: Summe der Regeln gleich der Zahl auf dem Knopf, «Weitere Gründe» ohne Knopf, Regeln per Tastatur aufklappbar
- [ ] **Step 2:** Umsetzen nach Bild 2 und 5. Die Anleitung zum Protokoll kommt aus `wasTun` in `04-ereignisbefund.js`, nicht doppelt schreiben. Durchlauf grün. Commit

### Task 8: Werte in Worten zeigen

**Files:** Modify `04-befunde.js`, `04-einstellungsbefund.js`, `04-aufgaben.js`. Test `tests/ui/durchlauf.js`

- [ ] **Step 1:** Durchlauf, erwartet: scheitert. Aufgabe «Defender-Einstellungen anpassen» zeigt Einstellung, Heute, Soll in Worten. «Technischer Name» klappt auf und nennt Name, gelesenen Wert, Soll und Regel. `vergleichstabelle` zeigt Worte. Unbekannter Wert steht roh da
- [ ] **Step 2:** Umsetzen nach Bild 6 mit `Name`, `GelesenWorte`, `SollWorte`. `FELD` und `feldname` entfernen. Durchlauf grün. Commit

### Task 9: Unterlagen und Abschluss

**Files:** Modify `docs/ABNAHME.md`, `regeln/LIESMICH.md`, `README.md` falls dort die Kundenakte beschrieben ist

- [ ] **Step 1:** `ABNAHME.md`: Zuordnung der Aufgaben und Worte fachlich bestätigen, Fazit am ersten echten Kunden prüfen. `LIESMICH.md`: `anzeige` und «neue Regel braucht einen Eintrag in `listen/aufgaben.yaml`»
- [ ] **Step 2:** Einmal alles, Ausgabe in eine Datei: `dotnet test tests/AssessmentAssistent.Tests`, `bash tests/sammler.sh`, `bash tests/container.sh`, `node tests/ui/durchlauf.js`. Bilder aus dem Demo-Modus neben die Mockups legen und vergleichen
- [ ] **Step 3:** Pull Request mit Bildern. Guy an die Prüfung mit 3 Prüfern erinnern, nicht selbst starten
