// Viele Abende in einer Akte, im Browser und mit den mitgelieferten Regeln. Läuft als Teil von durchlauf.js,
// allein mit NUR=verlauf node durchlauf.js. Alle Namen und Zahlen sind erfunden.
const assert = require('assert/strict');
const fs = require('fs'), path = require('path');
const { sammlerZip } = require('./zip-erzeugen');

const zwei = n => String(n).padStart(2, '0');
const tagtext = tag => new Date(Date.UTC(2026, 10, 29 + tag)).toISOString().slice(0, 10);
/** Ein Lauf um 20 Uhr, die Protokolle beginnen um 1 Uhr neu. */
function ereignis(tag, anzahl) {
  const t = tagtext(tag), zeiten = Array.from({ length: anzahl }, (_, i) => `${t}T${zwei(8 + i)}:15:00`).reverse();
  return { TageGewaehlt: 14, Von: `${tagtext(tag - 14)}T20:00:00`, Bis: `${t}T20:00:00`, LetzterStart: '2026-11-20T03:00:00', DoppelteStunden: [],
    Protokolle: [{ Name: 'Application', Lesbar: true, Grund: '', AeltesterEintrag: `${t}T01:00:00`, TageGelesen: 0.8, SeitStart: false, VorStart: 0 }],
    Quellen: [{ Quelle: 'Application Error', Protokoll: 'Application', Ids: [1000], Gelesen: true, Grund: '' }], Weitere: [],
    Gruppen: anzahl ? [{ Quelle: 'Application Error', Id: 1000, Protokoll: 'Application', Stufe: 'Fehler', Programm: 'OUTLOOK.EXE', Modul: 'beispiel-addin.dll', Code: '', Textklasse: '', Anzahl: anzahl, AnzahlBenutzer: 1,
      Erste: zeiten.at(-1), Letzte: zeiten[0], Zeitpunkte: zeiten, JeStunde: Object.fromEntries(zeiten.map(z => [z.slice(0, 13), 1])) }] : [] };
}

/** Abstürze ab dem neunten Tag. CTX-W003 antwortet am 6. und 7. Tag nicht. */
function abend(tag, worker = 3) {
  const systeme = {};
  for (let i = 1; i <= worker; i++) systeme[`CTX-W${String(i).padStart(3, '0')}`] = i === 3 && (tag === 6 || tag === 7) ? { defender: null, ereignis: null }
    : { defender: { Zustand: { AMRunningMode: 'Normal', RealTimeProtectionEnabled: tag === 14 } }, ereignis: ereignis(tag, tag >= 9 && i <= 2 ? i + 1 : 0) };
  return sammlerZip(systeme, { beginn: `${tagtext(tag)}T20:00:00` });
}

exports.verlauf = async (page, URL, tmp, bild) => {
  const klick = name => page.getByRole('button', { name, exact: true }).click(), text = t => page.getByText(t, { exact: true }).first().waitFor();
  const schmal = async n => {
    await page.setViewportSize({ width: 390, height: 800 });
    assert.deepEqual(await page.evaluate(() => [document.scrollingElement, document.getElementById('inhalt')].map(e => e.scrollWidth - e.clientWidth)), [0, 0], `${n}: kein waagrechtes Scrollen bei Breite 390`);
    await bild(n + '-schmal');
    await page.setViewportSize({ width: 1280, height: 800 });
  };
  const ordner = path.join(tmp, 'abende');
  fs.mkdirSync(ordner);
  const schreibe = (tag, worker) => { const p = path.join(ordner, `Sammler_MGMT-01_${tagtext(tag)}_200000.zip`); fs.writeFileSync(p, abend(tag, worker)); return p; };
  const waehle = async (kunde, dateien) => {
    await page.goto(`${URL}/#/import`);
    await page.getByRole('heading', { level: 1, name: 'ZIP importieren' }).waitFor();
    await page.getByLabel('Kunde', { exact: true }).selectOption({ label: 'Neuer Kunde' }).catch(() => {});
    if (kunde.neu) await page.getByLabel('Name des Kunden').fill(kunde.neu); else await page.getByLabel('Kunde', { exact: true }).selectOption({ label: kunde.alt });
    await page.getByLabel('ZIP des Sammlers').setInputFiles(dateien);
  };

  // Zuerst ein einzelner Abend: Die Seite bleibt wie bisher
  const abende = Array.from({ length: 14 }, (_, i) => schreibe(i + 1));
  await waehle({ neu: 'Abend AG' }, abende[7]);
  await klick('Importieren');
  await text('In «Abend AG» importiert: CTX-W001, CTX-W002 und CTX-W003.');
  await page.getByRole('link', { name: 'Akte öffnen', exact: true }).click();
  await page.locator('h1[data-seite="Überblick"]').waitFor();
  const akte = page.url().match(/akte\/(\d+)/)[1];
  await page.goto(`${URL}/#/akte/${akte}/ereignisse`);
  await page.getByRole('heading', { level: 2, name: 'Auffällig', exact: true }).waitFor();
  assert.equal(await page.getByRole('group', { name: 'Zeitraum' }).count(), 0);

  // Alle auf einmal, in falscher Reihenfolge: eine Frage, eine Meldung. Der schon importierte Abend scheitert sichtbar
  await waehle({ alt: 'Abend AG' }, [...abende].reverse().sort((a, b) => a.length - b.length || (a < b ? 1 : -1)));
  await text('14 ZIPs gewählt, vom 30.11.2026 bis 13.12.2026');
  await klick('Importieren');
  await page.getByText(/^Schon in der Akte: CTX-W001, CTX-W002, CTX-W003\. Ersetzt wird nur, was älter ist\./).waitFor();
  await bild('verlauf-frage');
  await klick('Ersetzen');
  await page.getByRole('heading', { level: 2, name: '13 ZIPs in «Abend AG» übernommen' }).waitFor({ timeout: 30000 });
  await text('Alles andere gilt vom neusten Abend, 13.12.2026.');
  await text('CTX-W003 war an 2 Abenden nicht lesbar. Der letzte gelesene Stand bleibt.');
  await page.getByText('Sammler_MGMT-01_2026-12-07_200000.zip: Dieses ZIP ist schon importiert.').waitFor();
  await bild('verlauf-import');
  await schmal('verlauf-import');
  await page.getByRole('link', { name: 'Verlauf ansehen' }).click();

  const proTag = page.getByRole('group', { name: 'Auffällig pro Tag, Worker' }), gelesen = page.getByRole('group', { name: 'Gelesene Tage pro Worker' });
  await proTag.waitFor();
  const felder = async zeile => (await zeile.getByRole('cell').allInnerTexts()).map(t => t.trim()).slice(1);
  assert.deepEqual(await felder(proTag.getByRole('row').nth(1)), ['0', '0', '0', '0', '0', '0', '0', '0', '5', '5', '5', '5', '5', '5', '30', '2']);
  await proTag.getByText('zum ersten Mal am 8.12.').waitFor();
  assert.match((await felder(gelesen.getByRole('row').nth(3))).join(' '), /–.*–.*12 von 14$/s);
  await text('CTX-W003: am 5.12. und 6.12. nicht gelesen. Diese Tage fehlen, sie zählen nicht als ruhig.');
  await page.getByText('Jede Nacht fehlen rund 5 Stunden: Der Sammler liest um 20:00, die Protokolle beginnen um 01:00 neu.').waitFor();
  await bild('verlauf-ereignisse');
  await schmal('verlauf-ereignisse');

  // Ein kürzerer Zeitraum gilt sofort, auch für den Befund. 30 Tage scrollen nur in der Tabelle
  await klick('Letzte 7 Tage');
  await page.getByRole('button', { name: 'Letzte 7 Tage', pressed: true }).waitFor();
  assert.equal((await felder(proTag.getByRole('row').nth(1))).length, 9);
  await klick('Letzte 30 Tage');
  await page.getByRole('button', { name: 'Letzte 30 Tage', pressed: true }).waitFor();
  const dreissig = await felder(proTag.getByRole('row').nth(1));
  assert.deepEqual([dreissig.length, dreissig[0]], [32, '–'], 'Ein nicht gelesener Tag ist keine Null');
  await text('Vor dem 30.11. ist nichts gelesen.');
  await bild('verlauf-dreissig');
  await schmal('verlauf-dreissig');
  await klick('Letzte 14 Tage');
  await page.getByRole('button', { name: 'Letzte 14 Tage', pressed: true }).waitFor();

  // Ein früherer Abend lässt sich einzeln entfernen
  await page.goto(`${URL}/#/akte/${akte}/verwalten`);
  const importe = page.getByRole('region', { name: 'Importierte Daten' });
  await importe.getByRole('button', { name: 'Import entfernen: Nur Ereignisse, früherer Abend vom 08.12.2026' }).click();
  await importe.getByText('Ereignisse vom 08.12.2026 aus «Abend AG» entfernen?').waitFor();
  await importe.getByRole('button', { name: 'Endgültig entfernen' }).click();
  await importe.getByRole('button', { name: /vom 08\.12\.2026/ }).waitFor({ state: 'detached' });
  await page.goto(`${URL}/#/akte/${akte}/ereignisse`);
  assert.equal((await (await proTag.waitFor(), felder(proTag.getByRole('row').nth(1))))[8], '–');

  // Grösse wie bei einem Kunden: 14 Abende mit 20 Workern
  const gross = Array.from({ length: 14 }, (_, i) => schreibe(i + 1, 20)), start = Date.now();
  await waehle({ neu: 'Grosse Abend AG' }, gross);
  await klick('Importieren');
  await page.getByRole('heading', { level: 2, name: '14 ZIPs in «Grosse Abend AG» übernommen' }).waitFor({ timeout: 60000 });
  console.log(`14 Abende mit 20 Workern in ${((Date.now() - start) / 1000).toFixed(1)} s importiert`);
};
