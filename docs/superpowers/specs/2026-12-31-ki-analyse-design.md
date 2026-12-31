# KI-Analyse zu Ereignissen

Stand: 31.12.2026. Freigegeben von Guy, 31.12.2026. Nach der unabhängigen Prüfung ergänzt (22 von 23 Funden, von Guy bestätigt, 31.12.2026). Plan: `docs/superpowers/plans/2026-12-31-ki-analyse.md`.

## Ziel

Die KI soll beim Troubleshooting helfen (bestätigt, Guy, 31.12.2026). Heute kennt sie nur Quelle und ID eines Ereignisses, ihre Antwort bleibt deshalb allgemein. Mit der KI-Analyse bekommt sie die technischen Angaben zu einem Befund. Sie nennt mögliche Ursachen, je mit Beleg, Gegenbeleg und einem Schritt zum Prüfen, und beantwortet Nachfragen.

Scheitern würde es, wenn

- der Name eines Kunden, Benutzers oder Servers an die KI geht
- jemand eine Vermutung der KI für einen geprüften Befund hält
- die Antwort nicht mehr hilft als die Auswertung der App

Nicht Teil davon: Befunde zu Einstellungen, Programmen, Konten und Versionen, Texte aus Meldungen, Speicherabbilder, eine Websuche der KI, Änderungen an Systemen, Änderungen am Sammler.

## Entscheide

| Frage | Entscheid | Stand |
|---|---|---|
| Umfang | Nur Befunde zu Ereignissen | bestätigt, Guy, 31.12.2026 |
| Ablauf und Ansicht | Wie in den Bildern 1 bis 5 | bestätigt, Guy, 31.12.2026 |
| Anbieter und Modell | Anthropic, Claude Opus 5.6, wie beim KI-Hinweis | bestätigt, Guy, 31.12.2026 |
| Unbekannte Programmnamen | Werden ersetzt, der Berater kann sie einzeln freigeben | bestätigt, Guy, 31.12.2026 |
| Zustimmung des Kunden | Eigene Zustimmung, jene zu KI-Hinweisen gilt nicht | bestätigt, Guy, 31.12.2026 |

Der Vergleich mit den Vorgaben der Hersteller bleibt reine Logik ohne KI. Eine Analyse ist nie ein Befund, ändert keinen und zählt in keiner Übersicht mit.

Das Konzept vom 26.12.2026, Abschnitt 21, bleibt für KI-Hinweise gültig: Bei Ereignissen ohne geprüfte Regel gehen weiterhin nur Quelle und ID an die KI.

## Varianten

| Variante | Vorteil | Nachteil | Entscheid |
|---|---|---|---|
| Feste Angaben aus der Auswertung, Namen ersetzt | Jedes Wort ist vor dem Senden sichtbar, die KI kann Angaben belegen | Die KI sieht nur, was die App auswählt | empfohlen |
| Alle gelesenen Daten eines Workers senden | Die KI könnte Unerwartetes finden | Niemand kann prüfen, was das Haus verlässt | verworfen |
| Die KI fragt selbst nach Daten | Weniger auf einmal, gezielter | Vor jeder Rückfrage bräuchte es eine Freigabe | verworfen |

## Bilder

In `docs/mockups/app/`, alle Daten und Antworten erfunden:

1. `ki-analyse-1-im-befund.png`: unter der Auswertung der App, mit «KI-Analyse vorbereiten»
2. `ki-analyse-2-vor-dem-senden.png`: ersetzte Namen und der genaue Inhalt
3. `ki-analyse-3-ergebnis.png`: Ursachen mit Dafür, Dagegen und Prüfen
4. `ki-analyse-4-nachfragen.png`: Nachfragen, auch mit Vorschau
5. `ki-analyse-5-zustimmung.png`: Zustimmung und Liste der Übertragungen unter «Verwalten»

## Was übertragen wird

Nummerierte Sätze, die die App aus festen Vorlagen bildet. Eingesetzt werden nur Zahlen, Zeitpunkte, Versionen, Codes und geprüfte Namen. Höchstens 40 Sätze.

- Titel des Befunds, Quelle und ID, Anzahl, betroffene Systeme, erster und letzter Zeitpunkt
- Programm, Modul, Versionen, Codes und Stoppcodes
- Zeitpunkte je System, höchstens die letzten 20, wie sie der Sammler liest
- Vergleich der Worker, bei Outlook mit Add-ins und Installationsdatum
- Muster in den Zeitpunkten und Bezüge zu anderen Befunden
- Andere Ereignisse mit geprüfter Regel, die mindestens zweimal höchstens 10 Minuten vor diesem Ereignis auf demselben System auftraten («Erfahrungswert fleXunite»)
- Wie weit die Protokolle zurückreichen

Nie dabei: Namen von Kunde, Benutzern, Servern und Domäne, IP-Adressen, Pfade, Texte aus Meldungen, Notizen des Beraters. Von Benutzern geht nur die Anzahl mit.

## Namen

| Name | Was die App tut |
|---|---|
| Server und Worker | Immer ersetzt: «Worker 1», «Server 1» |
| Enthält den Namen des Kunden oder eines Systems | Immer ersetzt, lässt sich nicht freigeben |
| Steht vollständig in einer mitgelieferten Liste (Windows, Office, Citrix, `listen/programme.yaml`, Quellen der Regeln) | Bleibt. Übertragen wird die Schreibweise aus der Liste |
| Alles andere: Programme, Module, Add-ins, Dienste, Gruppenrichtlinien | Ersetzt: «Programm A», «Dienst A». Einzeln freigebbar, ausser bei Gruppenrichtlinien |

- Grundlage ist die Prüfung, die heute schon für Quellen gilt (`Ki/Quellenpruefung.cs`). Ein Anfang wie «Microsoft-» genügt nicht als Beweis, dass ein Name bekannt ist.
- Eine Freigabe gilt nur für diese eine Analyse.
- Die Zuordnung bleibt auf dem Gerät. In der Antwort setzt die App die echten Namen wieder ein.
- Der Dienst bildet die Sätze beim Senden selbst neu. Die Oberfläche schickt nur, welche Namen freigegeben sind, dazu eine Prüfsumme der Vorschau. Passt sie nicht, wird nichts übertragen und die Vorschau erscheint neu.

**Nachfragen** sind freier Text, höchstens 1000 Zeichen. Alle Namen aus der Akte ersetzt die App, auch unbekannte Programme, die im Befund nicht vorkommen. Die Domäne und Wörter aus dem Kundennamen werden zu «[entfernt]». Andere Namen, zum Beispiel von Personen, erkennt sie nicht sicher. Deshalb zeigt sie die Vorschau und sendet erst, wenn der Berater das Häkchen setzt.

## Antwort

- Zuoberst ein Satz als Zusammenfassung.
- Höchstens 3 Ursachen, die wahrscheinlichste zuerst. Keine Prozentzahlen, sie täuschen eine Genauigkeit vor.
- Jede Ursache hat Dafür, Dagegen, Prüfen und was das Ergebnis bedeutet. «Dafür» und «Dagegen» nennen die Nummern der Angaben. Ein Klick zeigt die Angabe.
- Nennt die KI eine Nummer, die es nicht gibt, lässt die App sie weg. Bleibt keine übrig, steht dort «ohne Beleg in den Angaben».
- Schritte zum Prüfen dürfen nichts dauerhaft ändern. Ein Add-in auf einem Worker abzuschalten ist erlaubt, wenn der Schritt sagt, wo. Fertige Befehle und Links gibt die KI nicht aus. Hält sie sich nicht daran, entfernt die App sie, ebenso Angaben zur Sicherheit in Prozent. Zu lange Texte kürzt sie.
- Reichen die Angaben nicht, sagt die KI das und nennt, was fehlt.
- Immer sichtbar: «KI-Vermutung, nicht geprüft», Modell und Zeitpunkt.
- Unbrauchbar, abgelehnt oder abgeschnitten: Die App zeigt den Grund und speichert keine Analyse. Das gilt auch, wenn die Akte während der Anfrage abgeschlossen wurde.
- Läuft eine Anfrage noch, steht das beim Befund, auch nach dem Neuladen.

Höchstens 10 Nachfragen pro Analyse. Jede überträgt die Angaben, die bisherigen Antworten und Fragen erneut, mit Ersatznamen.

## Zustimmung und Datenschutz

- Ausgeschaltet, bis der Berater im Reiter «KI» oder im Befund (bis zum Konzept vom 31.12.2026 zum Reiter «KI»: unter «Verwalten») bestätigt, dass der Kunde der KI-Analyse zugestimmt hat. Er kann das jederzeit widerrufen. Gespeicherte Analysen bleiben, neue Übertragungen sind gesperrt. Das Datum der Zustimmung ist gespeichert und sichtbar.
- Der Text zur Zustimmung nennt, was übertragen wird und wo es liegt. Laut Anthropic, gelesen am 31.12.2026:
  - Claude Opus 5.6 verlangt, dass Anfragen und Antworten 30 Tage gespeichert werden, bei Verdacht auf Missbrauch bis zu 2 Jahre
  - Gespeichert wird in den USA, einen anderen Ort gibt es nicht. Gerechnet wird ohne Angabe weltweit
  - Für das Training braucht es eine ausdrückliche Erlaubnis
- **Folge für heute:** Für KI-Hinweise nutzt die App dasselbe Modell. Ihr Text zur Zustimmung bekommt denselben Satz.
- «Was bisher übertragen wurde» im Reiter «KI» zeigt jede Übertragung mit Zeitpunkt und genauem Inhalt, auch gescheiterte. Aufgezeichnet wird ab dieser Version. Frühere KI-Hinweise stehen dort nur, wenn sie noch gespeichert sind.
- Wird eine Analyse gelöscht, bleibt der Eintrag in dieser Liste. Mit dem Kunden wird alles gelöscht.

## Speichern, Berichte, Weitergabe

- Eine Analyse pro Befund. «Neu analysieren» ersetzt sie nach einer Rückfrage samt Nachfragen.
- Nach einem neuen Import bleibt sie stehen, mit dem Hinweis «Beruht auf Daten vom …». Wird ein Import entfernt, auf dem sie beruht, wird sie gelöscht. Das gilt auch für den Inhalt in der Liste der Übertragungen, Zeitpunkt und Funktion bleiben.
- In den vollen Bericht kommt sie erst mit «In den Bericht übernehmen», beim Befund und als KI-Vermutung gekennzeichnet, mit den genannten Angaben, ohne Nachfragen. Weicht der Befund nicht mehr ab, fehlt sie dort, und die App weist darauf hin. In «Eine Seite» und in der Präsentation erscheint sie nie.
- In einer abgeschlossenen Akte ist sie sichtbar, aber nicht änderbar.
- Beim Weitergeben einer Akte gehen Analysen, Zuordnung der Namen und Liste mit. Die Datei ist verschlüsselt. Der Schlüssel für den KI-Dienst geht nie mit.
- Der Demo-Modus zeigt ein erfundenes Beispiel, Senden ist gesperrt.

## Technik

- Neue Bausteine: Angaben bilden (reine Logik), Namen ersetzen und zurücksetzen (reine Logik), Ablage, Dienst. Schlüssel, Warteschlange und feste Adresse sind vorhanden.
- Antwort in einem festen Schema wie heute. Nur eine vollständig beendete Antwort zählt, auch `schema_enforcement_failed` gilt als unbrauchbar.
- Nachfragen schicken frühere Antworten als Text mit. Die Denkblöcke des Modells speichert und sendet die App nicht.
- Lehnt eine Schutzprüfung von Anthropic die Anfrage ab, antwortet wie heute ein Ersatzmodell. Die App nennt das Modell, das geantwortet hat.
- Frist 3 Minuten statt 60 Sekunden, der Text sagt, dass es dauern kann (Annahme).
- Kosten: rund 5 bis 12 US-Cent pro Analyse oder Nachfrage (eigene Schätzung aus 4 US-Dollar pro Million Token hinein und 20 heraus, nicht gemessen).

## Prüfen

- Automatische Tests ohne Internet: Jeder Name aus einer erfundenen Akte fehlt im gesendeten Text, auch in Nachfragen mit anderer Schreibweise. Dazu Freigabe, Prüfsumme, falsche Nummern, abgelehnte Antworten, Zustimmung und Widerruf.
- Vor der Freigabe der Version: Guy lässt fünf erfundene Fälle mit bekannter Ursache analysieren, zum Beispiel Add-in, Speicher, Treiber, Netz beim Start und ein Fall ohne erkennbare Ursache. Erwartet: Die Ursache steht in vier Fällen unter den ersten zwei, und im letzten sagt die KI, dass die Angaben nicht reichen (Annahme). Kommt in `docs/ABNAHME.md`.

## Reihenfolge

Gebaut wird nach einem freigegebenen Plan und erst, wenn PR 43 (neue Kundenakte) in main ist.

## Offene Punkte

- Wie gut die Antworten mit echten Daten sind. Zeigt erst der Test
- Ob die Kunden der Speicherung in den USA zustimmen. Das klärt der Berater vor dem Einschalten je Kunde
- Ob die Schutzprüfung von Anthropic Befunde zu Schadsoftware ablehnt. Zeigt der Test

## Quellen

- [Anthropic, Speicherung bei Claude Opus 5.6](https://support.claude.com/en/articles/15425996-data-retention-practices-for-covered-models)
- [Anthropic, API und Speicherung](https://platform.claude.com/docs/en/manage-claude/api-and-data-retention)
- [Anthropic, Ort der Daten](https://platform.claude.com/docs/en/manage-claude/data-residency)
