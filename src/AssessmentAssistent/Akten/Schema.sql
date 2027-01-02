CREATE TABLE IF NOT EXISTS akte(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  name TEXT NOT NULL,
  name_schluessel TEXT NOT NULL UNIQUE,   -- Grossschreibung mit Umlauten, NOCASE von SQLite kennt nur ASCII
  stand TEXT NOT NULL,
  erstellt TEXT NOT NULL,
  daten_vom TEXT,
  ki_erlaubt INTEGER NOT NULL DEFAULT 0,  -- Der Kunde hat KI-Hinweisen zugestimmt
  ki_analyse_erlaubt INTEGER NOT NULL DEFAULT 0,  -- Der Kunde hat der KI-Analyse zugestimmt, unabhängig von den Hinweisen
  ki_erlaubt_am TEXT,                     -- Wann der Berater die Zustimmung bestätigt hat, leer bei älteren
  ki_analyse_erlaubt_am TEXT,
  ereignis_tage INTEGER NOT NULL DEFAULT 14);    -- So weit zurück zählen die Ereignisse mehrerer Abende

CREATE TABLE IF NOT EXISTS import(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  akte_id INTEGER NOT NULL REFERENCES akte(id) ON DELETE CASCADE,
  modus TEXT NOT NULL,
  sha256 TEXT NOT NULL,
  beginn TEXT NOT NULL,
  tage INTEGER NOT NULL,
  administrator INTEGER NOT NULL,
  importiert TEXT NOT NULL,
  UNIQUE(akte_id, sha256));

CREATE TABLE IF NOT EXISTS system(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  import_id INTEGER NOT NULL REFERENCES import(id) ON DELETE CASCADE,
  name TEXT NOT NULL,
  rolle TEXT,                             -- Worker, Server, Verwaltungsserver oder EntraId. Leer bei Importen von früher, dann gilt der Modus des Imports
  UNIQUE(import_id, name, rolle));        -- Wer den Sammler auf einem Verwaltungsserver startet, kann diesen auch als Server oder Worker lesen

CREATE TABLE IF NOT EXISTS bereich(
  system_id INTEGER NOT NULL REFERENCES system(id) ON DELETE CASCADE,
  name TEXT NOT NULL,
  status TEXT NOT NULL,
  grund TEXT NOT NULL,
  nicht_lesbar TEXT NOT NULL,             -- JSON-Liste
  import_id INTEGER REFERENCES import(id) ON DELETE CASCADE,    -- Kontrolle, die den Bereich neu las. Leer: vom Import des Systems
  versuch_id INTEGER REFERENCES import(id) ON DELETE SET NULL,  -- Kontrolle, die den Bereich nicht lesen konnte
  versuch_grund TEXT,
  PRIMARY KEY(system_id, name));

-- Was der Import des Systems gelesen hatte, bevor eine Kontrolle den Bereich ersetzte. Wird sie entfernt, gilt es wieder.
CREATE TABLE IF NOT EXISTS bereich_vorher(
  system_id INTEGER NOT NULL REFERENCES system(id) ON DELETE CASCADE,
  name TEXT NOT NULL,
  status TEXT NOT NULL,
  grund TEXT NOT NULL,
  nicht_lesbar TEXT NOT NULL,             -- JSON-Liste
  inhalt BLOB,                            -- leer, wenn nichts gelesen war
  PRIMARY KEY(system_id, name));

CREATE TABLE IF NOT EXISTS rohdatei(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  import_id INTEGER NOT NULL REFERENCES import(id) ON DELETE CASCADE,
  system_id INTEGER REFERENCES system(id) ON DELETE CASCADE,   -- leer: Datei gehört zum ganzen ZIP
  pfad TEXT NOT NULL,
  inhalt BLOB NOT NULL);
CREATE INDEX IF NOT EXISTS rohdatei_import ON rohdatei(import_id);
CREATE INDEX IF NOT EXISTS rohdatei_system ON rohdatei(system_id);

-- Die Ereignisse jedes Laufs, auch wenn ein neueres ZIP den Rest ersetzt hat. Hängt nicht am System: Dieses wird bei jedem Import neu angelegt.
CREATE TABLE IF NOT EXISTS abend(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  import_id INTEGER NOT NULL REFERENCES import(id) ON DELETE CASCADE,
  system TEXT NOT NULL,
  art TEXT NOT NULL,                      -- Worker (auch für Server), Verwaltungsserver oder EntraId
  beginn TEXT NOT NULL,
  inhalt BLOB NOT NULL);
CREATE INDEX IF NOT EXISTS abend_import ON abend(import_id);

CREATE TABLE IF NOT EXISTS bewertung(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  akte_id INTEGER NOT NULL REFERENCES akte(id) ON DELETE CASCADE,
  am TEXT NOT NULL,
  regelstand TEXT NOT NULL,
  regeln_sha256 TEXT NOT NULL,
  schwellen TEXT NOT NULL,
  grenzwerte TEXT,                        -- leer bei Bewertungen von früher, dann gelten die Einstellungen
  listen TEXT,                            -- JSON mit Terminen und Ballast, leer bei Bewertungen von früher, dann gelten die mitgelieferten
  programme TEXT);                        -- JSON mit dem Ergebnis der Programmprüfung, leer bei Bewertungen von früher

CREATE TABLE IF NOT EXISTS ergebnis(
  bewertung_id INTEGER NOT NULL REFERENCES bewertung(id) ON DELETE CASCADE,
  regel_id TEXT NOT NULL,
  inhalt TEXT NOT NULL,                   -- JSON mit dem vollständigen Text der Regel, damit die Bewertung nachvollziehbar bleibt
  PRIMARY KEY(bewertung_id, regel_id));

CREATE TABLE IF NOT EXISTS bearbeitung(
  akte_id INTEGER NOT NULL REFERENCES akte(id) ON DELETE CASCADE,
  regel_id TEXT NOT NULL,
  titel TEXT,
  begruendung TEXT,
  massnahme TEXT,
  akzeptiert_weil TEXT,
  akzeptiert_bei_wert TEXT,
  PRIMARY KEY(akte_id, regel_id));

CREATE TABLE IF NOT EXISTS auswahl(
  akte_id INTEGER NOT NULL REFERENCES akte(id) ON DELETE CASCADE,
  platz INTEGER NOT NULL,
  regel_id TEXT NOT NULL,
  PRIMARY KEY(akte_id, platz));

CREATE TABLE IF NOT EXISTS einstellung(
  schluessel TEXT PRIMARY KEY,
  wert TEXT NOT NULL);

CREATE TABLE IF NOT EXISTS ki_hinweis(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  akte_id INTEGER NOT NULL REFERENCES akte(id) ON DELETE CASCADE,
  quelle TEXT NOT NULL COLLATE NOCASE,
  ereignis_id INTEGER NOT NULL,
  ursache TEXT NOT NULL,
  empfehlung TEXT NOT NULL,
  modell TEXT NOT NULL,
  am TEXT NOT NULL,
  uebernommen INTEGER NOT NULL DEFAULT 0,
  UNIQUE(akte_id, quelle, ereignis_id));

-- Nur wann welcher Bericht entstand. Die Dateien selbst speichert die App nicht.
CREATE TABLE IF NOT EXISTS bericht(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  akte_id INTEGER NOT NULL REFERENCES akte(id) ON DELETE CASCADE,
  art TEXT NOT NULL,                      -- EineSeite oder Voll
  format TEXT NOT NULL,                   -- pdf oder docx
  am TEXT NOT NULL,
  pruefsumme TEXT NOT NULL);              -- SHA-256 über den Inhalt, zeigt spätere Änderungen

-- Auswertungen, die der Berater aus dem vollen Bericht genommen hat.
CREATE TABLE IF NOT EXISTS nicht_im_bericht(
  akte_id INTEGER NOT NULL REFERENCES akte(id) ON DELETE CASCADE,
  auswertung TEXT NOT NULL,
  PRIMARY KEY(akte_id, auswertung));

-- Alles, was an die KI ging, aufgezeichnet vor dem Senden.
CREATE TABLE IF NOT EXISTS ki_uebertragung(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  akte_id INTEGER NOT NULL REFERENCES akte(id) ON DELETE CASCADE,
  am TEXT NOT NULL,
  funktion TEXT NOT NULL,                 -- Hinweis, Analyse oder Nachfrage
  inhalt TEXT,                            -- wörtlich, leer nach dem Entfernen des Imports, auf dem er beruhte
  ergebnis TEXT NOT NULL,                 -- offen, beantwortet oder gescheitert
  modell TEXT);

-- Auf welchen Importen der Inhalt beruht.
CREATE TABLE IF NOT EXISTS ki_uebertragung_import(
  ki_uebertragung_id INTEGER NOT NULL REFERENCES ki_uebertragung(id) ON DELETE CASCADE,
  import_id INTEGER NOT NULL REFERENCES import(id) ON DELETE CASCADE,
  PRIMARY KEY(ki_uebertragung_id, import_id));

-- «angaben» und «antwort» als JSON mit Ersatznamen, «namen» als JSON mit der Zuordnung zu den echten.
CREATE TABLE IF NOT EXISTS ki_analyse(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  akte_id INTEGER NOT NULL REFERENCES akte(id) ON DELETE CASCADE,
  regel_id TEXT NOT NULL,
  ki_uebertragung_id INTEGER NOT NULL REFERENCES ki_uebertragung(id) ON DELETE CASCADE,
  daten_vom TEXT NOT NULL,
  angaben TEXT NOT NULL,
  namen TEXT NOT NULL,
  antwort TEXT NOT NULL,
  modell TEXT NOT NULL,
  am TEXT NOT NULL,
  uebernommen INTEGER NOT NULL DEFAULT 0,
  UNIQUE(akte_id, regel_id));

CREATE TABLE IF NOT EXISTS ki_frage(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  ki_analyse_id INTEGER NOT NULL REFERENCES ki_analyse(id) ON DELETE CASCADE,
  frage TEXT NOT NULL,                    -- mit Ersatznamen
  antwort TEXT NOT NULL,                  -- JSON mit Ersatznamen
  modell TEXT NOT NULL,
  am TEXT NOT NULL);

-- Wie weit der Berater mit einer Anleitung ist. Hängt an der Regel und übersteht wie «bearbeitung» neue Bewertungen und Importe.
CREATE TABLE IF NOT EXISTS behebung(
  akte_id INTEGER NOT NULL REFERENCES akte(id) ON DELETE CASCADE,
  regel_id TEXT NOT NULL,
  begonnen TEXT NOT NULL,
  regel_sha256 TEXT,                      -- was die Regel beim ersten Häkchen verlangte, zeigt spätere Änderungen
  behoben TEXT,                           -- wann die App zum ersten Mal sah, dass der Fehler weg ist. Kommt er wieder, heisst er «wieder aufgetreten»
  PRIMARY KEY(akte_id, regel_id));

CREATE TABLE IF NOT EXISTS behebung_schritt(
  akte_id INTEGER NOT NULL,
  regel_id TEXT NOT NULL,
  schritt TEXT NOT NULL,                  -- Kennung aus der Anleitung
  am TEXT NOT NULL,
  behebt INTEGER NOT NULL DEFAULT 0,      -- 1: Der Schritt ändert etwas. Ab hier zählt die Kontrolle
  weg TEXT,                               -- Gruppenrichtlinie, Intune oder Lokal, wenn der Schritt eine Auswahl bot
  PRIMARY KEY(akte_id, regel_id, schritt),
  FOREIGN KEY(akte_id, regel_id) REFERENCES behebung(akte_id, regel_id) ON DELETE CASCADE);

-- Was beim ersten Häkchen galt. Die Prüfsumme statt der Nummer des Imports: Ersetzt ein neues ZIP den Import, gibt es die Nummer nicht mehr.
CREATE TABLE IF NOT EXISTS behebung_vorher(
  akte_id INTEGER NOT NULL,
  regel_id TEXT NOT NULL,
  system TEXT NOT NULL,
  rolle TEXT NOT NULL,
  wert TEXT NOT NULL,                     -- bei Ereignissen und Konten nur die Anzahl
  gelesen TEXT NOT NULL,
  import_sha256 TEXT NOT NULL,
  PRIMARY KEY(akte_id, regel_id, system, rolle),
  FOREIGN KEY(akte_id, regel_id) REFERENCES behebung(akte_id, regel_id) ON DELETE CASCADE);

-- Alle Applikationen aus den Importen dieses Geräts. Bewusst ohne Bezug zu einer Akte: Woher ein Name stammt, steht hier nicht.
CREATE TABLE IF NOT EXISTS applikation(
  schluessel TEXT PRIMARY KEY,            -- Name und Hersteller in Grossschreibung
  name TEXT NOT NULL,                     -- ohne Version
  hersteller TEXT NOT NULL,
  bekannt_seit TEXT NOT NULL);            -- nur der Tag

PRAGMA user_version = 17;
