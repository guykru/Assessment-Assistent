# Sammler nach Zeitplan: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Der Sammler richtet im Modus «Verwaltungsserver» auf Klick eine geplante Aufgabe ein und läuft dann ohne Fenster und ohne Rückfrage.

**Architecture:** Die Aufgabe startet `powershell.exe … -File "<Ordner>\Sammler.ps1" -Geplant`. Was gelesen wird, steht in `zeitplan.json` neben dem Skript. Wochentage, Uhrzeit und Konto stehen nur in der Aufgabe. Der Lauf nutzt `Start-Lesen` unverändert.

**Tech Stack:** PowerShell 5.1, Modul ScheduledTasks von Windows, WPF, JavaScript für den Text in der App

**Spec:** `docs/superpowers/specs/2027-01-01-sammler-zeitplan-design.md`

**Freigabe:** Guy, 01.01.2027, per Karte «Freigeben, Opus 5.6»: Plan und Bau ohne weitere Karte, der Merge per Karte

**Lieferung:** PR 72, Sammler 1.25. Regelstand, Schema und ZIP-Format bleiben

## Festlegungen über das Konzept hinaus

| Punkt | Entscheid | Grund |
|---|---|---|
| Wer den Ordner ändern darf | Auch die Person, die einrichtet | Sie ist Administrator, und beim Entpacken wird sie Besitzerin der Dateien |
| Ordner darüber | Geprüft wird bis zum Laufwerk, ob andere sie umbenennen oder ersetzen können | Sonst liesse sich der ganze Ordner austauschen |
| Rechte lesen | Aus dem SDDL-Text von `Get-Acl`. Was der Sammler nicht versteht, gilt als Schreibrecht | Unabhängig von der Sprache von Windows |
| Startzeit | Ohne Zeitzone in der Aufgabe | 20:00 bleibt nach der Zeitumstellung 20:00 |
| Zeitplan vorhanden | Das Fenster startet mit dessen Auswahl | Sonst ersetzte «Zeitplan ändern» die Systeme durch eine leere Auswahl |
| Ohne Administratorrechte | «Als Administrator neu starten» statt «Zeitplan einschalten». Ob es eine Aufgabe gibt, sieht der Sammler dann nicht und sagt das | Windows zeigt fremde Aufgaben nur Administratoren |
| Ablage | Immer der Ordner des Skripts | Nur dieser ist geprüft |

## Global Constraints

- «Auf Klick legt er auf dem Verwaltungsserver seine eigene geplante Aufgabe an, ändert, startet oder entfernt sie.» Sonst bleibt «liest nur»
- Der Sammler fragt nie nach einem Kennwort
- Name der Aufgabe: «fleXunite Sammler», Pfad `\`. Eine fremde Aufgabe mit diesem Namen bleibt unberührt
- PowerShell 5.1. Der geplante Lauf geht auch im Constrained Language Mode, das Einrichten braucht das Fenster
- Schweizer Rechtschreibung, «Sie» im Sammler, nur erfundene Daten

## Review Focus

- Der Ordner erlaubt Benutzern nur das Anlegen von Dateien, nicht das Ändern: gilt als ungeschützt (Task 1)
- `zeitplan.json` ist von Hand verändert oder kaputt: kein Lauf, Grund im Fenster, Fehlercode (Task 2)
- Die Aufgabe lässt sich nicht anlegen: Die vorherige `zeitplan.json` ist danach wieder da (Task 1)
- Zeitplan während eines Laufs entfernt: Der Lauf legt `zeitplan.json` nicht neu an (Task 2)
- Die Aufgabe startet gar nicht, zum Beispiel weil dem Konto ein Recht fehlt: Das Fenster zeigt nicht den alten Erfolg (Task 2)

### Task 1: Zeitplan anlegen, lesen, entfernen und Ordner prüfen

**Files:** `sammler/Sammler.ps1`, `sammler/tests/Befehle.psd1`, `sammler/tests/Attrappen.psm1`, `sammler/tests/Test-Sammler.ps1`

**Interfaces, Produces:**
- `Get-Schreibrechte([string]$Sddl, [string[]]$Erlaubt, [bool]$Darueber) -> string[]` Kennungen, die etwas ändern können
- `Get-Ordnerschutz([string]$Ordner, [string[]]$Erlaubt) -> @{ Fehler; Warnung }`
- `Get-Kontosid([string]$Konto) -> string`, leer, wenn unbekannt
- `Set-Aufgabe([string[]]$Tage, [string]$Uhrzeit, [string]$Konto)`, `Remove-Aufgabe`, `Start-Aufgabe`
- `Get-Zeitplan([string]$Ordner) -> @{ Stand = 'aus'|'an'|'fremd'|'unbekannt'; Ordner; Tage; Uhrzeit; Konto; Laeuft; Naechster; LetzterStart; Code; Plan }`
- `Save-Zeitplan([hashtable]$Auftrag, [string[]]$Tage, [string]$Uhrzeit, [string]$Konto, [string]$Ordner) -> string` Fehlertext oder leer
- `Remove-Zeitplan([string]$Ordner) -> string`
- `Read-Zeitplan([string]$Ordner) -> @{ Fehler; Auftrag; Letzter }`, `$null` ohne Datei

- [ ] Tests zuerst, Tabelle mit SDDL: nur SY, BA und eigenes Konto sauber; `BU` mit `0x1301bf`, `AU` mit `LC`, `WD` mit `FA`, unbekanntes Kürzel, vererbtes `IO` für `BU` und fremder Besitzer fallen auf; `BU` mit `0x1200a9` ist nur Warnung; für den Ordner darüber ist `(A;;LC;;;AU)` erlaubt und `SD` nicht
- [ ] Tests: Aufgabe mit Name, Argumenten, Wochentagen, Zeit ohne Zone, gMSA mit `Password`, eigenes Konto mit `Interactive`; Bypass nur, wenn der laufende Sammler damit startete; fremde Aufgabe bleibt; Fehler beim Anlegen stellt `zeitplan.json` wieder her; UNC-Pfad abgelehnt; unbekanntes Konto abgelehnt; 0 Tage und «25:00» abgelehnt
- [ ] Statischer Test: Befehle zu Aufgaben, die etwas ändern, je nur in ihrer Funktion und nur mit `-TaskName $script:Aufgabenname`
- [ ] Umsetzen, `bash tests/sammler.sh` grün, Commit

### Task 2: Lauf ohne Rückfrage

**Files:** wie Task 1

**Interfaces, Consumes:** `Read-Zeitplan`. **Produces:** Parameter `-Geplant`; `Start-Geplant([string]$Ordner) -> int` (0 ZIP geschrieben, 1 nicht); `Letzter: { Beginn, Erfolg, Text }` in `zeitplan.json`; `Get-Letzterlauf([hashtable]$Zeitplan) -> @{ Art = 'gut'|'schlecht'|'laeuft'|'nie'; Titel; Text }`

- [ ] Tests zuerst: Lauf schreibt ZIP und Testbericht ohne jede Frage, `kontrolle.json` daneben zählt nicht, Ergebnis «1 von 2 Systemen gelesen» steht in der Datei; ungültige Datei gibt 1 und kein ZIP; fehlende Datei wird nicht neu angelegt; gescheiterter Start zeigt den Code statt des alten Erfolgs
- [ ] Umsetzen, grün in beiden Sprachmodi, Commit

### Task 3: Seiten im Fenster

**Files:** `sammler/Sammler.ps1`, `sammler/tests/Test-Sammler.ps1`, `tests/sammler-windows.ps1`

**Interfaces, Consumes:** alles aus Task 1 und 2. Bilder 15 bis 17 in `docs/mockups/sammler-gui/`

- [ ] Tests mit nachgestellten Elementen: Zeile «aus, einrichten»; Vorschlag Mo bis Fr 20:00; «Zeitplan einschalten» erst mit Häkchen und geschütztem Ordner; Zahl «5-mal pro Woche»; ohne Administratorrechte der Neustart; nach dem Einschalten die Übersicht; Entfernen führt zu «aus»; «Ändern» behält Tage, Zeit und Konto; «Zurück» stellt die Startseite wieder her
- [ ] XAML und Funktionen umsetzen
- [ ] Echtes Windows bei GitHub: Bilder 15 bis 17; ungeschützter Ordner abgelehnt; geschützter Ordner, Aufgabe mit eigenem Konto anlegen, ändern, starten, entfernen; Aufgabe hat Startzeit ohne Zone; geplanter Lauf endet mit 0 und einem ZIP
- [ ] Commit

### Task 4: Texte und Version

**Files:** `sammler/LIESMICH.txt`, `sammler/Sammler-starten.cmd`, `src/AssessmentAssistent/wwwroot/js/06-sammler.js`, `README.md`, `CLAUDE.md`, `docs/ABNAHME.md`, `tests/ui/durchlauf.js`

- [ ] Test: LIESMICH und App nennen gMSA, geschützten Ordner, «Anmelden als Stapelverarbeitungsauftrag», Löschen von Hand, Aufgabenplanung; LIESMICH nennt den Befehl zum Entfernen und `icacls`
- [ ] Sammler 1.25, Regel in CLAUDE.md mit dem Wortlaut aus dem Konzept, README mit Ausnahme und Zeile 1.25, Abnahme mit gMSA in einer echten Domäne
- [ ] `bash tests/sammler.sh`, `dotnet test`, Durchlauf im Browser, GitHub grün, Commit
