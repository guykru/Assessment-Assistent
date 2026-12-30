# Ursache von Abstürzen eingrenzen

Stand: 30.12.2026. Von Guy freigegeben am 30.12.2026, Umsetzung mit Opus 5.6.

## Ziel

Guy will mit der App herausfinden, was der Fehler sein könnte, zum Beispiel wenn Outlook wegen eines Add-ins abstürzt (bestätigt). Dazu zeigt ein Befund zu Ereignissen Zeitpunkte, Einzelheiten, Hinweise auf die Ursache und die nächsten Schritte.

Nicht Teil davon: Speicherabbilder auswerten, Add-ins abschalten, KI für Ereignisse mit geprüfter Regel, neue Kapitel in Word und PDF.

Scheitern würde es, wenn die App ein Add-in beschuldigt, das nichts dafür kann. Deshalb steht immer «nicht bewiesen» dabei, und ohne direkten Hinweis heisst es «Ursache offen».

## Entscheide

| Frage | Entscheid | Stand |
|---|---|---|
| Umfang | App und Sammler | bestätigt, 30.12.2026 |
| «Kein Ereignis» gilt als erfüllt | Ab 7 gelesenen Tagen, darunter «nicht prüfbar». Änderbar, «Erfahrungswert fleXunite» | bestätigt, 30.12.2026 |
| Worker, deren Protokolle mit jedem Neustart neu beginnen | Ihre gelesenen Tage zählen zusammen. Der Befund sagt, wie die Protokolle auf ein dauerhaftes Laufwerk kommen | bestätigt, 30.12.2026 |
| Eingrenzung bei Outlook | Wie in den Bildern 4 und 5 | bestätigt, 30.12.2026 |

## Varianten

| Variante | Vorteil | Nachteil | Entscheid |
|---|---|---|---|
| Nur App | Wirkt mit vorhandenen ZIP | Kennt weder Datei noch Version des Add-ins, die Ursache bleibt meist offen | verworfen |
| App und Sammler | Verbindet Absturz, Add-in und Version | Server müssen neu gelesen werden | gewählt |
| KI deutet das Ereignis | Antwortet auf alles | Widerspricht «reine Logik ohne KI», nicht belegbar | verworfen |

## Bilder

`docs/mockups/app/`: `ereignis-1-bluescreen-aufgetreten.png`, `ereignis-2-programm-stuerzt-ab.png`, `ereignis-3-nichts-gefunden.png`, `ereignis-4-outlook-add-in-verdacht.png`, `ereignis-5-outlook-ursache-offen.png`. Alle Daten erfunden. «neu im Sammler» ist nur eine Anmerkung im Entwurf.

## Was der Sammler neu liest

Schon heute im ZIP: je System und Ereignis erster und letzter Zeitpunkt, Anzahl, Zahl der Benutzer, Programm, Modul, Code. Dazu Programme mit Version, Office und Windows.

Neu, alles nur lesend:

- Die letzten 20 Zeitpunkte je Gruppe
- Ereignis 1000: Version des Programms und des Moduls
- Outlook 45 und 59: Name des Add-ins und Dateiname aus «Location». Nie der Pfad, er kann einen Benutzernamen enthalten
- Outlook 59: Grund der Abschaltung, eingeteilt in «Absturz», «langsam» oder «nicht eingeordnet». Der Text selbst kommt nicht ins ZIP
- Version und Hersteller der Datei des Add-ins, nur auf dem gelesenen System selbst
- Installationsdatum der Programme, wenn Windows eines nennt
- Übrige Warnungen und Fehler: erster und letzter Zeitpunkt

Das Format des ZIP bleibt. Alte ZIP lassen sich weiter einlesen, dort fehlen nur die neuen Angaben.

## Wie die App eingrenzt

Reine Logik, bei jeder Bewertung gleich, zusammen mit dem Ergebnis gespeichert. Sie läuft für `OUTLOOK.EXE` in EVT-001, auch wenn die Schwelle nicht erreicht ist.

**Direkte Hinweise** führen zu «Wahrscheinlich beteiligt, nicht bewiesen»:

1. Das abstürzende Modul ist die Datei eines Add-ins, das Outlook geladen hat.
2. Outlook hat das Add-in mit Grund «Absturz» abgeschaltet.

**Indirekte Hinweise** stehen dabei, reichen allein aber nicht. Dann heisst es «Ursache offen»:

3. Ein Add-in oder eine Version kommt nur auf Workern mit Abstürzen vor und auf keinem ohne.
4. Das zugehörige Programm wurde höchstens 7 Tage vor dem ersten Absturz installiert («Erfahrungswert fleXunite»).

Mehrere Add-ins mit direktem Hinweis erscheinen alle, zuerst das mit den meisten Abstürzen.

Module von Windows (`ntdll.dll`, `kernel32.dll`, `kernelbase.dll`) sind kein Hinweis auf Windows: Laut Microsoft sind sie oft nur das Opfer eines anderen Moduls.

**Vergleich der Worker:** Abstürze, Version des verdächtigen Add-ins, Office, Windows. Er braucht mindestens einen Worker mit und einen ohne Abstürze, der 7 Tage gelesen ist. Sonst steht der Grund da. Von einem Worker, der nur mit Ereignissen gelesen ist, fehlen die Versionen.

**Nächste Schritte:** feste Texte, je einer für «beteiligt» und «offen», ausgewiesen als «Erfahrungswert fleXunite».

**Andere Abstürze und Bluescreens** bekommen die mögliche Ursache aus einer Liste von Codes mit Quelle von Microsoft. Unbekannte Codes: «Zu diesem Code ist keine Ursache hinterlegt.»

## Anzeige

- Abweichend: Zeitpunkte je System, mögliche Ursache, Vergleich, nächste Schritte, danach «Warum wichtig», «Massnahme», Angaben zum Ereignis
- Trifft EVT-001 nur Outlook, heisst der Befund «Outlook stürzt ab», ausser der Berater hat den Titel geändert
- Erfüllt: grün «nicht aufgetreten» oder «unter der Schwelle» statt der roten Schwere. Die Schwere steht unten als «hoch, falls es auftritt»
- Zu kurz gelesen: orange «zu wenig gelesen» mit Zeitraum je System. Was gefunden wurde, zählt immer
- «Eine Seite», voller Bericht und Präsentation nennen kein verdächtiges Add-in, bis Guy es will

## Quellen

- [Einträge zu Add-ins, Ereignis 45](https://learn.microsoft.com/en-us/microsoft-365-apps/outlook/performance/log-entries-for-add-ins): Name, ProgID, Location, Ladezeit
- [Abgeschaltete Add-ins, Ereignis 59](https://learn.microsoft.com/en-us/troubleshoot/outlook/performance/add-ins-are-user-re-enabled-after-being-disabled): Grund der Abschaltung
- [Abstürze von Anwendungen](https://learn.microsoft.com/en-us/troubleshoot/windows-server/performance/troubleshoot-application-service-crashing-behavior): Codes, Module von Windows als Opfer
- [Bug Check 0x9F](https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0x9f--driver-power-state-failure)
- [Abgesicherter Modus](https://support.microsoft.com/en-us/office/lifecycle/open-office-apps-in-safe-mode-on-a-windows-pc)

## Grenzen und offene Punkte

- Offen: Wortlaut von Ereignis 59 bei einem Absturz und auf deutschem Windows. Microsoft zeigt nur ein Beispiel auf Englisch zu «langsam». Unbekannter Wortlaut heisst «nicht eingeordnet». Am ersten echten ZIP prüfen
- Add-ins mit .NET melden oft `mscoree.dll` statt der eigenen Datei. Dort hilft nur der Name aus Ereignis 59 und der Vergleich
- Protokolliert eine Richtlinie die Add-ins nicht (`DisableAddinLogging`), fehlt Ereignis 45. Die App sagt dann «Add-ins nicht protokolliert»
- Worker, deren Protokolle nach jedem Neustart neu beginnen, bleiben oft «nicht prüfbar»
