// Baut ein ZIP im Format des Sammlers, Version 1. Alle Namen und Werte sind erfunden.
const { crc32 } = require('zlib');
const { createHash } = require('crypto');

// Unkomprimiertes ZIP: je Datei ein Kopf mit Inhalt, am Ende das Verzeichnis
function zip(dateien) {
  const teile = [], verzeichnis = [];
  let ort = 0;
  for (const [pfad, text] of Object.entries(dateien)) {
    const name = Buffer.from(pfad), inhalt = Buffer.from(text);
    const angaben = Buffer.alloc(26);
    angaben.writeUInt16LE(20, 0);
    angaben.writeUInt16LE(0x0800, 2); // Namen in UTF-8
    angaben.writeUInt32LE(crc32(inhalt), 10);
    angaben.writeUInt32LE(inhalt.length, 14);
    angaben.writeUInt32LE(inhalt.length, 18);
    angaben.writeUInt16LE(name.length, 22);
    const kopf = Buffer.concat([Buffer.from('PK\x03\x04', 'latin1'), angaben, name, inhalt]);
    const ende = Buffer.alloc(14);
    ende.writeUInt32LE(ort, 10);
    verzeichnis.push(Buffer.concat([Buffer.from('PK\x01\x02', 'latin1'), Buffer.from([20, 0]), angaben, ende.subarray(0, 14), name]));
    teile.push(kopf);
    ort += kopf.length;
  }
  const liste = Buffer.concat(verzeichnis), schluss = Buffer.alloc(22);
  schluss.write('PK\x05\x06', 'latin1');
  schluss.writeUInt16LE(verzeichnis.length, 8);
  schluss.writeUInt16LE(verzeichnis.length, 10);
  schluss.writeUInt32LE(liste.length, 12);
  schluss.writeUInt32LE(ort, 16);
  return Buffer.concat([...teile, liste, schluss]);
}

/** Was der Sammler über Ereignisse schreibt. @param weitere [Quelle, ID, Stufe, Anzahl] */
exports.ereignisse = (weitere, tage = 14) => ({
  TageGewaehlt: 14, LetzterStart: '2026-12-24T03:10:00',
  Protokolle: [{ Name: 'Application', Lesbar: true, Grund: '', AeltesterEintrag: '2026-12-03T08:00:00', TageGelesen: tage }],
  Quellen: [], Gruppen: [],
  Weitere: weitere.map(([Quelle, Id, Stufe, Anzahl]) => ({ Quelle, Id, Protokoll: 'Application', Stufe, Anzahl })),
});

/** @param systeme { Systemname: { Bereich: Daten } }, null heisst «nicht gelesen». Eine Kontrolle nennt nur einzelne Bereiche. */
exports.sammlerZip = (systeme, { modus = 'Worker', beginn = '2026-12-26T09:00:00', kontrolle = false } = {}) => {
  const bereiche = [];
  const dateien = { 'sammler.json': JSON.stringify({ Format: kontrolle ? 4 : 1, Version: '1.0', Modus: kontrolle ? 'Verwaltungsserver' : modus, Beginn: beginn, Ende: beginn, Administrator: true, Tage: 14 }) };
  for (const [system, inhalt] of Object.entries(systeme))
    for (const [bereich, daten] of Object.entries(inhalt)) {
      bereiche.push({ System: system, Bereich: bereich, Status: daten ? 'gelesen' : 'nicht gelesen', Grund: daten ? '' : 'Modul fehlt', NichtLesbar: [], ...(kontrolle && { Rolle: 'Worker' }) });
      if (daten) dateien[`systeme/${system}/${bereich}.json`] = JSON.stringify(daten);
    }
  dateien['bereiche.json'] = JSON.stringify(bereiche);
  dateien['pruefsummen.txt'] = Object.entries(dateien).map(([p, t]) => `${createHash('sha256').update(t).digest('hex')}  ${p}\r\n`).join('');
  return zip(dateien);
};
