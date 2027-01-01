# Massnahmenplan als Excel Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Ein Klick liefert die Aufgaben als Excel-Datei, in der Kunde und Berater Verantwortliche und Termine eintragen.

**Architecture:** `Berichte/Plansammler.cs` stellt aus Befunden, Aufgaben und Vergleich einen `Planinhalt` zusammen. `Berichte/ExcelPlan.cs` setzt ihn mit dem vorhandenen Paket Open XML.

**Tech Stack:** .NET 10, DocumentFormat.OpenXml 3.5.1, JavaScript ohne Bibliotheken

**Spec:** `docs/superpowers/specs/2027-01-01-absicherung-und-funktionen-design.md`, Abschnitt 6

## Global Constraints

- Drei Blätter: Massnahmen, Befunde, Hinweise. Keine Formeln, keine Makros, keine Verbindungen.
- Texte mit `=`, `+`, `-` oder `@` am Anfang sind immer Text, auch nach dem Bearbeiten der Zelle.
- Reihenfolge und Aufwand sind als «Erfahrungswert fleXunite» ausgewiesen, ebenso eigene Schwellen.
- Ändert keine Akte und zählt nicht als Bericht.

## Entscheide

- Gleiche Reihenfolge und Nummern wie «Nach Aufgabe» in der App.
- Blatt «Befunde» enthält alle Abweichungen, auch bewusst akzeptierte mit Begründung. Letztere gehören zu keiner Massnahme.
- Keine Kontonamen: Dort steht die Anzahl, die Namen bleiben in der App. Servernamen stehen in der Datei, das Blatt «Hinweise» sagt es.
- «Seit dem letzten Assessment» nur mit der Akte, die die App nach dem Namen vorschlägt. Das Blatt «Hinweise» nennt sie.
- Auswahlliste für «Stand»: Offen, In Arbeit, Erledigt, Zurückgestellt. «Termin» nimmt nur ein Datum an.

## Review Focus

- Eigener Titel des Beraters mit `=HYPERLINK(…)`: Text.
- Unerlaubte Zeichen und über 32’767 Zeichen in einer Zelle: Datei bleibt lesbar.
- Keine offenen Befunde: Datei mit leerem Blatt «Massnahmen» und einem Satz dazu.
- Akte ohne Bewertung: Ablehnung mit dem nächsten Schritt.
- Über 100 betroffene Systeme: gekürzt, mit Anzahl.

---

### Task 1: Inhalt und Datei

**Files:** Create `src/AssessmentAssistent/Berichte/Plansammler.cs`, `src/AssessmentAssistent/Berichte/ExcelPlan.cs`; Modify `Api/BerichtApi.cs`, `Program.cs`; Test `tests/AssessmentAssistent.Tests/MassnahmenplanTests.cs`

**Produces:** `Plansammler.Sammle(long akteId) → Planinhalt`; `ExcelPlan.Erstelle(Planinhalt) → byte[]`; `POST /api/akten/{id}/massnahmenplan`

- [x] Tests zuerst: Blätter, Spalten, «Review Focus», Prüfer von Open XML ohne Fehler, Auswahlliste, Datenbank unverändert
- [x] Umsetzen, Tests grün, Datei in LibreOffice ansehen

### Task 2: Oberfläche

**Files:** Modify `wwwroot/js/04-befunde.js`, `tests/ui/durchlauf.js`, README, `docs/ABNAHME.md`

- [x] Knopf bei den Aufgaben, UI-Durchlauf, alle Tests, Pull Request
