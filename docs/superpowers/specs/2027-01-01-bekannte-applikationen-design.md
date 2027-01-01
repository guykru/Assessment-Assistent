# Bekannte Applikationen: Konzept

Stand: 01.01.2027, von Guy freigegeben am 01.01.2027. Baut auf `2026-12-29-programme-sicherheit-design.md` auf.

## 1. Zweck

Guy will (bestätigt, 01.01.2027):

- alle erkannten Applikationen in der App unter «Bekannte Applikationen» führen, auch neu erkannte
- sie auf bekannte Sicherheitslücken prüfen, mit einer eigenen, lokal aktualisierten Datenbank
- diese lokal mit den Applikationen jedes Kunden vergleichen
- Warnungen pro Kunde, darin gegliedert nach Applikation
- Schritt für Schritt aufbauen
- Programmnamen dürfen ins Internet, aber nicht in Verbindung zum Kunden

Zugesagt (bestätigt): Was keine verlässliche Quelle hat, heisst «nicht prüfbar», nie sicher. Eigenentwicklungen mit Firmennamen werden nicht im Internet abgefragt.

## 2. Heutiger Stand, im Code geprüft

- Der Sammler liest auf Workern und Servern alle für den Computer installierten Programme mit Name, Version und Hersteller. **Er bleibt unverändert**, vorhandene Akten genügen
- Die App prüft 20 Produkte gegen eine Liste, die GitHub täglich baut. 4 davon sind nur ein Hinweis. Alle übrigen Programme stehen als Text unter «Nicht geprüft»
- Eine Übersicht über alle Kunden gibt es nicht
- Nennt die Liste ein Produkt, das die App nicht kennt, lehnt die App die ganze Liste ab. Das verhindert heute jede Erweiterung ohne neue App

## 3. Was sich automatisch prüfen lässt, gemessen

Lauf bei GitHub, 01.01.2027: Paketverzeichnis winget (19 543 Pakete) gegen CVE-Verzeichnis (162 722 Einträge ab 2025).

| | Anzahl |
|---|---|
| winget-Pakete, die sich über den Namen zuordnen lassen | 1029, viele davon Sprachfassungen desselben Programms |
| Stichprobe üblicher Firmenprogramme | 111 |
| davon zugeordnet | 54 |
| davon mit durchwegs lesbaren Versionen | 33 |
| davon zusätzlich durchwegs vom Hersteller selbst gemeldet | 14 |
| ohne Treffer | 43, zum Teil nur wegen anderer Schreibweise des Namens |
| Kennung in winget nicht gefunden | 14 |

Folgerung: Eine vollautomatische Prüfung aller Programme ist nicht verlässlich. Zuordnung allein über den Namen gäbe falsche Warnungen und falsche Entwarnungen. Deshalb Stufen. Beispiele, die gut passen: Visual Studio Code, PowerShell, OpenOffice, Remote Desktop Manager, Dell Command Update, Lenovo System Update.

## 4. Stufen

Jede Stufe ist für sich brauchbar und bekommt einen eigenen Plan und Pull Request.

1. **Aufnehmen und warnen.** Alle erkannten Applikationen kommen in die lokale Datenbank. Neue Seite «Bekannte Applikationen» mit Warnungen pro Kunde und allen Applikationen. Geprüft werden die heutigen Produkte, alles andere ist sichtbar «nicht prüfbar»
2. **Mehr Programme prüfen.** Die tägliche Liste wächst um Produkte, deren Hersteller selbst und lesbar meldet. Reihenfolge nach Verbreitung und Risiko, jede Zuordnung an echten Einträgen geprüft. Neue Produkte kommen mit der Liste, ohne neue App. Ziel der ersten Runde: rund 15 bis 20 weitere (Annahme)
3. **Meldungen Dritter und eigene Zuordnung.** Meldungen von Sicherheitsforschern erscheinen als «möglicher Treffer, bitte prüfen», nie als Befund. Sie ordnen eine unbekannte Applikation selbst einem Produkt zu, die App merkt es sich auf dem Gerät

Umfang von Stufe 2 und 3: offen, wird nach den Erfahrungen mit Stufe 1 festgelegt.

## 5. Stufe 1 im Einzelnen

Mockups: `docs/mockups/app/applikationen-1-warnungen.png` bis `applikationen-4-nach-dem-import.png`

**Datenbank.** Eigene Tabelle in der lokalen Datenbank der App: Name, Hersteller, bekannt seit. Kein Kunde, kein System, keine Version. Updates mit KB-Nummer zählen nicht als Applikation. Versionsnummer und Angaben wie «(x64)» fallen aus dem Namen weg, damit dieselbe Applikation nur einmal erscheint. Im Zweifel bleiben zwei Einträge stehen.

**Aufnehmen.** Nach jedem Import, auch beim Einlesen einer weitergegebenen Akte und bei einer Kontrolle. Beim ersten Start nach dem Update kommen die Applikationen aller vorhandenen Akten dazu. Nach dem Import nennt die App die neuen.

**Seite «Bekannte Applikationen», Warnungen.** Je Kunde eine Karte, darin je Applikation eine Zeile: installiert, behoben ab, Lücken, Systeme, Schwere. Verglichen wird mit der aktuellen Liste, auch wenn die Akte noch nicht neu bewertet ist. Lücken, die erst nach dem Lesen bekannt wurden, zählen hier mit und sind so bezeichnet: Der Kunde kann inzwischen aktualisiert haben. Abgeschlossene Akten fehlen. Kunden ohne Warnung stehen darunter mit der Zahl ihrer nicht prüfbaren Applikationen.

**Seite «Bekannte Applikationen», alle.** Filter, Suche, Ergebnis der Prüfbarkeit mit Grund, bekannt seit, Anzahl Kunden. Die Anzahl rechnet die App beim Öffnen aus den Akten, sie speichert sie nicht. «neu» steht 7 Tage lang.

**Akte, Seite «Programme».** «Nicht geprüft» und «Neuere Version vorhanden» gehen in einer Karte «Alle Applikationen dieses Kunden» auf, je Applikation eine Zeile. Die Karte «Bekannte Sicherheitslücken» und die Befunde bleiben. Ihr Stand ist wie bisher die letzte Bewertung.

**Bericht.** Unverändert. Das Häkchen der neuen Karte gilt für beide bisherigen Teile.

**Liste.** Unbekannte Produkte in der Liste überspringt die App künftig, statt die Liste abzulehnen. Das ebnet Stufe 2.

**Regelwerk.** Keine neue Regel, keine neuen Werte des Sammlers. Befunde entstehen wie bisher nur aus der Bewertung. Anleitungen bleiben gültig.

## 6. Datenschutz

- Keine Applikation verlässt das Gerät. Die App lädt weiterhin auf Klick die ganze Liste. Programmnamen gehen damit gar nicht ins Internet, strenger als von Guy verlangt
- Die Datenbank nennt keinen Kunden. Ein Programmname kann aber selbst einen Firmennamen enthalten. Darum gilt: **Kommt eine Applikation in keiner Akte mehr vor, verschwindet sie aus der Datenbank**, auch nach dem Löschen eines Kunden oder dem Entfernen eines Imports
- Eine weitergegebene Akte enthält die Datenbank nicht
- Im Repository, in Tests und Bildern stehen nur erfundene Applikationen

## 7. Geprüfte Wege

| Weg | Dafür | Dagegen |
|---|---|---|
| **Lokale Datenbank, öffentliche Liste wächst (gewählt)** | Kein Name verlässt das Gerät, Vergleich auch ohne Internet, jede Zuordnung geprüft | Deckung wächst schrittweise |
| App fragt je Programm eine Datenbank im Internet | Sofort mehr Treffer | Anfragen von einem Gerät ergeben zusammen das Profil eines Kunden, Namen mit Firmennamen gingen hinaus, falsche Treffer |
| Ganzes CVE-Verzeichnis ins Gerät laden, nur über den Namen zuordnen | Viele Applikationen auf einen Schlag | Nach der Messung nur ein kleiner Teil verlässlich, falsche Warnungen und Entwarnungen |

Zur Ablage: eine eigene Datei statt einer eigenen Tabelle brächte mehr Trennung, aber Löschen und Import wären nicht mehr in einem Schritt möglich. Die Tabelle hat keinen Bezug zu einer Akte.

## 8. Offen

- Namen echter Applikationen sind vielfältiger als die erfundenen. Ob das Zusammenfassen passt, prüft Guy an einer echten Akte (Zeile in `docs/ABNAHME.md`), ohne Namen in den Chat zu geben
- Auswahl der Produkte für Stufe 2
- Programme, die nur im Profil eines Benutzers installiert sind, liest der Sammler nicht
