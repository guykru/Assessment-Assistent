# Zentral scannen: Konzept

Stand: 29.12.2026 · Status: **von Guy freigegeben am 29.12.2026** · Ergänzt `2026-12-26-assessment-assistent-design.md`, Abschnitte 6, 7 und 8

«bestätigt» = Guy hat entschieden. «Annahme» = gilt mit der Freigabe. «offen» = noch zu klären.

## 1. Zweck

Guy will den Sammler auf einem Management-Server starten, alle Server von dort lesen und sie aus einer vorgeschlagenen Liste wählen (bestätigt, 29.12.2026). Heute muss der Sammler auf jedem Worker laufen, damit Defender, FSLogix und Versionen im ZIP stehen.

## 2. Heutiger Stand, im Code geprüft

- Der Modus «Verwaltungsserver» liest Active Directory, Citrix, FSLogix-Container und auf Wunsch Gruppenrichtlinien
- Von weiteren Workern liest der Modus «Citrix-Worker» nur Ereignisse, über `Get-WinEvent -ComputerName`. Die sieben anderen Bereiche liest er nur am eigenen Gerät
- Die Namen gibt man von Hand ein. Der Sammler fragt für die Auslastung aber schon heute beim Delivery Controller ab, welche Worker es gibt
- Gewöhnliche Server ohne Citrix kennt die App nicht. 65 der 96 Regeln gelten für `citrix-worker`, keine für einen anderen Server

## 3. Ziele und Nicht-Ziele

**Ziele**

- Ein Start auf dem Management-Server, ein ZIP mit allen gewählten Systemen
- Vorschläge aus Active Directory und vom Delivery Controller, Mehrfachauswahl, Ergänzung von Hand
- Ein Ausfall einzelner Systeme beendet den Lauf nicht. Sie stehen mit Grund als «nicht gelesen» im ZIP

**Nicht-Ziele**

- Netzwerkscan nach Adressen. Vorgeschlagen wird nur, was im Verzeichnis oder in Citrix steht
- Sicherheit und Aktualität der Programme: folgt als eigenes Vorhaben (bestätigt)
- WinRM, Firewall oder `TrustedHosts` ändern. Der Sammler prüft nur, ob es geht
- Ereignisse von gewöhnlichen Servern, persönliche Arbeitsplätze, andere Domänen, Citrix Cloud

**Scheitern wäre:** Der Sammler hinterlässt Spuren, die er verschweigt, oder ein gewöhnlicher Server erscheint in der App als Worker.

## 4. Varianten

| Variante | Vorteil | Nachteil | Vorschlag |
|---|---|---|---|
| **A. PowerShell-Remoting (WinRM)** | Die gleichen Lesefunktionen laufen auf dem Ziel, also gleiche Ergebnisse. Ein einziger Zugang (Port 5985). Ab Windows Server 2012 standardmässig ein | Braucht Administratorrechte auf den Zielen | **Empfohlen** |
| B. Jede Quelle einzeln aus der Ferne (CIM, Remote-Registry, Ereignisprotokoll) | Kein Remoting nötig | Mehrere Dienste und Ports. Für Zertifikate, Teams und einzelne andere Bereiche ein eigener Weg | Verworfen |
| C. Sammler auf jedes Ziel kopieren und dort starten | Kein Umbau beim Lesen | Schreibt auf jedes Ziel, verletzt «ändert nichts» | Verworfen |

Belege von Microsoft: [Voraussetzungen](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_remote_requirements?view=powershell-7.6), [Sicherheit von WinRM](https://learn.microsoft.com/en-us/powershell/scripting/security/remoting/winrm-security?view=powershell-7.6), [Invoke-Command](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/invoke-command?view=powershell-7.6).

- Standardmässig dürfen nur Administratoren verbinden. Auf Windows-Clients ist Remoting standardmässig aus
- Der Datenverkehr ist nach der Anmeldung immer verschlüsselt, auch über Port 5985. Kerberos prüft die Identität des Servers, das Kennwort geht nicht ans Ziel
- IP-Adressen gehen nur mit HTTPS oder `TrustedHosts`. Deshalb nimmt die Auswahl nur Namen an

## 5. Ablauf im Sammler

Mockups: `docs/mockups/sammler-gui/7-systeme-auswaehlen.png` bis `10-fertig.png`

1. **Suchen.** Im Modus «Verwaltungsserver» führt «Server und Worker: auswählen» zur Liste. Erst dieser Klick fragt ab, was in Active Directory und beim angegebenen Delivery Controller steht: Name, Betriebssystem, letzte Anmeldung, Bereitstellungsgruppe
2. **Wählen.** Nichts ist vorgewählt. Man wählt einzeln, ganze Gruppen oder «Alle Worker». Weitere Namen lassen sich ergänzen
3. **Prüfen.** Die Leseliste nennt Anzahl und Bereiche. Gelesen wird erst nach «Ich habe die Liste geprüft»
4. **Lesen.** Mehrere Systeme gleichzeitig, mit Stand pro System. Abbruch jederzeit, dann ohne ZIP
5. **Fertig.** Fehlende Systeme stehen oben. «Fehlende Systeme nochmals lesen» schreibt ein zweites ZIP nur mit den Systemen, die gar nicht antworteten

Der Textmodus kann dasselbe: `-Systeme name1,name2` oder `-SystemeSuchen` mit nummerierter Liste und Eingabe wie `1,3-8`.

| Punkt | Festlegung | Stand |
|---|---|---|
| Vorschläge aus AD | Aktive Computerkonten mit Betriebssystem «Windows Server» in der Domäne des Kontos | Annahme |
| Vorschläge aus Citrix | Worker aus Gruppen mit mehreren Sitzungen, geordnet nach Gruppe | Annahme |
| Persönliche Arbeitsplätze | Nur gezählt, nie mit Namen (Entscheid vom 26.12.2026). Trägt man einen von Hand ein, liest der Sammler ihn nicht und nennt ihn nicht im ZIP | bestätigt, Umsetzung Annahme |
| Domänencontroller | In der Liste mit Hinweis, weil sie sehr hohe Rechte verlangen | Annahme |
| Vermutlich ausser Betrieb | Über 104 Tage keine Anmeldung (90 und 14 Tage Verzögerung wie bei AD-012), «Erfahrungswert fleXunite». Nur Hinweis | Annahme |
| Worker oder Server | Entscheidet das Ziel selbst: Worker, wenn `HKLM\SOFTWARE\Citrix\VirtualDesktopAgent` vorhanden ist oder der Delivery Controller es als Worker nennt. Antwortet es nicht, gilt die Angabe aus der Suche | Annahme, am echten System zu prüfen |
| Bereiche beim Worker | Alle acht wie heute | Annahme |
| Bereiche beim Server | Defender, Versionen, Zertifikate | Annahme |
| Gleichzeitig | 8 Systeme, höchstens 15 Minuten pro System, höchstens 500 Systeme pro Lauf | Annahme |
| Eigener Server | Wird nicht als Ziel angeboten. Er bleibt im ZIP der Verwaltungsserver | Annahme |
| Modus «Citrix-Worker» | Bleibt unverändert, für Kunden ohne WinRM | Annahme |

## 6. Schutz des Kunden

- **Liest nur:** Auf den Zielen laufen nur die schon erlaubten Lesebefehle. Der Sammler kopiert keine Datei dorthin
- **Netz:** Jeder Name durchläuft die Prüfung aus PR 34. Zeigt er nicht nur auf private Adressen, verbindet der Sammler nicht. Ein Proxy wird nicht benutzt
- **Was entsteht trotzdem:** Anmeldungen und Aufrufe erscheinen in den Protokollen der Ziele. Ist dort die Protokollierung von Skripten eingeschaltet, steht auch der Text des Sammlers darin. Ein Überwachungssystem kann Alarm schlagen. Das Fenster und die Anleitung sagen das vor dem Start
- **Benutzerprofil:** Der Sammler verbindet mit `NoMachineProfile`. Microsoft sagt, dass Windows das Profil dann nicht lädt. Ob auch kein Ordner unter `C:\Users` entsteht, ist **offen** und wird in Task 1 auf Windows geprüft. Entsteht einer, wird vor dem Weiterbau neu entschieden
- **Konto:** Das angemeldete Konto des Kunden. Der Sammler fragt nach keinem Kennwort und speichert keines. Die Anleitung empfiehlt ein eigenes, befristetes Konto mit Administratorrechten nur auf den Zielen, kein Konto eines Domänen-Admins
- **Übertragung:** Die gelesenen Daten gehen im Netz des Kunden vom Ziel zum Management-Server, sonst nirgendwohin. Bereinigt wird schon auf dem Ziel
- **Namen im ZIP:** Nur gewählte Systeme. Die übrigen Vorschläge werden nicht gespeichert. Der Testbericht nennt keine Namen

## 7. Folgen für die App

Mockup: `docs/mockups/app/server-und-worker.png`

- Jedes System im ZIP trägt eine **Rolle**: Worker, Server oder Verwaltungsserver. Bisher galt der Modus für das ganze ZIP
- ZIP mit Zielen erhalten **Format 2**. Eine ältere App lehnt sie mit «Bitte die App aktualisieren» ab, statt Worker als Verwaltungsserver zu führen. Ohne Ziele bleibt es Format 1
- Ein Worker aus dem zentralen Lauf ersetzt denselben Worker aus einem früheren Lauf, nach Rückfrage wie heute
- Worker-Vergleich, Teams und Edge, Ballast, Stabilität und Ereignisse zählen weiterhin nur Worker
- Support-Ende und Zertifikate zählen Worker und Server
- **Regeln:** `gilt_fuer` darf eine Liste sein. 20 Regeln gelten neu auch für Server: DEF-001 bis DEF-005, DEF-007 bis DEF-020 und VER-001. DEF-006 bleibt bei Workern, weil sie gleichzeitige Prüfungen auf vielen gleichen Maschinen meint. Die Ausweitung braucht Guys fachliche Bestätigung (offen)
- Für eine Bewertung braucht es wie heute mindestens einen Worker

## 8. Offen bis zum Test beim Kunden

- Verhalten an einer echten Domäne und einer echten Citrix-Umgebung. GitHub kann nur ein einzelnes Windows ohne Domäne prüfen
- Laufzeit und Last bei vielen Systemen
- Ziele mit eingeschränktem Sprachmodus (WDAC) und Kunden, die WinRM nur über Port 5986 erlauben. Version 1 dieser Erweiterung nutzt nur 5985
