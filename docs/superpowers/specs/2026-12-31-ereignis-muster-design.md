# Muster in Ereignissen und Bezug zu Gruppenrichtlinien

Stand: 31.12.2026. Auswahl der Bilder 1, 3 und 4 von Guy bestätigt (31.12.2026). Konzept und Plan von Guy freigegeben, Bau mit Opus 5.6 (31.12.2026). Baut auf `2026-12-30-uebrige-ereignisse-design.md` auf.

## Ziel

Nach dem Öffnen eines Befunds sieht der Berater, ob ein Ereignis einem Muster folgt, und damit, wo er zuerst sucht: Gruppenrichtlinie, Start, Anmeldung oder Abbild. Grund ist Guys Auftrag, die App nach der Prüfung zu optimieren (bestätigt).

Scheitern würde es, wenn die App aus einem Muster eine Ursache macht. Ein Muster ist eine Beobachtung. Ein Bezug heisst immer «wahrscheinlich beteiligt, nicht bewiesen».

Nicht Teil davon: Widersprüche zwischen Richtlinien (Bild 2, von Guy nicht gewählt), Regeln zu Schannel 36871 und NetBT 4321, Änderungen an Schwellen, KI, neue Kapitel in Word und PDF.

## Varianten

| Variante | Vorteil | Nachteil | Entscheid |
|---|---|---|---|
| Muster, Zeitpunkte der Richtlinien, Regel zu 4098 | Grösster Teil der Ursachensuche, kurzer Lauf | Nennt bei Diensten die schuldige Richtlinie nicht | von Guy gewählt |
| Dazu alle Richtlinien auswerten | Zeigt Widersprüche | Im echten Lauf 18 von 28 Minuten | nicht gewählt |

## Was der Berater neu sieht

Bilder in `docs/mockups/app/`, alle Daten erfunden.

1. **Befund** (`muster-1-muster-im-befund.png`): Muster, Bezug zur Aktualisierung der Gruppenrichtlinien, Zeitstrahl über 12 Stunden, nächste Schritte
2. **Seite «Ereignisse»** (`muster-3-muster-in-der-liste.png`): unter jedem Ereignis höchstens zwei Muster, auch bei «Ohne geprüfte Regel»
3. **Neue Regel** (`muster-4-neue-regel.png`): Einstellung aus einer Gruppenrichtlinie nicht übernommen (Ereignis 4098)

## Was der Sammler neu liest

Sammler 1.13. Alles nur lesend, das Format des ZIP bleibt.

| Angabe | Woher | Bleibt weg |
|---|---|---|
| Zeitpunkte der regelmässigen Aktualisierung für den Computer, höchstens 250 | Protokoll «Microsoft-Windows-GroupPolicy/Operational», Ereignis 4006 | Benutzer, Domänencontroller, Richtlinien |
| 4098: Bereich, Computer oder Benutzer, Name der Richtlinie, Fehlercode | Protokoll «Application», 21 Quellen «Group Policy …» | Name der Einstellung (kann Laufwerk, Pfad oder Konto sein), Fehlertext, Benutzer |
| Letzte 20 Zeitpunkte der Ereignisse ohne geprüfte Regel | wie bisher | |

**Neu ist der Name der Richtlinie.** Bei Ereignis 1058 bleibt er bis heute weg. Bei 4098 hilft der Befund ohne ihn wenig. Der Name kann den Kunden verraten, wie heute schon beim Häkchen «Gruppenrichtlinien lesen». `LIESMICH.txt` und die Beschreibung vor dem Start nennen ihn.

## Wie die App Muster erkennt

Reine Logik. Status, Anzahl und Schwellen der Befunde ändern sich nicht. Alle Zahlen sind ein «Erfahrungswert fleXunite» und stehen so in der App.

| Muster | Bedingung | Text |
|---|---|---|
| Richtlinien | mindestens 3 Treffer und mindestens die Hälfte der vergleichbaren Zeitpunkte, je höchstens 2 Minuten nach einer Aktualisierung auf demselben System | «Meist kurz nach der Aktualisierung der Richtlinien» |
| Abstand (ab 180 Minuten in Stunden) | auf einem System mindestens 6 Zeitpunkte, Median der Abstände 5 Minuten bis 12 Stunden, 80 % der Abstände höchstens 20 % daneben | «Alle rund 100 Minuten» |
| Start | mindestens 2 und mindestens die Hälfte innert 5 Minuten nach einem Start (wie heute) | «Meist kurz nach dem Start» |
| Benutzer | mindestens 3 Benutzer, auf jedem System so viele Benutzer wie Ereignisse | «Jeder betroffene Benutzer genau einmal je Worker, vermutlich bei der Anmeldung» |
| Überall | mindestens 3 Worker, alle gelesenen betroffen, die grösste Anzahl höchstens doppelt so gross wie die kleinste | «Auf allen Workern ähnlich oft, vermutlich im Abbild oder in einer Richtlinie» |

- Vergleichbar ist ein Zeitpunkt nur, wenn das Protokoll der Richtlinien so weit zurückreicht und die Stunde nicht in die Umstellung auf Winterzeit fällt.
- Bei «Abstand» muss das Muster auf mindestens der Hälfte der betroffenen Systeme stehen, und ihre Mediane liegen höchstens 20 % auseinander.
- «Benutzer» und «Überall» gelten nur für Worker. Ereignisse ohne geprüfte Regel nennen keine Benutzer, dort entfällt «Benutzer».
- Reihenfolge wie in der Tabelle, gezeigt werden die ersten zwei.

**Bezug zu Richtlinien:** Der Kasten «Wahrscheinlich beteiligt, nicht bewiesen» erscheint nur bei «Dienst unerwartet beendet» und «Dienst startet nicht», denn Richtlinien können Dienste einstellen. Bei allen anderen Ereignissen steht nur das Muster.

**Daten von Sammler 1.12 und älter:** Muster aus vorhandenen Zeitpunkten erscheinen trotzdem. Der Bezug zu Richtlinien und das Ergebnis zu 4098 fehlen, die neuen Regeln sind «nicht prüfbar».

## Neue Regeln

Fachlich von Guy bestätigt (31.12.2026):

| Regel | Gilt für | Ereignis | Schwere | Ab |
|---|---|---|---|---|
| EVT-032 | Worker | 4098, alle 21 Quellen | mittel | Schwelle |
| EVT-132 | gewöhnliche Server | 4098, alle 21 Quellen | mittel | Schwelle |

Bekannte Fehlercodes mit Ursache und Schritten: Zugriff verweigert (0x80070005), Datei oder Pfad nicht gefunden (0x80070002, 0x80070003), Netzwerkpfad nicht gefunden (0x80070035). Jeder andere Code: «Ursache offen».

**Keine Regel gibt es für:**

- Schannel 36871: [Microsoft](https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-server-2012-R2-and-2012/dn786445(v=ws.11)) beschreibt nur Mailserver ohne Zertifikat. Für andere Fälle wäre die Aussage falsch
- NetBT 4321: nur Forenbeiträge gefunden, sie gelten nicht als Quelle

## Quellen

- [Ereignisse der Einstellungen aus Gruppenrichtlinien](https://learn.microsoft.com/en-us/troubleshoot/windows-server/group-policy/information-group-policy-preferences-events), Stand der Quelle 04.10.2026
- [Verarbeitung von Gruppenrichtlinien](https://learn.microsoft.com/en-us/windows-server/identity/ad-ds/manage/group-policy/group-policy-processing), Stand der Quelle 19.12.2026: alle 90 Minuten plus bis zu 30 Minuten, Domänencontroller alle 5 Minuten

## Offen

- Ereignis 4006 bedeutet «regelmässige Aktualisierung für den Computer beginnt»: **bestätigt** (31.12.2026). Eine Seite von Microsoft fand ich nicht, aber Windows Server selbst beschreibt es so («Starting periodic policy processing for computer»). `tests/sammler-windows.ps1` prüft es bei jedem Lauf
- Nennt Windows bei 4098 den angemeldeten Benutzer oder nur «System»? Bei «System» erscheint das Muster «Benutzer» dort nicht. Prüfung am echten System
- Domänencontroller aktualisieren alle 5 Minuten, Treffer wären dort oft Zufall. Die App vergleicht nur Systeme, deren Aktualisierungen im Median mindestens 30 Minuten auseinanderliegen
