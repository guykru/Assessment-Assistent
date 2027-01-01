# Vergleich mit dem letzten Assessment Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Der Berater sieht je Regel, was seit einem früheren Assessment neu, behoben oder unverändert ist.

**Architecture:** `Regeln/Assessmentvergleich.cs` vergleicht zwei Listen gespeicherter Befunde, reine Logik. `Akten/Vergleiche.cs` wählt die Akten und liest. Eine Seite unter «Überblick» zeigt das Ergebnis, die gewählte Akte steht nur in der Adresse.

**Tech Stack:** .NET 10, JavaScript ohne Bibliotheken

**Spec:** `docs/superpowers/specs/2027-01-01-absicherung-und-funktionen-design.md`, Abschnitt 5

## Global Constraints

- Liest nur gespeicherte Bewertungen, ändert keine Akte. Kein neues Feld in der Datenbank und im Berichtsinhalt.
- «Behoben» nur, wenn die Regel heute sicher erfüllt ist.
- Der Vergleich ist reine Logik ohne KI.

## Entscheide

- Kundennamen sind in der App eindeutig. «Gleicher Kundenname» heisst deshalb: gleich bis auf Wörter mit Ziffern («Muster AG», «Muster AG 2025»), oder ein Name aus mindestens zwei Wörtern beginnt den anderen («Muster AG Nachkontrolle»).
- Zur Wahl stehen nur bewertete Akten mit älteren Daten. Vorgeschlagen ist die neuste mit passendem Namen. Ohne passenden Namen wählt die App nie selbst: Ein Vergleich mit einem fremden Kunden wäre falsch.
- «Nicht vergleichbar», zusätzlich zum Konzept: Die Regel prüft heute anders als damals, oder kein heute betroffenes System war damals gelesen (bei «neu»), oder kein damals betroffenes ist heute gelesen (bei «behoben»).
- Sind nur einzelne damals betroffene Systeme heute nicht gelesen, gilt «behoben» mit einem Hinweis und deren Anzahl.
- Nicht vergleichbare stehen nur in der Liste, wenn sie auf einer Seite abweichen. Der Rest ist eine Zahl.
- Kein Teil im Bericht: Ein neues Feld würde bestehende Berichte als geändert zeigen.

## Review Focus

- Keine frühere Akte: Die Seite erklärt, wie man das nächste Assessment in eine neue Akte legt.
- Akte ohne Bewertung, fremde oder gelöschte Akte in der Adresse: klare Meldung, kein Absturz.
- Regel weggefallen oder neu: nicht vergleichbar mit Grund.
- Verzeichnis, Mandant und Citrix: von einem anderen System gelesen als damals, trotzdem vergleichbar.
- Abgeschlossene Akte auf einer oder beiden Seiten: lässt sich vergleichen, nichts ändert sich.

---

### Task 1: Logik und Schnittstelle

**Files:** Create `src/AssessmentAssistent/Regeln/Assessmentvergleich.cs`, `src/AssessmentAssistent/Akten/Vergleiche.cs`, `src/AssessmentAssistent/Api/VergleichApi.cs`; Test `tests/AssessmentAssistent.Tests/VergleicheTests.cs`

**Produces:** `enum Vergleichsstand { Neu, Behoben, Unveraendert, NichtVergleichbar }`; `Assessmentvergleich.Aus(IReadOnlyList<Befund> damals, Schwellen damalsSchwellen, IReadOnlyList<Befund> heute, Schwellen heuteSchwellen) → Vergleichsbild(Zeilen, Erfuellt, OhneAussage)`; `Vergleiche.Lies(long id, long? mit) → Aktenvergleich`; `GET /api/akten/{id}/vergleich?mit=`

- [x] Tests zuerst: vier Ergebnisse, Gründe, «Review Focus», Vorschlag nach Namen, Inhalt der Datenbank unverändert
- [x] Umsetzen, Tests grün

### Task 2: Oberfläche und Demo

**Files:** Create `wwwroot/js/03-vergleich.js`, `demo/daten/vorjahr-muster-ag.json`; Modify `index.html`, `02-rahmen.js`, `03-kunden.js`, `tests/ui/durchlauf.js`, README, `docs/ABNAHME.md`

- [x] Mockup, Zeile im Überblick, Seite, Demo-Akte «Muster AG 2025», UI-Durchlauf, alle Tests, Pull Request
