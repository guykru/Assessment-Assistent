# Assessment Assistent: Konzept der ersten Version

Stand: 26.12.2026 · Status: freigegeben von Guy am 26.12.2026, Ergänzung vom gleichen Tag (Demo-Modus, Abschnitt 18; acht weitere Auswertungen, Abschnitt 19; neue Etappen, Abschnitt 12) ebenfalls freigegeben · Nachgeführt am 28.12.2026 nach der fünften Prüfung · Grundlage: die Startanleitung von Guy. Sie ist nicht Teil des Repositorys

**Kennzeichnung:** «bestätigt» = von Guy am 26.12.2026 entschieden oder in der Startanleitung als bestätigt geführt. «Annahme» = Vorschlag, gilt mit der Freigabe dieses Konzepts als angenommen. «offen» = noch zu klären, mit Angabe bis wann.

---

## 1. Zweck

Der Assessment Assistent macht aus einer Citrix- und Microsoft-Umgebung in kurzer Zeit belegte Feststellungen. Ein Sammler liest beim Kunden nur lesend, eine lokale App bei fleXunite vergleicht mit Herstellervorgaben und erzeugt:

- eine Seite mit drei Befunden für «Die Zweitmeinung» (bestätigt)
- den vollen Bericht für das Festpreis-Assessment (bestätigt)

Später soll die vierteljährliche Wiederholung ein Abo ermöglichen (bestätigt). Die Regelsammlung ist der eigentliche Wert (bestätigt). Seit dem 28.12.2026 ist sie mit dem Repository öffentlich (bestätigt).

## 2. Ziele, Nicht-Ziele, Scheitern

### Ziele der ersten Version

- Vier Prüfbereiche: Defender und FSLogix auf Citrix-Workern, lokales Active Directory, Entra ID (bestätigt, Punkt 4)
- Regeln für Einstellungen, jede mit öffentlicher Herstellerquelle und Stand der Quelle
- Ereignisprotokolle auswerten: Abstürze, Office-Add-ins, Profile, Dienste, Defender, Citrix VDA
- Import, Dashboard, Befundliste, Präsentationsansicht, eine Seite, voller Bericht als Word und PDF
- Akte als Datei an einen Kollegen übergeben (bestätigt, Punkt 3)
- Demo-Modus mit erfundenen Daten (bestätigt, Abschnitt 18)
- Acht weitere Auswertungen, vom Vergleich der Worker bis zu ablaufenden Zertifikaten (bestätigt, Abschnitt 19)
- Gleiche Eingabe, gleicher Regelstand und gleiche Einstellungen ergeben immer das gleiche Ergebnis

### Nicht in der ersten Version

- Copilot, Virtualization Exit
- Zugang für Kunden, gemeinsamer Server, Abo-Vergleich zwischen Durchläufen
- KI-Texte, ausser Hinweisen zu Ereignissen ohne geprüfte Regel (Abschnitt 21, geändert am 26.12.2026)
- Automatisches Beheben von Abweichungen

### Was das Projekt scheitern liesse

- Ein falscher Befund beim Kunden, auch durch harmlose Ereignisse, die schlimm aussehen. Lieber «nicht prüfbar» als geraten.
- Ein Skript, das der Kunde aus Sicherheitsgründen nicht starten will.
- Eine Regelsammlung, die niemand aktuell hält.
- Eine erste Version, die wegen ihres Umfangs nie fertig wird. Deshalb die Etappen in Abschnitt 12.

## 3. Entscheide vom 26.12.2026

| Nr. | Frage | Entscheid | Stand |
|---|---|---|---|
| 1 | Bauweise | Sammler und lokale App (Variante A) | bestätigt |
| 2 | Wer bedient die App | Nur fleXunite. Der Kunde startet höchstens den Sammler | bestätigt |
| 3 | Betrieb | Eigener Laptop, dazu Akten-Export als Datei. Kein Server | bestätigt |
| 4 | Inhalt Version 1 | Defender, FSLogix, lokales AD und Entra ID | bestätigt |
| 5 | Signatur des Sammlers | In den Einstellungen wählbar: «Zertifikat von fleXunite», «Kunde signiert selbst», «unsigniert mit Prüfsumme». Standard vorerst «unsigniert mit Prüfsumme» | bestätigt |
| 6 | Testumgebung | Kein eigenes Labor. Test auf den Testsystemen eines Kunden, nicht in dessen Produktion | bestätigt, Zusage des Kunden offen |
| 7 | Eigentum | Das Werkzeug gehört Guy. fleXunite erhält ein schriftliches Nutzungsrecht | bestätigt, Schriftstück offen |
| 8 | Name | Kurze Websuche fand kein gleichnamiges Produkt. Markenregister nicht geprüft | offen bis vor dem Marktauftritt |
| 9 | Dashboard | Für den Berater, dazu eine Präsentationsansicht für das Kundengespräch | bestätigt |
| 10 | Schwelle für Ereignisse | Gleicher Absturz auf mindestens 3 Workern oder 10-mal im gewählten Zeitraum (Standard 14 Tage), in den Einstellungen änderbar | bestätigt |
| 11 | Zeitraum der Ereignisse | Standard 14 Tage, beim Start des Sammlers änderbar, höchstens 30 Tage | bestätigt |
| Zusatz | Demo-Modus | Nach dem Vorbild von Release Master, in den Einstellungen ein- und ausschaltbar | bestätigt |
| Zusatz | Docker | Zusätzliche Variante neben den Paketen für Mac und Windows, mit SQLite in einem Ordner auf dem Gerät | bestätigt |
| Zusatz | Installationspaket | Ein einfaches Paket für Mac und Windows schon nach Etappe 3 | bestätigt |
| Zusatz | Updates | Per Klick direkt von GitHub. Seit das Repository öffentlich ist (28.12.2026), ohne Leseschlüssel | bestätigt |
| Zusatz | Weitere Auswertungen | Alle acht vorgeschlagenen Ideen gehören in die erste Version | bestätigt |
| Zusatz | Entra ID lesen | Mit dem offiziellen PowerShell-Modul von Microsoft, wenn es beim Kunden schon installiert ist | bestätigt |

Abweichungen von der Startanleitung: Punkt 4 (dort war Entra ID ausgeschlossen), Punkt 6 (dort war eine Kundenumgebung ausgeschlossen), Punkt 9 (Präsentationsansicht war für später vorgesehen).

## 4. Geprüfte Varianten

| Variante | Vorteil | Nachteil | Entscheid |
|---|---|---|---|
| **A. Sammler und lokale App** | Daten bleiben bei fleXunite, Verlauf pro Kunde, später abofähig | Mehr Aufwand als B | **Gewählt (bestätigt)** |
| B. Nur PowerShell mit HTML-Bericht | Am schnellsten fertig | Kein Verlauf, Befunde schlecht bearbeitbar, Regelsammlung läge beim Kunden offen | Verworfen |
| C. Cloud-Portal | Bequem für ein Abo | Hosting heikler Kundendaten, hohe Hürde bei Banken | Verworfen |

Grund für A: Nur diese Variante hält Kundendaten und Regelsammlung bei fleXunite und erlaubt später den Vergleich pro Quartal.

## 5. Ablauf

```
Beim Kunden                          Laptop von fleXunite
Sammler.ps1  -->  ZIP je Modus  -->  Assessment Assistent  -->  1 Seite mit 3 Befunden
nur lesend        einsehbar          Import, Vergleich          Voller Bericht (Word, PDF)
                                     Akte pro Kunde             Präsentationsansicht
```

Der Vergleich ist reine Logik ohne KI (bestätigt). Die App baut keine Verbindung nach aussen auf. Ausnahmen sind die Update-Funktion (Abschnitt 20), die KI-Hinweise zu Ereignissen (Abschnitt 21) und die Liste der Sicherheitslücken (Abschnitt 19), alle nur auf Klick (bestätigt, die dritte am 29.12.2026). Zur Liste überträgt die App nichts über Kunden, sie lädt immer die ganze Datei.

## 6. Sammler

### Grundsätze

- Eine lesbare `.ps1`-Datei, lauffähig mit Windows PowerShell 5.1 (bestätigt)
- Der Sammler ändert und installiert nichts (bestätigt)
- Er überträgt keine gesammelten Daten. Das ZIP bleibt lokal, der Kunde gibt es von Hand weiter (bestätigt)
- Er zeigt vor dem Start, was gelesen wird, und fragt nach (bestätigt)
- Er schreibt ein ZIP mit JSON- und XML-Dateien, Protokoll und Prüfsummen (bestätigt)
- Was nicht lesbar ist, steht als «nicht gelesen» mit Grund im ZIP (bestätigt)

**Präzisierung der Regel «sendet nichts» (bestätigt mit der Freigabe):** Im Modus «Entra ID» stellt der Sammler lesende Abfragen an Microsoft. Er sendet dabei keine gesammelten Daten, weder an fleXunite noch an Dritte. In allen anderen Modi baut er keine Verbindung ins Internet auf.

### Bedienung

Der Sammler öffnet ein Fenster und hat zusätzlich einen Textmodus ohne Fenster (bestätigt 26.12.2026). Vorlage: `docs/mockups/sammler-gui/`. Gestaltung im fleXunite-Stil wie die App, dunkel mit Logo (bestätigt 26.12.2026). Offen: Logo in der einzelnen `.ps1`-Datei einbetten; Schrift ist Segoe UI von Windows (Annahme).

- Vor dem Start: Modus, Zeitraum, weitere Worker und die Leseliste mit den Quellen. Gestartet wird erst nach Bestätigung
- Während des Lesens: Stand pro Bereich, Abbruch jederzeit, dann ohne ZIP (Annahme)
- Danach: Ergebnis pro Bereich mit Grund, Pfad des ZIP, Prüfsumme, Testbericht
- Der Textmodus zeigt dieselben Angaben und stellt dieselbe Rückfrage

Bestätigt mit dem Teilplan B (26.12.2026):

- Textmodus über den Startparameter `-Textmodus`, zusätzlich automatisch, wenn das Fenster nicht startet
- Von weiteren Workern liest der Sammler nur Ereignisse, im Netz des Kunden. Nicht erreichbar heisst «nicht gelesen»
- Neben der festen Liste zählt er alle übrigen Warnungen und Fehler aus denselben vier Protokollen, aber nur Quelle, ID, Stufe und Anzahl
- Ein Abbruch wirkt nach dem laufenden Leseschritt

Bestätigt am 29.12.2026, Einzelheiten in `2026-12-29-zentrales-scannen-design.md`:

- Im Modus «Verwaltungsserver» liest der Sammler auf Wunsch weitere Server und Worker übers Netz des Kunden (WinRM). Er schlägt sie aus Citrix und Active Directory vor, ausgewählt wird im Fenster oder im Textmodus
- Er läuft auf den Zielen nur im Speicher und legt dort keine Datei und kein Profil an
- Persönliche Arbeitsplätze zählt er nur und nennt sie nie mit Namen
- `Sammler-starten.cmd` umgeht die Execution Policy nur für diesen Aufruf, beim Paket «Kunde signiert selbst» nicht

Offen:

- Verhalten im Constrained Language Mode. Laut [Microsoft](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_language_modes) sind dort nur gelistete Typen erlaubt, Fenster-Typen fehlen in der Liste. Dass das Fenster dann nicht startet, ist eine Folgerung und noch zu testen

### Modi

| Modus | Läuft auf | Liest | Stand |
|---|---|---|---|
| Verwaltungsserver | Server mit den Verwaltungswerkzeugen | Gruppenrichtlinien (`Get-GPOReport`, XML), Citrix Monitor Service, FSLogix-Container, lokales Active Directory (abwählbar). Auf Wunsch weitere Systeme: Worker mit allen acht Bereichen, gewöhnliche Server mit Defender, Versionen, Zertifikaten und seit Sammler 1.10 Ereignissen | bestätigt |
| Worker | Citrix-Worker, Ereignisse auf mehreren Workern | Defender, FSLogix, Versionen, Ereignisprotokolle | bestätigt |
| Entra ID | Gerät mit Internetzugang und installiertem Microsoft-Modul | Einstellungen des Mandanten, bedingter Zugriff, Inhaber von 14 Rollen mit hohen Rechten | bestätigt |

Die App führt die ZIP-Dateien aller Modi in einer Akte zusammen (Annahme).

### Quellen pro Bereich

| Bereich | Vorgesehene Quelle | Hinweis |
|---|---|---|
| Gruppenrichtlinien | `Get-GPOReport` (XML) | Braucht das Modul GroupPolicy |
| Defender | `Get-MpPreference`, `Get-MpComputerStatus` | Ausschlüsse sind nur mit Administratorrechten sichtbar |
| FSLogix | Registry unter `HKLM\SOFTWARE\FSLogix` und `HKLM\SOFTWARE\Policies\FSLogix` | Auf einem Worker |
| Versionen | Registry (installierte Programme, Windows-Build) | Auf einem Worker |
| Ereignisprotokolle | `Get-WinEvent`, gefiltert nach der Liste in Abschnitt 9 | Nur Zählwerte und bereinigte Angaben |
| Citrix-Betrieb | Citrix Monitor Service auf dem Delivery Controller, nur GET | Braucht eine Leserolle in Citrix. Ohne Namen des Delivery Controllers «nicht gelesen» |
| FSLogix-Container | Freigabe der Container | Braucht ein Leserecht auf die Freigabe. Ins ZIP gelangen nur Zahlen |
| Dauer der Gruppenrichtlinien | Protokoll GroupPolicy/Operational, Ereignisse 8001 und 5016 | Auf einem Worker, Ersatz ohne Citrix |
| Lokales AD | LDAP-Suche mit Bordmitteln von Windows, dazu Suche nach Kennwörtern in den Richtlinien in SYSVOL, nur lesend | Domäne des Kontos, das den Sammler startet. Abwählbar. Namen nur von auffälligen Konten |
| Entra ID | Offizielles PowerShell-Modul von Microsoft, falls installiert | Fehlt es, ist der Bereich «nicht gelesen». Der Sammler installiert es nicht |

Zu Entra ID (Einzelheiten im Teilplan E):

- Modul: Microsoft Graph PowerShell. Der Sammler nutzt daraus nur Anmelden, Zustand lesen, GET und Abmelden (gebaut)
- Rechte: `User.Read` (vermutlich für die Anmeldung nötig, offen), `Policy.Read.All` und `RoleManagement.Read.Directory`, Rolle «Globaler Leser». Ein Administrator stimmt vorher zu (gebaut)
- Die Anmeldung erfolgt interaktiv durch den Kunden. Der Sammler speichert keine Anmeldedaten und keine Tokens und meldet sich am Schluss ab (gebaut)
- Offen: noch nie an einem echten Mandanten gelaufen, siehe Abschnitt 16

### Zeitraum der Ereignisse

Standard 14 Tage, beim Start änderbar, höchstens 30 Tage (bestätigt). Der Sammler schreibt den gewählten Zeitraum, pro Worker den ältesten Eintrag und den letzten Start ins ZIP. Die App zeigt den echten Zeitraum und rechnet nicht hoch (Annahme).

Ab Sammler 1.8 stehen zu jedem Ereignis auch die neusten 20 Zeitpunkte, die Versionen von Programm und Modul und zu Outlook die geladenen und abgeschalteten Add-ins im ZIP. Benutzer sind weiterhin nur gezählt (bestätigt am 30.12.2026).

Ab Sammler 1.9 kommen Fehlercodes von Diensten, Gruppenrichtlinie und Defender, die Art eines Neustarts, die Zeitpunkte der Starts sowie Name, Stufe und Aktion zu Funden von Defender dazu. Texte, Pfade, Konten und Benutzer bleiben weg (bestätigt am 30.12.2026).

Ab Sammler 1.11 zählen Ereignisse aus der Zeit vor dem Start eines Abbilds nicht mehr mit. Sie stehen als Zahl beim gelesenen Zeitraum. Dazu nennt der Sammler die Stunden, die bei der Umstellung auf Winterzeit doppelt vorkommen. Die App vergleicht Zeitpunkte darin nicht.

Ab Sammler 1.13 kommen die Zeitpunkte der regelmässigen Aktualisierung der Gruppenrichtlinien dazu, zu nicht übernommenen Einstellungen (Ereignis 4098) Bereich, Name der Richtlinie und Fehlercode, und zu Ereignissen ohne geprüfte Regel die neusten 20 Zeitpunkte. Name der Einstellung, Fehlertext und Benutzer bleiben weg (bestätigt, Guy, 31.12.2026).

### Signatur und Bereitstellung

Die App stellt das Sammler-Paket bereit. Die Einstellung «Signatur» bestimmt die Form (bestätigt):

| Einstellung | Paket | Hinweis |
|---|---|---|
| Unsigniert mit Prüfsumme (Standard) | Skript und SHA-256-Prüfsumme | Läuft nicht bei AllSigned, AppLocker oder WDAC |
| Kunde signiert selbst | Skript, Prüfsumme und Kurzanleitung zum Signieren mit der PKI des Kunden | Der Sammler ist dafür lesbar und unverändert zu halten |
| Zertifikat von fleXunite | Signiertes Skript | Erst wählbar, wenn ein Zertifikat beschafft ist (offen: Anbieter, Kosten) |

Die App signiert nicht selbst und enthält keinen Schlüssel. Die signierte Fassung entsteht beim Erstellen einer Programmversion und wird mit der App ausgeliefert (Annahme).

### Stolpersteine, früh testen

Execution Policy, AppLocker oder WDAC, Constrained Language Mode, fehlende Signatur, fehlende Module, fehlende Rechte.

### Testbericht ohne Inhalte

Weil auf Systemen eines Kunden getestet wird und von dort keine Ausgaben in Chat oder Repository gehören, schreibt der Sammler zusätzlich einen Testbericht ohne Inhalte: pro Bereich «gelesen» oder «nicht gelesen», Grund, fehlende Rechte, Laufzeit, Anzahl Einträge. Keine Servernamen, keine Werte, keine Kontonamen. Nur dieser Testbericht darf in die Entwicklung zurückfliessen (Annahme).

## 7. App

| Punkt | Festlegung | Stand |
|---|---|---|
| Technik | .NET 10, ASP.NET Core, SQLite, Oberfläche im Browser | Annahme, gleich wie Release Master |
| Betrieb | Lokal auf Mac und Windows, erreichbar nur vom eigenen Gerät | bestätigt (Punkt 3), Bindung nur an das eigene Gerät ist Annahme |
| Benutzer | Nur fleXunite, keine Rollen. Zugang nur mit dem Code aus dem Datenordner (seit 28.12.2026): Das Symbol meldet den Browser an, im Container gibt man ihn einmal ein | bestätigt (Punkt 2) |
| Akte | Pro Kunde eine eigene Akte, vollständig löschbar | bestätigt |
| PDF | PDFsharp, fest auf 6.2.x (MIT). Ab 6.5 gilt AGPL-3.0 oder eine bezahlte Lizenz | bestätigt, Version ist Annahme |
| Word | Open XML SDK | Annahme |

**Ansichten:** Dashboard (Startseite), Kundenakte, Import, Umgebung, Programme, Betrieb, Befundliste, Befund bearbeiten, Bericht, Präsentationsansicht, Einstellungen.

**Stände einer Akte:** Import offen, In Bewertung, Bericht bereit, Abgeschlossen.

### Import

- Prüft die Prüfsummen im ZIP. Stimmen sie nicht, wird nicht importiert.
- Liest ZIP-Format 1 bis 3. In Format 3 steht der eigene Server zusätzlich als Server oder Worker, wenn das Häkchen «Dieser Server» gesetzt war (Standard: aus). Format 2 stammt vom zentralen Lesen und nennt zu jedem System die Rolle: Worker, Server oder Verwaltungsserver (bestätigt, 29.12.2026).
- Ordnet das ZIP über den Modus einer Akte zu. Fehlende Modi zeigt die Akte als fehlend an.
- Bereiche mit «nicht gelesen» führen bei den betroffenen Regeln zum Ergebnis «nicht prüfbar».
- Kein Kunde ist vorausgewählt. Das Ergebnis nennt Kunde und Systeme.
- Ein Import lässt sich in der Kundenakte wieder entfernen, samt früheren Bewertungen und der Kopie vom letzten Update. Eigene Texte bleiben. Ersetzte ältere Systeme kommen nicht zurück.

### Akten-Export (bestätigt, Punkt 3)

- Eine Akte lässt sich als eine Datei ausgeben und auf einem anderen Laptop einlesen: Rohdaten, Ergebnisse, Bearbeitungen, benutzter Regelstand und benutzte Einstellungen. Gebaut mit Etappe 12.
- Die Datei ist mit einem Passwort verschlüsselt, mindestens 12 Zeichen. Die App schlägt eines vor und speichert es nicht. Jede Änderung an der Datei fällt beim Einlesen auf (bestätigt mit Teilplan F).
- Der KI-Schlüssel steht nie in der Datei. Schwellen und Warnfrist des anderen Geräts bleiben unverändert.
- Beim Einlesen einer schon vorhandenen Akte fragt die App nach: ersetzen oder abbrechen. Kein Zusammenführen (bestätigt mit Teilplan F). Die App stellt vorher beide Stände gegenüber.

### Einstellungen

- Signatur des Sammlers (Abschnitt 6)
- Schwellenwerte für Ereignisse (Abschnitt 9)
- Schwellen für Auswertungen (Abschnitt 19)
- Warnfrist für alte Regeln, Standard 180 Tage, «Erfahrungswert fleXunite» (bestätigt mit Teilplan F). Sie ändert keine Befunde und macht keinen Bericht veraltet
- Sicherheitsliste laden, Frist für Korrekturen (Standard 14 Tage) und Alter der Liste (Standard 7 Tage), beide «Erfahrungswert fleXunite» (bestätigt, 29.12.2026, Abschnitt 19)
- Updates (Abschnitt 20) und KI-Hinweise (Abschnitt 21)
- Demo-Modus ein- und ausschalten (bestätigt, Abschnitt 18)

Jede Akte speichert, mit welchem Regelstand und welchen Einstellungen sie bewertet wurde. Ändern sich Einstellungen, bleibt eine bewertete Akte unverändert, bis der Berater sie neu bewertet (Annahme).

### Urheberhinweis

Urheber ist Guy, fleXunite nutzt das Werkzeug (bestätigt, Punkt 7). Genaue Schreibweise des Hinweises in Skript, App und Bericht: offen, zusammen mit dem Schriftstück zum Nutzungsrecht, vor dem ersten Lauf beim Kunden.

## 8. Regeln

Regeln liegen als einzelne Dateien im Ordner `regeln/`, getrennt vom Programm (bestätigt). Aufbau, die Werte sind Platzhalter:

```yaml
id: FSL-001
titel: Kurzer Titel der Regel
bereich: fslogix            # fslogix | defender | version | ereignis | ad | entra
gilt_fuer: citrix-worker    # oder server, verwaltungsserver, entra-id, auch [citrix-worker, server]
pfad: Name der gelesenen Einstellung
vergleich: gleich           # gleich | mindestens | enthaelt | fehlt | anzahl
sollwert: PLATZHALTER
schwere: hoch               # hoch | mittel | tief
begruendung: Warum das wichtig ist, in einem Satz
massnahme: Was zu tun ist, in einem Satz
quelle: https://PLATZHALTER-HERSTELLERSEITE
stand_der_quelle: 2026-12-26
```

- Ohne `quelle` und `stand_der_quelle` wird eine Regel nicht geladen (bestätigt).
- `stand_der_quelle` ist der Tag, von dem die gelesene Fassung der Seite stammt. App und Berichte nennen ihn «Stand der Quelle», nicht «geprüft am» (bestätigt, Guy, 28.12.2026).
- Vier Ergänzungen zum Aufbau aus der Arbeit am Plan (Annahme): `vergleich: hoechstens` für Obergrenzen, `standardwert` für Einstellungen, die nicht gesetzt sind, `nur_wenn` für «nicht anwendbar», und mehrere Pfade, von denen der erste vorhandene zählt. Fehlt eine Einstellung und kennt die Regel keinen `standardwert`, lautet das Ergebnis «nicht prüfbar».
- 20 Regeln zu Defender und Versionen gelten auch für gewöhnliche Server. Der Befund nennt Worker und Server getrennt (bestätigt, Guy, 29.12.2026).
- 18 Regeln zu Ereignissen gelten nur für gewöhnliche Server (Sammler 1.10). Server zählen nie mit Workern zusammen, jeder Server braucht für «kein Ereignis» selbst 7 gelesene Tage (bestätigt, Guy, 30.12.2026).
- Der Befund zeigt Herkunft des Werts, Vergleich der Systeme, betroffene Konten und genaue Schritte (`schritte`, `pruefbefehl`, `risiko`, `aufwand`, `herkunft`). Ohne Beleg heisst es «Herkunft offen» (bestätigt, Guy, 30.12.2026). Einzelheiten: `2026-12-30-alle-befunde-design.md`.
- Regeln zu Ausschlüssen von Defender können Muster nutzen. Ausschlüsse, die Microsoft für FSLogix empfiehlt, sind kein Befund (bestätigt, Guy, 31.12.2026).
- Sind Regeln oder Sicherheitsliste neuer als die Bewertung, sagen das Akte, Befunde und Bericht.
- Support-Ende und Zertifikate zählen Worker und Server, alle übrigen Auswertungen nur Worker (bestätigt, 29.12.2026).
- Ist `stand_der_quelle` älter als die Warnfrist, warnt die App (Annahme).
- Eigene Schwellenwerte tragen im Befund und im Bericht den Vermerk «Erfahrungswert fleXunite» (bestätigt).
- Befunde im Bereich «Programme» (Kennung `PRG-…` aus `listen/programme.yaml`) stammen nicht aus Regeldateien, sondern aus der Liste der Sicherheitslücken. Auch sie nennen Quelle und «Stand der Quelle» (bestätigt, 29.12.2026, Einzelheiten in `2026-12-29-programme-sicherheit-design.md`).
- Die Bereiche `ad` und `entra` sind neu gegenüber der Startanleitung (bestätigt durch Punkt 4).

**Umfang:** 30 bis 40 Regeln für Defender und FSLogix (bestätigt). Je 15 für lokales AD und Entra ID (bestätigt, Guy, 26.12.2026).

**Ergebnisse:** erfüllt, abweichend, nicht prüfbar, nicht anwendbar. Abweichungen kann der Berater mit Begründung als bewusst akzeptiert markieren (bestätigt).

**Die drei Befunde:** Die App sortiert nach Schwere und schlägt drei vor. Der Berater wählt und formuliert (bestätigt). Bei gleicher Schwere entscheidet die Regel-ID, damit der Vorschlag wiederholbar ist (Annahme).

## 9. Ereignisprotokolle

Massgebend sind die Regeln in `regeln/ereignisse/`, mit Quelle und Stand je ID. Ein Ereignis wird erst zur Regel, wenn eine Herstellerquelle vorliegt (bestätigt durch die feste Regel).

**Schwelle (bestätigt, Punkt 10):** Ein Ereignis wird zum Befund, wenn der gleiche Absturz auf mindestens 3 Workern auftritt oder 10-mal im gewählten Zeitraum, unabhängig von dessen Länge. Hochgerechnet wird nie. Beide Werte sind in den Einstellungen änderbar und im Befund als «Erfahrungswert fleXunite» ausgewiesen. Anpassung nach dem ersten Test.

**«Kein Ereignis» (bestätigt am 30.12.2026):** Gilt erst ab 7 gelesenen Tagen als erfüllt, sonst ist der Befund «nicht prüfbar». Beginnen die Protokolle von Workern mit jedem Neustart neu, zählen ihre Tage zusammen. Änderbar, «Erfahrungswert fleXunite».

**Mögliche Ursache (bestätigt am 30.12.2026):** Der Befund zeigt Zeitpunkte, die Bedeutung des Codes laut Microsoft (`listen/codes.yaml`) und bei Outlook, welches Add-in wahrscheinlich beteiligt ist, immer als «nicht bewiesen». Bericht und Präsentation nennen den Verdacht nicht. Einzelheiten: `2026-12-30-ereignis-details-design.md`.

**Gemeinsame Ursache (bestätigt am 30.12.2026):** Kam ein anderes Ereignis bei mindestens der Hälfte der Vorkommen höchstens 10 Minuten davor auf demselben Worker vor, verbindet die App beide Befunde als «wahrscheinlich beteiligt, nicht bewiesen» (Erfahrungswert fleXunite). Das gilt nur für feste Paare. Einzelheiten: `2026-12-30-uebrige-ereignisse-design.md`.

**Muster (bestätigt am 31.12.2026):** Die App nennt höchstens zwei Muster in den Zeitpunkten, zum Beispiel «Alle rund 100 Minuten». Bei Diensten verbindet sie den Befund mit der Aktualisierung der Gruppenrichtlinien als «wahrscheinlich beteiligt, nicht bewiesen». Alle Zahlen sind ein «Erfahrungswert fleXunite», Status und Schwellen ändern sich nicht. Einzelheiten: `2026-12-31-ereignis-muster-design.md`.

**Fallen, die das Programm behandeln muss:**

- Non-persistente Worker: Der echte Zeitraum steht immer neben jeder Zahl. Ist er kürzer als der gewählte Zeitraum, weist die Akte darauf hin.
- FSLogix-ID 26: Der Text entscheidet, nicht die ID. Der bekannte Fehler zu Gruppen-SIDs auf Geräten, die nur in Entra ID eingebunden sind, zählt nicht.
- NETLOGON 5719: Den Fehlercode mitlesen. Code 0xC00000E5 auf Server 2025 mit älteren Domänencontrollern zählt nicht.
- Ereignis 1001 (Windows Error Reporting) nicht zusätzlich zu 1000 zählen.
- Fehlerhaftes Modul ist nicht gleich Ursache: Die App schreibt «auffällig in Verbindung mit», nicht «verursacht durch».

**Datenschutz (bestätigt):** Benutzernamen durch Nummern ersetzen, Pfade kürzen. Das Protokoll «Microsoft Office Alerts» nicht lesen.

## 10. Dashboard und Präsentationsansicht

Eigenes Dashboard, unabhängig vom IT-Dashboard (Annahme). Die Skizzen für Startseite und Kundenakte in der Startanleitung, Teil D, gelten als Ausgangslage. Die Bereiche AD und Entra ID kommen in der Kundenakte als weitere Zeilen dazu. Sichtbare Neuerungen werden zuerst als Mockup gezeigt (bestätigt).

**Regeln für die Anzeige (bestätigt):**

- Jede Zahl ist anklickbar und öffnet die passend gefilterte Befundliste.
- «Nicht prüfbar» steht immer sichtbar daneben.
- Keine Gesamtnote in Prozent.
- Schwere immer mit Wort, nicht nur mit Farbe.
- Datum der Daten und Regelstand stehen immer oben.
- Bei der Stabilität stehen Zeitraum und Anzahl Worker immer dabei.
- Leere Startseite: ein Satz und der Knopf «ZIP importieren».

**Präsentationsansicht (bestätigt, Punkt 9; gebaut in Etappe 11):**

- Zeigt genau eine Akte, ohne Namen anderer Kunden und ohne Weg zur Startseite. Sie öffnet sich in einem eigenen Fenster ohne Menü und nennt weder Server noch Konten (bestätigt, Guy, 27.12.2026).
- Nur lesend: keine Bearbeitung, keine Einstellungen (bestätigt).
- Zeigt die gewählten drei Befunde, die Bereiche und die Stabilität. Als bewusst akzeptiert markierte Abweichungen bleiben mit Begründung sichtbar (bestätigt).
- Gestaltung: wie Variante B, ohne Seitenleiste (Mockup `docs/mockups/app/praesentation.png`, ersetzt `B6-praesentation.png`).

### Gestaltung (bestätigt am 26.12.2026)

Guy hat Variante B «Dossier» gewählt, für App und Berichte. Vorlagen: `docs/mockups/app/` (alle Daten erfunden).

- Dunkle Seitenleiste mit Kundenliste. Sie zeigt alle Kundennamen, beim Kunden deshalb nur die Präsentationsansicht öffnen
- Startseite als Spalten je Stand der Akte
- Befundliste und Befund bearbeiten nebeneinander
- Farben und Logo nach dem Bild von fleXunite (bestätigt): Schwarz mit dunkelgrünem Schimmer, Weiss, Grün `#92D93F`
- App dunkel (Annahme)
- Berichte: Titelseite und Kopf dunkel, Lesetext auf Weiss für den Druck (Annahme)
- Logo: `docs/mockups/app/logo-hell.png` und `logo-dunkel.png`, aus dem Bild freigestellt. Offen: Logo als Vektordatei
- Schrift Inter, nahe an der Wortmarke (Annahme)

## 11. Berichte

- **Eine Seite mit drei Befunden:** je Befund Titel, Schwere in Worten, Begründung, Massnahme, Quelle. Dazu Datum der Daten und Regelstand.
- **Voller Bericht:** alle Befunde nach Bereich, «nicht prüfbar» mit Grund, akzeptierte Abweichungen mit Begründung, Stabilität mit Zeitraum und Anzahl Worker, benutzte Schwellenwerte, Liste der Quellen. Dazu ein Kapitel «Umgebung und Betrieb» mit den Auswertungen aus Abschnitt 19, jede abwählbar (bestätigt). Dazu ein Kapitel «Programme» mit offenen Lücken, nicht geprüften Programmen und neueren Versionen, ebenfalls einzeln abwählbar (bestätigt, 29.12.2026). Weil es Server mit offenen Lücken nennt, rät die App, den Bericht nur verschlüsselt weiterzugeben.
- Ausgabe als Word und PDF. Texte stammen aus den Regeln und vom Berater (bestätigt). Ein KI-Hinweis (Abschnitt 21) kommt nur hinein, wenn der Berater ihn übernimmt.

## 12. Etappen der ersten Version (Annahme)

Die erste Version ist deutlich grösser als in der Startanleitung. Mit dem Demo-Modus und den acht weiteren Auswertungen sind es zwölf statt neun Etappen, dazu kommen 3b und 3c für Auslieferung und Updates, pro Etappe ein Branch und ein Pull Request. Nach Etappe 6 gelingt ein voller Durchlauf für Defender, FSLogix und Ereignisse.

1. Regelformat und Vergleich
2. Import und Akte
3. Befundliste, Befund bearbeiten, Demo-Modus
   - 3b. Installationspaket für Mac und Windows, Docker-Variante
   - 3c. Update-Funktion über GitHub
4. Sammler: Modus «Worker» und Gruppenrichtlinien
5. Ereignisprotokolle auswerten
6. Dashboard, eine Seite, voller Bericht
7. Weitere Auswertungen aus dem Worker-ZIP: Worker-Vergleich, Support-Ende, Ballast, Teams und Edge, Zertifikate
8. Citrix-Betriebsdaten und Speicher: Anmeldedauer, Auslastung, FSLogix-Container
9. Lokales Active Directory, mit Sammler
10. Entra ID, mit Sammler
11. Präsentationsansicht
12. Akten-Export, Einstellungen, Installer fertigstellen

Der Demo-Modus kommt früh, weil Guy den Sammler vorerst nicht testen kann. So lässt sich jede Etappe trotzdem in der App ansehen. Was vom Testbericht abhängt, steht im Gesamtplan: `docs/superpowers/plans/2026-12-26-gesamtplan.md`.

## 13. Test und Abnahme

- **Automatische Tests** laufen nur mit erfundenen Daten: erfundene ZIP-Dateien für jeden Modus, auch mit «nicht gelesen», kurzen Zeiträumen und fehlerhaften Prüfsummen (bestätigt durch die feste Regel).
- **Test des Sammlers** auf den Testsystemen eines Kunden, nach schriftlicher Erlaubnis (bestätigt, Punkt 6). Zusage des Kunden: offen.
- Von dort gelangt nur der Testbericht ohne Inhalte zurück in die Entwicklung. Die ZIP-Dateien wertet Guy allein aus.
- **Risiko dieses Wegs:** Fehler des Sammlers zeigen sich erstmals bei einem Kunden. Deshalb läuft der Sammler dort zuerst auf einem einzelnen Testsystem, bevor er auf mehrere Worker geht (Annahme).

**Fertig ist die erste Version, wenn** (Weg der Prüfung und was sonst noch fehlt: `docs/ABNAHME.md`)

- [ ] der Sammler auf den Testsystemen in allen Modi läuft und nachweislich nichts ändert
- [ ] jede Regel eine Quelle hat und fachlich geprüft ist
- [ ] ein Durchlauf vom ZIP bis zum Bericht ohne Handarbeit an Dateien gelingt
- [ ] alle Befunde aus dem Test von Hand bestätigt sind
- [ ] eine Kundenakte vollständig gelöscht werden kann
- [ ] eine Akte exportiert und auf einem zweiten Gerät eingelesen werden kann

## 14. Datenschutz und Sicherheit

- Das ZIP enthält heikle Angaben: Servernamen, Richtlinien, Sicherheitsausnahmen, Angaben zu Verzeichnis und Mandant.
- Kundendaten nur auf verschlüsselten Laptops speichern (bestätigt).
- Aufbewahrungsfrist und Löschung mit dem Kunden schriftlich regeln (bestätigt).
- Schriftliche Erlaubnis des Kunden einholen, bevor der Sammler läuft, auch auf Testsystemen (bestätigt).
- Keine echten Kundendaten in Repository, Tests, Screenshots oder Chats (bestätigt).
- Die Startseite zeigt alle Kundennamen. Beim Kunden nur das Fenster der Präsentation teilen oder zeigen.
- **Personen in AD und Entra ID (bestätigt, Guy, 26.12.2026):** Das ZIP und der volle Bericht nennen die Namen der betroffenen Konten. Eine Liste aller Benutzer entsteht nicht. Kennwörter liest der Sammler nie aus. «Eine Seite» nennt nur die Anzahl, Namen gehen nie an den KI-Dienst (Annahme). Die schriftliche Erlaubnis des Kunden muss die Kontonamen nennen (Annahme). Für alle anderen Bereiche gilt weiterhin: keine Namen von Personen.

## 15. Wiederverwendung

| Quelle | Übernehmen | Stand |
|---|---|---|
| Release Master | Versiegelung, Nachweis-Paket, Inventar-Vergleich, PDF-Archiv, Installer. Dazu Demo-Modus (`DemoMode.cs`) und Verschlüsselung der Sicherung (`Backup/BackupFile.cs`) für den Akten-Export. Kopieren und verkleinern, keine gemeinsame Bibliothek | Am 26.12.2026 eingesehen |
| IT-Dashboard | Lebenszyklus-Termine als Ausgangsliste. Sie tragen keine Quelle pro Eintrag und müssen vor der Übernahme einzeln belegt werden. FSLogix und die Office-Kanäle fehlen dort | Am 26.12.2026 eingesehen |
| Defender-Perf-Analyzer | Erfahrung mit PowerShell und Defender | Code nicht angesehen |

## 16. Offene Punkte

| Punkt | Zu klären bis |
|---|---|
| Personen in AD und Entra ID | Erledigt am 26.12.2026: Namen kommen ins ZIP (Abschnitt 14) |
| Entra ID: Das Microsoft Graph PowerShell SDK läuft laut [Microsoft](https://learn.microsoft.com/powershell/microsoftgraph/installation) ab Windows PowerShell 5.1 mit .NET Framework 4.7.2. Leserechte belegt: `Policy.Read.All`, `RoleManagement.Read.Directory`, Rolle «Globaler Leser». Gebaut mit Etappe 10, geprüft nur mit Attrappen. Offen: Mindestversion des Moduls, Verhalten ohne ausdrücklich angeforderte Rechte, ob diese Rechte alle Angaben zu den Konten liefern, Antwort zu abrufbaren Rollen ohne Lizenz P2 | Test an einem Mandanten |
| Anzahl Regeln für AD und Entra ID | Erledigt am 26.12.2026: je 15, von Guy bestätigt. Einzelheiten im Teilplan E |
| Ereignis-IDs mit «noch prüfen» | Regelrecherche |
| Zusage des Kunden für die Testsysteme, schriftliche Erlaubnis | Vor dem Versuch mit dem Sammler |
| Schriftstück zum Nutzungsrecht von fleXunite, Wortlaut des Urheberhinweises | Vor dem ersten Lauf beim Kunden |
| Code-Signing-Zertifikat: Anbieter, Kosten | Vor dem ersten Kunden mit strengen Richtlinien |
| Zugriff auf Release Master und IT-Dashboard | Erledigt am 26.12.2026, beide sind öffentlich lesbar |
| Citrix Monitor Service: Abfragen nach Dokumentation gebaut und mit Attrappen geprüft, noch nie an einer echten Citrix-Umgebung gelaufen. Dort zu klären: Bedeutung von `TotalSessionCount` je Stunde (Annahme: Sitzungen auf dem Worker) | Erster Lauf beim Kunden |
| Schwellen für Auslastung (85 %) und Anmeldedauer (60 s) | Erledigt am 26.12.2026, bestätigt als «Erfahrungswert fleXunite», in den Einstellungen änderbar. Freier Platz der Container: 20 %, Empfehlung von Microsoft |
| KI-Hinweise: Umgang mit verräterischen Quellennamen (Abschnitt 21) | Teilplan für Etappe 5 |
| Markenabklärung zum Namen | Vor dem Marktauftritt |

## 17. Dem Umsetzenden überlassen

- Aufbau der Datenbank und der Projektmappe
- Format der Dateien im ZIP, solange sie lesbar und mit Prüfsummen versehen sind
- Format und Verschlüsselungsverfahren der Exportdatei. Umgesetzt: SQLite-Datei mit einer einzigen Akte, AES-256-GCM, Schlüssel aus dem Passwort über PBKDF2
- Aufteilung des Sammlers in Funktionen, solange es eine einzelne lesbare Datei bleibt
- Wahl der Testwerkzeuge

## 18. Demo-Modus (bestätigt am 26.12.2026)

Vorbild ist Release Master (`src/ReleaseMaster/DemoMode.cs`, `Api/DemoApi.cs`, `Domain/DemoSeed.cs`).

**Übernommen:**

- Schalter unter Einstellungen, Bereich «Demo-Modus»: einschalten, zurücksetzen, beenden
- Eigene Datenbank im Ordner `demo` des Datenverzeichnisses. Die echte Datenbank wird aus der Demo weder gelesen noch geändert
- Umgeschaltet wird erst, wenn die Demo-Daten vollständig sind. Beim Beenden wird die Demo-Datenbank gelöscht
- Der Demo-Modus übersteht einen Neustart der App
- Die Demo-Daten laufen durch denselben Import wie echte Daten
- Ein farbiges Band auf jeder Seite, dazu «DEMO» als Wasserzeichen in jedem PDF und im Dateinamen

**Angepasst (Annahme):**

- Kein Eintippen von «DEMO» und keine Rollen. Die App hat nur einen Benutzer, eine Rückfrage genügt
- Das Wasserzeichen gilt auch für Word-Berichte
- Akten-Export und Einlesen sind in der Demo gesperrt, damit keine erfundene Akte in den echten Bestand gelangt (gebaut)
- Auch die Präsentationsansicht zeigt das Band

**Inhalt:** Muster AG, Beispiel AG, Test AG und Demo GmbH in allen vier Ständen, wie in den Mockups. Alles ist erfunden. Für Defender und FSLogix nutzt die Demo seit Etappe 6 die bestätigten Regeln, für Versionen und Ereignisse eigene Beispielregeln. Diese sind als «Beispiel, keine geprüfte Regel» gekennzeichnet und werden ausserhalb der Demo nie geladen.

## 19. Weitere Auswertungen (Umfang bestätigt am 26.12.2026)

Alle Punkte sind rein lesend vorgesehen. Ob die Daten beim Kunden lesbar sind, zeigt erst der Test (offen).

| Auswertung | Datenort | Rechte | Quelle und Stand |
|---|---|---|---|
| Worker untereinander vergleichen | Schon gelesene Versionen und Einstellungen, dazu Windows-Updates. Reine Auswertung in der App | Wie Modus «Worker» | Keine Herstellervorgabe. Ergebnis ist ein Hinweis, keine Abweichung (Annahme) |
| Anmeldedauer in Phasen | Citrix Monitor Service: Brokering, HDX, Authentifizierung, Gruppenrichtlinien, Skripte, Profil, interaktive Sitzung. Ersatz ohne Citrix-Zugriff: nur Dauer der Gruppenrichtlinien aus dem Protokoll GroupPolicy/Operational | Leserolle in Citrix, z. B. Read Only Administrator | [Phasen, Citrix](https://docs.citrix.com/us/en/citrix-virtual-apps-desktops/2607-ltsr/director/troubleshoot-deployments/user-issues/user-logon.html), [Ereignisse 8001 und 5016, Microsoft](https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-vista/cc749336(v=ws.10)) |
| Support-Ende | Gelesene Versionen gegen eine gepflegte Terminliste | Wie Modus «Worker» | Jeder Termin braucht Quelle und Stand der Quelle wie eine Regel. 23 Termine belegt in `listen/support-ende.yaml`, Vorwarnung 365 Tage als «Erfahrungswert fleXunite» (bestätigt) |
| Auslastung | Citrix Monitor Service, historische Werte für CPU, Speicher und Sitzungen | Wie Anmeldedauer | Eine Momentaufnahme entfällt, weil Citrix [Stundenwerte 30 Tage aufbewahrt](https://docs.citrix.com/us/en/citrix-virtual-apps-desktops/2402-ltsr/director/data-retention.html) |
| Unnötiger Ballast | Dienste, geplante Aufgaben, Autostarts des Computers | Wie Modus «Worker» | [Empfehlungen von Microsoft für VDI](https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration), gilt für Server 2016 bis 2025 und Windows 10 und 11 |
| FSLogix-Container | Freigabe der Container: Anzahl, Grösse, letzte Änderung, freier Platz | Leserecht auf die Freigabe | [Microsoft](https://learn.microsoft.com/en-us/fslogix/troubleshooting-container-size-space) empfiehlt einen Alarm unter 20 % freiem Platz |
| Teams und Edge | Version aus den installierten Paketen, Richtlinien in der Registry, Version des VDA | Wie Modus «Worker» | [Voraussetzungen, Microsoft](https://learn.microsoft.com/en-us/microsoftteams/vdi-2). Prüfbar sind nur die Voraussetzungen, nicht ob eine Sitzung optimiert lief. Zu Edge nur Angaben, kein Urteil |
| Zertifikate | Computerspeicher `Cert:\LocalMachine\My`: Ablaufdatum, Zweck, Herausgeber | Lesen des öffentlichen Teils | Ablauf in den nächsten 90 Tagen, Frist als «Erfahrungswert fleXunite» |

**Stand:** Alle acht Auswertungen sind gebaut (Etappen 7 und 8), auf den Seiten «Umgebung» und «Betrieb» und im vollen Bericht.

**Neunte Auswertung, Programme (bestätigt, Guy, 29. und 30.12.2026):** Bekannte Sicherheitslücken und ältere Versionen von 20 Produkten. Der Sammler ist dafür unverändert. Die Angaben kommen aus einer Liste, die ein Ablauf bei GitHub täglich baut und die der Berater per Klick lädt. Quellen: CVE-Verzeichnis, CISA, winget, dazu Einträge von Hand mit Herstellerquelle. Einzelheiten in `2026-12-29-programme-sicherheit-design.md`.

**Regeln dazu:**

- **Citrix Monitor Service:** Der Sammler stellt im Modus «Verwaltungsserver» nur Lese-Abfragen (GET) an den Delivery Controller, mit der Windows-Anmeldung des Startenden. Die [Schnittstelle](https://developer-docs.citrix.com/en-us/monitor-service-odata-api/how-to-access-on-prem-odata-api) steht im Netz des Kunden, es entsteht keine Verbindung ins Internet. Benutzernamen fragt er nicht ab. Der Zugriff über Citrix DaaS bräuchte eine Verbindung ins Internet und widerspricht der festen Regel. Bei DaaS ist der Bereich deshalb «nicht gelesen» (Annahme).
- **FSLogix-Container:** Ordner- und Dateinamen enthalten oft Benutzernamen. Ins ZIP gelangen nur Zahlen: Anzahl, Grössen in Klassen, Anzahl ohne Änderung seit 90 Tagen. Als «verwaist» gilt ein Container nur, wenn die SID im Ordnernamen im Verzeichnis nicht mehr existiert. Sonst heisst es «lange nicht benutzt» (Annahme).
- **Zertifikate:** Der Name des Zertifikats kann eine Person oder ein System nennen. Er wird bereinigt wie andere Texte, private Schlüssel werden nie angefasst.
- **Teams:** Die Datei mit dem Zustand der Optimierung liegt im Benutzerprofil und wird nicht gelesen.

## 20. Auslieferung und Updates (Wünsche bestätigt am 26.12.2026)

### Pakete für Mac und Windows

- Nach Etappe 3 ein einfaches Paket: installieren, per Symbol starten, der Browser öffnet sich (bestätigt)
- Ohne Zertifikat warnen Mac und Windows beim ersten Start (bestätigt, bis ein Zertifikat beschafft ist)

### Docker

- Ein Container mit App und SQLite, kein zweiter Dienst (bestätigt)
- Die Akten liegen in einem Ordner auf dem Gerät und überstehen ein Update (bestätigt). Für die Verschlüsselung gilt Abschnitt 14: Der Ordner gehört auf einen verschlüsselten Laptop
- Im Container hört die App auf alle Adressen des Containers, sonst wäre sie nicht erreichbar. Die mitgelieferte `docker-compose.yml` gibt den Port nur an `127.0.0.1` frei. Die App selbst kann das nicht erzwingen. Der Zugangscode schützt die Akten, geht aber unverschlüsselt durch das Netz. Die Anleitung warnt deshalb davor, die Freigabe zu ändern (Annahme)
- Ausserhalb des Containers bleibt die feste Bindung an `127.0.0.1`

### Update-Funktion

- Einstellungen, Bereich «Updates»: «Nach Updates suchen» und «Jetzt aktualisieren». Ohne Klick fragt die App GitHub nie an (Annahme)
- Quelle sind die öffentlichen Releases des Repositorys, ohne Leseschlüssel (bestätigt, Guy, 28.12.2026). Wird das Repository wieder privat, finden installierte Apps keine Updates mehr
- GitHub begrenzt Anfragen ohne Anmeldung je Internetanschluss. Die App meldet das verständlich
- Jedes Update trägt eine Signatur, die App prüft sie vor der Installation. Vorbild ist `Update/UpdateSignature.cs` aus Release Master (Annahme). Der private Schlüssel dafür liegt nur bei GitHub, in der Umgebung `release`. Sie gilt nur für Tags `v*` und braucht die Freigabe von Guy
- Vor jedem Update sichert die App die Datenbank (Annahme)
- Im Demo-Modus gesperrt, wie in Release Master
- Ein Container kann sich nicht selbst ersetzen. In Docker zeigt die App die neue Version und den Befehl zum Aktualisieren (Annahme)

- Vor dem Löschen eines Kunden entstandene Sicherungen darf es danach nicht mehr geben: Die App hält höchstens eine und entfernt sie beim Löschen, sonst nach 14 Tagen (Annahme)
- Das Docker-Abbild kommt als Datei im Release auf das Gerät, damit auch dafür die Signatur gilt (Annahme)

## 21. KI-Hinweise zu Ereignissen (bestätigt am 26.12.2026)

Guy möchte auch zu Warnungen und Fehlern ohne geprüfte Regel eine mögliche Ursache und eine Empfehlung. Die Hinweise kommen von einem KI-Dienst im Internet. Bau in Etappe 5.

- Der Vergleich mit den Vorgaben der Hersteller bleibt reine Logik ohne KI. Ein KI-Hinweis ist nie ein Befund und zählt in keiner Übersicht mit
- Nur für Ereignisse ohne geprüfte Regel
- Abfrage nur per Klick (bestätigt). Übertragen werden nur Quelle und ID des Ereignisses (bestätigt), also keine Meldungstexte und keine Namen von Servern, Benutzern oder Kunden
- Auch der Name einer Quelle kann den Kunden verraten, etwa bei selbst entwickelten Programmen. Vor dem Senden zeigt die App deshalb genau, was übertragen wird (Annahme)
- Jeder Hinweis trägt «KI-Vermutung, nicht geprüft». In einen Bericht kommt er erst, wenn der Berater ihn übernimmt, und bleibt dort gekennzeichnet (Annahme)
- Standard ist ausgeschaltet. Eingeschaltet wird je Akte, sobald der Kunde zugestimmt hat (Annahme)
- Ablage des Schlüssels für den KI-Dienst: Windows über den Datenschutz des Benutzerkontos (DPAPI), Mac im Schlüsselbund, Docker als Secret-Datei (Annahme). Er steht nie in Datenbank, Akte, weitergegebener Akte, Protokoll oder Fehlermeldung und wird nach dem Speichern nicht mehr angezeigt
- Der Sammler ist nicht betroffen, er überträgt weiterhin nichts
- Im Demo-Modus gesperrt (Annahme)

**Anbieter und Modell:** Anthropic, Claude Opus 5.6 (bestätigt, Guy, 26.12.2026). Kosten rund 3 US-Cent pro Hinweis (eigene Schätzung).

**Ergänzt am 31.12.2026:** Zu Befunden über Ereignisse gibt es zusätzlich die KI-Analyse, mit eigener Zustimmung und mehr Angaben, siehe `2026-12-31-ki-analyse-design.md`. Für KI-Hinweise bleibt es bei Quelle und ID.
