# Geprüfte Listen

Angaben der Hersteller, die keine Regel sind. Die App liefert sie mit und startet nicht, wenn ein Eintrag unvollständig ist.

| Datei | Inhalt |
|---|---|
| `support-ende.yaml` | Ende des Supports je Produkt. `termin` als `2027-01-12` oder, wenn der Hersteller nur den Monat nennt, als `2027-03` |
| `ballast.yaml` | Dienste und Aufgaben, die Microsoft für VDI zum Abschalten vorschlägt |
| `entra-rollen.yaml` | Rollen in Entra ID mit hohen Rechten. Dieselben Kennungen stehen in `sammler/Sammler.ps1`, ein Test vergleicht beide |

- Jeder Eintrag braucht `quelle` (https) und `geprueft_am`. Alte Prüfdaten zeigt die App auf der Seite «Regeln»
- Genau eines der Felder `windows_build`, `programm` oder `office_auf_build` sagt, woran ein Produkt zu erkennen ist. In `programm` steht `*` für beliebigen Text
- **Offen:** genaue Termine der Citrix LTSR ausser 2203. Bis dahin meldet die App «kein belegter Termin»
- **Offen:** Name und Version des VDA in der Liste der Programme, an einem echten System zu prüfen
