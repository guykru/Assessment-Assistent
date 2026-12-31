# Zustand der Systeme, Paket 1: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Der Sammler liest Platz, Neustart, Uhrzeit und Speicher der Systeme, die App macht daraus fünf Regeln und einen Hinweis bei Abstürzen.

**Architecture:** Neuer Bereich `zustand` im ZIP, das Format bleibt. `Zustand.Ergaenze` rechnet aus den gelesenen Werten die Zahlen für die Regeln, wie `Schutzregeln.Ergaenze`. Grenzwerte stehen nur in den Regeln. Der Hinweis bei Abstürzen entsteht nach der Bewertung aus den Ergebnissen der SYS-Regeln.

**Tech Stack:** PowerShell 5.1, .NET 10, JavaScript ohne Rahmenwerk. Keine neuen Pakete, Schema unverändert

**Spec:** `docs/superpowers/specs/2026-12-31-sammler-fuenf-ideen-design.md`, Abschnitte 3, 8, 9. Bilder `docs/mockups/app/zustand-1-befund.png`, `zustand-2-hinweis-bei-absturz.png`

**Freigabe:** Guy, 31.12.2026: «nimm bei entscheidungen immer deine empfehlung»

**Lieferung:** Beginn nach dem Merge von PR 48, Branch neu ab main, ein Pull Request, ein Commit pro Task. Bau mit Opus 5.6 (bestätigt, Guy, 31.12.2026). Sammler: nächste Version nach PR 48 (1.16), Regelstand: nächste freie Nummer

## Abweichungen vom Konzept

| Punkt | Konzept | Plan | Grund |
|---|---|---|---|
| SYS-005 | Worker und Server, mittel, «Microsoft nennt 90 %» | Nur bei fester Grösse der Auslagerungsdatei, Schwere tief, 90 % als «Erfahrungswert fleXunite» | Beim Nachlesen gefunden: Microsoft nennt 90 % nur zusammen mit einer zweiten Bedingung und schreibt, dass selbst 100 % allein kein Leistungsproblem anzeigen. Eine von Windows verwaltete Datei wächst von selbst |

Von mir so entschieden, weil Guy die Entscheide am 31.12.2026 meiner Empfehlung überlassen hat.

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.» Der Domänencontroller wird nur nach der Uhrzeit gefragt
- «Der Vergleich ist reine Logik ohne KI.» Angaben aus `zustand` gehen nicht an die KI-Analyse
- «Eigene Schwellenwerte immer als «Erfahrungswert fleXunite» ausweisen.»
- Nie «verursacht durch», immer «möglicherweise beteiligt, nicht bewiesen». Immer mit Zeitpunkt des Lesens
- Nicht gelesen ist nie «in Ordnung». Freier Arbeitsspeicher wird nicht gelesen
- Von Laufwerken nur Buchstabe, Grösse und freier Platz, kein Name. Vom Domänencontroller kein Name
- Windows PowerShell 5.1, auch im Constrained Language Mode. Schweizer Rechtschreibung, nur erfundene Daten
- Bewertungen und Berichte von früher behalten Inhalt und Prüfsumme: Neue Felder fehlen, wenn sie leer sind

## Review Focus

- ZIP eines älteren Sammlers: Alle fünf Regeln «nicht prüfbar» mit «Mit dem aktuellen Sammler neu lesen», übrige Befunde unverändert (Task 3)
- 9,9 % frei ist unter 10 %, 90,4 % Belegung über 90 %: Runden darf keinen Befund verstecken (Task 3)
- Zentral gelesen und der Domänencontroller antwortet nicht: SYS-004 «nicht prüfbar» mit Grund, nie «0 Sekunden» (Task 2)
- System ohne Domäne, nur Entra ID: SYS-004 «nicht anwendbar» (Task 3)
- Gesperrtes Laufwerk (BitLocker) ohne Grösse: Lücke mit Grund, keine 0 % (Task 1, Task 3)

## Dateien

| Datei | Aufgabe |
|---|---|
| `sammler/Sammler.ps1` | `Read-Zustand`, `Get-Uhrabweichung`, Uhr beim zentralen Lesen |
| `src/AssessmentAssistent/Regeln/Zustand.cs` | Neu. Zahlen für die Regeln, Angaben für die Anzeige |
| `src/AssessmentAssistent/Regeln/Zustandsbezug.cs` | Neu. Hinweis bei Abstürzen und Gegenrichtung |
| `regeln/zustand/SYS-001.yaml` bis `SYS-005.yaml` | Neu |
| `src/AssessmentAssistent/wwwroot/js/04-zustandsbefund.js` | Neu. Laufwerke, Zeitpunkt, Hinweis |

## Daten im ZIP, `systeme/<Name>/zustand.json`

```json
{ "GelesenAm": "2027-01-04T09:12:00",
  "Laufwerke": [ { "Buchstabe": "C:", "GroesseMB": 130048, "FreiMB": 3891 } ],
  "Systemlaufwerk": "C:",
  "Neustart": { "Aussteht": true, "Gruende": [ "Windows Update", "Windows-Komponenten" ] },
  "Uhr": { "AbweichungSekunden": -73 },
  "Auslagerung": [ { "Laufwerk": "C:", "Fest": true, "GroesseMB": 8192, "HoechstMB": 7864 } ],
  "ArbeitsspeicherMB": 32768 }
```

`AbweichungSekunden` negativ heisst: geht nach. Nicht Gelesenes ist `null` und steht in `NichtLesbar` als `Laufwerke`, `Neustart`, `Uhr`, `Auslagerung` oder `ArbeitsspeicherMB`, mit je einem Satz in `Grund`.

### Task 1: Sammler liest den Zustand

**Files:** Modify `sammler/Sammler.ps1`, `sammler/LIESMICH.txt`, `sammler/tests/Befehle.psd1`, `Attrappen.psm1`, `Test-Sammler.ps1`, `tests/sammler-windows.ps1`

**Interfaces, Produces:**
- `Read-Zustand([bool]$OhneUhr)` → Ergebnis wie `New-Ergebnis`, `Anzahl` = Laufwerke. `$OhneUhr` lässt `Uhr` auf `null`, ohne Lücke
- `Get-Uhrabweichung` → `@{ Sekunden = [int] oder $null; Grund = '' }`, eigene Uhr gegen den Domänencontroller
- Neuer Schritt `zustand` in `Get-Schritte` und `Get-Leseliste 'Worker'` nach `version`, auch in `$script:Serverbereiche`

Festlegungen:
- `Win32_LogicalDisk` mit `DriveType` 3. Ohne `Size`: `Laufwerke` gilt als nicht lesbar, Grund «Laufwerk D: gesperrt oder ohne Dateisystem», die übrigen bleiben in den Daten. Systemlaufwerk aus `$env:SystemDrive`
- Neustart: `HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired` und `…\CurrentVersion\Component Based Servicing\RebootPending`. Der Schlüssel zählt, sobald es ihn gibt. Umbenannte Dateien zählen nicht
- Auslagerung: je Zeile aus `Win32_PageFileUsage` die passende aus `Win32_PageFileSetting` mit gleichem `Name`. `MaximumSize` über 0: `Fest` und `GroesseMB` = `MaximumSize`. Sonst nicht fest und `GroesseMB` = `AllocatedBaseSize`. Keine Zeile: leere Liste
- `ArbeitsspeicherMB` aus `Win32_OperatingSystem.TotalVisibleMemorySize`
- Uhr: `currentTime` von `[adsi]'LDAP://RootDSE'`, verglichen mit der Mitte der eigenen Zeit vor und nach der Abfrage, in UTC. Text `20270104081200.0Z` mit einem Muster zerlegen und als `[datetime]'2027-01-04T08:12:00Z'` lesen. Fehler ergeben «Domänencontroller antwortet nicht». `adsi` in `Befehle.psd1` zusätzlich für `Get-Uhrabweichung` erlauben

- [ ] **Step 1:** Tests schreiben: `Zustand: Laufwerke, nur feste`; `Zustand: gesperrtes Laufwerk ist eine Lücke`; `Zustand: Neustart mit beiden Gründen, mit einem, ohne`; `Zustand: feste und verwaltete Auslagerungsdatei, keine`; `Zustand: Uhr geht 73 Sekunden nach` (-73); `Zustand: ohne Domänencontroller Grund statt 0`; `Zustand: eine Angabe fällt aus, der Rest bleibt` (Status `teilweise`); `Zustand: kein Name von Laufwerk oder Domänencontroller`. Bestehende Tests mit «acht» und «vier» Bereichen auf neun und fünf stellen
- [ ] **Step 2:** `bash tests/sammler.sh`, erwartet: die neuen Tests scheitern
- [ ] **Step 3:** Umsetzen. Texte vor dem Start, in `Get-Zielliste`, `Get-Eigenzeile` und `LIESMICH.txt` nennen «Zustand». Beschreibung: «Freier Platz, ausstehender Neustart, Uhrzeit, Auslagerungsdatei, Arbeitsspeicher. Fragt den Domänencontroller nach der Uhrzeit»
- [ ] **Step 4:** `tests/sammler-windows.ps1`: Auf echtem Windows sind Laufwerk C, Arbeitsspeicher und Neustart gelesen, die Uhr meldet ohne Domäne ihren Grund
- [ ] **Step 5:** `bash tests/sammler.sh` grün, auch eingeschränkt. Commit

### Task 2: Uhrzeit beim zentralen Lesen

**Files:** Modify `sammler/Sammler.ps1` (`Read-Ziel`, `Read-Ziele`, `Complete-Ziel`), `Attrappen.psm1` (`PSEndTime`), `Test-Sammler.ps1`

**Interfaces, Consumes:** `Read-Zustand`, `Get-Uhrabweichung`. **Produces:** `Get-Zieluhr($Antwort, $Ende, $Eigene)` → `@{ Sekunden; Grund }`

- Ein anderes System darf den Domänencontroller nicht fragen, die Anmeldung reicht nicht weiter. `Read-Ziel` ruft deshalb `Read-Zustand $true` und schreibt zuletzt `Uhr` in die Antwort, UTC als `yyyy-MM-ddTHH:mm:ssZ`
- `Read-Ziele` ruft `Get-Uhrabweichung` einmal zu Beginn auf. Abweichung des Systems = Uhr des Systems − Ende des Auftrags (`PSEndTime`, beim eigenen Server die aktuelle Zeit) + eigene Abweichung
- `Complete-Ziel` setzt das Ergebnis in den Inhalt von `zustand` ein, durch neues Zusammensetzen mit `[ordered]@{}`, weil der eingeschränkte Sprachmodus fremde Objekte nicht ändern lässt
- Fehlt die eigene Abweichung, gilt deren Grund. Fehlt `PSEndTime` oder `Uhr`: «Uhrzeit liess sich nicht vergleichen». In beiden Fällen steht `Uhr` in `NichtLesbar`, der Bereich ist `teilweise`

- [ ] **Step 1:** Tests: System 120 s vor, Verwaltungsserver 30 s nach → +90; Antwort erst 10 Minuten nach dem Ende abgeholt → Ergebnis gleich; Domänencontroller antwortet nicht → Grund und `null`; Antwort ohne `Uhr` → Grund; auf dem anderen System kein Aufruf von `adsi`; «Dieser Server» → eigene Abweichung; Domänencontroller bei 20 Systemen nur einmal gefragt
- [ ] **Step 2:** `bash tests/sammler.sh` rot, umsetzen, grün. Commit

### Task 3: App rechnet, Regeln SYS-001 bis SYS-005

**Files:** Create `Zustand.cs`, `regeln/zustand/SYS-001.yaml` bis `SYS-005.yaml`. Modify `RegelLader.cs` (`Bereiche`, `LiesZiele`), `Bewerter.cs`, `Gruende.cs`, `Akten/Uebersicht.cs`, `Berichte/Berichtsinhalt.cs` und `01-grundlagen.js` (Name «Zustand»), `listen/aufgaben.yaml`, `regeln/STAND`, `regeln/LIESMICH.md`. Test `ZustandTests.cs`, `EinstellungsregelnTests.cs`, `RegelLaderTests.cs`, `GruendeTests.cs`, `UebersichtTests.cs`, `SammlerVertragTests.cs`

**Interfaces, Produces:**

```csharp
public sealed record Laufwerkszeile(string System, string Laufwerk, long GroesseMB, long FreiMB, int FreiProzent);
public sealed record Uhrzeile(string System, int Sekunden);                       // negativ: geht nach
/// Von, Bis: ältester und neuster Zeitpunkt des Lesens. Laufwerke nur bei SYS-001 und SYS-002, Uhren nur bei SYS-004
public sealed record Zustandsbild(DateTime? Von, DateTime? Bis, IReadOnlyList<Laufwerkszeile> Laufwerke, IReadOnlyList<Uhrzeile> Uhren);
public static class Zustand
{
    public const string Bereich = "zustand";
    public static SystemDaten Ergaenze(SystemDaten s);                             // Worker und Server
    public static Zustandsbild? Bild(Regel regel, IReadOnlyList<SystemDaten> systeme);
}
// Ergebnis: public Zustandsbild? Zustand { get; init; }                           // fehlt, wenn leer
```

`Ergaenze` fügt im Bereich `zustand` an: `System/FreiProzent`, `Andere/Anzahl`, `Andere/FreiProzent` (kleinster Wert), `Uhr/Betrag`, `Auslagerung/Fest` (alle Dateien fest und mindestens eine), `Auslagerung/HoechstProzent` (grösster Wert). Freier Platz wird abgerundet, Belegung aufgerundet, auf ganze Prozent. `NichtLesbar` gilt auch für die gerechneten Werte: `Laufwerke` sperrt `System` nur, wenn das Systemlaufwerk fehlt, `Andere` immer.

| Regel | Pfad, Vergleich | nur_wenn | gilt für | Schwere, Aufwand | erfahrungswert |
|---|---|---|---|---|---|
| SYS-001 Laufwerk C ist fast voll | `zustand/System/FreiProzent` mindestens 10 | – | beide | mittel, klein | nein |
| SYS-002 Anderes Laufwerk ist fast voll | `zustand/Andere/FreiProzent` mindestens 10 | `Andere/Anzahl` mindestens 1 | citrix-worker | mittel, klein | ja |
| SYS-003 Neustart steht aus | `zustand/Neustart/Aussteht` gleich false | – | beide | mittel, klein | nein |
| SYS-004 Uhrzeit weicht ab | `zustand/Uhr/Betrag` hoechstens 60 | `version/Geraet/InDomaene` gleich true | beide | hoch, klein | ja |
| SYS-005 Auslagerungsdatei war fast voll | `zustand/Auslagerung/HoechstProzent` hoechstens 90 | `Auslagerung/Fest` gleich true | beide | tief, klein | ja |

- Quelle und Stand aus dem Konzept, vor dem Eintragen nochmals lesen. Jede Regel nennt `schritte` (2 bis 4), `risiko`, `pruefbefehl`, `anzeige`. Eine Anleitung mit Häkchen folgt mit Paket 3 der Anleitungen, das alle Regeln zu Einstellungen abdeckt
- SYS-003 nennt beide Wege: neu starten, oder bei Workern aus einem Abbild das Abbild nach den Updates neu starten und neu verteilen. SYS-002 nennt den Schreibpuffer von Citrix Provisioning als möglichen Grund. SYS-004 nennt die Zeitquelle der Domäne und des Hypervisors
- Aufgaben: `speicherplatz` (SYS-001, SYS-002), `neustart` (SYS-003), `uhrzeit` (SYS-004) neu, SYS-005 zur bestehenden `speicher`
- «Bereich zustand wurde nicht gelesen» zählt als `Grundart.AlterSammler`
- `Uebersicht` und Berichte zeigen den Bereich nur, wenn die Bewertung Regeln dazu enthält, wie bei `Programmpruefung.Bereich`

- [ ] **Step 1:** Tests schreiben: 9,9 % frei → 9, abweichend; 10,0 % → erfüllt; 90,4 % belegt → 91, abweichend; 90,0 % → erfüllt; Uhr -73 → abweichend, 60 → erfüllt; ohne Domäne → nicht anwendbar; Uhr nicht lesbar → nicht prüfbar mit Grund; D: gesperrt → SYS-001 erfüllt, SYS-002 nicht prüfbar; nur C: → SYS-002 nicht anwendbar; verwaltete oder keine Auslagerungsdatei → nicht anwendbar; ein Laufwerk als Einzelwert statt Liste (PowerShell 5.1); Grösse 0 oder negativ, Text statt Zahl → nicht prüfbar, kein Absturz; `Altes_ZIP_nennt_den_aelteren_Sammler`; `Alter_Bericht_behaelt_seine_Pruefsumme`; Anzahl Regeln zu Einstellungen um fünf höher, für Server zusätzlich SYS-001, 003, 004, 005
- [ ] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --filter "Zustand|Einstellungsregeln|RegelLader|Gruende|Uebersicht|Aufgaben|Berichtsinhalt"` rot, umsetzen, grün. Commit

### Task 4: Hinweis bei Abstürzen und Unterschiede

**Files:** Create `Zustandsbezug.cs`. Modify `Bewerter.cs` (nach allen Regeln), `Auswertungen/Unterschiede.cs`. Test `ZustandsbezugTests.cs`, `UnterschiedeTests.cs`, `AngabenTests.cs`

**Interfaces, Consumes:** `Ergebnis`, `Zustand.Bereich`. **Produces:**

```csharp
/// Betroffen: Systeme mit dem Ereignis, die auch hier abweichen. OhneEreignis: geprüfte Systeme ohne das Ereignis, davon Auch ebenfalls auffällig
public sealed record Zustandshinweis(string RegelId, string Titel, IReadOnlyList<Einzelwert> Betroffen, int OhneEreignis, int Auch);
public sealed record Einzelwert(string System, string Gelesen);
public sealed record Speichergruppe(int GB, IReadOnlyList<string> Systeme);
public sealed record Zustandsbezug(DateTime? Von, DateTime? Bis, IReadOnlyList<Zustandshinweis> Hinweise, IReadOnlyList<Speichergruppe> Arbeitsspeicher);
public static class Zustandsbezuege { public static IReadOnlyList<Ergebnis> Verbinde(IReadOnlyList<Ergebnis> alle, IReadOnlyList<SystemDaten> systeme); }
// Ergebnis: public Zustandsbezug? Zustandsbezug { get; init; }                    // bei Ereignissen
// Ergebnis: public IReadOnlyList<Verweis>? ZustandBei { get; init; }              // bei SYS-Regeln, Gegenrichtung
```

- `Application Error/1000` und `Microsoft-Windows-Resource-Exhaustion-Detector/2004` prüfen freien Platz auf C und Auslagerungsdatei. Erkannt werden die Regeln am Pfad, nicht an der Kennung
- Nur wenn der Ereignisbefund abweicht und mindestens ein System mit dem Ereignis auch dort abweicht. Sonst fehlt das Feld
- `Arbeitsspeicher` nur bei 2004 und nur, wenn sich die Grössen unterscheiden. Auf ganze GB gerundet
- Rollen bleiben getrennt: Die Regel für Worker vergleicht mit Workern, die für Server mit Servern
- `Unterschiede`: Bereich `zustand`, Titel «Arbeitsspeicher», einziges Merkmal «Arbeitsspeicher», ganze GB. Laufwerke, Uhr und Neustart ändern sich laufend und fehlen

- [ ] **Step 1:** Tests: Absturz und volles C auf demselben Worker → Hinweis, 5 ohne Absturz, 0 davon auffällig; volles C nur auf einem Worker ohne Absturz → kein Hinweis; alle Worker voll → Hinweis mit `Auch` = 5; Platz nicht gelesen → kein Hinweis und nicht unter `OhneEreignis`; Server und Worker gemischt; Gegenrichtung nennt den Absturz; Unterschied 16 und 32 GB; 32 767 und 32 768 MB gleich; `Zustand_geht_nicht_an_die_KI` (Angaben vor und nach Zugabe von `zustand` gleich)
- [ ] **Step 2:** `dotnet test … --filter "Zustandsbezug|Unterschiede|Angaben|Bewerter"` rot, umsetzen, grün. Commit

### Task 5: Oberfläche und Demo

**Files:** Create `04-zustandsbefund.js`. Modify `index.html`, `04-einstellungsbefund.js`, `04-ereignisbefund.js`, `app.css`, `Api/BefundApi.cs` (drei neue Felder), `Demo/DemoDaten.cs` (Ordner `zustand` dazu), `demo/daten/muster-ag.json`. Test `tests/ui/durchlauf.js`, `DemoTests.cs`

**Interfaces, Produces:** `zustandsansicht(x)` für SYS-Befunde, `zustandshinweis(akte, x)` für Ereignisbefunde

- SYS-001 und SYS-002 nach Bild 1: System, Balken, «3 %, 3,8 von 127 GB», Vorgabe. SYS-002 zusätzlich mit Laufwerk. Gleiche Werte in einer Zeile wie in `vergleichstabelle`. Der Balken ist Schmuck, der Wert steht als Text daneben
- SYS-004: «geht 73 Sekunden nach». Alle SYS-Befunde: «Gelesen am 04.01.2027 um 09:12, ein Moment und kein Verlauf», bei mehreren Zeitpunkten «zwischen … und …»
- Gegenrichtung als «Hängt vielleicht zusammen» mit Link
- Hinweis nach Bild 2 vor den nächsten Schritten: Titel «Auffällig an CTX-W003 beim Lesen», je Hinweis ein Satz mit Link, darunter der Vergleich und «Möglicherweise beteiligt, nicht bewiesen: Wie es im Moment des Absturzes war, ist nicht bekannt.» Vergleich: `Auch` = 0 «Auf den 5 Workern ohne diesen Absturz ist das unauffällig», sonst «Auch 4 von 5 Workern ohne diesen Absturz sind auffällig, das spricht eher dagegen», ohne Vergleich «Ein Vergleich fehlt, kein Worker ohne diesen Absturz ist gelesen»

- [ ] **Step 1:** Durchlauf ergänzen: SYS-001 öffnen, Zeitpunkt, Text und Link prüfen, zum Absturz springen, Hinweis und Link zurück; Laufwerk und System mit HTML im Namen bleiben Text; bei 390 Pixeln kein waagrechtes Scrollen
- [ ] **Step 2:** `cd tests/ui && node durchlauf.js` rot, umsetzen, grün. Bilder bei 1280 und 390 Pixeln mit den Mockups vergleichen. Commit

### Task 6: Abschluss

**Files:** Modify `README.md` und `docs/bilder/`, falls betroffen, `docs/ABNAHME.md`. Create `/mnt/project-files/sammler/fleXunite-Sammler-<Version>.zip`

- [ ] `docs/ABNAHME.md`, am echten System zu prüfen: ausstehender Neustart gegen die Anzeige von Windows Update; Abweichung der Uhr gegen `w32tm /query /status`, zentral und direkt; Dauer des Bereichs
- [ ] Dauerauftrag «Bei jeder Änderung der App prüfen»: Ist der Abdeckungstest aus PR 51 in main, gilt er auch für `zustand`. Sind durch die neuen Daten weitere Regeln fällig oder bestehende anzupassen? Ergebnis im Pull Request nennen
- [ ] Einmal ganz, Ausgabe in Dateien: `dotnet test tests/AssessmentAssistent.Tests -c Release`, `bash tests/sammler.sh`, `node durchlauf.js`. Erwartet: 0 fehlgeschlagen
- [ ] Commit, Push, Pull Request. Die fünf Regeln mit Text und Quelle Guy zur fachlichen Bestätigung vorlegen, Merge per Karte. An die unabhängige Prüfung erinnern
