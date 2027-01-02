# Assessment-Assistent

Assessment-Werkzeug von fleXunite für Citrix- und Microsoft-Umgebungen. Es besteht aus zwei Teilen:

- Der **Sammler** liest beim Kunden Einstellungen und Ereignisse aus. Er ändert nichts und schreibt ein ZIP. Auf Wunsch läuft er nach Zeitplan.
- Die **App** vergleicht das ZIP auf dem Gerät des Beraters mit den Vorgaben der Hersteller. Daraus entstehen Befunde, Aufgaben und Berichte.

![Übersicht der App mit vier Kunden, geordnet nach Stand](docs/bilder/readme/app-start.png)

*Alle Bilder stammen aus dem Demo-Modus. Firmen, Systeme und Zahlen sind erfunden.*

**Inhalt:** [Ablauf](#so-läuft-ein-assessment) · [Installieren](#installieren) · [Sammler](#der-sammler) · [App](#die-app) · [Daten und Internet](#daten-und-internet) · [Entwickeln](#entwickeln)

## So läuft ein Assessment

1. **Sammler bereitstellen:** In der App unter «Sammler» das Paket herunterladen und dem Kunden geben, die Prüfsumme auf einem anderen Weg.
2. **Lesen:** Der Kunde startet den Sammler, prüft die Liste und bestätigt. Danach gibt er das ZIP von Hand weiter.
3. **Importieren und bewerten:** In der App «ZIP importieren». Der Vergleich ist reine Logik ohne KI, jede Regel nennt ihre Quelle.
4. **Befunde wählen:** Die wichtigsten Befunde für das Gespräch bestimmen, begründete Abweichungen akzeptieren.
5. **Zeigen und abgeben:** Präsentation am Bildschirm, «Eine Seite» für das erste Gespräch, «Voller Bericht» mit allen Quellen.

## Installieren

Fertige Pakete gibt es mit der ersten Version unter [Releases](https://github.com/guykru/Assessment-Assistent/releases). Sie sind noch ohne Zertifikat, deshalb warnt das System beim ersten Start. Was bis dahin fehlt, steht in [docs/ABNAHME.md](docs/ABNAHME.md).

| System | So geht es |
|---|---|
| Windows | Die Datei `.msi` öffnen, Administratorrechte sind nicht nötig. Bei der Warnung «Weitere Informationen» und «Trotzdem ausführen» wählen. Danach steht die App im Startmenü |
| Mac | Das ZIP öffnen (`mac-arm64` für Apple-Chip, `mac-x64` für Intel) und die App in den Ordner «Programme» ziehen. Nach dem ersten Öffnen und der Warnung: Systemeinstellungen, «Datenschutz & Sicherheit», «Dennoch öffnen» ([Anleitung von Apple](https://support.apple.com/de-ch/102445)) |
| Docker | Siehe [docker/LIESMICH.md](docker/LIESMICH.md) |

Die App läuft im Hintergrund und öffnet sich im Browser unter `http://127.0.0.1:5090`. Sie ist nur vom eigenen Gerät aus erreichbar.

- **Ausprobieren:** Einstellungen, «Demo-Modus einschalten». Zeigt vier erfundene Kunden und das Assessment von einem davon aus dem Vorjahr, die echten Akten bleiben unberührt
- **Beenden:** «App beenden» unten in der Seitenleiste
- **Updates:** Einstellungen, «Updates». Sie kommen auf Klick von GitHub. Einrichtung für uns und Hinweis für den Mac: [docs/UPDATES.md](docs/UPDATES.md)
- **Akten:** `akten.db` im Ordner `AssessmentAssistent`, unter Windows in `%LOCALAPPDATA%`, auf dem Mac in `~/Library/Application Support`. Sie bleiben, auch wenn die App entfernt wird
- **Startet die App nicht:** Der Grund steht in `app.log` im Ordner mit den Akten

## Der Sammler

Der Sammler ist ein lesbares PowerShell-Skript für Windows PowerShell 5.1. Er **ändert nichts, installiert nichts und überträgt keine gesammelten Daten**. Er zeigt zuerst, was er lesen wird, und beginnt erst nach der Bestätigung.

Einzige Ausnahme: Auf Klick legt er auf dem Verwaltungsserver seine eigene geplante Aufgabe an, ändert, startet oder entfernt sie. Damit liest er an gewählten Wochentagen zu einer festen Uhrzeit von selbst. Ab Werk ist das aus. Was der Kunde dafür vorbereitet, steht in `LIESMICH.txt` unter «Nach Zeitplan lesen».

Das Paket stellt die App bereit, mit Prüfsumme und Anleitung für den Kunden:

![Seite «Sammler bereitstellen» mit Paket und Prüfsumme](docs/bilder/readme/app-sammler.png)

### Starten

1. Das ZIP ganz entpacken, zum Beispiel nach `C:\Temp\Sammler`.
2. Die Prüfsumme vergleichen: `Get-FileHash .\Sammler.ps1`
3. `Sammler-starten.cmd` doppelklicken. Mit «Als Administrator ausführen» werden auch die Ausschlüsse von Defender und die Version von Teams lesbar.
4. Modus wählen, Liste prüfen, «Lesen starten».

![Fenster des Sammlers vor dem Start: was gelesen wird und mit welchen Befehlen](docs/bilder/readme/sammler-start.png)

Ohne Fenster geht es im Textmodus, zum Beispiel:

```
Sammler-starten.cmd -Textmodus -Modus Worker -Tage 14
Sammler-starten.cmd -Textmodus -Modus Verwaltungsserver -Systeme ctx-w001,files01
```

Alle Angaben und Voraussetzungen stehen in [sammler/LIESMICH.txt](sammler/LIESMICH.txt), das Signieren in [sammler/SIGNIEREN.txt](sammler/SIGNIEREN.txt).

### Drei Modi

| Modus | Wo | Was er liest | Nötig ist |
|---|---|---|---|
| Citrix-Worker | Auf einem Worker | Defender, FSLogix, Versionen und Programme, Zustand, Absicherung, Zertifikate, Teams und Edge, Dienste und Autostart, Dauer der Gruppenrichtlinien, Verbindungen, Ereignisse der letzten 1 bis 30 Tage | Für einzelne Werte Administratorrechte |
| Verwaltungsserver | Auf einem Server mit der Gruppenrichtlinienverwaltung | Je nach Wahl: andere Server und Worker, Active Directory, Gruppenrichtlinien, Citrix (Anmeldedauer, Auslastung, gescheiterte Verbindungen), Zahlen zu FSLogix-Containern | Leserolle in Citrix, Leserecht auf die Freigabe der Container. Für andere Systeme WinRM und Administratorrechte dort |
| Entra ID | Auf einem Gerät mit Internet | Sicherheitsstandards, bedingter Zugriff, Anmeldeverfahren, Rechte und Administratoren. Freiwillig: Geheimnisse und Zertifikate von Anwendungen | Modul `Microsoft.Graph.Authentication`, Rolle «Globaler Leser», einmalige Zustimmung |

- **Zentral lesen:** Der Verwaltungsserver liest bis zu 500 andere Systeme in einem Lauf. Er schlägt sie aus Active Directory und vom Delivery Controller vor, gewählt ist zuerst nichts. Fehlende Systeme lassen sich einzeln nachholen
- **Vorab prüfen:** Zeigt vor dem Lesen, welche Systeme antworten und wo ein Recht fehlt. Schreibt keine Datei
- **Zustand:** Freier Platz, ausstehender Neustart, Uhrzeit und Auslagerungsdatei, auch von gewöhnlichen Servern
- **Verbindungen:** Jeder Worker misst, wie schnell er Delivery Controller, Domänencontroller und Profilfreigabe erreicht. Er baut dafür kurze Verbindungen auf, sendet darüber nichts und meldet sich nirgends an. Eine Überwachung im Netz kann das melden
- **Kontrolle nach dem Beheben:** Liegt ein Auftrag der App neben dem Sammler, liest er nur die Systeme und Bereiche, die noch zu prüfen sind. Der Kunde sieht den Auftrag vorher und bestätigt ihn
- **Delivery Controller:** Bietet er HTTPS an, braucht es seinen vollen Namen und ein Zertifikat, dem der Verwaltungsserver vertraut
- **Dieser Server:** Der Verwaltungsserver selbst wird nur mit dem Häkchen «Dieser Server» gelesen
- **Active Directory:** Gelesen wird die Domäne des Kontos, das den Sammler startet. Mehrere Domänen: je Domäne einmal starten. Der Kunde kann den Punkt abwählen
- **Entra ID:** Die Zustimmung bleibt im Mandanten, bis der Kunde sie entfernt. Noch nie an einem echten Mandanten gelaufen

### Vom Verwaltungsserver aus lesen

Zuerst die Systeme wählen. Bis dahin sind nur Computernamen und Betriebssysteme gelesen:

![Auswahl der Worker und Server mit Hinweisen zu einzelnen Systemen](docs/bilder/readme/sammler-auswahl.png)

«Vorab prüfen» zeigt, wo das Lesen scheitern würde und was zu tun ist:

![Vorab-Prüfung mit zwei offenen Punkten](docs/bilder/readme/sammler-vorab.png)

Während des Lesens steht je System der Stand. Ein Abbruch ist jederzeit möglich, dann entsteht kein ZIP:

![Stand je System während des Lesens](docs/bilder/readme/sammler-liest.png)

Am Schluss steht, was fehlt und warum. «Fehlende Systeme nochmals lesen» holt es nach:

![Abschluss mit zwei fehlenden Angaben](docs/bilder/readme/sammler-fertig.png)

### Was der Kunde weitergibt

Im Ordner des Sammlers entstehen zwei Dateien:

- `<System>_<Datum>.zip` mit Servernamen und Einstellungen. Mit Active Directory und Entra ID enthält es auch die Namen betroffener Konten
- `Testbericht_<Datum>.txt` mit dem Ablauf, ohne Namen und Werte. Er hilft, wenn etwas fehlt

Aus Ereignissen kommen keine Benutzernamen, Texte und Dokumentnamen ins ZIP. Kennwörter und private Schlüssel nimmt der Sammler nicht mit. Ausschlüsse von Defender und Pfade in Einstellungen stehen so im ZIP, wie sie eingestellt sind, und können einen Namen enthalten. Der Kunde sollte das ZIP deshalb vor der Weitergabe durchsehen.

### Welche Version es braucht

Die Versionen von App und Sammler stehen in der Seitenleiste der App, die des Sammlers auch in seinem Fenster. Die App liest auch ZIP älterer Sammler. Dann fehlen einzelne Angaben:

| Sammler ab | Neu dabei |
|---|---|
| 1.9 | Einzelheiten zu Ereignissen |
| 1.10 | Ereignisse von gewöhnlichen Servern |
| 1.11 | Datei und Ladezeit der Outlook-Add-ins mit Office auf Deutsch |
| 1.12 | Herkunft der Werte von Defender und FSLogix |
| 1.13 | Bezug zu Gruppenrichtlinien, nicht übernommene Einstellungen |
| 1.16 | Zustand der Systeme: freier Platz, ausstehender Neustart, Uhrzeit, Auslagerungsdatei |
| 1.17 | Vorab-Prüfung, auf welchen Systemen eine Gruppenrichtlinie wirkt |
| 1.18 | Verbindungen der Worker zu Delivery Controllern, Domänencontroller und Profilfreigabe |
| 1.19 | Kontrolle nach dem Beheben: liest mit einem Auftrag der App nur die Systeme und Bereiche, die noch zu prüfen sind |
| 1.20 | Erkennt ein Abbild auch, wenn es erst am Vorabend erneuert wurde. Misst keinen DFS-Namensraum der Domäne mehr. Lehnt einen Auftrag mit unbekannten Angaben ganz ab |
| 1.21 | Liest den Citrix Monitor Service über HTTP, wenn der Controller ihn über HTTPS nicht anbietet. Schreibt kein ZIP, wenn kein System gelesen ist |
| 1.22 | Absicherung von Windows: SMB, NTLM, Firewall, LAPS, dazu LDAP und Druckdienst auf Domänencontrollern. In Entra ID die Stärke der Anmeldung und, mit einem freiwilligen Recht, Geheimnisse und Zertifikate von Anwendungen |
| 1.23 | Gescheiterte Citrix-Verbindungen der letzten 30 Tage je Bereitstellungsgruppe und Ursache, ohne Benutzer |
| 1.24 | Ein verweigerter Zugriff gilt auch beim direkten Start am Prompt als Lücke. Angaben von Citrix, die er nicht versteht, fehlen nicht mehr still |
| 1.25 | Liest auf Wunsch nach Zeitplan, mit einer eigenen Aufgabe auf dem Verwaltungsserver. Am ZIP ändert sich nichts |
| 1.26 | Der geplante Lauf prüft vorher, ob sein Ordner noch geschützt ist. Liest er gar nichts, gilt er als gescheitert, fehlt nur ein Teil, steht es im Fenster. «Zeitplan ändern» behält Worker und geänderte Angaben |
| 1.27 | Bittet auch beim Lesen von Active Directory, vorher das Sicherheitsteam zu informieren. Was er liest, bleibt gleich |
| 1.28 | Datumswerte stimmen auch, wenn Windows mit einem anderen Kalender rechnet. Der geplante Lauf nennt Systeme mit Lücken. Worker bleiben beim Neustart als Administrator Worker |
| 1.29 | Ereignisse mit Anzahl pro Stunde. So zählt die App mehrere Abende zusammen, ohne etwas doppelt zu zählen |

## Die App

### Kundenakte

«Überblick» sagt in einem Satz, wie es steht, was zuerst zu tun ist und was noch fehlt. «Nächster Schritt» führt mit einem Klick weiter, vom Import bis zum Abschluss.

![Überblick einer Kundenakte mit Fazit und den drei wichtigsten Aufgaben](docs/bilder/readme/app-ueberblick.png)

| Reiter | Inhalt |
|---|---|
| Überblick | Fazit, nächster Schritt, wichtigste Aufgaben, Stand je Bereich, Vergleich mit einem früheren Assessment |
| Befunde | Offene nach Aufgabe oder einzeln, dazu akzeptierte, erfüllte, nicht prüfbare und nicht gelesene. Suche und Filter nach Schwere, Bereich und System |
| Systeme | Was gelesen ist und Verbindungen der Worker. Eine zweite Zeile führt zu Programmen, Ereignissen, Umgebung und Betrieb |
| KI | Schlüssel, Zustimmungen, was sich analysieren oder erklären lässt, bisherige Übertragungen |
| Bericht | Auswahl für das Gespräch, Präsentation, Berichte, Akte abschliessen |
| Verwalten | Umbenennen, Importe, Akte weitergeben, Löschen |

Akten aus früheren Versionen zeigen die Werte in Worten erst nach «Neu bewerten».

### Vergleich mit dem letzten Assessment

Der Überblick zeigt, was seit einer früheren Akte desselben Kunden behoben, neu oder unverändert ist. Ein Klick führt zur Liste mit der Anzahl betroffener Systeme damals und heute. «Behoben» steht nur da, wenn die Regel heute sicher erfüllt ist. Was sich nicht vergleichen lässt, steht mit dem Grund für sich: Die Regel gab es noch nicht, sie prüft heute anders, oder die betroffenen Systeme sind nicht beide Male gelesen.

![Vergleich mit einem früheren Assessment: neu, behoben und unverändert](docs/bilder/readme/app-vergleich.png)

Dafür braucht jedes Assessment eine eigene Akte, zum Beispiel «Muster AG 2026» und «Muster AG 2027». Ein neues ZIP in derselben Akte ersetzt den alten Stand. Passt der Name, schlägt die App die neuste frühere Akte vor, sonst wählen Sie selbst. Der Vergleich ändert keine Akte und steht nicht im Bericht.

### Befunde und Aufgaben

Befunde, die sich in einem Arbeitsgang beheben lassen, fasst die App zu Aufgaben zusammen. Die Liste ist nach Schwere, Aufwand und Anzahl Systeme sortiert. Jeder Befund zählt genau einmal, und überall gilt dieselbe Zählung. Bewusst Akzeptiertes ist nicht mehr offen. Ändert sich sein Wert oder sind später mehr Systeme betroffen, meldet die App es wieder.

![Befunde nach Aufgaben mit den nächsten Schritten](docs/bilder/readme/app-aufgaben.png)

«Massnahmenplan (Excel)» liefert alle Aufgaben als `.xlsx`, mit leeren Feldern für Verantwortliche, Termin, Stand und Bemerkung. Ein zweites Blatt nennt jeden Befund mit Wert, Vorgabe und Quelle, mit einem früheren Assessment auch, ob er neu ist. Die Datei nennt Server, aber keine Konten.

Ein Befund zeigt den gelesenen Wert, die Vorgabe mit Quelle, den Vergleich der Systeme und genaue Schritte mit Prüfbefehl und Risiko. Bei Defender und FSLogix steht auch, woher der Wert kommt: Richtlinie, Intune oder lokal. Den Namen der Gruppenrichtlinie nennt die App mit einem ZIP des Verwaltungsservers. Ab Sammler 1.17 steht dabei, auf welchen Systemen sie wirkt.

Bisher gibt es 168 Regeln: 2 zu gescheiterten Citrix-Verbindungen, 52 zu Ereignissen (29 für Worker, 23 für gewöhnliche Server), 55 zu Defender, FSLogix und Versionen, 5 zum Zustand der Systeme, 6 zu den Verbindungen der Worker, 11 zur Absicherung von Windows und Domänencontrollern, 15 zu Active Directory und 22 zu Entra ID. Mehr dazu in [regeln/LIESMICH.md](regeln/LIESMICH.md). Die App bewertet, was gelesen ist: Worker, Server, Active Directory oder Entra ID, auch einzeln. Was fehlt, steht als «nicht gelesen» da.

### Ereignisse

Zu Abstürzen, Neustarts, Diensten, VDA und Schadsoftware zeigt die App Zeitpunkte, betroffene Systeme, die Bedeutung des Codes laut Microsoft und die wahrscheinlich gemeinsame Ursache. Bei Abstürzen von Outlook nennt sie das wahrscheinlich beteiligte Add-in, nie als Beweis.

![Befund «Unerwarteter Neustart» mit wahrscheinlich beteiligter Ursache](docs/bilder/readme/app-ereignis.png)

**Muster:** Die App erkennt, ob ein Ereignis regelmässig, kurz nach dem Start, einmal je Benutzer oder kurz nach der Aktualisierung der Gruppenrichtlinien kommt, und zeigt es auf einem Zeitstrahl. Ein Muster ist eine Beobachtung, kein Beweis.

**Mehrere Abende:** Werden die Protokolle beim Kunden jede Nacht gelöscht, liest der Sammler jeden Abend nach Zeitplan. In der App alle ZIPs auf einmal wählen. Sie zählt die Ereignisse über 7, 14 oder 30 Tage zusammen, doppelt gelesene nur einmal, und zeigt die Anzahl pro Tag. Nicht gelesene Tage stehen als Lücke da, nie als null. Alles andere gilt vom neusten Abend. Ereignisse, die mehr als 30 Tage vor dem neusten Abend gelesen wurden, löscht die App aus der Akte.

![Ereignisse eines Kunden über 14 Abende mit der Anzahl pro Tag](docs/bilder/readme/app-verlauf.png)

### Anleitungen

Jeder Befund führt Schritt für Schritt zur Lösung: vorbereiten oder Ursache finden, beheben, prüfen, neu lesen. Bei Einstellungen wählt die App den Weg vor, über den der Wert kommt: Gruppenrichtlinie, Intune oder Image. Befehle lassen sich kopieren und sind als «liest nur» oder «ändert» gekennzeichnet. Die App führt keinen aus. Häkchen bleiben in der Akte, abgehakt heisst nicht behoben. Aufbau: [anleitungen/LIESMICH.md](anleitungen/LIESMICH.md)

![Anleitung zu einem Befund mit Schritten zum Abhaken](docs/bilder/readme/app-anleitung.png)

### Kontrolle nach dem Beheben

Sind die Schritte abgehakt, wartet der Befund auf die Kontrolle. Die App stellt dafür den Sammler mit einem Auftrag bereit. Er nennt nur Systeme, Bereiche und Tage, alle anderen Angaben in der Akte bleiben.

![Kontrolle mit dem Auftrag für den Sammler](docs/bilder/readme/app-kontrolle.png)

Der Sammler zeigt den Auftrag vor dem Start:

![Fenster des Sammlers mit den Systemen und Bereichen der Kontrolle](docs/bilder/readme/sammler-kontrolle.png)

Nach dem nächsten Import stehen «Vorher und nachher» je System im Befund. Die App sagt, ob er behoben ist, noch besteht oder ob es für eine Aussage zu früh ist. War etwas beim Lesen schon behoben, aber erst danach abgehakt, lässt sich das im Befund nachtragen.

### Systeme, Umgebung, Programme und Betrieb

«Systeme» zeigt je System, was gelesen ist, und die Verbindungen der Worker. Die Zeiten sind ein Moment, kein Verlauf.

![Verbindungen der Worker zu Delivery Controllern, Domänencontroller und Profilfreigabe](docs/bilder/readme/app-verbindungen.png)

Die zweite Zeile der Reiter führt zu den Ereignissen und zu drei weiteren Seiten. Jede Auswertung darauf lässt sich für den vollen Bericht abwählen.

- **Umgebung:** Support-Ende, Unterschiede zwischen den Workern, Zertifikate, Teams und Edge, möglicher Ballast. Termine und Kandidaten: [listen/LIESMICH.md](listen/LIESMICH.md)
- **Programme:** Bekannte Sicherheitslücken und alle Applikationen des Kunden mit Version, Systemen und Ergebnis. Zuerst unter Einstellungen die Sicherheitsliste laden, danach die Akte neu bewerten. Geprüft werden 16 Produkte, bei vier weiteren gibt es nur den Hinweis auf eine neuere Version. «Keine Lücke gefunden» heisst nicht, dass alles sicher ist

![Programme mit bekannten Sicherheitslücken](docs/bilder/readme/app-programme.png)

- **Betrieb:** Anmeldedauer nach Phasen, gescheiterte Verbindungen mit Ursache, Auslastung der Worker, FSLogix-Container. Die Daten liefert der Sammler im Modus «Verwaltungsserver»

![Betrieb mit Anmeldedauer nach Phasen und Zahlen zu den FSLogix-Containern](docs/bilder/readme/app-betrieb.png)

### Bekannte Applikationen

Jede Applikation, die der Sammler findet, nimmt die App beim Import von selbst auf. Der Menüpunkt zeigt zwei Ansichten:

- **Warnungen:** Pro Kunde die Applikationen mit bekannten Lücken, mit installierter und behobener Version. Sie gelten für heute, mit der geladenen Sicherheitsliste, auch ohne neue Bewertung. Ist diese Liste alt, steht es oben auf der Seite
- **Alle Applikationen:** Alles Gefundene aus allen Akten, mit der Anzahl Akten. Ohne verlässliche Quelle heisst es «nicht prüfbar», nie sicher

Der Vergleich läuft auf dem Gerät. Dafür gehen keine Namen von Applikationen ins Internet, und die Liste hält nicht fest, bei welchem Kunden etwas installiert ist. Kommt eine Applikation in keiner Akte mehr vor, verschwindet sie auch dort.

![Warnungen zu bekannten Lücken, pro Kunde und darin pro Applikation](docs/bilder/readme/app-applikationen.png)

### KI, nur auf Klick

Der Vergleich mit den Regeln kommt ohne KI aus. Auf Klick und nach Zustimmung des Kunden fragt die App Claude von Anthropic. Die Antwort ist immer als «KI-Vermutung, nicht geprüft» bezeichnet. Alles dazu steht an einem Ort im Reiter «KI».

![Reiter «KI» einer Kundenakte](docs/bilder/readme/app-ki.png)

- **KI-Hinweise:** Eine mögliche Ursache zu Ereignissen ohne geprüfte Regel. Übertragen werden nur Quelle und ID. Ein Hinweis kostet rund 3 US-Cent (eigene Schätzung)
- **KI-Analyse:** Mögliche Ursachen zu einem Befund über Ereignisse, Nachfragen sind möglich. Dafür braucht es eine eigene Zustimmung des Kunden, die der Berater im Reiter «KI» oder gleich im Befund bestätigt. Vor jeder Übertragung zeigt die App den genauen Inhalt. Namen von Servern und unbekannten Programmen sind ersetzt, einzelne Programmnamen kann der Berater freigeben. Nachfragen gehen als freier Text mit, ohne die Namen aus der Akte
- **Nachvollziehen:** «Was bisher übertragen wurde» im Reiter «KI» listet alles auf, was hinausging. In den vollen Bericht kommt eine Analyse erst, wenn der Berater sie übernimmt
- **Schlüssel:** Aus der [Konsole von Anthropic](https://platform.claude.com/settings/keys), einzutragen im Reiter «KI» oder in den Einstellungen. Er liegt verschlüsselt auf dem Gerät. Für Docker siehe [docker/LIESMICH.md](docker/LIESMICH.md)

![KI-Analyse zu einem Befund, als nicht geprüft gekennzeichnet](docs/bilder/readme/app-ki-analyse.png)

### Berichte und Präsentation

![Reiter «Bericht» mit Auswahl, Präsentation und den zwei Berichten](docs/bilder/readme/app-bericht.png)

«Eine Seite» ist für das erste Gespräch, «Voller Bericht» enthält alle Bereiche mit Quellen und Lücken. Beide gibt es als PDF und als Word. Sie entstehen auf Klick und bleiben nicht in der App.

| Eine Seite | Voller Bericht, Titelseite |
|---|---|
| ![Bericht «Eine Seite» mit drei Befunden](docs/bilder/readme/bericht-eine-seite.png) | ![Titelseite des vollen Berichts](docs/bilder/readme/bericht-voller-bericht.png) |

Die Präsentation öffnet ein eigenes Fenster ohne Menü und ohne Namen anderer Kunden, Server oder Konten.

![Präsentation der wichtigsten Befunde](docs/bilder/readme/app-praesentation.png)

- **Bildschirm teilen:** Nur das Fenster der Präsentation teilen, die App daneben zeigt alle Kundennamen
- **Begründungen:** Die Begründungen zu akzeptierten Abweichungen sieht der Kunde wörtlich
- **Vertraulich:** Der volle Bericht nennt auffällige Konten und Server mit offenen Lücken. Ihn nur verschlüsselt weitergeben. «Eine Seite» nennt keine Konten

### Akte weitergeben

Unter «Verwalten» entsteht eine verschlüsselte Datei `.akte`. Die andere Person liest sie unter «ZIP importieren» ein. Das Passwort auf einem anderen Weg weitergeben, ohne Passwort lässt sich die Datei nicht öffnen. Danach nur an einem Ort weiterarbeiten: Zwei Stände lassen sich nicht zusammenführen.

## Daten und Internet

Akten bleiben auf dem Gerät. Ins Internet gehen nur diese Verbindungen:

| Verbindung | Wann | Was hinausgeht |
|---|---|---|
| Sammler zu Microsoft | Nur im Modus «Entra ID», nach der Anmeldung des Kunden | Lesende Abfragen, keine gesammelten Daten |
| App zu GitHub, Updates | Auf Klick | Nichts über Kunden |
| App zu GitHub, Sicherheitsliste | Auf Klick | Nichts über Kunden, geladen wird immer die ganze Liste |
| App zu Anthropic | Auf Klick, nach Zustimmung des Kunden | Bei Hinweisen Quelle und ID, bei Analysen der vorher angezeigte Inhalt |

## Entwickeln

Nötig ist das [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0). Konzept und Pläne liegen unter `docs/superpowers/`.

```
dotnet run --project src/AssessmentAssistent
```

### Tests

```
dotnet test tests/AssessmentAssistent.Tests
dotnet build src/AssessmentAssistent
cd tests/ui && npm install && npx playwright install chromium && node durchlauf.js
```

### Bilder erneuern

Nach sichtbaren Änderungen die Bilder dieser Seite neu aufnehmen. Der Ablauf startet die App mit leerem Datenordner im Demo-Modus:

```
cd tests/ui && node readme-bilder.js
```

### Pakete

Pakete für Windows, Mac und Docker baut der Ablauf «Pakete» bei GitHub, von Hand gestartet oder mit dem Label `pakete` am Pull Request.

Schriften und Bibliotheken: [LIZENZEN.txt](src/AssessmentAssistent/LIZENZEN.txt)
