# Regeln

Eine Datei pro Regel, Endung `.yaml`. `STAND` enthält die Versionsnummer der Sammlung und wird bei jeder Änderung erhöht.

`ereignisse/` enthält 25 Regeln und 2 Ausnahmen zu Ereignissen. `defender/` und `fslogix/` enthalten die ersten 10 Regeln zu Einstellungen. Alle Aussagen sind an der Quelle nachgelesen. Fachliche Prüfung durch Guy: die 10 Regeln zu Einstellungen **bestätigt** (26.12.2026), die Regeln zu Ereignissen **offen**. Weitere Regeln folgen danach, Ziel sind 30 bis 40.

Grenze bei Ausschlüssen: `fehlt` vergleicht ganze Einträge. Eine Schreibweise, die nicht in der Regel steht, erkennt die App nicht.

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
standardwert: 0             # gilt laut Hersteller, wenn die Einstellung nicht gesetzt ist
erfahrungswert: true        # Sollwert stammt von fleXunite, nicht vom Hersteller
nur_wenn:                   # sonst «nicht anwendbar»
  pfad: version/Windows/EditionID
  vergleich: gleich
  sollwert: PLATZHALTER
  standardwert: 0           # wahlfrei, wie oben
```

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
