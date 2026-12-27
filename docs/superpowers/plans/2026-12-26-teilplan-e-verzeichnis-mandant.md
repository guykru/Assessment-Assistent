# Teilplan E: Active Directory und Entra ID (Etappen 9 und 10)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Der Sammler liest das lokale Active Directory und den Mandanten in Entra ID, die App prüft beides mit 30 Regeln und nennt die betroffenen Konten.

**Architecture:** Active Directory liest der Modus «Verwaltungsserver» per LDAP mit Bordmitteln. Entra ID ist ein eigener Modus mit dem Modul von Microsoft, nur GET. Die Regeln laufen durch den bestehenden Vergleich. Was sich nicht als einzelner Wert prüfen lässt, etwa bedingter Zugriff, leitet die App aus den Rohdaten ab, ohne KI und mit eigenen Tests.

**Tech Stack:** .NET 10, YamlDotNet, PowerShell 5.1, HTML, CSS, JavaScript. Keine neuen Pakete in der App. Beim Kunden für Entra ID: `Microsoft.Graph.Authentication`

**Spec:** `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`, Abschnitte 6, 8, 14 und 16. Regeln: von Guy am 26.12.2026 bestätigter Vorschlag, unten je Regel mit Pfad

**Mockups (mit diesem Plan zur Freigabe):** `docs/mockups/sammler-gui/5-active-directory.png`, `6-entra-id.png`, `docs/mockups/app/befund-konten.png`, `sammler-bereitstellen-verzeichnis.png`

**Lieferung:** zwei Pull Requests. Etappe 9: Tasks 1 bis 5. Etappe 10: Tasks 6 bis 10

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten. Einzige Verbindung ins Internet: lesende Abfragen an Microsoft im Modus «Entra ID».»
- «Der Vergleich ist reine Logik ohne KI.»
- «Jede Regel braucht eine öffentliche Herstellerquelle und ein Prüfdatum.»
- Kontonamen kommen nur aus Active Directory und Entra ID ins ZIP (Guy, 26.12.2026). Aus Ereignissen, Containern, Citrix und Gruppenrichtlinien weiterhin nie
- Ins ZIP kommen nur Namen von Konten, die eine Regel betrifft, keine Liste aller Benutzer. Weder Anzeigename noch Adresse, Beschreibung oder Telefon
- Kennwörter liest der Sammler nicht aus, auch nicht `cpassword`: Er meldet nur, dass es vorkommt, und in welcher Richtlinie
- Kontonamen stehen nie im Testbericht, nie im Protokoll und gehen nie an den KI-Dienst
- Nicht gelesen ist nie «in Ordnung». Im Zweifel «nicht prüfbar» mit Grund
- `sammler/*.ps1` bleiben PowerShell 5.1, UTF-8 mit BOM, CRLF. Jeder neue Befehl steht in `sammler/tests/Befehle.psd1`
- Nur erfundene Daten. Schweizer Rechtschreibung, die Oberfläche nutzt «Sie»

## Entscheide in diesem Plan (Annahmen, gelten mit der Freigabe als bestätigt)

| Punkt | Entscheid | Grund |
|---|---|---|
| Kontonamen | Befund in der App und voller Bericht nennen sie, «Eine Seite» nur die Anzahl | Folgt aus der Wahl «Namen ins ZIP». «Eine Seite» wird oft breit verteilt |
| Zustimmung des Kunden | Leseliste, Kurzanleitung und die Seite «Sammler bereitstellen» sagen, dass Namen ins ZIP kommen. Active Directory lässt sich abwählen | Der Kunde entscheidet vor dem Start |
| Lange Listen | Höchstens 500 Namen je Befund im ZIP, 50 im Bericht, die Anzahl stimmt immer | Unbenutzte Konten können Tausende sein |
| Zugriff auf Active Directory | LDAP mit `DirectorySearcher`, ohne Modul | Läuft ohne zusätzliche Werkzeuge. Der Typ ist laut Microsoft auch im Constrained Language Mode erlaubt |
| Umfang Active Directory | Die Domäne des Kontos, das den Sammler startet (meist auch die des Servers). Organisations- und Schema-Admins aus der Stammdomäne | Mehrere Domänen: je Domäne einmal auf einem Server dort starten |
| Unbenutzte Konten | Erst ab 104 Tagen gemeldet | Das Verzeichnis führt die letzte Anmeldung bis zu 14 Tage verzögert nach. So stimmt «seit 90 Tagen» sicher |
| Geschützte Benutzer | Mitglieder von «Protected Users» gelten bei AD-011 als nicht delegierbar, ab Funktionsebene 2012 R2 | Microsoft sperrt die Delegierung für sie |
| Leserechte in Entra ID | `User.Read` (eigenes Profil, vermutlich für die Anmeldung nötig, offen), `Policy.Read.All` und `RoleManagement.Read.Directory`, Rolle «Globaler Leser» | Reicht laut Microsoft für alle Abfragen, auch für PIM |
| Zustimmung im Mandanten | Der Sammler ruft `Connect-MgGraph` ohne `-Scopes` auf und prüft danach die Rechte. Fehlt eines: «nicht gelesen» | Mit `-Scopes` würde Microsoft die Zustimmung anfordern, das wäre eine Änderung |
| Anmeldung | `-ContextScope Process`, am Ende immer `Disconnect-MgGraph` | So bleibt auf dem Gerät keine Anmeldung gespeichert |
| Abrufbare Rollen (PIM) | Zählen mit, falls lesbar. Sonst sagt der Befund, dass sie fehlen | Neu belegt: dasselbe Leserecht genügt |
| Bedingter Zugriff | «Ja», «Nein» oder «nicht prüfbar» mit Grund. Gilt eine Richtlinie nur unter Bedingungen (Ort, Gerät, Risiko, einzelne Anwendungen), entscheidet der Berater | Ein falscher Befund ist schlimmer als eine sichtbare Lücke |
| ENT-012 | Nur «jede Anwendung» (`…microsoft-user-default-legacy`) ist ein Befund. Die von Microsoft verwaltete Einstellung gilt als erfüllt | Microsoft setzt sie bei neuen Mandanten als Standard |
| Fehlendes ZIP | Fehlt Active Directory oder Entra ID ganz, steht im Bericht ein Satz statt 15 Zeilen | Nicht jeder Kunde bestellt beides |
| Modell für den Bau | Beide Etappen mit Opus 5.6 | Personendaten, neuer Internetzugriff, viele Sonderfälle beim bedingten Zugriff |

## Was Guy tun muss

1. Mockups, Plan und die Entscheide oben freigeben
2. **Vor dem ersten Einsatz beim Kunden:** In der schriftlichen Erlaubnis stehen auch die Kontonamen
3. **Für Entra ID beim Kunden:** Konto mit «Globaler Leser», Modul installiert, einmalige Zustimmung durch einen Administrator

## Was offen bleibt

- Nie an einer echten Domäne und nie an einem echten Mandanten gelaufen
- `Connect-MgGraph` ohne `-Scopes`: Microsoft beschreibt das Verhalten nicht. Annahme: Es gelten die Rechte, denen schon zugestimmt ist. Stimmt das nicht, lautet das Ergebnis «nicht gelesen», eine Zustimmung entsteht nicht. Vor dem ersten Einsatz an einem Testmandanten prüfen
- Die Anwendung von Microsoft kann beim Kunden schon mehr Rechte haben. Der Sammler stellt trotzdem nur GET-Abfragen
- Ob `User.Read` für die Anmeldung nötig ist. Microsoft beschreibt es nicht, der Administrator stimmt vorsorglich zu
- Eine Rolle, die fest und abrufbar gelistet ist, gilt als gerade abgerufen, nicht als dauerhaft (Annahme)
- Ob die drei Rechte genügen, um «Gast» und «synchronisiert» zu lesen. Fehlen die Angaben, sind ENT-007 bis 009 «nicht prüfbar»
- Mindestversion des Moduls: Microsoft nennt keine. Der Sammler schreibt die gefundene Version ins ZIP
- Ob das Anmeldefenster von Microsoft neben dem Fenster des Sammlers sauber erscheint
- Gruppen mit Administratorrolle: Ihre Mitglieder zu lesen bräuchte ein weiteres Recht. Der Befund nennt die Gruppe und sagt, dass Mitglieder nicht gezählt sind
- Sicherheitsstandards sperren den Gerätecode laut Microsoft. Ob das bei Mandanten von vor dem 01.07.2026 schon überall gilt, ist nicht klar

## Quellen (gelesen am 26.12.2026)

| Thema | Quelle |
|---|---|
| Konten, 180 und 90 Tage, Gruppen | https://learn.microsoft.com/en-us/defender-for-identity/security-posture-assessments/accounts |
| Letzte Anmeldung, 9 bis 14 Tage verzögert | https://techcommunity.microsoft.com/blog/askds/8220the-lastlogontimestamp-attribute8221-8211-8220what-it-was-designed-for-and-h/396204 |
| Geschützte Benutzer | https://learn.microsoft.com/en-us/windows-server/identity/ad-ds/manage/how-to-configure-protected-accounts |
| Kennwörter in Richtlinien | https://learn.microsoft.com/en-us/security-updates/SecurityBulletins/2014/ms14-025 |
| Erlaubte Typen | https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_language_modes |
| Anmeldung am Mandanten | https://learn.microsoft.com/en-us/powershell/microsoftgraph/authentication-commands?view=graph-powershell-1.0 |
| Rollen und abrufbare Rollen | https://learn.microsoft.com/en-us/graph/api/rbacapplication-list-roleassignments?view=graph-rest-1.0 und https://learn.microsoft.com/en-us/graph/api/rbacapplication-list-roleeligibilityschedules?view=graph-rest-1.0 |
| Bedingter Zugriff, Felder | https://learn.microsoft.com/en-us/graph/api/resources/conditionalaccessconditionset?view=graph-rest-1.0 und https://learn.microsoft.com/en-us/graph/api/resources/conditionalaccessgrantcontrols?view=graph-rest-1.0 |
| 14 Rollen mit Pflicht zur mehrstufigen Anmeldung | https://learn.microsoft.com/en-us/entra/identity/conditional-access/policy-old-require-mfa-admin |
| Kennungen der Rollen | https://learn.microsoft.com/en-us/entra/identity/role-based-access-control/permissions-reference |
| Sicherheitsstandards | https://learn.microsoft.com/en-us/entra/fundamentals/security-defaults |
| Zustimmung durch Benutzer | https://learn.microsoft.com/en-us/entra/identity/enterprise-apps/manage-app-consent-policies |

## Review Focus

1. Kontoname an falscher Stelle: Testbericht, Protokoll, Fehlergrund, «Eine Seite», Dateiname (Tasks 2, 3, 5, 7)
2. Gleich viele, aber andere Konten nach einem neuen Import: Eine bewusste Annahme darf nicht weitergelten (Task 1)
3. Verzeichnis antwortet nur teilweise, etwa ohne Zugriff auf die Stammdomäne: «nicht prüfbar» statt «0 Konten» (Task 2)
4. Verschachtelte Gruppen im Kreis, Mitglieder aus anderen Domänen, primäre Gruppe (Task 2)
5. Richtlinie nur im Berichtsmodus, mit «oder» verknüpft oder nur für einzelne Orte: nie «Ja» (Task 8)
6. Zwei Verwaltungsserver derselben Domäne: kein doppelter Befund, der neuste Stand gilt (Task 1)

---

## Etappe 9: Active Directory

### Task 1: Konten in Befunden

**Files:**
- Modify: `src/AssessmentAssistent/Regeln/Regel.cs`, `RegelLader.cs`, `Pruefer.cs`, `Bewerter.cs`, `Akten/Bearbeitungen.cs`, `regeln/LIESMICH.md`
- Test: `RegelLaderTests.cs`, `PrueferTests.cs`, `BewerterTests.cs`, `BearbeitungenTests.cs`

**Interfaces:**
- Produces:
  - Regelfeld `einzelheiten`, wahlfrei: Pfad zu einer Liste von Texten mit demselben ersten Teil wie der Pfad der Regel, etwa `ad/Konten/Spn/Namen`. Nicht bei Ereignisregeln
  - `Regel.Einzelheiten: string?`, `Einzelergebnis.Einzelheiten: IReadOnlyList<string>?`, `Ergebnis.Einzelheiten: IReadOnlyList<string>?`, alle am Ende mit Standard `null`, damit gespeicherte Bewertungen lesbar bleiben
  - `Ergebnis.Merkmal: string`: `Gelesen`, bei vorhandenen Einzelheiten dazu der SHA-256 der sortierten Liste. `Akzeptieren` speichert es, `Verbinde` vergleicht damit
  - Ein Wert der Form `{ "Offen": "Grund" }` ergibt «nicht prüfbar» mit diesem Grund
  - `Bewerter`: Regeln mit `bereich: ad` nehmen je `ad/Domaene` nur das System mit dem spätesten `Beginn`. Server ohne `ad` zählen nicht, solange einer `ad` geliefert hat

- [x] **Step 1: Failing tests**

```csharp
[Fact] void Regel_mit_Einzelheiten_wird_geladen()
[Fact] void Einzelheiten_aus_anderem_Bereich_werden_abgelehnt()
[Fact] void Abweichung_nennt_die_Konten()                       // ["a.muster", "b.muster"]
[Fact] void Erfuellte_Regel_ohne_Liste_bleibt_ohne_Einzelheiten()
[Fact] void Einzelner_Name_ohne_Klammern_gilt_als_Liste()       // PowerShell 5.1
[Fact] void Offen_im_Wert_heisst_nicht_pruefbar_mit_Grund()
[Fact] void Annahme_gilt_nicht_mehr_wenn_andere_Konten_betroffen_sind()  // gleiche Anzahl
[Fact] void Annahme_von_frueher_ohne_Einzelheiten_gilt_weiter()
[Fact] void Zwei_Server_derselben_Domaene_zaehlen_einmal()
[Fact] void Zwei_Domaenen_zaehlen_beide()
[Fact] void Server_ohne_Active_Directory_ist_keine_Luecke_neben_einem_mit()
```

- [x] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --nologo --filter "RegelLaderTests|PrueferTests|BewerterTests|BearbeitungenTests"`. Expected: FAIL
- [x] **Step 3: Umsetzen**
- [x] **Step 4:** Expected: PASS
- [x] **Step 5: Commit** «Regeln können betroffene Konten nennen»

### Task 2: Sammler liest Active Directory

**Files:**
- Modify: `sammler/Sammler.ps1`, `sammler/tests/Befehle.psd1`, `sammler/tests/Attrappen.psm1`
- Test: `sammler/tests/Test-Sammler.ps1`, `tests/AssessmentAssistent.Tests/SammlerVertragTests.cs`

**Interfaces:**
- Produces:
  - `Find-Eintraege([string]$Basis, [string]$Filter, [string[]]$Felder)`: einzige Funktion mit LDAP-Suche, seitenweise mit 500, nur lesend
  - `Get-Mitglieder([string]$GruppenDn)`: folgt `member` samt Bereichen über 1500 und der primären Gruppe, merkt besuchte Gruppen, höchstens 5000 Konten. Jedes Konto: `Dn`, `Name`, `Rid`, `Merkmale`
  - `Get-Kontoliste($Konten)`: `@{ Anzahl; Namen }`, sortiert, höchstens 500 Namen, deaktivierte mit « (deaktiviert)»
  - `Read-Ad`, Bereich `ad`, schreibt `ad.json`:

```json
{ "Domaene": "muster.example", "KrbtgtTage": 912, "Computerkontingent": 10, "GastAktiv": false, "Mindestlaenge": 7,
  "Gruppen": { "OrganisationsAdmins": { "Anzahl": 1, "Namen": ["a.beispiel.adm"] }, "SchemaAdmins": {}, "DomaenenAdmins": {}, "Operatoren": {} },
  "Konten": { "Delegierung": {}, "OhneVorauthentifizierung": {}, "OhneSicheresKennwort": {}, "Spn": {}, "Delegierbar": {}, "Unbenutzt": {} },
  "Richtlinien": { "Kennwort": { "Anzahl": 1, "Namen": ["Muster Laufwerke"] } } }
```

  Leere Objekte stehen hier nur kurz für `{ "Anzahl": 0, "Namen": [] }`

**Festlegungen:**

| Angabe | So gelesen |
|---|---|
| Name | `sAMAccountName`. Aus einer anderen Domäne mit deren erstem Namensteil davor: `ANDERE\a.muster` |
| Gruppen | Über die feste Kennung, nicht über den Namen: 512 Domänen-Admins, 519 Organisations-Admins, 518 Schema-Admins, `S-1-5-32-544` Administratoren, 548 bis 551 Operatoren (mit `S-1-5-32-`) |
| OrganisationsAdmins, DomaenenAdmins | Ohne das eingebaute Konto mit Kennung 500. SchemaAdmins mit ihm |
| Operatoren | Name mit Gruppe: «svc-muster (Sicherungs-Operatoren)» |
| Delegierung | `userAccountControl` 0x80000, ohne primäre Gruppe 516 und 521, nur aktive |
| OhneVorauthentifizierung | 0x400000, nur aktive |
| OhneSicheresKennwort | 0x20 oder 0x80, nur aktive |
| Spn, Delegierbar | Aktive Mitglieder der Gruppen 512, 518, 519 und 544. Delegierbar: ohne 0x100000 und nicht in «Protected Users» (525), diese zählt erst ab Funktionsebene 6 |
| Unbenutzt | Aktive Benutzer mit `lastLogonTimestamp` älter als 90 Tage plus `msDS-LogonTimeSyncInterval` (leer: 14, bei 0: nicht lesbar), oder nie angemeldet und ebenso lange angelegt |
| Richtlinien/Kennwort | XML-Dateien in SYSVOL mit nicht leerem `cpassword`. Nur der Name der Richtlinie, bei fehlendem Eintrag «Ordner ohne Richtlinie» |

- [x] **Step 1: Failing tests**

```powershell
Pruefe 'AD: Namen nur von betroffenen Konten'                    # unauffälliges «c.unbeteiligt» fehlt im ZIP
Pruefe 'AD: weder Anzeigename noch Adresse noch Beschreibung im ZIP'
Pruefe 'AD: kein Kontoname in Testbericht, Protokoll und Grund'
Pruefe 'AD: Gruppen im Kreis beenden den Lauf nicht'
Pruefe 'AD: Mitglied über die primäre Gruppe zählt'
Pruefe 'AD: Mitglied aus anderer Domäne trägt deren Namen'
Pruefe 'AD: deutsche Gruppennamen'                               # Suche über die Kennung
Pruefe 'AD: Stammdomäne nicht erreichbar → nur diese Gruppen nicht lesbar'
Pruefe 'AD: 103 Tage ohne Anmeldung nicht gemeldet, 105 schon'
Pruefe 'AD: nie angemeldet und gestern angelegt nicht gemeldet'
Pruefe 'AD: Mitglied von Protected Users ist nicht delegierbar'
Pruefe 'AD: Domänencontroller zählen nicht bei Delegierung'
Pruefe 'AD: cpassword-Wert kommt nie ins ZIP, leerer Wert zählt nicht'
Pruefe 'AD: 700 unbenutzte Konten → Anzahl 700, 500 Namen'
Pruefe 'AD: Server ohne Domäne → nicht gelesen mit Grund'
Pruefe 'AD: Abbruch wirkt auch mitten in einer Gruppe'
```

- [x] **Step 2:** `bash tests/sammler.sh`. Expected: FAIL bei den neuen Prüfungen
- [x] **Step 3: Umsetzen.** `adsi` und `adsisearcher` nur in `Find-Eintraege` und der schon bestehenden `Find-Verzeichniskonto` erlauben. Namen gehen an der Bereinigung vorbei, aber nur über `Get-Kontoliste`
- [x] **Step 4:** Expected: 0 Fehler, auch im Constrained Language Mode, Vertragstest liest `ad`
- [x] **Step 5: Commit** «Sammler liest Active Directory»

### Task 3: Fenster, Textmodus, Anleitung

**Files:**
- Modify: `sammler/Sammler.ps1`, `sammler/LIESMICH.txt`, `wwwroot/js/06-sammler.js`, `tests/sammler-windows.ps1`
- Test: `sammler/tests/Test-Sammler.ps1`

**Interfaces:**
- Consumes: `Read-Ad`
- Produces: Schalter `-OhneActiveDirectory`, `$Auftrag.ActiveDirectory: bool` mit Standard `$true`. Kästchen im Fenster nach `5-active-directory.png`. Der Satz zur Weitergabe lautet mit Active Directory «Es enthält Servernamen, Einstellungen und Namen von Konten.»

- [x] **Step 1: Failing tests**

```powershell
Pruefe 'Abgewählt: Bereich fehlt in Schritten und Leseliste, kein LDAP'
Pruefe 'Leseliste nennt, dass Namen ins ZIP kommen'
Pruefe 'Ändern des Kästchens verlangt neue Bestätigung'
Pruefe 'Textmodus fragt nach Active Directory, Enter heisst ja'
Pruefe 'Neustart als Administrator übergibt die Abwahl'
Pruefe 'Satz zur Weitergabe nennt Namen nur, wenn sie im ZIP stehen'
```

- [x] **Step 2:** `bash tests/sammler.sh`. Expected: FAIL
- [x] **Step 3: Umsetzen.** `LIESMICH.txt`, Abschnitt «Nicht im ZIP», anpassen: Ausnahme Active Directory
- [x] **Step 4:** Expected: 0 Fehler
- [x] **Step 5: Commit** «Active Directory im Fenster und im Textmodus»

### Task 4: 15 Regeln zu Active Directory

**Files:**
- Create: `regeln/ad/AD-001.yaml` bis `AD-015.yaml`
- Modify: `regeln/STAND` (0.7), `regeln/LIESMICH.md`
- Test: `EinstellungsregelnTests.cs`

**Interfaces:**
- Consumes: `ad.json`, Feld `einzelheiten`
- Produces: 15 Regeln mit `gilt_fuer: verwaltungsserver`. `Anzahl`-Pfade tragen die Liste `Namen` daneben als `einzelheiten`

| Regel | Pfad unter `ad/` | Vergleich | Schwere |
|---|---|---|---|
| AD-001 | `KrbtgtTage` | hoechstens 180 | hoch |
| AD-002 | `Computerkontingent` | gleich 0 | mittel |
| AD-003 | `Gruppen/OrganisationsAdmins/Anzahl` | gleich 0 | hoch |
| AD-004 | `Gruppen/SchemaAdmins/Anzahl` | gleich 0 | mittel |
| AD-005 | `Gruppen/DomaenenAdmins/Anzahl` | gleich 0 | mittel |
| AD-006 | `Gruppen/Operatoren/Anzahl` | gleich 0 | mittel |
| AD-007 | `Konten/Delegierung/Anzahl` | gleich 0 | hoch |
| AD-008 | `Konten/OhneVorauthentifizierung/Anzahl` | gleich 0 | hoch |
| AD-009 | `Konten/OhneSicheresKennwort/Anzahl` | gleich 0 | hoch |
| AD-010 | `Konten/Spn/Anzahl` | gleich 0 | hoch |
| AD-011 | `Konten/Delegierbar/Anzahl` | gleich 0 | mittel |
| AD-012 | `Konten/Unbenutzt/Anzahl` | gleich 0 | mittel |
| AD-013 | `GastAktiv` | gleich false | hoch |
| AD-014 | `Richtlinien/Kennwort/Anzahl` | gleich 0 | hoch |
| AD-015 | `Mindestlaenge` | mindestens 8 | mittel |

- [x] **Step 1: Failing tests:** je Regel ein Fall «abweichend» an der Grenze, einer «erfüllt», einer «nicht lesbar» (Theory mit ID, Pfad, Wert, Ergebnis). Dazu `Active_Directory_hat_15_Regeln()` und `Alle_Quellen_sind_von_Microsoft()`
- [x] **Step 2:** `--filter EinstellungsregelnTests`. Expected: FAIL
- [x] **Step 3: Umsetzen.** Quellen aus dem bestätigten Vorschlag. Die Massnahme zu AD-001 nennt: zweimal ändern, dazwischen mindestens 10 Stunden warten. AD-011 warnt vor Dienstkonten, die Delegierung brauchen. Grenzen in `regeln/LIESMICH.md`: Dienstkonten bei AD-012, eigene Kennwortrichtlinien bei AD-015
- [x] **Step 4:** Expected: PASS
- [x] **Step 5: Commit** «15 Regeln zu Active Directory»

### Task 5: Anzeige, Bericht, Demo, Pull Request

**Files:**
- Modify: `wwwroot/js/04-befunde.js`, `Berichte/Berichtsinhalt.cs`, `PdfBericht.cs`, `WordBericht.cs`, `Demo/DemoDaten.cs`, `demo/daten/*.json`, `README.md`, Konzept, Gesamtplan
- Test: `BerichtsinhaltTests.cs`, `PdfBerichtTests.cs`, `WordBerichtTests.cs`, `DemoTests.cs`, `KiTests.cs`, `tests/ui/durchlauf.js`

**Interfaces:**
- Consumes: `Ergebnis.Einzelheiten`
- Produces: `Berichtsbefund.Einzelheiten: IReadOnlyList<string>`, auf «Eine Seite» leer. Die Zeile heisst wie der letzte Teil des Pfads: «Namen» oder «Ausnahmen»

- [x] **Step 1: Failing tests**

```csharp
[Fact] void Voller_Bericht_nennt_die_Konten()
[Fact] void Eine_Seite_nennt_keine_Kontonamen()
[Fact] void Ab_51_Konten_steht_und_weitere()                    // «und 12 weitere»
[Fact] void Gekuerzte_Liste_aus_dem_ZIP_nennt_die_volle_Anzahl()
[Fact] void Fehlendes_Active_Directory_ist_ein_Satz()           // statt 15 Zeilen «nicht prüfbar»
[Fact] void Alte_Berichte_ohne_Konten_behalten_ihre_Pruefsumme()
[Fact] void KI_Anfrage_enthaelt_keinen_Kontonamen()
[Fact] void Demo_zeigt_Active_Directory()
```

  Durchlauf: Befund nach `befund-konten.png`, lange Liste klappt nach 20 Namen auf, Breite 400 ohne waagrechtes Scrollen
- [x] **Step 2:** Betroffene Tests und Durchlauf. Expected: FAIL
- [x] **Step 3: Umsetzen**
- [x] **Step 4: Alles prüfen:** `dotnet test`, `bash tests/sammler.sh`, Durchlauf, `bash tests/container.sh`, Demo-Bericht ansehen. Expected: 0 Fehler
- [x] **Step 5: Commit, Pull Request** mit Bildern und Demo-Bericht. Merge erst nach Guys Karte

---

## Etappe 10: Entra ID

### Task 6: Sammler meldet sich an und fragt nur mit GET

**Files:**
- Modify: `sammler/Sammler.ps1`, `sammler/tests/Befehle.psd1`, `sammler/tests/Attrappen.psm1`
- Test: `sammler/tests/Test-Sammler.ps1`

**Interfaces:**
- Produces:
  - `Connect-Mandant`: lädt `Microsoft.Graph.Authentication`, ruft `Connect-MgGraph -ContextScope Process -NoWelcome` ohne `-Scopes`, liest `Get-MgContext`. Liefert `@{ MandantId; Rechte; Modul; Grund }`
  - `Get-Graph([string]$Pfad)`: einziger Ort mit `Invoke-MgGraphRequest`, immer `-Method GET`, nur relative Pfade ab `/v1.0/`. Folgt `@odata.nextLink` nur zu `https://graph.microsoft.com/v1.0/`, höchstens 100 Seiten
  - `Disconnect-Mandant`: läuft in jedem Fall, auch nach Fehler und Abbruch

- [x] **Step 1: Failing tests**

```powershell
Pruefe 'Entra: nur GET, kein anderer Befehl des Moduls erlaubt'
Pruefe 'Entra: Anmeldung ohne -Scopes, nur für diesen Prozess'
Pruefe 'Entra: fehlendes Recht → nicht gelesen, keine Abfrage gestellt'   # Grund nennt das Recht
Pruefe 'Entra: Abmeldung nach Erfolg, Fehler und Abbruch'
Pruefe 'Entra: Folgeseite auf fremdem Host → bricht ab'
Pruefe 'Entra: Modul fehlt → nicht gelesen, nichts installiert'
Pruefe 'Entra: Anmeldung abgebrochen → nicht gelesen'
Pruefe 'Andere Modi rufen das Modul nie auf'
```

- [x] **Step 2:** `bash tests/sammler.sh`. Expected: FAIL
- [x] **Step 3: Umsetzen**
- [x] **Step 4:** Expected: 0 Fehler
- [x] **Step 5: Commit** «Sammler meldet sich lesend an Entra ID an»

### Task 7: Sammler liest Einstellungen und Rollen

**Files:**
- Modify: `sammler/Sammler.ps1`, `sammler/LIESMICH.txt`, `sammler/Sammler-starten.cmd` (falls nötig), `wwwroot/js/06-sammler.js`
- Test: `sammler/tests/Test-Sammler.ps1`, `SammlerVertragTests.cs`

**Interfaces:**
- Consumes: Task 6
- Produces: `-Modus EntraId`, System `Mandant`, zwei Bereiche:

```json
entra.json        { "MandantId": "…", "Modul": "2.x", "Sicherheitsstandards": false,
                    "Richtlinien": [{ "Name": "…", "Zustand": "enabled", "Alle": true, "Rollen": ["62e9…"], "OhneRollen": [], "Benutzer": 0, "Gruppen": 0,
                      "OhneBenutzer": 2, "OhneGruppen": 1, "OhneGaeste": false, "AlleAnwendungen": true, "OhneAnwendungen": 0,
                      "Programme": ["all"], "Verfahren": ["deviceCodeFlow"], "Bedingungen": ["Orte"], "Verknuepfung": "OR", "Verlangt": ["mfa"], "Staerke": false }],
                    "Sms": true, "Anruf": false, "AppsRegistrieren": true, "MandantenErstellen": true,
                    "Zustimmung": ["managePermissionGrantsForSelf.…"], "Einladen": "everyone", "Gastrolle": "10dae51f-…" }
entra-rollen.json { "AbrufbareGelesen": true,
                    "Zuweisungen": [{ "Rolle": "62e9…", "Art": "Benutzer", "Name": "a.beispiel@muster.example", "Aktiv": true, "Gast": false, "Synchronisiert": true, "Abrufbar": false, "Mandantweit": true }] }
```

  - `Art`: Benutzer, Gruppe, Anwendung, Unbekannt. `Gast`, `Synchronisiert`, `Aktiv` sind `null`, wenn nicht lesbar. Dasselbe Konto in derselben Rolle steht einmal da, dauerhaft geht vor abrufbar
  - Von Ausnahmen kommen nur Zahlen ins ZIP. `Bedingungen` nennt nur die Art: Orte, Plattformen, Geräte, Risiko
- Abfragen: `policies/identitySecurityDefaultsEnforcementPolicy`, `identity/conditionalAccess/policies`, `policies/authenticationMethodsPolicy`, `policies/authorizationPolicy`, `roleManagement/directory/roleAssignments?$expand=principal`, `roleManagement/directory/roleEligibilitySchedules?$expand=principal`

- [x] **Step 1: Failing tests**

```powershell
Pruefe 'Entra: eine gescheiterte Abfrage lässt die übrigen stehen'        # teilweise, NichtLesbar nennt das Feld
Pruefe 'Entra: keine abrufbaren Rollen lesbar → AbrufbareGelesen false'
Pruefe 'Entra: Name nur bei Rolleninhabern, kein Anzeigename'
Pruefe 'Entra: Kennung eines ausgenommenen Benutzers fehlt im ZIP'
Pruefe 'Entra: unbekannte Art einer Bedingung heisst «Andere»'            # nie still weglassen
Pruefe 'Entra: Konto ohne lesbare Angaben → null, nicht false'
Pruefe 'Entra: kein Kontoname in Testbericht und Protokoll'
Pruefe 'Entra: Fenster und Textmodus sagen «Internet: nur Abfragen an Microsoft»'
Pruefe 'Übrige Modi sagen weiterhin «Kein Internetzugriff»'
```

- [x] **Step 2:** `bash tests/sammler.sh`. Expected: FAIL
- [x] **Step 3: Umsetzen.** Fenster nach `6-entra-id.png`, Seite «Sammler bereitstellen» nach `sammler-bereitstellen-verzeichnis.png`. Der Befehl für den Administrator steht dort und in `LIESMICH.txt`, samt dem Häkchen «Im Namen Ihrer Organisation zustimmen» und dem Weg, die Zustimmung wieder zu entfernen
- [x] **Step 4:** Expected: 0 Fehler, Vertragstest liest beide Bereiche
- [x] **Step 5: Commit** «Sammler liest Entra ID»

### Task 8: Bedingten Zugriff und Rollen auswerten

**Files:**
- Create: `src/AssessmentAssistent/Regeln/Mandant.cs`, `listen/entra-rollen.yaml`
- Modify: `Regeln/Bewerter.cs`, `Auswertungen/Listen.cs`, `listen/LIESMICH.md`
- Test: `tests/AssessmentAssistent.Tests/MandantTests.cs`, `ListenTests.cs`

**Interfaces:**
- Consumes: `entra.json`, `entra-rollen.json`
- Produces: `Mandant.Ergaenze(SystemDaten mandant, IReadOnlySet<string> hoheRechte): SystemDaten`. Fügt den Bereich `mandant` an, mit
  - `Grundschutz`, `MfaAdministratoren`, `MfaAlle`, `VeraltetGesperrt`, `GeraetecodeGesperrt`: je `{ "Wert": "Ja" | "Nein" | { "Offen": "Grund" }, "Ausnahmen": ["Richtlinie «X»: 2 Benutzer, 1 Gruppe"] }`
  - `SmsOderAnruf`: «Ja» oder «Nein»
  - `GlobaleAdmins`, `CloudAdmins`, `Synchronisiert`, `Gaeste`: `{ "Anzahl": Zahl | { "Offen": "Grund" }, "Namen": [] }`
- `Bewerter.Bewerte` ruft es für Systeme im Modus `EntraId` auf. `listen/entra-rollen.yaml`: die 14 Rollen mit Kennung, Quelle und Prüfdatum

**So wird entschieden:**

1. Sicherheitsstandards an: alle fünf Werte «Ja»
2. Nur Richtlinien mit Zustand `enabled` zählen. Gibt es nur welche im Berichtsmodus: «Nein», die Richtlinie steht unter Ausnahmen als «nur Berichtsmodus»
3. Eine Richtlinie gilt **ohne Vorbehalt**, wenn sie alle Anwendungen ohne Ausnahme erfasst und keine `Bedingungen` hat. Mehrstufig verlangt sie, wenn `mfa` oder `Staerke` mit `AND` verknüpft oder die einzige Vorgabe ist
4. `MfaAlle`: eine solche Richtlinie für alle Benutzer. `MfaAdministratoren`: dieselbe, oder solche Richtlinien erfassen zusammen alle 14 Rollen. Rollen unter `OhneRollen` gelten als nicht erfasst
5. `VeraltetGesperrt`: `block` für alle Benutzer, `Programme` enthält `exchangeActiveSync` und `other`, oder `all`. `GeraetecodeGesperrt`: `block` für alle Benutzer mit `deviceCodeFlow`
6. Passt eine Richtlinie zum Zweck, aber nur mit Vorbehalt oder nur für einzelne Benutzer und Gruppen: `Offen`, der Grund nennt Richtlinie und Vorbehalt. Passt keine: «Nein»
7. Rollen: nur mandantweite Zuweisungen von Benutzern, jedes Konto einmal. Hält eine Gruppe die Rolle, ist die Anzahl `Offen`, ausser der Befund steht schon ohne sie fest (ENT-006 ab 5, ENT-007 ab 2, ENT-008 und 009 ab 1)
8. `CloudAdmins`: aktiv, nicht synchronisiert, kein Gast. `Synchronisiert` und `Gaeste` über alle 14 Rollen. Ein `null` in der nötigen Angabe ergibt `Offen`, mit derselben Ausnahme wie in 7

- [x] **Step 1: Failing tests**

```csharp
[Fact] void Sicherheitsstandards_erfuellen_alle_fuenf()
[Fact] void Berichtsmodus_zaehlt_nicht()
[Fact] void Mfa_oder_konformes_Geraet_ist_offen()
[Fact] void Authentifizierungsstaerke_zaehlt_als_mehrstufig()
[Fact] void Ausnahme_fuer_Orte_ist_offen_und_nennt_die_Richtlinie()
[Fact] void Ausgenommene_Benutzer_aendern_Ja_nicht_und_werden_genannt()
[Fact] void Zwei_Richtlinien_decken_zusammen_alle_Rollen()
[Fact] void Dreizehn_von_vierzehn_Rollen_ist_Nein()              // Ausnahmen nennen die fehlende Rolle
[Fact] void Alte_Verfahren_nur_halb_gesperrt_ist_offen()
[Fact] void Keine_Richtlinie_ist_Nein()
[Fact] void Bedingter_Zugriff_nicht_lesbar_ist_nicht_pruefbar()  // auch wenn die Standards aus sind
[Fact] void Vier_Admins_und_eine_Gruppe_ist_offen()
[Fact] void Fuenf_Admins_und_eine_Gruppe_ist_abweichend()
[Fact] void Rolle_nur_fuer_eine_Verwaltungseinheit_zaehlt_nicht()
[Fact] void Synchronisiert_unbekannt_ist_nicht_nein()
```

- [x] **Step 2:** `--filter "MandantTests|ListenTests"`. Expected: FAIL
- [x] **Step 3: Umsetzen**
- [x] **Step 4:** Expected: PASS
- [x] **Step 5: Commit** «Bedingten Zugriff und Rollen auswerten»

### Task 9: 15 Regeln zu Entra ID

**Files:**
- Create: `regeln/entra/ENT-001.yaml` bis `ENT-015.yaml`
- Modify: `regeln/STAND` (0.8), `regeln/LIESMICH.md`
- Test: `EinstellungsregelnTests.cs`

**Interfaces:**
- Consumes: Bereiche `mandant` und `entra`
- Produces: 15 Regeln mit `gilt_fuer: entra-id`, `bereich: entra`

| Regel | Pfad | Vergleich | Schwere |
|---|---|---|---|
| ENT-001 | `mandant/Grundschutz/Wert` | gleich Ja | hoch |
| ENT-002 | `mandant/MfaAdministratoren/Wert` | gleich Ja | hoch |
| ENT-003 | `mandant/MfaAlle/Wert` | gleich Ja | hoch |
| ENT-004 | `mandant/VeraltetGesperrt/Wert` | gleich Ja | hoch |
| ENT-005 | `mandant/GeraetecodeGesperrt/Wert` | gleich Ja | mittel |
| ENT-006 | `mandant/GlobaleAdmins/Anzahl` | hoechstens 4 | mittel |
| ENT-007 | `mandant/CloudAdmins/Anzahl` | mindestens 2 | hoch |
| ENT-008 | `mandant/Synchronisiert/Anzahl` | gleich 0 | hoch |
| ENT-009 | `mandant/Gaeste/Anzahl` | gleich 0 | hoch |
| ENT-010 | `entra/AppsRegistrieren` | gleich false | mittel |
| ENT-011 | `entra/MandantenErstellen` | gleich false | mittel |
| ENT-012 | `entra/Zustimmung` | fehlt `managePermissionGrantsForSelf.microsoft-user-default-legacy` | mittel |
| ENT-013 | `entra/Einladen` | gleich none, adminsAndGuestInviters oder adminsGuestInvitersAndAllMembers | mittel |
| ENT-014 | `entra/Gastrolle` | gleich `2af84b1e-32c8-42b7-82bc-daa82404023b` | tief |
| ENT-015 | `mandant/SmsOderAnruf` | gleich Nein | mittel |

- [x] **Step 1: Failing tests:** je Regel «abweichend», «erfüllt», «nicht lesbar» wie in Task 4, dazu `Von_Microsoft_verwaltete_Zustimmung_ist_erfuellt()`, `Ohne_Zustimmung_durch_Benutzer_ist_erfuellt()` und `Entra_hat_15_Regeln()`
- [x] **Step 2:** `--filter EinstellungsregelnTests`. Expected: FAIL
- [x] **Step 3: Umsetzen.** Die Massnahmen zu ENT-002 und 003 raten, zwei Notfallkonten auszunehmen und zuerst im Berichtsmodus zu prüfen. Texte ohne interne Werte wie `everyone`: Der Befund zeigt eine deutsche Bezeichnung für Einladen und Gastrolle
- [x] **Step 4:** Expected: PASS
- [x] **Step 5: Commit** «15 Regeln zu Entra ID»

### Task 10: Bericht, Demo, Pull Request

**Files:**
- Modify: `Berichte/Berichtsinhalt.cs`, `Akten/Uebersicht.cs`, `demo/daten/*.json`, `README.md`, Konzept (Abschnitte 6, 8, 16), Gesamtplan
- Test: `BerichtsinhaltTests.cs`, `UebersichtTests.cs`, `DemoTests.cs`, `tests/ui/durchlauf.js`

**Interfaces:**
- Consumes: alles Obige
- Produces: Der Bereich «Entra ID» fasst `entra` und `entra-rollen` zusammen. Ist nur einer gelesen, steht «teilweise gelesen» samt Grund

- [x] **Step 1: Failing tests**

```csharp
[Fact] void Nur_Rollen_gelesen_heisst_teilweise()
[Fact] void Bericht_sagt_dass_abrufbare_Rollen_fehlen()
[Fact] void Bericht_nennt_Ausnahmen_der_Richtlinien()
[Fact] void Demo_zeigt_Entra_ID_und_eine_Akte_ohne()
```

- [x] **Step 2:** Betroffene Tests und Durchlauf. Expected: FAIL
- [x] **Step 3: Umsetzen**
- [x] **Step 4: Alles prüfen** wie in Task 5. Expected: 0 Fehler
- [ ] **Step 5: Commit, Pull Request** mit Bildern und Demo-Bericht. Merge erst nach Guys Karte

## Abweichungen beim Bau der Etappe 10

- Ins ZIP kommen nur die Inhaber der 14 Rollen mit hohen Rechten. Mit Namen stehen dort nur globale Administratoren, Gäste und synchronisierte Konten, die übrigen als «Konto-N»
- Die Regeln ENT-010 bis 014 lesen `mandant/…` statt `entra/…`. Die App übersetzt dort die Werte von Microsoft in Worte
- Zusätzlich gelesen: Stand der Umstellung der Anmeldeverfahren. Ist sie nicht abgeschlossen, bleibt ENT-015 offen
- Sind die abrufbaren Rollen nicht lesbar, sind ENT-006 bis 009 «nicht prüfbar», ausser der Befund steht schon fest
- Auch eine erfüllte Regel nennt im Bericht die Ausnahmen ihrer Richtlinien

## Abnahme

- [x] 30 Regeln sind geladen, jede mit Quelle und Prüfdatum
- [x] In der Demo sind beide Bereiche als Befund und im vollen Bericht zu sehen
- [x] Ein ZIP des bisherigen Sammlers lässt sich weiter importieren
- [x] Kontonamen stehen nur in den Bereichen `ad` und `entra-rollen`, nicht im Testbericht und nicht auf «Eine Seite»
- [x] Der Sammler nutzt vom Modul nur Anmelden, Zustand lesen, GET und Abmelden
- [x] Danach: Teilplan F, `2026-12-27-teilplan-f-praesentation-uebergabe.md`
