# Ereignisse von gewöhnlichen Servern: Konzept und Plan

Stand: 30.12.2026. Von Guy freigegeben (30.12.2026), Bau mit Opus 5.6. Baut auf Paket 2 (PR 39) auf.

Wunsch von Guy (bestätigt): «Sammle auch ereignisse von gewöhnlichen servern.»

## Was sich ändert

Heute liest der Sammler von gewöhnlichen Servern Defender, Versionen und Zertifikate. Neu kommen die Ereignisse dazu, auch bei «Dieser Server». Er liest dieselben Protokolle und lässt dieselben Angaben weg wie beim Worker: keine Texte, Pfade, Konten und Benutzer. Das Sicherheitsprotokoll liest er nicht.

## Eigene Befunde für Server (bestätigt)

| Variante | Vorteil | Nachteil | Entscheid |
|---|---|---|---|
| Eigene Befunde für Server | Worker und Server bleiben getrennt, Texte passen | Liste der Befunde wird länger | gewählt |
| Bestehende Befunde gelten für beide | Weniger Befunde | Zahlen mischen sich, Texte reden von Sitzungen, ein Dateiserver verfälscht den Vergleich der Worker | verworfen |

Bild (Entwurf, erfundene Daten): `docs/mockups/app/ereignis-10-neustart-server.png`

**18 Regeln erhalten ein Gegenstück für Server**, mit denselben Quellen: Programm stürzt ab (001), .NET-Anwendung stürzt ab (002), unerwarteter Neustart (020), Bluescreen (021), Dienste (022, 023, 027), Speicher (024), Datenträger (025), Dateisystem (026), Gruppenrichtlinie (030), kein Netz zum Domänencontroller (031), Defender (040 bis 045).

**Nur für Worker bleiben 6:** Outlook-Add-ins (003, 004), Profile (011, 012), VDA (050, 051).

## Wann es auffällt (bestätigt, Erfahrungswert fleXunite)

Server sind verschieden, deshalb passt «ab 3 Workern» schlecht. Vorschlag:

- Schon ab einem Mal: unerwarteter Neustart, dazu wie beim Worker Bluescreen, Dateisystem, Schadsoftware und ausgefallener Echtzeitschutz
- Alles andere: ab 10-mal auf demselben Server oder auf 3 Servern

## Getrennt von den Workern

- «Kein Ereignis» gilt je Server erst ab 7 gelesenen Tagen. Tage mehrerer Server werden nicht zusammengezählt
- Gelesene Tage, Vergleich der Worker und Outlook nutzen weiterhin nur Worker
- Die Seite «Ereignisse» zeigt Server in einem eigenen Abschnitt
- Gemeinsame Ursache: nur auf demselben Server, wie beim Worker

## Plan

1. **Sammler 1.10:** `ereignis` in `$script:Serverbereiche`. Texte in Fenster, Textmodus und `LIESMICH.txt`. Tests: Server liefert Ereignisse, ein nicht lesbares Protokoll wird eine Lücke, Dauer je Server steht im Fortschritt
2. **Regeln:** 18 Regeln EVT-101 bis EVT-145 mit `gilt_fuer: server`, dazu die Schwelle «auf demselben System». Fachlich bestätigt Guy sie per Karte vor dem Merge
3. **Bewertung und Anzeige:** Wörter «Server» statt «Worker», eigener Abschnitt auf der Seite «Ereignisse», alte ZIP ohne Ereignisse heissen «nicht gelesen» und nicht «erfüllt»
4. **Berichte, Demo, Unterlagen, alle Tests,** Pull Request, Merge per Karte

## Risiken

- Das Lesen dauert länger, bei grossen Protokollen Minuten je Server (offen, am echten System messen)
- Domänencontroller brauchen weiterhin hohe Rechte. Wer sie nicht hat, sieht dort eine Lücke mit Grund
- Mit neuen Regeln zeigen alte Akten nach «Neu bewerten» bei Servern «nicht prüfbar», bis sie neu gelesen sind

## Beim Bau entschieden (Annahmen von Claude)

- Ohne gelesene Server sind die 18 Befunde «nicht anwendbar» statt «nicht prüfbar». Sonst zeigte jede Akte ohne Server 18 Lücken, die es nicht gibt
- Der Abschnitt «Server» nennt auch Ereignisse ohne geprüfte Regel, aber ohne KI-Hinweise
- Die Stabilität auf Kundenakte, Präsentation und Bericht zählt weiterhin nur Worker. Befunde zu Servern lassen sich wie jeder andere für den Bericht wählen
- Schritte zu Fehlercodes haben für Server eine eigene Fassung ohne Image und Wartungsmodus
