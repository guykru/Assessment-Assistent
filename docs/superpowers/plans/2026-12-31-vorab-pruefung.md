# Vorab-Prüfung und Gruppenrichtlinien, Paket 2: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Vor dem Lesen zeigt der Sammler, was nicht erreichbar ist. Gruppenrichtlinien liest er ohne volle Berichte, und die App sagt, auf welchen Systemen eine Richtlinie wirkt.

**Architecture:** Die Vorab-Prüfung nutzt denselben Weg wie das Lesen (`Start-Ziel`), dort aber nur eine kleine Antwort. Der genauere Grund entsteht nach einer gescheiterten Verbindung aus einem Ping über WMI. Angewendete Richtlinien stehen im Bereich `zustand`. Format des ZIP und Schema bleiben.

**Tech Stack:** PowerShell 5.1, .NET 10, JavaScript ohne Rahmenwerk

**Spec:** `docs/superpowers/specs/2026-12-31-sammler-fuenf-ideen-design.md`, Abschnitte 5, 7, 9. Bilder `docs/mockups/sammler-gui/13-vorab-pruefung.png`, `docs/mockups/app/nicht-pruefbar-genauer.png`, `docs/mockups/app/herkunft-wirksame-richtlinie.png`

**Freigabe:** Guy, 31.12.2026: «nimm bei entscheidungen immer deine empfehlung»

**Lieferung:** Branch neu ab main nach dem Merge von PR 53, ein Pull Request. Sammler 1.17. Keine neue Regel, der Regelstand bleibt

## Festlegungen über das Konzept hinaus

| Punkt | Entscheid | Grund |
|---|---|---|
| «System läuft, Port ist zu» | Ping über `Win32_PingStatus`, 1 Sekunde, erst nach gescheiterter Verbindung | Braucht keinen neuen Befehl, geht auch im eingeschränkten Sprachmodus und hält den Lauf nicht auf |
| Ping gesperrt | Text «ausgeschaltet, oder die Firewall sperrt alles» | Ohne Antwort lässt sich beides nicht trennen |
| Angewendet | `RSOP_GPO` mit `enabled`, ohne `accessDenied`, mit `filterAllowed` | So beschreibt Microsoft die Merkmale. Ob alle Systeme sie füllen, ist **offen** bis zum Test |
| Leere Liste auf einem System der Domäne | «nicht lesbar», nie «keine Richtlinie» | Die Protokollierung lässt sich abschalten |
| Zuordnung | Über die GUID, nicht über den Namen | Laut Microsoft ist der Name nicht eindeutig |
| Einstellungen der Registry | Aus `Registry.xml` in SYSVOL statt aus dem Bericht | Der Bericht fällt weg |

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.» Die Vorab-Prüfung schreibt keine Datei
- «Der Vergleich ist reine Logik ohne KI.» Namen von Richtlinien gehen nicht an die KI
- Ping und Verbindung erst nach `Get-Zielhindernis`: nie an eine Adresse im Internet
- 8 Systeme gleichzeitig, höchstens 30 Sekunden pro System
- Ein Ordner ohne Leserecht gilt als «nicht gelesen», nie als leer
- PowerShell 5.1 und Constrained Language Mode. Schweizer Rechtschreibung, nur erfundene Daten

## Review Focus

- ZIP eines älteren Sammlers: Die App lässt wie bisher offen, ob eine Richtlinie wirkt, und sagt nie «keinem» (Task 3)
- Nur ein Teil der Systeme nennt seine Richtlinien: «keinem der gelesenen Systeme» gilt nur, wenn alle abweichenden Systeme Auskunft geben (Task 3)
- Zwei Richtlinien mit gleichem Namen (Task 3)
- Ein persönlicher Arbeitsplatz erscheint in der Vorab-Prüfung nur im Fenster, nie in einer Datei (Task 2)
- Abbruch während der Vorab-Prüfung: keine offenen Aufträge, kein Arbeitsordner (Task 2)

### Task 1: Sammler liest Gruppenrichtlinien ohne Berichte und nennt die angewendeten

**Files:** `sammler/Sammler.ps1`, `sammler/tests/*`, `listen/abdeckung.yaml`, `tests/sammler-windows.ps1`

**Interfaces, Produces:** `gpo.json`: `Richtlinien: [{Id, Name, Werte}]`, Id ohne Klammern und klein. `zustand.json`: `Richtlinien: [Id]`, in `NichtLesbar` «Richtlinien», wenn unbekannt

- [ ] Tests zuerst: Richtlinie ohne `Registry.pol` und ohne `Registry.xml` wird nicht befragt; mit `Registry.pol` schon; Werte aus `Registry.xml`; Ordner gesperrt ergibt Lücke und `teilweise`; kein Ordner `gpo/` im ZIP; `Get-GPOReport` kommt nicht mehr vor
- [ ] Tests zu `Get-AngewendeteRichtlinien`: nur angewendete, leere Liste in der Domäne ist «nicht lesbar», ohne Domäne keine Lücke
- [ ] `Get-GpoOrte([string]$Ordner)`, `Read-Gpo`, `Get-AngewendeteRichtlinien` umsetzen, `Get-GpoBereinigt` und seine Tests entfernen
- [ ] Beide Sprachmodi grün, Commit

### Task 2: Genauere Gründe und Vorab-Prüfung

**Files:** `sammler/Sammler.ps1`, `sammler/tests/*`, `sammler/LIESMICH.txt`

**Interfaces, Produces:** Gründe, wörtlich, auch im ZIP:
- `WinRM antwortet nicht: Das System ist eingeschaltet, Port 5985 ist aber zu`
- `System antwortet gar nicht: ausgeschaltet, oder die Firewall sperrt alles`
- `Anmeldung nicht möglich: …` wie bisher

`Test-Antwort([string]$Name)` bool. `Read-Vorab([hashtable]$Auftrag)` liefert Zeilen `@{ Name; Art; Stand = Bereit|Teilweise|Geht nicht; Detail; System }`. Schalter `-VorabPruefen`

- [ ] Tests zuerst: beide neuen Gründe, kein Ping vor `Get-Zielhindernis`, Zeitgrenze 30 Sekunden, kein ZIP und kein Arbeitsordner, Rechte fehlen, Freigabe ohne Leserecht «Teilweise», Controller, Verzeichnis, Modul für Richtlinien
- [ ] Textmodus: `-VorabPruefen` zeigt die Liste und fragt danach wie bisher nach dem Start
- [ ] Fenster: Knopf «Vorab prüfen», Ansicht nach Bild 13 mit «Offene nochmals prüfen», «Offene abwählen», «Zurück», «Trotzdem lesen»
- [ ] Beide Sprachmodi grün, Commit

### Task 3: App zeigt genauere Gründe und die wirksame Richtlinie

**Files:** `Regeln/Gruende.cs`, `Regeln/Herkunft.cs`, `Regeln/Bewerter.cs`, `wwwroot/js/04-einstellungsbefund.js`, `demo/daten/muster-ag.json`, Tests dazu, `tests/ui/durchlauf.js`

**Interfaces, Produces:** `Grundart.WinrmZu`, `Grundart.KeineAntwort`, `Grundart.AnmeldungZiel`. `Herkunftsbild.Wirksam: IReadOnlyList<Richtlinienwirkung>?` mit `Richtlinienwirkung(string Name, IReadOnlyList<string> Systeme, bool AlleBekannt)`, fehlt in alten Bewertungen

- [ ] Tests zuerst: drei neue Gründe und der alte Text; Wirkung über die GUID; ZIP ohne `Richtlinien`; teils bekannt; gleiche Namen
- [ ] Oberfläche nach den zwei Bildern: Tabelle «Gruppenrichtlinie, Setzt diese Einstellung, Wirkt auf»
- [ ] Demo, Durchlauf im Browser, Commit

### Task 4: Abschluss

- [ ] `docs/ABNAHME.md`: Dauer der Gruppenrichtlinien vorher und nachher, `RSOP_GPO` am echten System, Vorab-Prüfung mit einem ausgeschalteten System
- [ ] `sammler/LIESMICH.txt`, README, Seite «Sammler» der App
- [ ] Alle Tests, ZIP 1.17, Pull Request
