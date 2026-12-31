# KI einfacher finden und einschalten

Stand: 31.12.2026. Freigegeben von Guy, 31.12.2026. Plan: `docs/superpowers/plans/2026-12-31-ki-einstieg.md`.

## Ziel

Guy fragte am 31.12.2026, wo die KI einsetzbar ist, obwohl der Schlüssel eingetragen war, und ob es einfacher geht. Heute liegt der Schlüssel in den Einstellungen, die Zustimmung unter «Verwalten», die Analyse im Befund und der Hinweis unter «Systeme», «Ereignisse». Neu gibt es dafür einen Ort: den Reiter «KI» in der Kundenakte.

Scheitern würde es, wenn etwas ohne Vorschau oder ohne Zustimmung an die KI geht, oder wenn man die KI trotzdem sucht.

Nicht Teil davon: neue Fähigkeiten der KI, andere übertragene Daten, Befunde zu Einstellungen, Änderungen am Sammler, mehrere Befunde auf einmal analysieren.

## Entscheide

| Frage | Entscheid | Stand |
|---|---|---|
| Einstieg | Eigener Reiter «KI», wie in den Bildern 1 bis 4 | bestätigt, Guy, 31.12.2026 |
| Modell für den Bau | Opus 5.6 | bestätigt, Guy, 31.12.2026 |
| Zwei Zustimmungen | Bleiben getrennt gespeichert, ein Schritt für beide | bestätigt, Guy, 31.12.2026 |
| Zustimmung und Liste der Übertragungen | Ziehen von «Verwalten» in den Reiter «KI». Unter «Verwalten» bleibt ein Link | bestätigt, Guy, 31.12.2026 |
| Schlüssel | Lässt sich auch im Reiter «KI» eintragen, wenn er fehlt | bestätigt, Guy, 31.12.2026 |

## Varianten

| Variante | Vorteil | Nachteil | Entscheid |
|---|---|---|---|
| Reiter «KI» | Ein sichtbarer Ort, sagt was fehlt | Ein Reiter mehr | gewählt |
| Nur den Befund vereinfachen | Kleiner Umbau | Kein Einstieg für den, der die KI sucht | verworfen |

## Bilder

In `docs/mockups/app/`, `ki-einstieg-1` bis `-4`: einrichten, zustimmen, bereit, im Befund. Alle Daten erfunden.

## Der Reiter «KI»

Reihenfolge der Reiter: Überblick, Befunde, Systeme, KI, Bericht, Verwalten. Die Zahl zählt die Befunde, die sich analysieren lassen, ohne bewusst akzeptierte.

**Einrichten**, solange Schlüssel oder jede Zustimmung fehlt:

1. Schlüssel: eingetragen, oder Feld zum Eintragen. Im Container der Hinweis auf die Anleitung, wie heute.
2. Zustimmung des Kunden: «Zustimmung bestätigen» öffnet den Kasten mit zwei Häkchen, «Befunde analysieren» und «Unbekannte Ereignisse erklären». Bei jedem steht, was übertragen wird. Kein Häkchen ist vorab gesetzt. Ohne Häkchen ist «Zustimmung liegt vor» gesperrt.

Darunter steht, was danach möglich ist, mit Anzahl.

**Bereit**, sobald der Schlüssel und mindestens eine Zustimmung da sind:

- Eine Zeile mit Stand, Datum und «Zustimmung ändern». Dort stehen die Häkchen wie gespeichert, ein Häkchen wegnehmen heisst widerrufen.
- **Befunde analysieren:** nach Schwere, dann Anzahl. Zuerst vier Zeilen, der Rest auf Klick. «Analysieren» öffnet den Befund mit der Vorschau. «Ansehen» öffnet den Befund mit der vorhandenen Analyse. Fehlt diese Zustimmung, steht statt der Knöpfe ein Satz mit «Zustimmung ändern».
- **Unbekannte Ereignisse erklären:** dieselben Ereignisse wie unter «Ohne geprüfte Regel». «Erklären» zeigt die Vorschau in der Zeile, danach die Antwort. Namen, die den Kunden verraten könnten, bleiben gesperrt.
- **Was bisher übertragen wurde:** zugeklappt, mit Zeitpunkt und genauem Inhalt.

Sonderfälle:

| Fall | Was der Reiter zeigt |
|---|---|
| Noch keine Daten, oder nichts zu analysieren und zu erklären | «Zurzeit gibt es nichts, wozu die KI etwas sagen kann.» |
| Befund weicht nicht mehr ab, hat aber eine Analyse | Zeile mit «weicht nicht mehr ab» und «Ansehen» |
| Akte abgeschlossen | Vorhandene Analysen und Antworten, Liste der Übertragungen, Widerruf. Nichts Neues |
| Demo-Modus | Alles sichtbar, Senden und Zustimmen gesperrt, mit Hinweis |
| Schlüssel später entfernt | Schritt 1 erscheint wieder, vorhandene Analysen bleiben sichtbar |

## An den anderen Orten

- **Im Befund:** Fehlt die Zustimmung, steht dort derselbe Kasten statt eines Links. Danach folgt direkt die Vorschau. Fehlt der Schlüssel, führt ein Link in den Reiter «KI».
- **Unter «Ereignisse»:** bleibt wie heute, mit demselben Kasten.
- **Unter «Verwalten»:** eine Zeile «KI für diesen Kunden» mit Stand und Link.
- **In den Einstellungen:** Der Schlüssel bleibt dort. Dazu der Satz, dass die KI im Reiter «KI» jeder Kundenakte liegt.

## Was gleich bleibt

- Vorschau mit dem genauen Inhalt und Häkchen vor jeder Übertragung
- Der Dienst prüft Schlüssel, Zustimmung und Prüfsumme selbst, unabhängig von der Oberfläche
- Der Vergleich ist reine Logik ohne KI. Eine KI-Vermutung ist nie ein Befund
- Keine Änderung an Datenbank, Sammler, Regeln und Berichten

## Offene Punkte

- Ob die Vermutungen der KI nützen, zeigt erst Guys Test mit fünf erfundenen Fällen (`docs/ABNAHME.md`)
