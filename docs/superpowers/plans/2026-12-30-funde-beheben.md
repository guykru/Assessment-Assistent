# Funde der App-Prüfung vom 30.12.2026 beheben

Auftrag von Guy (30.12.2026): «Fixe alles gefundene». Umfang sind die 32 Fehler der Fundliste: 5 hohe, 16 mittlere, 11 tiefe. Die Optimierungen O1 bis O6 folgen einzeln, sichtbare zuerst als Mockup. Modell: Opus 5.6 (Wahl von Guy).

| Paket | Funde | Ergebnis |
|---|---|---|
| Bewertung bricht ab | H3 | Worker ohne Ereignisse brechen die Bewertung nicht mehr ab |
| Ereignisse in der App | H2, M1, M2, M8, M9, vier tiefe | .NET-Fehler beim Absturz, harmlose Ereignisse mit Quelle, Neustart erkannt, Vergleich erst ab 7 Tagen |
| Programme und Akte | H4, M6, M7, M10, M15, drei tiefe | Unbekannter Zweig ist «nicht prüfbar», Hinweis auf veraltete Bewertung, ein Titel überall, Import und Bewertung in einem Schritt |
| Sammler 1.11 | H1, H5, M11, M12, M13, drei tiefe | Add-ins ohne feste Wörter lesen, keine Zwischendatei auf dem Ziel, private IPv4 entscheidet, unlesbare Ereignisse zählen, Abbild getrennt |
| Regeln 0.14 | M3, M4, M5, M16, AD-014 | DEF-021 bis 026 neu, DEF-003, DEF-020, FSL-014 und FSL-015 geändert, Grund bei «nicht lesbar» |
| Start der App | M14 | Der Browser öffnet sich nur, wenn sich die laufende App ausweist |

## Annahmen (offen)

- Der deutsche Wortlaut der Outlook-Ereignisse ist nachgestellt. Der Sammler erkennt Pfad und Zeit deshalb am Wert.
- Ob PowerShell auf dem Ziel wirklich eine Zwischendatei anlegt, ist nicht belegt. Der Sammler schaltet sie aus, `tests/sammler-windows.ps1` vergleicht das Profil «Default».
- Standardwerte von FSL-014 und FSL-015 nennt Microsoft auf der gelesenen Seite nur für Profilcontainer.
- Die neuen und geänderten Regeln hat Guy am 31.12.2026 per Karte bestätigt.
