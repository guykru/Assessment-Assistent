# Teilplan A2: Pakete, Docker und Updates (Etappen 3b und 3c)

> **Nachtrag 28.12.2026:** Der Leseschlüssel für Updates ist entfallen, das Repository ist öffentlich. Was hier dazu steht, gilt nicht mehr.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Die App lässt sich auf Mac und Windows per Symbol starten, läuft als Docker-Container und holt sich neue Versionen auf Klick aus dem privaten Repository.

**Architecture:** Ein Programm für alle Wege. Ohne Argument startet es die App im Hintergrund und öffnet den Browser, mit `dienst` läuft der Webserver selbst. GitHub Actions baut bei einem Tag `v*` alle Dateien, signiert sie und legt ein Release an. Die App sucht dort, prüft die Signatur und übergibt an den Installer des Systems.

**Tech Stack:** .NET 10 self-contained, WiX 5.0.2 (wie Release Master), `codesign` ad hoc, Docker mit `aspnet:10.0`, ECDSA P-256, GitHub REST API

**Spec:** `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`, Abschnitte 14, 18 und 20

**Vorlagen (nur lesen):** `guykru/release-master`: `src/ReleaseMaster/Update/`, `installer/`, `Dockerfile`, `.github/workflows/build.yml`

## Global Constraints

- Ausserhalb des Containers hört die App nur auf `127.0.0.1`, Port 5090. Keine Umgebungsvariable ändert das
- Ohne Klick fragt die App GitHub nie an. Übertragen werden nur der Leseschlüssel an `https://api.github.com/` und die Anfrage selbst, keine Angaben zu Akten
- Der Leseschlüssel steht nie in Repository, Datenbank, Akte, Export, Protokoll, Fehlermeldung oder in der Befehlszeile eines Prozesses. Nach dem Speichern zeigt ihn die App nicht mehr an
- Nichts wird installiert, was nicht mit dem eingebauten öffentlichen Schlüssel geprüft ist. Eine ältere oder gleiche Version wird abgelehnt
- Der private Signierschlüssel liegt nur als GitHub-Secret `UPDATE_SIGNING_KEY`. Guy erzeugt ihn auf dem eigenen Gerät, er geht nie durch einen Chat
- Installation nur für den angemeldeten Benutzer, ohne Administratorrechte
- Akten bleiben bei Update und Deinstallation erhalten
- Deutsch mit Schweizer Rechtschreibung, sichtbare Neuerungen nach freigegebenem Mockup

## Entscheide in diesem Plan (Annahmen, gelten mit der Freigabe als bestätigt)

| Punkt | Entscheid | Grund |
|---|---|---|
| Windows | MSI pro Benutzer nach `%LOCALAPPDATA%\Programs\AssessmentAssistent`, x64 | Kein Administrator nötig, Windows ersetzt alte Versionen selbst und kehrt bei Fehlern zurück |
| Mac | `Assessment Assistent.app` als ZIP, je eine Datei für Apple-Chip und Intel | In den Ordner «Programme» ziehen genügt. Dieselbe Datei dient für Updates |
| Mac-Aufbau | Programm als eine Datei, Seiten und Regeln unter `Contents/Resources` | Jede Datei neben dem Programm braucht eine Signatur |
| Beenden | «App beenden» unten in der Seitenleiste | Die App läuft unsichtbar im Hintergrund weiter, wenn man nur den Browser schliesst |
| Docker-Abbild | Datei im Release, geladen mit `docker load` | Kein zweiter Zugang nötig, derselbe Leseschlüssel genügt |
| Datenbank im Container | Journal `TRUNCATE` statt `WAL` | `WAL` braucht gemeinsamen Speicher zwischen Prozessen. Ob das auf eingebundenen Ordnern von Docker Desktop zuverlässig geht, ist nicht belegt |
| Sicherung vor dem Update | Eine Kopie der Datenbank. Sie verschwindet nach 14 Tagen und sofort, sobald ein Kunde gelöscht wird | «Endgültig löschen» muss auch die Sicherung treffen |
| Version | Aus dem Tag `v0.2.0`, drei Zahlen | Wie Release Master |

## Was Guy tun muss

1. **Vor Task 4:** Zahlung oder Ausgabenlimit bei [GitHub](https://github.com/settings/billing) klären. Ohne das entstehen keine Pakete. Geschätzte Kosten pro Version: unter 1 USD ([Preise](https://docs.github.com/en/billing/reference/actions-runner-pricing): Mac 0.062, Windows 0.010, Linux 0.006 USD pro Minute), solange im Monatsguthaben enthalten
2. **Vor Task 6:** Signierschlüssel erzeugen, zwei Befehle im Terminal mit Anleitung. Den privaten Teil als Secret bei GitHub eintragen, den öffentlichen in den Chat geben
3. **Nach Task 9:** Leseschlüssel bei GitHub erstellen (nur dieses Repository, nur «Contents: Read-only») und in der App eintragen
4. **Beim ersten Start:** Warnung des Systems bestätigen. Mac: Systemeinstellungen, Datenschutz & Sicherheit, «Dennoch öffnen» ([Apple](https://support.apple.com/en-euro/102445)). Windows: «Weitere Informationen», «Trotzdem ausführen»

## Review Focus

- Port 5090 ist belegt: durch die eigene App (dann nur Browser öffnen) oder durch ein fremdes Programm (dann verständliche Seite statt stummes Ende)
- Die Mac-App wird aus «Downloads» gestartet. macOS führt sie dann aus einem schreibgeschützten Ordner aus, ein Update kann sie nicht ersetzen
- Das Netz bricht während des Downloads ab oder GitHub leitet auf eine andere Adresse um: keine halbe Datei installieren, Schlüssel nicht mitschicken
- Ein Update startet, während ein Import läuft
- Eine ältere App öffnet eine Datenbank, die eine neuere schon umgebaut hat

---

# Etappe 3b: Installationspaket und Docker

### Task 1: Per Symbol starten und beenden

**Files:**
- Create: `src/AssessmentAssistent/Start/Starter.cs`, `src/AssessmentAssistent/Start/Systemzugriff.cs`, `src/AssessmentAssistent/Api/ProgrammApi.cs`
- Create: `src/AssessmentAssistent/Properties/launchSettings.json`
- Modify: `src/AssessmentAssistent/Program.cs`, `src/AssessmentAssistent/Api/DemoApi.cs`, `src/AssessmentAssistent/wwwroot/js/02-rahmen.js`
- Test: `tests/AssessmentAssistent.Tests/StarterTests.cs`, `tests/ui/durchlauf.js`

**Interfaces:**
- Produces:

```csharp
public enum Startlage { Frei, EigeneApp, FremdesProgramm }
public interface ISystemzugriff { Startlage Pruefe(); void StarteDienst(); void OeffneBrowser(string adresse); }
public sealed class Starter(ISystemzugriff system, string datenordner, TimeSpan warten) { public int Ausfuehren(); }
```

- `GET /api/zustand` liefert zusätzlich `{ app: "assessment-assistent", version: "0.2.0" }`
- Im Container antwortet `POST /api/beenden` mit 409 und die Seitenleiste zeigt «App beenden» nicht. Dort gilt `docker compose stop`. Umgesetzt mit `Umgebung` in Task 2
- `POST /api/beenden` antwortet 202 und beendet danach die App
- Aufruf: ohne Argument gilt der Starter, `dienst` startet den Webserver. `dotnet run` nutzt über `launchSettings.json` weiterhin `dienst`

- [x] **Step 1: Tests schreiben**
  - `Freier_Port_startet_den_Dienst_und_oeffnet_den_Browser`: Reihenfolge `StarteDienst`, warten bis `EigeneApp`, `OeffneBrowser("http://127.0.0.1:5090")`
  - `Laufende_App_oeffnet_nur_den_Browser`: `StarteDienst` wird nicht gerufen
  - `Fremdes_Programm_auf_dem_Port`: Der Browser öffnet die Datei `start-fehler.html` im Datenordner mit «Port 5090 ist durch ein anderes Programm belegt.»
  - `Dienst_kommt_nicht_hoch`: Nach der Wartezeit öffnet sich dieselbe Seite mit dem Ort des Protokolls
  - `Beenden_stoppt_die_App`: nach `POST /api/beenden` ist `ApplicationStopping` ausgelöst
  - `Beenden_von_fremder_Seite_wird_abgelehnt`: fremder `Origin` ergibt 403
- [x] **Step 2: Test laufen lassen** → schlägt fehl
- [x] **Step 3: Umsetzen.** `Pruefe` fragt `/api/zustand` mit 1 Sekunde Wartezeit und vergleicht `app`. `StarteDienst` startet dieselbe Programmdatei mit `dienst`, losgelöst vom Starter. Protokoll nach `app.log` im Datenordner, höchstens 1 MB, ohne Kundennamen
- [x] **Step 4: Durchlauf ergänzen:** «App beenden», Rückfrage, danach Seite «Die App ist beendet. Dieses Fenster lässt sich schliessen.»
- [x] **Step 5: Tests und Durchlauf** → grün
- [x] **Step 6: Commit** `feat: App per Symbol starten und beenden`

### Task 2: Container

**Files:**
- Create: `Dockerfile`, `.dockerignore`, `docker/docker-compose.yml`, `docker/LIESMICH.md`, `src/AssessmentAssistent/Start/Umgebung.cs`, `tests/container.sh`
- Modify: `src/AssessmentAssistent/Program.cs`, `src/AssessmentAssistent/Akten/Datenbank.cs`
- Test: `tests/AssessmentAssistent.Tests/UmgebungTests.cs`

**Interfaces:**
- Produces: `public sealed record Umgebung(bool ImContainer) { public static Umgebung Lesen(string programmordner); }`. `ImContainer` gilt nur, wenn die Datei `im-container` neben dem Programm liegt. Das Dockerfile legt sie an
- Im Container: hört auf alle Adressen, Port 8080, Daten unter `/data`, Journal `TRUNCATE`

- [x] **Step 1: Tests schreiben**
  - `Variable_allein_oeffnet_nichts`: Mit `DOTNET_RUNNING_IN_CONTAINER=true` und `ASPNETCORE_URLS=http://0.0.0.0:80`, aber ohne Datei, bleibt es bei `127.0.0.1:5090`
  - `Marke_neben_dem_Programm`: Mit Datei gilt `ImContainer`
  - `Beenden_im_Container`: 409
  - `Journal_im_Container`: `PRAGMA journal_mode` liefert `truncate`, sonst `wal`
  - `Loeschen_entfernt_alles` läuft zusätzlich mit Journal `TRUNCATE`
- [x] **Step 2: Test laufen lassen** → schlägt fehl
- [x] **Step 3: Umsetzen.** `docker-compose.yml`: Port `127.0.0.1:5090:8080`, Ordner `./daten:/data`, `read_only`, `tmpfs: /tmp`, `cap_drop: ALL`, `no-new-privileges`, Abbild `assessment-assistent:aktuell`. Benutzer ohne root. `LIESMICH.md` in wenigen Schritten, mit der Warnung, die Freigabe `127.0.0.1` nicht zu ändern, und dem Hinweis auf den verschlüsselten Laptop
- [x] **Step 4: `tests/container.sh` schreiben:** Abbild bauen, mit compose starten, Seite über `127.0.0.1:5090` laden, Demo einschalten, Container neu erstellen, Demo ist noch an. Der Port ist nur an `127.0.0.1` gebunden. Läuft in GitHub Actions, in dieser Umgebung gibt es keinen Docker-Dienst
- [x] **Step 5: Test laufen lassen** → grün
- [x] **Step 6: Commit** `feat: App als Docker-Container`

### Task 3: Installationspakete

**Files:**
- Create: `installer/windows/Package.wxs`, `installer/mac/Info.plist`, `installer/mac/bauen.sh`, `installer/symbole/` (`.ico`, `.icns` aus `wwwroot/bilder/symbol.svg`)
- Modify: `src/AssessmentAssistent/AssessmentAssistent.csproj` (`WinExe` nur für Windows, Programmsymbol)

**Interfaces:**
- Produces: `AssessmentAssistent-<v>.msi`, `AssessmentAssistent-<v>-mac-arm64.zip`, `AssessmentAssistent-<v>-mac-x64.zip`, `AssessmentAssistent-<v>-docker-amd64.tar.gz`, `AssessmentAssistent-<v>-docker-arm64.tar.gz`

- [x] **Step 1: Windows.** `Scope="perUser"`, fester `UpgradeCode`, `MajorUpgrade`, Verknüpfung im Startmenü, `NEUSTART=1` startet die App nach der Installation. Vor dem Ersetzen beendet das Setup eine laufende App. Kein Löschen von `%LOCALAPPDATA%\AssessmentAssistent`
- [x] **Step 2: Mac.** `LSUIElement` gesetzt (kein Symbol im Dock), Kennung `ch.flexunite.assessment-assistent`, alle Programmdateien ad hoc signiert, danach die ganze App. ZIP mit `ditto`, damit Rechte und Signatur erhalten bleiben
- [x] **Step 3: Commit** `feat: Installationspakete für Windows und Mac`

### Task 4: Automatischer Bau

**Files:**
- Create: `.github/workflows/pakete.yml`, `tests/paket-windows.ps1`, `tests/paket-mac.sh`

- [x] **Step 1: Ablauf schreiben.** Auslöser: Start von Hand oder Label `pakete` am Pull Request, es entstehen nur Dateien zum Testen. Der Tag `v*` und das Release folgen in Task 6, damit nie etwas ohne Signatur veröffentlicht wird. Mac- und Windows-Rechner laufen nicht bei jedem Pull Request, das spart Kosten
- [ ] **Step 2: Pakete auf dem Zielsystem prüfen**
  - Windows: installieren ohne Administratorrechte, starten, `/api/zustand` antwortet mit der Version, Akte anlegen, nächste Version darüber installieren, Akte ist noch da, deinstallieren, Datenordner ist noch da
  - Mac: ZIP entpacken, `codesign --verify --deep --strict`, starten, `/api/zustand` antwortet, beenden
  - Container: `tests/container.sh`
- [ ] **Step 3: Von Hand starten** → alle drei Prüfungen grün. Dateien herunterladen und Guy geben
- [x] **Step 4: README ergänzen:** Installation für Mac, Windows und Docker, mit den Warnungen beim ersten Start
- [ ] **Step 5: Commit** `ci: Pakete für Windows, Mac und Docker bauen`, Pull Request für Etappe 3b

---

# Etappe 3c: Update-Funktion

### Task 5: Mockup

- [x] **Step 1:** Bild des Bereichs «Updates» liegt mit diesem Plan vor: `docs/mockups/app/updates-neu.png` und `updates-schluessel.png`. Freigabe zusammen mit dem Plan

### Task 6: Signatur

**Files:**
- Create: `src/AssessmentAssistent/Updates/Signatur.cs`, `src/AssessmentAssistent/Updates/Vertrauen.cs` (öffentlicher Teil), `docs/UPDATES.md`
- Modify: `.github/workflows/pakete.yml`
- Test: `tests/AssessmentAssistent.Tests/SignaturTests.cs`

**Interfaces:**
- Produces:

```csharp
public sealed record Signaturangaben(string Datei, string Version, string Sha256);
public static class Signatur { public static string Signiere(string pfad, string version, ECDsa schluessel); public static Signaturangaben Pruefe(string pfad, string sigJson, IReadOnlyCollection<string> vertraute); }
```

- Aufruf für den Bau: `signiere <Datei> <Version>`, Schlüssel nur aus der Umgebungsvariable `AA_UPDATE_SCHLUESSEL`

- [x] **Step 1: Tests schreiben:** `Echte_Datei`, `Ein_Byte_geaendert`, `Anderer_Name`, `Andere_Version_in_der_Signatur`, `Fremder_Schluessel`, `Kein_Schluessel_eingebaut` (Updates abgeschaltet), `Unlesbare_Signatur`
- [x] **Step 2: Test laufen lassen** → schlägt fehl
- [x] **Step 3: Umsetzen** nach `UpdateSignature.cs`, Vorspann `AssessmentAssistent-Update`
- [x] **Step 4: Bau ergänzen.** Der Schritt mit dem Secret führt nur das fertig gebaute Signierprogramm aus. Er bricht ab, wenn das Secret nicht zum eingebauten öffentlichen Schlüssel passt. Das Release entsteht zuerst als Entwurf und wird erst sichtbar, wenn alle Dateien samt `.sig` da sind
- [x] **Step 5: Test laufen lassen** → grün
- [x] **Step 6: Commit** `feat: Updates signieren und prüfen`

### Task 7: Leseschlüssel sicher ablegen

**Files:**
- Create: `src/AssessmentAssistent/Updates/Schluesselablage.cs`
- Test: `tests/AssessmentAssistent.Tests/SchluesselablageTests.cs`

**Interfaces:**
- Produces: `public interface ISchluesselablage { bool Aenderbar { get; } string? Lesen(); void Speichern(string schluessel); void Entfernen(); }`
  - Windows: Datei `github.schluessel`, verschlüsselt mit DPAPI für den angemeldeten Benutzer
  - Mac: Schlüsselbund, über `security -i`. Der Wert geht über die Eingabe und nicht als Argument, sonst wäre er in der Prozessliste sichtbar
  - Docker: Datei `/run/secrets/github_schluessel`, nur lesbar
- Schnittstelle: `PUT /api/updates/schluessel`, `DELETE /api/updates/schluessel`. `GET /api/updates` meldet nur `schluesselVorhanden`

- [x] **Step 1: Tests schreiben**
  - `Schluessel_steht_nirgends`: Nach Speichern, fehlgeschlagener Suche und Fehlermeldung kommt der Wert in keiner Antwort, keiner Datei des Datenordners und nicht im Protokoll vor
  - `Unzulaessige_Zeichen`: Leerzeichen, Zeilenumbruch und Anführungszeichen ergeben 400, die Meldung wiederholt die Eingabe nicht
  - `Nicht_mehr_lesbar`: «Der gespeicherte Schlüssel ist nicht lesbar. Bitte neu eintragen.»
  - Nur auf dem jeweiligen System: `Windows_speichert_und_liest`, `Mac_speichert_und_liest`. Sie laufen in `pakete.yml`
- [x] **Step 2: Test laufen lassen** → schlägt fehl
- [x] **Step 3: Umsetzen**
- [x] **Step 4: Test laufen lassen** → grün
- [x] **Step 5: Commit** `feat: Leseschlüssel für GitHub sicher ablegen`

### Task 8: Suchen, laden, sichern, installieren

**Files:**
- Create: `src/AssessmentAssistent/Updates/Updatedienst.cs`, `src/AssessmentAssistent/Updates/Installierer.cs`, `src/AssessmentAssistent/Api/UpdateApi.cs`
- Modify: `src/AssessmentAssistent/Akten/Datenbank.cs`, `src/AssessmentAssistent/Akten/Aktenablage.cs`
- Test: `tests/AssessmentAssistent.Tests/UpdatesTests.cs`, `tests/AssessmentAssistent.Tests/SicherungTests.cs`

**Interfaces:**
- Consumes: `Signatur.Pruefe`, `ISchluesselablage`, `Umgebung`, `DemoModus`
- Produces:

```csharp
public sealed record Fund(string Version, string Notizen, DateTime Veroeffentlicht, long Groesse);
public interface IInstallierer { void Starte(string datei, string version); }
public sealed class Updatedienst(HttpClient http, ISchluesselablage schluessel, IInstallierer installierer, Datenbank datenbank, DemoModus demo) { Task<Fund?> Suchen(CancellationToken ct); Task Aktualisieren(CancellationToken ct); }
```

- Schnittstelle: `GET /api/updates` → `{ version, schluesselVorhanden, imContainer, letztesErgebnis }`, `POST /api/updates/suchen`, `POST /api/updates/aktualisieren`

- [x] **Step 1: Tests schreiben, mit nachgestelltem GitHub**

| Test | Erwartung |
|---|---|
| `Ohne_Klick_keine_Anfrage` | Start der App und `GET /api/updates` lösen keine Anfrage aus |
| `Schluessel_geht_nur_an_die_API` | Nach der Weiterleitung auf den Speicher fehlt der Kopf `Authorization` |
| `Weiterleitung_ohne_HTTPS` | Wird abgelehnt |
| `Abgelaufener_Schluessel` | 401 ergibt «Der Leseschlüssel ist ungültig oder abgelaufen. Bitte einen neuen eintragen.» |
| `Kein_Zugriff` | 404 ergibt «Kein Release gefunden, oder der Schlüssel hat keinen Zugriff auf das Repository.» |
| `Kein_Netz` | «GitHub ist nicht erreichbar.», die App läuft weiter |
| `Abgebrochener_Download`, `Falsche_Signatur` | Keine Datei bleibt liegen, der Installierer wird nicht gerufen |
| `Aeltere_Version` | Wird abgelehnt, auch mit gültiger Signatur |
| `In_der_Demo_gesperrt` | 409 |
| `Schreibgeschuetzter_Ordner_auf_dem_Mac` | Meldung «Bitte die App zuerst in den Ordner «Programme» verschieben.», bevor der Download beginnt |
| `Waehrend_eines_Imports` | Das Update wartet, bis der Import fertig ist. Danach nimmt die App keine neuen Schreibzugriffe mehr an |
| `Sicherung_vor_dem_Update` | Die Kopie lässt sich öffnen und enthält alle Akten. Scheitert sie, startet kein Update |
| `Kunde_loeschen_entfernt_die_Sicherung` | Der Text «CTX-GEHEIM» steht danach in keiner Datei des Datenordners |
| `Sicherung_verfaellt_nach_14_Tagen` | Beim Start der App |
| `Neuere_Datenbank` | Eine alte App meldet «Diese Akten stammen von einer neueren Version der App.» und ändert nichts |
| `Ergebnis_nach_dem_Neustart` | «Aktualisiert auf 0.2.1» oder «Das Update hat nicht geklappt, Version 0.2.0 läuft weiter» |

- [x] **Step 2: Test laufen lassen** → schlägt fehl
- [x] **Step 3: Umsetzen**
  - Windows: `msiexec /i <Datei> /qb NEUSTART=1` starten, dann die App beenden
  - Mac: ZIP mit `ditto` entpacken, Kennung und Version prüfen, laufende App umbenennen, neue an ihren Platz verschieben, starten, sich selbst beenden. Bei einem Fehler zurückbenennen. Liegt die App in einem schreibgeschützten Ordner: «Bitte die App zuerst in den Ordner «Programme» verschieben.»
  - Docker: geprüfte Datei nach `/data/updates` legen und die zwei Befehle anzeigen: `docker load -i …` und `docker compose up -d`
- [x] **Step 4: Test laufen lassen** → grün
- [x] **Step 5: Commit** `feat: Updates suchen, prüfen und installieren`

### Task 9: Bereich «Updates» in den Einstellungen

**Files:**
- Modify: `src/AssessmentAssistent/wwwroot/js/05-einstellungen.js`, `tests/ui/durchlauf.js`, `docs/UPDATES.md`

- [x] **Step 1: Durchlauf ergänzen,** mit nachgestelltem GitHub: Schlüssel eintragen, suchen, neue Version mit Notizen, Schlüssel ist nicht mehr sichtbar, Meldung bei abgelaufenem Schlüssel. In der Demo ist der Bereich gesperrt. Für den Test liest nur ein Debug-Bau die Adresse von GitHub aus der Konfiguration
- [x] **Step 2: Durchlauf starten** → schlägt fehl
- [x] **Step 3: Umsetzen** nach `docs/mockups/app/updates-neu.png` und `updates-schluessel.png`. In Docker stehen anstelle von «Jetzt aktualisieren» die zwei Befehle, und das Feld für den Schlüssel fehlt. Notizen als Text, nie als HTML
- [x] **Step 4: Tests und Durchlauf** → grün
- [x] **Step 5: Commit** `feat: Updates in den Einstellungen`, Pull Request für Etappe 3c

### Task 10: Echter Probelauf

- [ ] **Step 1:** Nach Guys Freigabe Tag `v0.2.0` setzen. Guy installiert diese Version von Hand
- [ ] **Step 2:** Tag `v0.2.1` setzen. Guy klickt in der App auf «Nach Updates suchen» und «Jetzt aktualisieren»
- [x] **Step 3:** In `pakete.yml` läuft derselbe Weg auf Windows und Mac ohne Guy: alte Version installieren, Akte anlegen, Update aus einer nachgestellten Quelle, neue Version antwortet, Akte ist da

---

## Abnahme von Teilplan A2

- [ ] Alle Prüfungen in GitHub Actions sind grün, auf Windows, Mac und Linux
- [ ] Guy hat die App auf dem eigenen Gerät ohne Terminal gestartet und einmal per Klick aktualisiert
- [ ] Kein Schlüssel steht in Repository, Protokollen oder Release-Dateien

## Offen

- Warnung beim ersten Start bleibt, bis Zertifikate beschafft sind (Konzept, Abschnitt 16)
- Welche Mac- und Windows-Versionen Guy nutzt. .NET 10 begrenzt die ältesten unterstützten Systeme
- Ob macOS der App ohne Zertifikat erlaubt, sich im Ordner «Programme» zu ersetzen («App-Verwaltung»). Zeigt erst der Probelauf auf einem echten Mac
- Falls GitHub Actions gesperrt bleibt: Tasks 1, 2 und 5 bis 9 lassen sich ohne bauen, fertige Pakete gibt es dann nicht
