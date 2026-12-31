# Regelwerk erweitern: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 19 neue Regeln aus Daten, die der Sammler schon liest, und ein Test, der bei jeder Änderung meldet, wenn zu einem gelesenen Wert ein Entscheid fehlt.

**Architecture:** Ereignisregeln nennen wahlfrei ihr Protokoll und finden damit auch Ereignisse ausserhalb der festen Liste. Zwei Angaben (Gefahrenstufen, Mandant) leitet die App wie bisher aus den gelesenen Daten ab. `listen/abdeckung.yaml` hält die Entscheide fest, ein Vertragstest vergleicht sie mit echten Ausgaben des Sammlers.

**Tech Stack:** .NET 10, YamlDotNet, JavaScript ohne Rahmenwerk. Keine neuen Pakete, Sammler unverändert

**Spec:** `docs/superpowers/specs/2026-12-31-regelwerk-erweitern-design.md`

**Freigabe:** Konzept per Karte, Bau mit Opus 5.6 (31.12.2026). Den Plan entscheidet Claude nach eigener Empfehlung: «nimm bei entscheidungen immer deine empfehlung» (Guy, 31.12.2026). Bau in dieser Sitzung, ohne Subagents

## Abweichungen vom Konzept

| Punkt | Neu | Grund |
|---|---|---|
| EVT-052 (Citrix 1023) | entfällt | Keine Seite von Citrix nennt Quelle und Protokoll. So war es für diesen Fall festgelegt |
| EVT-029 und 129 | nur 4227 | Zu 4231 nennt nur ein Forum die Quelle |
| EVT-028 und 128 | mittel, ab Schwelle | Laut Microsoft entsteht 157 auch bei Datensicherungen auf Hyper-V und ist dann harmlos |
| DEF-029 | auch «Keine Bereinigung» (None, 11) | Microsoft nennt sie zusammen mit Allow und NoAction |
| DEF-030 | Es genügt ein Ausschluss für VHD oder VHDX. Wer die Dateiendung oder ganze Ordner der Freigabe ausnimmt, fällt nicht auf | Sonst falsche Befunde |
| Abdeckung | Vergleich mit den Ausgaben aus `tests/sammler.sh` statt mit dem Text des Skripts | Findet jeden neuen Wert, auch abgeleitete Namen |

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.»
- «Der Vergleich ist reine Logik ohne KI.»
- «Jede Regel braucht eine öffentliche Herstellerquelle und das Datum «Stand der Quelle»»: Tag der gelesenen Kopie
- «Eigene Schwellenwerte immer als «Erfahrungswert fleXunite» ausweisen.»
- Im Zweifel «nicht prüfbar», nie «erfüllt». Bestehende Kennungen bleiben
- Schweizer Rechtschreibung, App-Texte mit «Sie» oder unpersönlich, nur erfundene Daten, Texte höchstens 280 Zeichen, 2 bis 4 Schritte

## Review Focus

- Liste der weiteren Ereignisse gekürzt oder Protokoll nicht lesbar: ohne Treffer «nicht prüfbar» (Task 1)
- Altes ZIP ohne `Protokolle`: «nicht prüfbar», kein Absturz (Task 1)
- `CCDLocations` nicht gesetzt: FSL-016 und 017 «nicht anwendbar», nicht «nicht prüfbar» (Task 2)
- Abrufbare Rollen nicht lesbar: ENT-017 meldet niemanden als dauerhaft (Task 3)
- Zwei Notfallkonten und sonst niemand dauerhaft: ENT-017 erfüllt (Task 3)

### Task 1: Ereignisse ausserhalb der festen Liste

**Files:** Modify `Regel.cs`, `RegelLader.cs`, `Ereignisse.cs`, `Zeitmuster.cs`, `Zusammenhang.cs` (je `src/AssessmentAssistent/Regeln/`), `EVT-026.yaml`, `EVT-126.yaml`, `listen/aufgaben.yaml`. Create `EVT-028/128`, `029/129`, `033/133`, `034/134`. Test `RegelLaderTests.cs`, `EreignisseTests.cs`, `EreignisregelnTests.cs`, `ServerereignisseTests.cs`

**Interfaces, Produces:** YAML-Feld `protokoll: System` (eines der vier Protokolle des Sammlers). `Ereignisbedingung.Protokoll` (`string?`, init). `Ereignisse.IstGelesen(EreignisId, SystemDaten, string? protokoll = null)`. Ein Ereignis, das nicht unter `Quellen` steht, gilt mit `protokoll` als gelesen, wenn das Protokoll lesbar ist und sein Grund nicht mit «Weitere Warnungen und Fehler» beginnt. Treffer kommen dann auch aus `Weitere` dieses Protokolls

- [ ] Tests: 12-mal `disk/157` unter `Weitere` ergibt «abweichend», `12-mal auf 1 Worker`; keines ergibt «erfüllt»; gekürzt, nicht lesbar und ohne Protokoll je «nicht prüfbar» mit Grund; gekürzt mit 12 Treffern bleibt «abweichend»; gleiches Ereignis in einem anderen Protokoll zählt nicht; Ereignis fehlt danach unter «Ohne geprüfte Regel»; Lader lehnt ein unbekanntes Protokoll und `protokoll` ausserhalb von `ereignis` ab; Ntfs 98 ergibt EVT-026
- [ ] Rot, umsetzen, grün mit `--filter "Ereigni|RegelLader|Aufgaben"`, Commit

### Task 2: Defender und FSLogix

**Files:** Create `Regeln/Gefahrenstufen.cs`, `DEF-027` bis `030`, `FSL-016` bis `019`. Modify `Regel.cs`, `RegelLader.cs`, `Pruefer.cs`, `Bewerter.cs`, `Vorgabetext.cs`, `04-befunde.js`, `listen/aufgaben.yaml`. Test `EinstellungsregelnTests.cs`, `RegelLaderTests.cs`

**Interfaces, Produces:** `Vergleich.EnthaeltMuster` (`enthaelt_muster`): Jedes Muster braucht einen passenden Eintrag, ohne Wert «abweichend». `ausser` auch in `nur_wenn`. `Gefahrenstufen.Ergaenze(SystemDaten)` legt den Bereich `gefahren` an: `Ungeschuetzt` = Liste wie `Hoch: zulassen`, fehlt ohne Abweichung

- [ ] Tests je Regel erfüllt, abweichend, nicht anwendbar, dazu Zeile 3 des Review Focus und verborgene Ausschlüsse «nicht prüfbar»
- [ ] Rot, umsetzen, grün mit `--filter "Einstellungsregeln|RegelLader|Herkunft|Aufgaben"`, Commit

### Task 3: Entra ID

**Files:** Modify `Mandant.cs`, `listen/aufgaben.yaml`. Create `ENT-017` bis `019`. Test `MandantTests.cs`

**Interfaces, Produces:** `mandant/Dauerhaft/{Anzahl,Namen}`, `mandant/UebertragungGesperrt/{Wert,Ausnahmen}`, `mandant/Umstellung` = «Abgeschlossen», «Läuft», «Nicht begonnen» oder Offen

- [ ] Tests: Zeilen 4 und 5 des Review Focus; 3 dauerhafte Konten nur in der Cloud zählen als 1; Benutzer mit anderer hoher Rolle zählt; abrufbar zählt nicht; Gruppe allein ist offen; Sperre der Übertragung ja, nein, nur Bericht; Sicherheitsstandards ergeben offen; vier Stände der Umstellung
- [ ] Rot, umsetzen, grün mit `--filter "Mandant|Einstellungsregeln|Aufgaben"`, Commit

### Task 4: Prüfung bei jeder Änderung

**Files:** Create `listen/abdeckung.yaml`, `tests/AssessmentAssistent.Tests/AbdeckungTests.cs`, `.github/pull_request_template.md`. Modify `CLAUDE.md`, `listen/LIESMICH.md`

**Interfaces:** `abdeckung.yaml`: Einträge mit `pfad` (Muster mit `*`) oder `ereignis` und genau einem von `regeln` (Liste, über abgeleitete Werte) oder `grund`. Die App liest die Datei nicht, nur der Test

- [ ] Tests (Kategorie Sammlervertrag): Jeder Pfad und jedes Ereignis aus den ZIP von `tests/sammler.sh` steht in einer Regel oder in der Liste. Ohne ZIP laufend: Jeder Eintrag hat genau eine Angabe, genannte Regeln gibt es, kein Ereignis steht zugleich in Regel und Liste. Gegenprobe: ein erfundener Pfad fällt auf
- [ ] Rot, Liste füllen, grün mit `bash tests/sammler.sh`, Commit

### Task 5: Unterlagen und Gesamtlauf

**Files:** Modify `regeln/LIESMICH.md`, `regeln/STAND`, Konzept

- [ ] Zahlen, Grenzen, Felder und Bestätigungen nachführen, Stand erhöhen
- [ ] `dotnet test tests/AssessmentAssistent.Tests -c Release`, `bash tests/sammler.sh`, `node tests/ui/durchlauf.js`, alle grün, Commit
