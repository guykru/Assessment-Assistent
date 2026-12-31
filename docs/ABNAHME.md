# Abnahme der ersten Version

Eine Version erscheint erst, wenn beide Listen erledigt sind und Guy sie freigibt. Stand: 29.12.2026, noch nichts abgenommen. Beim Abhaken das Datum eintragen. Keine Kundennamen und keine Inhalte aus Kundendaten in diese Datei.

## Fertig ist die erste Version, wenn (Konzept, Abschnitt 13)

| | Punkt | So wird geprüft | Wer | Datum |
|---|---|---|---|---|
| [ ] | Der Sammler läuft auf den Testsystemen in allen Modi und ändert nachweislich nichts | Schriftliche Erlaubnis einholen, sie nennt auch die Kontonamen. Zuerst ein einzelnes System, dann mehrere Worker, Verwaltungsserver, Entra ID. Vorher und nachher vergleichen: Dienste, geplante Aufgaben, installierte Module und Programme. Neu sind nur das ZIP und der Testbericht im Ordner des Sammlers. Im Modus «Entra ID» bleibt zusätzlich die Zustimmung im Mandanten, bis der Kunde sie entfernt (Anleitung in `sammler/LIESMICH.txt`). In die Entwicklung kommt nur der Testbericht zurück | Guy | |
| [ ] | Zentrales Lesen an einer echten Domäne ändert auf den Zielen nichts | Vom Verwaltungsserver aus zuerst ein einzelnes System lesen, dann mehrere. Vorher und nachher auf den Zielen vergleichen: Dienste, geplante Aufgaben, Programme und die Ordner unter `C:\Users`. Vorgeschlagene Systeme mit der Umgebung vergleichen, persönliche Arbeitsplätze stehen nirgends mit Namen. Bisher nur bei GitHub gegen denselben Windows Server geprüft | Guy | |
| [ ] | Jede Regel hat eine Quelle und ist fachlich geprüft | Quelle und Stand der Quelle prüft der automatische Test. Fachlich: Seite «Regeln» in der App durchgehen, sie zeigt alle 122 Regeln mit Begründung, Vorgabe und Quelle. Bestätigt sind die Regeln zu Defender, FSLogix und Versionen, ausser den am 28.12.2026 geänderten FSL-004, FSL-005 und VER-001. Offen sind sie, die neue Regel ENT-016 und der Wortlaut von 44 Regeln zu Ereignissen, 15 zu Active Directory und 15 zu Entra ID. Dass DEF-001 bis 005, DEF-007 bis 020 und VER-001 auch für gewöhnliche Server gelten, hat Guy am 29.12.2026 bestätigt | Guy | |
| [ ] | Ein Durchlauf vom ZIP bis zum Bericht gelingt ohne Handarbeit an Dateien | Mit erfundenen Daten geprüft durch `tests/ui/durchlauf.js`. Abnahme mit den ZIP-Dateien der Testsysteme: importieren, Befunde wählen, präsentieren, beide Berichte erstellen | Guy | |
| [ ] | Alle Befunde aus dem Test sind von Hand bestätigt | Jeden Befund auf dem Testsystem nachsehen: gelesener Wert, Vorgabe, betroffene Systeme. Auch einige Regeln mit «erfüllt» und «nicht prüfbar» stichprobenweise | Guy | |
| [ ] | Eine Kundenakte lässt sich vollständig löschen | Kunde löschen, danach den Ordner mit den Akten nach dem Namen durchsuchen. Mit erfundenen Daten prüft es der automatische Test. Ausgegebene `.akte`-Dateien und Berichte bei den Downloads löscht die App nicht | Guy | |
| [ ] | Eine Akte lässt sich ausgeben und auf einem zweiten Gerät einlesen | «Akte weitergeben» auf dem ersten Gerät, «ZIP importieren» auf dem zweiten. Befunde, eigene Texte und Auswahl vergleichen. Mit erfundenen Daten geprüft durch `tests/container.sh` in einem zweiten, leeren Datenordner | Guy und eine zweite Person | |

## Vor der Auslieferung

| | Punkt | So wird geprüft | Wer | Datum |
|---|---|---|---|---|
| [x] | GitHub baut wieder | Seit das Repository öffentlich ist, laufen Tests und Pakete | GitHub | 28.12.2026 |
| [ ] | Sammler unter Windows PowerShell 5.1 | Der Ablauf bei GitHub startet `tests/sammler-windows.ps1`. Er liest dort einen echten Windows Server, die App liest das ZIP, das Fenster lässt sich aufbauen | GitHub | |
| [ ] | Kunde signiert den Sammler selbst | Nach `sammler/SIGNIEREN.txt` auf einem Testsystem mit der Vorgabe «AllSigned» signieren und starten | Guy | |
| [ ] | Sammler im Constrained Language Mode | Auf einem Testsystem mit AppLocker oder WDAC starten. Erwartet: Textmodus statt Fenster, ZIP mit Inhalt. Bisher nur nachgestellt geprüft | Guy | |
| [ ] | Zentrales Lesen lässt keine Datei zurück | Auf einem Testsystem den Inhalt von `C:\Users\Default\AppData\Local\Microsoft\Windows\PowerShell` vor und nach dem Lesen mit Sammler 1.11 vergleichen. Bei GitHub prüft es `tests/sammler-windows.ps1` | Guy | |
| [ ] | Persönliche Arbeitsplätze auf Windows Server | Falls vorhanden, einen solchen Arbeitsplatz im Netz haben. Er steht im Fenster und im ZIP nirgends mit Namen | Guy | |
| [ ] | Worker ohne dauerhafte Festplatte | Einen Worker lesen, der in den letzten Tagen neu gestartet ist. Unter «Ereignisse» steht «seit letztem Start» und ein kurzer Zeitraum. Ereignisse aus der Zeit vor dem Start zählen nicht mit und stehen einzeln darunter | Guy | |
| [ ] | Anmeldedauer an einem echten Worker | Einen Worker mit Anmeldungen lesen. Unter «Betrieb» steht eine glaubhafte Dauer mit Erweiterungen, nicht «unter 1 s» ohne Erweiterungen wie im ersten Lauf auf einem Verwaltungsserver | Guy | |
| [ ] | Ereignisse von gewöhnlichen Servern | Mit Sammler ab 1.10 einen Dateiserver, einen Druckserver und einen Domänencontroller lesen und messen, wie lange es dauert. Die Befunde «… auf Servern» nennen nur Server, unter «Ereignisse» stehen sie in einem eigenen Abschnitt. Nirgends steht ein Benutzername, Pfad oder Dateiname | Guy | |
| [ ] | Sammler 1.9 am echten System | Titelleiste und Taskleiste zeigen das grüne X. Auf einem Verwaltungsserver erscheint im Modus «Citrix-Worker» der Hinweis. Einmal mit und einmal ohne Häkchen «Dieser Server» lesen, beide ZIP importieren | Guy | |
| [ ] | Einzelheiten der übrigen Ereignisse im echten ZIP | Einen Worker mit Sammler 1.9 lesen. Bei «Unerwarteter Neustart» steht, wie es dazu kam, bei «Dienst startet nicht» ein Fehlercode, bei Funden von Defender Name und Ergebnis. Nirgends steht ein Benutzer, Konto oder Pfad. Offen sind die Angaben zu Speicher (2004) und Datenträger (153) | Guy | |
| [ ] | Herkunft der Werte am echten System | Mit Sammler 1.12 einen Worker mit verwaltetem Defender und einen Verwaltungsserver lesen. Der Befund nennt Richtlinie, Intune oder lokal, wie es `gpresult /h` auf dem Worker zeigt. Im ZIP des Verwaltungsservers steht «gpo» nicht als «teilweise», nur weil eine Richtlinie nichts zu Defender setzt. Ein paar Prüfbefehle aus den Befunden ausführen: Sie lesen nur und zeigen den Wert | Guy | |
| [ ] | Muster und Gruppenrichtlinien am echten System | Mit Sammler 1.13 einen Worker lesen, auf dem eine Einstellung aus einer Richtlinie nicht ankommt (Ereignis 4098), und die Dauer mit Sammler 1.12 vergleichen. Der Befund nennt Bereich, Richtlinie und Code, im ZIP steht kein Name der Einstellung und kein Benutzer. Nachsehen, ob Windows den angemeldeten Benutzer oder nur «System» nennt. Zeitpunkte im Zeitstrahl mit dem Protokoll «GroupPolicy/Operational», Ereignis 4006, vergleichen | Guy | |
| [ ] | Outlook-Add-ins im echten ZIP | Mit Sammler 1.11 einen Worker mit deutschem Office lesen, auf dem Outlook läuft. Zu den Add-ins stehen Datei und Ladezeit da. Der deutsche Wortlaut ist bisher nur nachgestellt. Offen ist der Wortlaut von Ereignis 59, wenn Outlook ein Add-in wegen eines Absturzes abschaltet, auch auf deutschem Windows. Steht im Befund «Ob wegen eines Absturzes, ist nicht erkennbar», den Wortlaut ohne Namen melden | Guy | |
| [x] | Erste echte Sicherheitsliste | Nach dem Merge den Ablauf «Sicherheitsliste» bei GitHub von Hand starten. Danach in der App unter Einstellungen «Neue Liste laden». Sie nennt Datum und Umfang, die Akten bleiben unverändert bis «Neu bewerten» | Claude oder Guy | 30.12.2026 |
| [ ] | Namen der Programme an einem echten System | ZIP «Worker» und «Server» vom Testsystem importieren, Seite «Programme» öffnen. Jedes installierte Produkt der Liste ist erkannt, keines steht unter «Nicht geprüft», besonders Citrix VDA, Citrix Workspace App und Microsoft 365 Apps. Die Muster stammen bisher aus Unterlagen, nicht von einem echten System | Guy | |
| [ ] | Drei Befunde zu Programmen von Hand bestätigen | Installierte Version auf dem System nachsehen, behobene Version auf der Seite des Herstellers. Davon mindestens einer zu Citrix oder Microsoft 365 Apps | Guy | |
| [ ] | Pflege der Einträge von Hand | Entscheiden, wer Meldungen von Citrix, Microsoft 365 Apps, Java, 7-Zip, PuTTY und VLC nachträgt (`listen/LIESMICH.md`) | Guy | |
| [ ] | Signierschlüssel | Nach [UPDATES.md](UPDATES.md) erstellen und in der Umgebung `release` ablegen. Ohne ihn sind Updates abgeschaltet | Guy | |
| [ ] | Schutz bei GitHub | Nach [UPDATES.md](UPDATES.md): Umgebung `release` mit Freigabe und Regel für Tags, Schutz für `main` und Tags | Guy | |
| [ ] | Pakete für Windows, Mac und Docker | Label `pakete` am Pull Request setzen oder den Ablauf «Pakete» von Hand starten | Guy oder Claude | |
| [ ] | Installation auf Windows | MSI ohne Administratorrechte installieren, App über das Startmenü öffnen, beenden, entfernen. Die Akten bleiben | Guy | |
| [ ] | Installation auf dem Mac | ZIP öffnen, App nach «Programme» ziehen, Warnung bestätigen, öffnen, beenden | Guy | |
| [ ] | Mac ohne temporären Ordner | Befehl aus [UPDATES.md](UPDATES.md) ausführen, App neu öffnen. Unter «Einstellungen», «Updates» steht der Hinweis zum temporären Ordner nicht mehr | Guy | |
| [ ] | Zweiter Benutzer am selben Gerät | Mit einem zweiten Konto anmelden, während die App läuft, und `http://127.0.0.1:5090` öffnen. Es erscheint die Frage nach dem Zugangscode, keine Akte. Über das Symbol der App erscheint stattdessen der Hinweis auf den anderen Benutzer | Guy | |
| [ ] | Update von einer Version zur nächsten | Mit zwei freigegebenen Versionen: «Nach Updates suchen», «Jetzt aktualisieren», die Akten sind noch da | Guy | |
| [ ] | Berichte in Microsoft Word | «Eine Seite» und «Voller Bericht» öffnen, Umbrüche und Wasserzeichen der Demo ansehen. Bisher nur mit LibreOffice und dem Prüfer von Open XML geprüft | Guy | |
| [ ] | Präsentation am Beamer und in Teams | Nur das Fenster der Präsentation teilen | Guy | |
| [ ] | Erster echter KI-Hinweis | Schlüssel von Anthropic eintragen, ein Ereignis aus erfundenen Daten übertragen | Guy | |
| [ ] | Urheberhinweis und Nutzungsrecht | Wortlaut festlegen. Er kommt in Skript, App und Bericht. Das Schriftstück unterschreiben beide Seiten | Guy | |
| [ ] | Unabhängige Prüfung | Fünfte Prüfung der ganzen App am 28.12.2026: 37 Funde, 3 hoch, 13 mittel, 21 tief, alle in PR 34 behoben. Offen: ob Guy die Behebung nachprüfen lässt | Guy startet | |

Der erste Lauf beim Kunden braucht das Zertifikat nicht, solange dort unsignierte Skripte erlaubt sind oder der Kunde selbst signiert. Die Markenabklärung zum Namen ist erst vor einem Marktauftritt nötig.
