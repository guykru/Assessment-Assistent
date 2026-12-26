# Assessment Assistent: Startanleitung

Stand: 26.12.2026 · Firma: fleXunite · Repository: `guykru/Assessment-Assistent` (privat, angelegt)

Der **Assessment Assistent** liest beim Kunden Einstellungen und Ereignisprotokolle nur lesend aus, vergleicht sie lokal mit Herstellervorgaben und erstellt daraus eine Seite mit drei Befunden und einen vollen Bericht.

**Kennzeichnung:** «bestätigt» = von Guy vorgegeben oder in den Repositories nachgesehen. «Annahme» = Vorschlag von Claude, noch zu bestätigen. «offen» = noch zu entscheiden.

---

## Teil 1: Schnellstart

Das Repository ist bereits angelegt und privat. Es fehlen noch vier Schritte:

1. **Projekt anlegen:** In Claude ein neues Projekt `Assessment Assistent` erstellen.
2. **Anweisungen einfügen:** Den Text aus Teil 2 als Projektanweisungen übernehmen.
3. **Diese Datei** zum Projektwissen hinzufügen.
4. **Chat öffnen** im neuen Projekt und den Starttext einfügen:

~~~text
Nutze superpowers:brainstorming. Lies Assessment-Assistent-Startanleitung.md vollständig.
Bau noch nichts. Fass mir in höchstens zehn Zeilen zusammen, was wir bauen.
Kläre danach die offenen Punkte aus Teil 5 mit mir, einen nach dem anderen.
Schreib anschliessend das Konzept nach docs/superpowers/specs/ im Repository guykru/Assessment-Assistent
und leg es mir zur Freigabe vor. Lege ausserdem eine CLAUDE.md mit den Projektanweisungen an.
~~~

**Vor dem Start prüfen**

- [x] Repository ist privat und für Claude zugänglich
- [ ] Superpowers-Plugin ist aktiv
- [ ] Es liegen **keine** Kundendaten im Projekt oder Repository

Release Master und IT-Dashboard sind öffentlich. Der Assessment Assistent soll privat bleiben: Die Regelsammlung ist der eigentliche Wert.

---

## Teil 2: Projektanweisungen (zum Einfügen)

~~~text
Projekt «Assessment Assistent»: Assessment-Werkzeug von fleXunite für Citrix- und Microsoft-Umgebungen.
Repository: guykru/Assessment-Assistent (privat). Konzept: Datei Assessment-Assistent-Startanleitung.md, Teil 3.

SPRACHE
- Deutsch mit Schweizer Rechtschreibung (ss statt ß, «» als Anführungszeichen).
- Knapp und präzise. Nur Ergebnisse, Entscheide, Fragen und Probleme melden.
- Annahmen und offene Punkte als «bestätigt» oder «offen» kennzeichnen.

ARBEITSWEISE
- Mit den Superpowers-Skills arbeiten: brainstorming, writing-plans, executing-plans,
  test-driven-development, verification-before-completion.
- Kein Code vor freigegebenem Konzept und Plan.
- Eine Aufgabe nach der anderen. Pro Vorhaben ein Branch und ein Pull Request.
- Sichtbare Neuerungen zuerst als Mockup zeigen.
- Entscheide (Merge, Varianten, Modellwahl) als anklickbare Karte zeigen.
- Gehört ein Thema in einen neuen Chat, darauf hinweisen und einen Einstiegstext liefern.

MODELLE UND PRÜFUNGEN
- Standard ist Sonnet 5.6. Ist Opus 5.6 oder Fable 5.2 besser geeignet, beim Start kurz
  begründen und Guy wählen lassen.
- Prüfungen nur nach grösseren Paketen, mit 3 Prüfern auf Fable 5.2, ersatzweise Opus 5.6.
  Nicht selbst starten, sondern Guy erinnern.

FESTE REGELN
- Der Sammler liest nur. Er ändert, installiert und sendet nichts.
- Der Vergleich ist reine Logik ohne KI.
- Jede Regel braucht eine öffentliche Herstellerquelle und ein Prüfdatum.
- Eigene Schwellenwerte (z. B. Abstürze pro Tag) immer als «Erfahrungswert fleXunite» ausweisen.
- Aus Ereignisprotokollen keine Benutzernamen und Dokumentnamen übernehmen.
- Keine Inhalte aus Unterlagen von Kunden oder Auftraggebern, auch nicht umformuliert.
- Keine echten Kundendaten in Repository, Tests, Screenshots oder Chats. Nur erfundene Daten.
- Keine Geheimnisse im Repository.
~~~

---

## Teil 3: Konzept

### Zweck

Der Assessment Assistent macht aus einer Kundenumgebung in kurzer Zeit belegte Feststellungen. Er liefert:

- **eine Seite mit drei Befunden** für «Die Zweitmeinung» (bestätigt)
- **den vollen Bericht** für das Festpreis-Assessment (bestätigt)

Später soll die vierteljährliche Wiederholung ein Abo ermöglichen (bestätigt).

### Ziele der ersten Version

- Defender und FSLogix auf Citrix-Workern prüfen
- 30 bis 40 Regeln für Einstellungen, jede mit Quelle
- Ereignisprotokolle auswerten: Abstürze, Office-Add-ins, Profile, Dienste (Teil E)
- Import, Dashboard, Befundliste, eine Seite, voller Bericht als Word und PDF
- Gleiche Eingabe ergibt immer das gleiche Ergebnis

### Nicht in der ersten Version

- Entra ID, Copilot, Virtualization Exit
- Zugang für Kunden, gemeinsamer Server, Abo-Vergleich
- KI-Texte
- Automatisches Beheben von Abweichungen

### Was das Projekt scheitern liesse

- Ein falscher Befund beim Kunden, auch durch harmlose Ereignisse, die schlimm aussehen. Lieber «nicht prüfbar» als geraten.
- Ein Skript, das der Kunde aus Sicherheitsgründen nicht starten will.
- Eine Regelsammlung, die niemand aktuell hält.

### Geprüfte Varianten

| Variante | Vorteil | Nachteil | Entscheid |
|---|---|---|---|
| **A. Sammler + lokale App** | Daten bleiben bei fleXunite, Verlauf pro Kunde, später abofähig | Mehr Aufwand als B | **Empfohlen (Annahme)** |
| B. Nur PowerShell mit HTML-Bericht | Am schnellsten fertig | Kein Verlauf, Befunde schlecht bearbeitbar | Verworfen |
| C. Cloud-Portal | Bequem für ein Abo | Hosting heikler Kundendaten, hohe Hürde bei Banken | Verworfen |

### Ablauf

```
Beim Kunden                      Laptop von fleXunite
Sammler.ps1  -->  ZIP-Datei  -->  Assessment Assistent  -->  1 Seite mit 3 Befunden
nur lesend        einsehbar       Vergleich                  Voller Bericht
```

### Teil A: Sammler

- Eine lesbare `.ps1`-Datei, lauffähig mit Windows PowerShell 5.1, ohne Zusatzmodule aus dem Internet
- Zeigt vor dem Start, was gelesen wird, und fragt nach
- Schreibt ein ZIP mit JSON- und XML-Dateien, Protokoll und Prüfsummen
- Was nicht lesbar ist, steht als «nicht gelesen» mit Grund im ZIP

| Bereich | Vorgesehene Quelle | Hinweis |
|---|---|---|
| Gruppenrichtlinien | `Get-GPOReport` (XML) | Braucht das Modul GroupPolicy, also meist einen Verwaltungsserver |
| Defender | `Get-MpPreference`, `Get-MpComputerStatus` | Ausschlüsse sind nur mit Administratorrechten sichtbar |
| FSLogix | Registry unter `HKLM\SOFTWARE\FSLogix` und `HKLM\SOFTWARE\Policies\FSLogix` | Auf einem Worker ausführen |
| Versionen | Registry (installierte Programme, Windows-Build) | Auf einem Worker ausführen |
| Ereignisprotokolle | `Get-WinEvent`, gefiltert nach der Liste in Teil E | Auf mehreren Workern ausführen, nur Zählwerte und bereinigte Angaben |

Daraus folgt: Der Sammler braucht zwei Modi, **«Verwaltungsserver»** und **«Worker»**. Die App führt beide ZIP-Dateien in einer Akte zusammen (Annahme).

**Stolpersteine, früh testen:** Execution Policy, AppLocker oder WDAC, Constrained Language Mode, fehlende Signatur des Skripts.

### Teil B: App

| Punkt | Festlegung |
|---|---|
| Technik | .NET 10, ASP.NET Core, SQLite, Oberfläche im Browser (Annahme, gleich wie Release Master) |
| Betrieb | Lokal auf Mac und Windows, erreichbar nur vom eigenen Gerät (Annahme) |
| Akte | Pro Kunde eine eigene Akte, vollständig löschbar |
| PDF | PDFsharp, in Release Master bereits im Einsatz (bestätigt) |
| Word | Open XML SDK (Annahme) |

**Ansichten:** Dashboard (Startseite), Kundenakte, Import, Befundliste, Befund bearbeiten, Bericht.

### Teil C: Regeln

Regeln liegen als einzelne Dateien im Ordner `regeln/`, getrennt vom Programm. Beispiel für den Aufbau, die Werte sind Platzhalter:

```yaml
id: FSL-001
titel: Kurzer Titel der Regel
bereich: fslogix            # fslogix | defender | version | ereignis
gilt_fuer: citrix-worker
pfad: Name der gelesenen Einstellung
vergleich: gleich           # gleich | mindestens | enthaelt | fehlt | anzahl
sollwert: PLATZHALTER
schwere: hoch               # hoch | mittel | tief
begruendung: Warum das wichtig ist, in einem Satz
massnahme: Was zu tun ist, in einem Satz
quelle: https://PLATZHALTER-HERSTELLERSEITE
geprueft_am: 2026-12-26
```

- Ohne `quelle` und `geprueft_am` wird eine Regel nicht geladen.
- Ist `geprueft_am` älter als 180 Tage, warnt die App (Annahme).
- Jede Akte speichert, mit welchem Regelstand sie bewertet wurde.

**Mögliche Ergebnisse:** erfüllt, abweichend, nicht prüfbar, nicht anwendbar. Abweichungen kann man mit Begründung als bewusst akzeptiert markieren.

**Die drei Befunde:** Die App sortiert nach Schwere und schlägt drei vor. Der Berater wählt und formuliert.

### Teil D: Dashboard

Eigenes Dashboard des Assessment Assistenten, unabhängig vom IT-Dashboard (Annahme). Es beantwortet auf zwei Ebenen je eine Frage.

**Ebene 1, Startseite: «Was muss ich als Nächstes tun?»**

```
Assessment Assistent                    [ ZIP importieren ]  [ + Kunde ]
------------------------------------------------------------------------
ALS NÄCHSTES
  Muster AG      3 Befunde noch nicht ausgewählt            [ Öffnen ]
  Beispiel AG    ZIP «Worker» fehlt                         [ Öffnen ]
  Regeln         4 Regeln älter als 180 Tage                [ Prüfen ]
------------------------------------------------------------------------
KUNDEN           Stand          Hoch  Mittel  Tief  Nicht prüfbar
  Muster AG      In Bewertung      4       7     5              2
  Beispiel AG    Import offen      -       -     -              -
  Demo GmbH      Abgeschlossen     1       3     6              0
```

**Ebene 2, Kundenakte: «Wie steht es um diesen Kunden?»**

```
Muster AG                          Gelesen am 26.12.2026 · Regelstand 1.0
------------------------------------------------------------------------
 Hoch 4      Mittel 7      Tief 5      Erfüllt 18      Nicht prüfbar 2
------------------------------------------------------------------------
BEREICH      Erfüllt   Abweichend   Nicht prüfbar
Defender          10            9               1
FSLogix            6            5               1
Versionen          2            2               0
------------------------------------------------------------------------
STABILITÄT   14 Tage · 5 Worker gelesen                    [ Ereignisse ]
OUTLOOK.EXE      23 Abstürze     am häufigsten: beispiel-addin.dll
Add-ins           6 abgeschaltet durch Outlook
Temporäre Profile 3
------------------------------------------------------------------------
DIE DREI BEFUNDE (Vorschlag)                               [ Auswählen ]
1  Titel der Abweichung          hoch     Defender
2  Titel der Abweichung          hoch     FSLogix
3  Titel der Abweichung          hoch     Defender
------------------------------------------------------------------------
[ Alle Befunde ]    [ Eine Seite erstellen ]    [ Voller Bericht ]
```

Alle Namen und Zahlen sind erfunden.

**Regeln für die Anzeige**

- Jede Zahl ist anklickbar und öffnet die passend gefilterte Befundliste.
- «Nicht prüfbar» steht immer sichtbar daneben, damit Lücken nicht wie «alles gut» aussehen.
- Keine Gesamtnote in Prozent. Sie wirkt genau, hängt aber nur davon ab, welche Regeln es gibt.
- Schwere immer mit Wort, nicht nur mit Farbe.
- Datum der Daten und Regelstand stehen immer oben.
- Bei der Stabilität stehen Zeitraum und Anzahl Worker immer dabei. Ohne sie sagt eine Anzahl nichts.
- Leere Startseite: ein Satz und der Knopf «ZIP importieren».

**Stände einer Akte:** Import offen, In Bewertung, Bericht bereit, Abgeschlossen.

**Umfang**

| Version | Inhalt |
|---|---|
| Erste Version | Beide Ebenen wie oben |
| Mit dem Abo | Vergleich zum letzten Durchlauf: neu, behoben, unverändert, dazu der Verlauf pro Quartal |
| Später | Präsentationsansicht für das Kundengespräch, ohne andere Kundennamen |

**Datenschutz:** Die Startseite zeigt alle Kundennamen. Beim Kunden vor Ort deshalb nur die Kundenakte öffnen.

### Teil E: Ereignisprotokolle

Der Sammler zählt ausgewählte Ereignisse der letzten 14 Tage (Annahme). «Geprüft» heisst: Bedeutung am 26.12.2026 in Treffern von Hersteller-Seiten gesehen, teils zu älteren Versionen. «Noch prüfen» heisst: fachlich bekannt, Herstellerquelle fehlt noch.

**Apps und Office** (Protokoll: Anwendung)

| ID | Quelle | Bedeutung | Priorität | Stand |
|---|---|---|---|---|
| 1000 | Application Error | Programm abgestürzt, mit Programm und fehlerhaftem Modul. Für Outlook nach `OUTLOOK.EXE` filtern | hoch | [geprüft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/performance/troubleshoot-application-service-crashing-behavior) |
| 1001 | Windows Error Reporting | Fehlerbericht zum Absturz, Ergänzung zu 1000. Nicht doppelt zählen | tief | [geprüft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/performance/troubleshoot-application-service-crashing-behavior) |
| 1002 | Application Hang | Programm reagiert nicht mehr | hoch | offen, keine Herstellerquelle gefunden |
| 1026 | .NET Runtime | Absturz einer .NET-Anwendung mit Fehlerdetails | hoch | [geprüft](https://learn.microsoft.com/troubleshoot/developer/webapps/iis/site-behavior-performance/process-termination-crash) |
| 45 | Outlook | Liste der geladenen Add-ins mit Ladezeit. Kein Fehler, zeigt aber langsame Add-ins | mittel | [geprüft](https://learn.microsoft.com/en-us/microsoft-365-apps/outlook/performance/log-entries-for-add-ins) |
| 59 | Outlook | Outlook hat ein Add-in abgeschaltet, mit Grund | hoch | [geprüft](https://learn.microsoft.com/en-us/troubleshoot/outlook/performance/add-ins-are-user-re-enabled-after-being-disabled) |
| 63 | Outlook / Microsoft Office 16 | Web-Add-ins: nur Einträge der Stufe «Fehler» zählen | mittel | [geprüft](https://learn.microsoft.com/office/dev/add-ins/outlook/troubleshoot-event-based-and-spam-reporting-add-ins) |

**Profile und FSLogix**

| ID | Protokoll / Quelle | Bedeutung | Priorität | Stand |
|---|---|---|---|---|
| 1511 | Anwendung / User Profiles Service | Anmeldung mit temporärem Profil, Änderungen gehen verloren | hoch | [geprüft](https://learn.microsoft.com/ko-kr/archive/technet-wiki/3571.windows-user-profiles-service-event-1511-windows-cannot-find-the-local-profile-and-is-logging-you-on-with-a-temporary-profile) |
| 1530 | Anwendung / User Profiles Service | Registry-Datei des Profils beim Abmelden noch in Gebrauch, oft harmlos | tief | [geprüft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/user-profiles-and-logon/event-1530-application-log) |
| 1542 | Anwendung / User Profiles Service | Registry-Datei des Profils beschädigt | hoch | [geprüft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/user-profiles-and-logon/desktop-location-unavailable) |
| 26 | Microsoft-FSLogix-Apps/Operational | Sammel-ID für viele verschiedene Fehler. **Der Text entscheidet, nicht die ID** | je nach Text | [geprüft](https://learn.microsoft.com/en-us/fslogix/troubleshooting-known-issues) |

**Windows-System** (Protokoll: System)

| ID | Quelle | Bedeutung | Priorität | Stand |
|---|---|---|---|---|
| 41 | Kernel-Power | Neustart ohne sauberes Herunterfahren. Nennt nicht die Ursache | hoch | [geprüft](https://docs.microsoft.com/en-us/windows/client-management/troubleshoot-event-id-41-restart) |
| 6008 | EventLog | Vorheriges Herunterfahren war unerwartet | hoch | [geprüft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/performance/troubleshoot-unexpected-reboots-system-event-logs) |
| 1001 | WER-SystemErrorReporting | Bluescreen mit Fehlercode | hoch | [geprüft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/performance/troubleshoot-unexpected-reboots-system-event-logs) |
| 7031, 7034 | Service Control Manager | Dienst unerwartet beendet | hoch | [geprüft](https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-server-2008-r2-and-2008/dd349369(v=ws.10)) |
| 7000, 7001, 7022 | Service Control Manager | Dienst startet nicht, wegen Fehler, Abhängigkeit oder Hänger | mittel | [geprüft](https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-server-2008-r2-and-2008/cc756310(v=ws.10)) |
| 7009, 7011 | Service Control Manager | Dienst antwortet nicht rechtzeitig | mittel | [geprüft](https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-server-2008-R2-and-2008/dd349427(v=ws.10)) |
| 2004 | Resource-Exhaustion-Detector | Virtueller Speicher knapp, nennt die drei grössten Verbraucher | hoch bei Häufung | [geprüft](https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-server-2008-r2-and-2008/cc774731(v=ws.10)) |
| 1129 | GroupPolicy | Richtlinien nicht verarbeitet, kein Netz zum Domänencontroller | mittel | [geprüft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/group-policy/applying-group-policy-troubleshooting-guidance) |
| 1058 | GroupPolicy | Richtliniendatei auf dem Domänencontroller nicht lesbar | hoch | [geprüft](https://technet.microsoft.com/en-us/library/dd392533(v=ws.10)) |
| 5719 | NETLOGON | Domänencontroller nicht erreichbar | mittel | [geprüft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/group-policy/netlogon-event-id-5719-or-group-policy-event-1129) |
| 153 / 55 | disk / Ntfs | Datenträgerzugriff wiederholt / Dateisystem beschädigt | hoch | [geprüft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/backup-and-storage/troubleshoot-data-corruption-and-disk-errors) |

**Defender** (Protokoll: Microsoft-Windows-Windows Defender/Operational, alle [geprüft](https://learn.microsoft.com/en-us/defender-endpoint/troubleshoot-microsoft-defender-antivirus))

| ID | Bedeutung | Priorität |
|---|---|---|
| 1008, 1118, 1119 | Aktion gegen Schadsoftware fehlgeschlagen, 1119 kritisch | hoch |
| 1116 | Schadsoftware erkannt | hoch |
| 2001, 2003 | Update der Signaturen oder der Engine fehlgeschlagen | mittel |
| 3002, 5008 | Echtzeitschutz oder Engine ausgefallen | hoch |
| 5001, 5010, 5012 | Echtzeitschutz oder Scan ausgeschaltet | hoch |
| 5007 | Konfiguration geändert | tief |
| 5013 | Manipulationsschutz hat eine Änderung blockiert | mittel |

**Citrix VDA** (Protokoll: Anwendung, Quelle: Citrix Desktop Service)

| ID | Bedeutung | Priorität | Stand |
|---|---|---|---|
| 1001 | Liste der Delivery Controller nicht erhalten | hoch | [geprüft](https://support.citrix.com/external/article/CTX133769/vda-registration-failure-with-event-id-1.html) |
| 1002 | Keine Verbindung zu einem Delivery Controller | hoch | [geprüft](https://support.citrix.com/external/article/133768/intermittent-xendesktop-registration-fai.html) |
| 1017, 1022 | Registrierung bei allen Delivery Controllern fehlgeschlagen | hoch | [geprüft](https://support.citrix.com/external/article/CTX133769/vda-registration-failure-with-event-id-1.html) |

**Beim Schreiben der Regeln am 26.12.2026 aufgefallen:**

- **7031 (offen):** Die verlinkte Seite belegt nur 7034. Eine allgemeine Herstellerseite zu 7031 fehlt, deshalb gibt es dazu keine Regel.
- **63 mit Quelle «Microsoft Office 16» (offen):** Die Seite belegt 63 nur für Outlook.
- **2004:** Eine alte Seite zu Windows Server 2008 nennt das [einen normalen Zustand](https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-server-2008-r2-and-2008/cc774731(v=ws.10)), die [aktuelle Anleitung](https://learn.microsoft.com/en-us/troubleshoot/windows-server/performance/troubleshoot-application-service-memory-leaks) bei wiederholtem Auftreten einen Mangel an virtuellem Speicher. Die Regel gilt darum nur bei Häufung und mit Schwere «mittel».
- **1118:** Laut Microsoft nicht kritisch, deshalb eine eigene Regel mit Schwere «tief».

**Wichtige Fallen**

- **Non-persistent Worker:** Beim Neustart können die Protokolle verloren gehen, bei Provisioning im Standard-Image ist das der Normalfall ([Citrix](https://docs.citrix.com/us/en/profile-management/2407/integrate/provisioning-services.html?lang-switch=true)). Der Sammler schreibt deshalb pro Worker den ältesten Eintrag und den letzten Start ins ZIP. Die App zeigt den echten Zeitraum. Alternativen: Sammlung am späten Nachmittag oder zentrale Ereignisweiterleitung des Kunden.
- **FSLogix 26:** Auf Geräten, die nur in Entra ID eingebunden sind, erscheint der Fehler zu Gruppen-SIDs erwartungsgemäss und kann ignoriert werden ([Microsoft](https://learn.microsoft.com/en-us/fslogix/troubleshooting-known-issues)).
- **NETLOGON 5719:** Auf Server 2025 mit älteren Domänencontrollern entsteht der Eintrag mit Code 0xC00000E5 bei jedem Neustart des Netlogon-Dienstes ([Microsoft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/windows-security/event-id-5719-when-netlogon-service-restarts)). Den Code immer mitlesen.
- **Fehlerhaftes Modul ist nicht gleich Ursache:** Die App schreibt «auffällig in Verbindung mit», nicht «verursacht durch».
- **Schwellenwerte:** Ab wann etwas ein Befund ist, legt fleXunite fest. Erste Idee: gleicher Absturz auf mindestens 3 Workern oder 10-mal in 14 Tagen (Annahme).
- **Datenschutz:** Benutzernamen durch Nummern ersetzen, Pfade kürzen. Das Protokoll «Microsoft Office Alerts» nicht lesen, weil es Dokumentnamen enthalten kann.

### Was sich wiederverwenden lässt

| Quelle | Übernehmen | Hinweis |
|---|---|---|
| Release Master | Versiegelung (`Domain/Seal.cs`), Nachweis-Paket (`Domain/EvidencePack.cs`), Inventar-Vergleich (`Domain/Inventory.cs`), PDF-Archiv, Installer | Kopieren und verkleinern, keine gemeinsame Bibliothek |
| IT-Dashboard | Soll-Stände und Lebenszyklus-Termine | Stehen in `it-dashboard.html`. Die Termine liegen dort als JSON vor, die übrigen Werte müssen umgewandelt werden |
| Defender-Perf-Analyzer | Erfahrung mit PowerShell und Defender | Code noch nicht angesehen |

### Datenschutz und Sicherheit

- Das ZIP enthält heikle Angaben: Servernamen, Richtlinien, Sicherheitsausnahmen.
- Kundendaten nur auf verschlüsselten Laptops speichern.
- Aufbewahrungsfrist und Löschung mit dem Kunden schriftlich regeln.
- Schriftliche Erlaubnis des Kunden einholen, bevor der Sammler läuft.

---

## Teil 4: Schritt für Schritt mit Superpowers

Pro Schritt einen eigenen Chat im Projekt öffnen und den Text einfügen.

### Schritt 1: Konzept schärfen

**Ergebnis:** freigegebenes Konzept im Repository

Starttext aus Teil 1 verwenden.

### Schritt 2: Sammler ausprobieren

**Ergebnis:** Klarheit, ob das Skript in einer Laborumgebung läuft

~~~text
Bau einen Wegwerf-Versuch des Sammlers für die Modi «Verwaltungsserver» und «Worker».
Nur lesend, Windows PowerShell 5.1. Ich teste ihn im Labor, nicht bei einem Kunden.
Nimm die Ereignisse aus Konzept Teil E dazu und zeig pro Worker den ältesten Eintrag.
Liste mir danach auf, was lesbar war, was nicht und welche Rechte nötig sind.
Trag die Erkenntnisse ins Konzept ein.
~~~

### Schritt 3: Regeln recherchieren

**Ergebnis:** 30 bis 40 Regeln mit Herstellerquelle

~~~text
Recherchiere Regeln für Defender und FSLogix auf Citrix-Workern (non-persistent).
Nur öffentliche Quellen von Microsoft und Citrix. Pro Regel: Sollwert, Begründung,
Massnahme, Link, Prüfdatum. Widersprechen sich Quellen, zeig mir beide.
Kläre auch die Ereignis-IDs aus Teil E, die mit «noch prüfen» markiert sind.
Beginne mit 10 Regeln, die ich fachlich prüfe, bevor du weitermachst.
~~~

### Schritt 4: Mockups

**Ergebnis:** gewählte Gestaltung

~~~text
Zeig mir Mockups für das Dashboard (Startseite und Kundenakte, Konzept Teil D),
die Befundliste, die eine Seite mit drei Befunden und die Titelseite des vollen Berichts. Je zwei Varianten im fleXunite-Look, erfundene Daten.
~~~

### Schritt 5: Umsetzungsplan

**Ergebnis:** Plan mit kleinen, prüfbaren Aufgaben

~~~text
Nutze superpowers:writing-plans. Schreib aus dem freigegebenen Konzept einen Plan nach
docs/superpowers/plans/. Reihenfolge: Regelformat und Vergleich, Import, Befundliste,
Ereignisprotokolle, Dashboard, eine Seite, voller Bericht, Installer. Sag mir, welches Modell du für die Umsetzung empfiehlst.
~~~

### Schritt 6: Umsetzung

**Ergebnis:** lauffähige App

~~~text
Nutze superpowers:executing-plans und superpowers:test-driven-development.
Setz den Plan Aufgabe für Aufgabe um, pro Paket ein Pull Request.
Nutze vor jeder Fertigmeldung superpowers:verification-before-completion.
~~~

### Schritt 7: Prüfung und Probelauf

**Ergebnis:** Freigabe für den ersten Einsatz

~~~text
Bereite eine unabhängige Prüfung vor: 3 Prüfer, Schwerpunkte Sicherheit des Sammlers,
Richtigkeit der Befunde, Umgang mit Kundendaten. Starte erst nach meinem OK.
~~~

Danach einen vollen Durchlauf im Labor machen und jeden Befund von Hand nachprüfen. Erst dann zum ersten Kunden.

### Fertig ist die erste Version, wenn

- [ ] der Sammler im Labor in beiden Modi läuft und nachweislich nichts ändert
- [ ] jede Regel eine Quelle hat und fachlich geprüft ist
- [ ] ein Durchlauf vom ZIP bis zum Bericht ohne Handarbeit an Dateien gelingt
- [ ] alle Befunde aus dem Labor von Hand bestätigt sind
- [ ] eine Kundenakte vollständig gelöscht werden kann

---

## Teil 5: Offene Punkte

| Nr. | Frage | Vorschlag |
|---|---|---|
| 1 | Bleibt es bei Variante A? | Ja |
| 2 | Wer bedient die App? | Nur fleXunite, der Kunde startet höchstens den Sammler |
| 3 | Gemeinsamer Server oder eigener Laptop? | Eigener Laptop |
| 4 | Passt der Start mit Defender und FSLogix zur Kampagne? | Ja als Technik-Start. Für die Kampagne braucht es danach ein Modul zu einem der drei Themen, am ehesten Entra ID/AD Security |
| 5 | Wie wird das Skript signiert? | Code-Signing-Zertifikat für fleXunite prüfen |
| 6 | Welche Laborumgebung steht zur Verfügung? | Nicht die Umgebung eines Kunden |
| 7 | Wem gehört das Werkzeug, Guy oder fleXunite? | Vor dem ersten Einsatz schriftlich festhalten |
| 8 | Gibt es Konflikte mit dem Namen «Assessment Assistent»? | Vor dem Marktauftritt prüfen. Der Name selbst ist entschieden (bestätigt) |
| 9 | Für wen ist das Dashboard? | Für den Berater. Eine Ansicht für das Kundengespräch folgt später |
| 10 | Ab wann ist ein Ereignis ein Befund? | 3 Worker oder 10-mal in 14 Tagen, nach dem Labor anpassen |
| 11 | Wie lange zurück wird gelesen? | 14 Tage, bei non-persistent Workern bis zum letzten Start |
