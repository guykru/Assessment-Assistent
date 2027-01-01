# Bedienung und Logik: Konzept und Plan

Auftrag Guy, 01.01.2027: «Finde fehler und optimiere die app auf die usability und logik», «UI auch prüfen auf Verbesserung», «Die app wirkt teilweise unübersichtlich und unlogisch», «Tue alles und bestätige deine Empfehlungen selber». Freigabe und Entscheide liegen damit bei der eigenen Empfehlung (bestätigt).

Grundlage: zehnte Prüfung, drei Prüfer auf Fable 5.2, Stand af0c43b, 58 Funde (Übersicht 23, Logik 13, Abläufe 22).

## Entscheide

| Thema | Entscheid |
|---|---|
| Akte ohne Worker | Die App bewertet, sobald ein Worker, ein Server, das Active Directory oder Entra ID gelesen ist. Regeln für Worker heissen dann «nicht gelesen» |
| Zahlen | Überall dieselbe Zählung: offen, akzeptiert, erfüllt, nicht prüfbar, nicht gelesen, nicht anwendbar. «Nicht gelesen» ist, wozu gar nichts vorliegt, und steht nicht mehr unter «nicht prüfbar» |
| Annahme | Gilt weiter, wenn es gleich bleibt oder besser wird. Sie endet bei einem neuen Wert, Programm oder Konto, oder wenn mehr Systeme betroffen sind. Bei Ereignissen zählt die Menge nicht, erst mehr als doppelt so viele Systeme heben sie auf (Erfahrungswert fleXunite) |
| Nächster Schritt | Eine Quelle für Übersicht und Überblick: importieren, fürs Gespräch wählen, Bericht erstellen, Bericht neu erstellen, abschliessen |
| Kontrolle | Der letzte Schritt ist kein Häkchen mehr: Die App setzt ihn nach dem Import selbst. Der Auftrag bleibt bis dahin. Ist das ZIP älter als das letzte Häkchen, sagt es die App, und der Berater kann bestätigen, dass die Änderung vorher geschah |
| Befunde | Suche, Filter nach System, «Filter zurücksetzen», feste Aktionsleiste, Sprungmarken, sichtbare Auswahl fürs Gespräch |
| Systeme | Zweite Reiterzeile: Systeme, Programme, Ereignisse, Umgebung, Betrieb |
| Einstellungen | Drei Gruppen: Bewertung, Daten und Dienste, App |
| Kunde | Umbenennen unter «Verwalten» |

## Pakete

1. Logik im Dienst, zuerst der Test, dann die Änderung: Bewertung ohne Worker, Zahlen, Annahme, nächster Schritt, veraltet, Kontrolle, Fazit, Rückfragen beim Import, Umbenennen, VER-001.
2. Oberfläche: Befunde, Auswahl, Systeme, Übersicht, Bericht, Einstellungen, schmale Anzeige.
3. Abläufe: Fokus, Rollstelle, Rückmeldungen, Hinweise.
4. Durchlauf nachführen, Bilder fürs README, Nachprüfung durch einen unabhängigen Prüfer, Pakete.

Regelwerk: Der Sammler bleibt unverändert und liefert keine neuen Werte. VER-001 erhält einen Text, der auch nach dem 12.01.2027 stimmt (Regelstand 0.24).
