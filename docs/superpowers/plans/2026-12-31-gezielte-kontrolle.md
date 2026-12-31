# Gezielte Kontrolle Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Nach dem Beheben liest der Sammler nur die Systeme und Bereiche, die eine offene Kontrolle braucht, und die App ersetzt nur diese.

**Architecture:** Die App rechnet aus den wartenden Befunden einen Auftrag (`kontrolle.json`) und legt ihn auf Wunsch neben den Sammler. Der Sammler (1.19) liest danach und schreibt ein ZIP im Format 4. Die App hängt jeden neu gelesenen Bereich an den neuen Import, das System bleibt beim alten. So behält jeder Bereich sein Datum.

**Tech Stack:** PowerShell 5.1 und eingeschränkter Sprachmodus, .NET 10, SQLite, JavaScript ohne Bibliothek.

**Spec:** `docs/superpowers/specs/2026-12-31-sammler-fuenf-ideen-design.md`, Abschnitt 4. Bilder: `docs/mockups/app/kontrolle-auftrag.png`, `docs/mockups/sammler-gui/14-kontrolle.png`

Freigabe: Guy am 31.12.2026, «nimm bei entscheidungen immer deine empfehlung».

## Global Constraints

- Der Sammler liest nur. Aus der Datei führt er nichts aus: nur bekannte Bereiche, gültige Namen, höchstens 500 Systeme, höchstens 1 MB. Die Prüfung gegen Namen im Internet gilt weiter.
- Kein Kundenname im Auftrag. Inhalt: Format, Tag, Modus, Tage, Systeme mit Rolle und Bereichen.
- Ein Auftrag je Modus. Ereignisse mindestens so viele Tage wie beim ersten Mal, höchstens 30.
- ZIP Format 4, Schemastand 14, Sammler 1.19.
- Ein unbekanntes System lehnt den ganzen Import ab. Ein nicht lesbarer Bereich lässt den alten Wert stehen, die Kontrolle meldet «nicht prüfbar».

## Entscheide

| Punkt | Entscheid | Grund |
|---|---|---|
| Datum je Bereich | Neue Spalte `bereich.import_id`, leer heisst: vom Import des Systems. Kein Umzug der Systeme | Entfernt jemand die Kontrolle, fehlt nur das neu Gelesene. Alles andere bleibt |
| Gescheiterter Versuch | `bereich.versuch_id` und `bereich.versuch_grund` | Alter Wert bleibt, Grund wird gezeigt |
| Welche Befunde | «Kontrolle offen», dazu «nicht neu gelesen», «nicht prüfbar», «zu früh» | Bei «besteht noch» wird zuerst weiter behoben |
| Welche Bereiche | Bereiche der Regel, ihrer Bedingungen und bei Ereignissen die Version, soweit die Akte sie auf dem System kennt | Ein Worker mit nur Ereignissen bliebe sonst nicht, was er ist |
| Älteres ZIP | Ist der Bereich in der Akte neuer, bleibt er. Ist alles neuer, lehnt die App ab | Kein Rückschritt |
| Active Directory | Nur auf dem Verwaltungsserver, der es zuerst las. Sonst nennt der Sammler ihn | Name muss zur Akte passen |
| Start auf einem Worker | Der Sammler liest nur diesen, die übrigen nennt er | Von Worker zu Worker fehlt meist das Recht |
| «statt 9 Systeme» im Sammler | Fällt weg, dort steht nur «statt 10 Bereiche» | Der Auftrag nennt laut Konzept keine Gesamtzahl |

## Review Focus

- Auftrag mit fremdem Inhalt (Skript, Pfad, Internetname, unbekannter Bereich): wird abgelehnt, mit Grund, nichts läuft.
- Kontrolle zweimal hintereinander, danach volles Lesen: keine verwaisten Importe, keine alten Daten.
- System gleichzeitig als Verwaltungsserver und Server in der Akte: jede Rolle behält ihre Bereiche.
- Kontrolle am falschen Kunden oder anderen Mandanten: abgelehnt, Akte unverändert.
- Akte mit Kontrolle ausgeben und einlesen: Daten je Bereich bleiben gleich.

---

### Task 1: Import einzelner Bereiche

**Files:** Modify `Akten/Schema.sql`, `Akten/Datenbank.cs`, `Import/SammlerZip.cs`, `Import/Importe.cs`, `Regeln/SystemDaten.cs`; Test `KontrollimportTests.cs`, `SammlerZipTests.cs`

**Produces:** `ZipInhalt.Kontrolle` (bool), `Importergebnis.Bereiche` (int, 0 bei vollem Lesen), `Bereichsstand.Beginn`, `.Importiert`, `.Versuch` (`record Leseversuch(string Beginn, DateTime Importiert, string Grund)`), `SystemDaten.BeginnVon(bereich)`, `SystemDaten.ImportiertVon(bereich)`, `Importzeile.Kontrolle`.

- [ ] Tests: nur gelesene Bereiche ersetzt; Datum je Bereich; `daten_vom` ist das älteste geltende; nicht gelesen lässt den alten Wert; unbekanntes System 409; anderer Mandant 409; älteres ZIP 409; Entfernen der Kontrolle lässt den Rest; volles Lesen danach räumt die Kontrolle weg; beide Rollen getrennt; Umstellung von 13 auf 14; Format 5 abgelehnt.
- [ ] Bauen, Tests grün, Commit.

### Task 2: Datum des Bereichs verwenden

**Files:** Modify `Akten/Kontrolle.cs`, `Akten/Behebungen.cs`, `Akten/KiUebertragungen.cs`, `Regeln/Bewerter.cs`, `Regeln/Ereignisse.cs`, `Auswertungen/Betrieb.cs`, `Sicherheit/Programmpruefung.cs`, `Weitergabe/Aktenweitergabe.cs`, `Api/BefundApi.cs`; Create `Regeln/Regelbereiche.cs`

**Produces:** `Regelbereiche.Eigene(Regel) -> string[]` (Bereiche des Sammlers, deren Wert die Regel prüft), `Regelbereiche.Alle(Regel) -> string[]` (mit Bedingungen und Version bei Ereignissen).

- [ ] Tests: Kontrolle «behoben» nur aus dem Bereich der Regel; ein neu gelesener anderer Bereich zählt nicht; gescheiterter Versuch gibt «nicht prüfbar» mit Grund; `Regelbereiche` kennt jede Regel des Satzes; Weitergabe behält Daten je Bereich.
- [ ] Bauen, Tests grün, Commit.

### Task 3: Auftrag in der App

**Files:** Create `Akten/Kontrollauftrag.cs`, `Api/KontrolleApi.cs`; Modify `Sammler/Sammlerpaket.cs`, `wwwroot/js/04-anleitung.js`, `03-kunden.js`, `14-systeme.js`; Test `KontrollauftragTests.cs`, `tests/ui/durchlauf.js`

**Produces:** `GET /api/akten/{id}/kontrolle` → Liste je Modus `{modus, befunde, tage, gesamt, systeme:[{name, rolle, bereiche}]}`; `GET …/kontrolle/{modus}/auftrag` (`kontrolle.json`); `GET …/kontrolle/{modus}/paket` (ZIP des Sammlers mit `kontrolle.json`).

- [ ] Tests: Systeme und Bereiche, Tage, zwei Modi, kein Kundenname, leer ohne wartende Befunde, 404 ohne Auftrag, ZIP enthält die Datei.
- [ ] Kasten im Schritt «Kontrolle» nach Mockup, Import nennt die Kontrolle, «Importierte Daten» zeigt sie.

### Task 4: Sammler 1.19

**Files:** Modify `sammler/Sammler.ps1`, `sammler/tests/Test-Sammler.ps1`, `sammler/tests/Befehle.psd1`, `SammlerVertragTests.cs`

**Produces:** `Read-Kontrolle([string]$Ordner)` → `@{ Fehler; Erstellt; Modus; Tage; Systeme }` oder nichts; Schalter `-OhneAuftrag`; interner Parameter `-Bereiche` (nur mit «Ziel»); ZIP Format 4.

- [ ] Tests: gültiger Auftrag liest nur diese Bereiche, Format 4, Rollen; jede Art ungültiger Inhalt abgelehnt; Internetname; eigener Server direkt; AD nur dort; Worker liest nur sich; Entra ID; Abbruch ohne ZIP; Fenster und Textmodus zeigen Auftrag und lassen ihn verwerfen; Vertrag mit der App.

### Task 5: Unterlagen und Übernahme

- [ ] `sammler/LIESMICH.txt`, `README.md`, `docs/ABNAHME.md`, eigene Entscheide, ZIP 1.19, ganze Testläufe einmal, Pull Request, Übernahme bei grün.
