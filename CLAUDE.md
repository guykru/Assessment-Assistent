# CLAUDE.md

Projekt «Assessment Assistent»: Assessment-Werkzeug von fleXunite für Citrix- und Microsoft-Umgebungen.
Repository: guykru/Assessment-Assistent (seit 28.12.2026 öffentlich).
Konzept: `docs/superpowers/specs/2026-12-26-assessment-assistent-design.md`. Freigegebene Konzepte liegen unter `docs/superpowers/specs/`, Pläne unter `docs/superpowers/plans/`.

## Sprache

- Deutsch mit Schweizer Rechtschreibung (ss statt ß, «» als Anführungszeichen).
- Knapp und präzise. Nur Ergebnisse, Entscheide, Fragen und Probleme melden.
- Annahmen und offene Punkte als «bestätigt» oder «offen» kennzeichnen.

## Arbeitsweise

- Mit den Superpowers-Skills arbeiten: brainstorming, writing-plans, executing-plans,
  test-driven-development, verification-before-completion.
- Kein Code vor freigegebenem Konzept und Plan.
- Eine Aufgabe nach der anderen. Pro Vorhaben ein Branch und ein Pull Request.
- Sichtbare Neuerungen zuerst als Mockup zeigen.
- Entscheide (Merge, Varianten, Modellwahl) als anklickbare Karte zeigen.
- Bei jeder Änderung an App oder Sammler prüfen: Passt das Regelwerk noch, fehlt eine Regel, stimmen Aufgaben und Anleitungen?
  Neue Werte des Sammlers brauchen eine Regel oder einen Entscheid in `listen/abdeckung.yaml` (Test `AbdeckungTests`).
- Gehört ein Thema in einen neuen Chat, darauf hinweisen und einen Einstiegstext liefern.

## Modelle und Prüfungen

- Standard ist Sonnet 5.6. Ist Opus 5.6 oder Fable 5.2 besser geeignet, beim Start kurz
  begründen und Guy wählen lassen.
- Prüfungen nur nach grösseren Paketen, mit 3 Prüfern auf Fable 5.2, ersatzweise Opus 5.6.
  Nicht selbst starten, sondern Guy erinnern.

## Feste Regeln

- Der Sammler liest nur. Er ändert und installiert nichts und überträgt keine gesammelten Daten.
  Einzige Ausnahme: Auf Klick legt er auf dem Verwaltungsserver seine eigene geplante Aufgabe an, ändert, startet oder entfernt sie
  (samt `zeitplan.json` in seinem Ordner, Entscheid von Guy, 01.01.2027).
  Einzige Verbindung ins Internet: lesende Abfragen an Microsoft im Modus «Entra ID».
- Der Vergleich ist reine Logik ohne KI.
- Jede Regel braucht eine öffentliche Herstellerquelle und das Datum «Stand der Quelle» (`stand_der_quelle`): der Tag, von dem die
  gelesene Fassung der Seite stammt.
- Eigene Schwellenwerte (z. B. Abstürze pro Tag) immer als «Erfahrungswert fleXunite» ausweisen.
- Aus Ereignisprotokollen keine Benutzernamen und Dokumentnamen übernehmen.
- Keine Inhalte aus Unterlagen von Kunden oder Auftraggebern, auch nicht umformuliert.
- Keine echten Kundendaten in Repository, Tests, Screenshots oder Chats. Nur erfundene Daten.
- Keine Geheimnisse im Repository.
