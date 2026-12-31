# Regelwerk optimieren und erweitern

Stand: 31.12.2026. Freigabe durch Guy: **bestätigt** (Karte, 31.12.2026), Bau mit Opus 5.6. Änderungen seither stehen im [Plan](../plans/2026-12-31-regelwerk-erweitern.md). Grundlage: main 3d02986 oder neuer, Regeln 0.18, Sammler 1.14.

## Ziel

Guy will ein besseres Regelwerk mit mehr Regeln, das bei jeder Änderung der App geprüft wird (bestätigt). Lesart (offen): Ändert sich App oder Sammler, muss entschieden sein, ob das Regelwerk noch passt oder eine Regel fehlt.

Scheitern würde es, wenn Regeln ohne klare Empfehlung des Herstellers dazukommen. Dann meldet die App mehr, sagt aber weniger.

Nicht Teil davon: neue Daten im Sammler, die Themen SYS und VRB (Konzept «Sammler um fünf Ideen erweitern»), Texte der Anleitungen, neue Oberfläche. Neue Befunde erscheinen in den bestehenden Ansichten, darum kein Mockup.

## Heute

- 122 Regeln und 2 Ausnahmen. Zu Active Directory nutzt eine Regel jeden gelesenen Wert, bei den übrigen Bereichen bleiben Lücken
- Von Warnungen und Fehlern ausserhalb der festen Liste liest der Sammler Quelle, ID, Stufe, Anzahl und Zeitpunkte. Regeln können diese Ereignisse heute nicht nutzen, sie stehen nur unter «Ohne geprüfte Regel»
- Nichts prüft, ob zu neuen Daten des Sammlers eine Regel fehlt

## Varianten

| Variante | Vorteil | Nachteil | Entscheid |
|---|---|---|---|
| Nur neue Regeldateien | Keine Änderung an der App | 14 der 20 Regeln wären nicht möglich | verworfen |
| Regeln aus allen heute gelesenen Daten, kleine Ergänzungen in der App | Wirkt mit vorhandenen ZIP, kein neuer Sammler | App braucht vier kleine Ergänzungen (Teil 2, Punkte 2 bis 4) | vorgeschlagen |
| Dazu neue Daten im Sammler | Noch mehr Regeln möglich | Überschneidet sich mit den fünf Ideen, Systeme neu lesen | später |

## Teil 1: 20 neue Regeln

Schwere ist mein Vorschlag, Guy bestätigt sie samt Wortlaut vor dem Merge.

### Defender, für Worker und Server

| Regel | Prüft | Schwere |
|---|---|---|
| DEF-027 | Schutzregel gegen Diebstahl von Anmeldedaten (LSASS) blockiert nicht. Unnötig, wenn der LSA-Schutz von Windows aktiv ist. Das liest der Sammler nicht, der Befund sagt es | mittel |
| DEF-028 | Schutzregel gegen dauerhafte WMI-Einträge blockiert nicht. Gilt laut Referenz nicht für Windows Server 2019 und älter. Bei Configuration Manager zuerst ausgiebig testen | mittel |
| DEF-029 | Für Funde einer Gefahrenstufe ist «Zulassen» oder «Keine Aktion» eingestellt | hoch |
| DEF-030 | FSLogix ist aktiv, aber VHD- und VHDX-Dateien auf der Freigabe sind nicht vom Virenschutz ausgenommen. Nur Worker | mittel |

### FSLogix

| Regel | Prüft | Schwere |
|---|---|---|
| FSL-016 | Cloud Cache: Lokaler Zwischenspeicher bleibt nach der Abmeldung liegen (`ClearCacheOnLogoff`) | mittel |
| FSL-017 | Cloud Cache: Anmeldung ist auch ohne erreichbaren Speicherort möglich (`HealthyProvidersRequiredForRegister`) | mittel |
| FSL-018 | Benutzer arbeiten weiter, obwohl der Container nicht eingebunden ist (`PreventLoginWithFailure`). «Erfahrungswert fleXunite» | tief |
| FSL-019 | Benutzer arbeiten mit einem temporären Profil weiter (`PreventLoginWithTempProfile`). «Erfahrungswert fleXunite» | tief |

FSL-016 und FSL-017 gelten nur mit eingetragenem Cloud Cache. Zu FSL-018 und FSL-019 beschreibt Microsoft die Wirkung, empfiehlt aber keinen Wert.

### Entra ID

| Regel | Prüft | Schwere |
|---|---|---|
| ENT-017 | Konten haben hohe Rechte dauerhaft statt auf Abruf. Bis zu zwei globale Administratoren nur in der Cloud zählen nicht, wegen der Notfallkonten. Die Zahl zwei folgt ENT-007. Der Abruf braucht die Lizenz Entra ID P2 | mittel |
| ENT-018 | Übertragung der Anmeldung auf andere Geräte ist nicht gesperrt | tief |
| ENT-019 | Umstellung auf die neuen Richtlinien für Anmeldeverfahren ist nicht abgeschlossen. Microsoft nannte den 30.09.2025 als Ende der alten | mittel |

### Ereignisse, für Worker und Server als Paar

| Regel | Ereignis | Schwere |
|---|---|---|
| EVT-028 und 128 | Datenträger unerwartet entfernt (157) | hoch |
| EVT-029 und 129 | Netzwerk-Ports erschöpft (4227, 4231) | mittel |
| EVT-033 und 133 | Gruppenrichtlinien nicht angewendet: Anmeldung, Benutzer oder Computerkonto nicht auflösbar (1006, 1030, 1053, 1097) | mittel |
| EVT-034 und 134 | Kerberos: Ticket nicht lesbar oder Uhr weicht ab (4) | mittel |
| EVT-052 | Delivery Controller lehnt die Verbindung des VDA ab (1023), nur Worker | hoch |

Alle nutzen die bestehende Schwelle, nur EVT-028 und 128 gelten ab einem Ereignis. Beides ist ein «Erfahrungswert fleXunite».

## Teil 2: Optimieren

1. **EVT-026 und 126** zählen neu auch Ntfs 98: Windows will das Laufwerk zur Prüfung offline nehmen
2. **Ereignisregeln dürfen alle gelesenen Warnungen und Fehler nutzen.** Dazu nennt die Regel ihr Protokoll. War die Liste gekürzt oder das Protokoll nicht lesbar, heisst es «nicht prüfbar», nie «erfüllt». Zu diesen Ereignissen gibt es keine Einzelheiten wie Fehlercode oder Name
3. **Neuer Vergleich «enthält Muster»** für DEF-030: Jede Vorgabe braucht einen passenden Ausschluss
4. **Neu abgeleitete Werte:** die Gefahrenstufen von Defender für DEF-029 und drei Angaben zum Mandanten für ENT-017 bis 019, wie heute die Schutzregeln
5. **Offene Bestätigungen** bekommt Guy als eine Liste im Pull Request: 24 Ereignisregeln für Worker, FSL-004, FSL-005, VER-001, ENT-016 und der Wortlaut von 30 Regeln zu Active Directory und Entra ID

Bestehende Kennungen bleiben, weil Anleitungen und gespeicherte Stände daran hängen.

## Teil 3: Prüfung bei jeder Änderung

- **Automatisch:** Neue Liste `listen/abdeckung.yaml`. Jeder Wert und jedes Ereignis, das der Sammler fest liest, hat entweder eine Regel oder dort eine Begründung, warum nicht. Ein Test vergleicht das mit Sammler und Regeln. Er läuft wie alle Tests bei jedem Pull Request und schlägt fehl, wenn etwas Neues ohne Entscheid dazukommt oder ein Eintrag veraltet ist
- **Defender und FSLogix** liefern je nach Version andere Werte. Dort prüft der Test die Namen aus einer festen Liste, neue Namen von Microsoft erkennt er nicht
- **Von Hand:** Eine Zeile in `CLAUDE.md` und eine Vorlage für Pull Requests mit der Frage: «Passt das Regelwerk noch, fehlt eine Regel, stimmen Aufgaben und Anleitungen?»

Der Test sagt, dass ein Entscheid fehlt. Ob eine Regel fachlich stimmt, prüft weiterhin nur ein Mensch an der Quelle.

## Geprüft und weggelassen

| Idee | Grund |
|---|---|
| Übrige Schutzregeln, etwa zu Office und Skripten | Microsoft verlangt zuerst Tests im Modus «Audit». Eine pauschale Abweichung wäre falsch |
| DCOM 10016 als harmlos ausblenden | Microsoft nennt nur vier Komponenten. Der Sammler liest nicht, welche es ist |
| Storport 129 | Die Quelle heisst je nach Treiber anders |
| Ordnername mit Benutzer zuerst (FSLogix) | Von Microsoft empfohlen, aber eine spätere Änderung erzeugt leere neue Profile |
| Office-Updates ausgeschaltet | Im Image oft gewollt |
| Zertifikate, Ballast, Teams und Edge als Befund | Bisher bewusst nur Hinweise |

## Ablauf

Ein Branch, ein Pull Request, Regeln 0.19 oder die nächste freie Nummer. Bau nach dem Merge von PR 47 (Reiter «KI»). Ist Paket 1 der Anleitungen dann in main, bekommt jede neue Ereignisregel dort ihre Anleitung, sonst ergänzt sie jener Thread. Jede neue Regel bekommt einen Eintrag in `listen/aufgaben.yaml`. Der Plan folgt nach der Freigabe.

## Quellen

Der Tag ist der Stand der gelesenen Fassung:

- [Schutzregeln, Übersicht](https://learn.microsoft.com/en-us/defender-endpoint/attack-surface-reduction-rules-overview), 12.12.2026, und [Referenz](https://learn.microsoft.com/en-us/defender-endpoint/attack-surface-reduction-rules-reference), 19.12.2026
- [Defender: Set-MpPreference](https://learn.microsoft.com/en-us/powershell/module/defender/set-mppreference?view=windowsserver2025-ps): Stand der Kopie beim Bau nachlesen (offen)
- [FSLogix: Voraussetzungen und Ausschlüsse](https://learn.microsoft.com/en-us/fslogix/overview-prerequisites), 12.12.2026
- [FSLogix: Beispiele](https://learn.microsoft.com/en-us/fslogix/concepts-configuration-examples), 23.11.2026, und [Einstellungen](https://learn.microsoft.com/en-us/fslogix/reference-configuration-settings), 14.12.2026
- [Entra ID: Identitäten schützen](https://learn.microsoft.com/en-us/entra/fundamentals/zero-trust-protect-identities), 16.11.2026, und [Übertragung der Anmeldung](https://learn.microsoft.com/en-us/entra/identity/conditional-access/policy-block-authentication-flows), 13.12.2026
- [Datenträger](https://learn.microsoft.com/en-us/troubleshoot/windows-server/backup-and-storage/troubleshoot-data-corruption-and-disk-errors), 12.11.2026
- [Ports](https://learn.microsoft.com/en-us/troubleshoot/windows-client/networking/tcp-ip-port-exhaustion-troubleshooting), 29.11.2026
- [Gruppenrichtlinien](https://learn.microsoft.com/en-us/troubleshoot/windows-server/group-policy/applying-group-policy-troubleshooting-guidance), 01.12.2026
- [Kerberos](https://learn.microsoft.com/en-us/troubleshoot/windows-server/windows-security/kerberos-authentication-troubleshooting-guidance), 22.11.2026
- [Citrix CTX272352](https://support.citrix.com/external/article/CTX272352/cloud-vda-registration-failure-error-id.html), ohne Datum, gelesen 31.12.2026
- [DCOM 10016](https://learn.microsoft.com/en-us/troubleshoot/windows-client/application-management/event-10016-logged-when-accessing-dcom), 28.12.2026

## Offene Punkte

- Die Seiten zu 157, 4227, 4231, 1023 und zu Kerberos nennen den technischen Namen der Ereignisquelle nicht. Vor dem Bau belegen, sonst fällt die Regel weg
- Bei 1023 beschreibt Citrix nur Citrix Cloud mit eingeschränkter Kerberos-Verschlüsselung. Der Befund nennt das als mögliche Ursache, nicht als sichere
- Windows Server 2016 bei DEF-027 braucht laut Microsoft das neue Paket von Defender for Endpoint
- DEF-028: Für welche Windows-Builds die Regel gilt, vor dem Bau an der Quelle festlegen
- Zur Übertragung der Anmeldung ist Microsoft nicht einheitlich: Eine Seite empfiehlt die Sperre, die andere nennt sie eine Wahl. Darum «tief»
- Erster Lauf der neuen Regeln an echten Daten steht aus
