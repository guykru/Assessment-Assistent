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

4. Im Browser `http://127.0.0.1:5090` öffnen.

Nur unter Linux vor dem ersten Start, damit der Container in den Ordner schreiben darf:

```
mkdir daten && echo "BENUTZER=$(id -u):$(id -g)" > .env
```

## Wichtig

**Die Angabe `127.0.0.1` in `docker-compose.yml` nicht ändern.** Die App hat keine Anmeldung. Ohne diese Angabe sieht jeder im gleichen Netz alle Akten.

## Aktualisieren, beenden, sichern

- **Neue Version:** wie in Schritt 3, mit der neuen Datei. Die Akten bleiben
- **Beenden:** `docker compose stop`, wieder starten mit `docker compose up -d`
- **Sichern:** `docker compose stop`, dann den Ordner `daten` kopieren
