# Sammler um fünf Ideen erweitern: Konzept

Stand: 31.12.2026 · Status: **von Guy freigegeben am 31.12.2026**, Bau mit Opus 5.6 · Ergänzt `2026-12-26-assessment-assistent-design.md`, `2026-12-29-zentrales-scannen-design.md` und `2026-12-31-anleitungen-design.md`

«bestätigt» = Guy hat entschieden. «Annahme» = gilt mit der Freigabe. «offen» = noch zu klären.

## 1. Ziel

Guy will den Sammler verbessern und ihn «immer mit der App abgleichen» (bestätigt, 31.12.2026). Alle fünf Ideen werden ausgearbeitet (bestätigt, 31.12.2026).

Lesart (Annahme): Der Sammler liest nur, was die App auswertet oder anzeigt. Jede neue Angabe hat deshalb in diesem Konzept einen Platz in der App.

**Scheitern wäre:** Eine Kontrolle löscht Daten aus der Akte, ein Momentwert erscheint als bewiesene Ursache, oder der Sammler verbindet sich mit dem Internet.

**Nicht Teil davon:** Verlauf und Dauerüberwachung, Leistungsmessung, Netzwerkscan, Änderungen an Systemen, KI. Neue Angaben gehen nicht an die KI-Analyse.

## 2. Heutiger Stand, im Code geprüft

Geprüft an `main` (Sammler 1.14, Commit des Merge von PR 46).

| Befund im Code | Folge |
|---|---|
| Freier Platz der Systeme, Neustart, Uhrzeit, Auslagerungsdatei und Verbindungstests fehlen im Sammler | Bestätigt, Ideen 1 und 4 sind neu |
| Die Auslastung des Arbeitsspeichers je Worker liest der Sammler schon aus Citrix, wenn ein Delivery Controller angegeben ist | Idee 1 liest dazu nur Grösse und Auslagerungsdatei |
| Ein neues ZIP ersetzt ein System ganz, nicht nur die gelesenen Bereiche (`Importe.cs`) | Eine gezielte Kontrolle würde heute alle übrigen Daten des Systems löschen. Der Import muss zuerst Bereiche einzeln ersetzen |
| Die App liest von Gruppenrichtlinien nur Namen und gesetzte Werte zu Defender und FSLogix (`Herkunft.cs`). Der Sammler erzeugt aber von jeder Richtlinie einen vollen Bericht und legt ihn ins ZIP | Diese Arbeit und diese Daten braucht niemand. Hier liegt der grösste Hebel für Idee 5 |
| Welche Richtlinie wirklich wirkt, lässt die App offen | Der Worker kann es selbst sagen |
| Antwortet ein System nicht, gibt es nur einen Grund für «ausgeschaltet» und «Firewall» | Idee 3 trennt sie |

## 3. Idee 1: Zustand der Systeme

Bilder: `docs/mockups/app/zustand-1-befund.png`, `zustand-2-hinweis-bei-absturz.png`

Neuer Bereich `zustand`, für Worker und Server:

| Angabe | Woher | In der App |
|---|---|---|
| Lokale Laufwerke: Buchstabe, Grösse, frei | `Win32_LogicalDisk`, nur feste Laufwerke | SYS-001, SYS-002, Hinweis bei Abstürzen |
| Neustart ausstehend, wegen Updates oder Windows-Komponenten | Registry von Windows | SYS-003 |
| Abweichung der Uhr zum Domänencontroller, in Sekunden | Vergleich, siehe unten | SYS-004 |
| Auslagerungsdatei: Grösse, höchste Belegung seit dem Start | `Win32_PageFileUsage` | SYS-005, Hinweis bei Abstürzen und bei «Virtueller Speicher wird knapp» |
| Arbeitsspeicher: Grösse | `Win32_OperatingSystem` | Vergleich der Worker unter «Unterschiede», Hinweis bei «Virtueller Speicher wird knapp» |

- **Uhr:** Der Verwaltungsserver vergleicht seine Uhr mit dem Domänencontroller und die Uhr jedes Systems mit der eigenen. Direkt auf einem Worker gestartet, fragt der Sammler den Domänencontroller selbst.
- **Moment, kein Verlauf:** Die App nennt immer den Zeitpunkt des Lesens. Der Hinweis bei Abstürzen heisst «möglicherweise beteiligt, nicht bewiesen» und erscheint nur, wenn das betroffene System auffällig ist. Er nennt, wie es auf Systemen ohne den Absturz aussieht.
- **Worker aus einem Abbild:** Ein ausstehender Neustart steckt dort oft im Abbild. Die Anleitung nennt beide Wege.
- **Freier Arbeitsspeicher** im Moment des Lesens sagt wenig und wird deshalb nicht gelesen.

## 4. Idee 2: Gezielte Kontrolle

Bilder: `docs/mockups/app/kontrolle-auftrag.png`, `docs/mockups/sammler-gui/14-kontrolle.png`

1. Die App sammelt alle Befunde mit «Kontrolle offen» und bestimmt Systeme und Bereiche. Dazu gehören auch die Bereiche, von denen eine Regel abhängt, zum Beispiel die Version von Windows.
2. «Sammler mit Auftrag herunterladen» legt die Datei `kontrolle.json` neben das Skript. «Nur Auftrag» gibt sie einzeln, zum Beispiel wenn der Kunde den Sammler selbst signiert hat.
3. Der Sammler findet die Datei, zeigt den Auftrag und wartet wie immer auf «Ich habe die Liste geprüft». Der Auftrag lässt sich verwerfen.
4. Die App ersetzt beim Import nur die gelesenen Bereiche. Alles andere bleibt. Die Ergebnisse «behoben» und «besteht noch» kommen aus Paket 2 der Anleitungen.

| Punkt | Festlegung (Annahme) |
|---|---|
| Inhalt des Auftrags | Format, Tag, Modus, Systeme, Bereiche, Tage. Kein Kundenname |
| Schutz | Der Sammler nimmt nur bekannte Bereiche und gültige Namen an und führt nichts aus der Datei aus. Alles andere lehnt er ab. Die Prüfung gegen Namen im Internet gilt weiter |
| Modus | Ein Auftrag je Modus. Sind Befunde zu Entra ID dabei, gibt es dafür einen zweiten |
| Ereignisse | Gelesen werden mindestens so viele Tage wie beim ersten Mal, höchstens 30. Sonst wären andere Befunde danach «nicht prüfbar» |
| Datum | Jeder Bereich behält den Tag, an dem er gelesen wurde. Der Befund zeigt ihn |
| ZIP | Format 4. Eine ältere App lehnt es ab, statt Daten zu löschen |
| Falscher Kunde | Kennt die Akte ein System aus dem Auftrag nicht, lehnt sie das ZIP ab |
| Lässt sich ein Bereich diesmal nicht lesen | Der alte Wert bleibt stehen, die Kontrolle meldet «nicht prüfbar» |

## 5. Idee 3: Vorab-Prüfung

Bilder: `docs/mockups/sammler-gui/13-vorab-pruefung.png`, `docs/mockups/app/nicht-pruefbar-genauer.png`

«Vorab prüfen» ist freiwillig und steht neben «Lesen starten», im Textmodus als Schalter. Geprüft wird:

| Ziel | Prüfung |
|---|---|
| Server und Worker | Name, Port 5985, Anmeldung, Administratorrechte, Sprachmodus von PowerShell |
| Delivery Controller | Erreichbar, Rolle reicht |
| Freigabe der Container | Erreichbar, Leserecht auf die erste Ebene |
| Active Directory | Antwortet |
| Gruppenrichtlinien, wenn gewählt | Modul vorhanden |

- Sie liest keine Einstellungen aus und schreibt kein ZIP. Auf jedem System entsteht ein Eintrag wie bei jeder Anmeldung. Das Fenster sagt es vorher.
- 8 Systeme gleichzeitig, höchstens 30 Sekunden pro System (Annahme).
- **In der App:** Aus «System war nicht erreichbar» werden drei Gründe: «WinRM antwortet nicht» (System läuft, Port ist zu), «System antwortet gar nicht» und «Anmeldung nicht möglich». Der Sammler schreibt den genaueren Grund auch ohne Vorab-Prüfung. Alte ZIP zeigen weiter den bisherigen Text.

## 6. Idee 4: Verbindungen aus Sicht des Workers

Bild: `docs/mockups/app/verbindungen.png`

Neuer Bereich `verbindung`, nur für Worker:

| Ziel | Woher der Name | Ports |
|---|---|---|
| Delivery Controller | `ListOfDDCs` in der Registry, auch aus Richtlinien | 80 oder der eingestellte Port |
| Domänencontroller, den Windows gerade nutzt, und sein Standort | `Win32_NTDomain` | 88 und 389, dazu 3268, wenn er globaler Katalog ist |
| Profilfreigabe | `VHDLocations` und `CCDLocations` von FSLogix | 445 |

- **Messung:** Drei Verbindungen je Ziel und Port, je höchstens 3 Sekunden. Es gilt der mittlere Wert. Es werden keine Daten gesendet.
- **Umfang:** Höchstens 10 Ziele pro Worker und 8 Worker gleichzeitig. Das ist im Netz kaum spürbar, kann aber einem Überwachungssystem auffallen. Das Fenster sagt es vor dem Start.
- **Nur im Netz des Kunden:** Zeigt ein Name nicht nur auf private Adressen, verbindet der Sammler nicht und nennt den Grund. Das betrifft zum Beispiel Azure Files ohne privaten Endpunkt.
- **Grenze:** Geprüft wird, ob der Port offen ist, nicht ob die Rechte auf der Freigabe reichen. Beim zentralen Lesen kann sich der Worker dort nicht mit dem Konto des Kunden anmelden.
- **In der App:** Eine Tabelle je Worker unter «Systeme». Sie zeigt, wer aus der Reihe fällt. Befunde zur Registrierung des VDA verweisen darauf.

## 7. Idee 5: Schneller lesen

Bild: `docs/mockups/app/herkunft-wirksame-richtlinie.png`

Im ersten echten Lauf brauchten die Gruppenrichtlinien 18 von 28 Minuten. Heute liest sie der Sammler nur auf Wunsch.

| Variante | Vorteil | Nachteil | Vorschlag |
|---|---|---|---|
| **A. Nur Richtlinien genauer lesen, die etwas zur Registry enthalten, ohne vollen Bericht** | Liest nur, was die App braucht. Weniger Daten im ZIP | Zugriff auf die Ordner in SYSVOL nötig, wie heute schon | **Empfohlen** |
| B. Nur Richtlinien, die mit den gewählten Systemen verknüpft sind | Noch weniger Richtlinien | Verknüpfungen, Filter und Vererbung nachzubauen ist fehleranfällig. Eine falsch ausgelassene Richtlinie fällt nicht auf | verworfen |
| C. Mehrere Berichte gleichzeitig | Kleiner Umbau | Mehr Last auf dem Domänencontroller, gleiche unnötige Daten | verworfen |

- **Was der Sammler tut:** Er sieht in SYSVOL nach, welche Richtlinie eine `Registry.pol` oder `Registry.xml` hat. Nur diese fragt er nach Werten zu Defender und FSLogix. `Get-GPOReport` fällt weg, damit auch die vollen Berichte im ZIP.
- **Was wirkt:** Jeder Worker und Server nennt die Richtlinien, die Windows dort angewendet hat (`RSOP_GPO`, nur Computer). Die App zeigt dann «wirkt auf CTX-W001, CTX-W002» statt nur möglicher Namen. So kommt die Idee «nur jene der ausgewählten Systeme» ohne die Nachteile von Variante B in die App.
- **Lücken:** Ein Ordner ohne Leserecht gilt als «nicht gelesen», nie als leer.
- **Dauer:** Wie viel es bringt, ist **offen**, bis es am echten System gemessen ist. Bis dahin bleibt das Häkchen aus.

## 8. Neue Regeln

Das bestehende Regelwerk bearbeitet Guys Auftrag «Regelwerk optimieren und erweitern» (31.12.2026) separat. Hier stehen nur Regeln zu den neuen Daten, die Kürzel SYS und VRB sind dafür reserviert.

Elf Regeln, Texte und Quellen bestätigt Guy je Paket vor dem Merge. Jede erhält eine Anleitung und einen Platz in den Aufgaben.

| Regel | Abweichend, wenn | Schwere | Grenzwert |
|---|---|---|---|
| SYS-001 Laufwerk C ist fast voll (Worker, Server) | unter 10 % frei | mittel | Microsoft empfiehlt 10 bis 15 % |
| SYS-002 Anderes Laufwerk eines Workers ist fast voll | unter 10 % frei | mittel | Erfahrungswert fleXunite |
| SYS-003 Neustart steht aus (Worker, Server) | ja | mittel | keiner |
| SYS-004 Uhrzeit weicht ab (Worker, Server) | über 60 Sekunden | hoch | Erfahrungswert fleXunite. Kerberos erlaubt laut Microsoft 5 Minuten |
| SYS-005 Auslagerungsdatei war fast voll (Worker, Server) | über 90 % seit dem Start | mittel | Microsoft nennt 90 % |
| VRB-001 Worker erreicht keinen Delivery Controller | alle nicht erreichbar | hoch | keiner |
| VRB-002 Worker erreicht einen Delivery Controller nicht | mindestens einer, nicht alle | mittel | keiner |
| VRB-003 Worker erreicht den Domänencontroller nicht | ein nötiger Port zu | hoch | keiner |
| VRB-004 Worker erreicht die Profilfreigabe nicht | Port 445 zu | hoch | keiner |
| VRB-005 Profilfreigabe antwortet langsam | ab 5 ms | mittel | Erfahrungswert fleXunite. Microsoft nennt keine Zahl |
| VRB-006 Domänencontroller an einem anderen Standort | Standorte verschieden | tief | keiner |

SYS-004 schlägt absichtlich früh an: Bei mehr als 5 Minuten scheitert die Anmeldung mit Kerberos, dann lässt sich das System zentral vielleicht gar nicht mehr lesen.

### Quellen

| Seite | Wofür | Stand der Quelle |
|---|---|---|
| [Fehlersuche bei Stoppcodes](https://learn.microsoft.com/en-us/troubleshoot/windows-client/performance/stop-code-error-troubleshooting) | SYS-001, 10 bis 15 % frei | 29.12.2026 |
| [Ausstehender Neustart](https://learn.microsoft.com/en-us/powershell/dsc/reference/resources/microsoft/windows/rebootpending/?view=dsc-3.0) | SYS-003, Gründe für einen Neustart | 24.12.2026 |
| [Toleranz der Uhrzeit bei Kerberos](https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-10/security/threat-protection/security-policy-settings/maximum-tolerance-for-computer-clock-synchronization) | SYS-004, 5 Minuten | 29.11.2026 |
| [Grösse der Auslagerungsdatei](https://learn.microsoft.com/en-us/troubleshoot/windows-client/performance/how-to-determine-the-appropriate-page-file-size-for-64-bit-versions-of-windows) | SYS-002 und SYS-005, 90 % | 22.12.2026 |
| [Registrierung des VDA](https://docs.citrix.com/en-us/citrix-virtual-apps-desktops/manage-deployment/vda-registration.html) | VRB-001, VRB-002, Ort von `ListOfDDCs` | 30.12.2026 |
| [Ports von Citrix](https://community.citrix.com/tech-zone/build/tech-papers/citrix-communication-ports/) | VRB-001 bis 003 | 31.12.2026 |
| [Ports von Active Directory](https://learn.microsoft.com/en-us/troubleshoot/windows-server/active-directory/config-firewall-for-ad-domains-and-trusts) | VRB-003 | 30.12.2026 |
| [Speicher für FSLogix](https://learn.microsoft.com/en-us/fslogix/concepts-container-storage-options) | VRB-004, VRB-005: Nähe zum Speicher ist der wichtigste Faktor | 22.11.2026 |
| [Win32_NTDomain](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/cimwin32a/win32-ntdomain) | VRB-006 | 11.11.2026 |
| [RSOP_GPO](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/policy/rsop-gpo) | Idee 5, angewendete Richtlinien | beim Bau nachlesen |
| [Aufbau von Registry.pol](https://learn.microsoft.com/en-us/openspecs/windows_protocols/ms-gpreg/5c092c22-bf6b-4e7f-b180-b20743d368f5) | Idee 5, Ort der Datei | 03.12.2026 |

## 9. Schutz des Kunden

- Alle neuen Befehle kommen in die Liste erlaubter Befehle (`sammler/tests/Befehle.psd1`). Verbindungen öffnet nur eine einzige Funktion, nach der Prüfung der Adresse.
- Neu im ZIP: Namen von Delivery Controllern, Domänencontroller, Standort und angewendeten Richtlinien. Keine Benutzer, keine Dateien, keine Ordnerinhalte.
- Weniger im ZIP: die vollen Berichte zu Gruppenrichtlinien.
- Im Constrained Language Mode ist die Messung der Verbindungen nicht möglich. Die App zeigt dann «nicht prüfbar» mit diesem Grund.

## 10. Pakete

Je Paket ein Plan zur Freigabe und ein Pull Request. App und Sammler ändern sich immer zusammen. Ein neuer Sammler läuft mit einer älteren App, ausser bei Paket 4.

| Paket | Inhalt | Beginn |
|---|---|---|
| 1 | Zustand der Systeme, Hinweis bei Abstürzen, SYS-001 bis 005 | nach dem Merge von PR 48 |
| 2 | Vorab-Prüfung, genauere Gründe, Gruppenrichtlinien schneller, wirksame Richtlinie | nach Paket 1 |
| 3 | Verbindungen, VRB-001 bis 006 | nach Paket 2 |
| 4 | Gezielte Kontrolle, Import einzelner Bereiche | nach Paket 2 der Anleitungen, weil die Kontrolle dort entsteht |

Anleitungen und diese Pakete ändern teils dieselben Dateien. Sie laufen deshalb nacheinander.

## 11. Entscheide, die ich getroffen habe

Mit der Freigabe vom 31.12.2026 bestätigt:

1. Gruppenrichtlinien: Variante A statt der ursprünglichen Idee, nur verknüpfte zu lesen
2. Die vollen Berichte zu Gruppenrichtlinien fallen aus dem ZIP weg
3. Die Vorab-Prüfung ist freiwillig
4. Der Auftrag ist eine Datei neben dem Sammler, kein Befehl zum Abtippen
5. Eine Kontrolle ersetzt nur gelesene Bereiche und liest Ereignisse mindestens so weit zurück wie beim ersten Mal
6. Verbindungen prüft der Sammler nur auf Workern
7. Grenzwerte 60 Sekunden und 5 ms als Erfahrungswerte fleXunite

## 12. Offen bis zum Test am echten System

- Dauer der Gruppenrichtlinien vorher und nachher
- Ob die Einträge der Registry einen ausstehenden Neustart verlässlich zeigen. Microsoft nennt die Gründe, aber nicht die Schlüssel
- Ob `RSOP_GPO` auf allen Systemen gefüllt ist
- Ob `Win32_NTDomain` den eigenen Standort richtig nennt
- Ob 5 ms als Grenze passt
- Wo der VDA seine Controller ablegt, wenn er die Liste automatisch erhält. Die gelesene Seite nennt den Ort nicht
