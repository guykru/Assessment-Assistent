# Alle übrigen Befunde: Umsetzungsplan (Paket 3)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Jeder Befund ausserhalb der Ereignisse nennt Herkunft, Vergleich der Systeme und genaue Schritte.

**Architecture:** Der Sammler liest nur Namen von Registrywerten. Eine neue reine Klasse `Herkunft` bestimmt daraus bei der Bewertung die Herkunft. Schritte stehen in den Regeldateien. Die Oberfläche nutzt die Bausteine der Ereignisse.

**Tech Stack:** .NET 10, JavaScript ohne Rahmenwerk, PowerShell 5.1. Keine neuen Pakete

**Spec:** `docs/superpowers/specs/2026-12-30-alle-befunde-design.md`

**Lieferung:** ein Branch nach dem Merge von Pull Request 40, ein Pull Request, ein Commit pro Task. Danach App und Sammler 1.11

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.»
- «Der Vergleich ist reine Logik ohne KI.»
- «Jede Regel braucht eine öffentliche Herstellerquelle und das Datum «Stand der Quelle».» Seite vor dem Eintragen lesen
- «Eigene Schwellenwerte immer als «Erfahrungswert fleXunite» ausweisen.» Gilt auch für Aufwand und Reihenfolge
- Status, Schwere und Anzahl aller Befunde bleiben gleich. Prüfsummen bestehender Berichte auch
- Prüfbefehle lesen nur (`Get-`, `gpresult`, `reg query`)
- Nur erfundene Daten. Constrained Language Mode. Schweizer Rechtschreibung

## Review Focus

- ZIP von Sammler 1.10 und älter: «Herkunft nicht gelesen», nie «lokal eingestellt» (Task 2)
- Ausschluss mit Benutzerordner: Der Name steht auch in der Herkunft nicht (Task 1)
- Zwei Systeme mit verschiedener Herkunft: beide stehen da (Task 2)
- 200 Worker, 199 gleich: Der Vergleich bleibt lesbar, der eine steht zuoberst (Task 4)
- Konto in zwei Domänen mit gleichem Namen: Links verbinden sie nicht (Task 4)

### Task 1: Sammler liest die Herkunft

**Files:** Modify `sammler/Sammler.ps1` (`Read-Defender`, `Read-Gpo`, Beschreibung, Version 1.11), `sammler/LIESMICH.txt`. Test `sammler/tests/`, `tests/sammler-windows.ps1`, `SammlerVertragTests.cs`

**Interfaces:** Produces
- `defender.Herkunft = { Richtlinie: [Name], Mdm: [Name], AusschluesseRichtlinie: [Eintrag], AusschluesseMdm: [Eintrag] }`. Name relativ zum Ort, zum Beispiel `Real-Time Protection\DisableBehaviorMonitoring`. Nicht lesbar: Feld fehlt, Eintrag unter `NichtLesbar`
- `gpo.json = { Richtlinien: [{ Name, Werte: [Schlüssel\Name] }] }`, nur Werte unter Defender und FSLogix

- [ ] **Step 1:** Tests mit Attrappen: Wert als Richtlinie, über Intune, an keinem Ort, Zugriff verweigert, Ausschluss `C:\Users\erika.muster\x` ohne Namen in der Ausgabe, Gruppenrichtlinie ohne passende Werte fehlt in der Liste
- [ ] **Step 2:** `bash tests/sammler.sh`, erwartet: die neuen Tests scheitern
- [ ] **Step 3:** Umsetzen
- [ ] **Step 4:** Test bestanden, auch im eingeschränkten Sprachmodus. Windows-Lauf bei GitHub grün. Commit

### Task 2: Herkunft bestimmen

**Files:** Create `Regeln/Herkunft.cs`. Modify `Regeln/Bewerter.cs`, `Regeln/Regel.cs`, `Regeln/RegelLader.cs`, `regeln/defender/*.yaml` (Feld `herkunft` mit `richtlinie` und `mdm`). Test Create `HerkunftTests.cs`

**Interfaces:** Produces
- `enum Herkunftsart { Richtlinie, Mdm, Beide, Lokal, Offen, NichtGelesen }`
- `record Herkunftsbild(IReadOnlyList<(Herkunftsart Art, IReadOnlyList<string> Systeme)> Orte, IReadOnlyList<string> Gruppenrichtlinien, bool RichtlinienGelesen)`
- `Herkunft.Rechne(Regel, IReadOnlyList<Einzelergebnis>, IReadOnlyList<SystemDaten>)`, null ausser bei Defender und FSLogix. `Ergebnis.Herkunft`, fehlt im JSON, wenn null

- [ ] **Step 1:** Tests: jede Zeile der Tabelle im Konzept, alte ZIP, FSLogix mit und ohne passende Gruppenrichtlinie, Office-Container ohne den Hinweis «frühere Richtlinie», gemischte Herkunft. Alle bisherigen Bewertungstests bleiben unverändert grün
- [ ] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --filter HerkunftTests`, erwartet: scheitert
- [ ] **Step 3:** Umsetzen, Namen der Werte an der Quelle nachlesen
- [ ] **Step 4:** Test bestanden. Commit

### Task 3: Schritte, Prüfbefehl, Risiko und Aufwand

**Files:** Modify `Regeln/Regel.cs`, `Regeln/RegelLader.cs`, 72 Dateien in `regeln/`, `regeln/STAND`, `regeln/LIESMICH.md`, `Sicherheit/Programmpruefung.cs`. Test `RegelLaderTests.cs`, `EinstellungsregelnTests.cs`

**Interfaces:** Produces `Regel.Schritte` (Liste), `Regel.Pruefbefehl`, `Regel.Risiko` (Text oder null), `Regel.Aufwand` (`Klein`, `Mittel`, `Gross`, null bei Ereignissen). Programme erhalten feste Schritte aus Produktname und Version

- [ ] **Step 1:** Tests: Jede der 72 Regeln hat 2 bis 4 Schritte und einen Aufwand. Kein Prüfbefehl enthält `Set-`, `Remove-`, `Add-`, `New-` oder `Disable-`. Unbekannter Aufwand: Ablehnung beim Laden
- [ ] **Step 2:** Test scheitert
- [ ] **Step 3:** Texte schreiben, jede Quelle vorher lesen. Liste für Guy nach `/mnt/project-files/unterlagen/`
- [ ] **Step 4:** Test bestanden. Commit

### Task 4: Ansicht und Reihenfolge

**Files:** Create `wwwroot/js/04-einstellungsbefund.js`. Modify `04-befunde.js`, `Api/BefundApi.cs`, `app.css`, `index.html`. Test `EreignisApiTests.cs` oder neue `BefundApiTests.cs`, `tests/ui/durchlauf.js`

**Interfaces:** Produces im Befund der API: `herkunft`, `weitereBefunde` (Konto zu Regel-IDs, nur bei gleicher Domäne). Regel-IDs öffnen den Befund

- [ ] **Step 1:** Tests: `weitereBefunde` verbindet nur gleiche Domäne. Durchlauf: Herkunft, Vergleich, Konten, Schritte sichtbar. Reihenfolge Schwere, Aufwand, Systeme, ID. 200 Systeme ergeben höchstens 20 Zeilen
- [ ] **Step 2:** Test scheitert
- [ ] **Step 3:** Umsetzen wie in den Bildern. Abweichende Systeme zuoberst, gleiche Werte gruppiert, Rest klappt auf
- [ ] **Step 4:** Test bestanden. Commit

### Task 5: Demo, Unterlagen, Abschluss

**Files:** Modify `demo/`, `README.md`, `docs/ABNAHME.md`, `docs/mockups/app/`, Konzept und Gesamtkonzept

- [ ] **Step 1:** Demo mit Herkunft, Gruppenrichtlinie und Konten, alles erfunden
- [ ] **Step 2:** Alle Tests, `bash tests/sammler.sh`, `node tests/ui/durchlauf.js`: bestanden
- [ ] **Step 3:** Selbstdurchsicht, Pull Request, Karte für Texte und Merge. Danach Guy an die unabhängige Prüfung ab Pull Request 34 erinnern
