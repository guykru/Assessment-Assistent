# Übrige Ereignisse: Ursache und genaue Schritte (Paket 2)

Stand: 30.12.2026. Entwurf, wartet auf die Freigabe von Guy. Baut auf `2026-12-30-ereignis-details-design.md` auf.

## Ziel

Guy will für alle Ereignisse dasselbe wie bei Abstürzen (bestätigt), und Auswertungen, die «super detailliert und hilfreich» sind (bestätigt). Lesart (offen): Nach dem Öffnen eines Befunds weiss der Berater, was am wichtigsten ist, was es sein könnte und was er genau tun muss.

Scheitern würde es, wenn die App eine Ursache behauptet, die nicht im Ereignis steht. Ohne Angabe heisst es «Ursache offen».

Nicht Teil davon: Befunde ausserhalb der Ereignisse (Paket 3), neue Regeln, neue Schwellen, KI, neue Kapitel in Word und PDF.

## Varianten

| Variante | Vorteil | Nachteil | Entscheid |
|---|---|---|---|
| Nur bessere Texte in der App | Wirkt mit vorhandenen ZIP | Fehlercode, Fund und Art des Neustarts fehlen, die Ursache bleibt offen | verworfen |
| Einzelheiten je Ereignis lesen, Befunde zeitlich verbinden | Nennt Code, Bedeutung und gemeinsame Ursache | Worker müssen neu gelesen werden | vorgeschlagen |
| Ganzen Ereignistext übernehmen | Nichts geht verloren | Enthält Benutzer, Pfade und Dokumente, widerspricht den festen Regeln | verworfen |

## Was der Berater neu sieht

Bilder in `docs/mockups/app/`, alle Daten erfunden: `ereignis-6-neustart.png`, `ereignis-7-dienst.png`, `ereignis-8-gemeinsame-ursache.png`, `ereignis-9-schadsoftware.png`.

1. **Mögliche Ursache** aus dem Code oder der Angabe im Ereignis, mit Quelle von Microsoft
2. **Gemeinsame Ursache:** Ein anderes Ereignis kam kurz davor auf demselben Worker vor, mit Link zum Befund und Ablauf in Minuten
3. **Nächste Schritte** passend zum Code, mit Ort der Einstellung und Prüfbefehl

## Was der Sammler neu liest

Alles nur lesend. Kein Ereignistext, kein Pfad, kein Benutzer, kein Konto.

| Ereignis | Neu | Bleibt weg |
|---|---|---|
| Kernel-Power 41 | Stoppcode, Einschaltknopf ja oder nein | |
| EventLog 6005 | Zeitpunkte der letzten Starts | |
| Dienste 7000, 7001 | Fehlercode, bei 7001 der Dienst, von dem er abhängt | Konto |
| Gruppenrichtlinie 1058 | Fehlercode, Computer oder Benutzer | Pfad, Name der Richtlinie, Benutzer |
| Speicher 2004 | Dateinamen der grössten Verbraucher | |
| Datenträger 153, Ntfs 55 | Nummer des Datenträgers, Laufwerksbuchstabe | Name des Datenträgers |
| Profil 1530 | Dateinamen der Programme, die das Profil festhalten | SID, Pfad |
| Defender 1116, 1117, 1118, 1119, 1008 | Name und Stufe des Funds, Aktion, Fehlercode. 1117 (Aktion gelungen) ist neu | Pfad, Datei, Benutzer, Prozess |
| Defender 2001, 2003, 3002 | Fehlercode, Art des Updates, ausgefallene Funktion | |
| Defender 5013 | Name der blockierten Einstellung. Bei Ausschlüssen nur «Ausschluss» | Wert, Pfad |

Der Name eines Funds stammt von Microsoft, zum Beispiel `Trojan:Win32/Beispiel.A`. Er wird nur übernommen, wenn er diese Form hat.

Citrix 1001, 1002, 1017 und 1022 enthalten nach heutigem Stand keinen Code (offen). Dort hilft der Punkt «Gemeinsame Ursache».

Das Format des ZIP bleibt. Alte ZIP lassen sich weiter einlesen, dort heisst es «Einzelheiten fehlen, mit Sammler 1.9 neu lesen».

## Wie die App eingrenzt

Reine Logik, zusammen mit dem Ergebnis gespeichert. Schwellen und Status eines Befunds ändern sich nicht.

**Codes:** `listen/codes.yaml` erhält neue Arten für Dienste, Gruppenrichtlinie, Netzanmeldung und Defender. Jeder Eintrag hat Titel, Text, Schritte, Quelle und Stand der Quelle. Ein unbekannter Code heisst «Zu diesem Code ist keine Ursache hinterlegt».

**Neustart:** Laut Microsoft gilt: Stoppcode ungleich 0 heisst Bluescreen. Ein Zeitstempel beim Einschaltknopf heisst lange gedrückt. Sind beide 0, bleibt es offen: Strom, Hardware oder ein hängendes System.

**Gemeinsame Ursache:** Nur feste Paare, bei denen das eine das andere technisch auslösen kann:

| Befund | Möglicher Auslöser |
|---|---|
| Neustart (020) | Bluescreen (021), Speicher knapp (024), Datenträger (025), Dateisystem (026) |
| Dienst startet nicht (023) | Dienst zu langsam (027), kein Netz zum DC (031) |
| Gruppenrichtlinie nicht lesbar (030) | kein Netz zum DC (031) |
| VDA registriert sich nicht (050), verliert die Verbindung (051) | kein Netz zum DC (031) |
| Registry-Datei des Profils (012) | Datenträger (025), Dateisystem (026) |
| Defender-Update (042) | kein Netz zum DC (031) |

«Wahrscheinlich beteiligt, nicht bewiesen» braucht den Auslöser höchstens 10 Minuten davor auf demselben Worker, bei mindestens 2 Vorkommen und mindestens der Hälfte aller bekannten Zeitpunkte. Beides ist ein «Erfahrungswert fleXunite». Kommt es seltener vor, steht der Auslöser nur beim einzelnen Zeitpunkt.

**Kurz nach dem Start:** Kamen mindestens die Hälfte der Vorkommen innert 5 Minuten nach einem Start, sagt die App das («Erfahrungswert fleXunite»).

**Schadsoftware:** Die App ordnet 1117, 1118 und 1119 demselben Fund auf demselben Worker zu. Ohne gelungene Aktion danach heisst es «nicht bereinigt». Solche Funde stehen zuoberst.

## Quellen

Gelesen am 30.12.2026, massgebend ist der Stand der gelesenen Fassung:

- [Ereignis 41](https://learn.microsoft.com/en-us/troubleshoot/windows-client/performance/event-id-41-restart), 29.12.2026
- [Unerwartete Neustarts](https://learn.microsoft.com/en-us/troubleshoot/windows-server/performance/troubleshoot-unexpected-reboots-system-event-logs), 23.12.2026
- [Startrechte von Diensten](https://learn.microsoft.com/en-us/troubleshoot/windows-server/system-management-components/service-startup-permissions), 22.12.2026
- [Fehlercodes 1000 bis 1299](https://learn.microsoft.com/en-us/windows/win32/debug/system-error-codes--1000-1299-), 24.11.2026
- [Gruppenrichtlinie 1058 und 1129](https://learn.microsoft.com/en-us/troubleshoot/windows-server/group-policy/applying-group-policy-troubleshooting-guidance), 01.12.2026
- [Ereignisse und Codes von Defender](https://learn.microsoft.com/en-us/defender-endpoint/troubleshoot-microsoft-defender-antivirus), 29.12.2026
- [Speicher 2004](https://learn.microsoft.com/en-us/troubleshoot/windows-server/performance/troubleshoot-application-service-memory-leaks), 16.10.2026
- [Datenträger 153 und Ntfs 55](https://learn.microsoft.com/en-us/troubleshoot/windows-server/backup-and-storage/troubleshoot-data-corruption-and-disk-errors), 12.11.2026
- [Profil 1530](https://learn.microsoft.com/en-us/troubleshoot/windows-server/user-profiles-and-logon/event-1530-application-log), 17.11.2026

## Grenzen und offene Punkte

- Offen: Reihenfolge der Felder je Ereignis. Der Sammler sucht sie über den Feldnamen in der Beschreibung der Quelle, die Windows mitliefert. Der Windows-Lauf bei GitHub prüft, ob es die Namen gibt. Fehlt ein Name, bleibt die Angabe leer
- Offen: Speicher 2004, Datenträger 153 und Citrix am ersten echten ZIP prüfen
- Pro Gruppe kennt die App höchstens die letzten 20 Zeitpunkte. Der Vergleich in Minuten gilt nur für diese
- Eine zeitliche Nähe beweist nichts. Deshalb nur feste Paare und immer «nicht bewiesen»
