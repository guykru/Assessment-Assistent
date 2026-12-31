# Anleitungen, Paket 4: Active Directory, Entra ID, Programme

> **Für Ausführende:** Mit superpowers:executing-plans Aufgabe für Aufgabe umsetzen.

**Ziel:** Zu jedem Befund, den die App kennt, gibt es eine Anleitung mit Kontrolle.

**Aufbau:** 15 Anleitungen zu Active Directory, 19 zu Entra ID, dazu eine gemeinsame für Programme und zwei eigene für Windows-Updates und Microsoft 365 Apps. Danach fallen die alten Schritte aus den Regeln weg.

**Konzept:** `docs/superpowers/specs/2026-12-31-anleitungen-design.md`

**Freigabe:** Konzept von Guy freigegeben. Plan nach Guys Vorgabe vom 31.12.2026 («nimm bei entscheidungen immer deine empfehlung») selbst freigegeben, Bau mit Opus 5.6.

## Feste Vorgaben

- Jeder Befehl ist beim Hersteller nachgelesen. Was ändert, braucht Risiko und Rückweg
- Die von Guy bestätigten Schritte der Regeln bleiben die Grundlage
- Kontonamen aus dem ZIP kommen nur nach der bestehenden Prüfung in einen Befehl. Im Zweifel bleibt der Platzhalter
- Schweren, Schwellen und Sammler ändern sich nicht

## Entscheide in diesem Plan

1. `regeln` in einer Anleitung darf ein Muster sein (`PRG-*`). Die genaue Kennung geht vor
2. Neuer Platzhalter `{konto}`, nur bei Active Directory. «(deaktiviert)» und der Name der Operatoren-Gruppe fallen weg. Konten aus einer anderen Domäne und solche ohne Namen bietet die App nicht an: Der Befehl träfe sonst ein gleichnamiges Konto der eigenen Domäne
3. Entra ID führt über das Portal. Die Anleitungen nennen dort die kleinste Rolle, die Microsoft angibt
4. Regeln für bedingten Zugriff: immer zuerst Notfallkonten, dann «Report-only», erst danach «On»
5. Ein Programm, das nach dem Beheben nicht mehr installiert ist, gilt als behoben. Bisher hiess es «nicht prüfbar»
6. `schritte`, `risiko` und `pruefbefehl` fallen in allen Regeln mit Anleitung weg. Bei Regeln, die nicht abweichen, steht statt der Schritte die Massnahme. Der Lader kennt die Felder weiter: Bewertungen von früher und Kundenregeln brauchen sie
7. Regelstand 0.21, weil PR 53 den Stand 0.20 belegt. Die Regeln SYS-001 bis 005 aus PR 53 erhalten ihre Anleitung, sobald sie in main sind

## Prüfschwerpunkte

- Zwei Domänen: kein Befehl mit einem Konto aus der falschen
- Deaktiviertes Konto in einer Operatoren-Gruppe: im Befehl steht nur der Anmeldename
- Konto nur über eine verschachtelte Gruppe Mitglied: Die Anleitung sagt, wo es zu entfernen ist
- Programm entfernt statt aktualisiert: «behoben»
- Bewertung von früher ohne neue Regel: Anleitung erscheint trotzdem, alte Schritte stören nicht

---

### Aufgabe 1: Muster, Konto und deinstallierte Programme

**Dateien:** `Anleitungen/Anleitung.cs` (`Zu`), `AnleitungLader.cs` (`Konto = "konto"`), `Anleitungsbild.cs` (`Platzhalter`), `Regeln/Kontenbefunde.cs` (`static string? Anmeldename(string konto)`), `Akten/Kontrolle.cs`, `js/04-anleitung.js`

- Tests zuerst: `Muster_gilt_wenn_keine_genaue_Kennung_passt`, `Konten_ohne_Zusatz_und_fremde_Domaene`, `Entferntes_Programm_ist_behoben`

### Aufgabe 2: Texte

- `anleitungen/ad-*.yaml` (15), `entra-*.yaml` (19), `windows-updates.yaml` (PRG-001), `office-updates.yaml` (PRG-002), `programme.yaml` (`PRG-*`)
- Test: `Jede_Regel_hat_eine_Anleitung` gilt für alle Regeln und alle Produkte aus `listen/programme.yaml`

### Aufgabe 3: Alte Felder entfernen

- Alle Dateien unter `regeln/` ausser Ereignissen, `regeln/STAND`, `regeln/LIESMICH.md`
- `EinstellungsregelnTests`: Länge, Verweise und Rechtschreibung prüfen neu die Texte der Anleitungen. Keine Regel mit Anleitung hat noch `schritte`

### Aufgabe 4: Abschluss

- Durchlauf (Konto im Befehl, Programm), LIESMICH, README, `docs/ABNAHME.md`, ganzer Testlauf, Pull Request
