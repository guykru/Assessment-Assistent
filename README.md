# Assessment-Assistent

Assessment-Werkzeug von fleXunite für Citrix- und Microsoft-Umgebungen. Konzept und Pläne: `docs/superpowers/`.

## App starten

Nötig ist das [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet run --project src/AssessmentAssistent
```

Danach im Browser `http://127.0.0.1:5090` öffnen. Die App ist nur vom eigenen Gerät aus erreichbar.

- **Akten:** `akten.db` im Ordner `AssessmentAssistent`, unter Windows in `%LOCALAPPDATA%`, auf dem Mac in `~/Library/Application Support`
- **Demo-Modus:** Einstellungen, «Demo-Modus einschalten». Zeigt vier erfundene Kunden, die echten Akten bleiben unberührt
- **Regeln:** Geprüfte Regeln folgen, siehe `regeln/LIESMICH.md`. Bis dahin zeigt nur der Demo-Modus Befunde

## Tests

```
dotnet test tests/AssessmentAssistent.Tests
dotnet build src/AssessmentAssistent -c Release
cd tests/ui && npm install && npx playwright install chromium && node durchlauf.js
```
