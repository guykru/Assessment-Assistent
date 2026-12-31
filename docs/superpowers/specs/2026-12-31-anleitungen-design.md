# Anleitungen zum Beheben

Stand: 31.12.2026. Von Guy freigegeben (31.12.2026). Plan für Paket 1: `2026-12-31-anleitungen-paket-1.md`.

## Ziel

Guy will jeden Fehler, den die App findet, nach Anleitung beheben können (bestätigt, 31.12.2026). Lesart (offen): Wer die Anleitung befolgt, muss den Weg nicht selbst suchen und sieht am Schluss, ob der Fehler weg ist. Das kann Guy sein oder der Administrator des Kunden neben ihm.

Scheitern würde es, wenn die App etwas «behoben» nennt, das nur abgehakt ist, oder wenn jemand einen falschen Befehl beim Kunden ausführt.

Nicht Teil davon: Befehle selbst ausführen, Änderungen am Sammler, neue Regeln, andere Schweren oder Schwellen, KI, Anleitungen in PDF, Word und Präsentation, Personen zuteilen, Ereignisse ohne geprüfte Regel (dort bleibt der KI-Hinweis).

## Was heute fehlt

| Befunde | Heute | Neu |
|---|---|---|
| 78 Regeln zu Einstellungen, Versionen, Active Directory und Entra ID | 2 bis 4 kurze Schritte, fast immer ein Prüfbefehl | Genauer Weg, erwartetes Ergebnis, Rückweg |
| 44 Regeln zu Ereignissen | Ein Satz, Schritte nur bei bekannten Codes | Prüfungen, die zur Ursache führen |
| Programme mit bekannten Lücken | Schritte der gemeinsamen Aufgabe | Eine Anleitung für alle Programme mit Version und Prüfung |

## Varianten

| Frage | Variante | Vorteil | Nachteil | Entscheid |
|---|---|---|---|---|
| Umfang | Geführt, mit Kontrolle | Zeigt, ob der Fehler weg ist | Grösster Aufwand | gewählt (Guy, 31.12.2026) |
| | Nur ausführlichere Schritte | Kleiner Umbau | Kein Vergleich von vorher und nachher | verworfen |
| | Nur Ereignisse ergänzen | Schnell | Einstellungen bleiben knapp | verworfen |
| Wo stehen die Anleitungen? | Eigener Ordner `anleitungen/`, eine Datei je Anleitung | Gilt sofort für alte Bewertungen, eine Datei für Worker und Server | Ein Test muss prüfen, dass jede Regel eine hat | vorgeschlagen |
| | In jeder Regel | Alles an einem Ort | Jede Textkorrektur macht alle Bewertungen «veraltet», Regeln für Server doppelt | verworfen |

## Was der Berater neu sieht

Bilder in `docs/mockups/app/`: `anleitung-1-einstellung.png`, `anleitung-2-ereignis.png`, `anleitung-3-kontrolle.png`. Alle Daten erfunden.

### Die Anleitung im Befund

Sie ersetzt «Nächste Schritte», «Risiko der Änderung» und «Danach prüfen». Die Auswertung der App bleibt und klappt zu, sobald ein Schritt abgehakt ist.

| Teil | Inhalt |
|---|---|
| Vorbereiten, bei Ereignissen «Ursache finden» | Was vorher zu klären ist. Bei Ereignissen Prüfungen, die schnellste zuerst |
| Beheben | Der Weg zur Änderung, dazu das Risiko |
| Prüfen | Befehl und erwartetes Ergebnis, auf einem betroffenen System, danach auf den übrigen |
| Kontrolle | Mit dem Sammler neu lesen und ZIP importieren |
| Rückgängig machen | Der Rückweg. Gibt es keinen, steht das vor dem Schritt |
| Hilft nichts davon? | Nur bei Ereignissen: Angaben zum Kopieren für den Hersteller |

- **Weg nach Herkunft:** Bei Defender und FSLogix gibt es «Gruppenrichtlinie», «Intune» und «Image oder lokal», soweit der Hersteller den Weg nennt. Die App wählt vor, was sie gelesen hat. Ist die Herkunft offen oder verschieden, wählt sie nichts vor und sagt warum.
- **Bekannte Ursache zuerst:** Kennt die App den Fehlercode, ein auffälliges Add-in oder einen gemeinsamen Befund, stehen diese Schritte wie heute zuoberst. Die allgemeinen Prüfungen folgen danach.
- **Verzweigung:** Jede Prüfung sagt, was bei welchem Ergebnis folgt. Ein Klick springt zum passenden Schritt.
- **Offene Ursache:** Die App verspricht keine Lösung. Endet die Anleitung ohne Ergebnis, folgt «Hilft nichts davon?».
- **Aufgaben mit mehreren Befunden:** Sie behalten ihre Übersicht und zeigen je Befund den Fortschritt und den Link zur Anleitung.

### Befehle

- Die App führt nichts aus. Jeder Befehl hat «Kopieren» und die Angabe «liest nur» oder «ändert».
- Ein Befehl, der ändert, braucht Risiko und Rückweg. Ohne beides lädt die App die Anleitung nicht.
- Werte aus dem ZIP, zum Beispiel Pfade, setzt die App nur in einfache Anführungszeichen für PowerShell und mit Schutz vor Sonderzeichen ein. Enthält ein Wert Anführungszeichen, Zeilenumbrüche oder Steuerzeichen, steht im Befehl ein Platzhalter und der Wert daneben.
- Fehlende Angaben wie der Name eines Controllers gibt der Berater in ein Feld ein. Dieselbe Prüfung gilt. Die App speichert die Eingabe nicht.

### Abhaken

- Schritte lassen sich in beliebiger Reihenfolge abhaken und wieder lösen. Der Stand bleibt in der Akte, auch nach neuem Import und beim Weitergeben.
- Die Liste zeigt «nicht begonnen», «2 von 6 Schritten», «Kontrolle offen» oder das Ergebnis der Kontrolle.
- «Kontrolle offen» heisst: Alle Schritte zum Beheben und Prüfen sind abgehakt. Bei Ereignissen genügen ein Schritt zum Beheben und dessen Prüfung, weil nur eine Ursache zutrifft.
- «Von vorne beginnen» löst alle Häkchen und merkt sich den heutigen Stand neu.
- Abgeschlossene Akten zeigen den Stand, ändern lässt er sich erst nach dem Öffnen.

### Kontrolle nach dem neuen Lesen

Reine Logik ohne KI. Beim ersten Häkchen merkt sich die App je betroffenem System den Wert und den Tag. Ein Häkchen allein ergibt nie «behoben». Ohne Häkchen bei «Beheben» gibt es keine Kontrolle. Weicht ein weiteres System neu ab, besteht der Befund noch, und die App nennt es als neu dazugekommen.

**Einstellungen, Versionen, Konten und Programme:**

| Ergebnis | Bedingung |
|---|---|
| behoben | Jedes betroffene System ist nach dem letzten Schritt zum Beheben neu gelesen und erfüllt die Regel |
| besteht noch | Mindestens ein neu gelesenes System weicht noch ab. Die App nennt es |
| nicht neu gelesen | Ein betroffenes System fehlt im neuen Lesen |
| nicht prüfbar | Der Wert liess sich diesmal nicht lesen |

**Ereignisse:** Massgebend ist der Zeitpunkt des letzten Schritts zum Beheben.

| Ergebnis | Bedingung |
|---|---|
| nicht mehr aufgetreten | Seither kein solches Ereignis, und seither sind genug Tage gelesen. Es gilt die Mindestdauer aus den Einstellungen (Erfahrungswert fleXunite) |
| tritt weiter auf | Danach kam mindestens ein Ereignis vor, mit Anzahl und System |
| zu früh für eine Aussage | Seither sind zu wenige Tage gelesen |

- Alte Ereignisse liegen nach dem Beheben noch im gelesenen Zeitraum. Der Befund bleibt dann «abweichend», mit dem Zusatz «seit 28.12.2026 nicht mehr aufgetreten». Regeln und Zahlen ändern sich nicht.
- Kommt ein behobener Fehler zurück, heisst er «wieder aufgetreten».
- Behobene Befunde stehen zugeklappt unter der Liste. Der Überblick nennt ihre Anzahl.
- Hat sich die Regel inzwischen geändert, steht das beim Vergleich.

## Was die Akte neu speichert

| Angabe | Warum |
|---|---|
| Beginn und erledigte Schritte mit Zeitpunkt | Fortschritt und Kontrolle |
| Gewählter Weg | Damit er beim nächsten Öffnen stimmt |
| Je betroffenem System der frühere Wert, sein Tag und der Import, aus dem er stammt | Vergleich. Frühere Bewertungen löscht die App heute, das bleibt so |

- Bei Konten merkt sich die App nur die Anzahl, keine Namen.
- Entfernt der Berater einen Import von Hand, löscht die App auch die daraus gemerkten Werte. Ersetzt ein neues ZIP die Daten, bleiben sie.
- Kunde löschen löscht alles. Beim Weitergeben geht der Stand mit und wird geprüft wie die übrigen Tabellen.
- Neuer Schemastand der Datenbank. Ältere App-Versionen können neuere Akten nicht öffnen, wie bisher.

## Inhalt der Anleitungen

- Jede Anleitung nennt mindestens eine öffentliche Herstellerquelle mit «Stand der Quelle». Befehle und Pfade sind dort nachgelesen. Reihenfolge und Aufwand sind ein «Erfahrungswert fleXunite» und so bezeichnet.
- Nennt der Hersteller einen Weg nicht, fehlt er in der Anleitung. Die App erfindet keinen.
- Die von Guy bestätigten Schritte bleiben die Grundlage. Mit der neuen Anleitung fallen die alten Felder in der Regel weg.
- Ein Test verlangt zu jeder Regel genau eine Anleitung. Bis alle Pakete gebaut sind, führt eine kurze Liste die fehlenden Regeln. Dort zeigt die App die heutigen Schritte.
- Guy bestätigt die Texte je Paket vor dem Merge.

## Pakete

Je Paket ein Pull Request, von Guy übernommen.

| Paket | Inhalt | Anleitungen |
|---|---|---|
| 1 | Anleitung im Befund, Befehle, Abhaken. Texte zu allen Ereignissen | 25, sie gelten für die 44 Regeln zu Workern und Servern |
| 2 | Kontrolle mit Vorher und Nachher, behobene Befunde | keine |
| 3 | Defender, FSLogix, Versionen | 47 |
| 4 | Active Directory, Entra ID, Programme | 31 und eine gemeinsame für Programme |

Paket 1 beginnt nach dem Merge von PR 46 und des Reiters «KI», sie ändern dieselben Dateien.

## Entscheide, die ich getroffen habe

Mit der Freigabe gelten sie als bestätigt:

1. Anleitungen liegen in einem eigenen Ordner, nicht in den Regeln
2. Abgehakt ist nicht behoben. Das entscheidet erst das neue Lesen
3. Ereignisse bleiben «abweichend», solange alte im gelesenen Zeitraum liegen
4. Die App zeigt auch Befehle, die ändern, gekennzeichnet und mit Rückweg. Bisher zeigt sie als Prüfbefehl nur lesende
5. Von Konten merkt sich die App nur die Anzahl
6. Anleitungen erscheinen nicht in den Berichten

## Offene Punkte

- Ob die Anleitungen am echten System stimmen, zeigt erst ein Test. `docs/ABNAHME.md` bekommt dafür je Paket einen Punkt mit drei Anleitungen
- Nicht jeder Weg über Intune ist beim Hersteller beschrieben. Welche fehlen, zeigt sich beim Schreiben
