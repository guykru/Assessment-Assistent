# Ereignisse über mehrere Abende: Konzept

Stand: 02.01.2027 · Status: **von Guy freigegeben am 02.01.2027, Variante A, Bau mit Opus 5.6** · Ergänzt `2027-01-01-sammler-zeitplan-design.md`. Dort war der Verlauf in Abschnitt 9 ein Nicht-Ziel, das gilt mit der Freigabe nicht mehr.

«bestätigt» = Guy hat entschieden. «Annahme» = gilt mit der Freigabe. «offen» = noch zu klären.

## 1. Zweck

Beim Kunden werden die Protokolle jede Nacht gelöscht. Ein einzelnes ZIP zeigt darum höchstens einen Tag. Guy will die Ereignisse vieler Abende zusammen auswerten (bestätigt, 02.01.2027).

**Scheitern wäre:** Ein Ereignis zählt doppelt, oder ein Tag ohne Daten sieht aus wie ein ruhiger Tag.

## 2. Heutiger Stand, im Code geprüft

- Ein neues ZIP löscht das System samt Ereignissen und ersetzt es. Vom Vorabend bleibt nichts
- Der Zeitplan liest bei jedem Lauf standardmässig 14 Tage zurück. Auf Systemen, deren Protokolle bleiben, überschneiden sich die Abende stark. Einfaches Zusammenzählen wäre dort falsch
- Zu jedem Ereignis stehen im ZIP Anzahl, erster und letzter Zeitpunkt und die letzten 20 Zeitpunkte. Eine Anzahl pro Tag fehlt
- Protokolle, die mit jedem Neustart neu beginnen, erkennt der Sammler schon heute. Alte Einträge aus dem Abbild zählen nicht mit
- «Kein Ereignis» gilt erst ab 7 gelesenen Tagen (Entscheid von Guy). Mit täglich gelöschten Protokollen wird das oft nie erreicht
- Die App nimmt schon heute mehrere ZIP auf einmal an, fragt aber bei jedem einzeln nach dem Ersetzen

## 3. Varianten

| Variante | Vorteil | Nachteil | Stand |
|---|---|---|---|
| **A. Die App sammelt die Abende in der Akte** | Der Sammler bleibt einfach. Ein fehlendes oder defektes ZIP kostet nur einen Abend | Alle ZIP müssen in die App | **bestätigt** |
| B. Der Sammler führt den Verlauf und packt ihn in jedes ZIP | Ein ZIP genügt | Er müsste seine früheren ZIP wieder einlesen. Ein Fehler zöge sich durch alle folgenden, und die Logik läge beim Kunden | nicht empfohlen |
| C. Zentrale Sammlung mit Windows Event Forwarding | Nichts geht verloren | Der Kunde muss Infrastruktur aufbauen und Systeme ändern | ausserhalb des Werkzeugs |

## 4. Was der Berater sieht

Mockups: `docs/mockups/app/verlauf-1-ereignisse.png`, `verlauf-2-import.png`

1. **Import.** Alle ZIP zusammen wählen. Die Reihenfolge spielt keine Rolle. Am Schluss steht eine Meldung für alle
2. **Seite «Ereignisse».** Oben 7, 14 oder 30 Tage wählen, ab Werk 14. Jedes auffällige Ereignis zeigt seine Anzahl pro Tag. So sieht man, seit wann es auftritt und ob es sich wiederholt
3. **Gelesene Abende.** Pro System steht, welche Tage gelesen sind und welche fehlen
4. **Befunde und Berichte** rechnen mit demselben Zeitraum und nennen ihn

Hat die Akte nur ein ZIP, bleibt die Seite wie heute.

## 5. Regeln für das Zusammenzählen

| Punkt | Festlegung | Stand |
|---|---|---|
| Nichts doppelt | Der Sammler liefert neu die Anzahl pro Stunde. Deckt mehr als ein Abend dieselbe Stunde ab, gilt die höhere Zahl. Die Summe kann dadurch leicht zu tief sein, nie zu hoch | Annahme |
| ZIP von Sammler 1.27 und älter | Zählen zusammen, soweit sich ihre gelesenen Zeiten nicht überschneiden. Sonst gilt das neuere, und die Seite sagt es | Annahme |
| Nicht gelesene Zeit | Gilt als Lücke, nie als null Ereignisse. Auch die Stunden zwischen Lauf und Löschen | Annahme |
| Gelesene Tage | Summe der wirklich gelesenen Zeit. So erreicht ein System die 7 Tage für «kein Ereignis» auch mit gelöschten Protokollen | Annahme |
| Schwellen | Unverändert, gerechnet auf den gewählten Zeitraum. Ein längerer Zeitraum ergibt darum eher einen Befund, das steht dabei | Annahme |
| Zeitraum | Gespeichert pro Akte. Eine Änderung bewertet die Akte neu | Annahme |
| Benutzer | Das ZIP enthält nur ihre Anzahl. Über mehrere Abende zeigt die App den höchsten Wert als «mindestens» | Annahme |

## 6. Regeln für den Import

| Punkt | Festlegung | Stand |
|---|---|---|
| Einstellungen, Programme, Versionen, Zustand | Es gilt der neuste Abend, wie heute. Kein Verlauf | Annahme |
| Älteres ZIP | Ergänzt nur die Ereignisse und ersetzt nichts | Annahme |
| System antwortet an einem Abend nicht | Sein letzter gelesener Stand bleibt. Heute ginge er verloren | Annahme |
| Nachfrage | Eine für alle gewählten ZIP zusammen, nicht pro ZIP | Annahme |
| Aufbewahrung | Von früheren Abenden bleiben nur die Ereignisse. Was mehr als 30 Tage vor dem neusten Abend liegt, löscht die App | Annahme |
| ZIP entfernen | Entfernt auch seinen Abend, danach wird neu bewertet | Annahme |
| Kontrolle nach dem Beheben | Eine gezielte Kontrolle ergänzt die Ereignisse, statt sie zu ersetzen | Annahme |

## 7. Folgen für den Sammler

- Neu im ZIP: Anzahl pro Stunde zu jedem Ereignis. Keine Namen, keine Texte, kein neues Recht
- Im Fenster des Zeitplans ein Hinweis: «Werden die Protokolle jede Nacht gelöscht? Dann täglich und kurz vor dem Löschen lesen.» Der Vorschlag bleibt Montag bis Freitag, 20:00
- Die feste Regel «liest nur» bleibt unverändert. Der Sammler löscht weiterhin keine ZIP

**Nicht zu retten:** Was zwischen dem Lauf und dem Löschen geschieht, sieht niemand. Löscht der Kunde um 01:00 und liest der Sammler um 20:00, fehlen jede Nacht 5 Stunden. Der Lauf muss zudem vor dem Löschen fertig sein.

## 8. Regelwerk, Anleitungen, Texte

- Keine neue Regel. Bestehende Regeln zu Ereignissen rechnen über den Zeitraum
- Zu prüfen sind alle Texte, die heute von «gelesenen Tagen» sprechen, dazu LIESMICH, README und die Seite «Sammler bereitstellen» (heute: «das neuste ZIP importieren»)
- Word, PDF, Präsentation und KI-Analyse nennen den Zeitraum

## 9. Nicht-Ziele

Verlauf von Einstellungen oder Programmen, Verlauf der Anmeldedauer, automatischer Import, Versand der ZIP, Löschen alter ZIP beim Kunden, Zeiträume über 30 Tage.

Die Anmeldedauer stammt ebenfalls aus einem Protokoll und zeigt darum nur den letzten Abend. Das wäre eine eigene Erweiterung.

## 10. Umsetzung und Offenes

- Zwei Teile in einem Pull Request: zuerst Sammler und Zusammenzählen, danach Import und Seite. Der Plan folgt nach der Freigabe
- Tests mit erfundenen Abenden: gelöschte Protokolle, überschneidende Abende, fehlende Abende, Reihenfolge vertauscht, Winterzeit, alter und neuer Sammler gemischt
- Der Bau beginnt erst, wenn die Behebungen der laufenden Prüfung der ganzen App in main sind. Beide ändern den Import
- **offen:** Wann und wodurch der Kunde die Protokolle löscht. Ändert nichts am Bau, bestimmt aber die Uhrzeit des Zeitplans
- **offen:** Nachweis an echten Systemen über mehrere Abende, kommt nach `docs/ABNAHME.md`
