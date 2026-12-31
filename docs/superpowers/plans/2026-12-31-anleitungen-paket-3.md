# Anleitungen, Paket 3: Defender, FSLogix, Versionen

> **Für Ausführende:** Mit superpowers:executing-plans Aufgabe für Aufgabe umsetzen.

**Ziel:** Jeder Befund zu Defender, FSLogix und Versionen führt mit dem passenden Weg zur Änderung.

**Aufbau:** Ein Schritt der Anleitung kann mehrere Wege haben (Gruppenrichtlinie, Intune, Image oder lokal). Die Oberfläche wählt vor, was die App als Herkunft gelesen hat. Der gewählte Weg steht beim Häkchen (Schemastand 13). Die Kontrolle aus Paket 2 gilt unverändert.

**Konzept:** `docs/superpowers/specs/2026-12-31-anleitungen-design.md`, Abschnitt «Die Anleitung im Befund». Bild: `docs/mockups/app/anleitung-1-einstellung.png`.

**Freigabe:** Konzept von Guy freigegeben. Plan nach Guys Vorgabe vom 31.12.2026 («nimm bei entscheidungen immer deine empfehlung») selbst freigegeben, Bau mit Opus 5.6.

## Feste Vorgaben

- Jeder Weg und jeder Befehl ist beim Hersteller nachgelesen. Nennt er einen Weg nicht, fehlt er
- Ein Weg mit einem Befehl, der ändert, braucht Risiko und Rückweg
- Regeln, Schweren und Sammler ändern sich nicht
- Werte aus dem ZIP kommen nur nach der bestehenden Prüfung in einen Befehl

## Entscheide in diesem Plan

1. 55 Anleitungen, eine je Regel. Das Konzept nannte 47, seither kamen acht Regeln dazu (DEF-027 bis 030, FSL-016 bis 019)
2. Vorgewählt wird nur, wenn alle abweichenden Systeme dieselbe bekannte Herkunft haben: Richtlinie, Intune oder lokal. «Nicht gesetzt», «offen» oder gemischt: keine Vorwahl, die App sagt warum
3. Der Weg wird mit dem Häkchen gespeichert, nicht schon beim Ansehen
4. Bei Einstellungen heisst «Kontrolle offen»: alle Schritte zum Beheben und Prüfen sind abgehakt. Bei Ereignissen genügt weiter je einer
5. «Hilft nichts davon?» bleibt den Ereignissen vorbehalten, wie im Konzept
6. Die alten Felder `schritte`, `risiko` und `pruefbefehl` bleiben bis Paket 4 in den Regeln. Dort fallen sie für alle zusammen weg, damit Bewertungen nur einmal «veraltet» heissen
7. Namen gelesener Gruppenrichtlinien stehen beim Weg «Gruppenrichtlinie», mit dem Hinweis, die Wirkung mit «gpresult» zu bestätigen

## Prüfschwerpunkte

- Gemischte Herkunft: nichts vorgewählt, Grund sichtbar
- Ein Ausschluss mit Platzhalterzeichen oder Anführungszeichen landet nie ungeprüft in einem Befehl
- Server: kein Wort von Worker oder Image
- Eine Akte im Stand 12 öffnet sich, Häkchen bleiben
- Eigener Text des Beraters bleibt neben der Anleitung sichtbar

---

### Aufgabe 1: Wege im Format und in der Akte

**Dateien:** `Anleitungen/Anleitung.cs`, `AnleitungLader.cs`, `Anleitungsbild.cs`, `Akten/Datenbank.cs`, `Schema.sql`, `Behebungen.cs`, `Weitergabe/Aktenweitergabe.cs`, `Api/AnleitungApi.cs`

- `enum Wegart { Gruppenrichtlinie, Intune, Lokal }`, `record Weg(Wegart Art, IReadOnlyList<string> Punkte, string? Befehl, Befehlsart? Befehlsart, string? Rueckweg)`, `Anleitungsschritt.Wege`
- YAML-Feld `wege` mit `gruppenrichtlinie`, `intune`, `lokal`. Nur in der Phase `beheben`, mindestens zwei Wege, nicht zusammen mit `befehl` oder `punkte`
- Platzhalter `{eintrag}`: gemeldete Ausschlüsse aus der Herkunft
- `behebung_schritt.weg`, Schemastand 13, PUT nimmt `weg`, das Bild liefert `wege` je Schritt. Ein Weg, den der Schritt nicht kennt: 400
- Tests: Lader (gültig, je Fehler), API (Weg merken, fremder Weg), Umstellung 12 auf 13, Weitergabe

### Aufgabe 2: Oberfläche

**Dateien:** `js/04-anleitung.js`, `js/04-einstellungsbefund.js`, `js/04-befunde.js`, `app.css`, `tests/ui/anleitung.js`

- Auswahl der Wege als Umschalter mit Vorwahl und Grund, ohne «Hilft nichts davon?» bei Einstellungen
- Mit Anleitung entfallen «Nächste Schritte», «Risiko», «Danach prüfen». Die Auswertung klappt nach dem ersten Häkchen zu
- Durchlauf: vorgewählter Weg, Wechsel, Häkchen, neu laden, neues ZIP, «behoben»

### Aufgabe 3: Texte

- 30 Anleitungen Defender, 19 FSLogix, 6 Versionen unter `anleitungen/`
- Test: Jede Regel aus `defender`, `fslogix`, `version` und `ereignisse` hat genau eine Anleitung. Defender-Regeln mit `herkunft.mdm` haben den Weg Intune, solche mit `herkunft.richtlinie` den Weg Gruppenrichtlinie

### Aufgabe 4: Abschluss

- `anleitungen/LIESMICH.md`, README, `docs/ABNAHME.md` (drei Anleitungen am echten System), Lesefassung, ganzer Testlauf, Pull Request
