# Geprüfte Listen

Angaben der Hersteller, die keine Regel sind. Die App liefert sie mit und startet nicht, wenn ein Eintrag unvollständig ist.

| Datei | Inhalt |
|---|---|
| `support-ende.yaml` | Ende des Supports je Produkt. `termin` als `2027-01-12` oder, wenn der Hersteller nur den Monat nennt, als `2027-03` |
| `ballast.yaml` | Dienste und Aufgaben, die Microsoft für VDI zum Abschalten vorschlägt |
| `entra-rollen.yaml` | Rollen in Entra ID mit hohen Rechten. Dieselben Kennungen stehen in `sammler/Sammler.ps1`, ein Test vergleicht beide |
| `programme.yaml` | Programme, die auf bekannte Sicherheitslücken und neuere Versionen geprüft werden |
| `codes.yaml` | Bedeutung der Codes von Bluescreens, Abstürzen, Neustarts, Diensten, Gruppenrichtlinie, Einstellungen aus Gruppenrichtlinien, Netzanmeldung und Defender, aus der Beschreibung von Microsoft. Die Schritte ergänzt fleXunite. `schritte_server` ersetzt sie bei gewöhnlichen Servern, wo sie sonst vom Image oder vom Wartungsmodus sprächen, und «Worker» heisst dort «Server». Ein Code ohne belegte Seite fehlt absichtlich |
| `bekannte-namen.yaml` | Dateien, Dienste und Add-ins von Microsoft und Citrix, deren Namen die KI-Analyse nicht ersetzt |
| `luecken-von-hand.yaml` | Behobene Versionen zu Meldungen, deren Version im CVE-Verzeichnis nicht lesbar ist |
| `abdeckung.yaml` | Entscheide zu allem, was der Sammler fest liest und keine Regel direkt nutzt. Die App liest sie nicht, nur der Test `AbdeckungTests`. Liest der Sammler etwas Neues, braucht es eine Regel oder hier einen Eintrag mit `regeln` oder `grund` |

- Jeder Eintrag ausser in `aufgaben.yaml` und `abdeckung.yaml` braucht `quelle` (https) und `stand_der_quelle`. Alte Prüfdaten zeigt die App auf der Seite «Regeln»
- Genau eines der Felder `windows_build`, `programm` oder `office_auf_build` sagt, woran ein Produkt zu erkennen ist. In `programm` steht `*` für beliebigen Text. `programm_auch` nennt weitere Namen desselben Produkts, etwa bei .NET
- `stand_der_quelle` ist der Tag, von dem die gelesene Fassung der Seite stammt. Die Seite zu SUP-023 nennt keinen, dort steht der Tag des Lesens. Bei SUP-024 bis 026 stammt der Tag aus den Angaben der Seite, gelesen in der tschechischen Fassung, weil sie die neuste war
- **Offen:** genaue Termine der Citrix LTSR ausser 7.15 und 2203, etwa 1912. Bis dahin meldet die App «kein belegter Termin»
- **Offen:** Name und Version des VDA in der Liste der Programme, an einem echten System zu prüfen

## Bekannte Namen

`bekannte-namen.yaml` entscheidet, welche Namen bei der KI-Analyse im Klartext übertragen werden.

- Nur vollständige Namen von Dateien, Diensten und Add-ins, die der Hersteller für alle ausliefert. Keine Muster und keine Anfänge: Auch ein eigenes Programm eines Kunden kann mit «Microsoft-» beginnen
- `quelle` gehört zur Gruppe und nennt eine Seite des Herstellers dazu. Sie führt nicht jeden einzelnen Namen auf
- Die Seite von Citrix nennt kein Datum, dort steht der Tag des Lesens
- Ein fehlender Name schadet nicht: Die App ersetzt ihn, der Berater kann ihn freigeben. Deutsche Anzeigenamen von Diensten fehlen, weil dazu keine Seite gelesen ist

## Programme und Lücken

Nennt eine geladene Sicherheitsliste Produkte, die diese App noch nicht kennt, überspringt sie die App. Kennt sie keines davon, lehnt sie die Liste ab.

`programme.yaml`, je Produkt:

- `art`: `programm` (Name in der Liste der Programme), `windows`, `office` oder `teams`
- `erkennen` und `ausser`: Muster auf den Namen, `hersteller`: Muster auf den Hersteller. `*` steht für beliebigen Text, `?` für ein Zeichen
- `weg`: `automatisch` (die Version steht im CVE-Verzeichnis), `von-hand` (die Version steht in `luecken-von-hand.yaml`) oder `hinweis` (keine Aussage zu Lücken, nur neuere Version)
- `cve`: wer die Einträge schreiben darf (`aussteller`) und wie Hersteller und Produkt dort heissen (`hersteller`, `produkte`). `nur` schränkt auf einen Zweig ein: Muster auf die Version, `Client` und `Server*` auf die Art der Installation von Windows. `zweige: fest` liest bei Mozilla nur die Angaben zu ESR. `ohne` übergeht behobene Versionen, die zu einem anderen Paket gehören (SDK bei .NET). Steht ein Name mehrmals da, entscheidet die behobene Version, welches `nur` gilt
- `version_aus_name: true`: Es zählt die Version im Namen, nicht die daneben. Einzelne Pakete von .NET tragen dort Nummern wie 64.136
- `nur_bekannte_zweige: true`: Ein Zweig (erste zwei Stellen), zu dem die Liste nichts nennt, gilt als «nicht prüfbar» statt «erfüllt». So bei .NET 6 und Java 7, die keine Updates mehr bekommen. Bei Windows gilt dasselbe immer für den Build
- `quellen`: Hosts des Herstellers. Nur eine Adresse von dort gilt als Quelle eines Befunds
- `winget`: Kennungen für die neuste Version. Der erste Eintrag, dessen `nur` passt, gilt

`luecken-von-hand.yaml`, je Meldung:

- `fassungen` nennt je Zweig die Version, ab der die Lücken behoben sind (`behoben_ab`), und wo der Zweig beginnt (`von`, leer heisst von Anfang an)
- `sammelt: true`: gilt für alle Lücken, die das CVE-Verzeichnis zu diesem Produkt an diesem Tag oder am Tag danach nennt. So genügt bei Microsoft 365 Apps ein Nachtrag im Monat, bei Java einer je Sammelupdate. `cves` nennt Lücken einzeln, auch als Nachzügler neben `sammelt`
- `nennt`: Die Fassung gilt nur, wenn der Eintrag im Verzeichnis eine Version mit diesem Beginn als betroffen nennt (Java)
- `unsicher`: Die Version allein beweist die Lücke nicht. Die App meldet dann «nicht prüfbar» mit diesem Grund
- `empfohlen`: Text für die Massnahme, wenn `behoben_ab` für Menschen nicht lesbar ist
- `ausgeschlossen` hält fest, welche Einträge des Verzeichnisses das Produkt unter Windows nicht betreffen, mit Grund und Quelle
- Eine Meldung im Verzeichnis ohne Nachtrag zählt als «noch nicht ausgewertet». Das Produkt gilt dann nie als erfüllt

Stand 30.12.2026, zu wissen:

- Microsoft 365 Apps: Bei Version 2508 vom August 2026 nennt die Seite der Sicherheitsupdates den Build vom Juli. Eingetragen ist der Build aus dem Änderungsverlauf (19127.20752). Frühere Zweige, die ein Monat nicht nennt, tragen den nächsten später genannten Build, weil Updates kumulativ sind
- Citrix nennt in den Meldungen Namen wie «2507 LTSR CU3 Hotfix 1». Die Nummern (25.7.3001) sind aus der Zählweise von Citrix abgeleitet, am echten System zu prüfen (offen)
- VLC und 7-Zip nennen je Version weitere behobene Fehler ohne CVE-Nummer. Diese fehlen hier

Quellen der täglichen Liste: [CVE-Verzeichnis](https://github.com/CVEProject/cvelistV5) ([Bedingungen](https://www.cve.org/legal/termsofuse), Urheberhinweis steht in der Liste), [ausgenutzte Lücken der CISA](https://github.com/cisagov/kev-data) (CC0), [winget-pkgs](https://github.com/microsoft/winget-pkgs) (MIT).
