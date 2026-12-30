CREATE TABLE IF NOT EXISTS akte(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  name TEXT NOT NULL,
  name_schluessel TEXT NOT NULL UNIQUE,   -- Grossschreibung mit Umlauten, NOCASE von SQLite kennt nur ASCII
  stand TEXT NOT NULL,
  erstellt TEXT NOT NULL,
  daten_vom TEXT,
  ki_erlaubt INTEGER NOT NULL DEFAULT 0);  -- Der Kunde hat KI-Hinweisen zugestimmt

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
  PRIMARY KEY(system_id, name));

CREATE TABLE IF NOT EXISTS rohdatei(
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  import_id INTEGER NOT NULL REFERENCES import(id) ON DELETE CASCADE,
  system_id INTEGER REFERENCES system(id) ON DELETE CASCADE,   -- leer: Datei gehört zum ganzen ZIP
  pfad TEXT NOT NULL,
  inhalt BLOB NOT NULL);
CREATE INDEX IF NOT EXISTS rohdatei_import ON rohdatei(import_id);
CREATE INDEX IF NOT EXISTS rohdatei_system ON rohdatei(system_id);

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

PRAGMA user_version = 9;
