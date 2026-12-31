# Alle übrigen Befunde: Herkunft, Vergleich und genaue Schritte (Paket 3)

Stand: 30.12.2026. Von Guy freigegeben (30.12.2026). Baut auf den Konzepten zu Ereignissen (Paket 1, 2 und Server) auf.

## Ziel

Guy will für alle Befunde dasselbe wie bei Ereignissen, und Auswertungen, die «super detailliert und hilfreich» sind (bestätigt). Lesart (offen): Der Berater weiss nach dem Öffnen, was am wichtigsten ist, woher der falsche Wert kommt und was er genau tun muss.

Es geht um 78 Regeln (26 Defender, davon 6 seit den Korrekturen vom 30.12.2026, 15 FSLogix, 6 Versionen, 15 Active Directory, 16 Entra ID) und die Befunde zu Programmen.

Scheitern würde es, wenn die App eine Herkunft behauptet, die sie nicht gelesen hat. Dann ändert jemand die falsche Richtlinie. Ohne Beleg heisst es «Herkunft offen».

Nicht Teil davon: neue Regeln, andere Schwere oder Schwellen, KI, Änderungen an Word, PDF und Präsentation. Dort bleibt die Massnahme in einem Satz.

## Varianten

| Variante | Vorteil | Nachteil | Entscheid |
|---|---|---|---|
| Nur Vergleich und Schritte in der App | Wirkt mit vorhandenen ZIP | Der Berater muss die Richtlinie selbst suchen | verworfen |
| Dazu die Herkunft lesen | Nennt Richtlinie, Intune oder lokal | Neuer Sammler, Systeme neu lesen | vorgeschlagen |
| Ganzes «gpresult» je System lesen | Nennt die wirksame Richtlinie sicher | Enthält Benutzer und Gruppen, widerspricht den festen Regeln | verworfen |

## Was der Berater neu sieht

Bilder in `docs/mockups/app/` (`befund-1-defender.png` bis `befund-3-konten.png`), alle Daten erfunden.

1. **Woher der Wert kommt:** Richtlinie, Intune, lokale Einstellung oder Standard von Windows. Dazu Gruppenrichtlinien, die dieselbe Einstellung setzen
2. **Vergleich der Systeme:** Wert je System, die abweichenden zuoberst. Viele gleiche Systeme stehen in einer Zeile
3. **Betroffene Konten** mit Link zu ihren weiteren Befunden
4. **Nächste Schritte** mit Ort der Einstellung, Prüfbefehl und Risiko der Änderung
5. **Reihenfolge:** Die Liste sortiert nach Schwere, dann nach Aufwand, dann nach Anzahl Systeme. Der Aufwand (klein, mittel, gross) ist ein «Erfahrungswert fleXunite»

## Was der Sammler neu liest (1.12)

Alles nur lesend.

| Wo | Neu | Bleibt weg |
|---|---|---|
| Worker, Server | Namen der Werte unter `SOFTWARE\Policies\Microsoft\Windows Defender` und `…\Policy Manager`. Bei Ausschlüssen je Eintrag, ob er dort steht | Alle übrigen Werte |
| Verwaltungsserver | Je Gruppenrichtlinie, welche Werte zu Defender und FSLogix sie setzt (`Get-GPRegistryValue`) | Inhalt der Werte, Verknüpfungen, Berechtigungen |

FSLogix auf den Systemen braucht nichts Neues. Das Format des ZIP bleibt. Bei alten ZIP heisst es «Herkunft nicht gelesen, mit Sammler 1.12 neu lesen». Vergleich, Konten und Schritte funktionieren auch dort.

## Wie die App die Herkunft bestimmt

Reine Logik, zusammen mit dem Ergebnis gespeichert. Status und Anzahl aller Befunde bleiben gleich.

**Defender**, nach dem Ort in der Registry laut Microsoft:

| Gefunden unter | Anzeige |
|---|---|
| `Policies\Microsoft\Windows Defender` | «Per Richtlinie verteilt». Möglich sind Gruppenrichtlinie, Configuration Manager oder Defender for Endpoint |
| `…\Policy Manager` | «Über Intune verteilt». Möglich ist auch Configuration Manager mit Anbindung an Intune |
| beides | Beide nennen. Die Gruppenrichtlinie hat laut Microsoft Vorrang vor Intune |
| keines, Name bei Intune bekannt | «Weder Richtlinie noch Intune»: lokal eingestellt, zum Beispiel im Image oder mit PowerShell, oder Standard von Windows. Der Sammler liest nicht, welches von beidem gilt |
| keines, Name bei Intune nicht bekannt | «Herkunft offen» |
| ZIP vor Sammler 1.12 | «Herkunft nicht gelesen» |

Bei Ausschlüssen gilt das je Eintrag. Einen Standard von Windows gibt es dort nicht.

**FSLogix:** Werte der Gruppenrichtlinie und von Hand stehen am selben Ort. Die App sagt deshalb nie, woher der Wert sicher kommt. Setzt eine gelesene Gruppenrichtlinie denselben Wert, nennt sie diese. Setzt keine ihn, sagt sie: «Der Wert kann von einer früheren Richtlinie stammen.» Laut Microsoft bleibt er beim Entfernen der Richtlinie stehen. Ausnahme ist der Office-Container: Er hat einen eigenen Ort für Richtlinien. Ist der Wert nirgends gesetzt, heisst es «Nirgends eingestellt».

**Eigene Regeln** ohne `herkunft` (Defender) oder mit einem anderen Pfad (FSLogix) zeigen keine Herkunft.

**Name der Gruppenrichtlinie:** Immer mit dem Zusatz «Ob sie auf diesen Systemen wirkt, ist nicht gelesen». Der Sammler kennt die Verknüpfungen nicht. Der erste Schritt ist dann `gpresult` auf einem betroffenen System.

**Active Directory, Entra ID, Versionen, Programme:** Eine Herkunft gibt es dort nicht. Bei Konten steht «Das Verzeichnis nennt nicht, wer sie warum aufgenommen hat.»

## Schritte in den Regeln

Vier neue Felder je Regel, alle an der Quelle nachgelesen oder als «Erfahrungswert fleXunite» bezeichnet: `schritte` (2 bis 4), `pruefbefehl` (nur lesend), `risiko`, `aufwand`. Guy bestätigt die Texte vor dem Merge.

## Quellen

- [Defender: Vorrang und Orte der Einstellungen](https://learn.microsoft.com/en-us/defender-endpoint/troubleshoot-settings), Stand 18.07.2026
- [FSLogix: Gruppenrichtlinien](https://learn.microsoft.com/en-us/fslogix/how-to-use-group-policy-templates), Stand 15.12.2026

## Grenzen und offene Punkte

- Namen der Werte bei Intune heissen anders als bei Gruppenrichtlinien. Sie stehen je Regel unter `herkunft`. Zu DEF-006 und DEF-015 ist keiner bekannt, zu DEF-025 und DEF-026 nennt Microsoft gar keinen Ort in der Registry, dort bleibt die Herkunft ohne Richtlinie offen
- Registrywerte unter «Einstellungen» (Preferences) liest der Sammler aus dem Bericht der Richtlinie mit. Zielgruppenadressierung kennt er nicht
- Offen: Verhalten von `Get-GPRegistryValue` ohne gesetzte Werte am echten Verwaltungsserver
- Offen: Defender kann Ausschlüsse vor Administratoren verbergen. Dann fehlt auch die Herkunft
- Offen: erster Lauf an echten Systemen
- Ausschlüsse nennen Pfade. Es gilt dieselbe Bereinigung wie heute
