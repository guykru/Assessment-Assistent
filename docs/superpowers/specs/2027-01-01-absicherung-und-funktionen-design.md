# Regeln zur Absicherung und drei neue Funktionen: Konzept

Stand: 01.01.2027. Auftrag von Guy: «alle ideen umsetzen», «alles nach deiner empfehlung». Damit gelten Konzept, Pläne und Merges als freigegeben. Die festen Regeln des Projekts bleiben, allen voran «Der Sammler liest nur».

## 1. Ziel

Das Werkzeug prüft Defender, FSLogix, Versionen, Ereignisse, Active Directory und Entra ID. Es fehlt die Absicherung von Windows selbst. Dazu kommen drei Funktionen, die ein Berater nach dem ersten Assessment braucht: gescheiterte Anmeldungen an Citrix sehen, Fortschritt zeigen, Massnahmen übergeben.

Vier Pakete nacheinander, je mit eigenem Plan und Pull Request:

| Paket | Inhalt |
|---|---|
| 1 | Regeln zur Absicherung: Windows, Domänencontroller, LAPS, Entra ID |
| 2 | Fehlgeschlagene Citrix-Verbindungen |
| 3 | Vergleich mit dem letzten Assessment |
| 4 | Massnahmenplan als Excel |

**Nicht-Ziele:** kein vollständiger Abgleich mit einer Sicherheitsbaseline, keine Änderung an Systemen, keine neue Verbindung ins Internet, keine Benutzernamen.

## 2. Wege im Vergleich

| Frage | Gewählt | Verworfen |
|---|---|---|
| Woher kommen die Werte zur Absicherung? | Eigener Bereich `absicherung` im Sammler | In `zustand` einbauen: Ein fehlendes Recht würde Befunde zum Zustand mitreissen. Baseline-Werkzeuge von Microsoft: müssten installiert werden |
| Domänencontroller | Gewöhnliche Server mit Merkmal «Domänencontroller», Regeln mit `nur_wenn` | Eigene Rolle: greift in Import, Filter und Berichte ein, ohne mehr auszusagen |
| LAPS | Von jedem Server selbst gelesen | Abfrage in AD: liefert nur Server mit gespeichertem Kennwort, nicht den Grund, und braucht mehr Rechte |
| Anwendungen in Entra ID | Eigener Bereich `entra-anwendungen`, nur gelesen, wenn der Kunde `Application.Read.All` zugestimmt hat | Recht zur Pflicht machen: Bestehende Zustimmungen würden nicht mehr genügen |
| Vergleich | Zwei Akten, berechnet aus den gespeicherten Bewertungen | Mehrere Stände in einer Akte: Ein neues ZIP ersetzt ein System ganz, das müsste grundlegend anders werden |
| Massnahmenplan | Echte `.xlsx` mit der Bibliothek, die schon die Word-Berichte schreibt | CSV: Umlaute und Auswahllisten gehen verloren |

## 3. Paket 1: Regeln zur Absicherung

Regelstand 0.25, Sammler 1.22. «W» heisst Worker, «S» gewöhnlicher Server, «DC» Domänencontroller.

| Regel | Gilt für | Vorgabe | Schwere |
|---|---|---|---|
| ABS-001 SMB 1 ist eingeschaltet | W, S | aus | hoch |
| ABS-002 Dateifreigaben verlangen keine Signatur | W, S | verlangt | mittel |
| ABS-003 Zugriffe auf Freigaben verlangen keine Signatur | W, S | verlangt | mittel |
| ABS-004 Windows sendet veraltete Anmeldungen (LM, NTLM Version 1) | W, S | Stufe 3 oder höher | hoch |
| ABS-005 Die Windows-Firewall ist in einem Profil aus | W, S | überall ein | hoch |
| ABS-006 Windows LAPS ist nicht eingerichtet | S ab 2019, kein DC | eingerichtet | mittel |
| ABS-007 Die alte Fassung von LAPS ist im Einsatz | S ab 2019, kein DC | Windows LAPS | tief |
| ABS-010 LDAP-Signatur wird nicht verlangt | DC | verlangt | hoch |
| ABS-011 LDAP-Kanalbindung ist aus | DC | mindestens «wenn unterstützt» | mittel |
| ABS-012 Domänencontroller nehmen veraltete Anmeldungen an | DC | Stufe 5 | mittel |
| ABS-013 Druckdienst läuft auf einem Domänencontroller | DC | deaktiviert | mittel |
| ENT-020 Administratoren melden sich ohne Phishing-resistentes Verfahren an | Mandant | verlangt | mittel |
| ENT-021 Anwendungen mit Geheimnis statt Zertifikat | Mandant | keine | mittel |
| ENT-022 Zertifikate von Anwendungen gelten länger als 180 Tage | Mandant | höchstens 180 Tage | tief |

Entscheide dazu:

- **SMB 1:** Ein Befund entsteht nur, wenn der Dienst SMB 1 annimmt **und** der Teil von Windows installiert ist. Die Einstellung allein steht auf manchen Systemen auf «ein», obwohl der Teil fehlt.
- **Signatur:** Microsoft verlangt sie ab Windows Server 2025 teils von Haus aus und empfiehlt sie in seiner Vorgabenliste auch für ältere Versionen. Die Massnahme nennt die Risiken: fremde Speicher ohne Signatur und die Leistung der Profilfreigabe.
- **Firewall:** Gelesen wird, was wirksam ist (Speicher «ActiveStore»), nicht die lokale Einstellung.
- **LAPS:** Ein anderes Produkt für lokale Kennwörter erkennt der Sammler nicht. Text der Regel sagt das. Für Worker aus einem Image nennt Microsoft nichts, darum keine Regel.
- **LDAP-Signatur:** Seit Windows Server 2025 gibt es eine zweite Einstellung mit Vorrang. Ist dort nichts gesetzt, hängt der Standard davon ab, ob der Domänencontroller neu ist oder aufgerüstet wurde. Das kann niemand ablesen, also «nicht prüfbar».
- **Phishing-resistent:** Als erfüllt gilt eine Richtlinie nur, wenn ihre Stärke ausschliesslich Windows Hello for Business, Passkeys (FIDO2) oder Zertifikate mit mehreren Faktoren zulässt. Gilt für dieselben Rollen wie ENT-001.
- **Anwendungen:** Ins ZIP kommen Name und Gültigkeit, nie Kennung oder Hinweis eines Geheimnisses.

### Weggelassen

| Idee | Grund |
|---|---|
| LSA-Schutz | Microsoft nennt für ältere Server keine klare Vorgabe, neuere schalten ihn teils selbst ein |
| LAPS auf Workern | Keine Aussage von Microsoft zu Images |
| Kerberos mit RC4 | Die Umstellung bei Microsoft läuft noch, eine Vorgabe wäre bald veraltet |
| Sperre von NTLM insgesamt | Ohne Auswertung der Nutzung ein hohes Risiko für Ausfälle |

## 4. Paket 2: Fehlgeschlagene Citrix-Verbindungen

Der Citrix Monitor Service führt fertige Summen (`FailureLogSummaries`) je Bereitstellungsgruppe, Stunde und Ursache. Sie enthalten keine Benutzer. Der Sammler liest 30 Tage und speichert je Gruppe und Ursache die Anzahl und den letzten Zeitpunkt.

Die App zeigt im Reiter zum Betrieb: Anzahl, Anteil an allen Verbindungen, häufigste Ursachen in einfachen Worten, betroffene Gruppen. Zwei Regeln, beide mit Grenze als «Erfahrungswert fleXunite»: Anteil gescheiterter Verbindungen, und keine freie oder zu wenig lizenzierte Maschine. Einzelheiten im Plan, sichtbare Teile zuerst als Mockup.

## 5. Paket 3: Vergleich mit dem letzten Assessment

- In der Akte wählt der Berater eine frühere Akte zum Vergleich. Die App schlägt Akten mit gleichem Kundennamen vor.
- Je Regel ein Ergebnis: **neu**, **behoben**, **unverändert**, **nicht vergleichbar**. Nicht vergleichbar ist eine Regel, die es früher nicht gab oder die auf einer Seite nicht prüfbar war. «Behoben» steht nur, wenn die Regel heute sicher erfüllt ist und jedes damals betroffene System wieder gelesen ist.
- Bei «unverändert» steht, wie viele Systeme es damals und heute sind.
- Der Vergleich liest nur gespeicherte Bewertungen und ändert keine Akte. Abgeschlossene Akten bleiben, wie sie sind, ebenso die Prüfsumme bestehender Berichte.

## 6. Paket 4: Massnahmenplan als Excel

- Ein Klick bei den Aufgaben liefert eine `.xlsx` mit drei Blättern: Massnahmen, Befunde, Hinweise.
- Massnahmen: Nummer, Aufgabe, Schwere, Aufwand, betroffene Systeme, Schritte, dazu leere Felder **Verantwortlich**, **Termin**, **Stand** (Auswahlliste) und **Bemerkung**.
- Texte, die mit `=`, `+`, `-` oder `@` beginnen, sind immer Text, nie Formel.
- Gibt es einen Vergleich, steht in der Liste der Befunde auch «neu» oder «unverändert».

## 7. Prüfen und liefern

Jedes Paket: Tests zuerst, Demo-Daten, Anleitungen, `listen/abdeckung.yaml`, LIESMICH, README, `docs/ABNAHME.md`. Am Schluss ein gemeinsames App-Paket und ein Sammler. Eine unabhängige Prüfung startet Guy.

Offen bis zum Test an echten Systemen: alle neuen Lesewege auf Domänencontrollern, Windows Server 2016 und im Mandanten.

## 8. Quellen

Alle von Microsoft Learn und Citrix, Stand je Regel in `stand_der_quelle`: SMB 1 erkennen und ausschalten, SMB-Signatur, LAN-Manager-Stufe, Windows-Firewall per Befehlszeile, Windows LAPS (Übersicht, Richtlinien, Umstellung), LDAP-Signatur, LDAP-Kanalbindung, Defender for Identity (Druckdienst), Entra ID (Phishing-resistente Anmeldung für Administratoren, Identitäten schützen), Citrix Monitor Service (Datenmodell und Fehlercodes). Vorgabenlisten für Windows Server 2012 bis 2022 und 2025 aus Azure Policy.
