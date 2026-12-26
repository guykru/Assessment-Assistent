# Teilplan C: Dashboard und Berichte (Etappe 6)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Vom ZIP bis zum fertigen Bericht ohne Handarbeit: Startseite und Kundenakte zeigen, was ansteht, und die App erstellt «Eine Seite» und «Voller Bericht» als PDF und Word.

**Architecture:** Ein `Berichtsinhalt` sammelt alles, was in einem Bericht steht, aus der gespeicherten Bewertung und den Bearbeitungen. Zwei Schreiber, `PdfBericht` und `WordBericht`, setzen nur diesen Inhalt um und lesen selbst nichts. Fertige Dateien gehen direkt an den Browser und werden nicht gespeichert.

**Tech Stack:** .NET 10, `PDFsharp-MigraDoc` **6.2.4** (MIT), `DocumentFormat.OpenXml` 3.5.1 (MIT), Schrift Inter 4.1 (OFL), HTML, CSS, JavaScript

**Spec:** `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`, Abschnitte 7, 8, 10, 11, 18 und 21

**Mockups:** freigegeben `docs/mockups/app/B1`, `B2`, `B4`, `B5`. Neu: `bericht-seite.png` (Seite in der App) und `bericht-innenseiten.png` (voller Bericht)

**Lieferung:** ein Pull Request

## Global Constraints

- «Der Vergleich ist reine Logik ohne KI.» Der Bericht rechnet nichts neu, er zeigt die gespeicherte Bewertung mit deren Regelstand und Schwellen
- «Texte stammen aus den Regeln und vom Berater.» Ein KI-Hinweis kommt nur hinein, wenn der Berater ihn übernommen hat, mit «KI-Vermutung, nicht geprüft»
- «Nicht prüfbar» steht immer sichtbar daneben. Keine Gesamtnote in Prozent. Schwere immer mit Wort
- Datum der Daten und Regelstand auf jedem Bericht. Bei der Stabilität immer Zeitraum und Anzahl Worker
- Eigene Schwellen heissen «Erfahrungswert fleXunite». «auffällig in Verbindung mit», nie «verursacht durch»
- Im Demo-Modus: «DEMO» als Wasserzeichen auf jeder Seite von PDF und Word und am Anfang des Dateinamens
- Die Berichte bauen keine Verbindung auf: Schrift und Bilder liegen in der App
- **PDFsharp bleibt auf 6.2.x.** Ab 6.5 gilt AGPL-3.0 oder eine bezahlte Lizenz
- Nur erfundene Daten in Tests und Bildern. Schweizer Rechtschreibung, die Oberfläche nutzt «Sie»

## Entscheide in diesem Plan (Annahmen, gelten mit der Freigabe als bestätigt)

| Punkt | Entscheid | Grund |
|---|---|---|
| PDFsharp | Version 6.2.4 fest, ein Test wacht darüber | 6.2.4 steht unter MIT, 6.5.1 unter AGPL-3.0 und startet ohne Lizenz nicht. Am 26.12.2026 ausprobiert |
| `System.Security.Cryptography.Pkcs` | Direkt auf 10.0.16 | PDFsharp 6.2.4 bringt 8.0.1 mit, dazu gibt es Sicherheitsmeldungen. Mit 10.0.16 meldet NuGet keine mehr |
| Ablage | Die App speichert keine Berichte, nur Zeitpunkt, Art und Prüfsumme des Inhalts | Keine zweite Kopie von Kundendaten, die beim Löschen vergessen geht. Der Bericht lässt sich jederzeit neu erstellen |
| «Seit dem PDF … geändert» | Vergleich der gespeicherten Prüfsumme mit dem heutigen Inhalt | Der Berater sieht, ob der Kunde einen alten Stand hat |
| «Eine Seite» | Nur mit gewählten Befunden. Gibt es keine offene Abweichung, sagt die Seite das | Der Berater wählt, die App schlägt nur vor |
| Zu lange Texte auf «Eine Seite» | Schrift in drei Stufen verkleinern (9,5, 8,75, 8 Punkt). Reicht das nicht, nennt die App den längsten Text | «Eine Seite» muss eine Seite bleiben |
| Namen von Systemen | Der volle Bericht nennt betroffene Systeme, «Eine Seite» nicht | Der Kunde braucht sie zum Beheben, für das Gespräch stören sie |
| Schrift | PDF mit Inter, eingebettet. Word mit Calibri | In Word müsste Inter beim Kunden installiert sein |
| Abschliessen | Ab «Bericht bereit». Danach ist die Akte gesperrt, Berichte bleiben möglich. «Wieder öffnen» stellt den Stand her, der sich aus der Auswahl ergibt | Gesamtplan, Teilplan C |
| Demo | Die 10 bestätigten Regeln zu Defender und FSLogix ersetzen die Beispielregeln dieser Bereiche. Die übrigen Beispiele bleiben gekennzeichnet | Gesamtplan Abschnitt 3. Die Zahlen weichen danach von den Mockups ab |
| Kopfzeile «Die Zweitmeinung» | Bleibt wie im Mockup B4 | Freigegeben |

## Was Guy tun muss

1. **Vor dem ersten Bericht an einen Kunden:** die 25 Ereignisregeln fachlich prüfen (offen)
2. **Vor dem ersten Bericht an einen Kunden:** Wortlaut des Urheberhinweises festlegen (offen). Bis dahin steht keiner im Bericht
3. **Nach dieser Etappe:** unabhängige Prüfung mit 3 Prüfern starten, Claude erinnert

## Was offen bleibt

- Logo als Vektordatei. Bis dahin das freigestellte PNG
- Word in Microsoft Word selbst. In der Entwicklung prüfen der Validator des Open XML SDK und LibreOffice, das Original kann nur Guy öffnen

## Review Focus

1. Sehr langes Wort ohne Leerzeichen, etwa ein Registry-Pfad: bricht um und läuft nicht in die Nachbarspalte (Task 4, im Versuch mit PDFsharp aufgefallen)
2. Steuerzeichen aus Ereignissen oder ein Kundenname mit `/`, `:` oder `<`: Word-Datei bleibt lesbar, Dateiname gültig (Tasks 2, 5, 6)
3. Bewertung ohne eine einzige Abweichung oder ganz ohne lesbare Bereiche: Der Bericht sagt das und wirkt nicht wie «alles gut» (Tasks 2, 3)
4. Akzeptierte Abweichung, deren Wert sich geändert hat: steht wieder als offen im Bericht (Task 2)
5. Neue Bewertung, während ein Bericht entsteht: Inhalt stammt aus einem einzigen Stand (Task 2)

---

### Task 1: Zahlen für Startseite und Kundenakte

**Files:**
- Create: `src/AssessmentAssistent/Akten/Uebersicht.cs`, `src/AssessmentAssistent/Api/UebersichtApi.cs`
- Modify: `src/AssessmentAssistent/Program.cs`
- Test: `tests/AssessmentAssistent.Tests/UebersichtTests.cs`

**Interfaces:**
- Consumes: `Bearbeitungen.Befunde(long)`, `Bearbeitungen.Gewaehlt(long)`, `Bewertungen.Aktuelle(long)`, `Importe.Daten(long)`, `Ereignisse.Zeitraeume(...)`, `RegelLader.Veraltet(...)`
- Produces:
  - `enum Schritt { WorkerImportieren, BefundeWaehlen, BerichtErstellen, AkteOeffnen }`
  - `record Zahlen(int Hoch, int Mittel, int Tief, int NichtPruefbar, int Erfuellt, int Akzeptiert)`. Hoch, Mittel und Tief zählen alle Abweichungen, auch akzeptierte
  - `record Kundenkarte(Akte Akte, Zahlen? Zahlen, Schritt Naechster, int NochZuWaehlen, DateTime? BerichtVom)`
  - `record Bereichszeile(string Bereich, Zahlen? Zahlen, bool Gelesen)`
  - `record Stabilitaet(int Worker, int TageGewaehlt, int KuerzereWorker, double? KuerzesteTage, IReadOnlyList<Haeufung> Oben, Schwellen Schwellen)`, `Haeufung(string RegelId, string Text, string Modul, int Anzahl, int Worker)`
  - `sealed class Uebersicht { IReadOnlyList<Kundenkarte> Karten(); IReadOnlyList<Bereichszeile> Bereiche(long id); Stabilitaet? Stabilitaet(long id); }`
  - `GET /api/uebersicht` und `GET /api/akten/{id}/uebersicht`

- [ ] **Step 1: Failing tests**

```csharp
[Fact] void Karte_zaehlt_akzeptierte_Abweichungen_mit()          // Hoch 1 + Mittel 1, Akzeptiert 1
[Fact] void Ohne_Worker_ist_der_naechste_Schritt_der_Import()    // Zahlen null, WorkerImportieren
[Fact] void Noch_zu_waehlen_ist_hoechstens_die_Zahl_offener_Abweichungen() // 2 offen, 0 gewählt: 2, nicht 3
[Fact] void Bereiche_stehen_immer_alle_da()                      // Defender, FSLogix, Versionen, Ereignisse, AD, Entra ID; ohne ZIP Gelesen=false
[Fact] void Stabilitaet_nennt_hoechstens_drei_Haeufungen()       // nach Schwere, dann Anzahl
[Fact] void Kurzer_Zeitraum_wird_genannt()                       // 5 Worker, 2 mit 9 Tagen: KuerzereWorker 2, KuerzesteTage 9
```

- [ ] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --nologo --filter UebersichtTests`. Expected: FAIL, Typen fehlen
- [ ] **Step 3: Umsetzen.** `BerichtVom` bleibt bis Task 6 `null`
- [ ] **Step 4:** Gleicher Befehl. Expected: PASS
- [ ] **Step 5: Commit** «Zahlen für Startseite und Kundenakte»

### Task 2: Inhalt der Berichte

**Files:**
- Create: `src/AssessmentAssistent/Berichte/Berichtsinhalt.cs`, `src/AssessmentAssistent/Berichte/Vorgabetext.cs`
- Test: `tests/AssessmentAssistent.Tests/BerichtsinhaltTests.cs`

**Interfaces:**
- Consumes: `Uebersicht` aus Task 1, `KiHinweise.Offene(long)`
- Produces:
  - `enum Berichtsart { EineSeite, Voll }`
  - `record Berichtsbefund(string RegelId, string Titel, string Bereich, Schwere Schwere, string Begruendung, string Massnahme, string Gelesen, string Vorgabe, bool Erfahrungswert, int Betroffen, int Geprueft, IReadOnlyList<string> Systeme, string Luecken, string? AkzeptiertWeil, int Quelle, DateOnly GeprueftAm)`. `Quelle` ist die Nummer in `Quellen`, ab 1
  - `record Berichtsbereich(string Name, bool Gelesen, IReadOnlyList<Berichtsbefund> Abweichungen, IReadOnlyList<(string Titel, string Grund)> NichtPruefbar, IReadOnlyList<string> Erfuellt)`
  - `record KiAbsatz(string Quelle, int Id, int Anzahl, int Worker, string Ursache, string Empfehlung)`
  - `record Berichtsinhalt(Berichtsart Art, string Kunde, DateTime DatenVom, string Regelstand, DateTime BewertetAm, Schwellen Schwellen, IReadOnlyList<Berichtsbefund> Gewaehlt, IReadOnlyList<Berichtsbereich> Bereiche, Stabilitaet? Stabilitaet, IReadOnlyList<KiAbsatz> Ki, IReadOnlyList<string> Quellen, bool Demo)` mit `string Pruefsumme()` (SHA-256 über das JSON) und `string Dateiname(string endung)`
  - `static string Vorgabetext.Aus(Bedingung b)`: gleiche Worte wie `vorgabe()` in `04-befunde.js`
  - `sealed class Berichtssammler { Berichtsinhalt Sammle(long akteId, Berichtsart art); }`

- [ ] **Step 1: Failing tests**

```csharp
[Fact] void Texte_des_Beraters_gehen_vor()
[Fact] void Akzeptierte_Abweichung_steht_mit_Begruendung_drin()
[Fact] void Geaenderter_Wert_hebt_die_Annahme_im_Bericht_auf()    // AkzeptiertWeil null
[Fact] void Nur_uebernommene_KiHinweise_kommen_hinein()
[Fact] void KiHinweis_zu_inzwischen_geprueftem_Ereignis_fehlt()
[Fact] void Gleiche_Quelle_erhaelt_eine_Nummer()                  // DEF-003, 004, 005: eine Quelle
[Fact] void Gleicher_Stand_ergibt_gleiche_Pruefsumme()
[Fact] void Neuer_Text_ergibt_andere_Pruefsumme()
[Fact] void Ohne_Bewertung_gibt_es_keinen_Bericht()               // Abgelehnt 409 «Zuerst das ZIP «Worker» importieren.»
[Fact] void Eine_Seite_braucht_gewaehlte_Befunde()                // Abgelehnt 409 «Bitte zuerst Befunde wählen.»
[Fact] void Eine_Seite_ohne_offene_Abweichung_geht()              // Gewaehlt leer, kein Fehler
[Theory]
[InlineData("Muster AG", false, "Muster AG - Voller Bericht - 2026-12-26.pdf")]
[InlineData("A/B: <C>", false, "A_B_ _C_ - Voller Bericht - 2026-12-26.pdf")]
[InlineData("Muster AG", true, "DEMO Muster AG - Voller Bericht - 2026-12-26.pdf")]
void Dateiname(string kunde, bool demo, string erwartet)          // Datum der Daten
```

- [ ] **Step 2:** `--filter BerichtsinhaltTests`. Expected: FAIL
- [ ] **Step 3: Umsetzen.** Alles in einer Lesetransaktion der Datenbank, damit eine neue Bewertung den Inhalt nicht mischt. Reihenfolge der Bereiche: Defender, FSLogix, Versionen, Ereignisse, Active Directory, Entra ID. Befunde nach Schwere, dann Regel-ID. Steuerzeichen ausser Zeilenumbruch entfernt der Sammler
- [ ] **Step 4:** Expected: PASS
- [ ] **Step 5: Commit** «Inhalt der Berichte»

### Task 3: PDF «Eine Seite»

**Files:**
- Create: `src/AssessmentAssistent/Berichte/PdfBericht.cs`, `Berichte/PdfBausteine.cs`, `Berichte/Schriften.cs`, `Berichte/Dateien/{Inter-Regular.ttf,Inter-SemiBold.ttf,OFL.txt,logo-hell.png,kopf.png,titel.png}`, `LIZENZEN.txt`
- Modify: `AssessmentAssistent.csproj` (Pakete, Dateien als `EmbeddedResource`, `LIZENZEN.txt` neben das Programm)
- Test: `tests/AssessmentAssistent.Tests/PdfBerichtTests.cs`

**Interfaces:**
- Consumes: `Berichtsinhalt`
- Produces: `static byte[] PdfBericht.Erstelle(Berichtsinhalt inhalt)`. Wirft `Abgelehnt(422, …)`, wenn «Eine Seite» nicht passt

Inter kommt aus `Inter-4.1.zip` von github.com/rsms/inter, Ordner `extras/ttf`. `kopf.png` und `titel.png` sind der grüne Schimmer als Bild, weil PDFsharp keinen radialen Verlauf kennt. `Schriften` setzt `GlobalFontSettings.FontResolver` genau einmal.

- [ ] **Step 1: Failing tests** (Text über `PdfPig` 0.1.x, nur im Testprojekt)

```csharp
[Fact] void PDFsharp_bleibt_unter_MIT()              // Version der Assembly PdfSharp < 6.5
[Fact] void Eine_Seite_ist_eine_Seite()
[Fact] void Umlaute_und_Anfuehrungszeichen_stimmen() // «Zürich, Grösse» kommt als Text zurück
[Fact] void Datum_Regelstand_Schwere_und_Quelle_stehen_drauf()
[Fact] void Lange_Texte_werden_kleiner_gesetzt()     // 3 × 700 Zeichen: 1 Seite
[Fact] void Zu_lange_Texte_werden_abgelehnt()        // 3 × 4000 Zeichen: 422, Meldung nennt den Titel
[Fact] void Demo_traegt_das_Wasserzeichen()          // «DEMO» auf jeder Seite, ohne Demo nicht
[Fact] void Ohne_Abweichung_steht_es_da()            // «Keine offene Abweichung gefunden» und Anzahl «nicht prüfbar»
[Fact] void Schriften_sind_eingebettet()
```

- [ ] **Step 2:** `--filter PdfBerichtTests`. Expected: FAIL
- [ ] **Step 3: Umsetzen** nach `B4-eine-seite.png`
- [ ] **Step 4:** Expected: PASS. Dazu ein PDF mit `pdftoppm -r 80 -png` als Bild ansehen und mit dem Mockup vergleichen
- [ ] **Step 5: Commit** «Eine Seite als PDF»

### Task 4: PDF «Voller Bericht»

**Files:**
- Modify: `Berichte/PdfBericht.cs`, `Berichte/PdfBausteine.cs`
- Test: `PdfBerichtTests.cs`

**Interfaces:**
- Produces: `static IReadOnlyList<string> PdfBausteine.Umbruch(string text, double breite, XFont schrift)`: teilt Wörter, die breiter als die Spalte sind, ohne Trennzeichen

Aufbau: Titelseite (`B5`), Übersicht mit Zahlen je Bereich und den gewählten Befunden, je Bereich eine Seite wie `bericht-innenseiten.png`, Stabilität, Ereignisse ohne geprüfte Regel (nur mit übernommenen KI-Hinweisen), Grundlagen (was gelesen wurde, benutzte Schwellen, Quellen mit Links, wie bewertet wurde).

- [ ] **Step 1: Failing tests**

```csharp
[Fact] void Langer_Pfad_bleibt_in_seiner_Spalte()      // rechte Kante jedes Buchstabens <= Kante der Spalte
[Fact] void Umbruch_verliert_kein_Zeichen()
[Fact] void Jeder_Bereich_kommt_vor_auch_ungelesene()  // «Entra ID», «nicht gelesen»
[Fact] void Nicht_pruefbar_nennt_den_Grund()
[Fact] void Akzeptiertes_nennt_die_Begruendung()
[Fact] void Stabilitaet_nennt_Zeitraum_Worker_und_Erfahrungswert()
[Fact] void KiHinweis_ist_gekennzeichnet()             // «KI-Vermutung, nicht geprüft»
[Fact] void Bereich_ohne_Abweichung_sagt_was_offen_ist()
[Fact] void Ueberschrift_steht_nie_allein_unten()      // KeepWithNext, 40 Befunde
[Fact] void Seitenzahlen_stimmen()                     // «Seite 3 von 9»
```

- [ ] **Step 2:** Expected: FAIL
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4:** Expected: PASS. Alle Seiten der Demo «Test AG» als Bild ansehen
- [ ] **Step 5: Commit** «Voller Bericht als PDF»

### Task 5: Beide Berichte als Word

**Files:**
- Create: `src/AssessmentAssistent/Berichte/WordBericht.cs`
- Test: `tests/AssessmentAssistent.Tests/WordBerichtTests.cs`

**Interfaces:**
- Consumes: `Berichtsinhalt`
- Produces: `static byte[] WordBericht.Erstelle(Berichtsinhalt inhalt)`

Echte Formatvorlagen («Überschrift 1», «Überschrift 2», Standard), damit der Berater weiterschreiben kann. Kopf mit Logo auf dunklem Grund, Seitenzahlen als Felder, Links als echte Links, «DEMO» als Wasserzeichen in der Kopfzeile jeder Seite, auch der ersten.

- [ ] **Step 1: Failing tests**

```csharp
[Theory][InlineData(Berichtsart.EineSeite)][InlineData(Berichtsart.Voll)]
void Datei_ist_gueltig(Berichtsart art)               // OpenXmlValidator, Microsoft365: 0 Fehler
[Fact] void Word_und_PDF_sagen_dasselbe()             // jeder Titel, jede Massnahme und jede Quelle in beiden
[Fact] void Steuerzeichen_machen_die_Datei_nicht_kaputt()
[Fact] void Text_mit_spitzen_Klammern_bleibt_Text()
[Fact] void Demo_traegt_das_Wasserzeichen_auch_auf_der_ersten_Seite()
[Fact] void Ueberschriften_sind_echte_Formatvorlagen()
```

- [ ] **Step 2:** `--filter WordBerichtTests`. Expected: FAIL
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4:** Expected: PASS. Danach `soffice --headless --convert-to pdf` und als Bild ansehen. «Eine Seite» ergibt eine Seite
- [ ] **Step 5: Commit** «Berichte als Word»

### Task 6: Berichte abrufen, Akte abschliessen und wieder öffnen

**Files:**
- Create: `src/AssessmentAssistent/Akten/Berichte.cs`, `src/AssessmentAssistent/Api/BerichtApi.cs`
- Modify: `Akten/Schema.sql` (Schemastand 3), `Akten/Datenbank.cs`, `Akten/Aktenablage.cs`, `Akten/Uebersicht.cs`, `Program.cs`
- Test: `tests/AssessmentAssistent.Tests/BerichtApiTests.cs`, `AktenTests.cs`

**Interfaces:**
- Produces:
  - Tabelle `bericht(id, akte_id … ON DELETE CASCADE, art, format, am, pruefsumme)`
  - `POST /api/akten/{id}/berichte/{art}/{format}`, `art` `eine-seite` oder `voll`, `format` `pdf` oder `docx`. Antwort ist die Datei mit `Content-Disposition` nach RFC 5987 und `Cache-Control: no-store`
  - `GET /api/akten/{id}/berichte` → je Art: `moeglich`, `grund`, `letzter {format, am, geaendert}`, dazu die Angaben der Seite aus dem Mockup
  - `PUT /api/akten/{id}/abschluss` mit `{ "abgeschlossen": true | false }`

- [ ] **Step 1: Failing tests**

```csharp
[Fact] void Datenbank_mit_Stand_2_wird_ergaenzt()     // Akten bleiben, bericht ist da
[Fact] void Bericht_kommt_als_Datei_mit_Namen()       // Umlaute im Kundennamen
[Fact] void Bericht_wird_nicht_gespeichert()          // Datenordner enthält weder .pdf noch .docx, Tabelle nur Prüfsumme
[Fact] void Geaendert_nach_neuem_Text()
[Fact] void Abschliessen_erst_ab_Bericht_bereit()     // sonst 409
[Fact] void Abgeschlossene_Akte_liefert_weiter_Berichte()
[Fact] void Wieder_oeffnen_stellt_den_Stand_her()     // BerichtBereit bei gültiger Auswahl, sonst InBewertung
[Fact] void Unbekannte_Art_oder_Format_ergibt_404()
[Fact] void Kunde_loeschen_entfernt_auch_die_Berichtszeilen()
```

- [ ] **Step 2:** `--filter "BerichtApiTests|AktenTests"`. Expected: FAIL
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4:** Expected: PASS
- [ ] **Step 5: Commit** «Berichte abrufen, Akte abschliessen»

### Task 7: Startseite, Kundenakte und Seite «Bericht»

**Files:**
- Create: `src/AssessmentAssistent/wwwroot/js/08-bericht.js`
- Modify: `wwwroot/js/02-rahmen.js`, `03-kunden.js`, `app.css`, `index.html`
- Test: `tests/ui/durchlauf.js`

**Interfaces:**
- Consumes: Schnittstellen aus Tasks 1 und 6

Startseite nach `B1`: vier Spalten je Stand, Karte mit Zahlen, nächstem Schritt und einem Knopf, dazu die Zeile zu alten Regeln. Kundenakte nach `B2`. Neue Adresse `#/akte/{id}/bericht` nach `bericht-seite.png`. Jede Zahl ist ein Link zur gefilterten Befundliste, auch null.

- [ ] **Step 1: Durchlauf erweitern, er schlägt fehl**
  - Leere Startseite: ein Satz und «ZIP importieren»
  - Ein Kunde wandert durch alle vier Spalten: importieren, wählen, Bericht erstellen, abschliessen
  - Klick auf «mittel 1» öffnet die Liste mit genau diesem einen Befund
  - PDF und Word herunterladen: Dateiname stimmt, Datei beginnt mit `%PDF` oder `PK`
  - Nach «Text bearbeiten» steht «hat sich etwas geändert»
  - Abgeschlossene Akte: kein «Neu bewerten», nach «Wieder öffnen» wieder da
  - Breite 400: kein waagrechtes Scrollen. Keine Fehler in der Konsole
- [ ] **Step 2:** `dotnet build src/AssessmentAssistent && node tests/ui/durchlauf.js`. Expected: FAIL bei der leeren Startseite
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4:** `BILDER=/tmp/b node tests/ui/durchlauf.js`. Expected: «Durchlauf grün». Bilder mit den Mockups vergleichen
- [ ] **Step 5: Commit** «Startseite, Kundenakte und Bericht»

### Task 8: Demo mit bestätigten Regeln, Container, Pull Request

**Files:**
- Modify: `demo/regeln/` (Beispiele zu Defender und FSLogix entfernen), `demo/daten/*.json`, `demo/regeln/STAND`, `Demo/DemoDaten.cs`, `tests/container.sh`, `README.md`, `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`
- Test: `DemoTests.cs`

**Interfaces:**
- Produces: `DemoDaten.Regeln()` liefert die Regeln aus `regeln/defender` und `regeln/fslogix` sowie die Beispiele `DEMO-*`

- [ ] **Step 1: Failing tests**

```csharp
[Fact] void Demo_nutzt_die_bestaetigten_Regeln()      // DEF-001 bis 006, FSL-001 bis 004
[Fact] void Uebrige_Regeln_der_Demo_sind_als_Beispiel_gekennzeichnet()
[Fact] void Alle_vier_Staende_kommen_vor()
[Fact] void Jede_Demo_Akte_mit_Bewertung_ergibt_beide_Berichte() // PDF und Word, mit «DEMO»
[Fact] void Demo_enthaelt_einen_uebernommenen_KiHinweis()        // «Erfundenes Beispiel»
```

- [ ] **Step 2:** `--filter DemoTests`. Expected: FAIL
- [ ] **Step 3: Umsetzen.** Demodaten mit den Feldnamen des Sammlers, etwa `Zustand/RealTimeProtectionEnabled`. `tests/container.sh` erstellt zusätzlich ein PDF im Container, dort gibt es keine Schriften des Systems
- [ ] **Step 4: Alles prüfen**
  - `dotnet test tests/AssessmentAssistent.Tests --nologo`. Expected: 0 failed
  - `node tests/ui/durchlauf.js`. Expected: «Durchlauf grün»
  - `ABBILD=aa:probe bash tests/container.sh`. Expected: alle Punkte grün
  - `dotnet list src/AssessmentAssistent package --include-transitive --vulnerable`. Expected: keine Meldung
- [ ] **Step 5: Commit, Pull Request**, Bilder und je ein Demo-Bericht als PDF und Word an Guy

## Abnahme

- [ ] Vom ZIP bis zum Bericht in PDF und Word ohne Handarbeit an Dateien
- [ ] Jede Zahl auf Startseite und Kundenakte öffnet die passende Liste
- [ ] PDF und Word enthalten dieselben Aussagen, jede mit Quelle
- [ ] Guy hat beide Word-Dateien in Microsoft Word geöffnet
- [ ] Danach: Erinnerung an die unabhängige Prüfung mit 3 Prüfern
