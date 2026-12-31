# Assessment-Assistent

Assessment-Werkzeug von fleXunite für Citrix- und Microsoft-Umgebungen. Konzept und Pläne: `docs/superpowers/`.

## Installieren

Fertige Pakete gibt es mit der ersten Version unter [Releases](https://github.com/guykru/Assessment-Assistent/releases). Sie sind noch ohne Zertifikat, deshalb warnt das System beim ersten Start.

- **Windows:** Die Datei `.msi` öffnen, Administratorrechte sind nicht nötig. Bei der Warnung «Weitere Informationen» und «Trotzdem ausführen» wählen. Danach steht die App im Startmenü
- **Mac:** Das ZIP öffnen (`mac-arm64` für Apple-Chip, `mac-x64` für Intel) und die App in den Ordner «Programme» ziehen. Nach dem ersten Öffnen und der Warnung: Systemeinstellungen, «Datenschutz & Sicherheit», «Dennoch öffnen» ([Anleitung von Apple](https://support.apple.com/de-ch/102445))
- **Docker:** siehe [docker/LIESMICH.md](docker/LIESMICH.md)

Die App läuft im Hintergrund und öffnet sich im Browser unter `http://127.0.0.1:5090`. Sie ist nur vom eigenen Gerät aus erreichbar. Beenden: «App beenden» unten in der Seitenleiste.

- **Updates:** Einstellungen, «Updates». Sie kommen auf Klick von GitHub. Einrichtung für uns: [docs/UPDATES.md](docs/UPDATES.md)
- **Akten:** `akten.db` im Ordner `AssessmentAssistent`, unter Windows in `%LOCALAPPDATA%`, auf dem Mac in `~/Library/Application Support`. Sie bleiben, auch wenn die App entfernt wird
- **Demo-Modus:** Einstellungen, «Demo-Modus einschalten». Zeigt vier erfundene Kunden, die echten Akten bleiben unberührt
- **Regeln:** Bisher 52 Regeln zu Ereignissen (29 für Worker, 23 für gewöhnliche Server), 55 zu Defender, FSLogix und Versionen, 15 zu Active Directory und 19 zu Entra ID, siehe `regeln/LIESMICH.md`
- **Kundenakte:** Fünf Reiter, dazu «Verwalten». «Überblick» sagt in einem Satz, wie es steht, was zuerst zu tun ist und was noch fehlt. «Befunde» fasst Abweichungen zu Aufgaben zusammen und «Nicht prüfbar» nach Grund, umschaltbar auf «Einzeln». «Systeme» zeigt, was gelesen ist, und führt zu Umgebung, Programmen, Betrieb und Ereignissen. «Bericht» führt durch Auswahl, Gespräch und Berichte. «Verwalten» rechts enthält Weitergeben, Importe und Löschen. Akten aus früheren Versionen zeigen die Werte in Worten erst nach «Neu bewerten»
- **Ereignisse im Detail:** Zeitpunkte, betroffene Systeme, Bedeutung des Codes laut Microsoft und bei Abstürzen von Outlook das wahrscheinlich beteiligte Add-in, nie als Beweis. Bei Neustarts, Diensten, VDA und Schadsoftware dazu die gemeinsame Ursache und genaue Schritte. Dafür braucht es den Sammler ab 1.9, für Ereignisse von gewöhnlichen Servern ab 1.10. Mit Office auf Deutsch braucht es für Datei und Ladezeit der Add-ins den Sammler ab 1.11
- **Anleitungen:** Befunde zu Ereignissen, Defender, FSLogix und Versionen führen Schritt für Schritt zur Lösung: vorbereiten oder Ursache finden, beheben, prüfen, neu lesen. Bei Einstellungen wählt die App den Weg vor, über den der Wert kommt: Gruppenrichtlinie, Intune oder Image. Befehle lassen sich kopieren und sind als «liest nur» oder «ändert» gekennzeichnet, die App führt keinen aus. Häkchen bleiben in der Akte, abgehakt heisst nicht behoben. Nach dem nächsten Import stehen «Vorher und nachher» je System im Befund, und die App sagt, ob er behoben ist, noch besteht oder ob es für eine Aussage zu früh ist. Aufbau: `anleitungen/LIESMICH.md`
- **Muster in Ereignissen:** Ob ein Ereignis regelmässig, kurz nach dem Start, einmal je Benutzer oder kurz nach der Aktualisierung der Gruppenrichtlinien kommt, mit Zeitstrahl. Ein Muster ist eine Beobachtung, kein Beweis. Für den Bezug zu Richtlinien und für nicht übernommene Einstellungen braucht es den Sammler ab 1.13
- **Übrige Befunde im Detail:** Woher ein abweichender Wert bei Defender und FSLogix kommt (Richtlinie, Intune, lokal), Vergleich der Systeme, betroffene Konten mit ihren weiteren Befunden, genaue Schritte mit Prüfbefehl und Risiko. Die Liste ist nach Schwere, Aufwand und Anzahl Systeme sortiert. Für die Herkunft braucht es den Sammler ab 1.12, für den Namen der Gruppenrichtlinie ein ZIP des Verwaltungsservers
- **Berichte:** «Eine Seite» für das erste Gespräch und «Voller Bericht», je als PDF und als Word. Sie entstehen auf Klick und bleiben nicht in der App. Schriften und Bibliotheken: [LIZENZEN.txt](src/AssessmentAssistent/LIZENZEN.txt)
- **Präsentation:** In der Kundenakte unter «Bericht», sobald die Befunde gewählt sind. Öffnet ein eigenes Fenster ohne Menü und ohne Namen anderer Kunden, Server oder Konten. Beim Teilen des Bildschirms nur dieses Fenster teilen, die App daneben zeigt alle Kundennamen. Ihre Begründungen zu akzeptierten Abweichungen sieht der Kunde wörtlich
- **Akte weitergeben:** In der Kundenakte unter «Verwalten» entsteht eine verschlüsselte Datei `.akte`. Die andere Person liest sie unter «ZIP importieren» ein. Das Passwort auf einem anderen Weg weitergeben, ohne Passwort lässt sich die Datei nicht öffnen. Danach nur an einem Ort weiterarbeiten: Zwei Stände lassen sich nicht zusammenführen
- **Umgebung:** In der Kundenakte unter «Systeme», «Umgebung»: Support-Ende, Unterschiede zwischen den Workern, Zertifikate, Teams und Edge, möglicher Ballast. Jede Auswertung lässt sich für den vollen Bericht abwählen. Termine und Kandidaten: `listen/LIESMICH.md`
- **Programme:** In der Kundenakte unter «Systeme», «Programme»: bekannte Sicherheitslücken, nicht geprüfte Programme, neuere Versionen. Zuerst unter Einstellungen die Sicherheitsliste laden, danach die Akte neu bewerten. Die App lädt immer die ganze Liste von GitHub und überträgt nichts über Kunden. Geprüft werden 16 Produkte, bei vier weiteren gibt es nur den Hinweis auf eine neuere Version. «Keine Lücke gefunden» heisst nicht, dass alles sicher ist. Der volle Bericht nennt Server mit offenen Lücken, ihn nur verschlüsselt weitergeben
- **Betrieb:** In der Kundenakte unter «Systeme», «Betrieb»: Anmeldedauer nach Phasen, Auslastung der Worker, FSLogix-Container. Die Daten liefert der Sammler im Modus «Verwaltungsserver». Er braucht dazu eine Leserolle in Citrix und ein Leserecht auf die Freigabe der Container
- **Active Directory:** Der Sammler liest es im Modus «Verwaltungsserver», wenn der Kunde es nicht abwählt. ZIP, App und voller Bericht nennen die Namen auffälliger Konten, «Eine Seite» und die KI-Hinweise nie. Gelesen wird die Domäne des Kontos, das den Sammler startet. Mehrere Domänen: je Domäne einmal starten. Bewertet wird erst, wenn auch ein gelesener Worker in der Akte liegt. Gruppenrichtlinien liegen im ZIP. Die App nennt damit, welche Richtlinie eine Einstellung zu Defender oder FSLogix setzt, bewertet sie sonst aber nicht
- **Entra ID:** Eigener Modus des Sammlers, auf einem Gerät mit Internet und den schon installierten Modulen von Microsoft Graph. Der Kunde meldet sich an, der Sammler liest nur. Nötige Zustimmung und Rolle: Seite «Sammler» in der App. Konten nennt er nur, wenn sie globale Administratoren, Gäste oder synchronisiert sind und hohe Rechte haben. Bewertet wird auch hier erst mit einem gelesenen Worker. Die Zustimmung bleibt im Mandanten, bis der Kunde sie entfernt. Noch nie an einem echten Mandanten gelaufen
- **Reiter «KI»:** Alles zur KI eines Kunden an einem Ort: Schlüssel, Zustimmungen, was sich analysieren oder erklären lässt, und was bisher übertragen wurde
- **KI-Hinweise:** Zu Ereignissen ohne geprüfte Regel holt die App auf Klick eine Vermutung von Claude (Anthropic). Übertragen werden nur Quelle und ID, erst nach Zustimmung des Kunden. Der Schlüssel aus der [Konsole von Anthropic](https://platform.claude.com/settings/keys) kommt im Reiter «KI» oder in den Einstellungen verschlüsselt auf das Gerät. Jeder Hinweis kostet Guthaben, rund 3 US-Cent (eigene Schätzung)
- **KI-Analyse:** Zu einem Befund über Ereignisse sucht Claude auf Klick nach möglichen Ursachen, Nachfragen sind möglich. Dafür braucht es eine eigene Zustimmung des Kunden, die der Berater im Reiter «KI» oder gleich im Befund bestätigt. Vor jeder Übertragung zeigt die App den genauen Inhalt: Anzahl, Zeitpunkte, Versionen, Codes und Programme, Namen von Servern und unbekannten Programmen sind ersetzt, einzelne Programmnamen kann der Berater freigeben. Nachfragen gehen als freier Text mit, ohne die Namen aus der Akte. «Was bisher übertragen wurde» listet alles auf, was hinausging. In den vollen Bericht kommt eine Analyse erst, wenn der Berater sie übernimmt
- **Startet die App nicht:** Der Grund steht in `app.log` im Ordner mit den Akten

## Entwickeln

Nötig ist das [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet run --project src/AssessmentAssistent
```

## Tests

```
dotnet test tests/AssessmentAssistent.Tests
dotnet build src/AssessmentAssistent
cd tests/ui && npm install && npx playwright install chromium && node durchlauf.js
```

Was vor der ersten Version noch fehlt: [docs/ABNAHME.md](docs/ABNAHME.md).

Pakete für Windows, Mac und Docker baut der Ablauf «Pakete» bei GitHub, von Hand gestartet oder mit dem Label `pakete` am Pull Request.
