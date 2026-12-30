# Programme auf Sicherheit und Aktualität prüfen: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Die App erkennt bekannte Sicherheitslücken und ältere Versionen der installierten Programme und macht daraus belegte Befunde.

**Architecture:** Ein täglicher Ablauf bei GitHub baut aus öffentlichen Quellen eine Datei. Der Befehl dafür steckt in der App selbst, damit Bau und Vergleich denselben Code für Versionen nutzen. Die App lädt die Datei per Klick und vergleicht auf dem Gerät. Je Produkt entsteht ein gewöhnliches `Ergebnis`, so funktionieren Befundliste, Auswahl und Berichte weiter.

**Tech Stack:** .NET 10, SQLite, JavaScript ohne Rahmenwerk, GitHub Actions. Keine neuen Pakete

**Spec:** `docs/superpowers/specs/2026-12-29-programme-sicherheit-design.md`

**Mockups:** `docs/mockups/app/programme.png`, `programme-befund.png`, `programme-einstellungen.png`

**Lieferung:** ein Branch, ein Pull Request, ein Commit pro Task

**Stand:** von Guy freigegeben am 29.12.2026, Bau mit Opus 5.6

## Global Constraints

- «Der Vergleich ist reine Logik ohne KI.» «Keine Geheimnisse im Repository.»
- Jede Regel braucht eine öffentliche Herstellerquelle und `stand_der_quelle`
- Frist 14 Tage, Liste alt ab 7 Tagen, CVSS-Grenzen 9,0 und 7,0: immer als «Erfahrungswert fleXunite» ausweisen
- Ohne Klick keine Verbindung. Die Anfrage enthält keine Angaben über Kunden, Programme oder das Gerät ausser dem festen Namen `AssessmentAssistent`
- Der Sammler bleibt unverändert
- Tests, Demo und Bilder nur mit erfundenen Kunden und Systemen. Erfundene Lücken heissen `CVE-0000-…`
- Schweizer Rechtschreibung, die Oberfläche nutzt «Sie»

## Review Focus

1. Zwei Zweige nebeneinander, etwa Firefox und Firefox ESR: Eine Lücke im einen Zweig trifft den anderen nie (Task 2)
2. Dasselbe Produkt steht auf einem System zweimal, mit 32 und 64 Bit oder alt und neu: Die älteste Version zählt (Task 4)
3. Die Liste ist geladen, das Produkt hat aber unausgewertete Meldungen: nie «erfüllt» (Task 4)
4. Kein Internet, abgebrochener Download oder kaputte Datei: Die bisherige Liste bleibt gültig (Task 5)
5. Eine Akte oder `.akte` von früher ohne Liste: gleiche Befunde wie vorher, bis zur nächsten Bewertung (Task 5)

---

### Task 1: Produkte an echten Einträgen prüfen

**Files:** Create `listen/programme.yaml`, `listen/luecken-von-hand.yaml`. Modify `listen/LIESMICH.md`

**Interfaces:** Produces
- `programme.yaml`, je Produkt: `id` (`PRG-001`), `name`, `art` (`programm` | `windows` | `office` | `teams`), `erkennen` (Muster mit `*` auf den Namen), `hersteller` (Muster), `zweig` (Beginn der Version, freiwillig), `weg` (`automatisch` | `von-hand`), `cve` (`hersteller`, `produkt`, `aussteller`), `quellen` (erlaubte Hosts des Herstellers), `winget` (Kennung, freiwillig)
- `luecken-von-hand.yaml`, je Eintrag: `cve`, `produkt` (`PRG-…`), `von` (freiwillig), `behoben_ab`, `cvss` (freiwillig), `veroeffentlicht`, `quelle`, `stand_der_quelle`

- [ ] Für jedes der 20 Produkte mindestens drei Einträge aus 2026 lesen: Schreibt der Hersteller selbst, sind Beginn und Ende Zahlen, passt die Version zur Schreibweise in der Registry
- [ ] Jedes Produkt einteilen: automatisch, von Hand, gestrichen. Für «von Hand» die Meldungen der letzten 24 Monate mit Quelle eintragen
- [ ] In `LIESMICH.md` Aufbau, Pflege und Lizenzhinweise der Quellen beschreiben
- [ ] **Halt:** Tabelle mit Einteilung und Aufwand der Pflege an Guy. Erst nach seiner Antwort weiter
- [ ] Commit

### Task 2: Versionen vergleichen

**Files:** Create `src/AssessmentAssistent/Sicherheit/Produktversion.cs`, `Versionsbereich.cs`. Test `tests/AssessmentAssistent.Tests/ProduktversionTests.cs`

**Interfaces:** Produces
- `Produktversion.Lies(string text) -> Produktversion?`, `IComparable<Produktversion>`. Nur Zahlen mit Punkten, 1 bis 6 Stellen. Fehlende Stellen gelten als 0. Alles andere ergibt `null`
- `record Versionsbereich(Produktversion? Von, Produktversion Bis, bool BisEingeschlossen)` mit `bool Enthaelt(Produktversion v)`

- [ ] Tests: `9.0 < 10.0`, `25.0 == 25.00`, `10.0.20348.999 < 10.0.20348.5256`. `2402 LTSR CU2`, `24.09 (x64)`, leer und `-1` ergeben `null`
- [ ] Tests zum Bereich: `Von` und `Bis` gleich, ohne eingeschlossenes Ende, gilt als «alles vor `Bis`» (Schreibweise von Google). `0`, `unspecified` und leer als Beginn heissen «von Anfang an». Ein Bereich ab `140.0` enthält `128.5` nicht (Firefox ESR)
- [ ] `dotnet test tests/AssessmentAssistent.Tests --filter Produktversion` rot, umsetzen, grün
- [ ] Commit

### Task 3: Liste bauen, täglicher Ablauf

**Files:** Create `Sicherheit/Produkte.cs`, `Sicherheit/Sicherheitsliste.cs`, `Sicherheit/Listenbau.cs`, `.github/workflows/sicherheitsliste.yml`. Modify `Program.cs`. Test `ListenbauTests.cs`, `SicherheitslisteTests.cs`

**Interfaces:**
- Consumes `Produktversion`, `Versionsbereich`
- Produces `record Luecke(string Cve, Versionsbereich Bereich, string BehobenAb, decimal? Cvss, bool Ausgenutzt, DateOnly Veroeffentlicht, string Quelle, DateOnly StandDerQuelle)`
- Produces `record Produktstand(string Id, IReadOnlyList<Luecke> Luecken, int NichtAusgewertet, string? NeusteVersion)`
- Produces `record Sicherheitsliste(int Format, DateTime Erstellt, string Hinweis, IReadOnlyList<Produktstand> Produkte)` mit `static Sicherheitsliste Lies(byte[] inhalt)`. `Format` ist 1, `Hinweis` trägt den Lizenztext des CVE-Verzeichnisses
- Produces `Produkte.Laden(string ordner) -> IReadOnlyList<Produkt>`, Felder wie in Task 1
- Produces Befehl `AssessmentAssistent.dll sicherheitsliste <Ordner CVE> <Datei CISA> <Datei winget> <alte Liste oder -> <Ziel>`, Rückgabe 0 oder 1

- [ ] Tests mit erfundenen Einträgen im echten Format: Eintrag des Herstellers mit Zahlen wird zur Lücke. Eintrag eines Dritten oder mit Text als Version erhöht `NichtAusgewertet`. Steht dieselbe CVE in `luecken-von-hand.yaml`, zählt der Eintrag von Hand und `NichtAusgewertet` steigt nicht. Zurückgezogene Einträge zählen nirgends
- [ ] Tests: `BehobenAb` stammt aus `lessThan`, sonst aus dem folgenden Eintrag `unaffected`, sonst «neuer als X». CVSS des Herstellers geht dem von CISA vor. Quelle ist der erste Verweis auf einen Host aus `quellen`, fehlt er, gilt der Eintrag als nicht ausgewertet
- [ ] Tests zum Schutz: Weniger als die Hälfte der bisherigen Lücken eines Produkts, eine leere Quelle oder ein unlesbarer CISA-Stand ergeben Rückgabe 1 und keine Datei
- [ ] Tests zu `Lies`: unbekanntes Format, mehr als 20 MB, Quelle ohne https oder mit fremdem Host werden abgelehnt
- [ ] Rot, umsetzen, grün
- [ ] Ablauf: täglich um 04:37 UTC und von Hand, nur auf `main`. Lädt die Tagesdatei des CVE-Verzeichnisses, die JSON-Datei von CISA und je Produkt die neuste Version aus winget. Schreibt mit einem einzigen Commit in den Branch `sicherheitsliste`. `contents: write` nur für den Schritt, der schreibt. Aktionen mit Prüfsumme festlegen wie in `pakete.yml`
- [ ] Im Pull Request den Bau ohne Schreiben laufen lassen, Dauer und Dateigrösse in der Beschreibung nennen
- [ ] Commit

### Task 4: Bewerten

**Files:** Create `Sicherheit/Programmpruefung.cs`. Modify `Regeln/Regel.cs`, `Regeln/Bewerter.cs`. Test `ProgrammpruefungTests.cs`, `BewerterTests.cs`

**Interfaces:**
- Consumes `Sicherheitsliste`, `Produkt`, `SystemDaten`
- `Regel` erhält freiwillig `Programm` (`Produktname`, `Frist`). Genau eines von `Pruefung`, `Ereignis` und `Programm` ist gesetzt. Neuer Bereich `programm`
- `Ergebnis` erhält freiwillig `Luecken: IReadOnlyList<Luecke>` und `BehobenAb: string?`
- Produces `Programmpruefung.Pruefe(IReadOnlyList<Produkt>, Sicherheitsliste?, IReadOnlyList<SystemDaten>, int fristTage) -> (IReadOnlyList<Ergebnis> Ergebnisse, Programmbild Bild)`
- Produces `record Programmbild(DateTime? ListeVom, string? Pruefsumme, IReadOnlyList<Programmzeile> Offen, IReadOnlyList<string> Unbekannt, IReadOnlyList<string> NichtPruefbar, IReadOnlyList<Versionszeile> Neuer, int SeitDemLesen)`

- [ ] Tests zum Befund: Version vor `BehobenAb`, Korrektur am Lesetag 14 Tage alt, ergibt «abweichend». 13 Tage ergibt «erfüllt» mit Grund «1 Lücke, Korrektur noch in der Frist». 1 Tag alt und ausgenutzt ergibt «abweichend». Nach dem Lesetag veröffentlicht erhöht nur `SeitDemLesen`, auch wenn ausgenutzt
- [ ] Tests zur Schwere: ausgenutzt oder 9,0 ergibt hoch, 8,9 mittel, ohne Wert mittel, 6,9 tief
- [ ] Tests zu «nicht prüfbar»: keine Liste, Version nicht lesbar, Programme nicht gelesen, `NichtAusgewertet` 1 ohne Treffer. Mit Treffer bleibt es «abweichend», die offene Meldung steht als Lücke daneben
- [ ] Tests zum Erkennen: 32 und 64 Bit auf einem System zählen einmal mit der ältesten Version. Name passt, Hersteller nicht: unbekannt. Windows über Build und `InstallationType`, Office über `VersionToReport`, Teams über den Bereich `teams-edge`. Verwaltungsserver zählen nicht
- [ ] Test: Zweimal mit gleicher Eingabe ergibt byteweise dasselbe JSON
- [ ] Texte festlegen: Titel «{Name} hat bekannte Sicherheitslücken», Massnahme «{Name} auf Version {BehobenAb} oder neuer aktualisieren und den Updateweg im Image prüfen.» Bei Servern ohne «im Image»
- [ ] Rot, umsetzen, grün. Commit

### Task 5: Laden und speichern

**Files:** Create `Sicherheit/Listenablage.cs`, `Api/SicherheitslisteApi.cs`. Modify `Program.cs`, `Akten/Schema.sql`, `Akten/Datenbank.cs`, `Akten/Bewertungen.cs`, `Akten/Einstellungen.cs`, `Auswertungen/Grenzwerte.cs`, `Updates/GitHubReleases.cs` (gemeinsames Laden herauslösen), `Regeln/Regel.cs` (`Herstellerseite`), `Demo/`, `demo/`. Test `ListenablageTests.cs`, `BewertungenTests.cs`, `DemoTests.cs`, `AktenweitergabeTests.cs`

**Interfaces:**
- Consumes `Sicherheitsliste.Lies`, `Programmpruefung.Pruefe`
- Produces `Listenablage.Stand() -> Listenstand(DateTime? Erstellt, int Produkte, int NichtAusgewertet, bool Alt)`, `Listenablage.Laden(CancellationToken) -> Listenstand`. Datei `sicherheitsliste.json` im Datenordner
- Produces `GET` und `POST /api/sicherheitsliste`
- Spalte `bewertung.programme TEXT` (JSON `Programmbild`), `user_version = 8`. `Grenzwerte` erhält `LueckenTage` 14 und `ListeTage` 7

- [ ] Tests zum Laden mit nachgestelltem GitHub: Erst vollständig laden und prüfen, dann ersetzen. Abbruch, Fehler 404, kaputte Datei oder ältere Liste als die vorhandene lassen die bisherige stehen und melden den Grund. Die Anfrage geht an genau eine feste Adresse und trägt ausser `User-Agent` und `Accept` nichts Eigenes
- [ ] Tests zur Akte: Eine neue Liste ändert eine bewertete Akte nicht. «Neu bewerten» nimmt sie. Datenbank und `.akte` mit Stand 7 öffnen sich mit gleichen Befunden. `.akte` mit Stand 8 trägt die Ergebnisse, nicht die ganze Liste
- [ ] Test zur Demo: Laden ist gesperrt, es gilt `demo/sicherheitsliste.json` mit erfundenen Produkten und `CVE-0000-…`
- [ ] Rot, umsetzen, grün. Commit

### Task 6: Seite, Befund, Einstellungen, Berichte

**Files:** Create `wwwroot/js/13-programme.js`. Modify `wwwroot/index.html`, `js/01-grundlagen.js`, `03-kunden.js`, `04-befunde.js`, `05-einstellungen.js`, `app.css`, `Api/UmgebungApi.cs`, `Berichte/Berichtsinhalt.cs`, `Auswertungskapitel.cs`, `PdfBericht.cs`, `WordBericht.cs`, `js/08-bericht.js`. Test `BerichtsinhaltTests.cs`, `PdfBerichtTests.cs`, `PraesentationTests.cs`, `tests/ui/durchlauf.js`

**Interfaces:** Consumes `Programmbild`, `Ergebnis.Luecken`, `Listenstand`. Produces `GET /api/akten/{id}/programme`

- [ ] Tests zum Bericht: Kapitel «Programme» nennt Datum der Liste, offene Lücken, nicht geprüfte Programme und den Hinweis des CVE-Verzeichnisses. Abgewählte Karten fehlen. «Eine Seite» und die Präsentation nennen keine Systeme
- [ ] Test: Ohne geladene Liste steht im Bericht «Bekannte Sicherheitslücken wurden nicht geprüft», nicht einfach nichts
- [ ] Durchlauf im Browser: Liste laden, neu bewerten, Seite «Programme» öffnen, von dort zum Befund, als Befund wählen. Programmname `<img src=x onerror=alert(1)>` erscheint als Text
- [ ] Rot, umsetzen, grün. Drei Ansichten nach den Mockups. In der Kundenakte eine Zeile «Programme» in der Tabelle der Bereiche und ein Knopf zur Seite
- [ ] Hinweis beim Erstellen des vollen Berichts: «Der Bericht nennt Systeme mit offenen Lücken. Bitte nur verschlüsselt weitergeben.»
- [ ] Bilder neben die Mockups halten. Commit

### Task 7: Abschluss

- [ ] Konzept vom 26.12. nachführen: Abschnitt 5 (dritte Verbindung), 7, 8, 11, 19. `CLAUDE.md` bleibt, die Regel dort betrifft den Sammler. `docs/ABNAHME.md` ergänzen: erster echter Lauf der Liste, Namen der Programme an einem echten System, drei Befunde von Hand bestätigen
- [ ] `src/AssessmentAssistent/LIZENZEN.txt`: Hinweise zu CVE, CISA und winget
- [ ] `dotnet test`, `tests/ui/durchlauf.js`, `tests/container.sh` grün
- [ ] Pull Request fertig beschreiben. Nach dem Merge den Ablauf einmal von Hand starten und prüfen, dass die App die Datei lädt
- [ ] Guy an eine unabhängige Prüfung erinnern, nicht selbst starten

## Was Guy tun muss

1. Erledigt am 29.12.2026: Datenquelle, Konzept, Plan und Mockups freigegeben
2. Nach Task 1 die Einteilung der Produkte bestätigen
3. Entscheiden, wer Einträge von Hand pflegt
