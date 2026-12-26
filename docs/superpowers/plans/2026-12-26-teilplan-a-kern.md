# Teilplan A: Regeln, Akte, Befundliste und Demo-Modus (Etappen 1 bis 3)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Eine lokale App, die ein Sammler-ZIP einliest, nach Regeldateien bewertet und die Befunde bearbeitbar zeigt, mit Demo-Modus.

**Architecture:** Der Vergleich ist eine reine Funktion ohne Zugriff auf Datenbank, Uhr oder Netz. Der Import liest das ZIP nur im Speicher und legt die Rohdaten in SQLite ab. Die Oberfläche ist HTML, CSS und JavaScript ohne Bauschritt und spricht mit einer JSON-Schnittstelle.

**Tech Stack:** .NET 10, ASP.NET Core Minimal API, SQLite, YamlDotNet, xUnit, Playwright für den Durchlauf im Browser.

**Spec:** `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`, dazu `docs/superpowers/plans/2026-12-26-gesamtplan.md` Abschnitt 4 (ZIP-Format und Projektmappe)

## Global Constraints

- Zielversion `net10.0`. Pakete: `Microsoft.Data.Sqlite` 10.0.16, `SQLitePCLRaw.bundle_e_sqlite3` 2.1.14, `YamlDotNet` 18.1.2, `xunit` 2.9.3, `xunit.runner.visualstudio` 2.8.2, `Microsoft.NET.Test.Sdk` 18.13.0, `Microsoft.AspNetCore.Mvc.Testing` 10.0.16.
- Namensraum `AssessmentAssistent`. Bezeichner deutsch, ohne Umlaute. Texte für Benutzer mit Umlauten, ss statt ß und «».
- Der Vergleich ist reine Logik ohne KI. Gleiche Eingabe, gleicher Regelstand und gleiche Einstellungen ergeben das gleiche Ergebnis.
- Ohne `quelle` und `geprueft_am` wird eine Regel nicht geladen.
- Lieber «nicht prüfbar» als geraten.
- Ergebnisse heissen genau: erfüllt, abweichend, nicht prüfbar, nicht anwendbar. Schwere: hoch, mittel, tief.
- Schwere immer mit Wort, nicht nur mit Farbe. Datum der Daten und Regelstand stehen immer oben.
- Die App hört nur auf `127.0.0.1`, Port 5090, und baut in den Etappen 1 bis 3 keine Verbindung nach aussen auf. Docker und Updates folgen in 3b und 3c.
- Nur erfundene Daten in Repository, Tests und Bildschirmfotos. Keine Geheimnisse.
- Gestaltung nach `docs/mockups/app/`: Grün `#92D93F`, dunkel, Schrift Inter (Lizenz OFL, liegt im Programm).

## Review Focus

1. PowerShell 5.1 schreibt JSON mit BOM: Die Datei wird trotzdem gelesen (Aufgabe 6).
2. PowerShell macht aus einer Liste mit einem Eintrag teils einen Einzelwert: `enthaelt` und `anzahl` behandeln ihn als Liste mit einem Eintrag (Aufgabe 3).
3. `Compress-Archive` unter PowerShell 5.1 schreibt Pfade mit umgekehrtem Schrägstrich: Der Import nimmt beide Formen (Aufgabe 6).
4. Defender-Ausschlüsse ohne Administratorrechte: «nicht prüfbar» statt «fehlt» (Aufgabe 3).
5. Dasselbe System wird ein zweites Mal eingelesen: Der neue Stand ersetzt den alten, nichts zählt doppelt (Aufgabe 7).

---

# Etappe 1: Regelformat und Vergleich (Branch `etappe-1-regeln`)

### Task 1: Grundgerüst

**Files:**
- Create: `AssessmentAssistent.slnx`, `.gitignore`, `src/AssessmentAssistent/AssessmentAssistent.csproj`, `src/AssessmentAssistent/Program.cs`, `src/AssessmentAssistent/Datenordner.cs`, `src/AssessmentAssistent/NurLokal.cs`, `.github/workflows/test.yml`
- Test: `tests/AssessmentAssistent.Tests/AssessmentAssistent.Tests.csproj`, `tests/AssessmentAssistent.Tests/AppFactory.cs`, `tests/AssessmentAssistent.Tests/GrundgeruestTests.cs`

**Interfaces:**
- Produces: `static class Datenordner { static string Standard(); }`, `AppFactory : WebApplicationFactory<Program>` mit `string Ordner` und `HttpClient Client()`, `GET /api/zustand` → `{ "bereit": true, "demo": false }`

- [x] **Step 1: Test schreiben**

```csharp
[Fact] public async Task Zustand_meldet_bereit()
{
    var j = await app.Client().GetFromJsonAsync<JsonElement>("/api/zustand");
    Assert.True(j.GetProperty("bereit").GetBoolean());
}
[Fact] public async Task Fremder_Host_wird_abgelehnt()
{
    var r = new HttpRequestMessage(HttpMethod.Get, "/api/zustand"); r.Headers.Host = "boese.example";
    Assert.Equal(HttpStatusCode.BadRequest, (await app.Client().SendAsync(r)).StatusCode);
}
[Fact] public async Task Schreiben_von_fremder_Seite_wird_abgelehnt()
{
    var r = new HttpRequestMessage(HttpMethod.Post, "/api/akten") { Content = JsonContent.Create(new { name = "Muster AG" }) };
    r.Headers.Add("Origin", "https://boese.example");
    Assert.Equal(HttpStatusCode.Forbidden, (await app.Client().SendAsync(r)).StatusCode);
}
```

- [x] **Step 2: Test laufen lassen.** `dotnet test tests/AssessmentAssistent.Tests` → schlägt fehl, `Program` fehlt
- [x] **Step 3: Umsetzen**
  - Datenordner: Windows `%LOCALAPPDATA%\AssessmentAssistent`, Mac `~/Library/Application Support/AssessmentAssistent`. Der Konfigurationswert `Datenordner` übersteuert ihn. Auf dem Mac Rechte 0700
  - Kestrel bindet fest an `IPAddress.Loopback`, Port 5090. `NurLokal` ist die erste Middleware: Host nur `localhost` oder `127.0.0.1`, sonst 400. Bei allen Methoden ausser GET und HEAD muss ein vorhandener `Origin` zum eigenen Host passen, sonst 403
  - Antwortkopf `Content-Security-Policy: default-src 'self'`
  - `test.yml`: bei Pull Requests und auf `main`, `ubuntu-latest`, .NET 10.0.x, `dotnet test`, dazu die Prüfung auf unsichere Pakete wie in Release Master. `permissions: contents: read`
- [x] **Step 4: Test laufen lassen** → 3 Tests grün
- [x] **Step 5: Commit** `feat: Grundgerüst der App, nur lokal erreichbar`

### Task 2: Regeldateien laden

**Files:**
- Create: `src/AssessmentAssistent/Regeln/Regel.cs`, `src/AssessmentAssistent/Regeln/RegelLader.cs`, `regeln/STAND` (Inhalt `0.1`), `regeln/LIESMICH.md` (Aufbau einer Regel)
- Modify: `src/AssessmentAssistent/AssessmentAssistent.csproj` (Ordner `regeln/` neben das Programm kopieren)
- Test: `tests/AssessmentAssistent.Tests/RegelLaderTests.cs`

**Interfaces:**
- Produces:

```csharp
public enum Schwere { Hoch, Mittel, Tief }
public enum Vergleich { Gleich, Mindestens, Hoechstens, Enthaelt, Fehlt, Anzahl }
public sealed record Bedingung(IReadOnlyList<string> Pfade, Vergleich Vergleich, IReadOnlyList<string> Sollwerte);
public sealed record Regel(string Id, string Titel, string Bereich, string GiltFuer, Bedingung Pruefung, Bedingung? NurWenn,
    string? Standardwert, Schwere Schwere, string Begruendung, string Massnahme, string Quelle, DateOnly GeprueftAm, bool Erfahrungswert);
public sealed record Regelfehler(string Datei, string Grund);
public sealed record Regelsatz(string Stand, IReadOnlyList<Regel> Regeln, IReadOnlyList<Regelfehler> Fehler);
public static class RegelLader
{
    public static Regelsatz Laden(string ordner);
    public static IReadOnlyList<Regel> Veraltet(Regelsatz satz, DateOnly heute, int warnfristTage);
}
```

- [x] **Step 1: Tests schreiben.** Hilfsmethode `Schreibe(string yaml)` legt eine Datei im Testordner an, `Gueltig` ist die Regel FSL-001 aus Konzept Abschnitt 8 mit `pfad: fslogix/HKLM\SOFTWARE\FSLogix\Profiles/Enabled`, `sollwert: 1`, `quelle: https://example.com/quelle`.

| Test | Erwartung |
|---|---|
| `Gueltige_Regel_wird_geladen` | `Id == "FSL-001"`, `Schwere.Hoch`, `Sollwerte == ["1"]`, `GeprueftAm == 2026-12-26` |
| `Ohne_Quelle_wird_nicht_geladen` | 0 Regeln, Fehler «Quelle fehlt» |
| `Ohne_Pruefdatum_wird_nicht_geladen` | 0 Regeln, Fehler «Prüfdatum fehlt» |
| `Quelle_muss_https_sein` | `http://` und Text ohne Adresse ergeben «Quelle ist keine https-Adresse» |
| `Doppelte_Id_ist_ein_Fehler` | Beide Dateien nicht geladen, Fehler «Regel-ID FSL-001 ist doppelt» |
| `Unbekanntes_Feld_ist_ein_Fehler` | `schwehre: hoch` ergibt einen Fehler mit dem Feldnamen |
| `Kaputte_Datei_stoppt_die_uebrigen_nicht` | 1 Regel und 1 Fehler |
| `Pfad_und_Sollwert_duerfen_Listen_sein` | 2 Pfade, 2 Sollwerte |
| `Reihenfolge_ist_nach_Id` | Dateien `b.yaml` (DEF-002) und `a.yaml` (FSL-001) ergeben DEF-002, FSL-001 |
| `Veraltet_ab_Tag_181` | Bei 180 Tagen nicht veraltet, bei 181 Tagen veraltet |

- [x] **Step 2: Test laufen lassen** → schlägt fehl
- [x] **Step 3: Umsetzen.** Alle Werte als Text lesen, damit `2.9` nicht zu einer Zahl wird. Erlaubte Bereiche: `fslogix, defender, version, ereignis, ad, entra`. Erlaubt für `gilt_fuer`: `citrix-worker, verwaltungsserver, entra-id`. Sortiert nach ID mit `StringComparer.Ordinal`
- [x] **Step 4: Test laufen lassen** → grün
- [x] **Step 5: Commit** `feat: Regeldateien laden und prüfen`

### Task 3: Eine Regel für ein System prüfen

**Files:**
- Create: `src/AssessmentAssistent/Regeln/SystemDaten.cs`, `src/AssessmentAssistent/Regeln/Pruefer.cs`
- Test: `tests/AssessmentAssistent.Tests/PrueferTests.cs`

**Interfaces:**
- Consumes: `Regel`, `Bedingung` aus Task 2
- Produces:

```csharp
public enum Status { Erfuellt, Abweichend, NichtPruefbar, NichtAnwendbar }
public sealed record Bereichsstand(string Status, string Grund, IReadOnlyList<string> NichtLesbar);
public sealed record SystemDaten(string System, string Modus,
    IReadOnlyDictionary<string, Bereichsstand> Bereiche, IReadOnlyDictionary<string, JsonElement> Daten);
public sealed record Einzelergebnis(string System, Status Status, string Gelesen, string Grund);
public static class Pruefer { public static Einzelergebnis Pruefe(Regel regel, SystemDaten daten); }
```

Ein Pfad beginnt mit dem Bereich, danach folgen Schritte mit `/`: `defender/Einstellungen/ExclusionExtension`. Gross- und Kleinschreibung zählt nicht.

**Reihenfolge der Entscheidung**, erster Treffer gilt:

1. Bereich «nicht gelesen» oder nicht vorhanden → nicht prüfbar, Grund aus `Bereichsstand`
2. `NurWenn` trifft nicht zu → nicht anwendbar. Lässt sich `NurWenn` nicht prüfen → nicht prüfbar
3. Pfad steht in `NichtLesbar` → nicht prüfbar, «Einstellung war nicht lesbar»
4. Einstellung fehlt und der Bereich ist «teilweise» → nicht prüfbar
5. Einstellung fehlt, Vergleich `Fehlt` → erfüllt
6. Einstellung fehlt, `Standardwert` vorhanden → mit dem Standardwert vergleichen, Gelesen «nicht gesetzt, Standard X»
7. Einstellung fehlt → nicht prüfbar, «Einstellung ist nicht gesetzt»
8. Vergleichen

| Vergleich | Erfüllt, wenn |
|---|---|
| `Gleich` | Text gleich ohne Gross- und Kleinschreibung, ganze Zahlen nach Wert, `true` und `false` als Text. Bei mehreren Sollwerten genügt einer |
| `Mindestens`, `Hoechstens` | Zahl oder Version mit Punkten, Abschnitt für Abschnitt als Zahl, fehlende Abschnitte zählen 0. Sonst nicht prüfbar, «Wert ist nicht vergleichbar» |
| `Enthaelt` | Alle Sollwerte stehen in der Liste |
| `Fehlt` | Mit Sollwert: Keiner steht in der Liste. Ohne Sollwert: Die Einstellung ist nicht gesetzt |
| `Anzahl` | Sollwert `<=2`, `>=1` oder `3` passt zur Anzahl Einträge |

- [x] **Step 1: Tests schreiben**

```csharp
[Theory]
[InlineData(Vergleich.Gleich, "1", "1", Status.Erfuellt)]
[InlineData(Vergleich.Gleich, "true", "True", Status.Erfuellt)]
[InlineData(Vergleich.Gleich, "0", "1", Status.Abweichend)]
[InlineData(Vergleich.Mindestens, "\"2.9.10\"", "2.9.9", Status.Erfuellt)]
[InlineData(Vergleich.Mindestens, "\"26200.10005\"", "26200.9999", Status.Erfuellt)]
[InlineData(Vergleich.Mindestens, "\"unbekannt\"", "2.9", Status.NichtPruefbar)]
[InlineData(Vergleich.Hoechstens, "200", "180", Status.Abweichend)]
[InlineData(Vergleich.Enthaelt, "[\".vhd\",\".VHDX\"]", ".vhdx", Status.Erfuellt)]
[InlineData(Vergleich.Enthaelt, "\".vhdx\"", ".vhdx", Status.Erfuellt)]
[InlineData(Vergleich.Enthaelt, "[]", ".vhdx", Status.Abweichend)]
[InlineData(Vergleich.Fehlt, "[\"C:\\\\\"]", "C:\\", Status.Abweichend)]
[InlineData(Vergleich.Anzahl, "\"einer\"", "<=2", Status.Erfuellt)]
[InlineData(Vergleich.Anzahl, "[1,2,3]", "<=2", Status.Abweichend)]
public void Vergleiche(Vergleich v, string json, string soll, Status erwartet)
    => Assert.Equal(erwartet, Pruefer.Pruefe(RegelMit(v, soll), DatenMit(json)).Status);
```

Dazu je ein Test pro Zeile der Reihenfolge 1 bis 7, darunter `Verborgene_Ausschluesse_sind_nicht_pruefbar`: Bereich «teilweise», `NichtLesbar = ["Einstellungen/ExclusionPath"]` ergibt `NichtPruefbar`, nicht `Abweichend`. Und `Erster_vorhandener_Pfad_zaehlt`: Von zwei Pfaden ist nur der zweite gesetzt, sein Wert gilt.

- [x] **Step 2: Test laufen lassen** → schlägt fehl
- [x] **Step 3: Umsetzen** nach Reihenfolge und Tabelle
- [x] **Step 4: Test laufen lassen** → grün
- [x] **Step 5: Commit** `feat: Regel gegen gelesene Daten prüfen`

### Task 4: Alle Regeln über alle Systeme bewerten, drei Befunde vorschlagen

**Files:**
- Create: `src/AssessmentAssistent/Regeln/Bewerter.cs`
- Test: `tests/AssessmentAssistent.Tests/BewerterTests.cs`

**Interfaces:**
- Consumes: `Pruefer.Pruefe`, `Regelsatz`
- Produces:

```csharp
public sealed record Ergebnis(Regel Regel, Status Status, string Gelesen, string Grund, int Betroffen, int Geprueft,
    IReadOnlyList<Einzelergebnis> Einzeln);
public static class Bewerter
{
    public static IReadOnlyList<Ergebnis> Bewerte(Regelsatz satz, IReadOnlyList<SystemDaten> systeme);
    public static IReadOnlyList<Ergebnis> Vorschlag(IEnumerable<Ergebnis> ergebnisse, IReadOnlySet<string> akzeptiert);
}
```

Zusammenfassen: Ein System weicht ab → abweichend. Sonst eines nicht prüfbar → nicht prüfbar. Sonst eines erfüllt → erfüllt. Sonst nicht anwendbar. `gilt_fuer` wählt den Modus: `citrix-worker` → `Worker`, `verwaltungsserver` → `Verwaltungsserver`, `entra-id` → `EntraId`.

- [x] **Step 1: Tests schreiben**

| Test | Erwartung |
|---|---|
| `Eine_Abweichung_genuegt` | 1 von 5 Workern weicht ab: abweichend, `Betroffen == 1`, `Geprueft == 5` |
| `Luecke_wird_nicht_zu_erfuellt` | 4 erfüllt, 1 nicht prüfbar: nicht prüfbar |
| `Fehlender_Modus` | Kein Worker-ZIP: nicht prüfbar, Grund «ZIP «Worker» fehlt» |
| `Verschiedene_Werte_werden_genannt` | Werte 0 und 2: Gelesen «0 (1 System), 2 (1 System)» |
| `Vorschlag_nach_Schwere_dann_Id` | mittel A-1, hoch C-1, hoch B-1, hoch D-1 ergibt B-1, C-1, D-1 |
| `Akzeptierte_werden_nicht_vorgeschlagen` | B-1 akzeptiert: C-1, D-1, A-1 |
| `Reihenfolge_der_Systeme_ist_egal` | Gleiche Systeme umgekehrt ergeben denselben serialisierten Text |

- [x] **Step 2: Test laufen lassen** → schlägt fehl
- [x] **Step 3: Umsetzen.** Systeme vor der Auswertung nach Name sortieren (`StringComparer.Ordinal`)
- [x] **Step 4: Test laufen lassen** → alle Tests grün
- [x] **Step 5: Commit** `feat: Bewertung über alle Systeme und Vorschlag der drei Befunde`, danach Pull Request für Etappe 1

---

# Etappe 2: Import und Akte (Branch `etappe-2-import`)

### Task 5: Datenbank und Akten

**Files:**
- Create: `src/AssessmentAssistent/Akten/Datenbank.cs`, `src/AssessmentAssistent/Akten/Schema.sql`, `src/AssessmentAssistent/Akten/Akten.cs`, `src/AssessmentAssistent/Api/AktenApi.cs`
- Test: `tests/AssessmentAssistent.Tests/AktenTests.cs`

**Interfaces:**
- Produces:

```csharp
public sealed class Datenbank(string datei) { public string Datei { get; } public bool IstDemo { get; init; } public void Anlegen(); public SqliteConnection Oeffnen(); }
public enum Aktenstand { ImportOffen, InBewertung, BerichtBereit, Abgeschlossen }
public sealed record Akte(long Id, string Name, Aktenstand Stand, DateTime Erstellt, DateTime? DatenVom);
public sealed class Akten(Datenbank db) { Akte Anlegen(string name); IReadOnlyList<Akte> Alle(); Akte? Finde(long id); void SetzeStand(long id, Aktenstand stand); void Loeschen(long id); }
```

- Schnittstelle: `GET /api/akten`, `POST /api/akten {name}`, `GET /api/akten/{id}`, `DELETE /api/akten/{id}`
- Tabellen: `akte`, `import` (Modus, SHA-256, Beginn, Tage, Zeitpunkt), `system` (Import, Name), `bereich` (Status, Grund, nicht lesbar), `rohdatei` (Pfad, Inhalt), `bewertung`, `ergebnis`, `bearbeitung`, `einstellung`. Alle Tabellen einer Akte hängen mit `ON DELETE CASCADE` an `akte`

- [ ] **Step 1: Tests schreiben**
  - `Anlegen_und_finden`: «Muster AG» hat den Stand `ImportOffen`
  - `Name_ist_eindeutig`: «muster ag» nach «Muster AG» ergibt 409, «Diesen Kunden gibt es schon.»
  - `Leerer_Name_wird_abgelehnt`: 400
  - `Name_mit_Sonderzeichen`: `O'Hara & Söhne <AG>` kommt unverändert zurück
  - `Loeschen_entfernt_alles`: Danach sind alle Tabellen mit Bezug zur Akte leer, und der Text «CTX-GEHEIM» steht weder in der Datenbankdatei noch in `-wal`
- [ ] **Step 2: Test laufen lassen** → schlägt fehl
- [ ] **Step 3: Umsetzen.** `PRAGMA foreign_keys=ON` und `secure_delete=ON` bei jeder Verbindung. Nach dem Löschen `wal_checkpoint(TRUNCATE)` und `VACUUM`
- [ ] **Step 4: Test laufen lassen** → grün
- [ ] **Step 5: Commit** `feat: Akten anlegen und vollständig löschen`

### Task 6: ZIP lesen und prüfen

**Files:**
- Create: `src/AssessmentAssistent/Import/SammlerZip.cs`
- Test: `tests/AssessmentAssistent.Tests/Erfunden/ZipBauer.cs`, `tests/AssessmentAssistent.Tests/SammlerZipTests.cs`

**Interfaces:**
- Consumes: `SystemDaten`, `Bereichsstand` aus Task 3
- Produces:

```csharp
public sealed record ZipInhalt(string Sha256, string Modus, DateTime Beginn, int Tage, bool Administrator,
    IReadOnlyList<SystemDaten> Systeme, IReadOnlyDictionary<string, byte[]> Dateien);
public sealed class ImportFehler(string meldung) : Exception(meldung);
public static class SammlerZip { public static ZipInhalt Lesen(Stream zip); }
// Test: erfundene ZIP-Dateien
public sealed class ZipBauer { ZipBauer Modus(string m); ZipBauer Bereich(string system, string bereich, object daten, string status = "gelesen", string grund = "", params string[] nichtLesbar); ZipBauer MitBom(); ZipBauer MitRueckstrich(); byte[] Bauen(); }
```

- [ ] **Step 1: Tests schreiben**

| Test | Erwartung |
|---|---|
| `Gueltiges_ZIP` | Modus `Worker`, 2 Systeme, Bereich `defender` lesbar |
| `Falsche_Pruefsumme` | Ein Byte geändert: «Die Prüfsumme von systeme/CTX-W001/defender.json stimmt nicht. Das ZIP wurde nicht importiert.» |
| `Datei_ohne_Pruefsumme`, `Pruefsumme_ohne_Datei` | Beide werden abgelehnt |
| `JSON_mit_BOM` | Wird gelesen, die Prüfsumme gilt für die Bytes mit BOM |
| `Pfade_mit_Rueckstrich` | Wird gelesen |
| `Pfad_nach_aussen` | `../x`, `/x` und `C:\x` werden abgelehnt |
| `Neueres_Format` | `Format: 2`: «Dieses ZIP stammt von einem neueren Sammler. Bitte die App aktualisieren.» |
| `Kein_Sammler_ZIP` | Beliebiges ZIP und Textdatei: «Das ist kein ZIP des Sammlers.» |
| `Zu_gross` | Mehr als 500 MB entpackt oder mehr als 20'000 Dateien werden abgelehnt, gezählt beim Lesen und nicht nach Kopfzeile |
| `Nicht_gelesen_bleibt_sichtbar` | Bereich ohne Datei, aber mit Status «nicht gelesen» und Grund |

- [ ] **Step 2: Test laufen lassen** → schlägt fehl
- [ ] **Step 3: Umsetzen.** Nur im Speicher, nichts auf die Platte entpacken. Für `Zu_gross` nimmt `Lesen` die Grenzen als optionale Parameter, damit der Test klein bleibt
- [ ] **Step 4: Test laufen lassen** → grün
- [ ] **Step 5: Commit** `feat: ZIP des Sammlers lesen und Prüfsummen prüfen`

### Task 7: Import in eine Akte

**Files:**
- Create: `src/AssessmentAssistent/Import/Importe.cs`, `src/AssessmentAssistent/Api/ImportApi.cs`
- Test: `tests/AssessmentAssistent.Tests/ImportTests.cs`

**Interfaces:**
- Consumes: `SammlerZip.Lesen`, `Akten`
- Produces:

```csharp
public sealed record Importergebnis(string Modus, int NeueSysteme, IReadOnlyList<string> Ersetzt, IReadOnlyList<string> FehlendeModi);
public sealed class Importe(Datenbank db)
{
    public Importergebnis Importieren(long akteId, ZipInhalt zip, bool ersetzen);
    public IReadOnlyList<SystemDaten> Daten(long akteId);
}
```

- Schnittstelle: `POST /api/akten/{id}/import?ersetzen=false` als Datei-Upload. Sind Systeme mit gleichem Modus schon vorhanden: 409 mit `{ "ersetzt": ["CTX-W001"] }`, die Oberfläche fragt nach und ruft mit `ersetzen=true` erneut auf

- [ ] **Step 1: Tests schreiben**
  - `Zwei_Modi_in_einer_Akte`: Worker und Verwaltungsserver ergeben zusammen alle Systeme, es fehlt «EntraId»
  - `Gleiches_ZIP_zweimal`: 409, «Dieses ZIP ist schon importiert.»
  - `Zweiter_Stand_ersetzt_den_ersten`: 5 Worker, danach CTX-W001 mit neuem Wert und `ersetzen=true`: weiterhin 5 Systeme, der neue Wert gilt
  - `Fehler_laesst_die_Akte_unveraendert`: Falsche Prüfsumme, danach gleich viele Zeilen wie vorher
  - `Abgeschlossene_Akte_nimmt_nichts_an`: 409
  - `Ohne_Worker_bleibt_Import_offen`: Nur «Verwaltungsserver» importiert ergibt `ImportOffen`, mit Worker danach `InBewertung`
- [ ] **Step 2: Test laufen lassen** → schlägt fehl
- [ ] **Step 3: Umsetzen** in einer Transaktion. Stand wechselt von `ImportOffen` zu `InBewertung`, sobald ein Worker-ZIP importiert ist (Annahme, passend zum Mockup der Startseite). Vorher wird nicht bewertet. `DatenVom` ist der älteste `Beginn` der geltenden Importe
- [ ] **Step 4: Test laufen lassen** → grün
- [ ] **Step 5: Commit** `feat: ZIP in eine Akte importieren`

### Task 8: Bewertung speichern

**Files:**
- Create: `src/AssessmentAssistent/Akten/Bewertungen.cs`, `src/AssessmentAssistent/Akten/Einstellungen.cs`
- Modify: `src/AssessmentAssistent/Api/AktenApi.cs`, `src/AssessmentAssistent/Program.cs`
- Test: `tests/AssessmentAssistent.Tests/BewertungenTests.cs`

**Interfaces:**
- Consumes: `Bewerter.Bewerte`, `Importe.Daten`, `RegelLader.Laden`
- Produces:

```csharp
public sealed record Schwellen(int MindestensWorker = 3, int MindestensAnzahl = 10, int WarnfristTage = 180);
public sealed class Einstellungen(Datenbank db) { public Schwellen Lesen(); public void Speichern(Schwellen s); }
public sealed record Bewertung(long Id, DateTime Am, string Regelstand, string RegelnSha256, Schwellen Schwellen, IReadOnlyList<Ergebnis> Ergebnisse);
public sealed class Bewertungen(Datenbank db) { public Bewertung Bewerten(long akteId, Regelsatz satz); public Bewertung? Aktuelle(long akteId); }
```

- Schnittstelle: `POST /api/akten/{id}/bewerten`, `GET /api/akten/{id}/befunde?status=&schwere=&bereich=&akzeptiert=` mit `{ datenVom, regelstand, zahlen, befunde }`

- [ ] **Step 1: Tests schreiben**
  - `Import_bewertet_sofort`: Nach dem Import eines Worker-ZIP liefert `/befunde` Ergebnisse
  - `Alte_Bewertung_bleibt_bei_neuen_Regeln`: Regel im Ordner ändern, App neu starten: Ergebnis und Regeltext unverändert, bis `bewerten` läuft
  - `Zweimal_bewerten_ergibt_dasselbe`: Serialisierte Ergebnisse gleich
  - `Schwellen_werden_mitgespeichert`: Schwelle auf 5 ändern, die alte Bewertung zeigt 3
  - `Zahlen_passen_zur_Liste`: Für jede Kombination aus Bereich und Status ist die Zahl gleich der Länge der gefilterten Liste
- [ ] **Step 2: Test laufen lassen** → schlägt fehl
- [ ] **Step 3: Umsetzen.** Die Bewertung speichert die vollständigen Regeln als JSON, nicht nur ihre IDs. Fehler beim Laden von Regeln liefert `GET /api/regeln` mit `{ stand, anzahl, veraltet, fehler }`
- [ ] **Step 4: Test laufen lassen** → grün
- [ ] **Step 5: Commit** `feat: Akte bewerten und Regelstand festhalten`, danach Pull Request für Etappe 2

---

# Etappe 3: Befundliste, Bearbeiten, Demo-Modus (Branch `etappe-3-befunde-demo`)

### Task 9: Befunde bearbeiten

**Files:**
- Create: `src/AssessmentAssistent/Akten/Bearbeitungen.cs`, `src/AssessmentAssistent/Api/BefundApi.cs`
- Test: `tests/AssessmentAssistent.Tests/BearbeitungenTests.cs`

**Interfaces:**
- Consumes: `Bewertungen.Aktuelle`, `Bewerter.Vorschlag`
- Produces:

```csharp
public sealed record Bearbeitung(string RegelId, string? Titel, string? Begruendung, string? Massnahme, string? AkzeptiertWeil, string? AkzeptiertBeiWert);
public sealed class Bearbeitungen(Datenbank db)
{
    public void Speichern(long akteId, string regelId, string? titel, string? begruendung, string? massnahme);
    public void Akzeptieren(long akteId, string regelId, string weil);
    public void AkzeptierenAufheben(long akteId, string regelId);
    public void Waehlen(long akteId, IReadOnlyList<string> regelIds);
    public IReadOnlyList<string> Gewaehlt(long akteId);   // leer: noch nichts gewählt, es gilt der Vorschlag
}
```

- Schnittstelle: `PUT /api/akten/{id}/befunde/{regelId}`, `PUT` und `DELETE .../akzeptiert`, `PUT /api/akten/{id}/auswahl { regelIds }`

- [ ] **Step 1: Tests schreiben**
  - `Text_ueberlebt_neue_Bewertung`
  - `Akzeptieren_braucht_Begruendung`: Leerer Text ergibt 400
  - `Nur_Abweichungen_sind_akzeptierbar`: Ein erfüllter Befund ergibt 409
  - `Akzeptiert_verfaellt_bei_neuem_Wert`: Akzeptiert bei Wert 0, neuer Import mit Wert 2: Der Befund ist wieder offen, Hinweis «Der Wert hat sich seit der Annahme geändert»
  - `Hoechstens_drei_gewaehlt`: Vier IDs ergeben 400
  - `Akzeptierter_Befund_faellt_aus_der_Auswahl`
  - `Drei_gewaehlt_ergibt_Bericht_bereit`: Auch zwei oder einer, wenn es nicht mehr offene Abweichungen gibt. Wird die Auswahl geleert, gilt wieder `InBewertung`
- [ ] **Step 2: Test laufen lassen** → schlägt fehl
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4: Test laufen lassen** → grün
- [ ] **Step 5: Commit** `feat: Befunde bearbeiten, akzeptieren und auswählen`

### Task 10: Oberfläche für Kunden, Import und Befunde

**Files:**
- Create: `src/AssessmentAssistent/wwwroot/index.html`, `app.css`, `js/01-grundlagen.js` (`h()`, `api()`), `js/02-rahmen.js` (Seitenleiste, Adressen), `js/03-kunden.js` (Liste, Import), `js/04-befunde.js`, `fonts/` (Inter mit OFL.txt), `bilder/` (Logo aus `docs/mockups/app/`)
- Test: `tests/ui/package.json`, `tests/ui/durchlauf.js`, `tests/ui/zip-erzeugen.js`

**Interfaces:**
- Consumes: alle Schnittstellen aus Task 5 bis 9
- Produces: Adressen `#/`, `#/akte/{id}`, `#/akte/{id}/befunde?status=&schwere=&bereich=`, `#/regeln`, `#/einstellungen`

- [ ] **Step 1: Durchlauf schreiben.** Playwright mit erfundenem ZIP: Kunde «Muster AG» anlegen, ZIP importieren, Befundliste öffnen, nach «Defender» filtern, Text ändern, einen Befund akzeptieren, drei wählen, zuletzt den Kunden mit Rückfrage löschen. Prüfungen:
  - Die Kopfzeile zeigt «Daten vom 26.12.2026 · Regelstand 0.1»
  - Jeder Befund in der Liste trägt das Wort hoch, mittel oder tief
  - «Nicht prüfbar» steht als Filter mit Zahl da, auch bei 0
  - Ein Kunde namens `<img src=x onerror=alert(1)>` erscheint als Text
  - Keine Anfrage geht an einen anderen Host als `127.0.0.1`
- [ ] **Step 2: Durchlauf starten.** `node tests/ui/durchlauf.js` → schlägt fehl, Seite fehlt
- [ ] **Step 3: Umsetzen** nach `docs/mockups/app/B3-befundliste.png`. Seitenleiste wie dort. Startseite in dieser Etappe nur eine Kundenliste mit Stand, das Dashboard folgt in Etappe 6. Leere Startseite: ein Satz und «ZIP importieren». Text nur über `textContent`, nie `innerHTML`. Nach «Bewusst akzeptieren» fragt ein Feld nach der Begründung
- [ ] **Step 4: Durchlauf starten** → grün. Bildschirmfoto der Befundliste neben das Mockup legen und vergleichen
- [ ] **Step 5: Commit** `feat: Oberfläche für Kunden, Import und Befundliste`. Den Durchlauf in `test.yml` ergänzen

### Task 11: Mockup Demo-Modus

**Files:**
- Create: `docs/mockups/app/demo-einstellungen.png`, `docs/mockups/app/demo-band.png`

- [ ] **Step 1: Zwei Bilder erstellen:** Einstellungen, Bereich «Demo-Modus», ausgeschaltet und eingeschaltet, sowie die Befundliste mit Band. Texte:
  - Band: «Demo-Modus: Alle Namen, Firmen und Zahlen sind erfunden. Ihre echten Akten sind unberührt.» und der Link «Demo-Modus beenden»
  - Knöpfe: «Demo-Modus einschalten», «Demo-Daten zurücksetzen», «Demo-Modus beenden»
  - Rückfrage beim Beenden: «Demo-Modus beenden? Alles, was in der Demo erfasst wurde, wird gelöscht.»
  - Die Farbe des Bands darf nicht mit Orange für «mittel» verwechselt werden
- [ ] **Step 2: Guy per Karte zur Freigabe vorlegen.** Task 12 kann parallel laufen, Task 13 wartet auf die Freigabe
- [ ] **Step 3: Commit** `docs: Mockup Demo-Modus`

### Task 12: Demo-Modus, Datenbank und Daten

**Files:**
- Create: `src/AssessmentAssistent/Demo/DemoModus.cs`, `src/AssessmentAssistent/Demo/DemoDaten.cs`, `src/AssessmentAssistent/Api/DemoApi.cs`, `demo/regeln/*.yaml` (mindestens 12 Beispielregeln: Defender, FSLogix, Versionen), `demo/daten/*.json`
- Modify: `src/AssessmentAssistent/Program.cs`, `src/AssessmentAssistent/AssessmentAssistent.csproj` (Ordner `demo/` ins Programm einbetten)
- Test: `tests/AssessmentAssistent.Tests/DemoTests.cs`

**Interfaces:**
- Consumes: `Datenbank`, `Importe.Importieren`, `Bewertungen.Bewerten`, `Bearbeitungen`
- Produces:

```csharp
public sealed class DemoModus(Datenbank echt, string datenordner)
{
    public Datenbank Echt { get; }
    public Datenbank Aktuell { get; }
    public bool Aktiv { get; }
    public DateTime? Seit { get; }
    public Datenbank Fuer(HttpContext ctx);   // bleibt während einer Anfrage dieselbe
    public void Fortsetzen();                 // beim Start der App
    public void Einschalten(); public void Zuruecksetzen(); public void Beenden();
}
public static class DemoDaten { public static void Fuellen(Datenbank demo); public static Regelsatz Regeln(); }
```

- Schnittstelle: `GET /api/demo`, `POST /api/demo/ein`, `/api/demo/zurueck`, `/api/demo/aus`. `GET /api/zustand` meldet `demo`
- Vorlage: `src/ReleaseMaster/DemoMode.cs`. Weglassen: Rollen, Audit-Trail, Links, Eintippen von «DEMO»

- [ ] **Step 1: Tests schreiben**
  - `Demo_laesst_echte_Daten_unberuehrt`: Echte Akte «Echt AG» anlegen, Hash über alle Tabellen ausser `einstellung` merken, einschalten, in der Demo eine Akte anlegen und eine löschen, beenden: Hash gleich, `/api/akten` zeigt nur «Echt AG»
  - `Demo_bringt_vier_Kunden`: Muster AG, Beispiel AG, Test AG, Demo GmbH mit den Ständen In Bewertung, Import offen, Bericht bereit, Abgeschlossen
  - `Demo_zeigt_alle_Ergebnisse`: Muster AG enthält jeden der vier Status und jede Schwere mindestens einmal
  - `Demo_ueberlebt_Neustart`: Neue `DemoModus`-Instanz auf demselben Ordner ist nach `Fortsetzen` aktiv, mit derselben Datei
  - `Halb_aufgebaute_Demo_wird_neu_gebaut`: Merker «vollständig» fehlt, `Fortsetzen` baut neu
  - `Beenden_loescht_die_Datei`: Kein `demo-*.db*` mehr im Ordner `demo`
  - `Beispielregeln_nur_in_der_Demo`: Ausserhalb liefert `/api/regeln` keine Regel mit ID-Anfang `DEMO-`
  - `Beispielregeln_sind_gekennzeichnet`: Jede Begründung endet auf «(Beispiel, keine geprüfte Regel)»
  - `Zuruecksetzen_stellt_den_Anfang_wieder_her`
- [ ] **Step 2: Test laufen lassen** → schlägt fehl
- [ ] **Step 3: Umsetzen.** `DemoDaten` baut aus `demo/daten` ZIP-Dateien im Format 1 und schickt sie durch `SammlerZip.Lesen` und `Importe.Importieren`. Der Merker «Demo an seit» steht in `einstellung` der echten Datenbank, das ist die einzige Änderung dort. Die Demo-Datenbank ohne Verbindungspool öffnen, damit Windows sie löschen kann. Alle Dienste erhalten die Datenbank über `DemoModus.Fuer`
- [ ] **Step 4: Test laufen lassen** → grün
- [ ] **Step 5: Commit** `feat: Demo-Modus mit eigener Datenbank und erfundenen Daten`

### Task 13: Demo-Modus in der Oberfläche

**Files:**
- Create: `src/AssessmentAssistent/wwwroot/js/05-einstellungen.js`
- Modify: `src/AssessmentAssistent/wwwroot/js/02-rahmen.js`, `src/AssessmentAssistent/wwwroot/app.css`, `tests/ui/durchlauf.js`

**Interfaces:**
- Consumes: `/api/demo` aus Task 12, freigegebenes Mockup aus Task 11

- [ ] **Step 1: Durchlauf ergänzen:** Unter Einstellungen einschalten, das Band steht auf Startseite, Befundliste und Einstellungen, Muster AG öffnen, zurücksetzen, beenden. Danach ist das Band weg und die echte Kundenliste wieder da
- [ ] **Step 2: Durchlauf starten** → schlägt fehl
- [ ] **Step 3: Umsetzen** nach dem Mockup. Nach jedem Umschalten zur Startseite wechseln und neu laden
- [ ] **Step 4: Alle Tests und den Durchlauf starten** → grün
- [ ] **Step 5: Commit** `feat: Demo-Modus in den Einstellungen`. `README.md` mit Start der App ergänzen (`dotnet run --project src/AssessmentAssistent`, dann `http://127.0.0.1:5090`). Pull Request für Etappe 3

---

## Abnahme von Teilplan A

- [ ] `dotnet test` und `node tests/ui/durchlauf.js` sind grün, auch im Pull Request
- [ ] Guy schaltet auf dem eigenen Gerät den Demo-Modus ein, öffnet Muster AG, wählt drei Befunde und beendet die Demo
- [ ] Teilplan B ist geschrieben und liegt zur Freigabe vor
