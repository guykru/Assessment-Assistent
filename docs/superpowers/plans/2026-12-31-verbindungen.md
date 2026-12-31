# Verbindungen aus Sicht der Worker, Paket 3: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Jeder Worker misst, ob und wie schnell er Delivery Controller, Domänencontroller und Profilfreigabe erreicht. Die App zeigt, wer aus der Reihe fällt.

**Architecture:** Neuer Bereich `verbindung` im Sammler, nur für Worker. Eine einzige Funktion öffnet Verbindungen, immer zu einer vorher geprüften Adresse. Die App rechnet daraus in `Regeln/Verbindungen.cs` die Werte für sechs Regeln, wie schon beim Zustand. Kein neuer Schemastand.

**Tech Stack:** PowerShell 5.1, .NET 10, JavaScript ohne Rahmenwerk

**Spec:** `docs/superpowers/specs/2026-12-31-sammler-fuenf-ideen-design.md`, Abschnitte 6, 8, 9. Bild `docs/mockups/app/verbindungen.png`

**Freigabe:** Guy, 31.12.2026: «nimm bei entscheidungen immer deine empfehlung»

**Lieferung:** Branch neu ab main nach dem Merge von Paket 2. Sammler 1.18, Regelstand 0.21, 152 Regeln

## Festlegungen über das Konzept hinaus

| Punkt | Entscheid | Grund |
|---|---|---|
| Verbinden | Zur geprüften Adresse, nicht zum Namen | Sonst könnte der Name bei der zweiten Auflösung auf das Internet zeigen |
| Gescheiterte Verbindung | Ein zweiter Versuch, dann «nicht erreichbar» | Ein einzelnes verlorenes Paket ist kein Befund. Drei Versuche je Port dauerten bei vielen Zielen zu lange |
| CCD und VHD | Ist `CCDLocations` gesetzt, zählt nur das | Ein alter Rest in `VHDLocations` ergäbe einen falschen Befund. **Offen**, die gelesene Seite nennt den Vorrang nicht |
| Freigabe im ZIP | Nur der Name des Servers, nie der Pfad | Pfade enthalten teils Namen |
| Eigener Port der Registrierung | `ControllerRegistrarPort`, sonst 80 | Standard 80 nennt Citrix. Der Name in der Registry ist **offen**, keine lesbare Seite nennt ihn |
| Keine Controller eingetragen | «nicht prüfbar», kein Befund | Bei einer automatischen Liste steht der Ort nicht in der Anleitung von Citrix |
| Tabelle | Eine Spalte je Art statt je Ziel | Hält auch zehn verschiedene Ziele und schmale Fenster aus |
| 5 ms | Abgerundet auf ganze ms, abweichend ab 5 | Im Zweifel kein Befund |

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.» Er baut Verbindungen auf und sendet darüber nichts
- Verbindungen nur an private Adressen, geprüft mit `Test-NurPrivat`
- Höchstens 10 Ziele je Worker, 3 Messungen, je höchstens 3 Sekunden
- Grenze 5 ms ist ein «Erfahrungswert fleXunite»
- Im Constrained Language Mode «nicht gelesen» mit diesem Grund
- Keine Namen von Benutzern, Konten oder Ordnern. Nur erfundene Daten

## Review Focus

- Freigabe mit Variable (`\\%SERVER%\x`) oder lokalem Pfad: übergangen, kein Befund (Task 1)
- Azure Files ohne privaten Endpunkt: keine Verbindung, Grund steht da, VRB-004 «nicht prüfbar» (Task 1, 2)
- Ein Controller erreichbar, einer nicht geprüft: VRB-001 erfüllt, VRB-002 «nicht prüfbar» (Task 2)
- FSLogix ohne Freigabe oder ausgeschaltet: VRB-004 und 005 «nicht anwendbar» (Task 2)
- ZIP eines älteren Sammlers: «Mit einem älteren Sammler gelesen», keine leere Tabelle (Task 2, 3)

### Task 1: Sammler misst

**Files:** `sammler/Sammler.ps1`, `sammler/tests/*`, `tests/sammler-windows.ps1`, `sammler/LIESMICH.txt`

**Interfaces, Produces:** `verbindung.json`: `{GelesenAm, Standort, Ziele: [{Art: Controller|Domaene|Profil, Name, Standort, Grund, Ports: [{Port, Erreichbar, Millisekunden}]}]}`. `Measure-Verbindung([string]$Ip, [int]$Port)` liefert ms oder `$null`

- [ ] Tests zuerst: Ziele aus Registry und Richtlinie, Gruppen in Klammern, eigener Port, CCD vor VHD, Variable und lokaler Pfad, öffentliche Adresse, höchstens 10 Ziele, zweiter Versuch, globaler Katalog, ohne Domäne, CLM
- [ ] `Read-Verbindung` und `Measure-Verbindung`, Leseliste mit Hinweis auf die Verbindungen, beide Sprachmodi grün, Commit

### Task 2: Regeln

**Files:** `Regeln/Verbindungen.cs`, `Regeln/Bewerter.cs`, `Regeln/RegelLader.cs`, `regeln/verbindung/VRB-001..006.yaml`, `listen/aufgaben.yaml`, `listen/abdeckung.yaml`, `regeln/LIESMICH.md`, `regeln/STAND`

**Interfaces, Produces:** `verbindung/Controller/{Anzahl,Erreichbar,Zu,Namen}`, `verbindung/Domaene/{Zu,Namen,GleicherStandort}`, `verbindung/Profile/{Anzahl,Zu,Namen,Millisekunden}`

- [ ] Tests zuerst: je Regel abweichend, erfüllt, nicht prüfbar; Fälle aus «Review Focus»
- [ ] Umsetzen, Commit

### Task 3: App zeigt die Verbindungen

**Files:** `Auswertungen/Verbindungsbild.cs`, `Api/VerbindungApi.cs`, `wwwroot/js/15-verbindungen.js`, `14-systeme.js`, Demo, `tests/ui/durchlauf.js`

- [ ] `GET /api/akten/{id}/verbindungen`, Tabelle im Reiter «Systeme» mit «Was daran auffällt», Verweis aus Befunden zur Registrierung des VDA
- [ ] Demo Muster AG, Durchlauf, Bild ansehen, Commit

### Task 4: Abschluss

- [ ] LIESMICH, README, `docs/ABNAHME.md`, alle Tests, ZIP 1.18, Pull Request
