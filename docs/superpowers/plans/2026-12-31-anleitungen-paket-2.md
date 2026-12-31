# Anleitungen, Paket 2: Kontrolle nach dem Beheben

> **Für Ausführende:** Mit superpowers:executing-plans Aufgabe für Aufgabe umsetzen.

**Ziel:** Nach dem neuen Lesen sagt die App je Befund, ob er behoben ist, mit Vorher und Nachher je System.

**Aufbau:** `Akten/Kontrolle.cs` rechnet aus Behebung, Bewertung und Systemdaten, ohne Uhr, Netz und Datenbank. `Behebungen` speichert dafür, welche Häkchen beheben und wann ein Befund behoben war (Schemastand 12). Die Oberfläche zeigt das Ergebnis im Befund, in den Listen und im Überblick.

**Konzept:** `docs/superpowers/specs/2026-12-31-anleitungen-design.md`, Abschnitt «Kontrolle nach dem neuen Lesen». Bild: `docs/mockups/app/anleitung-3-kontrolle.png`.

**Freigabe:** Konzept von Guy freigegeben. Plan nach Guys Vorgabe vom 31.12.2026 («nimm bei entscheidungen immer deine empfehlung») selbst freigegeben, Bau mit Opus 5.6.

## Feste Vorgaben

- Reine Logik ohne KI. Ein Häkchen allein ergibt nie «behoben»
- Ohne Häkchen bei «Beheben» oder «Bekannte Ursache» keine Kontrolle
- Regeln, Schweren und Zahlen ändern sich nicht. Der Sammler ändert sich nicht
- Von Konten nur die Anzahl, keine Namen
- Texte in der App mit «Sie», Schweizer Rechtschreibung, «Erfahrungswert fleXunite» bei der Mindestdauer

## Entscheide in diesem Plan

1. **Neu gelesen** ist ein System, wenn sein ZIP nach dem letzten Schritt zum Beheben importiert **und** danach gelesen wurde. Das ZIP nennt die Ortszeit des Systems, das Häkchen stammt aus der App. Annahme: gleiche Zeitzone (offen)
2. Welche Häkchen beheben, steht bei jedem Häkchen in der Akte. Ändert sich die Anleitung später, bleibt die Kontrolle gleich
3. Solange kein betroffenes System neu gelesen ist, zeigt die App weiter nur den Fortschritt
4. «Behoben» bleibt stehen, bis der Fehler wiederkommt («wieder aufgetreten») oder ein neuer Schritt zum Beheben abgehakt ist
5. Ist die Mindestdauer ausgeschaltet, gilt für Ereignisse trotzdem mindestens ein Tag
6. Worker, deren Protokolle mit jedem Neustart beginnen, zählen ihre Tage zusammen, wie bei der Bewertung
7. Trifft eine Regel nicht mehr zu («nicht anwendbar»), heisst das «nicht prüfbar» mit Grund, nicht «behoben»

## Prüfschwerpunkte

- Ein ZIP wurde vor dem Beheben gelesen und erst danach importiert: kein «behoben»
- Von mehreren betroffenen Systemen fehlt eines im neuen ZIP: «nicht neu gelesen»
- Ein neues System weicht ab, alle alten sind gut: «besteht noch», mit Namen
- Ein Protokoll reicht nicht bis zum Beheben zurück: «zu früh», nie «nicht mehr aufgetreten»
- Entfernter Import: Auch ein daraus gewonnenes «behoben» verschwindet

---

### Aufgabe 1: Speichern, was die Kontrolle braucht

**Dateien:** `Akten/Schema.sql`, `Datenbank.cs`, `Behebungen.cs`, `Weitergabe/Aktenweitergabe.cs`, `Api/AnleitungApi.cs`, `Anleitungen/Anleitungsbild.cs`; Tests `BehebungenTests`, `AktenTests` (Umstellung), `AktenweitergabeTests`

**Ergibt:**
- `behebung_schritt.behebt INTEGER NOT NULL DEFAULT 0`, `behebung.regel_sha256 TEXT`, `behebung.behoben TEXT`, Schemastand 12
- `Behebung(DateTime Begonnen, Erledigt, Vorher)` neu mit `DateTime? Behebend` (letztes behebende Häkchen), `DateTime? Behoben`, `string? RegelSha256`
- `Behebungen.Setze(akteId, regelId, schritt, erledigt, behebt)`; ein behebendes Häkchen löscht `behoben`
- `Anleitungsbild.Behebt(string schritt)`: Phase «Beheben» oder bekannte Ursache

- [ ] Tests: `Behebend_ist_das_letzte_behebende_Haekchen`, `Behebendes_Haekchen_loescht_behoben`, Umstellung von Stand 11 behält Häkchen, `zuerst-…` gilt als behebend, Weitergabe prüft die neuen Felder
- [ ] Umsetzen, Tests grün, Commit

### Aufgabe 2: Kontrolle rechnen

**Dateien:** neu `Akten/Kontrolle.cs`; `Regeln/SystemDaten.cs` (`Importiert`), `Import/Importe.cs`, `Regeln/Ereignisse.cs` (`Seit`); Test `KontrolleTests`

**Ergibt:**
- `enum Kontrollstand { Behoben, BestehtNoch, NichtNeuGelesen, NichtPruefbar, NichtMehrAufgetreten, TrittWeiterAuf, ZuFrueh, WiederAufgetreten }`
- `record Kontrollzeile(string System, string Rolle, string Vorher, DateTime VorherGelesen, string Nachher, DateTime? NachherGelesen, Kontrollstand Stand, string Grund)`
- `record Kontrolle(Kontrollstand Stand, DateTime Behebend, DateTime? Gelesen, IReadOnlyList<Kontrollzeile> Systeme, bool RegelGeaendert, int? TageGelesen, int? TageNoetig)`; neu dazugekommene Systeme haben `Vorher` leer
- `Kontrolle.Rechne(Behebung?, Ergebnis?, IReadOnlyList<SystemDaten>, Regelsatz, Schwellen, TimeZoneInfo) -> Kontrolle?`
- `Ereignisse.Seit(Regel, Ausnahmen, SystemDaten, DateTime ab) -> (int Anzahl, DateTime? Letztes, double Tage, bool SeitStart, string? Luecke)`

- [ ] Je Zeile der beiden Tabellen im Konzept ein Test, dazu die fünf Prüfschwerpunkte
- [ ] Umsetzen, Tests grün, Commit

### Aufgabe 3: «Behoben» merken, Schnittstelle

**Dateien:** `Bewertungen.cs` (nach dem Bewerten), `Behebungen.cs`, `Importe.cs` (Entfernen löscht `behoben`), `Api/BefundApi.cs`; Tests `KontrolleTests`, `AnleitungApiTests`

**Ergibt:** `GET befunde`: je Befund mit begonnener Anleitung `kontrolle`, dazu `behoben` (Regel-IDs, die behoben und nicht mehr abweichend sind)

- [ ] Tests: `Wieder_aufgetreten_nach_neuem_ZIP`, `Entfernen_loescht_behoben`, `Befunde_nennen_Kontrolle`
- [ ] Umsetzen, Tests grün, Commit

### Aufgabe 4: Oberfläche

**Dateien:** neu `wwwroot/js/04-kontrolle.js`; `04-anleitung.js`, `04-befunde.js`, `04-aufgaben.js`, `03-kunden.js`, `app.css`, `index.html`; `tests/ui/anleitung.js`

- Kasten im Befund: ein Satz, wann gelesen, Tabelle «Vorher und nachher», «Als Nächstes»
- Listen und Aufgaben: Ergebnis statt Fortschritt, nie nur mit Farbe
- Unter der Liste der Abweichungen zugeklappt «Behoben (n)», im Überblick ein Satz mit Anzahl und Link

- [ ] Durchlauf: abhaken, neues ZIP importieren, «behoben» und «besteht noch» sehen; Bild ansehen, auch schmal
- [ ] Commit

### Aufgabe 5: Abschluss

- [ ] README, `docs/ABNAHME.md`, ganzer Testlauf, Pull Request, nach grüner Prüfung übernehmen
