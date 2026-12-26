# Teilplan D: Umgebung und Betrieb (Etappen 7 und 8)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Zwei neue Seiten je Kunde: «Umgebung» (Support-Ende, Unterschiede zwischen Workern, Zertifikate, Teams und Edge, Ballast) und «Betrieb» (Anmeldedauer, Auslastung, FSLogix-Container).

**Architecture:** Der Sammler liest neue Bereiche ins ZIP, das Format bleibt 1. Die App rechnet die Auswertungen bei jedem Aufruf aus den importierten Daten, ohne KI und getrennt von den Regeln. Termine und Kandidaten stehen in geprüften Listen unter `listen/`, wie Regeln mit Quelle und Prüfdatum.

**Tech Stack:** .NET 10, YamlDotNet, SQLite, PowerShell 5.1, HTML, CSS, JavaScript mit SVG. Keine neuen Pakete

**Spec:** `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`, Abschnitte 6, 8, 16 und 19

**Mockups (mit diesem Plan zur Freigabe):** `docs/mockups/app/kundenakte-auswertungen.png`, `umgebung.png`, `betrieb.png` und `docs/mockups/sammler-gui/4-verwaltungsserver.png`

**Lieferung:** zwei Pull Requests. Etappe 7: Tasks 1 bis 6. Etappe 8: Tasks 7 bis 11

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.» Zum Delivery Controller geht nur GET, im Netz des Kunden
- «Der Vergleich ist reine Logik ohne KI.»
- Jeder Termin und jeder Kandidat hat eine öffentliche Herstellerquelle und ein Prüfdatum
- Eigene Schwellen heissen überall «Erfahrungswert fleXunite»
- Benutzernamen, Ordner- und Dateinamen von Containern kommen nie ins ZIP, auch nicht als Nummer. Private Schlüssel werden nie angefasst
- «Verwaist» nur, wenn das Konto im Verzeichnis nicht mehr existiert, sonst «lange nicht benutzt»
- Nicht gelesen ist nie «in Ordnung»: Jede Karte sagt, was fehlt und warum
- `sammler/*.ps1` bleiben PowerShell 5.1, UTF-8 mit BOM, CRLF
- Nur erfundene Daten. Schweizer Rechtschreibung, die Oberfläche nutzt «Sie»

## Entscheide in diesem Plan (Annahmen, gelten mit der Freigabe als bestätigt)

| Punkt | Entscheid | Grund |
|---|---|---|
| Art der Ergebnisse | Hinweise, keine Befunde. Sie zählen nicht bei «hoch, mittel, tief» und stehen nicht zur Auswahl für «Eine Seite» | Konzept Abschnitt 19. Bestehende Regeln wie VER-001 bleiben Befunde |
| Bericht | Der volle Bericht erhält das Kapitel «Umgebung und Betrieb» mit Tabellen. Jede Auswertung lässt sich pro Akte abwählen, Standard ist «im Bericht» | Nicht jede Liste gehört zum Kunden. Das Kapitel nutzt die Gestaltung der bestehenden Tabellen, Bilder davon kommen mit dem Pull Request |
| Stichtag | Die Seite rechnet ab heute, der Bericht ab dem Datum der Bewertung | Sonst gälte ein Bericht jeden Tag als geändert |
| Schwellen | Support-Ende 365 Tage, Zertifikate 90 Tage, Anmeldung 60 s (Median), CPU und Speicher 85 %. In den Einstellungen änderbar | Erfahrungswerte fleXunite, Guy kann andere wählen |
| Feste Grenzen | Container ohne Änderung seit 90 Tagen (Erfahrungswert), freier Platz unter 20 % (Microsoft) | Der Sammler zählt schon beim Lesen, 20 % ist die Empfehlung des Herstellers |
| Edge | Nur Version und die Richtlinien `StartupBoostEnabled` und `BackgroundModeEnabled` zeigen, ohne Urteil | Unterstützt sind die letzten drei Stable-Versionen, die wechseln alle zwei Wochen. Offline ist das nicht prüfbar. Eine Empfehlung von Microsoft für VDI liegt nicht vor |
| Ballast | Kandidaten, kein Urteil. Autostarts ohne Empfehlung | Microsoft schreibt «may be considered» |
| Anmeldedauer | Median und die langsamsten 10 %, nicht der Durchschnitt | Einzelne hängende Anmeldungen verzerren den Durchschnitt |
| Citrix-Zugriff | HTTPS zuerst, HTTP nur wenn HTTPS nicht antwortet. Kein Proxy, keine Umleitung, Zertifikatsfehler werden nicht übergangen | Anfrage und Anmeldung bleiben beim genannten Server |
| Citrix DaaS | «Nicht gelesen», Grund «Citrix DaaS bräuchte das Internet» | Feste Regel |
| Ersatz ohne Citrix | Dauer der Gruppenrichtlinien aus dem Ereignisprotokoll der Worker | Konzept Abschnitt 19 |
| Modell für den Bau | Beide Etappen mit Opus 5.6 | Der Sammler erhält erstmals einen Netzzugriff und liest nahe an Personendaten. Etappe 7 ginge auch mit Sonnet 5.6 |

## Was Guy tun muss

1. Mockups, Plan und die Schwellen oben freigeben
2. **Während Etappe 7:** genaue Termine der Citrix LTSR im Produktplan von Citrix ablesen, die Tabelle lässt sich hier nicht laden
3. **Vor dem ersten Einsatz beim Kunden:** Leserolle in Citrix (z. B. Read Only Administrator) und Leserecht auf die Freigabe erfragen

## Was offen bleibt

- Nie auf echtem Windows und nie an einer echten Citrix-Site gelaufen. Feldnamen stammen aus der Dokumentation von Citrix, der Sammler gleicht sie mit `$metadata` ab
- Einheit von `LogOnDuration` und Feldnamen in Ereignis 8001: am echten System prüfen
- Wert der Citrix-Richtlinie für virtuelle Kanäle: ohne belegten Ort in der Registry bleibt der Punkt «nicht prüfbar»
- Citrix behält Stundenwerte nur mit Premium oder Advanced 30 Tage, sonst höchstens 7. Die Seite nennt den Zeitraum, der wirklich da ist
- `nur_wenn` mit mehreren Voraussetzungen (Cloud Cache, Netzwerkschutz): eigener kleiner Punkt, Vorschlag für Etappe 9

## Quellen (gelesen am 26.12.2026)

| Thema | Quelle |
|---|---|
| Windows Server | https://learn.microsoft.com/en-us/windows/release-health/windows-server-release-info |
| Windows 10 und 11 | https://learn.microsoft.com/en-us/windows/release-health/supported-versions-windows-client |
| Microsoft 365 Apps auf Servern, Sicherheitsupdates bis 10.10.2028 | https://learn.microsoft.com/en-us/microsoft-365-apps/end-of-support/windows-server-support |
| Office 2016, 2019 und LTSC 2021 | https://learn.microsoft.com/en-us/microsoft-365-apps/end-of-support/plan-upgrade-older-versions-office |
| Klassisches Teams, Ende 01.07.2025 | https://learn.microsoft.com/en-us/microsoftteams/teams-classic-client-end-of-availability |
| Teams auf VDI | https://learn.microsoft.com/en-us/microsoftteams/vdi-2 |
| Edge | https://learn.microsoft.com/en-us/deployedge/microsoft-edge-support-lifecycle |
| Citrix VDA 2203 LTSR, März 2027 | https://support.citrix.com/external/article/205549/faq-citrix-virtual-apps-and-desktops-lon.html |
| Ballast | https://learn.microsoft.com/en-us/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration |
| Container, 20 % | https://learn.microsoft.com/en-us/fslogix/troubleshooting-container-size-space |
| Citrix, Zugriff und Felder | https://developer-docs.citrix.com/en-us/monitor-service-odata-api/how-to-access-on-prem-odata-api und https://developer-docs.citrix.com/en-us/monitor-service-odata-api/citrix-monitor-service-api.pdf |
| Citrix, Aufbewahrung | https://docs.citrix.com/us/en/citrix-virtual-apps-desktops/2402-ltsr/director/data-retention.html |
| Phasen der Anmeldung | https://docs.citrix.com/us/en/citrix-virtual-apps-desktops/2607-ltsr/director/troubleshoot-deployments/user-issues/user-logon.html |
| Ereignisse 8001 und 5016 | https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-vista/cc749336(v=ws.10) |

## Review Focus

1. Altes ZIP ohne die neuen Bereiche: Jede Karte sagt «mit diesem Sammler nicht gelesen», keine Karte wirkt leer oder gut (Tasks 5, 10)
2. Nur ein Worker importiert, oder Gleichstand zwischen zwei Werten: kein erfundener «meister» Wert (Task 3)
3. Verzeichnis antwortet nicht oder das Konto stammt aus einer anderen Domäne: Der Container zählt nie als «verwaist» (Task 8)
4. Der Server leitet um oder nennt eine Folgeseite auf einem anderen Host: Der Sammler folgt nicht (Task 7)
5. Sehr viele Daten, etwa 200 Worker oder 100’000 Anmeldungen: Der Lauf endet, das Ergebnis heisst «teilweise» mit Zahl (Tasks 7, 8)

---

## Etappe 7: Umgebung

### Task 1: Geprüfte Listen für Termine und Kandidaten

**Files:**
- Create: `listen/support-ende.yaml`, `listen/ballast.yaml`, `listen/LIESMICH.md`, `src/AssessmentAssistent/Auswertungen/Listen.cs`
- Modify: `AssessmentAssistent.csproj` und `Dockerfile` (`listen/` mitliefern wie `regeln/`), `Program.cs`, `Api/BefundApi.cs` (Feld `Veraltet`)
- Test: `tests/AssessmentAssistent.Tests/ListenTests.cs`

**Interfaces:**
- Consumes: Prüfung von Quelle und Datum wie `RegelLader`, `Schwellen.WarnfristTage`
- Produces, Namespace `AssessmentAssistent.Auswertungen`:

```csharp
/// Genau eines von WindowsBuild, Programm oder OfficeAufBuild ist gesetzt. Tag ist leer, wenn der Hersteller nur den Monat nennt.
public sealed record Termin(string Id, string Produkt, string? WindowsBuild, bool? Server, string? Programm, string? VersionBeginnt, string? OfficeAufBuild,
    int Jahr, int Monat, int? Tag, string Quelle, DateOnly GeprueftAm) { public DateOnly Letzter { get; } }  // ohne Tag: letzter Tag des Monats
public sealed record Familie(string Name, string Programm);          // bekannte Produkte ohne belegten Termin melden
public sealed record Ballastliste(IReadOnlyList<string> Dienste, IReadOnlyList<string> Aufgaben, string Quelle, DateOnly GeprueftAm);
public sealed record Listen(IReadOnlyList<Termin> Termine, IReadOnlyList<Familie> Familien, Ballastliste Ballast)
{ public static Listen Laden(string ordner); public IReadOnlyList<string> Veraltet(DateOnly heute, int warnfristTage); }
```

- [ ] **Step 1: Failing tests**

```csharp
[Fact] void Ohne_Quelle_oder_Pruefdatum_bricht_das_Laden_ab()      // Meldung nennt Datei und ID
[Fact] void Termin_nur_mit_Monat_endet_am_letzten_Tag()            // 2027-03 → 31.03.2027
[Fact] void Mitgelieferte_Termine_sind_gueltig()                   // Quellen nur learn.microsoft.com, citrix.com
[Theory] void Mitgelieferter_Termin(string id, string termin)      // Werte unten
[Fact] void Ballast_hat_31_Dienste_und_29_Aufgaben()
[Fact] void Alte_Pruefdaten_erscheinen_auf_der_Seite_Regeln()
```

Termine: Windows Server 2016 (14393) 2027-01-12, 2019 (17763) 2029-01-09, 2022 (20348) 2031-10-14, 2025 (26100) 2034-11-14. Windows 11 Enterprise 23H2 2026-11-10, 24H2 2027-10-12, 25H2 2028-10-10, 26H1 2029-03-13, 26H2 2029-10-09. Windows 10 22H2 2025-10-14. Microsoft 365 Apps auf Server 2016 und 2019 2025-10-14, auf Server 2022 2026-10, auf Server 2025 2029-10. Office 2016 und 2019 2025-10-14, Office LTSC 2021 2026-10-13. Klassisches Teams 2025-07-01. Citrix VDA 2203 LTSR 2027-03. LTSC-Ausgaben tragen denselben Build wie andere Windows-Versionen und stehen deshalb in den Familien «ohne belegten Termin», ebenso weitere Citrix-Versionen

- [ ] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --nologo --filter ListenTests`. Expected: FAIL
- [ ] **Step 3: Umsetzen.** Namen der Dienste und Aufgaben wörtlich aus der Quelle
- [ ] **Step 4:** Expected: PASS
- [ ] **Step 5: Commit** «Listen für Support-Ende und Ballast»

### Task 2: Sammler liest Updates, Zertifikate, Teams, Edge und Ballast

**Files:**
- Modify: `sammler/Sammler.ps1`, `sammler/tests/Befehle.psd1`, `sammler/tests/Attrappen.psm1`, `sammler/LIESMICH.txt`
- Test: `sammler/tests/Test-Sammler.ps1`, `tests/AssessmentAssistent.Tests/SammlerVertragTests.cs`

**Interfaces:**
- Produces im ZIP je Worker:
  - `version.json`: zusätzlich `Updates: ["KB…"]` aus `Win32_QuickFixEngineering`
  - `zertifikate.json`: `{ Zertifikate: [{ Name, Herausgeber, GueltigBis, Zwecke: [OID], SelbstSigniert }] }`
  - `teams-edge.json`: `{ Teams: ["Version"], EdgeRichtlinien: { StartupBoostEnabled, BackgroundModeEnabled } }`. Klassisches Teams, Edge und VDA stehen schon in `version/Programme`
  - `ballast.json`: `{ Dienste: [{ Name, Start, Laeuft }], Aufgaben: [Name], Autostarts: [{ Name, Datei }] }`
- `Get-Schritte` und `Get-Leseliste`: drei neue Einträge im Modus «Worker», die Leseliste zeigt vor dem Start alle Quellen

- [ ] **Step 1: Failing tests**

```powershell
Pruefe 'Zertifikate: nur öffentlicher Teil'            # weder PrivateKey noch HasPrivateKey im Skript, kein Fingerabdruck im ZIP
Pruefe 'Zertifikate: Name einer Person wird bereinigt' # CN=erika@muster.example → [Adresse]
Pruefe 'Aufgaben: nur unter \Microsoft\, nur aktive'   # «Update-S-1-5-21-…» eines Benutzers fehlt
Pruefe 'Autostart: nur Name und Dateiname'             # weder Pfad noch Parameter
Pruefe 'Dienste pro Benutzer ohne Kennung'             # CDPUserSvc_3f2a1 → CDPUserSvc, einmal
Pruefe 'Teams: ohne Administrator ein Grund, kein leerer Wert'
Pruefe 'Updates nicht lesbar: Bereich version bleibt teilweise gelesen'
```

- [ ] **Step 2:** `bash tests/sammler.sh`. Expected: FAIL bei den neuen Prüfungen
- [ ] **Step 3: Umsetzen** als `Read-Zertifikate`, `Read-TeamsEdge`, `Read-Ballast`. Dienste über `Win32_Service`, Aufgaben über `Get-ScheduledTask`, Teams über `Get-AppxPackage -AllUsers -Name MSTeams`, Zertifikate über `Get-ChildItem Cert:\LocalMachine\My`. Neu erlaubt sind nur diese lesenden Befehle
- [ ] **Step 4:** Expected: 0 Fehler, Vertragstest grün
- [ ] **Step 5: Commit** «Sammler liest Zertifikate, Teams, Edge und Ballast»

### Task 3: Unterschiede zwischen den Workern

**Files:**
- Create: `src/AssessmentAssistent/Auswertungen/Unterschiede.cs`
- Test: `tests/AssessmentAssistent.Tests/UnterschiedeTests.cs`

**Interfaces:**
- Produces:

```csharp
public sealed record Wert(string Text, IReadOnlyList<string> Worker);
/// Meiste ist leer bei Gleichstand, dann stehen alle Werte in Andere.
public sealed record Unterschied(string Merkmal, Wert? Meiste, IReadOnlyList<Wert> Andere);
public sealed record Vergleichsbild(int Worker, int Gleich, IReadOnlyList<Unterschied> Unterschiede, IReadOnlyList<string> NichtVerglichen);
public static class Unterschiede { public static Vergleichsbild Berechne(IReadOnlyList<SystemDaten> worker); }
```

Verglichen werden `version` (Windows, Office, Programme nach Name und 32 oder 64 Bit, Updates), `fslogix` und `defender/Einstellungen`. Aus `defender/Zustand` nur Ja-Nein-Werte, der Rest ändert sich laufend. Updates nur unter Workern mit gleichem Windows-Build ohne Revision

- [ ] **Step 1: Failing tests**

```csharp
[Fact] void Abweichender_Worker_wird_genannt()
[Fact] void Gleichstand_nennt_keinen_meisten_Wert()
[Fact] void Ein_Worker_ergibt_keinen_Vergleich()
[Fact] void Nicht_lesbar_ist_kein_Unterschied()             // steht in NichtVerglichen, mit Grund
[Fact] void Worker_nur_mit_Ereignissen_zaehlt_nicht()
[Fact] void Listen_in_anderer_Reihenfolge_sind_gleich()     // Ausschlüsse
[Fact] void Updates_nur_bei_gleichem_Build()
[Fact] void Fehlendes_Programm_heisst_nicht_installiert()
[Fact] void Signaturstand_von_Defender_wird_nicht_verglichen()
```

- [ ] **Step 2:** `--filter UnterschiedeTests`. Expected: FAIL
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4:** Expected: PASS
- [ ] **Step 5: Commit** «Worker untereinander vergleichen»

### Task 4: Support-Ende, Zertifikate, Teams und Edge, Ballast

**Files:**
- Create: `src/AssessmentAssistent/Auswertungen/Supportende.cs`, `Zertifikate.cs`, `TeamsEdge.cs`, `Ballast.cs`, `Grenzwerte.cs`
- Modify: `Akten/Einstellungen.cs`, `Api/EinstellungenApi.cs`, `wwwroot/js/05-einstellungen.js`
- Test: `tests/AssessmentAssistent.Tests/UmgebungsauswertungTests.cs`

**Interfaces:**
- Consumes: `Listen` (Task 1), Felder aus Task 2
- Produces:

```csharp
public sealed record Grenzwerte(int SupportTage = 365, int ZertifikatTage = 90, int AnmeldungSekunden = 60, int AuslastungProzent = 85);
public enum Frist { Abgelaufen, Bald, Spaeter }
public sealed record Supportzeile(string Produkt, IReadOnlyList<string> Worker, Termin Termin, Frist Frist, int Tage);
public sealed record Supportbild(IReadOnlyList<Supportzeile> Zeilen, IReadOnlyList<string> OhneTermin);
public sealed record Zertifikatzeile(string Name, string Herausgeber, string Zweck, bool SelbstSigniert, IReadOnlyList<string> Worker, DateOnly GueltigBis, Frist Frist, int Tage);
public enum Erfuellung { Erfuellt, Fehlt, NichtPruefbar }
public sealed record Voraussetzung(string Text, Erfuellung Stand, IReadOnlyList<string> Worker, string Grund);
public sealed record TeamsEdgeBild(IReadOnlyList<Voraussetzung> Voraussetzungen, IReadOnlyList<Wert> EdgeVersionen, IReadOnlyList<Unterschied> EdgeRichtlinien);
public sealed record Ballastbild(IReadOnlyList<Wert> Dienste, IReadOnlyList<Wert> Aufgaben, IReadOnlyList<Wert> Autostarts);
```

  - Je Klasse `Berechne(IReadOnlyList<SystemDaten> worker, …, DateOnly stichtag)`, ohne Datum bei Teams, Edge und Ballast
  - `Einstellungen.Grenzwerte()` und `SpeichereGrenzwerte(Grenzwerte)`, `PUT /api/einstellungen/grenzwerte`

- [ ] **Step 1: Failing tests**

```csharp
[Fact] void Am_letzten_Tag_noch_nicht_abgelaufen()          // 12.01.2027: 0 Tage, am 13. abgelaufen
[Fact] void Office_haengt_vom_Windows_ab()                  // M365 Apps auf 20348 → 2026-10, auf 26100 → 2029-10
[Fact] void Client_und_Server_mit_gleichem_Build_26100()    // Windows 11 24H2 und Server 2025 werden nicht verwechselt
[Fact] void Bekanntes_Produkt_ohne_Termin_wird_gemeldet()
[Fact] void Zertifikat_abgelaufen_bald_spaeter()
[Fact] void Gleiches_Zertifikat_auf_zwei_Workern_eine_Zeile()
[Fact] void Teams_Version_wird_als_Version_verglichen()     // 24295.605.3225.8804 erfüllt, 3.x fehlt
[Theory] void Vda_fuer_Teams()                              // 2203 CU3 und 2305 erfüllt, 2203 CU2 und 2212 fehlt
[Fact] void Kanaele_ab_Vda_2603_erfuellt_sonst_nicht_pruefbar()
[Fact] void Ballast_zaehlt_nur_laufende_oder_automatische_Dienste()
[Fact] void Grenzwert_unter_1_wird_abgelehnt()              // Prozent zusätzlich höchstens 100
```

- [ ] **Step 2:** `--filter UmgebungsauswertungTests`. Expected: FAIL
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4:** Expected: PASS
- [ ] **Step 5: Commit** «Auswertungen zur Umgebung»

### Task 5: Seite «Umgebung» und Kundenakte

**Files:**
- Create: `src/AssessmentAssistent/Api/UmgebungApi.cs`, `Akten/Berichtswahl.cs`, `wwwroot/js/09-umgebung.js`
- Modify: `Akten/Schema.sql` (Schemastand 4), `Akten/Datenbank.cs`, `Program.cs`, `wwwroot/js/02-rahmen.js`, `03-kunden.js`, `app.css`, `index.html`
- Test: `tests/AssessmentAssistent.Tests/UmgebungApiTests.cs`, `tests/ui/durchlauf.js`, `tests/ui/zip-erzeugen.js`

**Interfaces:**
- Produces:
  - Tabelle `nicht_im_bericht(akte_id … ON DELETE CASCADE, auswertung, PRIMARY KEY(akte_id, auswertung))`
  - `GET /api/akten/{id}/umgebung` → `{ datenVom, grenzwerte, supportende, unterschiede, zertifikate, teamsEdge, ballast }`, jede Auswertung `{ imBericht, luecken: [Text], inhalt | null }`
  - `PUT /api/akten/{id}/auswertungen/{name}/bericht` mit `{ "imBericht": true | false }`, Namen `supportende`, `unterschiede`, `zertifikate`, `teams-edge`, `ballast`, später `anmeldedauer`, `auslastung`, `container`. Unbekannter Name 404, abgeschlossene Akte 409
  - Seite `#/akte/{id}/umgebung`

- [ ] **Step 1: Failing tests**

```csharp
[Fact] void Datenbank_mit_Stand_3_wird_ergaenzt()
[Fact] void Altes_Zip_nennt_die_Luecke()               // «Mit diesem Sammler nicht gelesen»
[Fact] void Abwahl_bleibt_nach_neuem_Import()
[Fact] void Abgeschlossene_Akte_ist_gesperrt()
```

  Durchlauf: Kundenakte zeigt die Karte «Umgebung» wie im Mockup, jede Zeile führt zur passenden Karte. Häkchen entfernen, neu laden, bleibt weg. Name eines Zertifikats mit `<img onerror>` erscheint als Text. Mehr als 20 Unterschiede sind zugeklappt. Breite 400 ohne waagrechtes Scrollen
- [ ] **Step 2:** `--filter UmgebungApiTests`, danach `dotnet build src/AssessmentAssistent && node tests/ui/durchlauf.js`. Expected: beide FAIL
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4:** Expected: PASS und «Durchlauf grün». Bilder mit den Mockups vergleichen
- [ ] **Step 5: Commit** «Seite Umgebung»

### Task 6: Kapitel im vollen Bericht, Demo, Pull Request

**Files:**
- Create: `src/AssessmentAssistent/Berichte/Auswertungskapitel.cs`
- Modify: `Berichte/Berichtsinhalt.cs`, `PdfBericht.cs`, `WordBericht.cs`, `demo/daten/*.json`, `README.md`, `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`
- Test: `BerichtsinhaltTests.cs`, `PdfBerichtTests.cs`, `WordBerichtTests.cs`, `DemoTests.cs`

**Interfaces:**
- Produces: `record Auswertungsteil(string Titel, string Einleitung, IReadOnlyList<string> Spalten, IReadOnlyList<IReadOnlyList<string>> Zeilen, string Fussnote, IReadOnlyList<int> Quellen)`, `Berichtsinhalt.Auswertungen: IReadOnlyList<Auswertungsteil>`, `Auswertungskapitel.Umgebung(...)`

- [ ] **Step 1: Failing tests**

```csharp
[Fact] void Abgewaehlte_Auswertung_fehlt_im_Bericht()
[Fact] void Stichtag_ist_das_Datum_der_Bewertung()      // gleiche Prüfsumme heute und in 30 Tagen
[Fact] void Eine_Seite_bleibt_unveraendert()
[Fact] void Pdf_und_Word_enthalten_dieselben_Tabellen()
[Fact] void Quellen_der_Termine_stehen_im_Verzeichnis()
[Fact] void Nicht_gelesene_Auswertung_steht_mit_Grund_im_Bericht()
[Fact] void Demo_zeigt_alle_fuenf_Auswertungen()
```

- [ ] **Step 2:** `--filter "BerichtsinhaltTests|PdfBerichtTests|WordBerichtTests|DemoTests"`. Expected: FAIL
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4: Alles prüfen:** `dotnet test tests/AssessmentAssistent.Tests --nologo`, `node tests/ui/durchlauf.js`, `bash tests/sammler.sh`, `ABBILD=aa:probe bash tests/container.sh`. Expected: 0 Fehler
- [ ] **Step 5: Commit, Pull Request** mit Bildern der Seite und des Kapitels. Merge erst nach Guys Karte

---

## Etappe 8: Betrieb

### Task 7: Sammler liest den Citrix Monitor Service

**Files:**
- Modify: `sammler/Sammler.ps1`, `sammler/tests/Befehle.psd1`, `sammler/tests/Attrappen.psm1`
- Test: `sammler/tests/Test-Sammler.ps1`

**Interfaces:**
- Produces:
  - `Get-CitrixSeite([string]$Basis, [string]$Abfrage)`: einzige Stelle mit `Invoke-WebRequest`, fest `-Method Get -UseBasicParsing -UseDefaultCredentials -MaximumRedirection 0 -TimeoutSec 60`
  - `Read-Citrix([string]$Controller)` → `citrix.json`:

```json
{ "Von": "2026-11-11T00:00:00", "Bis": "2026-12-11T00:00:00", "Verschluesselt": true,
  "Anmeldung": { "Anzahl": 3412, "MedianMs": 47000, "P90Ms": 82000, "Phasen": [{ "Name": "Gruppenrichtlinien", "Anzahl": 3380, "MedianMs": 18600 }] },
  "Worker": [{ "Name": "CTX-W003", "Gruppe": "Büro Standard", "SitzungenMax": 31, "CpuMax": 91, "SpeicherMax": 74,
               "Stunden": [{ "Stunde": 9, "Anzahl": 30, "Cpu": 55, "CpuMax": 91, "Speicher": 60, "SpeicherMax": 74 }] }] }
```

Basis: `{http|https}://{Controller}/Citrix/Monitor/OData/v4/Data/`. Abfragen mit `$select`, nie `UserId`, `User`, `ClientName` oder `ClientAddress`:
  - `Sessions`: `LogOnDuration`, dazu `$expand=Connections` ohne Wiederverbindungen (`IsReconnect`). Phasen: `BrokeringDuration`, `AuthenticationDuration`, sonst Ende minus Anfang von `VMStart…`, `Hdx…`, `Gpo…`, `LogOnScripts…`, `ProfileLoad…`, `Interactive…`
  - `ResourceUtilizationSummary` mit `Granularity eq 60`, `Machines` (`Id`, `DnsName`, `DesktopGroupId`), `DesktopGroups` (`Id`, `Name`). Stundenwert ist `AvgPercentCpu` und `AvgUsedMemory` durch `AvgTotalMemory`. Zeiten sind UTC und werden in Ortszeit umgerechnet

- [ ] **Step 1: Failing tests**

```powershell
Pruefe 'Netz: Invoke-WebRequest nur in Get-CitrixSeite, nur GET, ohne Umleitung'   # am Syntaxbaum, Gegenprobe mit POST fällt auf
Pruefe 'Citrix: Abfragen nennen weder Benutzer noch Endgerät'
Pruefe 'Citrix: *.cloud.com und *.citrix.com werden abgelehnt, ohne Anfrage'
Pruefe 'Citrix: Folgeseite auf anderem Host wird nicht abgerufen, Bereich teilweise'
Pruefe 'Citrix: Folgeseiten werden gelesen, höchstens 200, danach teilweise mit Zahl'
Pruefe 'Citrix: 429 wartet einmal, danach Grund'
Pruefe 'Citrix: 401 und 403 ergeben «Leserolle in Citrix fehlt»'
Pruefe 'Citrix: Zertifikatsfehler führt nicht zu HTTP'
Pruefe 'Citrix: Median, P90 und Phasen; negative und leere Dauern zählen nicht'
Pruefe 'Citrix: UTC 08:00 zählt im Winter in Zürich zur Stunde 9'
Pruefe 'Citrix: fehlendes Feld laut $metadata ergibt «keine Werte» für diese Phase'
```

- [ ] **Step 2:** `bash tests/sammler.sh`. Expected: FAIL
- [ ] **Step 3: Umsetzen.** Vor der ersten Anfrage den Proxy für den Prozess abschalten (`[Net.WebRequest]::DefaultWebProxy`). Geht das nicht, bleibt der Bereich ungelesen. Die bestehende Prüfung «Erlaubnisliste ohne Netz» gilt weiter für alles ausser dieser Funktion
- [ ] **Step 4:** Expected: 0 Fehler
- [ ] **Step 5: Commit** «Sammler liest Citrix-Betriebsdaten»

### Task 8: Sammler zählt FSLogix-Container und misst Gruppenrichtlinien

**Files:**
- Modify: `sammler/Sammler.ps1`, `sammler/tests/Befehle.psd1`, `sammler/tests/Attrappen.psm1`
- Test: `sammler/tests/Test-Sammler.ps1`

**Interfaces:**
- Produces:
  - `Read-Container([string]$Freigabe)` → `container.json`: `{ Anzahl, GroesseGB, Klassen: { Bis5, Bis15, Bis30, Ueber30 }, Ohne90Tage, Verwaist: { Anzahl, GroesseGB } | null, KontoNichtPruefbar, FreiGB, GesamtGB }`. Gezählt werden `.vhd` und `.vhdx` in höchstens zwei Ebenen
  - `Read-Anmeldung([int]$Tage)` im Modus «Worker» → `anmeldung.json`: `{ TageGelesen, Anzahl, MedianMs, Erweiterungen: [{ Name, Anzahl, MedianMs }] }` aus GroupPolicy/Operational, Ereignisse 8001 und 5016

- [ ] **Step 1: Failing tests**

```powershell
Pruefe 'Container: weder Name noch SID noch Pfad der Freigabe im ZIP und im Testbericht'
Pruefe 'Container: Klassen, Grenzen 5, 15 und 30 GB gehören zur kleineren Klasse'
Pruefe 'Container: verwaist nur bei Konto der eigenen Domäne, das sich nicht auflösen lässt'
Pruefe 'Container: eigenes Konto nicht auflösbar → Verwaist ist null, Grund genannt'   # Verzeichnis antwortet nicht
Pruefe 'Container: SID aus Entra ID oder fremder Domäne zählt als nicht prüfbar'
Pruefe 'Container: gesperrte Ordner ergeben teilweise mit Anzahl'
Pruefe 'Container: freier Platz nicht lesbar lässt die Zählung stehen'
Pruefe 'Container: Abbruch wirkt auch mitten im Zählen'
Pruefe 'Anmeldung: nur Dauer und Name der Erweiterung, kein Benutzer'
```

- [ ] **Step 2:** `bash tests/sammler.sh`. Expected: FAIL
- [ ] **Step 3: Umsetzen.** Freier Platz über `Scripting.FileSystemObject.GetDrive(Freigabe)`, das liest mit normalen Rechten. Konto über `SecurityIdentifier.Translate`
- [ ] **Step 4:** Expected: 0 Fehler
- [ ] **Step 5: Commit** «Sammler zählt Container»

### Task 9: Fenster, Textmodus und Aufruf

**Files:**
- Modify: `sammler/Sammler.ps1`, `sammler/LIESMICH.txt`, `wwwroot/js/06-sammler.js`, `tests/sammler-windows.ps1`
- Test: `sammler/tests/Test-Sammler.ps1`, `SammlerVertragTests.cs`

**Interfaces:**
- Consumes: `Read-Citrix`, `Read-Container`, `Read-Anmeldung`
- Produces: Parameter `-DeliveryController` und `-Containerfreigabe`, beide freiwillig. `$Auftrag.DeliveryController`, `$Auftrag.Containerfreigabe`. Fenster nach `4-verwaltungsserver.png`

- [ ] **Step 1: Failing tests**

```powershell
Pruefe 'Leeres Feld: Bereich fehlt in Schritten und Leseliste'
Pruefe 'Ungültige Namen werden abgelehnt'                  # «ddc01/x», «http://ddc01», «C:\Profile», «\\srv»
Pruefe 'Neustart als Administrator übergibt beide Angaben' # auch mit Leerzeichen und $ am Ende
Pruefe 'Textmodus fragt nach beiden, Enter überspringt'
Pruefe 'Testbericht enthält weder Controller noch Freigabe'
```

- [ ] **Step 2:** `bash tests/sammler.sh`. Expected: FAIL
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4:** Expected: 0 Fehler, Vertragstest liest `citrix`, `container` und `anmeldung`
- [ ] **Step 5: Commit** «Sammler fragt nach Citrix und Freigabe»

### Task 10: Auswertungen und Seite «Betrieb»

**Files:**
- Create: `src/AssessmentAssistent/Auswertungen/Betrieb.cs`, `Api/BetriebApi.cs`, `wwwroot/js/10-betrieb.js`
- Modify: `Program.cs`, `wwwroot/js/02-rahmen.js`, `03-kunden.js`, `app.css`, `index.html`
- Test: `tests/AssessmentAssistent.Tests/BetriebTests.cs`, `tests/ui/durchlauf.js`

**Interfaces:**
- Consumes: JSON aus Tasks 7 und 8, `Grenzwerte`, `Berichtswahl`
- Produces:

```csharp
public sealed record Phase(string Name, double? Sekunden);
public sealed record Anmeldebild(bool NurGruppenrichtlinien, int Anzahl, double Median, double? Langsamste10, IReadOnlyList<Phase> Phasen, string? Laengste, bool Auffaellig);
public sealed record Gruppenzeile(string Name, int Worker, int SitzungenMax, double CpuMax, string CpuWorker, double SpeicherMax, string SpeicherWorker);
public sealed record Stundenwert(int Stunde, double? CpuMittel, double? CpuMax, double? SpeicherMittel, double? SpeicherMax);
public sealed record Auslastungsbild(DateTime Von, DateTime Bis, IReadOnlyList<Gruppenzeile> Gruppen, IReadOnlyList<Stundenwert> Stunden);
public sealed record Containerbild(int Anzahl, IReadOnlyList<(string Klasse, int Anzahl)> Klassen, int Ohne90Tage, int? Verwaist, double? VerwaistGB, double? FreiProzent, bool WenigPlatz);
public static class Betrieb
{
    public static Anmeldebild? Anmeldung(IReadOnlyList<SystemDaten> systeme, Grenzwerte g);
    public static Auslastungsbild? Auslastung(IReadOnlyList<SystemDaten> systeme);
    public static Containerbild? Container(IReadOnlyList<SystemDaten> systeme);
}
```

  - `GET /api/akten/{id}/betrieb`, gleiche Hülle wie `/umgebung`. Seite `#/akte/{id}/betrieb`

- [ ] **Step 1: Failing tests**

```csharp
[Fact] void Citrix_geht_vor_Gruppenrichtlinien()
[Fact] void Ohne_Citrix_nur_Gruppenrichtlinien()          // Text sagt, dass die übrige Anmeldung fehlt
[Fact] void Mittel_aller_Worker_ist_nach_Stunden_gewichtet()
[Fact] void Stunde_ohne_Werte_bleibt_leer()               // keine Null in der Kurve
[Fact] void Genau_20_Prozent_frei_ist_nicht_auffaellig()  // 19,9 schon
[Fact] void Verwaist_null_heisst_nicht_pruefbar()
[Fact] void Zwei_Verwaltungsserver_zaehlen_Container_nicht_doppelt() // neuester Stand gilt
```

  Durchlauf: Seite nach Mockup, Lücke in der Kurve sichtbar, Werte per Maus und Tastatur ablesbar, Tabelle nennt dieselben Höchstwerte, Kundenakte zeigt die Karte «Betrieb». Breite 400 ohne waagrechtes Scrollen
- [ ] **Step 2:** `--filter BetriebTests` und Durchlauf. Expected: FAIL
- [ ] **Step 3: Umsetzen.** Kurven als eigenes SVG, Farben `#5C9C1E` und `#6E9BEA` (auf Farbenblindheit geprüft), Schwelle gestrichelt mit Beschriftung
- [ ] **Step 4:** Expected: PASS und «Durchlauf grün»
- [ ] **Step 5: Commit** «Seite Betrieb»

### Task 11: Bericht, Demo, Pull Request

**Files:**
- Modify: `Berichte/Auswertungskapitel.cs`, `demo/daten/*.json`, `README.md`, `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md` (Abschnitte 6, 16 und 19), `docs/superpowers/plans/2026-12-26-gesamtplan.md`
- Test: `BerichtsinhaltTests.cs`, `DemoTests.cs`

**Interfaces:**
- Consumes: `Auswertungsteil`
- Produces: `Auswertungskapitel.Betrieb(...)`, im Bericht nur Tabellen

- [ ] **Step 1: Failing tests**

```csharp
[Fact] void Bericht_nennt_Zeitraum_und_Anzahl_Anmeldungen()
[Fact] void Bericht_sagt_dass_Phasen_sich_ueberlappen()
[Fact] void Eigene_Schwellen_heissen_Erfahrungswert_fleXunite()
[Fact] void Demo_zeigt_auch_eine_Akte_ohne_Citrix()
```

- [ ] **Step 2:** `--filter "BerichtsinhaltTests|DemoTests"`. Expected: FAIL
- [ ] **Step 3: Umsetzen**
- [ ] **Step 4: Alles prüfen** wie in Task 6. Expected: 0 Fehler
- [ ] **Step 5: Commit, Pull Request** mit Bildern und einem Demo-Bericht. Merge erst nach Guys Karte

## Abnahme

- [ ] Alle acht Auswertungen aus Konzept Abschnitt 19 sind in der Demo zu sehen, auf der Seite und im vollen Bericht
- [ ] Ein ZIP des bisherigen Sammlers lässt sich weiter importieren
- [ ] Im ZIP steht kein Benutzername, kein Ordnername eines Containers und kein Endgerät
- [ ] Jeder Termin und Kandidat zeigt Quelle und Prüfdatum
- [ ] Danach: Erinnerung an die unabhängige Prüfung mit 3 Prüfern
