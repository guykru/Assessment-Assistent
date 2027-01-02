# Sammler nach Zeitplan: Konzept

Stand: 01.01.2027 · Status: **von Guy freigegeben am 01.01.2027** · Ergänzt `2026-12-26-assessment-assistent-design.md`, Abschnitt 6, und `2026-12-29-zentrales-scannen-design.md`

«bestätigt» = Guy hat entschieden. «Annahme» = gilt mit der Freigabe. «offen» = noch zu klären.

## 1. Zweck

Der Sammler soll vom Management-Server aus regelmässig am Abend laufen. Wie oft pro Woche und wann, ist einstellbar. Ab Werk ist es aus (bestätigt, 01.01.2027).

## 2. Ausnahme von der festen Regel

Guy wählte «Sammler per Klick» (bestätigt, 01.01.2027): Der Sammler legt die geplante Aufgabe selbst an. Der neue Wortlaut der Regel:

> Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten. Einzige Ausnahme: Auf Klick legt er auf dem Verwaltungsserver seine eigene geplante Aufgabe an, ändert, startet oder entfernt sie.

Dazu gehört die Datei `zeitplan.json` im Ordner des Sammlers (Annahme). Alles andere bleibt: keine Rechte, keine Dienste, keine Firewall, keine Änderung auf anderen Systemen, kein Versand.

## 3. Heutiger Stand, im Code geprüft

- Der Textmodus läuft ohne Fenster, fragt aber vor dem Lesen nach «J». Unbeaufsichtigt bliebe er stehen
- `Sammler-starten.cmd` endet mit «pause». Die Aufgabe muss `powershell.exe` direkt starten
- Ausgabe ist der Ordner des Skripts. Vorhandene Dateien überschreibt der Sammler nie, mehrere ZIP am selben Tag erhalten die Uhrzeit
- Der Sammler fragt nie nach einem Kennwort. Das bleibt so
- «Entra ID» braucht eine Anmeldung von Hand und lässt sich nicht planen
- In der App ersetzt ein neues ZIP in derselben Akte den alten Stand. Der Verlauf über viele Abende ist dort nicht vorgesehen

## 4. Varianten

| Variante | Vorteil | Nachteil | Stand |
|---|---|---|---|
| **A. Aufgabe der Windows-Aufgabenplanung, im Fenster eingerichtet** | Bordmittel, sichtbar, läuft ohne offenes Fenster | Der Sammler ändert etwas am Server | **bestätigt** |
| B. Der Sammler zeigt einen Befehl, ein Administrator führt ihn aus | Regel bleibt ohne Ausnahme | Umständlich bei jeder Änderung | von Guy nicht gewählt |
| C. Der Sammler bleibt offen und wartet auf die Uhrzeit | Keine Aufgabe nötig | Endet bei jeder Abmeldung und jedem Neustart | verworfen |

## 5. Ablauf

Mockups: `docs/mockups/sammler-gui/15-zeitplan-einstieg.png`, `16-zeitplan-einrichten.png`, `17-zeitplan-aktiv.png`

1. **Einstieg.** Im Modus «Verwaltungsserver» steht neu die Zeile «Zeitplan: aus, einrichten»
2. **Einrichten.** Wochentage, Uhrzeit und Konto wählen. Gelesen wird die Auswahl der Seite davor. «Zeitplan einschalten» ist erst nach dem Häkchen möglich. Es ersetzt die Bestätigung vor jedem Lauf
3. **Aktiv.** Die Seite zeigt den nächsten und den letzten Lauf, Anzahl und Grösse der ZIP und die Knöpfe «Jetzt einmal laufen lassen», «Zeitplan ändern», «Zeitplan ausschalten und entfernen»

| Punkt | Festlegung | Stand |
|---|---|---|
| Vorschlag beim Einrichten | Montag bis Freitag, 20:00 | Annahme |
| Häufigkeit | 1 bis 7 Wochentage, eine Uhrzeit für alle | Annahme |
| Rechte zum Einrichten | Der Sammler muss als Administrator laufen. Sonst bietet er den Neustart als Administrator an, wie heute | Annahme |
| Name der Aufgabe | «fleXunite Sammler», eine pro Server. Gibt es eine gleichnamige, die nicht auf den Sammler zeigt, rührt er sie nicht an | Annahme |
| Server beim Start ausgeschaltet | Der Lauf entfällt. Er wird nicht tagsüber nachgeholt | Annahme |
| Vorheriger Lauf noch nicht fertig | Kein zweiter Lauf gleichzeitig | Annahme |
| Lauf ohne Ergebnis | Die Aufgabe endet mit einem Fehler, sichtbar im Fenster und in der Aufgabenplanung. Eine Nachricht verschickt der Sammler nicht | Annahme |
| `kontrolle.json` | Gilt nie für geplante Läufe | Annahme |
| Textmodus | Kein Einrichten. Der Befehl zum Entfernen steht in der Kurzanleitung | Annahme |

`zeitplan.json` enthält Systeme, Delivery Controller, Freigabe, gewählte Bereiche, Tage das Ergebnis des letzten Laufs und die Kennung (SID) der Person, die ihn eingerichtet hat. Bis zu 500 Systeme wären für eine Befehlszeile unsicher. Der Sammler prüft die Datei so streng wie `kontrolle.json` und führt daraus nichts aus.

## 6. Konto

| Wahl | Läuft | Kennwort | Stand |
|---|---|---|---|
| **Verwaltetes Dienstkonto (gMSA)**, vorgewählt | auch ohne angemeldete Person | verwaltet Windows, niemand kennt es | Annahme |
| **Mein Konto** | nur solange diese Person angemeldet ist, getrennte Sitzung genügt | keines nötig | Annahme |

- Ein gewöhnliches Dienstkonto bietet der Sammler nicht an, weil er dafür ein Kennwort entgegennehmen müsste
- «Ohne gespeichertes Kennwort» der Aufgabenplanung (S4U) hilft nicht: Microsoft sagt, dass die Aufgabe dann keinen Zugriff auf das Netz hat ([TASK_LOGON_TYPE](https://learn.microsoft.com/en-us/windows/win32/api/taskschd/ne-taskschd-task_logon_type))
- Eine Aufgabe mit gMSA lässt sich laut Microsoft nicht in der Oberfläche der Aufgabenplanung bearbeiten, nur mit PowerShell ([Microsoft Tech Community](https://techcommunity.microsoft.com/blog/coreinfrastructureandsecurityblog/windows-server-2012-group-managed-service-accounts/255910)). Darum muss das Fenster des Sammlers sie ändern und entfernen können

Der Kunde bereitet das gMSA vor. Der Sammler erstellt es nicht:

- Konto anlegen und für den Verwaltungsserver freigeben. Gibt es in der Domäne noch keines, kann die erste Vorbereitung bis zu 10 Stunden dauern
- Recht «Anmelden als Stapelverarbeitungsauftrag» auf dem Verwaltungsserver ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/TaskSchd/security-contexts-for-running-tasks))
- Administratorrechte auf den gelesenen Systemen, «Read Only Administrator» in Citrix, Leserecht auf die Freigabe der Container, Schreibrecht im Ordner des Sammlers

Ob diese Rechte reichen, zeigt «Jetzt einmal laufen lassen». «Vorab prüfen» läuft mit dem eigenen Konto und sagt darüber nichts aus. Das Fenster weist darauf hin.

## 7. Schutz des Kunden

- **Ordner des Sammlers.** Die Aufgabe startet das Skript jeden Abend mit hohen Rechten. Könnte ein gewöhnlicher Benutzer die Datei ändern, liefe sein Code mit diesen Rechten auf allen Systemen. Der Sammler prüft darum die Rechte auf Ordner und Dateien. Können andere als Administratoren, SYSTEM, das gewählte Konto oder die einrichtende Person etwas ändern, schaltet er den Zeitplan nicht ein und nennt den Grund. Seit Sammler 1.26 prüft er das auch vor jedem geplanten Lauf und beim Öffnen des Fensters. Das deckt nachträglich gelockerte Rechte auf, ist aber keine harte Grenze: Wer das Skript schon ersetzt hat, umgeht auch diese Prüfung. Ein Ordner wie `C:\Temp\Sammler` genügt in der Regel nicht
- **Ablage der ZIP.** Sie enthalten Kontonamen und Schwachstellen. Können gewöhnliche Benutzer den Ordner lesen, warnt das Fenster. Die Kurzanleitung nennt den Befehl für einen geschützten Ordner. Rechte ändert der Sammler nie selbst
- **Alte ZIP.** Der Sammler löscht keine. Das Fenster zeigt Anzahl, Grösse und ältestes Datum
- **Spuren.** Jeder Lauf erzeugt Anmeldungen auf allen Systemen. Das Sicherheitsteam muss die Regelmässigkeit kennen
- **Signatur.** Die Aufgabe übernimmt die Startart des laufenden Sammlers. Bei «Kunde signiert selbst» umgeht sie die Execution Policy nicht
- **Nachweis im Test.** Die Befehle zum Anlegen, Ändern, Starten und Entfernen sind im Quelltext je nur in einer Funktion erlaubt und nur mit dem festen Namen der Aufgabe

## 8. Folgen für App, Regeln und Texte

- **App:** Die Seite «Sammler bereitstellen» erhält einen Abschnitt zum Zeitplan: Vorbereitung, Konto, Ordner, und dass man das neuste ZIP importiert. Import, ZIP-Format und Bewertung bleiben unverändert
- **Regelwerk:** keine neuen Werte, also keine neue Regel
- **Texte:** «Ändert nichts» bleibt im Fenster für das Lesen stehen. Auf den Seiten des Zeitplans steht stattdessen «Legt nur die eigene Aufgabe an». CLAUDE.md, README, LIESMICH und die Seite der App erhalten die Ausnahme. Die Projektanweisungen passt Guy selbst an
- **Neue Version des Sammlers:** Die Aufgabe zeigt auf ihren bisherigen Ordner. Ein Sammler in einem anderen Ordner erkennt das und bietet «Zeitplan ändern» an

## 9. Nicht-Ziele

Versand oder Ablage auf einer Freigabe, automatischer Import in die App, Verlauf über viele Abende (aufgehoben am 02.01.2027, siehe `2027-01-02-ereignisse-verlauf-design.md`), Löschen alter ZIP, Zeitplan für «Citrix-Worker» und «Entra ID», mehrere Zeitpläne pro Server.

**Scheitern wäre:** Ein gewöhnlicher Benutzer gelangt über den Zeitplan zu höheren Rechten, oder der Sammler ändert etwas, das nicht auf dem Bildschirm steht.

## 10. Prüfung und Offenes

- Mit Attrappen und auf dem Windows-Rechner von GitHub prüfbar: Anlegen, Ändern, Starten und Entfernen mit «Mein Konto», Ablehnung eines ungeschützten Ordners
- **offen:** Lauf mit gMSA in einer echten Domäne. Das geht nur bei Guy oder einem Kunden und kommt nach `docs/ABNAHME.md`
- **offen:** Laufzeit bei vielen Systemen am Abend, neben Sicherungen und Neustarts der Worker
