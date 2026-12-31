# Anleitungen

Eine Datei je Anleitung, Endung `.yaml`, Name wie `id`. Sie führt vom Befund zur Lösung und gilt für eine oder mehrere Regeln, auch für Bewertungen von früher. Die App startet nicht, wenn eine Datei unvollständig oder falsch ist. Ein Test verlangt zu jeder Regel genau eine Anleitung.

| Feld | Inhalt |
|---|---|
| `id` | Kleinbuchstaben, Zahlen, Bindestriche |
| `regeln` | IDs der Regeln, zum Beispiel für Worker und für Server, oder ein Muster wie `"PRG-*"`. Die genaue ID geht vor |
| `einleitung` | Ein bis zwei Sätze, freiwillig |
| `hersteller` | Wer hilft, wenn nichts davon hilft |
| `quellen` | Liste mit `adresse` (nur Herstellerseiten, siehe `Herstellerseite` in `Regel.cs`) und `stand_der_quelle`, dem Tag der gelesenen Fassung |
| `schritte` | In der Reihenfolge der Phasen `vorbereiten`, `ursache`, `beheben`, `pruefen`. Mindestens einer zu `beheben` und einer zu `pruefen`. Die Kontrolle hängt die App selbst an |

Ein Schritt braucht `id`, `phase` und `titel`. Freiwillig sind:

| Feld | Inhalt |
|---|---|
| `text`, `punkte` | Erklärung und einzelne Handgriffe |
| `befehl`, `art` | Eine Zeile PowerShell und `liest` oder `aendert`. Was als lesend gilt, steht abschliessend in `Lesebefehl.cs` |
| `wege` | Nur in der Phase `beheben`, statt `befehl` und `punkte`: mindestens zwei von `gruppenrichtlinie`, `intune` und `lokal`, je mit `punkte`, `befehl` und `art`, `rueckweg`. Die App wählt vor, woher der Wert kommt. Nennt die Regel unter `herkunft` einen Ort, braucht es dort auch einen Weg |
| `eingaben` | Liste mit `name` und `text`: Angaben, die der Berater eintippt |
| `erwartet` | Das Ergebnis, wenn alles stimmt |
| `folgen` | Liste mit `wenn`, `dann` und freiwillig `weiter`, der Kennung eines Schritts derselben Anleitung |
| `risiko`, `rueckweg` | Pflicht bei `art: aendert`. `rueckweg: keiner`, wenn es keinen gibt |
| `nur_fuer` | `worker` oder `server` |

- **Kennungen nicht ändern:** Daran hängen die Häkchen in den Akten
- **Platzhalter:** `{system}`, `{dienst}`, `{programm}`, `{eintrag}` (gemeldete Ausschlüsse), `{konto}` (nur Active Directory, nur Konten der eigenen Domäne) und die Namen aus `eingaben`. Sie stehen allein, nie in Anführungszeichen. Die App setzt die Anführungszeichen selbst
- «Worker» wird bei Regeln für Server zu «Server»
- Jeden Befehl und jede Aussage beim Hersteller nachlesen. Was dort nicht steht, fehlt oder heisst «Erfahrungswert fleXunite»
