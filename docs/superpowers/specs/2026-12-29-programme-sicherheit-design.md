# Programme auf Sicherheit und Aktualität prüfen: Konzept

Stand: 30.12.2026 · Status: **von Guy freigegeben am 29.12.2026, gebaut am 30.12.2026** · Ergänzt `2026-12-26-assessment-assistent-design.md`, Abschnitte 5, 7, 8, 11 und 19

«bestätigt» = Guy hat entschieden. «Annahme» = gilt mit der Freigabe. «offen» = noch zu klären.

## 1. Zweck

Guy will wissen, ob die installierten Programme bekannte Sicherheitslücken haben und ob sie veraltet sind (bestätigt, 29.12.2026). Der Berater soll daraus belegte Befunde für den Bericht erhalten.

## 2. Heutiger Stand, im Code geprüft

- Der Sammler liest auf Workern und Servern alle für den Computer installierten Programme mit Name, Version und Hersteller, dazu den genauen Build von Windows. **Er muss nicht geändert werden**, vorhandene ZIP-Dateien genügen
- Er liest nicht: Programme, die nur im Profil eines Benutzers installiert sind
- Die App bewertet heute das Alter von Windows und Microsoft 365 Apps (VER-001 bis VER-003, VER-005, VER-006) und zeigt Termine zum Support-Ende. Bei Edge zeigt sie nur die Version
- Bekannte Sicherheitslücken prüft sie nirgends. Zu den übrigen Programmen zeigt sie nur Unterschiede zwischen den Workern

## 3. Ziele und Nicht-Ziele

**Ziele**

- Ein Befund je Produkt mit offenen Lücken, mit der Version, die sie behebt, und der Quelle des Herstellers
- Ein Hinweis, wenn es eine neuere Version gibt
- Sichtbar, was nicht geprüft wurde
- Gleiche Daten, gleiche Liste und gleiche Einstellungen ergeben das gleiche Ergebnis

**Nicht-Ziele**

- Vollständige Prüfung aller Programme. Geprüft werden nur Produkte aus einer festen Liste
- Lücken ohne Korrektur, Lücken durch Einstellungen, Suche nach Angriffen
- Programme in Benutzerprofilen, Treiber, Firmware, NetScaler, Delivery Controller
- KI beim Vergleich

**Scheitern wäre:** Ein falscher Befund beim Kunden, oder jemand liest aus «keine Lücke gefunden», dass alles sicher ist.

## 4. Woher die Angaben kommen

| Variante | Vorteil | Nachteil | Vorschlag |
|---|---|---|---|
| **A. Tägliche Liste bei GitHub, die App lädt sie per Klick** | Aktuell. Die App lädt immer die ganze Liste, der Abruf verrät nichts über den Kunden | Täglicher Ablauf bei GitHub, Pflege einzelner Produkte von Hand | **Gewählt (bestätigt mit der Freigabe)** |
| B. Die App fragt das US-Verzeichnis NVD | Kein eigener Ablauf | Programmnamen des Kunden gehen ins Internet. Seit April 2026 ergänzt NIST nur noch ausgewählte Lücken | Verworfen |
| C. Liste nur mit neuen Versionen der App | Keine neue Verbindung | Oft Wochen alt | Verworfen |

### Quellen

| Angabe | Quelle | Befund möglich |
|---|---|---|
| Lücken und behobene Versionen | [CVE-Verzeichnis](https://github.com/CVEProject/cvelistV5), täglich als Ganzes. [Weitergabe erlaubt](https://spdx.org/licenses/cve-tou.html), wenn Urheberhinweis und Lizenz dabei sind | Ja, wenn der Hersteller den Eintrag selbst geschrieben hat und die Versionen lesbar sind |
| Meldungen ohne lesbare Version | Sicherheitsmeldung des Herstellers, von Hand in `listen/luecken-von-hand.yaml` | Ja |
| Bereits ausgenutzt | [Verzeichnis der US-Behörde CISA](https://github.com/cisagov/kev-data), gemeinfrei (CC0) | Bestimmt nur die Schwere |
| Neuste Version | [winget-pkgs von Microsoft](https://github.com/microsoft/winget-pkgs), MIT-Lizenz, Einträge aus der Gemeinschaft | Nein, nur Hinweis |

### Was die Stichprobe zeigt (29.12.2026)

| Hersteller | Eintrag | Lesbar |
|---|---|---|
| Microsoft, Windows | [CVE-2026-50508](https://cve.circl.lu/cve/CVE-2026-50508): Server 2022 behoben ab 10.0.20348.5256 | Ja |
| Google, Chrome | [CVE-2026-9872](https://cve.circl.lu/cve/CVE-2026-9872): behoben ab 148.0.7778.216. Beginn und Ende des Bereichs sind gleich | Ja, mit Sonderfall |
| Adobe, Acrobat | [CVE-2026-47918](https://cveawg.mitre.org/api/cve/CVE-2026-47918): getrennte Zweige DC und 2024 | Ja, je Zweig |
| Citrix, VDA | [CVE-2025-6759](https://cveawg.mitre.org/api/cve/CVE-2025-6759): Version als Text, «2402 LTSR CU2» | Nein, von Hand |
| 7-Zip | [CVE-2025-11001](https://cve.circl.lu/vuln/CVE-2025-11001): Eintrag eines Dritten, nennt nur Version 24.09 | Nein, von Hand |
| Microsoft 365 Apps | [CVE-2026-135339](https://msrc.microsoft.com/update-guide/vulnerability/CVE-2026-135339): Link statt Version | Nein, von Hand |

### Produkte der ersten Liste (Annahme)

Windows, Microsoft 365 Apps, Teams, Edge, FSLogix, .NET Runtime, Citrix VDA, Citrix Workspace App, Chrome, Firefox, Firefox ESR, Adobe Acrobat und Reader, 7-Zip, Notepad++, VLC, PuTTY, WinSCP, Oracle Java, TeamViewer, Zoom.

Task 1 hat alle Einträge vom 29.12.2024 bis 29.12.2026 gezählt. Daraus folgt diese Einteilung (**bestätigt, Guy, 30.12.2026**):

| Weg | Produkte | Grund |
|---|---|---|
| Automatisch (9) | Windows (5303 Einträge), Edge (162), .NET Runtime (131), Chrome (5122), Firefox und Firefox ESR (1355), Adobe Acrobat und Reader (137), TeamViewer (57), Notepad++ (24) | Der Hersteller schreibt die Einträge selbst, die Versionen sind fast immer lesbar. Einzelne unlesbare zählen als «noch nicht ausgewertet» |
| Von Hand (7) | Microsoft 365 Apps (1067, bei 966 steht statt der Version ein Link), Oracle Java (122, nennt nur betroffene Versionen), Citrix Workspace App (4), Citrix VDA (1), 7-Zip (15), PuTTY (3), VLC (einzelne) | Version nur als Text, als Link, oder Eintrag eines Dritten |
| Nur Hinweis auf neuere Version (4) | FSLogix und WinSCP (keine Einträge), Teams (am Desktop meist ohne Version), Zoom (rund die Hälfte ohne Version, etwa 40 Meldungen im Jahr) | Keine belegbare Aussage zu Lücken. Die App sagt das |

- **Aufwand von Hand:** rund 30 Nachträge im Jahr (eigene Schätzung): Microsoft 365 Apps monatlich, Java vierteljährlich, die übrigen je Meldung. Ein Nachtrag nennt die behobene Version je Zweig, nicht jede Lücke einzeln
- **Edge:** Die Einträge nennen Lücken aus Chromium nicht. Edge gilt deshalb nur als geprüft auf eigene Lücken von Edge, die App weist darauf hin
- **Schreibweisen:** Mozilla nennt nur, was nicht betroffen ist (140.10.1 bis 140.*, 150.0.1 und neuer). Notepad++ schreibt «>= 8.9.4, < 8.9.6». Beides liest der Listenbau

## 5. Tägliche Liste

- Ein Ablauf bei GitHub liest täglich die Quellen und schreibt eine einzige Datei `sicherheitsliste.json` in den eigenen Branch `sicherheitsliste`. Er ändert `main` nie
- Er bricht ab und lässt die alte Datei stehen, wenn eine Quelle fehlt oder ein Produkt plötzlich weniger als die Hälfte seiner Lücken hat
- Meldungen, die er nicht auswerten kann, zählt er je Produkt. Sie verschwinden nie still
- **Keine eigene Signatur (Annahme).** Der Schlüssel müsste ohne Freigabe im selben Repository liegen und würde kaum mehr schützen als die gesicherte Verbindung zu GitHub. Folge: Wer das Repository übernimmt, kann falsche Befunde auslösen. Ein Programm einschleusen kann er damit nicht, die Datei enthält nur Daten
- Laut [GitHub](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows) schaltet es geplante Abläufe in öffentlichen Repositorys nach 60 Tagen ohne Aktivität ab. Die App zeigt darum immer das Datum der Liste

**Pflege:** Jemand muss Meldungen von Citrix und ähnlichen Herstellern von Hand nachtragen. Vorschlag: Claude bereitet die Einträge monatlich als Pull Request vor, Guy gibt frei (offen). Ohne Pflege wird das Produkt «nicht prüfbar», nie «in Ordnung».

## 6. App

Mockups: `docs/mockups/app/programme.png`, `programme-befund.png`, `programme-einstellungen.png`

- **Laden:** Einstellungen, «Neue Liste laden». Ohne Klick lädt die App nichts. Im Demo-Modus gesperrt, dort gilt eine erfundene Liste
- **Ausnahme zur festen Regel:** dritte Verbindung der App nach aussen, neben Updates und KI-Hinweisen. Sie überträgt nichts über Kunden
- **Bewerten:** Eine neue Liste gilt in einer Akte erst mit «Neu bewerten». Die Akte speichert Datum und Prüfsumme der Liste
- **Seite «Programme»** in der Akte: offene Lücken, nicht geprüfte Programme, neuere Versionen. Jede Karte lässt sich aus dem vollen Bericht nehmen, wie bei «Umgebung»
- **Befunde** im neuen Bereich «Programme», wählbar für «Eine Seite» und die Präsentation. Diese nennen wie bisher keine Systeme
- **Voller Bericht:** Kapitel «Programme» mit den drei Karten, dem Datum der Liste und dem Hinweis des CVE-Verzeichnisses

### Wann daraus ein Befund wird

| Punkt | Festlegung | Stand |
|---|---|---|
| Einheit | Ein Befund je Produkt, nicht je Lücke. Kennung `PRG-001` und folgende | Annahme |
| Betroffen | Die gelesene Version liegt im Bereich, den der Hersteller nennt, im gleichen Zweig | Annahme |
| Frist | Erst, wenn eine Korrektur am Tag des Lesens mindestens 14 Tage bekannt war. Bei ausgenutzten Lücken keine Frist. «Erfahrungswert fleXunite», änderbar | Annahme |
| In der Frist | Ergebnis «erfüllt» mit dem Zusatz, wie viele Lücken noch in der Frist sind. Die Seite zeigt sie trotzdem | Annahme |
| Nach dem Lesen bekannt geworden | Kein Befund, nur eine Zahl mit dem Rat, neu zu lesen | Annahme |
| Schwere hoch | Mindestens eine Lücke wird laut CISA ausgenutzt oder hat CVSS ab 9,0 | Annahme, Erfahrungswert fleXunite |
| Schwere mittel | CVSS ab 7,0 oder ohne Bewertung | Annahme, Erfahrungswert fleXunite |
| Schwere tief | Alles darunter | Annahme, Erfahrungswert fleXunite |
| Nicht prüfbar | Version nicht lesbar, Programme nicht gelesen, noch keine Liste geladen, oder keine Lücke gefunden bei offenen Meldungen | Annahme |
| Nicht anwendbar | Das Produkt ist auf keinem System installiert | Annahme |
| Alte Liste | Ab 7 Tagen ein Hinweis, «Erfahrungswert fleXunite», änderbar | Annahme |
| Neuere Version | Nur Hinweis. Kein Befund, weil die Quelle nicht der Hersteller ist und ältere Versionen gewollt sein können, etwa bei LTSR | Annahme |

VER-001 bis VER-006 bleiben. Sie sagen, ob ein Produkt noch unterstützt wird, die neuen Befunde, ob ihm Korrekturen fehlen.

## 7. Datenschutz

- Die App überträgt weder Programme noch Versionen noch Kundennamen. GitHub sieht nur, dass jemand die Datei lädt
- Seite und voller Bericht nennen Server mit offenen Lücken. Das ist die heikelste Angabe im ganzen Bericht. Er gehört nur verschlüsselt verschickt, die App weist beim Erstellen darauf hin
- Namen eigener Programme des Kunden stehen nur in der Karte «Nicht geprüft»

## 8. Offen

- Wer die Einträge von Hand pflegt (Abschnitt 5)
- Ob die echten Namen in der Programmliste zu den Mustern passen, besonders Citrix VDA. Zeigt der erste Lauf beim Kunden
