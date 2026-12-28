# Teilplan F: Präsentation, Übergabe, Auslieferung (Etappen 11 und 12)

> **Nachtrag 28.12.2026:** Der Leseschlüssel für Updates ist entfallen, das Repository ist öffentlich. Was hier dazu steht, gilt nicht mehr.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Der Berater zeigt dem Kunden eine Akte ohne andere Kundennamen, gibt eine Akte verschlüsselt an eine andere Person weiter, und die erste Version ist bereit für die Abnahme.

**Architecture:** Die Präsentation ist eine eigene Seite in einem eigenen Fenster mit einer einzigen, nur lesenden Abfrage. Sie lädt weder Kundenliste noch Menü. Eine weitergegebene Akte ist eine kleine SQLite-Datei mit genau einem Kunden, verschlüsselt mit einem Passwort. So gilt für ältere Dateien dieselbe Umstellung wie für die Datenbank.

**Tech Stack:** .NET 10, SQLite, HTML, CSS, JavaScript. Verschlüsselung aus .NET (AES-256-GCM, PBKDF2-SHA256). Keine neuen Pakete

**Spec:** `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`, Abschnitte 7, 10, 13, 14, 18 und 20

**Mockups (mit diesem Plan zur Freigabe):** `docs/mockups/app/praesentation.png` (ersetzt `B6-praesentation.png`), `akte-weitergeben.png`, `akte-einlesen.png`, `einstellungen-warnfrist.png`

**Lieferung:** zwei Pull Requests. Etappe 11: Tasks 1 bis 3. Etappe 12: Tasks 4 bis 9

## Global Constraints

- «Der Vergleich ist reine Logik ohne KI.»
- «Eigene Schwellenwerte immer als «Erfahrungswert fleXunite» ausweisen.»
- «Keine echten Kundendaten in Repository, Tests, Screenshots oder Chats. Nur erfundene Daten.» «Keine Geheimnisse im Repository.»
- Kontonamen stehen nie in der Präsentation, nie im Protokoll und gehen nie an den KI-Dienst
- Das Passwort einer Akte steht nie in Datenbank, Datei, Adresse, Protokoll oder Fehlermeldung
- GitHub-Leseschlüssel und KI-Schlüssel stehen nie in einer weitergegebenen Akte
- «Nicht prüfbar» steht immer sichtbar daneben. Nicht gelesen ist nie «in Ordnung»
- Keine neue Verbindung nach aussen. Die App verschickt die Datei nicht selbst
- Schweizer Rechtschreibung, die Oberfläche nutzt «Sie»

## Entscheide in diesem Plan (Annahmen, gelten mit der Freigabe als bestätigt)

| Punkt | Entscheid | Grund |
|---|---|---|
| Fenster der Präsentation | Eigenes Fenster ohne Menü. «Präsentation beenden» schliesst es | «Zurück» im Browser führt sonst zur Kundenliste. Das Fenster der App bleibt daneben offen: Beim Teilen des Bildschirms nur das Präsentationsfenster teilen |
| Inhalt | Gewählte Befunde, Bereiche, Stabilität, bewusst akzeptierte Abweichungen mit Begründung | Konzept Abschnitt 10. Neu gegenüber dem Mockup `B6`: Stabilität und Ereignisse |
| Ohne Auswahl | Die Präsentation verlangt wie «Eine Seite» gewählte Befunde. Ohne Abweichungen steht «Keine offenen Abweichungen» | Ein Vorschlag der App gehört nicht ungeprüft vor den Kunden |
| Begründung zu akzeptierten Abweichungen | Der Kunde sieht den Text des Beraters wörtlich | Im Konzept so festgelegt. Das Feld weist neu darauf hin |
| Umfang der Datei | Eine Akte mit Rohdaten, Befunden samt Regelstand und Schwellen, Texten, Auswahl, KI-Hinweisen, KI-Zustimmung und Berichtsdaten. Keine Einstellungen, keine Schlüssel, keine anderen Kunden | Konzept Abschnitt 7 |
| Verschlüsselung | AES-256-GCM in Blöcken, Schlüssel aus dem Passwort mit PBKDF2-SHA256, 600'000 Runden. Vorbild `Backup/BackupFile.cs` aus Release Master | Erprobt. GCM erkennt jede Änderung, eine eigene Prüfsumme ist nicht nötig |
| Passwort | Mindestens 12 Zeichen. Die App schlägt ein zufälliges vor. Vergessen heisst: Datei unlesbar | Die Datei enthält Kontonamen und Sicherheitslücken. Ein schwaches Passwort ist das grösste Risiko |
| Schon vorhandener Kunde | Gleicher Name: Gegenüberstellung, dann «Ersetzen» oder «Abbrechen». Auch eine abgeschlossene Akte lässt sich ersetzen. Kein Zusammenführen | Konzept Abschnitt 7 |
| Bewertung nach dem Einlesen | Bleibt, wie sie war, mit dem Regelstand der anderen Person. Erst «Neu bewerten» nutzt die eigenen Regeln und Schwellen | Konzept Abschnitt 7 |
| Neuere Datei | Stammt die Datei aus einer neueren Version der App, lehnt die App ab und verlangt ein Update | Sonst ginge still etwas verloren |
| Demo | Präsentation möglich, mit weissem Balken. Weitergeben und Einlesen gesperrt | Konzept Abschnitt 18 |
| Warnfrist | Einzige noch fehlende Einstellung aus dem Konzept. 1 bis 3650 Tage, Standard 180 | Wirkt nur auf den Hinweis, nicht auf Befunde oder Berichte |
| Zertifikat | Kein Code zum Signieren der Pakete, solange kein Zertifikat da ist | Nicht prüfbar. Kommt mit der Beschaffung als eigener kleiner Plan |
| Modell für den Bau | Beide Etappen mit Opus 5.6 | Verschlüsselung und Ersetzen von Akten: Ein Fehler kostet Kundendaten |

## Was Guy tun muss

1. Mockups, Plan und die Entscheide oben freigeben
2. **Zahlung bei GitHub klären.** Ohne sie entstehen keine Pakete für Windows und Mac und keine Abnahme auf Windows
3. **Urheberhinweis:** den Wortlaut liefern. Ohne ihn bleibt der Hinweis weg, der Bau wartet nicht darauf
4. Nach Etappe 12: unabhängige Prüfung wählen, Sammler beim Kunden testen, Version freigeben

## Was offen bleibt

- Code-Signing-Zertifikat: Anbieter und Kosten. Bis dahin warnen Windows und Mac beim ersten Start
- Pakete für Windows und Mac sind noch nie gebaut worden
- Die Abnahme nach Konzept Abschnitt 13 braucht den Lauf auf echten Testsystemen
- Eine gelöschte Akte bleibt in schon weitergegebenen Dateien bestehen. Das gehört in die Vereinbarung zur Aufbewahrung

## Review Focus

1. Datei aus fremder Hand oder verändert: Nichts davon gelangt in die Datenbank, die App bleibt bedienbar (Task 4 und 6)
2. Abbruch oder voller Datenträger beim Ersetzen: Die bisherige Akte bleibt vollständig (Task 6)
3. Reste unverschlüsselter Zwischendateien nach Fehler oder Absturz (Task 5)
4. Demo-Modus wird in einem anderen Fenster umgeschaltet, während eine Präsentation offen ist: Meldung statt fremder Akte (Task 2)
5. Sehr lange Texte, ein Befund statt drei, viele akzeptierte Abweichungen: Die Präsentation bleibt lesbar und schneidet nichts ab (Task 2)

## Dateien

| Datei | Aufgabe |
|---|---|
| `Berichte/Praesentation.cs` | Inhalt der Präsentation aus `Berichtssammler`, dazu die akzeptierten Abweichungen |
| `wwwroot/praesentation.html`, `praesentation.css`, `js/11-praesentation.js` | Eigene Seite. Lädt nur `01-grundlagen.js` und die eigene Datei |
| `Weitergabe/Aktendatei.cs` | Verschlüsselte Hülle, kennt keinen Inhalt |
| `Weitergabe/Aktenweitergabe.cs` | Eine Akte herausschreiben und einlesen |
| `Api/WeitergabeApi.cs` | Drei Adressen, gesperrt in der Demo |
| `wwwroot/js/12-weitergabe.js` | Karte «Akte weitergeben» und Karte «Akte einer anderen Person einlesen» |
| `docs/ABNAHME.md` | Prüfliste vor der ersten Version |

---

## Etappe 11: Präsentationsansicht

### Task 1: Inhalt der Präsentation

**Files:**
- Create: `src/AssessmentAssistent/Berichte/Praesentation.cs`
- Modify: `src/AssessmentAssistent/Api/BerichtApi.cs`, `Program.cs`
- Test: `tests/AssessmentAssistent.Tests/PraesentationTests.cs`

**Interfaces:**
- Consumes: `Berichtssammler.Sammle(long akteId, Berichtsart.EineSeite)`, `Bearbeitungen.Befunde(long)`, `Uebersicht.Stabilitaet(long)`
- Produces:

```csharp
public sealed record Praesentationsbefund(string Titel, string Bereich, Schwere Schwere, string Begruendung, string Massnahme);
public sealed record Akzeptiert(string Titel, Schwere Schwere, string Weil);
public sealed record Praesentation(string Kunde, DateTime DatenVom, string Regelstand, IReadOnlyList<Praesentationsbefund> Befunde,
    IReadOnlyList<Bereichszeile> Bereiche, Stabilitaet? Stabilitaet, IReadOnlyList<Akzeptiert> Akzeptiert, bool Demo);
public sealed class Praesentationssammler { public Praesentation Sammle(long akteId); }
```

`GET /api/akten/{id}/praesentation`. Zwei Lesevorgänge dürfen sich nicht widersprechen: alles aus einem `db.Lesen`.

- [x] **Step 1: Failing tests**

```csharp
[Fact] void Zeigt_die_gewaehlten_Befunde_in_der_gewaehlten_Reihenfolge()
[Fact] void Ohne_Auswahl_kommt_409_mit_Bitte_zuerst_Befunde_waehlen()
[Fact] void Ohne_Abweichung_ist_die_Liste_leer_und_die_Praesentation_moeglich()
[Fact] void Akzeptierte_stehen_mit_Begruendung_da_verfallene_nicht()
[Fact] void Nicht_gelesene_Bereiche_sind_als_nicht_gelesen_dabei()   // Bereichszeile.Gelesen == false
[Fact] void Antwort_nennt_weder_andere_Kunden_noch_Server_noch_Konten()
    // zwei Akten, Muster AG mit AD-Daten: Assert.DoesNotContain auf den Text der Antwort für "Test AG", "CTX-W001" und "a.beispiel.adm"
```

- [x] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --filter PraesentationTests`. Expected: FAIL, Typ fehlt
- [x] **Step 3: Umsetzen.** `Oben` der Stabilität bleibt mit Text und Anzahl, ohne `Modul`
- [x] **Step 4:** Expected: PASS
- [x] **Step 5: Commit** «Inhalt der Präsentation»

### Task 2: Seite und Fenster

**Files:**
- Create: `wwwroot/praesentation.html`, `wwwroot/praesentation.css`, `wwwroot/js/11-praesentation.js`
- Modify: `wwwroot/js/03-kunden.js` (Knopf «Präsentation» vor «Bericht», nur wenn bewertet), `wwwroot/js/04-befunde.js` (Hinweis beim Akzeptieren: «Der Kunde sieht diese Begründung in Bericht und Präsentation.»)
- Test: `tests/ui/durchlauf.js`, `tests/AssessmentAssistent.Tests/PraesentationTests.cs`

**Interfaces:**
- Consumes: `GET /api/akten/{id}/praesentation`, `GET /api/zustand`; aus `01-grundlagen.js`: `h`, `api`, `schwere`, `knopf`, `datum`, `anzahl`, `BEREICH`
- Produces: `/praesentation.html#<Aktennummer>/<Bestand>`. Der Bestand schützt vor derselben Nummer in der Demo. Der Knopf öffnet sie mit `window.open(…, 'praesentation', 'popup,width=1440,height=900')`. Sperrt der Browser das Fenster, erscheint: «Der Browser hat das Fenster blockiert. Bitte erlauben Sie Pop-ups für 127.0.0.1.»

- [x] **Step 1: Failing tests.** Im Durchlauf, mit zwei Kunden im Bestand:

```js
// Fenster öffnet sich, zeigt Muster AG und drei Befunde
// Der Text der Seite nennt keinen anderen Kunden, die Seite hat keinen Link (a[href]) und kein Eingabefeld
// Aufgezeichnete Anfragen: nur /api/zustand und /api/akten/<id>/praesentation
// «Präsentation beenden» schliesst das Fenster, die App daneben bleibt offen
// Demo: weisser Balken mit DEMO
// Demo in anderem Fenster beendet, Präsentation neu geladen: Meldung, keine Akte
// 400 und 1920 Pixel breit, Titel mit 200 Zeichen, ein Befund: scrollWidth <= clientWidth
```

  In `PraesentationTests`: `Seite_laedt_kein_Menue()`, die HTML-Datei bindet weder `02-rahmen.js` noch `03-kunden.js` ein

- [x] **Step 2:** `cd tests/ui && node durchlauf.js`. Expected: FAIL, Knopf fehlt
- [x] **Step 3: Umsetzen** nach `docs/mockups/app/praesentation.png`. Schrift mindestens 16 Pixel, Nebenangaben 14. Unter der Tabelle «Nicht gelesen: …» und «Nur teilweise gelesen: …» wie in der Kundenakte. Bei der Stabilität auch «reichen weniger weit zurück» und «nicht prüfbar». Fenstertitel «Muster AG · Präsentation». Fehler stehen als Satz auf der Seite, ohne Verweis zur App
- [x] **Step 4:** Expected: «Durchlauf grün»
- [x] **Step 5: Commit** «Präsentation in eigenem Fenster»

### Task 3: Etappe 11 abschliessen

**Files:**
- Modify: `README.md`, Konzept (Abschnitte 10 und 14), Gesamtplan

- [x] **Step 1:** README: Präsentation öffnen, nur das Präsentationsfenster teilen. Konzept: gebaut, eigenes Fenster, Stabilität dabei
- [x] **Step 2: Alles prüfen:** `dotnet test tests/AssessmentAssistent.Tests`, Durchlauf, `tests/container.sh`. Expected: 0 Fehler
- [x] **Step 3: Commit, Pull Request** mit Bildern bei 1440 und 1920 Pixeln. Merge erst nach Guys Karte

---

## Etappe 12: Übergabe, Einstellungen, Auslieferung

### Task 4: Verschlüsselte Datei

**Files:**
- Create: `src/AssessmentAssistent/Weitergabe/Aktendatei.cs`
- Test: `tests/AssessmentAssistent.Tests/AktendateiTests.cs`

**Interfaces:**
- Produces:

```csharp
public static class Aktendatei
{
    public const int KuerzestesPasswort = 12;
    public static void Schreibe(Stream inhalt, Stream ziel, string passwort);  // Abgelehnt(400) bei zu kurzem Passwort
    public static void Lies(Stream quelle, Stream inhalt, string passwort);    // Abgelehnt(400)
}
```

Aufbau: `AAKT`, Version 1, Salz (16), Runden (4), Nonce (12), danach Blöcke zu 1 MiB aus Länge, Geheimtext und Tag. Kopf, Blocknummer und «letzter Block» sind mitgeschützt. Ablauf wie `BackupFile.cs` in Release Master, ohne den Weg ohne Passwort.

- [x] **Step 1: Failing tests**

```csharp
[Theory] [InlineData(0)] [InlineData(1)] [InlineData(1048576)] [InlineData(1048577)] [InlineData(3000000)]
void Hin_und_zurueck_ergibt_denselben_Inhalt(int laenge)
[Fact] void Zweimal_verschluesselt_ergibt_zwei_verschiedene_Dateien()
[Fact] void Elf_Zeichen_sind_zu_kurz()
[Fact] void Falsches_Passwort_ergibt_eine_klare_Meldung()   // "Das Passwort stimmt nicht, oder die Datei ist beschädigt."
[Fact] void Jede_geaenderte_Stelle_faellt_auf()             // je ein Byte in Kopf, Länge, Geheimtext, Tag
[Fact] void Abgeschnittene_vertauschte_oder_verdoppelte_Bloecke_fallen_auf()
[Fact] void Ein_ZIP_ist_keine_Akte()                        // "Das ist keine Akte des Assessment Assistenten."
[Fact] void Absurde_Rundenzahl_wird_ohne_Rechnen_abgelehnt() // erlaubt: 100'000 bis 10'000'000
[Fact] void Neuere_Dateiversion_verlangt_ein_Update()
```

- [x] **Step 2:** `--filter AktendateiTests`. Expected: FAIL, Typ fehlt
- [x] **Step 3: Umsetzen**
- [x] **Step 4:** Expected: PASS
- [x] **Step 5: Commit** «Verschlüsselte Aktendatei»

### Task 5: Akte herausschreiben

**Files:**
- Create: `src/AssessmentAssistent/Weitergabe/Aktenweitergabe.cs`
- Modify: `Program.cs` (Reste beim Start entfernen)
- Test: `tests/AssessmentAssistent.Tests/AktenweitergabeTests.cs`

**Interfaces:**
- Consumes: `Aktendatei.Schreibe`, `Datenbank.Anlegen()`
- Produces:

```csharp
public sealed class Aktenweitergabe(Datenbank db)
{
    public (Stream Datei, string Name) Ausgeben(long akteId, string passwort);
    public static void EntferneReste(string ordner);   // weitergabe-*.db samt -wal, -shm, -journal und weitergabe-*.akte
}
```

Die Zwischendatei `weitergabe-<Zufall>.db` liegt im Datenordner, also so geschützt wie die Akten selbst. Sie entsteht mit `Datenbank.Anlegen()`, wird mit `ATTACH` aus einem Lesestand gefüllt und verschwindet in jedem Fall. In ihrer Tabelle `einstellung` stehen nur `ausgegeben_am` und `app_version`. Die fertige Datei ist ein Strom, der sich beim Schliessen selbst löscht. Name: `Muster AG - Akte - 2026-12-27.akte`, Zeichen bereinigt wie `Berichtsinhalt.Dateiname`.

- [x] **Step 1: Failing tests**

```csharp
[Fact] void Datei_enthaelt_genau_eine_Akte_und_alle_ihre_Zeilen()     // je Tabelle Anzahl gleich wie in der Quelle
[Fact] void Jede_Tabelle_mit_Kundendaten_ist_beruecksichtigt()
    // liest die Tabellen aus Schema.sql: jede ausser einstellung kommt vor. Eine spätere neue Tabelle macht den Test rot
[Fact] void Weder_Namen_anderer_Kunden_noch_Einstellungen_stehen_darin() // Bytes der entschlüsselten Datei durchsuchen
[Fact] void Nach_dem_Ausgeben_und_nach_einem_Fehler_bleibt_keine_Zwischendatei()
[Fact] void Start_entfernt_Reste_und_laesst_akten_db_stehen()
[Fact] void Unbekannte_Akte_ergibt_404()
```

- [x] **Step 2:** `--filter AktenweitergabeTests`. Expected: FAIL
- [x] **Step 3: Umsetzen**
- [x] **Step 4:** Expected: PASS
- [x] **Step 5: Commit** «Akte als Datei ausgeben»

### Task 6: Akte einlesen

**Files:**
- Modify: `Weitergabe/Aktenweitergabe.cs`, `Akten/Datenbank.cs`
- Test: `AktenweitergabeTests.cs`

**Interfaces:**
- Consumes: `Aktendatei.Lies`, `Datenbank.Anlegen()` für ältere Stände, `Datenbank.EntferneSicherung()`, `Datenbank.Bereinigen()`
- Produces:

```csharp
public sealed record Aktenvergleich(Aktenstand Stand, DateTime? DatenVom, int Systeme);
public sealed record Eingelesen(long AkteId, string Kunde);
public sealed record Vorhanden(string Kunde, Aktenvergleich Hier, Aktenvergleich Datei, DateTime AusgegebenAm);
/// Gibt Vorhanden zurück und ändert nichts, wenn es den Kunden gibt und ersetzen false ist
public (Eingelesen? Neu, Vorhanden? Schon) Einlesen(Stream datei, string passwort, bool ersetzen);
```

Reihenfolge: entschlüsseln, Datei prüfen, vergleichen, dann in einer einzigen Transaktion alte Akte löschen und neue Zeilen schreiben. Kopiert werden nur bekannte Tabellen mit ausdrücklich genannten Spalten. Neue Nummern: alte Nummer plus höchste je vergebene der Tabelle, so stimmen die Bezüge. Die Prüfung öffnet die Datei mit `trusted_schema=OFF` und verlangt: `quick_check` ist «ok», keine Trigger und Sichten, genau eine Akte, Name wie bei `Aktenablage.Anlegen`, bekannte Stände, `ergebnis.inhalt` lesbar und jede Quelle beginnt mit `https://`. Sonst: «Die Datei enthält keine lesbare Akte.»

- [x] **Step 1: Failing tests**

```csharp
[Fact] void Zweite_App_zeigt_dieselbe_Akte()
    // Befunde, Texte, Auswahl, Akzeptiert, KI-Hinweise, abgewählte Auswertungen, Schwellen, Regelstand gleich
[Fact] void Berichte_haben_dieselbe_Pruefsumme_und_gelten_nicht_als_geaendert()
[Fact] void Andere_Kunden_mit_gleichen_Nummern_bleiben_unveraendert()
[Fact] void Vorhandener_Kunde_wird_ohne_Zustimmung_nicht_angetastet()  // auch bei anderer Gross- und Kleinschreibung
[Fact] void Ersetzen_entfernt_alles_Alte_auch_aus_Datei_und_Sicherung() // wie Nach_dem_Ersetzen_bleibt_kein_Rest_der_alten_Daten
[Fact] void Fehler_mitten_im_Ersetzen_laesst_die_bisherige_Akte_ganz()
[Fact] void Datei_von_Schemastand_4_wird_umgestellt()
[Fact] void Datei_einer_neueren_App_wird_abgelehnt()                   // Text nennt das Update
[Theory] void Praeparierte_Datei_wird_abgelehnt(string sql)            // Trigger, Sicht statt Tabelle, zwei Akten, Quelle "javascript:alert(1)", unbekannter Stand
[Fact] void Kein_Rest_der_entschluesselten_Datei()                     // nach Erfolg, Ablehnung und Fehler
```

- [x] **Step 2:** `--filter AktenweitergabeTests`. Expected: FAIL
- [x] **Step 3: Umsetzen.** `Datenbank.Anlegen()` meldet bei einer neueren Datei «Diese Akten stammen …». Für eine einzelne Datei passt der Text nicht: «Diese Datei stammt aus einer neueren Version der App. Bitte zuerst die App aktualisieren.»
- [x] **Step 4:** Expected: PASS
- [x] **Step 5: Commit** «Akte einlesen und ersetzen»

### Task 7: Schnittstelle und Oberfläche

**Files:**
- Create: `Api/WeitergabeApi.cs`, `wwwroot/js/12-weitergabe.js`
- Modify: `Program.cs`, `wwwroot/index.html`, `js/03-kunden.js`, `js/01-grundlagen.js` (`anfrage` nimmt auch `FormData`)
- Test: `tests/AssessmentAssistent.Tests/WeitergabeApiTests.cs`, `tests/ui/durchlauf.js`

**Interfaces:**
- Consumes: `Aktenweitergabe`
- Produces:
  - `POST /api/akten/{id}/weitergabe` mit `{ "passwort": "…" }`, Antwort ist die Datei
  - `POST /api/akten/einlesen?ersetzen=false` als `multipart/form-data` mit den Feldern `passwort` und `datei`, höchstens 1 GB. Antwort `{ akteId, kunde }` oder 409 mit `{ fehler, vorhanden }`
  - JS: `karteWeitergeben(akte)`, `karteEinlesen()`, `passwortVorschlag()`: fünf Gruppen zu vier Zeichen aus `crypto.getRandomValues`, gleichmässig verteilt, ohne `0 O 1 l I`

- [x] **Step 1: Failing tests**

```csharp
[Fact] void Ausgeben_und_Einlesen_in_der_Demo_ergibt_409()
[Fact] void Passwort_steht_weder_in_app_log_noch_in_der_Antwort()   // auch bei falschem Passwort
[Fact] void Fremde_Seite_wird_abgelehnt()                            // Origin wie in GrundgeruestTests
[Fact] void Fehlende_Datei_oder_fehlendes_Passwort_ergibt_400()
[Fact] void Vorhandener_Kunde_ergibt_409_mit_Gegenueberstellung()
```

  Durchlauf: Akte mit vorgeschlagenem Passwort ausgeben, Kunde löschen, Datei einlesen, Befunde wieder da. Nochmals einlesen: Gegenüberstellung, «Abbrechen» ändert nichts, «Ersetzen» öffnet die Akte. Falsches Passwort: Meldung, Datei bleibt gewählt. In der Demo steht statt der Felder «Im Demo-Modus gesperrt.»

- [x] **Step 2:** `--filter WeitergabeApiTests` und Durchlauf. Expected: FAIL
- [x] **Step 3: Umsetzen** nach `akte-weitergeben.png` und `akte-einlesen.png`. Das Passwort ist beim Ausgeben sichtbar, damit es sich weitergeben lässt, und ist nach dem Verlassen der Seite weg
- [x] **Step 4:** Expected: PASS, «Durchlauf grün»
- [x] **Step 5: Commit** «Akte weitergeben und einlesen in der App»

### Task 8: Warnfrist einstellen

**Files:**
- Modify: `Api/EinstellungenApi.cs`, `Akten/Einstellungen.cs`, `Berichte/Berichtsinhalt.cs`, `wwwroot/js/05-einstellungen.js`
- Test: `EreignisApiTests.cs`, `BerichtsinhaltTests.cs`, Durchlauf

**Interfaces:**
- Produces: `PUT /api/einstellungen/warnfrist` mit `{ "tage": 180 }`, erlaubt 1 bis 3650

- [x] **Step 1: Failing tests**

```csharp
[Fact] void Warnfrist_wirkt_auf_den_Hinweis_und_laesst_die_Schwellen_stehen()
[Theory] [InlineData(0)] [InlineData(3651)] [InlineData(null)] void Unsinnige_Warnfrist_wird_abgelehnt(int? tage)
[Fact] void Andere_Warnfrist_macht_keinen_Bericht_veraltet()
    // Schwellen stecken in der Prüfsumme: vor dem Rechnen gilt dort immer der Standardwert
```

- [x] **Step 2:** Expected: FAIL
- [x] **Step 3: Umsetzen** nach `einstellungen-warnfrist.png`
- [x] **Step 4:** Expected: PASS
- [x] **Step 5: Commit** «Warnfrist einstellbar»

### Task 9: Auslieferung und Abnahme

**Files:**
- Create: `docs/ABNAHME.md`
- Modify: `tests/container.sh`, `tests/paket-windows.ps1`, `tests/paket-mac.sh`, `README.md`, `docker/LIESMICH.md`, Konzept (Abschnitte 7, 13, 16 bis 18, 20), Gesamtplan
- Nur mit Guys Wortlaut: Urheberhinweis in `sammler/Sammler.ps1` (Zeile «Urheberhinweis: offen»), Fuss der Einstellungen, letzte Seite des vollen Berichts

- [x] **Step 1: Failing test:** Die drei Paketprüfungen verlangen `/praesentation.html` mit Status 200. `container.sh` gibt zusätzlich eine Akte aus und liest sie in einem zweiten, leeren Datenordner ein. Gegenprobe, damit der Test etwas beweist: mit falschem Passwort muss er rot werden. Expected danach: PASS
- [x] **Step 2: `docs/ABNAHME.md`:** die sechs Punkte aus Konzept Abschnitt 13, je mit Weg der Prüfung, Verantwortlichem und Feld für Datum. Dazu: Pakete bauen (Label `pakete`), Installation auf Windows und Mac, Berichte in Microsoft Word öffnen, Regeln fachlich prüfen, Signierschlüssel, Update von einer Version zur nächsten
- [x] **Step 3: Alles prüfen:** `dotnet test`, Sammler voll und eingeschränkt, Sammlervertrag, Durchlauf, `container.sh`. Expected: 0 Fehler
- [x] **Step 4: Commit, Pull Request** mit Bildern. Klappt die Zahlung bei GitHub, Label `pakete` setzen. Merge erst nach Guys Karte
- [ ] **Step 5:** Guy an die unabhängige Prüfung mit 3 Prüfern vor der Auslieferung erinnern. Nicht selbst starten

## Abweichungen beim Bau der Etappe 12

- Statt `ATTACH` mit verschobenen Nummern liest die App die Zeilen und schreibt sie neu, die Nummern vergibt der Zielbestand. So verrät die Datei auch nicht, wie viele Kunden es auf dem ersten Gerät gibt
- Die Spalten kommen aus dem eigenen Schema statt aus einer Liste im Code. Eine neue Spalte geht so nicht vergessen
- Leerzeichen am Rand des Passworts zählen nicht, Umlaute sind auf Mac und Windows gleich
- Die Warnfrist steckte zweimal in der Prüfsumme des Berichts, auch in der Stabilität. Beide Stellen zählen nicht mehr mit
- Der Urheberhinweis bleibt offen, bis Guy den Wortlaut festlegt

## Abnahme

- [ ] In der Präsentation steht kein anderer Kundenname, kein Servername und kein Kontoname
- [ ] Aus der Präsentation führt kein Weg zur Kundenliste
- [ ] Eine Akte lässt sich ausgeben und auf einem zweiten Gerät einlesen, Befunde und Berichte sind gleich
- [ ] Ohne Passwort ist die Datei unlesbar, jede Änderung fällt auf
- [ ] Nach Ausgeben und Einlesen liegt keine unverschlüsselte Kopie auf dem Gerät
- [ ] Alle Einstellungen aus Konzept Abschnitt 7 sind in der App
- [ ] `docs/ABNAHME.md` nennt, was vor der ersten Version noch fehlt
