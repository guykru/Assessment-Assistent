# Fehlgeschlagene Citrix-Verbindungen Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Die App zeigt, wie viele Citrix-Verbindungen in den letzten 30 Tagen scheiterten, warum und in welcher Bereitstellungsgruppe, und bewertet es mit zwei Regeln.

**Architecture:** Der Sammler liest zwei fertige Tagessummen aus dem Citrix Monitor Service (`FailureLogSummaries`, `SessionActivitySummaries`) und schreibt Zahlen je Gruppe und Fehlercode in `citrix.json`. `Regeln/Verbindungsfehler.cs` rechnet daraus einmal das Bild für Karte, Bericht und Regeln.

**Tech Stack:** PowerShell 5.1, .NET 10, JavaScript ohne Bibliotheken

**Spec:** `docs/superpowers/specs/2027-01-01-absicherung-und-funktionen-design.md`, Abschnitt 4

## Global Constraints

- Der Sammler liest nur: GET an den Delivery Controller im Netz des Kunden, mit `$select`, ohne Benutzer und Endgeräte.
- Namen von Gruppen nur bei Gruppen mit mehreren Sitzungen. Persönliche Arbeitsplätze heissen oft wie ihre Benutzer und stehen zusammen in einer Zeile.
- Beide Grenzen sind «Erfahrungswert fleXunite»: mehr als 5 % gescheitert, mehr als 10 Verbindungen ohne freie Maschine oder Lizenz.
- Unter 100 Verbindungen sagt der Anteil nichts aus: «nicht prüfbar» mit Grund.
- Bestehende Prüfsummen von Berichten ändern sich nicht.

## Entscheide

- Tageswerte (`Granularity` 1440) statt Stunden: höchstens 30 Zeilen je Gruppe, und Citrix behält sie mindestens so lang wie Stundenwerte. Der angefangene Tag fehlt in beiden Summen.
- `UserCancellation` (26) zählt nicht als Fehler, steht aber als Zahl dabei. `None` (1) zählt nie.
- Ausfälle von Maschinen (`FailureCategory` 2) bleiben weg: Citrix nennt dort Höchstwerte statt Summen.
- Anteil = gescheitert / (gescheitert + Anmeldungen). Wiederverbindungen zählt Citrix nicht als Anmeldung, der Anteil ist eine Näherung. Das steht an der Karte.

## Review Focus

- Code, den die App nicht kennt: eigene Zeile «Ursache mit Code 99», kein Absturz.
- Gruppe inzwischen gelöscht: «Ohne Zuordnung», kein Name.
- Eine der beiden Abfragen scheitert: Ursachen bleiben sichtbar, der Anteil fehlt mit Grund.
- Keine Fehler, aber Anmeldungen: «keine», Regeln erfüllt.
- ZIP von Sammler bis 1.22 oder ohne Delivery Controller: nicht prüfbar mit dem passenden nächsten Schritt.

---

### Task 1: Sammler

**Files:** `sammler/Sammler.ps1`, `sammler/tests/{Attrappen.psm1,Test-Sammler.ps1}`, `sammler/LIESMICH.txt`

**Produces:** in `citrix.json`: `Verbindungen: {Von, Bis, Anmeldungen, Gruppen: [{Gruppe, Art, Anmeldungen, Fehler: [{Code, Anzahl, Letztes}]}]}`. `Art`: `Mehrere`, `Persönlich`, `Unbekannt`; `Gruppe` nur bei `Mehrere`. `Anmeldungen` ist leer, wenn nicht lesbar. `NichtLesbar`: `Verbindungen` oder `Verbindungen/Anmeldungen`

- [x] Tests zuerst: Summen je Gruppe und Code, Kategorie als Zahl und Text, keine Namen persönlicher Plätze, fehlende Felder, leer, Fehler 500 je Abfrage
- [x] `Read-CitrixVerbindungen`, Sammler 1.23, Commit

### Task 2: App

**Files:** `Regeln/Verbindungsfehler.cs`, `Auswertungen/Betrieb.cs`, `Api/BetriebApi.cs`, `Akten/Berichtswahl.cs`, `Berichte/{Auswertungskapitel,Berichtstexte}.cs`, `Regeln/{Bewerter,RegelLader,Gruende}.cs`, `wwwroot/js/{01-grundlagen,08-bericht,10-betrieb}.js`, Tests

**Produces:** `Verbindungsfehler.Ergaenze(SystemDaten) → SystemDaten` setzt `citrix/Fehler/{AnteilProzent,OhnePlatz}`; `Verbindungsfehler.Bild(JsonElement citrix) → Verbindungsbild?` mit `Gescheitert, Gesamt, AnteilProzent, Abgebrochen, Ursachen, Gruppen`

- [x] Tests zuerst: Rechnung, «Review Focus», Bericht, API
- [x] Karte nach Mockup, Zeile in der Kundenakte, Teil im Bericht, Commit

### Task 3: Regeln

**Files:** `regeln/citrix/CTX-001.yaml`, `CTX-002.yaml`, `anleitungen/citrix-*.yaml`, `listen/{aufgaben,abdeckung}.yaml`, Demo, README, `docs/ABNAHME.md`

- [x] Regeln, Anleitungen, Aufgabe, Demo-Daten, UI-Durchlauf, alle Tests, Pull Request
