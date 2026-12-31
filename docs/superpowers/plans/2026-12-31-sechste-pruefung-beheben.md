# Sechste Prüfung beheben (28 Funde) – Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Die 28 Funde der Prüfung von PR 40 bis 44 beheben, in einem Pull Request, mit Sammler 1.14 und Regelstand 0.18.

**Architecture:** Kein neuer Teil der App. Der Sammler unterscheidet Abbild und ausgeschaltetes System am Computernamen der Ereignisse. Die App ordnet mehr Gründe ein, leitet den Vorschlag fürs Gespräch aus den Aufgaben ab und bewahrt Eingaben und Fokus. Alles bleibt reine Logik, ohne neues Feld in der Datenbank.

**Tech Stack:** PowerShell 5.1 (Sammler), .NET 10 mit xUnit, JavaScript ohne Bibliothek, Playwright.

**Spec:** Prüfbericht https://claude.ai/artifact/CKo7Ri7pJcUZBuo7gBPwNa (Nummern M1 bis M7, T1 bis T21). Guy wählte am 31.12.2026 per Karte «Alle 28 beheben».

## Global Constraints

- Der Sammler liest nur, ändert und installiert nichts und verbindet sich nicht mit dem Internet (Ausnahme: Modus «Entra ID»).
- Muss in PowerShell 5.1 und im eingeschränkten Sprachmodus laufen: keine Methoden auf gesperrten Typen, keine neuen `Add-Type`.
- Aus Ereignisprotokollen keine Benutzer- und Dokumentnamen. Der neu gelesene Computername wird nur verglichen, nie geschrieben.
- Schweizer Rechtschreibung (ss, «»), Texte der App in der Sie-Form.
- ZIP der Sammler 1.6 bis 1.13 und alte Bewertungen bleiben lesbar.
- Tests zuerst. Nur erfundene Daten.
- Branch `claude/project-thread-k768pq`. PR 45 (KI-Analyse) ändert auch `04-befunde.js`, `07-ereignisse.js`, `14-systeme.js`, `Importe.cs`, `DemoDaten.cs` und `durchlauf.js`: Vor dem Pull Request main hereinholen. Ist PR 45 dann schon in main, dessen Fassung behalten und die Änderungen hier darauf setzen.

## Entscheide in diesem Plan (offen, bis Guy den Plan freigibt)

| Punkt | Entscheid |
|---|---|
| M1 | Ein System gilt nur dann als «aus dem Abbild», wenn die Ereignisse vor der Lücke einen anderen Computernamen tragen als die neusten. Das gilt für Worker und Server. Sonst zählt alles mit. Weicht vom Bericht ab (dort nur nach Rolle), hilft aber auch dauerhaften Workern |
| M6 | «Vorschlag übernehmen» nimmt den schwersten Befund der ersten drei Aufgaben aus «Was zuerst tun». Gibt es weniger als drei Aufgaben, füllen die nächsten offenen Befunde auf |
| T13 | 7031 kommt zu EVT-022 und EVT-122. 8194 und 8192 kommen zu EVT-032 und EVT-132, sofern die schon genannte Seite von Microsoft sie als nicht übernommene Einstellung beschreibt. Sonst bleiben sie bewusst ohne Regel. **Guy bestätigt die vier Regeln mit dem Merge** |
| T16 | Der Text der Massnahme verweist nicht mehr auf den Befund. Namen von Richtlinien kommen nicht in den Bericht |
| T12 | Behoben im Sammler. Bei alten ZIP bleibt die seltene Verwechslung möglich |
| Nicht enthalten | Akten nur mit Servern bewerten (offene Frage im Bericht) |

## Review Focus

- System ohne lesbaren Computernamen in den Ereignissen (altes Windows, Fehler beim Lesen): wie heute behandeln, also lieber zu kurz. Test in Task 1.
- Abbild mit gleichem Namen, aber anderer Domäne oder Schreibweise (`CTX-W001` und `ctx-w001.firma.test`): gleicher Name. Test in Task 1.
- Eine Aufgabe mit Befunden von Workern und Servern: Schritte für Worker bleiben. Test in Task 4.
- «Neu bewerten» ohne geänderten Text: keine Rückfrage. Test in Task 6.
- Nach dem Akzeptieren verschwindet der gedrückte Knopf: Fokus auf den gewählten Befund, nicht auf `BODY`. Test in Task 6.

---

### Task 1: Sammler, Abbild und Herkunft (M1, M2, M3, T6, T12)

**Files:**
- Modify: `sammler/Sammler.ps1` (`Get-StartNachLuecke`, `Get-GpoWerte`, `Get-GpoVorgaben`, `Get-Herkunft`, `Read-Defender`, Durchgang «Alle übrigen Warnungen und Fehler»)
- Modify: `sammler/tests/Attrappen.psm1` (`Get-WinEvent` gibt `MachineName` zurück, Bericht mit `GPOSettingOrder`)
- Test: `sammler/tests/Test-Sammler.ps1`

**Interfaces:**
- Produces: `Get-StartNachLuecke` mit gleicher Signatur, liefert neu `$null`, wenn der Name gleich ist. `Test-Pfadliste([string]$Schluessel)` → `[bool]`, wahr für Schlüssel, deren Wertnamen Pfade sind.

- [ ] **Step 1: Tests schreiben, die scheitern.** Prüfungen in `Test-Sammler.ps1`, im Stil der bestehenden:
  - Lücke von 30 Stunden vor dem Start, gleicher Name vorher und nachher, 40 Abstürze: gezählt 40, `SeitStart` falsch, `VorStart` 0.
  - Dieselbe Lage, vorher `CTX-MASTER`, nachher `CTX-W001`: gezählt nur seit dem Start, `SeitStart` wahr.
  - Vorher `CTX-W001`, nachher `ctx-w001.firma.test`: gilt als gleich.
  - Name nicht lesbar: `SeitStart` wahr wie heute.
  - Bericht mit `<q1:Registry …><q1:GPOSettingOrder>1</q1:GPOSettingOrder><q1:Properties …>`: `SOFTWARE\FSLogix\Profiles\Enabled` ist gelesen. Zwei `Registry` hintereinander, das erste mit `action="D"`: Nur das zweite zählt.
  - `ProtectedFolders\D:\Daten\Hans Muster\Lohn`, `AllowedApplications\…`, `ASROnlyExclusions\…`: In `Werte` und in `Herkunft.Richtlinie` steht nur der Schlüssel, «Hans Muster» kommt im ZIP nicht vor.
  - `VorStart` von «System» zählt weitere Warnungen vor dem Start mit.
  - Ein Ausschluss verborgen und «Zustand» nicht lesbar: Der Grund zum Ausschluss steht an erster Stelle, passend zu `NichtLesbar`.
- [ ] **Step 2:** `/tmp/sammler-pwsh-7.6.11/pwsh -NoProfile -File sammler/tests/Test-Sammler.ps1` → die neuen Prüfungen scheitern.
- [ ] **Step 3: Umsetzen.**
  - `Get-StartNachLuecke`: Fehlt am Tag vor dem Start jeder Eintrag, das neuste Ereignis vor dem Start und das neuste überhaupt aus «System» lesen und `Get-Systemname` ihrer `MachineName` vergleichen. Gleich ergibt `$null`. Kommentar über der Funktion anpassen.
  - `Get-GpoVorgaben`: zwischen `Registry` und `Properties` andere Elemente zulassen, aber kein `</Registry>` und kein weiteres `<Registry`.
  - `Test-Pfadliste` trifft auf `\\(Exclusions\\.*|ProtectedFolders|AllowedApplications|ASROnlyExclusions)$` zu und ersetzt die drei Prüfungen auf `\\Exclusions\\`.
  - Durchgang der übrigen Warnungen: `$vorher[$s.Name] += $r.Vorher`.
  - `Read-Defender`: Satz zu den Ausschlüssen gleich nach dem Lesen der Einstellungen anfügen.
- [ ] **Step 4:** Derselbe Befehl, danach mit `-Eingeschraenkt` → alles grün.
- [ ] **Step 5: Commit** «Sammler: Abbild am Namen erkennen, Pfade aus Richtlinien weglassen»

### Task 2: Sammler, Adressen, Texte, Version 1.14 (T3, T4)

**Files:**
- Modify: `sammler/Sammler.ps1` (`Test-NurPrivat`, `Get-Netzfehler`, `Get-Zielhindernis`, Zeilen 35, 64, 2469, 2661), `sammler/LIESMICH.txt`, `src/AssessmentAssistent/wwwroot/js/06-sammler.js:24`, `docs/ABNAHME.md`
- Test: `sammler/tests/Test-Sammler.ps1`

**Interfaces:**
- Produces: `Test-NurPrivat([string[]]$Adressen, [bool]$Eigene)`. Nur mit `$Eigene` entscheidet die IPv4-Adresse allein.

- [ ] **Step 1: Test.** `files.fremd-beispiel.test` mit `10.0.0.5` und `2001:db8::5` als Freigabe wird abgelehnt. `fs01` in der eigenen Domäne mit denselben Adressen bleibt erlaubt. Beide nur mit `10.0.0.5` bleiben erlaubt.
- [ ] **Step 2:** Test läuft und scheitert.
- [ ] **Step 3: Umsetzen.** Aufrufer übergeben `Test-ImNetz $Name`. Text zu Gruppenrichtlinien überall: «Die App nennt damit, welche Richtlinie eine Einstellung von Defender oder FSLogix setzt.» Satz in der Kurzanleitung: «Zeigt ein Name nicht nur auf private Adressen, verbindet er sich nicht. Ausnahme: Bei Systemen der eigenen Domäne genügt eine private IPv4-Adresse.» Version `1.14`. In `ABNAHME.md` ergänzen: echter Bericht von `Get-GPOReport` mit Registry-Einstellung (M2), Computername alter Ereignisse auf einem Worker aus einem Abbild (M1).
- [ ] **Step 4:** `bash tests/sammler.sh` → grün. `grep -rn 'bewertet sie noch nicht' sammler src --include=*.ps1 --include=*.js --exclude-dir=bin` → leer.
- [ ] **Step 5: Commit** «Sammler 1.14: öffentliche IPv6 nur in der eigenen Domäne zulassen, Texte zu Gruppenrichtlinien»

### Task 3: Gründe mit passendem Schritt (M4, T1, Rat zu M1 bei alten ZIP)

**Files:**
- Modify: `src/AssessmentAssistent/Regeln/Gruende.cs`
- Test: `tests/AssessmentAssistent.Tests/GruendeTests.cs`

**Interfaces:**
- Produces: `Grundart` neu mit `RechteZiel` (nach `Rechte`) und `NichtGesetzt` (vor `Weitere`).

- [ ] **Step 1: Tests**, als weitere Zeilen von `Texte_von_Sammler_und_App_sind_eingeordnet`:

| Text | Art |
|---|---|
| Zugriff verweigert, Administratorrechte auf diesem System fehlen | `RechteZiel` |
| Antwortet nicht: ausgeschaltet, oder die Firewall lässt WinRM nicht zu | `NichtErreichbar` |
| Name nicht gefunden | `NichtErreichbar` |
| Anmeldung nicht möglich: Das System gehört nicht zur Domäne, oder Kerberos kennt diesen Namen nicht | `NichtErreichbar` |
| Verbindung nicht möglich oder abgebrochen (…) | `NichtErreichbar` |
| Nach 15 Minuten abgebrochen | `Abgebrochen` |
| Einstellung ist nicht gesetzt | `NichtGesetzt` |

  Dazu: Server ohne Bereich «ereignis» neben gelesenem Bereich «version» ergibt `AlterSammler`; ein Worker ohne «ereignis» bleibt `Weitere`. Jeder Grund ausser `Weitere` hat einen Schritt.
- [ ] **Step 2:** `dotnet test tests/AssessmentAssistent.Tests --filter FullyQualifiedName~GruendeTests` → scheitert.
- [ ] **Step 3: Umsetzen.** Der Fall Server ohne «ereignis» gehört in `Genauer`, dort stehen die Systeme bereit. Texte:
  - `RechteZiel`: «Rechte auf anderen Systemen fehlten» / «Den Sammler mit einem Konto starten, das auf diesen Systemen Administrator ist, oder ihn dort direkt starten. Danach das ZIP importieren.»
  - `NichtErreichbar`, Schritt: «Name, Netz, Firewall und WinRM prüfen oder den Sammler auf dem System direkt starten. Danach das ZIP importieren.»
  - `Abgebrochen`, Zusatz: «Dauert ein System zu lange, den Sammler dort direkt starten.»
  - `NichtGesetzt`: «Einstellung ist nicht gesetzt» / «Im Befund steht der Prüfbefehl. Den Wert auf einem System nachsehen und von Hand beurteilen.», Ziel `Keines`.
  - `ProtokollSeitStart`, davor: «War das System nur länger als einen Tag ausgeschaltet, mit Sammler 1.14 neu lesen. Sonst hilft Warten nicht: …»
- [ ] **Step 4:** Derselbe Filter → grün.
- [ ] **Step 5: Commit** «Gründe: Schritte für andere Systeme, fehlende Einstellungen und Server alter Sammler»

### Task 4: Aufgaben und Vorschlag (M6, T7, T8, T9)

**Files:**
- Modify: `Regeln/Aufgaben.cs`, `Regeln/Bewerter.cs` (`Vorschlag` entfällt), `Auswertungen/Listen.cs`, `Api/BefundApi.cs:82`, `Demo/DemoDaten.cs:49`, alle unter `src/AssessmentAssistent/`; `listen/aufgaben.yaml`, `listen/LIESMICH.md`
- Test: `AufgabenTests.cs`, `ListenTests.cs`, `DemoTests.cs`, `BewerterTests.cs`

**Interfaces:**
- Produces: `Aufgaben.Vorschlag(IReadOnlyList<Aufgabe> aufgaben)` → `IReadOnlyList<string>` (höchstens 3 Kennungen). `Aufgabenvorlage` neu mit `IReadOnlyList<string> SchritteServer` (YAML `schritte_server`, darf fehlen).

- [ ] **Step 1: Tests.**
  - `Vorschlag_nimmt_je_Aufgabe_den_schwersten_Befund`: drei Aufgaben mit je zwei Befunden → erste Kennung jeder Aufgabe, in der Reihenfolge der Aufgaben.
  - `Vorschlag_fuellt_auf`: eine Aufgabe mit vier Befunden → die ersten drei daraus. Keine Aufgabe → leer.
  - `Nur_Server_bekommen_eigene_Schritte`: nur EVT-141 → `schritte_server`. EVT-041 und EVT-141 → `schritte`.
  - `Jede_Regel_und_jedes_Produkt_gehoert_zu_genau_einer_Aufgabe` gilt auch für alle Regeln unter `demo/regeln`.
  - Demo «Muster AG»: Unerwarteter Neustart und Bluescreen bilden eine Aufgabe, keine Aufgabe ist ohne Schritte.
- [ ] **Step 2:** Filter `AufgabenTests|DemoTests|ListenTests` → scheitert.
- [ ] **Step 3: Umsetzen.**
  - Kennungen der Demo-Regeln (`DEMO-EVT-001` bis `016`, `DEMO-VER-001` bis `003`) bei den Aufgaben eintragen, zu denen die echten Regeln mit denselben Ereignissen gehören. `DEMO-VER-*` zu «programme».
  - Schadsoftware, `schritte_server`: die ersten zwei Schritte wie bisher, dann «Lässt sich der Fund nicht sicher bereinigen, den Server aus einer sauberen Sicherung wiederherstellen und danach neu lesen.»
  - Datenträger, `schritte_server`: die ersten zwei wie bisher, dann «Das Dateisystem in einem Wartungsfenster prüfen und danach neu lesen.»
  - Dienste, neuer erster Schritt: «Im Befund die mögliche Ursache ansehen. Stoppt eine Gruppenrichtlinie den Dienst, zuerst diese berichtigen.»
- [ ] **Step 4:** Derselbe Filter und `BewerterTests` → grün.
- [ ] **Step 5: Commit** «Vorschlag aus den Aufgaben, eigene Schritte für Server, Aufgaben in der Demo»

### Task 5: Regeln 0.18 und Auswertung (T2, T5, T10, T11, T13, T14, T16, T21)

**Files:**
- Modify: `regeln/ereignisse/EVT-022.yaml`, `EVT-122`, `EVT-032`, `EVT-132`, `EVT-143`, `regeln/fslogix/FSL-007`, `FSL-013`, `FSL-014`, `FSL-015`, `regeln/STAND` (`0.18`), `regeln/LIESMICH.md`; `src/AssessmentAssistent/Regeln/Zusammenhang.cs`, `Eingrenzung.cs`, `Import/Importe.cs`; bei 8194 und 8192 `sammler/Sammler.ps1` (nur zählen, ohne Einzelheiten)
- Test: `EreignisregelnTests.cs`, `EinstellungsregelnTests.cs`, `ZusammenhangTests.cs`, `EingrenzungTests.cs`, `ImportTests.cs`

- [ ] **Step 1: Tests.**
  - T2: Akte mit einem Worker, dann ersetzendes ZIP mit demselben Namen als Server: Stand «ImportOffen», keine Bewertung, eigene Texte bleiben.
  - T5: Zeitpunkt `9999-12-31T23:30:00` in 7034 und in den Richtlinienläufen: Import und Bewertung laufen durch.
  - T11: 140 Abstürze mit 20 Zeitpunkten → «Bei 5 von den letzten 20 Abstürzen». 12 Abstürze mit 12 Zeitpunkten → «Bei 5 von 12 Abstürzen» wie bisher.
  - T14: zwei Dienste mit Abstand 90 und 600 → `Minuten` 0, die Zeile entfällt. Beide 90 → 90.
  - T13: 7031 allein löst EVT-022 aus, 7031 und 7034 desselben Dienstes zählen zusammen.
  - T21: ODFC eingeschaltet, `VolumeType` fehlt → FSL-013 abweichend mit «nicht gesetzt, Standard vhd».
- [ ] **Step 2:** Tests scheitern.
- [ ] **Step 3: Umsetzen.**
  - T2: in `Importieren` dieselben Schritte wie in `Entfernen`, wenn alte Systeme ersetzt wurden und kein Worker bleibt.
  - T5: Fenster des Zeitstrahls auf `DateTime.MinValue` bis `DateTime.MaxValue` begrenzen.
  - EVT-143: «… sonst den Server im Wartungsfenster neu starten und danach vollständig scannen.»
  - EVT-032: «Auf einem betroffenen Worker in der Ereignisanzeige Richtlinie und Fehlercode zu Ereignis 4098 nachsehen und die Einstellung in dieser Richtlinie berichtigen oder entfernen.» EVT-132 gleich mit «Server».
  - FSL-013: `standardwert: vhd`, Quelle vorher lesen, `stand_der_quelle` ist der Tag der gelesenen Kopie. Nennt Microsoft den Standard nur für Profilcontainer, als Annahme in `regeln/LIESMICH.md` vermerken wie bei FSL-014.
  - Prüfbefehle: `Get-ItemProperty HKLM:\SOFTWARE\Policies\FSLogix\ODFC, HKLM:\SOFTWARE\FSLogix\ODFC -ErrorAction SilentlyContinue | Select-Object PSPath, …`
  - T13: Quelle für 7031 und 8194/8192 lesen, danach wie im Entscheid oben.
- [ ] **Step 4:** Filter auf die fünf Testklassen und `RegelLaderTests` → grün.
- [ ] **Step 5: Commit** «Regeln 0.18 und Auswertung: Funde der sechsten Prüfung»

### Task 6: Oberfläche (M5, M7, T15, T17, T18, T19, T20)

**Files:**
- Modify: `wwwroot/js/02-rahmen.js`, `04-befunde.js`, `04-einstellungsbefund.js`, `14-systeme.js`, `wwwroot/app.css`
- Test: `tests/ui/durchlauf.js`

**Interfaces:**
- Produces: `mitRueckfrage(tun)` in `02-rahmen.js`: Gibt es ungespeicherten Text, erscheint «Änderungen verwerfen?», sonst läuft `tun` sofort. Der Wechsel der Adresse und «Neu bewerten» nutzen beide diese Funktion.

- [ ] **Step 1: Prüfungen im Browser-Test.**
  - M5: Text ändern, «Neu bewerten»: Rückfrage erscheint. «Weiter bearbeiten»: Text steht noch da. Ohne Änderung keine Rückfrage.
  - M7: Befund mit der Eingabetaste wählen: Fokus auf dem Eintrag mit `aria-current`. Filter ändern: Fokus auf demselben Feld. Akzeptieren: Fokus auf dem gewählten Befund, nie auf `BODY`.
  - T15: Der Link heisst «… Regeln zu Workern nicht prüfbar».
  - T17: Nach eigener Massnahme stehen die Schritte in einem geschlossenen `details` «Schritte aus der Regel».
  - T18: Reiter klicken, «Weiter bearbeiten», speichern, einmal «Zurück»: Die vorherige Seite erscheint.
  - T19: Kein Satz im Kasten «Herkunft» beginnt mit einem Kleinbuchstaben.
  - T20: Bei 400 Pixeln ist die Befundkarte von FSL-002 nicht breiter als das Fenster.
- [ ] **Step 2:** `dotnet build src/AssessmentAssistent && node tests/ui/durchlauf.js` → scheitert an den neuen Prüfungen.
- [ ] **Step 3: Umsetzen.**
  - Fokus: `zeige()` merkt sich vor dem Ersetzen `id`, `name` oder `href` des Elements mit Fokus und sucht dasselbe danach. Fehlt es, der Eintrag mit `aria-current="true"` in `.liste`, sonst `h1`. Immer `preventScroll`.
  - Zurück-Taste: Der abgebrochene Wechsel nimmt den neuen Eintrag mit `history.back()` zurück und übergeht das eigene `hashchange`, statt die Adresse zu ersetzen. Kam der Wechsel von der Zurück-Taste, mit `history.forward()`. Die Richtung ergibt sich aus einem Zähler in `history.state`.
  - Umbruch: `.technisch code { overflow-wrap: anywhere }`.
- [ ] **Step 4:** Browser-Test → «Durchlauf grün». Bilder der geänderten Stellen bei 1280 und 400 Pixeln ansehen.
- [ ] **Step 5: Commit** «Oberfläche: Eingaben und Fokus bleiben, kleine Korrekturen»

### Task 7: Abschluss

- [ ] **Step 1:** `git fetch origin main && git merge origin/main`, Konflikte mit PR 45 nach der Regel oben lösen.
- [ ] **Step 2:** Einmal alles, gleichzeitig: `dotnet test`, `bash tests/sammler.sh`, `node tests/ui/durchlauf.js`. Ausgaben in Dateien.
- [ ] **Step 3:** Die Nachstellungen der Prüfer zu M1 bis M7 mit dem neuen Stand wiederholen.
- [ ] **Step 4:** Eigene Entscheide nach `/mnt/project-files/unterlagen/`, Sammler 1.14 nach `/mnt/project-files/sammler/`, Pull Request öffnen, Merge per Karte fragen, mit den geänderten Regeln zum Bestätigen.
