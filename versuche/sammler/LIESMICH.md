# Wegwerf-Versuch des Sammlers

Stand: 26.12.2026 · Status: gebaut, noch nicht auf Windows gelaufen (offen)

Zweck: herausfinden, was auf echten Systemen lesbar ist und welche Rechte nötig sind. Der Code wird danach nicht weiterverwendet.

## Vor dem ersten Lauf

- [ ] Schriftliche Erlaubnis des Kunden für die Testsysteme liegt vor
- [ ] Schriftstück zum Nutzungsrecht von fleXunite ist geklärt (Konzept, Abschnitt 16)
- [ ] Prüfsumme stimmt: `Get-FileHash .\Sammler-Versuch.ps1`

## Ablauf

1. `Sammler-Versuch.ps1` und `Sammler-starten.cmd` in einen leeren Ordner auf **einem** Test-Worker kopieren.
2. `Sammler-starten.cmd` doppelklicken, also **ohne** Administratorrechte, und den Modus wählen. Von Hand geht es auch:
   `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Sammler-Versuch.ps1 -Modus Worker`
3. Dasselbe mit Rechtsklick, «Als Administrator ausführen» wiederholen. Der Unterschied zeigt, welche Rechte nötig sind.
4. Beides auf dem Verwaltungsserver mit dem Modus «Verwaltungsserver» wiederholen.
5. Erst wenn das sauber lief, auf weitere Worker gehen.

Die Startdatei umgeht die Execution Policy nur für diesen einen Aufruf, am System ändert sich nichts (Entscheid Guy, 26.12.2026). Eine per Gruppenrichtlinie gesetzte Execution Policy, AppLocker und WDAC gelten weiterhin. Startet das Skript deshalb nicht, nur die Art der Blockade notieren. Auch das ist ein Ergebnis. Eine Ausnahme bestimmt der Kunde.

## Was zurückkommt

| Datei | Wohin |
|---|---|
| `Testbericht_ohne_Inhalte_*.txt` | Durchlesen, dann in den Chat |
| `Sammler_*.zip` | Bleibt bei Guy. **Nie** in Chat oder Repository |

Das ZIP enthält Servernamen, Richtlinien und Ausschlüsse. Namen von Personen werden ersetzt, soweit erkennbar. Ein Name, der frei in einem Pfad, GPO-Titel oder Skript steht, wird nicht erkannt.

## Erwartete Rechte (alle offen bis zum Test)

| Bereich | Erwartung |
|---|---|
| Defender-Ausschlüsse | Lokaler Administrator |
| FSLogix, Versionen | Normaler Benutzer genügt |
| Protokolle Anwendung und System | Normaler Benutzer genügt vermutlich |
| Protokolle Defender und FSLogix | Administrator oder Gruppe «Ereignisprotokollleser» |
| Gruppenrichtlinien | Leserecht auf jede GPO, Modul GroupPolicy |
| Active Directory | Domänenbenutzer, Modul ActiveDirectory |
| Feinabgestufte Kennwortrichtlinien | Erhöhtes Leserecht, sonst leere Antwort |

## Tests

`pwsh -NoProfile -File Test-Sammler.ps1` und dasselbe mit `-Eingeschraenkt` (Constrained Language Mode). Alle Daten sind erfunden, die Windows-Befehle sind Attrappen. Gelaufen unter PowerShell 7 auf Linux, nicht unter 5.1.
