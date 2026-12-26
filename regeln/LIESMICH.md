# Regeln

Eine Datei pro Regel, Endung `.yaml`. `STAND` enthält die Versionsnummer der Sammlung und wird bei jeder Änderung erhöht.

Noch leer: Die ersten geprüften Regeln folgen aus der Regelrecherche (offen).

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
```

- `pfad` und `sollwert` dürfen Listen sein. Von mehreren Pfaden zählt der erste vorhandene.
- `anzahl` erwartet `3`, `<=3` oder `>=3`. Werte mit `>` am Anfang in Anführungszeichen setzen.
- Ohne `quelle` und `geprueft_am` wird eine Regel nicht geladen. Dasselbe gilt bei unbekannten Feldern und doppelten IDs.
- Fehlt eine Einstellung und die Regel kennt keinen `standardwert`, lautet das Ergebnis «nicht prüfbar».
