# Fehler aus dem ersten echten Lauf beheben

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Die acht Schwächen, die der erste echte Lauf des Sammlers gezeigt hat, sind behoben. Kein Befund ist falsch, nichts gilt zu Unrecht als «erfüllt» oder «nicht prüfbar».

**Architecture:** Korrekturen an bestehenden Stellen in Sammler, Programmprüfung, Listen und Anzeige. Das Format des ZIP bleibt gleich, auch vorhandene ZIP-Dateien werden nach «Neu bewerten» richtig beurteilt.

**Tech Stack:** .NET 10, JavaScript ohne Rahmenwerk, PowerShell 5.1. Keine neuen Pakete

**Spec:** `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`, `docs/superpowers/specs/2026-12-29-programme-sicherheit-design.md`

**Mockup:** `docs/mockups/sammler-gui/11-kein-worker.png`

**Lieferung:** ein Branch, ein Pull Request, ein Commit pro Task

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.»
- «Der Vergleich ist reine Logik ohne KI.»
- «Jede Regel braucht eine öffentliche Herstellerquelle und das Datum «Stand der Quelle».»
- Nur erfundene Daten in Tests, Bildern und Texten. Nichts aus dem echten ZIP
- Im Zweifel «nicht prüfbar» statt «erfüllt», ein falscher Befund ist schlimmer als eine sichtbare Lücke
- Der Sammler läuft unter Windows PowerShell 5.1 und im Constrained Language Mode
- Schweizer Rechtschreibung, die Oberfläche nutzt «Sie»

## Ursachen und Entscheide

| | Fund | Ursache (im Code belegt) | Entscheid |
|---|---|---|---|
| 1 | «Ausschlüsse fehlen», obwohl gelesen. DEF-020 «nicht prüfbar» | `Read-Defender` meldet diesen Satz bei jedem Feld mit «N/A:». `Schutzregeln.Lies` übernimmt dann «teilweise» | Satz nur bei Feldern mit Ausschlüssen. Ist die Liste der Schutzregeln gelesen und leer, gilt die Regel als «Aus» |
| 2 | Windows Server 2019 auf neustem Stand gilt als verwundbar | CVE-2026-50508 nennt in der Liste vom 30.12.2026 den Bereich 10.0.0 bis 10.0.19045.7417 über mehrere Builds hinweg | Endet ein Bereich in einem fremden Build, zählt der eigene: Updates von Windows sind kumulativ. Kennt die Liste für den eigenen Build eine Korrektur vom gleichen Tag oder später und ist sie installiert, ist die Lücke behoben. Sonst «nicht prüfbar» |
| 3 | .NET 6 gilt als «erfüllt» | Die Liste kennt nur 8, 9 und 10. Einzelne Pakete tragen Versionen wie 64.136.x statt 8.0.34 | Version aus dem Namen lesen. Zweige ohne Angabe in der Liste sind «nicht prüfbar». Support-Ende um .NET 6, 8 und 9 ergänzen |
| 4 | Citrix Workspace App doppelt, auch unter «ohne belegten Termin» | Das Muster «Citrix Workspace ????» trifft «Citrix Workspace (DV)». «Citrix Workspace*» trifft auch Teile und die Konsole von WEM | Nur das Hauptprogramm zählt |
| 5 | Office-Updates zählen als nicht geprüfte Programme | Windows führt sie in derselben Liste | Einträge mit «(KB…)» im Namen zählen nicht, ein Satz weist darauf hin |
| 6 | «0 Tage» bei einem halben Tag | Abgerundet an drei Stellen | «weniger als 1 Tag» |
| 7 | Anmeldedauer «0 s» | Windows meldet ganze Sekunden, unter einer Sekunde also 0. Ohne geänderte Richtlinien fehlen vermutlich auch die Erweiterungen (offen, an einem Worker prüfen) | «unter 1 s» |
| 8 | Keine Warnung auf einem Server ohne Citrix | Der Modus «Citrix-Worker» prüft den VDA nicht | Hinweis im Fenster und im Textmodus, siehe Mockup. Lesen bleibt möglich |

## Review Focus

- ZIP von früher mit dem alten Satz «Ausschlüsse fehlen»: DEF-020 wird nach «Neu bewerten» trotzdem richtig (Task 1)
- Wirklich verborgene Ausschlüsse bleiben «nicht prüfbar» (Task 1)
- Server 2019 mit altem Stand: Lücken des eigenen Builds bleiben ein Befund (Task 2)
- .NET 6 und .NET 8 nebeneinander: Eine Lücke in 8 bleibt sichtbar, auch wenn 6 nicht prüfbar ist (Task 3)
- Genau 1 Tag gelesen: «1 Tag», nicht «weniger als 1 Tag» (Task 5)

### Task 1: Defender

**Files:** Modify `sammler/Sammler.ps1` (`Read-Defender`), `src/AssessmentAssistent/Regeln/Schutzregeln.cs`. Test `sammler/tests/Test-Sammler.ps1`, `tests/AssessmentAssistent.Tests/EinstellungsregelnTests.cs`

- [ ] **Step 1:** Tests schreiben. Sammler: «N/A:» nur in `ControlledFolderAccessDefaultProtectedFolders` ergibt Status «gelesen», leeren Grund und das Feld in `NichtLesbar`. «N/A:» in `ExclusionPath` ergibt weiterhin «teilweise» mit dem bisherigen Satz. App: Stand «teilweise», `NichtLesbar = ["Einstellungen/ControlledFolderAccessDefaultProtectedFolders"]`, `AttackSurfaceReductionRules_Ids = null` ergibt DEF-020 «Abweichend», gelesen «Aus». Mit `NichtLesbar = []` und Grund «Get-MpPreference fehlt» bleibt «NichtPruefbar»
- [ ] **Step 2:** `bash tests/sammler.sh` und `dotnet test tests/AssessmentAssistent.Tests --filter EinstellungsregelnTests`, erwartet: die neuen Tests scheitern
- [ ] **Step 3:** Umsetzen. Der Satz gilt für Felder, deren Name `Exclusion` enthält. `Schutzregeln.Lies` setzt den Bereich auf «gelesen», wenn `NichtLesbar` nur einzelne Felder nennt und keines davon zu den Schutzregeln gehört
- [ ] **Step 4:** Beide Befehle wieder, erwartet: bestanden. Commit

### Task 2: Windows-Bereiche über mehrere Builds

**Files:** Modify `src/AssessmentAssistent/Sicherheit/Programmpruefung.cs`. Test `ProgrammpruefungTests.cs`

- [ ] **Step 1:** Tests mit erfundener Liste, Lücke A mit Bereich 10.0.0 bis 10.0.19045.7417 (nur «Server*»), Lücke B vom gleichen Tag mit Bereich 10.0.17763.0 bis 10.0.17763.9000. Build 10.0.17763.9625: «Erfuellt». Build 10.0.17763.8000: «Abweichend» nur wegen B. Nur A in der Liste, Build 10.0.17763.9625: «NichtPruefbar», Grund «Microsoft nennt für diesen Build keine behobene Version»
- [ ] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --filter ProgrammpruefungTests`, erwartet: scheitert
- [ ] **Step 3:** Umsetzen, nur für `Produkt.Windows`: Als Build gilt die dritte Stelle der Version
- [ ] **Step 4:** Test bestanden, danach alle Tests der App. Commit

### Task 3: .NET

**Files:** Modify `listen/programme.yaml`, `listen/support-ende.yaml`, `listen/LIESMICH.md`, `Sicherheit/Produkte.cs`, `Sicherheit/Programmpruefung.cs`, `Auswertungen/Supportende.cs`. Test `ProgrammpruefungTests.cs`, `UmgebungsauswertungTests.cs`, `ListenTests.cs`

**Interfaces:** Neue freiwillige Felder in `programme.yaml`: `version_aus_name: true` und `nur_bekannte_zweige: true`, beide bei PRG-006. In `Produkt`: `bool VersionAusName`, `bool NurBekannteZweige`

- [ ] **Step 1:** Tests: «Microsoft .NET Runtime - 8.0.34 (x86)» mit Version 64.136.61665 gilt als 8.0.34. .NET 6.0.36 allein ergibt «NichtPruefbar», Grund «Zweig 6.0 steht nicht in der Sicherheitsliste». 6.0.36 neben 8.0.10 mit bekannter Lücke in 8 ergibt «Abweichend». Support-Ende nennt .NET 6 am 12.11.2024, .NET 8 und 9 am 10.11.2026, je einmal pro System
- [ ] **Step 2:** Tests laufen lassen, erwartet: scheitern
- [ ] **Step 3:** Umsetzen. Zweig heisst: die ersten zwei Stellen. Quellen, vor dem Eintragen lesen: `learn.microsoft.com/en-us/lifecycle/products/microsoft-net-and-net-core` (.NET 6) und `devblogs.microsoft.com/dotnet/dotnet-8-9-end-of-support/` (.NET 8 und 9)
- [ ] **Step 4:** Tests bestanden. Commit

### Task 4: Citrix Workspace App und Office-Updates

**Files:** Modify `listen/programme.yaml`, `listen/support-ende.yaml`, `Sicherheit/Programmpruefung.cs`, `wwwroot/js/13-programme.js`, `Berichte/Auswertungskapitel.cs`. Test `ProgrammpruefungTests.cs`, `UmgebungsauswertungTests.cs`, `ProgrammberichtTests.cs`

- [ ] **Step 1:** Tests mit den Namen «Citrix Workspace 2409», «Citrix Workspace (DV)», «Citrix Workspace (USB)», «Citrix Workspace(SSON)», «Citrix Workspace Inside» und «Citrix Workspace Environment Management Console»: Nur der erste zählt als Citrix Workspace App, bei Version und bei Support-Ende. «Security Update for Microsoft Office 2013 (KB5002198) 32-Bit Edition» steht nicht unter «Nicht geprüft»
- [ ] **Step 2:** Tests laufen lassen, erwartet: scheitern
- [ ] **Step 3:** Umsetzen. Satz auf der Seite und im Bericht: «Updates zu Office (KB…) sind nicht mitgezählt.», nur wenn es welche gibt
- [ ] **Step 4:** Tests bestanden. Commit

### Task 5: Kurze Zeiträume und Anmeldedauer

**Files:** Modify `wwwroot/js/01-grundlagen.js`, `07-ereignisse.js`, `10-betrieb.js`, `Regeln/Ereignisse.cs`, `Berichte/Auswertungskapitel.cs`. Test `EreignisseTests.cs`, `BerichtsinhaltTests.cs`, `tests/ui/durchlauf.js`

- [ ] **Step 1:** Tests: 0,5 Tage ergibt «weniger als 1 Tag» in Übersicht und Ereignissen und «gelesen weniger als 1 von 30 Tagen» im Grund. 1,0 Tage ergibt «1 Tag». Median 0 der Gruppenrichtlinien ergibt «unter 1 s» in App und Bericht
- [ ] **Step 2:** Tests laufen lassen, erwartet: scheitern
- [ ] **Step 3:** Umsetzen
- [ ] **Step 4:** Tests und `node tests/ui/durchlauf.js` bestanden. Commit

### Task 6: Hinweis im Sammler

**Files:** Modify `sammler/Sammler.ps1` (Fenster, `Show-Text`, Version 1.7), `sammler/LIESMICH.txt`. Test `sammler/tests/Test-Sammler.ps1`, `tests/sammler-windows.ps1`

- [ ] **Step 1:** Test: `Get-Workerhinweis` liefert mit `HKLM:\SOFTWARE\Citrix\VirtualDesktopAgent` leeren Text, ohne den Schlüssel den Wortlaut aus dem Mockup mit dem Namen des Systems
- [ ] **Step 2:** `bash tests/sammler.sh`, erwartet: scheitert
- [ ] **Step 3:** Umsetzen. Der Hinweis erscheint nur im Modus «Citrix-Worker», im Fenster unter der Auswahl und im Textmodus vor der Liste
- [ ] **Step 4:** Test bestanden, auch im eingeschränkten Sprachmodus. Commit

### Task 7: Abschluss

- [ ] `docs/ABNAHME.md` nachführen, auch die geladene Sicherheitsliste abhaken und die offene Frage zur Anmeldedauer aufnehmen
- [ ] Alle Tests: App, Sammler, Oberfläche. Bild der geänderten Seiten mit erfundenen Daten
- [ ] Pull Request öffnen. Den Merge entscheidet Guy per Karte

## Nachtrag: zwei Wünsche von Guy (per Karte bestätigt, 30.12.2026)

- **Task 6b, Symbol:** Titelleiste und Taskleiste zeigen das grüne X auf Schwarz statt des Symbols von PowerShell. ICO als Text im Skript, vier Grössen.
- **Task 6c, «Dieser Server»:** Häkchen im Modus «Verwaltungsserver», standardmässig aus. Im Textmodus `-DieserServer`. Der Sammler liest den eigenen Server direkt, ohne WinRM, in der Rolle, die er dort erkennt. Mockup: `docs/mockups/sammler-gui/12-dieser-server.png`.
- **Folge für die App:** Der eigene Server steht im ZIP zweimal, als Verwaltungsserver und als Server oder Worker. Das ZIP trägt dann Format 3, ältere Apps verlangen eine neue Version. Die Tabelle `system` erlaubt neu einen Eintrag je Rolle (Schemastand 9).
