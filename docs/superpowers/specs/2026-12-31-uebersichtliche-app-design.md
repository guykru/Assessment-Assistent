# Übersichtlichere und verständlichere App

Stand: 31.12.2026. Entwurf zur Freigabe. Baut auf main (PR 42) und Paket 3 (PR 41) auf.

## Ziel

Guy will die App übersichtlicher und verständlicher (bestätigt) und hat alle fünf Ideen zum Planen gewählt (bestätigt, 31.12.2026). Lesart (offen): Wer eine Kundenakte öffnet, weiss ohne Suchen, wie es steht, was zuerst zu tun ist und was noch fehlt.

Scheitern würde es, wenn das Fazit beruhigt, obwohl Bereiche nicht gelesen sind, oder wenn beim Umräumen eine Funktion verschwindet.

Nicht Teil davon: neue Regeln, andere Schweren oder Schwellen, neuer Sammler, KI, Fazit und Aufgaben in PDF, Word und Präsentation, Aufgaben abhaken oder Personen zuteilen.

## Varianten

| Frage | Variante | Vorteil | Nachteil | Entscheid |
|---|---|---|---|---|
| Woher kommen die Aufgaben? | Feste Liste `listen/aufgaben.yaml` | An einem Ort prüfbar, gilt auch für alte Bewertungen | Neue Regeln brauchen einen Eintrag, ein Test verlangt ihn | vorgeschlagen |
| | Feld in jeder Regel | Steht bei der Regel | Über 100 Dateien, die Liste lässt sich nicht am Stück lesen | verworfen |
| | App gruppiert nach Bereich | Keine Pflege | «Defender» ist keine Aufgabe | verworfen |
| Woher kommt die Art des Grundes? | Eine Klasse ordnet die bestehenden Texte ein | Gilt auch für alte Bewertungen und alte ZIP, nichts Neues gespeichert | Ändert sich ein Text, landet er unter «Weitere Gründe», ein Test fängt das ab | vorgeschlagen |
| | Art neu im ZIP und in der Bewertung speichern | Unabhängig vom Text | Wirkt nur mit neuem Sammler und neuer Bewertung | verworfen |
| Woher kommen die Worte? | Feld `anzeige` in der Regel, mit der Bewertung gespeichert | Worte passen immer zum Soll, das damals galt | Alte Akten zeigen sie erst nach «Neu bewerten» | vorgeschlagen |

## Was der Berater neu sieht

Bilder in `docs/mockups/app/`, alle Daten erfunden: `akte-1-ueberblick.png` bis `akte-7-bericht.png`. Bild 7 ist neu und noch nicht gezeigt.

**Kopf jeder Seite einer Akte:** Name, Stand, Anzahl Systeme, Datum der Daten, dann die Reiter **Überblick, Befunde, Systeme, Bericht** und rechts **Verwalten**. Die acht Knöpfe der Kundenakte fallen weg.

| Heute | Neu unter |
|---|---|
| Drei gewählte Befunde, Präsentation, Bericht, Akte abschliessen | Bericht |
| Bereichstabelle | Überblick |
| Umgebung, Programme, Betrieb, Ereignisse, Stabilität | Systeme |
| Importierte Daten, Neu bewerten, Akte weitergeben, Kunde löschen | Verwalten |

Alle bisherigen Adressen bleiben gültig. Umgebung, Programme, Betrieb und Ereignisse behalten ihren Inhalt und zeigen den Reiter «Systeme» als aktiv.

### 1. Fazit

Feste Sätze, reine Logik ohne KI. «Dringend» heisst Schwere «hoch» und nicht bewusst akzeptiert (offen).

| Lage | Satz |
|---|---|
| Dringende Befunde | «5 dringende Befunde.» |
| dazu eine Aufgabe, die mindestens 2 davon enthält | «4 davon behebt ein Update der Programme.» Ohne eigene Wendung: «4 davon gehören zur Aufgabe «Dienste prüfen».» Sind es alle: «Alle …» |
| Nichts Dringendes, aber Abweichungen | «Nichts Dringendes. 6 Befunde bleiben zu prüfen.» |
| Keine offene Abweichung, alles gelesen | «Keine offenen Abweichungen.» |
| Keine offene Abweichung, etwas fehlt | «Bisher keine offenen Abweichungen, aber nicht alles liess sich prüfen.» |
| Nichts prüfbar | «Es liess sich nichts prüfen.» |

Zweite Zeile, wenn Bereiche fehlen: «Active Directory und Entra ID sind noch nicht gelesen.» mit Link zu den Gründen. Der Hinweis auf neuere Regeln steht darunter. Ohne Bewertung bleibt der heutige Satz.

### 2. Aufgaben

Eine Aufgabe fasst offene Befunde zusammen, die jemand in einem Arbeitsgang erledigt. Der Überblick zeigt die ersten drei, der Reiter «Befunde» alle, umschaltbar auf «Einzeln».

- **Reihenfolge:** höchste Schwere, dann Anzahl dringender Befunde, dann kleinerer Aufwand, dann Anzahl Befunde. «Erfahrungswert fleXunite»
- **Aufwand:** der höchste der enthaltenen Befunde. Ereignisse haben keinen, dort gilt der Aufwand aus der Liste. «Erfahrungswert fleXunite»
- **Schritte:** Mit einem Befund stehen dessen eigene Schritte aus Paket 1 bis 3 da. Mit mehreren stehen die Schritte der Aufgabe da, dazu ein Link zu jedem Befund
- **Akzeptierte Befunde** zählen nicht. Darunter steht «2 bewusst akzeptiert» mit Link
- **Ohne Zuordnung** wird der Befund selbst zur Aufgabe. Nichts geht verloren
- Texte bearbeiten, akzeptieren und auswählen geht wie bisher beim einzelnen Befund

Die Zahl beim Reiter «Befunde» zählt offene Abweichungen ohne akzeptierte.

### 3. Systeme

Tabelle mit Name, Rolle, Betriebssystem, Datum und Anzahl dringender Befunde. Die Zahl führt zu den Befunden dieses Systems. Nicht erreichte Systeme stehen mit Grund da. Befunde zu Active Directory und Entra ID gehören zur Domäne oder zum Mandanten, nicht zu einem System, und zählen hier nicht. Darunter die Karten Programme, Ereignisse, Umgebung und Betrieb.

### 4. «Nicht prüfbar» nach Grund

Jede Regel zählt genau einmal, beim Grund mit den meisten Systemen. Die Karte nennt Systeme, Schritt und aufklappbar die Regeln.

| Grund | Nächster Schritt |
|---|---|
| Entra ID ist nicht gelesen | Sammler im Modus «Entra ID» starten, ZIP importieren |
| Active Directory ist nicht gelesen | Sammler auf dem Verwaltungsserver starten, «Active Directory» wählen, ZIP importieren |
| Kein Worker gelesen | Sammler auf einem Worker starten, ZIP importieren |
| Administratorrechte fehlten | Sammler mit «Als Administrator ausführen» neu starten. Verbirgt eine Richtlinie die Ausschlüsse, bleibt der Punkt offen |
| Zustimmung im Mandanten fehlt | Der Administrator des Kunden stimmt dem genannten Recht zu, danach neu lesen |
| System nicht erreichbar | Name, Netz und Firewall prüfen, danach neu lesen |
| Lesen abgebrochen | Neu lesen |
| Mit älterem Sammler gelesen | Mit dem aktuellen Sammler neu lesen |
| Protokoll reicht zu wenig weit zurück | Später neu lesen |
| Protokoll beginnt mit jedem Neustart neu | Zuerst das Protokoll auf ein dauerhaftes Laufwerk legen. Anleitung und Quelle wie heute beim Ereignis |
| Keine Sicherheitsliste geladen | Liste in den Einstellungen laden |
| **Vielleicht nichts zu tun:** FSLogix nicht installiert | Setzt der Kunde kein FSLogix ein, ist nichts zu tun |
| **Weitere Gründe** | Der ursprüngliche Text, ohne erfundenen Schritt |

FSLogix «nicht installiert» zählt nur dann als «auf keinem Worker installiert», wenn alle gelesenen Worker das melden.

### 5. Verständliche Werte

Name und Wert stehen in Worten, der technische Name, der gelesene Wert und die Regel klappen auf. Einen Wert ohne hinterlegtes Wort zeigt die App unverändert.

Vorschlag (offen): PDF und Word übernehmen dieselben Worte bei «Gelesen» und «Vorgabe», sonst sagen App und Bericht Verschiedenes.

| Regel | Name | Worte |
|---|---|---|
| DEF-001 | Echtzeitschutz | aus, ein |
| DEF-002 | Cloudschutz | 0 aus, 1 ein (Basic), 2 ein (Advanced) |
| DEF-003, 021, 022 | Ausgenommene Ordner | Einträge unverändert |
| DEF-004 | Ausgenommene Dateitypen | Einträge unverändert |
| DEF-005, 023, 024 | Ausgenommene Programme | Einträge unverändert |
| DEF-006 | Zufällige Startzeit geplanter Prüfungen | aus, ein |
| DEF-007 | Manipulationsschutz | aus, ein |
| DEF-008 | Verhaltensüberwachung | umgekehrt: True aus, False ein |
| DEF-009 | Prüfung von Downloads und Anhängen | umgekehrt |
| DEF-010 | Prüfung von Skripten | umgekehrt |
| DEF-011 | Unerwünschte Programme | 0 zugelassen, 1 blockiert, 2 nur überwacht |
| DEF-012 | Netzwerkschutz | 0 aus, 1 blockiert, 2 nur überwacht |
| DEF-013 | Strenge des Cloudschutzes | 0 Standard, 2 hoch, 4 hoch plus, 6 null Toleranz |
| DEF-014 | Senden verdächtiger Dateien | 0 bis 3, Bedeutung beim Bau nachlesen (offen) |
| DEF-015 | Sperre beim ersten Auftreten | umgekehrt |
| DEF-016 | Vor geplanten Prüfungen neue Signaturen suchen | nein, ja |
| DEF-017 | Prozessorlast geplanter Prüfungen | «100 %», 0 ohne Grenze. Soll: höchstens 50 % |
| DEF-018 | Alter der Signaturen | «5 Tage» |
| DEF-019 | Prüfung von Archiven | umgekehrt |
| DEF-020 | Schutz vor verwundbaren Treibern | Werte sind schon Worte |
| DEF-025 | Netzwerkschutz auf Windows Server | wirkt nicht, wirkt |
| DEF-026 | Netzwerkschutz auf Windows Server 2016 und älter | wirkt nicht, wirkt |
| FSL-001, 013 | Format neuer Profilcontainer, Office-Container | VHD, VHDX |
| FSL-002 | Lokales Profil löschen, wenn ein Container gilt | 0 nein, 1 ja |
| FSL-003 | Anmeldedaten im Profil mitnehmen | 0 nein, 1 ja |
| FSL-004, 014 | Versuche nach Verbindungsabbruch | «60 Versuche» |
| FSL-005, 015 | Versuche bei gesperrtem Container | «12 Versuche» |
| FSL-006 | Art des Zugriffs auf den Container | 0 eine Sitzung, 1 nur schreibend, 2 nur lesend, 3 schreibend, sonst lesend |
| FSL-007 | Office-Container | 0 aus, 1 ein |
| FSL-008 | Speicherorte für Profilcontainer | Einträge unverändert |
| FSL-009 | Zugriff auf Container | 0 als Benutzer, 1 als Computerkonto |
| FSL-010 | Suche im Profil mitnehmen | 0 aus, 1 für einen Benutzer, 2 für mehrere Benutzer |
| FSL-011 | Umleitung | 1 alt, 2 aktuell |
| FSL-012 | Sektorgrösse | 0 wie das System, 512 Byte, 4096 Byte |
| VER-001, 002, 003, 006 | Windows-Version | Build bleibt sichtbar, Soll in Worten, zum Beispiel «Windows Server 2019 oder neuer» |
| VER-004 | Aktivierung für gemeinsam genutzte Computer | 0 aus, 1 ein |
| VER-005 | Version der Microsoft 365 Apps | Soll «Version 2606 oder neuer» |

Active Directory und Entra ID haben schon lesbare Namen. Sie wandern unverändert aus der Oberfläche in die Regeln, damit es nur einen Ort gibt.

## Aufgaben und ihre Regeln

Vorschlag, fachlich zu bestätigen (offen). Jede Regel gehört zu genau einer Aufgabe.

| Aufgabe | Regeln | Aufwand ohne Angabe |
|---|---|---|
| Programme aktualisieren («ein Update der Programme») | alle PRG ausser 001, VER-005 | |
| Windows-Updates installieren («das neuste Windows-Update») | PRG-001 | |
| Windows ohne Support ablösen | VER-001, 002, 003, 006 | |
| Aktivierung für gemeinsam genutzte Computer einschalten | VER-004 | |
| Manipulationsschutz einschalten | DEF-007 | |
| Virenschutz ganz einschalten | DEF-001, 008, 009, 010, 019, EVT-043, 143 | klein |
| Ausschlüsse im Virenschutz bereinigen | DEF-003, 004, 005, 021 bis 024 | |
| Defender-Einstellungen anpassen | DEF-002, 011 bis 016, 020, 025, 026 | |
| Geplante Prüfungen entlasten | DEF-006, 017 | |
| Signaturen von Defender aktuell halten | DEF-018, EVT-042, 142 | mittel |
| Blockierte Änderungen am Virenschutz klären | EVT-044, 144 | klein |
| Schadsoftware bereinigen | EVT-040, 041, 045, 140, 141, 145 | mittel |
| Container auf VHDX umstellen | FSL-001, 013 | |
| Zugriff und Anmeldedaten bei FSLogix absichern | FSL-003, 009 | |
| FSLogix-Einstellungen anpassen | FSL-002, 004 bis 008, 010, 011, 012, 014, 015 | |
| Kennwort von krbtgt erneuern | AD-001 | |
| Gruppen mit hohen Rechten aufräumen | AD-003 bis 006 | |
| Delegierung einschränken | AD-007 | |
| Konten im Active Directory absichern | AD-008 bis 013 | |
| Kennwörter aus Gruppenrichtlinien entfernen | AD-014 | |
| Vorgaben der Domäne verschärfen | AD-002, 015 | |
| Anmeldung am Mandanten absichern | ENT-001 bis 005, 015 | |
| Administratoren im Mandanten aufräumen | ENT-006 bis 009 | |
| Rechte von Benutzern und Gästen einschränken | ENT-010 bis 014 | |
| Rechte von Anwendungen prüfen | ENT-016 | |
| Abstürze von Programmen klären | EVT-001, 002, 101, 102 | mittel |
| Add-ins in Outlook prüfen | EVT-003, 004 | klein |
| Probleme mit Profilen klären | EVT-011, 012 | mittel |
| Unerwartete Neustarts klären | EVT-020, 021, 120, 121 | mittel |
| Dienste prüfen | EVT-022, 023, 027, 122, 123, 127 | klein |
| Speicherbedarf prüfen | EVT-024, 124 | mittel |
| Datenträger und Dateisystem prüfen | EVT-025, 026, 125, 126 | mittel |
| Verbindung zur Domäne prüfen | EVT-030, 031, 130, 131 | mittel |
| Registrierung der VDA prüfen | EVT-050, 051 | mittel |

## Quellen

Gelesen am 31.12.2026. Für die Bedeutung der Werte, massgebend ist der Stand der gelesenen Fassung:

- [Set-MpPreference](https://learn.microsoft.com/powershell/module/defender/set-mppreference), 11.12.2026: Cloudschutz, Startzeit, Prozessorlast, Signaturen
- [Policy CSP Defender](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-defender), 23.10.2026: unerwünschte Programme, Netzwerkschutz, Strenge des Cloudschutzes
- [Einstellungen von FSLogix](https://learn.microsoft.com/en-us/fslogix/reference-configuration-settings), 01.09.2026

## Grenzen und offene Punkte

- Offen: «dringend» heisst Schwere «hoch»
- Offen: Zuordnung der Regeln zu Aufgaben und deren Aufwand, Tabelle oben
- Offen: Worte der Werte, Tabelle oben, und ob PDF und Word sie übernehmen
- Offen: Aufbau des Reiters «Bericht», Bild 7
- Offen: FSLogix nicht installiert steht unter «Vielleicht nichts zu tun»
- «Erledigt» heisst: Die Aufgabe deckt den Befund ab. Ob er weg ist, zeigt erst das neue Lesen
- Alte Bewertungen erhalten Fazit, Aufgaben und Gründe sofort, die Worte der Werte erst nach «Neu bewerten»
- Demo: Erfundene Regeln (`DEMO-…`) stehen nicht in der Liste und erscheinen je als eigene Aufgabe
- Gebaut wird erst, wenn Paket 3 (PR 41) in main ist. Ändert es noch etwas an Schritten oder Aufwand, wird der Plan vorher angepasst
