# Assessment Assistent mit Docker

Nötig ist [Docker Desktop](https://www.docker.com/products/docker-desktop/) oder Docker unter Linux.

## Einrichten

1. Einen Ordner anlegen und `docker-compose.yml` hineinlegen. Er gehört auf ein verschlüsseltes Laufwerk (FileVault, BitLocker), dort liegen später die Akten.
2. Aus dem [Release](https://github.com/guykru/Assessment-Assistent/releases) das Abbild laden: `docker-arm64` für einen Mac mit Apple-Chip, sonst `docker-amd64`.
3. Ein Terminal in diesem Ordner öffnen:

   ```
   docker load -i AssessmentAssistent-<Version>-docker-<arm64 oder amd64>.tar.gz
   docker compose up -d
   ```

4. Im Browser `http://127.0.0.1:5090` öffnen. Beim ersten Mal fragt die App nach dem Zugangscode. Er steht in der Datei `daten/zugangscode.txt`. Nach dem Wechsel von App 0.1.18 oder älter fragt sie einmal neu.

Nur unter Linux vor dem ersten Start, damit der Container in den Ordner schreiben darf:

```
mkdir daten && echo "BENUTZER=$(id -u):$(id -g)" > .env
```

## Wichtig

**Die Angabe `127.0.0.1` in `docker-compose.yml` nicht ändern.** Ohne diese Angabe erreicht jeder im gleichen Netz die App, und der Zugangscode ginge unverschlüsselt durch das Netz.

**Den Zugangscode nicht weitergeben.** Wer ihn kennt und an diesem Gerät arbeitet, sieht alle Akten. Neuer Code: die Datei `daten/zugangscode.txt` löschen und `docker compose restart` ausführen. Danach fragt jeder Browser neu.

## Aktualisieren, beenden, sichern

- **Neue Version:** wie in Schritt 3, mit der neuen Datei. Die Akten bleiben
- **Neue Version aus der App laden:** siehe unten
- **Beenden:** `docker compose stop`, wieder starten mit `docker compose up -d`
- **Sichern:** `docker compose stop`, dann den Ordner `daten` kopieren. Die Kopie ist nicht verschlüsselt
- **Eine einzelne Akte weitergeben:** in der Kundenakte unter «Akte weitergeben», verschlüsselt mit einem Passwort

## Updates in der App suchen

Ein Container kann sich nicht selbst ersetzen. Die App lädt und prüft aber das neue Abbild und zeigt die zwei Befehle, die das Update abschliessen: Einstellungen, «Updates». Eine Einrichtung braucht es nicht.

## KI-Hinweise und KI-Analyse

Nur nötig, wenn die App zu Ereignissen ohne geprüfte Regel eine Vermutung holen oder einen Befund analysieren soll. Beides geschieht nur auf Klick und nach Zustimmung. Bei einem Hinweis überträgt sie Quelle und ID des Ereignisses an Anthropic. Bei einer Analyse sind es die Angaben zum Befund, die sie vorher wörtlich anzeigt, zum Beispiel Anzahl, Zeitpunkte, Versionen und Codes.

1. In der [Konsole von Anthropic](https://platform.claude.com/settings/keys) einen Schlüssel erstellen.
2. Ihn als einzige Zeile in die Datei `ki_schluessel.txt` neben `docker-compose.yml` schreiben. Die Datei ist nicht verschlüsselt, der Ordner gehört auch deshalb auf ein verschlüsseltes Laufwerk.
3. In `docker-compose.yml` in beiden Blöcken das Zeichen `#` vor den Zeilen zu `secrets` und `ki_schluessel` entfernen.
4. `docker compose up -d`
