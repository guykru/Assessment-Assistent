# Regeln

Eine Datei pro Regel, Endung `.yaml`. `STAND` enthält die Versionsnummer der Sammlung und wird bei jeder Änderung erhöht.

`ereignisse/` enthält 52 Regeln und 2 Ausnahmen zu Ereignissen. `defender/`, `fslogix/` und `version/` enthalten 55 Regeln zu Einstellungen und Versionen, `zustand/` 5 Regeln zum Zustand der Systeme, `verbindung/` 6 Regeln zu den Verbindungen der Worker, `ad/` 15 Regeln zu Active Directory, `entra/` 22 Regeln zu Entra ID, `absicherung/` 11 Regeln zu Windows im Netz, LAPS und Domänencontrollern, `citrix/` 2 Regeln zu gescheiterten Verbindungen. Alle Aussagen sind an der Quelle nachgelesen. Fachliche Prüfung durch Guy:

- 41 der Regeln zu Einstellungen und Versionen: **bestätigt** (26.12.2026). Seither geändert und **offen**: FSL-004, FSL-005 und VER-001 (28.12.2026). Geändert und **bestätigt** (Guy, 31.12.2026): DEF-003, DEF-020, FSL-014 und FSL-015
- 6 neue Regeln zu Defender, DEF-021 bis 026: **bestätigt** (Guy, 31.12.2026)
- 20 dieser Regeln gelten seit dem 29.12.2026 auch für gewöhnliche Server: DEF-001 bis 005, DEF-007 bis 020 und VER-001. Diese Ausweitung hat Guy am 29.12.2026 bestätigt. DEF-007 bis 013, 016, 017 und 019 stützen sich auf Empfehlungen von Microsoft für virtuelle Desktops
- 15 Regeln zu Entra ID: Auswahl, Grenzwerte und Schwere **bestätigt** (26.12.2026), Wortlaut von Begründung und Massnahme **offen**. ENT-016 (28.12.2026) ist ganz **offen**
- 15 Regeln zu Active Directory: Auswahl, Grenzwerte und Schwere **bestätigt** (26.12.2026), Wortlaut von Begründung und Massnahme **offen**
- 24 Regeln zu Ereignissen von Workern: **offen**
- 2 neue Regeln zu Einstellungen aus Gruppenrichtlinien, EVT-032 und EVT-132: **bestätigt** (Guy, 31.12.2026)
- Geändert mit Stand 0.18 und **bestätigt** (Guy, 31.12.2026): EVT-022 und EVT-122 zählen auch 7031, EVT-032 und EVT-132 auch 8192 und 8194 samt neuer Massnahme, EVT-143 nennt das Wartungsfenster, FSL-013 nimmt ohne gesetzten Wert «vhd» an
- 18 Regeln zu Ereignissen von gewöhnlichen Servern, EVT-101 bis 145 (30.12.2026): Gegenstücke der Regeln für Worker mit derselben Endziffer und derselben Quelle, Umfang, Schwellen und Wortlaut **bestätigt** (Guy, 30.12.2026)
- 19 neue Regeln mit Stand 0.19 (31.12.2026), DEF-027 bis 030, FSL-016 bis 019, ENT-017 bis 019, EVT-028, 029, 033, 034 und die Gegenstücke 128, 129, 133, 134: Umfang **bestätigt** mit dem Konzept (Guy, 31.12.2026), Schwere und Wortlaut nach Empfehlung von Claude, fachliche Durchsicht **offen**. EVT-026 und EVT-126 zählen neu auch Ntfs 98, ebenso **offen**
- 5 neue Regeln mit Stand 0.20 (31.12.2026), SYS-001 bis 005: Umfang **bestätigt** mit dem Konzept (Guy, 31.12.2026), Schwere und Wortlaut nach Empfehlung von Claude, fachliche Durchsicht **offen**
- Aufwand zu den 78 älteren Regeln ohne Ereignisse (30.12.2026): **bestätigt** (Guy, 31.12.2026)
- 6 neue Regeln mit Stand 0.22 (31.12.2026), VRB-001 bis 006: Umfang **bestätigt** mit dem Konzept (Guy, 31.12.2026), Schwere und Wortlaut nach Empfehlung von Claude, fachliche Durchsicht **offen**
- 2 neue Regeln mit Stand 0.26 (01.01.2027), CTX-001 und CTX-002: gleicher Auftrag, beide Grenzen (5 %, 10 Verbindungen in 30 Tagen) Erfahrungswerte fleXunite, fachliche Durchsicht **offen**
- 14 neue Regeln mit Stand 0.25 (01.01.2027), ABS-001 bis 007, ABS-010 bis 013 und ENT-020 bis 022: Auftrag von Guy («alle ideen umsetzen»), Auswahl, Schwere und Wortlaut nach Empfehlung von Claude, fachliche Durchsicht **offen**
- Mit Stand 0.21 stehen Schritte, Prüfbefehl und Risiko nicht mehr in den Regeln, sondern in den Anleitungen, siehe `anleitungen/LIESMICH.md`. Grundlage sind die am 31.12.2026 bestätigten Schritte

Grenze bei Ausschlüssen: `fehlt` vergleicht ganze Einträge (DEF-003 bis 005). DEF-021 bis 024 nutzen Muster. Eine Schreibweise, die in keiner Regel steht, erkennt die App nicht.

Weitere Grenzen:

- DEF-018 nutzt 3 Tage als Erfahrungswert von fleXunite. Microsoft nennt keine Zahl.
- DEF-021 bis 024 übergehen die Ausschlüsse, die Microsoft für FSLogix empfiehlt. DEF-023 übergeht auch die Programme, die DEF-005 meldet.
- DEF-022 meldet auch einzelne Dateien und Ordner in temporären Ordnern. Microsoft nennt nur die Ordner selbst, der Rest ist ein Erfahrungswert von fleXunite.
- DEF-025 und DEF-026 gelten nur, wenn der Netzwerkschutz eingestellt ist. Ist er aus, meldet das DEF-012.
- DEF-020 liest den Bereich `asr`. Ihn leitet die App aus den Kennungen und Stufen von Defender ab, siehe `Regeln/Schutzregeln.cs`. Erfüllt ist sie nur auf der Stufe «Blockiert». Laut Microsoft kennt sie Windows ab Version 1709 und Windows Server 2012 R2, aber nicht Windows Server 2016.
- DEF-027 meldet auch Systeme mit aktivem LSA-Schutz, auf denen die Regel laut Microsoft unnötig ist. Der Sammler liest ihn nicht, der Befund sagt es.
- DEF-028 lässt Windows Server 2019 aus: Die Referenz nennt erst Windows Server ab Version 1903.
- DEF-029 liest den Bereich `gefahren`, den die App aus den vier Gefahrenstufen ableitet (`Regeln/Gefahrenstufen.cs`). Es zählen «Allow», «NoAction» und «None». Reaktionen auf einzelne Funde (`ThreatIDDefaultAction`) prüft sie nicht. Die Seite zeigte kein Datum der Kopie, dort steht der Tag des Lesens.
- DEF-030 genügt ein Eintrag für VHD oder VHDX auf einer Freigabe. Ob es die richtige Freigabe ist, vergleicht sie nicht. Ist die Dateiendung oder ein ganzer Ordner einer Freigabe ausgenommen, ist sie «nicht anwendbar».
- FSL-016 bis 019 nehmen ohne gesetzten Wert 0 an. Für FSL-018 und 019 nennt Microsoft das. Für FSL-016 und 017 nennen die gelesenen Seiten nur die Empfehlung 1 (**offen**).
- FSL-008 zählt nur Listen. Mehrere Orte in einem einzigen Text mit Strichpunkt erkennt sie nicht.
- FSL-007 und FSL-013 bis 015 lesen zuerst `Policies\FSLogix\ODFC`, dann `FSLogix\ODFC`. Ob FSLogix den zweiten Ort auswertet, ist **offen**: Die Quelle nennt nur den ersten.
- EVT-032 und EVT-132 zählen neben 4098 auch 8192 und 8194. Die Seite von Microsoft beschreibt alle drei als nicht übernommen. Richtlinie und Fehlercode liest der Sammler nur bei 4098. Mit einem Sammler vor 1.14 fehlen 8192 und 8194, die Regel ist dann ohne Treffer «nicht prüfbar».
- FSL-010 gilt ab Build 17763. Die Quelle nennt Windows 10 und 11 nur mit mehreren Sitzungen, die Regel unterscheidet das nicht.
- FSL-013, FSL-014 und FSL-015 nehmen ohne gesetzten Wert «vhd», 60 und 12 an. Die gelesene Seite nennt diese Werte bei den Profilcontainern. Für Office-Container schreibt Microsoft nur, dass 3 die Versuche verringert (**offen**).
- VER-002 und VER-006 lassen LTSC-Ausgaben und Testversionen (Evaluation) aus und kennen kostenpflichtige Updates (ESU) nicht. Dass Windows 11 sich in der Registry «Windows 10» nennt, ist eine Annahme (**offen**, auf echtem System prüfen).
- VER-003 bis 005 gelten nur für das Produkt O365ProPlusRetail.
- VER-004 ergibt ohne gesetzten Wert «nicht prüfbar». Eine Richtlinie liest der Sammler dafür nicht.
- VER-005 lässt Windows Server 2016 aus: Office bleibt dort auf Version 2602 und erhält Sicherheitsupdates.
- SYS-001 bis 005 lesen Zahlen, die die App aus dem Bereich `zustand` rechnet, siehe `Regeln/Zustand.cs`. Freier Platz wird abgerundet, Belegung aufgerundet. Alle zeigen einen Moment, keinen Verlauf. ZIP von Sammlern vor 1.16 ergeben «nicht prüfbar».
- SYS-002, SYS-004 und SYS-005 nutzen Erfahrungswerte von fleXunite: 10 % frei, 60 Sekunden und 90 % Belegung. Microsoft nennt 10 bis 15 % für das Laufwerk von Windows, 5 Minuten für Kerberos und 90 % nur zusammen mit einem weiteren Messwert.
- SYS-003 zählt Windows Update und Windows-Komponenten. Dateien, die beim nächsten Start umbenannt werden, zählt sie nicht: Virenschutz und Installationen melden das laufend.
- SYS-005 gilt nur bei fester Grösse der Auslagerungsdatei. Eine von Windows verwaltete Datei wächst.
- VRB-001 bis 006 lesen Zahlen, die die App aus dem Bereich `verbindung` rechnet, siehe `Regeln/Verbindungen.cs`. Ein nicht geprüftes Ziel ergibt «nicht prüfbar», nie einen Befund. Kennt das DNS einen Namen nicht, andere aber schon, gilt das Ziel als nicht erreichbar. ZIP von Sammlern vor 1.18 ergeben «nicht prüfbar».
- VRB-005 nutzt einen Erfahrungswert von fleXunite: ab 5 ms bis zur Verbindung. Microsoft nennt die Nähe zum Speicher als wichtigsten Punkt, aber keine Zahl. Eine Annahme («Risiko angenommen») endet erst bei mehr als dem Doppelten des damaligen Werts, weil die Dauer von Messung zu Messung schwankt (ebenfalls Erfahrungswert fleXunite).
- CTX-001 und CTX-002 lesen Werte, die die App aus dem Bereich `citrix` ableitet, siehe `Regeln/Verbindungsfehler.cs`. Abbrüche durch Benutzer zählen nicht, unter 100 Verbindungen ist CTX-001 «nicht prüfbar». Citrix zählt Wiederverbindungen nicht als Anmeldung, der Anteil ist eine Näherung. Verbindungen ohne freie Maschine oder Lizenz zählen in beiden Regeln, denn sie fragen Verschiedenes: wie oft es scheitert und ob es an der Kapazität liegt. Beide stehen in derselben Aufgabe. ZIP von Sammlern vor 1.23 ergeben «nicht prüfbar».
- ABS-001, 005, 010 und 011 lesen Werte, die die App aus dem Bereich `absicherung` ableitet, siehe `Regeln/Absicherung.cs`. ZIP von Sammlern vor 1.22 ergeben «nicht prüfbar».
- ABS-001 meldet SMB 1 nur, wenn der Dienst es annimmt und der Teil von Windows installiert ist. Den Teil für ausgehende Verbindungen allein meldet sie nicht. Ab Sammler 1.24 zählt dafür, wo vorhanden, der Unterteil «SMB1Protocol-Server» (**offen**, auf echtem System prüfen).
- ABS-002, ABS-003 und ABS-012: Sollwert aus Microsofts Vorgaben für Windows Server 2025, hier auch auf ältere Versionen angewendet. Die Seite zur NTLM-Stufe empfiehlt für alle Systeme nur Stufe 3. Ältere Versionen verlangen die Signatur ab Werk nur auf Domänencontrollern, darum fällt fast jede Umgebung auf.
- ABS-005 erkennt keine Firewall anderer Hersteller. Solche Systeme als Ausnahme festhalten.
- ABS-006 und ABS-007 sind «nicht prüfbar», wenn LAPS das Kennwort in Entra ID ablegen soll, das System dort aber nicht bekannt ist.
- ABS-006 und ABS-007 gelten nur für Server in der Domäne ab Windows Server 2019, ohne Domänencontroller. Worker fehlen: Was für Worker aus einem Image gilt, sagt Microsoft nicht. Eine andere Kennwortverwaltung erkennt der Sammler nicht.
- ABS-010 und ABS-011: Fehlt auf Windows Server 2025 der Eintrag, sind sie «nicht prüfbar». Microsoft nennt dort je nach Entstehung des Domänencontrollers einen anderen Standard.
- ABS-011 genügt «When supported». Microsofts Vorgaben nennen «Always» als Ziel, die Anleitung sagt es.
- ENT-020 gilt erst, wenn ENT-002 erfüllt ist und die Sicherheitsstandards aus sind, sonst meldeten zwei Regeln dasselbe. Eigene Stärken zählen, wenn sie nur Verfahren enthalten, die Microsoft als resistent gegen Phishing nennt.
- ENT-021 und ENT-022 brauchen das freiwillige Recht «Application.Read.All». Sie sehen nur Anwendungen, die im Mandanten registriert sind, keine fremden. Abgelaufene Geheimnisse zählen nicht.
- AD-003 und AD-005 folgen dem strengen Wortlaut von Microsoft. Fast jede Umgebung fällt hier auf.
- AD-010: Dass jeder Benutzer ein Ticket anfordern kann, steht nicht auf der genannten Seite. Sie empfiehlt nur, den Dienstprinzipalnamen zu entfernen.
- AD-012 zählt Dienstkonten mit, weil sie sich nicht sicher erkennen lassen. Das Verzeichnis führt die letzte Anmeldung verzögert nach, darum meldet der Sammler Konten erst nach 104 Tagen (90 und 14).
- AD-014 meldet nur, dass ein Kennwort in einer Richtlinie steht, und deren Namen.
- AD-015 prüft nur die Kennwortrichtlinie der Domäne, nicht die eigenen Richtlinien für einzelne Gruppen.
- ENT-001 bis 005 lesen eine Richtlinie mit Vorbehalt (Ort, Gerät, Risiko, einzelne Anwendungen oder Gruppen) als «nicht prüfbar» und nennen sie. Mehrstufige Anmeldung, die pro Benutzer eingeschaltet ist, sieht der Sammler nicht.
- ENT-002 prüft die 14 Rollen aus `listen/entra-rollen.yaml`. Eine Richtlinie, die nur 13 davon erfasst, ergibt eine Abweichung.
- ENT-004 und ENT-005 bewerten Sperren nach Ort oder Risiko nicht, sie haben einen anderen Zweck.
- ENT-006 bis 009 ergeben «nicht prüfbar», wenn eine Gruppe die Rolle hat oder die abrufbaren Rollen nicht lesbar sind, ausser der Befund steht schon ohne sie fest. Ob Microsoft die abrufbaren Rollen ohne Lizenz Entra ID P2 als Fehler oder als leere Liste liefert, ist **offen** (Testmandant).
- ENT-008 und ENT-009 prüfen nur die 14 Rollen aus `listen/entra-rollen.yaml`. Gäste oder synchronisierte Konten mit einer anderen Rolle nennen sie nicht.
- Mit aktiven Sicherheitsstandards ist ENT-003 erfüllt, mit einem Hinweis: Gewöhnliche Benutzer fragt Microsoft nur bei Bedarf. ENT-005 ist dann «nicht prüfbar», weil Microsoft die Sperre nur für Mandanten seit dem 01.07.2026 eindeutig nennt.
- ENT-002 bis 004 und ENT-018 ergeben «nicht prüfbar», wenn jede passende Richtlinie ganze Gruppen ausnimmt: Der Sammler liest deren Mitglieder nicht. Das trifft auch Mandanten, die ihre Notfallkonten in einer Gruppe führen.
- ENT-006 bis 009 und 016 ergeben «nicht prüfbar», wenn Microsoft keinen globalen Administrator liefert. Jeder Mandant hat mindestens einen.
- ENT-016 nennt Anwendungen mit einer der 14 Rollen. Rechte, die eine Anwendung direkt hat, liest der Sammler nicht.
- ENT-007 zählt nur dauerhafte Zuweisungen von Konten in der Cloud. Ist eine Rolle auch abrufbar, gilt sie nicht als dauerhaft. Ob sie als Notfallkonten gedacht sind, erkennt der Sammler nicht.
- ENT-017 zählt nur Konten, keine Gruppen und Anwendungen. Bei mehr als zwei globalen Administratoren nur in der Cloud zählt sie die überzähligen und nennt alle, weil offen ist, welche als Notfallkonten gedacht sind. Ohne lesbare abrufbare Rollen ist sie «nicht prüfbar». Ohne Lizenz Entra ID P2 lässt sich der Befund nur verkleinern.
- ENT-018: Microsoft ist nicht einheitlich, eine Seite empfiehlt die Sperre, die andere nennt sie eine Wahl. Darum «tief». Mit aktiven Sicherheitsstandards ist sie «nicht prüfbar».
- EVT-028 und 128: Laut Microsoft entsteht 157 auch bei Datensicherungen auf Hyper-V und ist dann harmlos. Darum gilt die Schwelle und «mittel». Beleg: https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-server-2012-R2-and-2012/dn798286(v=ws.11), gelesene Fassung vom 22.11.2026.
- EVT-029 und 129 zählen nur 4227. Zu 4231 nennt keine Seite des Herstellers die Quelle.
- Citrix 1023 (Verbindung vom Delivery Controller abgelehnt) hat keine Regel: Keine gelesene Seite von Citrix nennt Quelle und Protokoll.
- ENT-010 bis 014 vergleichen Bezeichnungen in Worten. Die App übersetzt die Werte von Microsoft (`Regeln/Mandant.cs`), unbekannte Werte ergeben «nicht prüfbar».
- ENT-015 ergibt «nicht prüfbar», solange der Mandant die Umstellung der Anmeldeverfahren nicht abgeschlossen hat oder ihr Stand nicht lesbar ist.
- VER-001, 002, 003, 005 und 006 hängen an Supportdaten von Microsoft und veralten. Bei jeder Prüfung der Regeln neu nachlesen.

```yaml
id: FSL-001
titel: Kurzer Titel der Regel
bereich: fslogix            # fslogix | defender | version | zustand | verbindung | absicherung | citrix | ereignis | ad | entra
gilt_fuer: citrix-worker    # citrix-worker | server | verwaltungsserver | entra-id
pfad: fslogix/HKLM\SOFTWARE\FSLogix\Profiles/Enabled
vergleich: gleich           # gleich | mindestens | hoechstens | enthaelt | fehlt | anzahl | fehlt_muster | nur_muster | enthaelt_muster
sollwert: PLATZHALTER
schwere: hoch               # hoch | mittel | tief
begruendung: Warum das wichtig ist, in einem Satz
massnahme: Was zu tun ist, in einem Satz
quelle: https://PLATZHALTER-HERSTELLERSEITE
stand_der_quelle: 2026-12-26

# Wahlfrei
einzelheiten: ad/Konten/Spn/Namen   # Liste mit Namen zum Befund, im gleichen Bereich wie pfad
aufwand: klein              # klein | mittel | gross, Erfahrungswert fleXunite. Ohne Angabe zählt mittel für die Reihenfolge
anzeige:                    # Name der Einstellung und Worte für die gelesenen Werte. Der technische Name steht zum Aufklappen
  name: Cloudschutz         # neutral, ohne Behauptung: Er steht auch da, wenn die Regel erfüllt oder nicht prüfbar ist
  werte: { '0': aus, '1': ein (Basic), '2': ein (Advanced) }   # wahlfrei. Ein Wert ohne Eintrag erscheint, wie er gelesen ist
  soll: ein                 # wahlfrei, Worte für die Vorgabe
herkunft:                   # nur defender: Name des Werts in der Registry, wenn ihn jemand verteilt
  richtlinie: Spynet\SpynetReporting   # unter «SOFTWARE\Policies\Microsoft\Windows Defender», auch als Liste
  mdm: AllowCloudProtection            # wahlfrei, unter «Policy Manager». Fehlt er, heisst es «Herkunft offen»
standardwert: 0             # gilt laut Hersteller, wenn die Einstellung nicht gesetzt ist
quelle_standard: https://PLATZHALTER   # Seite, die den Standardwert nennt, wenn es nicht die Quelle ist
ausser: ['%TEMP%\*.VHDX']   # nur bei fehlt_muster und nur_muster: Einträge, die nicht zählen
erfahrungswert: true        # Sollwert stammt von fleXunite, nicht vom Hersteller
nur_wenn:                   # sonst «nicht anwendbar»
  pfad: version/Windows/EditionID
  vergleich: gleich
  sollwert: PLATZHALTER
  standardwert: 0           # wahlfrei, wie oben. Bei Mustern geht auch «ausser»
```

Jede neue Regel braucht eine Anleitung unter `anleitungen/`, siehe dort. `schritte`, `pruefbefehl` und `risiko` liest die App weiter, mitgelieferte Regeln nutzen sie nicht mehr: Beides steht in der Anleitung.

Jede neue Regel braucht einen Eintrag in `listen/aufgaben.yaml`: Er sagt, mit welcher Aufgabe der Befund erledigt ist. Ein Test prüft das.

`nur_wenn` darf auch eine Liste sein. Dann müssen alle Bedingungen zutreffen.

Regeln zu Entra ID lesen meist den Bereich `mandant`. Ihn leitet die App aus `entra`, `entra-rollen` und `entra-anwendungen` ab, siehe `Regeln/Mandant.cs`.

## Ereignisregeln

EVT-010 (Anmeldung mit temporärem Profil, Ereignis 1511) ist seit dem 28.12.2026 entfernt: Microsoft führt dazu nur eine archivierte Wiki-Seite. Das Ereignis erscheint in der App unter «Ohne geprüfte Regel». Die Nummer wird nicht wieder vergeben.

Bei `bereich: ereignis` stehen statt `pfad`, `vergleich` und `sollwert` diese Felder:

```yaml
ereignis: [Microsoft-Windows-Kernel-Power/41, EventLog/6008]   # Quelle/ID, eine oder mehrere
ab: schwelle                # schwelle (Einstellungen der App) | 1 (ein einzelnes genügt)
zaehlweise: hoechste        # wahlfrei. summe | hoechste: mehrere Ereignisse melden dasselbe Problem
nur_wenn: ...               # wahlfrei, wie oben: Worker ohne die Voraussetzung zählen nicht
protokoll: System           # wahlfrei, nur für Ereignisse ausserhalb der festen Liste des Sammlers, siehe unten
nicht_neben: Application Error/1000   # wahlfrei: zählt nicht, wenn dasselbe Programm dort schon vorkommt
```

- Die Schwelle ist immer ein Erfahrungswert von fleXunite, auch bei `ab: 1`.
- Ohne `protokoll` nur IDs verwenden, die der Sammler einzeln liest (`$script:Ereignisliste` in `sammler/Sammler.ps1`).
- Mit `protokoll` zählen auch alle übrigen Warnungen und Fehler dieses Protokolls. Der Sammler nennt dazu nur Anzahl und Zeitpunkte, keinen Fehlercode. Hat er die Liste gekürzt oder war das Protokoll nicht lesbar, ist die Regel ohne Treffer «nicht prüfbar».
- Forenbeiträge gelten nicht als Quelle, auch nicht auf learn.microsoft.com.
- `stand_der_quelle` ist der Tag, von dem die gelesene Fassung der Seite stammt.

Bekannte harmlose Ereignisse stehen als Ausnahme in einer eigenen Datei:

```yaml
art: ausnahme
id: AUS-002
ereignis: NETLOGON/5719
code: "0xC00000E5"          # code oder textklasse ist Pflicht
nur_auf: server-2025        # wahlfrei. server-2025 | nur-entra
quelle: https://PLATZHALTER-HERSTELLERSEITE
stand_der_quelle: 2026-12-26
```

## Hinweise

- `gilt_fuer: [citrix-worker, server]` gilt für beide. `server` meint gewöhnliche Server aus dem zentralen Lesen und geht nur bei `defender`, `version`, `zustand`, `absicherung` und `ereignis`. Eine Ereignisregel gilt entweder für Worker oder für Server, nie für beide.
- `ab: schwelle` heisst bei Workern «ab 3 Workern oder 10-mal», bei Servern «ab 10-mal auf demselben Server oder auf 3 Servern». Die Zahlen sind Erfahrungswerte von fleXunite und in den Einstellungen änderbar.
- `pfad` und `sollwert` dürfen Listen sein. Von mehreren Pfaden zählt der erste vorhandene.
- `fehlt_muster`: Kein Eintrag passt auf ein Muster. `nur_muster`: Jeder Eintrag passt auf eines. `enthaelt_muster`: Zu jedem Muster gibt es einen Eintrag, ohne Wert ist das eine Abweichung. `*` steht für beliebigen Text, `?` für ein Zeichen, `\` für sich selbst.
- `anzahl` erwartet `3`, `<=3` oder `>=3`. Werte mit `>` am Anfang in Anführungszeichen setzen.
- Ohne `quelle` und `stand_der_quelle` wird eine Regel nicht geladen. Dasselbe gilt bei unbekannten Feldern und doppelten IDs.
- Fehlt eine Einstellung und die Regel kennt keinen `standardwert`, lautet das Ergebnis «nicht prüfbar».
