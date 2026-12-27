# Regeln

Eine Datei pro Regel, Endung `.yaml`. `STAND` enthält die Versionsnummer der Sammlung und wird bei jeder Änderung erhöht.

`ereignisse/` enthält 25 Regeln und 2 Ausnahmen zu Ereignissen. `defender/`, `fslogix/` und `version/` enthalten 41 Regeln zu Einstellungen und Versionen, `ad/` 15 Regeln zu Active Directory, `entra/` 15 Regeln zu Entra ID. Alle Aussagen sind an der Quelle nachgelesen. Fachliche Prüfung durch Guy:

- 41 Regeln zu Einstellungen und Versionen: **bestätigt** (26.12.2026)
- 15 Regeln zu Entra ID: Auswahl, Grenzwerte und Schwere **bestätigt** (26.12.2026), Wortlaut von Begründung und Massnahme **offen**
- 15 Regeln zu Active Directory: Auswahl, Grenzwerte und Schwere **bestätigt** (26.12.2026), Wortlaut von Begründung und Massnahme **offen**
- Regeln zu Ereignissen: **offen**

Grenze bei Ausschlüssen: `fehlt` vergleicht ganze Einträge. Eine Schreibweise, die nicht in der Regel steht, erkennt die App nicht.

Weitere Grenzen:

- DEF-017 kennt die Werte 0 und 55 bis 100 in Schritten von 5. Einen Wert wie 63 meldet sie nicht.
- DEF-018 nutzt 3 Tage als Erfahrungswert von fleXunite. Microsoft nennt keine Zahl.
- DEF-020 sieht nur, ob die Regel eingetragen ist, nicht ob sie blockiert oder nur protokolliert. Auf Windows Server 2016 meldet sie eine Abweichung, obwohl es die Regel dort nicht gibt.
- FSL-008 zählt nur Listen. Mehrere Orte in einem einzigen Text mit Strichpunkt erkennt sie nicht.
- FSL-007 und FSL-013 bis 015 lesen zuerst `Policies\FSLogix\ODFC`, dann `FSLogix\ODFC`. Ob FSLogix den zweiten Ort auswertet, ist **offen**: Die Quelle nennt nur den ersten.
- FSL-010 gilt ab Build 17763. Die Quelle nennt Windows 10 und 11 nur mit mehreren Sitzungen, die Regel unterscheidet das nicht.
- FSL-013 bis 015 ergeben ohne gesetzten Wert «nicht prüfbar», weil die gelesene Seite keinen Standard für Office-Container nennt.
- VER-002 und VER-006 lassen LTSC-Ausgaben und Testversionen (Evaluation) aus und kennen kostenpflichtige Updates (ESU) nicht. Dass Windows 11 sich in der Registry «Windows 10» nennt, ist eine Annahme (**offen**, auf echtem System prüfen).
- VER-003 bis 005 gelten nur für das Produkt O365ProPlusRetail.
- VER-004 ergibt ohne gesetzten Wert «nicht prüfbar». Eine Richtlinie liest der Sammler dafür nicht.
- VER-005 lässt Windows Server 2016 aus: Office bleibt dort auf Version 2602 und erhält Sicherheitsupdates.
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
- ENT-007 zählt nur dauerhafte Zuweisungen von Konten in der Cloud. Ist eine Rolle auch abrufbar, gilt sie nicht als dauerhaft. Ob sie als Notfallkonten gedacht sind, erkennt der Sammler nicht.
- ENT-010 bis 014 vergleichen Bezeichnungen in Worten. Die App übersetzt die Werte von Microsoft (`Regeln/Mandant.cs`), unbekannte Werte ergeben «nicht prüfbar».
- ENT-015 ergibt «nicht prüfbar», solange der Mandant die Umstellung der Anmeldeverfahren nicht abgeschlossen hat oder ihr Stand nicht lesbar ist.
- VER-001, 002, 003, 005 und 006 hängen an Supportdaten von Microsoft und veralten. Bei jeder Prüfung der Regeln neu nachlesen.

```yaml
id: FSL-001
titel: Kurzer Titel der Regel
bereich: fslogix            # fslogix | defender | version | ereignis | ad | entra
gilt_fuer: citrix-worker    # citrix-worker | verwaltungsserver | entra-id
pfad: fslogix/HKLM\SOFTWARE\FSLogix\Profiles/Enabled
vergleich: gleich           # gleich | mindestens | hoechstens | enthaelt | fehlt | anzahl
sollwert: PLATZHALTER
schwere: hoch               # hoch | mittel | tief
begruendung: Warum das wichtig ist, in einem Satz
massnahme: Was zu tun ist, in einem Satz
quelle: https://PLATZHALTER-HERSTELLERSEITE
geprueft_am: 2026-12-26

# Wahlfrei
einzelheiten: ad/Konten/Spn/Namen   # Liste mit Namen zum Befund, im gleichen Bereich wie pfad
standardwert: 0             # gilt laut Hersteller, wenn die Einstellung nicht gesetzt ist
erfahrungswert: true        # Sollwert stammt von fleXunite, nicht vom Hersteller
nur_wenn:                   # sonst «nicht anwendbar»
  pfad: version/Windows/EditionID
  vergleich: gleich
  sollwert: PLATZHALTER
  standardwert: 0           # wahlfrei, wie oben
```

`nur_wenn` darf auch eine Liste sein. Dann müssen alle Bedingungen zutreffen.

Regeln zu Entra ID lesen meist den Bereich `mandant`. Ihn leitet die App aus `entra` und `entra-rollen` ab, siehe `Regeln/Mandant.cs`.

## Ereignisregeln

Offen: Die Quelle von EVT-010 ist eine archivierte Seite von Microsoft. Eine aktuelle Seite, die das Ereignis 1511 nennt, wurde am 26.12.2026 nicht gefunden.

Bei `bereich: ereignis` stehen statt `pfad`, `vergleich` und `sollwert` diese Felder:

```yaml
ereignis: [Microsoft-Windows-Kernel-Power/41, EventLog/6008]   # Quelle/ID, eine oder mehrere
ab: schwelle                # schwelle (Einstellungen der App) | 1 (ein einzelnes genügt)
zaehlweise: hoechste        # wahlfrei. summe | hoechste: mehrere Ereignisse melden dasselbe Problem
nur_wenn: ...               # wahlfrei, wie oben: Worker ohne die Voraussetzung zählen nicht
nicht_neben: Application Error/1000   # wahlfrei: zählt nicht, wenn dasselbe Programm dort schon vorkommt
```

- Die Schwelle ist immer ein Erfahrungswert von fleXunite, auch bei `ab: 1`.
- Nur IDs verwenden, die der Sammler liest (`$script:Ereignisliste` in `sammler/Sammler.ps1`).
- Forenbeiträge gelten nicht als Quelle, auch nicht auf learn.microsoft.com.
- `geprueft_am` ist der Tag, von dem die gelesene Fassung der Seite stammt.

Bekannte harmlose Ereignisse stehen als Ausnahme in einer eigenen Datei:

```yaml
art: ausnahme
id: AUS-002
ereignis: NETLOGON/5719
code: "0xC00000E5"          # code oder textklasse ist Pflicht
nur_auf: server-2025        # wahlfrei. server-2025 | nur-entra
quelle: https://PLATZHALTER-HERSTELLERSEITE
geprueft_am: 2026-12-26
```

## Hinweise

- `pfad` und `sollwert` dürfen Listen sein. Von mehreren Pfaden zählt der erste vorhandene.
- `anzahl` erwartet `3`, `<=3` oder `>=3`. Werte mit `>` am Anfang in Anführungszeichen setzen.
- Ohne `quelle` und `geprueft_am` wird eine Regel nicht geladen. Dasselbe gilt bei unbekannten Feldern und doppelten IDs.
- Fehlt eine Einstellung und die Regel kennt keinen `standardwert`, lautet das Ergebnis «nicht prüfbar».
