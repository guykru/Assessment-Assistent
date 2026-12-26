# Assessment-Assistent

Assessment-Werkzeug von fleXunite für Citrix- und Microsoft-Umgebungen. Konzept und Pläne: `docs/superpowers/`.

## Installieren

Fertige Pakete gibt es mit der ersten Version unter [Releases](https://github.com/guykru/Assessment-Assistent/releases). Sie sind noch ohne Zertifikat, deshalb warnt das System beim ersten Start.

- **Windows:** Die Datei `.msi` öffnen, Administratorrechte sind nicht nötig. Bei der Warnung «Weitere Informationen» und «Trotzdem ausführen» wählen. Danach steht die App im Startmenü
- **Mac:** Das ZIP öffnen (`mac-arm64` für Apple-Chip, `mac-x64` für Intel) und die App in den Ordner «Programme» ziehen. Nach dem ersten Öffnen und der Warnung: Systemeinstellungen, «Datenschutz & Sicherheit», «Dennoch öffnen» ([Anleitung von Apple](https://support.apple.com/de-ch/102445))
- **Docker:** siehe [docker/LIESMICH.md](docker/LIESMICH.md)

Die App läuft im Hintergrund und öffnet sich im Browser unter `http://127.0.0.1:5090`. Sie ist nur vom eigenen Gerät aus erreichbar. Beenden: «App beenden» unten in der Seitenleiste.

- **Updates:** Einstellungen, «Updates». Einrichtung des Leseschlüssels: [docs/UPDATES.md](docs/UPDATES.md)
- **Akten:** `akten.db` im Ordner `AssessmentAssistent`, unter Windows in `%LOCALAPPDATA%`, auf dem Mac in `~/Library/Application Support`. Sie bleiben, auch wenn die App entfernt wird
- **Demo-Modus:** Einstellungen, «Demo-Modus einschalten». Zeigt vier erfundene Kunden, die echten Akten bleiben unberührt
- **Regeln:** Geprüfte Regeln folgen, siehe `regeln/LIESMICH.md`. Bis dahin zeigt nur der Demo-Modus Befunde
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

Pakete für Windows, Mac und Docker baut der Ablauf «Pakete» bei GitHub, von Hand gestartet oder mit dem Label `pakete` am Pull Request.
