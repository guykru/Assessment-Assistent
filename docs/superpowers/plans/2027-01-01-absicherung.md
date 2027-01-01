# Regeln zur Absicherung, Paket 1: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** 14 neue Regeln zu Windows, Domänencontrollern, LAPS und Entra ID.

**Architecture:** Neuer Bereich `absicherung` für Worker und Server, neuer Bereich `entra-anwendungen` für den Mandanten. Der Sammler liest Rohwerte, `Regeln/Absicherung.cs` und `Regeln/Mandant.cs` leiten daraus ab, was Regeln vergleichen. Kein neuer Schemastand.

**Tech Stack:** PowerShell 5.1, .NET 10

**Spec:** `docs/superpowers/specs/2027-01-01-absicherung-und-funktionen-design.md`, Abschnitt 3

**Freigabe:** Guy, 01.01.2027: «alle ideen umsetzen», «alles nach deiner empfehlung»

**Lieferung:** Sammler 1.22, Regelstand 0.25, 166 Regeln

## Global Constraints

- «Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.»
- Läuft im Constrained Language Mode und unter Windows PowerShell 5.1
- Jede Regel: Quelle auf learn.microsoft.com, `stand_der_quelle`, genau eine Anleitung und eine Aufgabe
- Nie ins ZIP: Kennwörter, Hinweise auf Geheimnisse, Kennungen von Schlüsseln
- Nur erfundene Daten

## Review Focus

- SMB 1 steht auf «ein», der Teil von Windows fehlt: kein Befund (Task 1, 2)
- Server 2025 ohne Eintrag zur LDAP-Signatur: «nicht prüfbar», kein Befund (Task 2)
- Gewöhnlicher Server: Regeln für Domänencontroller «nicht anwendbar», umgekehrt LAPS (Task 2)
- ZIP eines älteren Sammlers: «Mit einem älteren Sammler gelesen» für alle neuen Regeln (Task 2, 3)
- Zustimmung `Application.Read.All` fehlt: nur ENT-021 und 022 «nicht prüfbar», alles andere wie bisher (Task 3)

### Task 1: Sammler liest die Absicherung

**Files:** `sammler/Sammler.ps1`, `sammler/tests/{Attrappen.psm1,Befehle.psd1,Test-Sammler.ps1}`, `tests/sammler-windows.ps1`, `sammler/LIESMICH.txt`

**Produces:** `absicherung.json`:
`{InDomaene, Domaenencontroller, SmbServer: {Smb1, Signatur}, Smb1Teil, SmbClient: {Signatur}, LmStufe, Firewall: {Domain, Private, Public}, Laps, Ldap: {Erzwungen, Integritaet, Kanalbindung}, Druckdienst}`. `Laps`: `Active Directory`, `Entra ID`, `Alte Fassung`, `Nicht eingerichtet`. `Ldap` und `Druckdienst` nur auf Domänencontrollern. `Druckdienst`: `Aus`, `Läuft`, `Startet bei Bedarf`, `Fehlt`

- [x] Tests zuerst: Worker, Server, Domänencontroller, Vorrang der LAPS-Orte, fehlende Befehle je Teil, CLM
- [x] `Read-Absicherung`, Leseliste, `Serverbereiche`, beide Sprachmodi grün, Commit

### Task 2: Regeln ABS

**Files:** `Regeln/Absicherung.cs`, `Bewerter.cs`, `RegelLader.cs`, `Regelbereiche.cs`, `Gruende.cs`, `Akten/Uebersicht.cs`, `Berichte/Berichtsinhalt.cs`, `wwwroot/js/01-grundlagen.js`, `regeln/absicherung/ABS-*.yaml`, `listen/*.yaml`, `anleitungen/absicherung-*.yaml`, `tests/…/AbsicherungTests.cs`

**Produces:** `absicherung/Smb1` (`Ja`, `Nein`, offen), `absicherung/FirewallAus/{Anzahl,Profile}`, `absicherung/LdapSignatur`, `absicherung/Kanalbindung`

- [x] Tests zuerst: je Regel abweichend, erfüllt, nicht anwendbar, nicht prüfbar; «Review Focus»
- [x] Umsetzen, Commit

### Task 3: Entra ID

**Files:** `sammler/Sammler.ps1`, `Regeln/Mandant.cs`, `regeln/entra/ENT-020..022.yaml`, `anleitungen/entra-*.yaml`, Tests beider Seiten

**Produces:** je Richtlinie `Resistent` (bool). `entra-anwendungen.json`: `{Gezaehlt, Anwendungen: [{Name, Geheimnisse, ZertifikatTage}]}`. Abgeleitet: `mandant/ResistentAdministratoren/{Wert,Ausnahmen}`, `mandant/Geheimnisse/{Anzahl,Namen}`, `mandant/LangeZertifikate/{Anzahl,Namen}`

- [x] Tests zuerst, umsetzen, Commit

### Task 4: Abschluss

- [x] Demo-Daten, UI-Durchlauf, LIESMICH, README, `docs/ABNAHME.md`, Regelstand, Zählungen in Tests, alle Tests, Pull Request
