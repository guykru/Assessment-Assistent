# Assessment Assistent: Gesamtplan der ersten Version

Stand: 26.12.2026 · Status: freigegeben von Guy am 26.12.2026 · Grundlage: `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`

Nachgeführt am 28.12.2026: Das Repository ist öffentlich, die App liest Updates ohne Leseschlüssel.

Dieser Plan legt Reihenfolge, Abhängigkeiten und Schnittstellen aller Etappen fest. Die Aufgaben im Einzelnen stehen in Teilplänen. Der erste ist fertig: `2026-12-26-teilplan-a-kern.md` (Etappen 1 bis 3).

**Warum nicht alle Etappen im Detail?** Etappen 4 bis 10 hängen von Regeln, Testbericht oder Mockups ab, die es noch nicht gibt. Aufgaben dafür wären geraten. Jeder weitere Teilplan entsteht direkt vor seinen Etappen und wird einzeln freigegeben.

## 1. Etappen

| Etappe | Ergebnis | Teilplan | Braucht vorher |
|---|---|---|---|
| 1 Regelformat und Vergleich | Regeldateien werden geladen und gegen Daten geprüft | A | nichts |
| 2 Import und Akte | ZIP einlesen, Akte anlegen, bewerten, löschen | A | Etappe 1 |
| 3 Befundliste, Befund bearbeiten, Demo-Modus | Erste bedienbare App mit erfundenen Daten | A | Etappe 2, Mockup Demo-Modus |
| 3b Installationspaket und Docker | App ohne Terminal starten, Docker-Variante mit SQLite | A2 | Etappe 3 |
| 3c Update-Funktion | Updates per Klick aus GitHub | A2 | Etappe 3b, Mockup |
| 4 Sammler «Worker» und Gruppenrichtlinien | Skript mit Fenster und Textmodus | B | ZIP-Format aus Abschnitt 4 |
| 5 Ereignisprotokolle | Stabilität pro Akte, Befunde nach Schwelle, KI-Hinweise auf Klick zu Ereignissen ohne Regel (Konzept Abschnitt 21) | B | Etappen 2 und 4, Ereignis-IDs geklärt |
| 6 Dashboard, eine Seite, voller Bericht | Word und PDF, voller Durchlauf | C | Etappen 3 und 5 |
| 7 Weitere Auswertungen aus dem Worker-ZIP | Worker-Vergleich, Support-Ende, Ballast, Teams und Edge, Zertifikate | D | Etappen 4 und 6, Mockup, belegte Termine |
| 8 Citrix-Betriebsdaten und Speicher | Anmeldedauer, Auslastung, FSLogix-Container | D | Mockup, Schwellen, Zugriff auf Citrix geklärt |
| 9 Lokales Active Directory | Sammler und Regeln | E | Regelrecherche AD, Entscheid zu Personennamen |
| 10 Entra ID | Sammler und Regeln | E | Regelrecherche Entra ID |
| 11 Präsentationsansicht (gebaut) | Eine Akte ohne andere Kundennamen | F | Etappe 6 |
| 12 Akten-Export, Einstellungen, Installer fertigstellen (gebaut, Abnahme offen: `docs/ABNAHME.md`) | Übergabe an Kollegen, endgültige Pakete, Signatur falls Zertifikat vorhanden | F | alle übrigen |
| Erweiterung: zentrales Scannen (gebaut, Abnahme offen) | Sammler liest vom Verwaltungsserver aus mehrere Server und Worker | `2026-12-29-zentrales-scannen.md` | Etappen 4, 7, 8 und 9 |

Pro Etappe ein Branch `etappe-<Nr>-<Thema>` und ein Pull Request. Guy entscheidet per Karte über jeden Merge.

## 2. Was ohne Testbericht geht

| Ohne Testbericht | Erst mit Testbericht |
|---|---|
| Etappen 1 bis 3c vollständig | Freigabe des Sammlers für den ersten Kunden |
| Etappen 5 bis 7, 9 bis 12 in der App, mit erfundenen Daten | Nötige Rechte pro Bereich, bisher nur Erwartungen |
| Sammler schreiben und mit Attrappen testen | Fenster und Textmodus unter AppLocker, WDAC und Constrained Language Mode |
| Sammler auf einem Windows-Rechner von GitHub laufen lassen (siehe unten) | FSLogix, Citrix VDA, Monitor Service, Domäne und echte Ereignistexte |
| Regelrecherche | Feinabstimmung der Schwellenwerte |

**Zwischenstufe (Annahme):** GitHub stellt Windows-Rechner für automatische Tests bereit. Release Master nutzt sie schon. Darauf soll der Sammler ab Etappe 4 mit Windows PowerShell 5.1 laufen. Das zeigt Syntaxfehler, Defender, Versionen, Ereignisse und das ZIP ohne Kundensystem. Es ersetzt den Test nicht. Offen: Verbrauch der Minuten im privaten Repository.

**Regel für den Fall, dass der Test etwas widerlegt:** Das ZIP-Format trägt eine Versionsnummer. Ändert der Testbericht das Format, passt ein eigener Pull Request Sammler, Leser und Demo-Daten zusammen an. Die Bewertung in Etappe 1 bleibt davon unberührt.

## 3. Parallele Arbeiten

| Arbeit | Fällig vor | Wer entscheidet |
|---|---|---|
| Regelrecherche Defender und FSLogix, erste 10 Regeln | Erledigt, PR 16 | Von Guy bestätigt (26.12.2026). 30 weitere ebenfalls bestätigt (26.12.2026, PR 20) |
| KI-Hinweise: Anbieter, Modell | Entschieden: Anthropic, Claude Opus 5.6 (bestätigt, Guy, 26.12.2026) | Kosten rund 3 US-Cent pro Hinweis (eigene Schätzung) |
| Ereignis-IDs mit «noch prüfen» | Geklärt im Teilplan B, offen bleibt 1002 | Quelle nötig, sonst kein Befund |
| Regeln und Personennamen zu AD und Entra ID | Entschieden: je 15 Regeln, Namen kommen ins ZIP (bestätigt, Guy, 26.12.2026) | Teilplan E |
| Belege für Support-Ende | Erledigt mit Etappe 7, ergänzt am 28.12.2026 | 23 Termine in `listen/support-ende.yaml` |
| Testmandant für Entra ID, Rolle «Globaler Leser», Zustimmung | Erster Lauf beim Kunden | Guy |
| Leserolle in Citrix, Leserecht auf die Freigabe der Container | Erster Lauf beim Kunden | Kunde |
| Test beim Kunden, PR 3 | Freigabe des Sammlers | Guy |
| Wortlaut des Urheberhinweises | Erster Lauf beim Kunden | Guy |
| Unabhängige Prüfung mit 3 Prüfern | Nach Etappe 6 und vor der Auslieferung | Guy, wird erinnert |

## 4. Schnittstellen, die alle Etappen teilen

### Projektmappe

| Pfad | Inhalt |
|---|---|
| `AssessmentAssistent.slnx` | Projektmappe |
| `src/AssessmentAssistent/` | App. Ordner `Regeln/`, `Import/`, `Akten/`, `Demo/`, `Berichte/`, `Api/`, `wwwroot/` |
| `tests/AssessmentAssistent.Tests/` | Tests, dazu `Erfunden/` mit Hilfen für erfundene ZIP-Dateien |
| `regeln/` | Geprüfte Regeln, eine Datei pro Regel, dazu `STAND` mit der Versionsnummer |
| `demo/` | Erfundene Daten und Beispielregeln |
| `sammler/Sammler.ps1` | Sammler als eine lesbare Datei, `sammler/tests/` daneben |

### ZIP-Format, Version 1

```
sammler.json          { "Format": 1, "Version": "1.0", "Modus": "Worker", "Beginn": "2026-12-26T09:00:00",
                        "Ende": "...", "Administrator": true, "Tage": 14 }
bereiche.json         [ { "System": "CTX-W001", "Bereich": "defender", "Status": "teilweise",
                          "Grund": "Administratorrechte fehlen", "NichtLesbar": ["Einstellungen/ExclusionPath"] } ]
systeme/<System>/<bereich>.json    Daten eines Bereichs
systeme/<System>/gpo/<Guid>.xml    Gruppenrichtlinien, nur Modus «Verwaltungsserver»
protokoll.txt
pruefsummen.txt       <SHA-256>  <Pfad mit Schrägstrich>, für jede Datei ausser dieser
```

- Format 2 (29.12.2026) schreibt der Sammler, wenn er andere Systeme liest. Jeder Eintrag in `bereiche.json` trägt zusätzlich `Rolle`: `Worker`, `Server` oder `Verwaltungsserver`.
- `Modus`: `Worker`, `Verwaltungsserver`, `EntraId`. Bei Entra ID steht als System `Mandant`.
- `Status`: `gelesen`, `teilweise`, `nicht gelesen`.
- `NichtLesbar` nennt Einstellungen, die der Sammler nicht sehen durfte. Sie gelten nie als «nicht gesetzt».
- Bereiche: `defender`, `fslogix`, `version`, `ereignis`, `gpo`, `ad`, `entra`. Etappen 7 und 8 ergänzen `ballast`, `teams-edge`, `zertifikate`, `citrix`, `container`.
- `fslogix.json` ist ein Objekt mit dem vollen Registry-Schlüssel als Name: `{ "HKLM\\SOFTWARE\\FSLogix\\Profiles": { "Enabled": 1 } }`.

### Was aus Release Master übernommen wird

| Datei in `guykru/Release-Master` | Verwendung | Etappe |
|---|---|---|
| `src/ReleaseMaster/DemoMode.cs`, `Api/DemoApi.cs` | Vorlage für den Demo-Modus, ohne Rollen und ohne Audit-Trail | 3 |
| `tests/ReleaseMaster.Tests/AppFactory.cs` | Muster für Tests mit eigenem Datenverzeichnis | 1 |
| `src/ReleaseMaster/Domain/PdfArchive.cs` | Aufbau der PDF-Ausgabe mit PDFsharp und Wasserzeichen | 6 |
| `src/ReleaseMaster/Backup/BackupFile.cs` | Verschlüsselung der Exportdatei (AES-256-GCM, mindestens 12 Zeichen Passwort) | 12 |
| `src/ReleaseMaster/Domain/Seal.cs` | Prüfwert einer abgeschlossenen Akte | 12 |
| `installer/`, `.github/workflows/build.yml` | Pakete für Windows und Mac | 3b |
| `Dockerfile`, `deploy/docker/` | Vorlage für die Docker-Variante, ohne Caddy | 3b |
| `src/ReleaseMaster/Update/UpdateSignature.cs`, `UpdateKeys.cs` | Signatur der Updates | 3c |

`Domain/Inventory.cs` passt nicht: Es gleicht Programme mit einer Applikationsliste ab. Der Worker-Vergleich in Etappe 7 wird neu geschrieben.

## 5. Inhalt der späteren Teilpläne

- **A2 (3b, 3c):** Konzept Abschnitt 20. Docker zusammen mit den Paketen, weil Bau und Veröffentlichung derselbe Ablauf sind. Updates direkt danach, damit jede weitere Etappe ohne Neuinstallation bei Guy ankommt. Der Leseschlüssel ist seit dem 28.12.2026 entfallen. Bei einer Weiterleitung geht er nicht an einen anderen Host. Ein Paket mit falscher Signatur wird nicht installiert. Akten überstehen ein Update, auch in Docker.
- **B (4, 5):** Sammler mit Leseliste, Rückfrage, Fenster nach `docs/mockups/sammler-gui/` und Textmodus. Bereinigung und Fehlergründe nach dem Versuch in PR 3, neu geschrieben. Test, dass das Skript keinen ändernden Befehl enthält. Testbericht ohne Inhalte. Paket mit SHA-256. Auswertung der Ereignisse mit den fünf Fallen aus Konzept Abschnitt 9.
- **C (6):** Startseite und Kundenakte nach `B1` und `B2`, eine Seite und voller Bericht nach `B4` und `B5` als Word und PDF. Akte abschliessen und wieder öffnen.
- **D (7, 8):** Mockup zuerst. Danach die acht Auswertungen aus Konzept Abschnitt 19.
- **E (9, 10):** Beginnt mit der Regelrecherche, daraus folgen die Abfragen des Sammlers.
- **F (11, 12):** geschrieben: `2026-12-27-teilplan-f-praesentation-uebergabe.md`. Präsentationsansicht nach `B6`, Export und Einlesen, übrige Einstellungen, Installer, Abnahme nach Konzept Abschnitt 13.

## 6. Modell für die Umsetzung

| Etappen | Empfehlung | Grund |
|---|---|---|
| 1 bis 3, 5 bis 7, 9, 11, 12 | Sonnet 5.6 | Standard. Namen, Werte und Tests stehen im Plan |
| 3c, 4, 8 und 10 | Opus 5.6 | Update-Funktion und Sammler: Fehler betreffen Geheimnisse oder Kundensysteme |

Guy wählt zu Beginn jeder Etappe. Für den Bau ab Etappe 1 hat Guy am 26.12.2026 Opus 5.6 gewählt.
