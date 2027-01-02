// KI-Analyse im Browser, mit den mitgelieferten Regeln und einem eigenen Bestand. Läuft als Teil von durchlauf.js,
// allein mit NUR=ki node durchlauf.js. Alle Namen und Antworten sind erfunden.
const assert = require('assert/strict');
const { anfragen } = require('./anfragen');
const { sammlerZip, ereignisse } = require('./zip-erzeugen');

const absturz = (Anzahl, stunde) => {
  const zeiten = Array.from({ length: Anzahl }, (_, i) => `2026-12-26T${String(stunde + (i >> 1)).padStart(2, '0')}:${i % 2 ? '30' : '00'}:00`).reverse();
  return { Quelle: 'Application Error', Id: 1000, Stufe: 'Fehler', Programm: 'OUTLOOK.EXE', Modul: 'dokuplus.dll', Code: '0xC0000005', Textklasse: '', Anzahl, AnzahlBenutzer: 2, Grund: '', Name: '', Datei: '', Einstufung: '',
    ProgrammVersion: '16.0.17928', ModulVersion: '4.2.0', Erste: zeiten.at(-1), Letzte: zeiten[0], Zeitpunkte: zeiten };
};
const worker = anzahl => ({
  defender: { Zustand: { AMRunningMode: 'Normal', RealTimeProtectionEnabled: false } },
  ereignis: { ...ereignisse([]), Bis: '2026-12-26T18:00:00', Quellen: [{ Quelle: 'Application Error', Protokoll: 'Application', Ids: [1000], Gelesen: true, Grund: '' }], Gruppen: anzahl ? [absturz(anzahl, 8)] : [], Addins: [] },
});
const zip = beginn => sammlerZip({ 'CTX-W001': worker(12), 'CTX-W002': worker(6), 'CTX-W003': worker(0) }, { beginn });

const ANALYSE = { zusammenfassung: 'Am ehesten Modul A.', ursachen: [
  { titel: 'Modul A in Outlook', dafuer: [{ text: 'Jeder Absturz auf Worker 1 nennt Modul A.', angaben: [3, 4] }], dagegen: [{ text: 'Die Ursache kann davor liegen.', angaben: [99] }],
    pruefen: 'Das Add-in auf Worker 1 abschalten.', bedeutung: 'Bleibt es ruhig, liegt es an Modul A.' },
  { titel: '<img src=k onerror=alert(9)>', dafuer: [], dagegen: [], pruefen: 'Office auf Worker 2 reparieren.', bedeutung: 'Dann war die Installation beschädigt.' }], fehlt: ['Ein Speicherabbild von Worker 1.'] };
exports.antwort = inhalt => /"antwort"/.test(JSON.stringify(JSON.parse(inhalt).output_config)) ? { antwort: 'Ja, zuerst Worker 1 <img src=k2 onerror=alert(10)>.', angaben: [3] } : ANALYSE;

exports.worker = worker;
exports.kiAnalyse = async (page, URL, kiAnfragen, schluessel, bild, halte) => {
  const klick = (name, ort = page) => ort.getByRole('button', { name, exact: true }).click();
  const reiter = async name => { await page.getByRole('navigation', { name: 'Akte' }).getByRole('link', { name: new RegExp(`^${name}( \\d+( offen)?)?$`) }).click(); await page.locator(`h1[data-seite="${name}"]`).waitFor(); };
  const api = async (pfad, methode, data) => { const a = await anfragen(page).fetch(`${URL}/api/${pfad}`, { method: methode, data }); assert.ok(a.ok(), `${pfad}: ${await a.text()}`); return a; };
  const schmal = async n => {
    await page.setViewportSize({ width: 390, height: 800 });
    assert.deepEqual(await page.evaluate(() => [document.scrollingElement, document.getElementById('inhalt')].map(e => e.scrollWidth - e.clientWidth)), [0, 0], `${n}: kein waagrechtes Scrollen bei Breite 390`);
    await bild(n + '-schmal');
    await page.setViewportSize({ width: 1280, height: 800 });
  };
  const ki = page.getByRole('region', { name: 'KI-Analyse', exact: true });
  const importiere = beginn => anfragen(page).post(`${URL}/api/akten/${id}/import?ersetzen=true`, { data: zip(beginn), headers: { 'Content-Type': 'application/zip' } }).then(async a => assert.ok(a.ok(), await a.text()));
  const befund = async (regel = 'EVT-001') => { await page.goto(`${URL}/#/akte/${id}/befunde?befund=${regel}`); await page.reload(); await page.getByRole('region', { name: 'Befund', exact: true }).waitFor(); };

  const { id } = await (await api('akten', 'POST', { name: 'Muster Treuhand AG' })).json();
  await importiere('2026-12-26T18:00:00');

  // Ohne Schlüssel führt der Befund in den Reiter «KI». Die Zustimmung bestätigt man gleich im Befund.
  await befund();
  await ki.getByRole('link', { name: 'Schlüssel eintragen' }).click();
  await page.locator('h1[data-seite="KI"]').waitFor();
  await api('ki/schluessel', 'PUT', { schluessel });
  await befund();
  const kasten = ki.getByRole('group', { name: 'Zustimmung des Kunden' });
  await kasten.getByText(/Für das Training braucht es eine ausdrückliche Erlaubnis\.$/).waitFor();
  assert.ok(await kasten.getByRole('button', { name: 'Zustimmung liegt vor' }).isDisabled());
  await bild('ki-analyse-zustimmung');
  await schmal('ki-analyse-zustimmung');
  await kasten.getByRole('checkbox', { name: 'Befunde analysieren' }).check();
  await klick('Zustimmung liegt vor', kasten);
  await ki.getByRole('group', { name: 'Übertragung an die KI' }).waitFor(); // Weiter geht es direkt mit der Vorschau
  const { akte } = await (await api(`akten/${id}/kopf`, 'GET')).json();
  assert.deepEqual([akte.kiAnalyseErlaubt, akte.kiErlaubt], [true, false]); // Jede Zustimmung gilt für sich

  // Ein Befund zu einer Einstellung zeigt nichts davon
  const { befunde } = await (await api(`akten/${id}/befunde`, 'GET')).json();
  await befund(befunde.find(b => b.status === 'Abweichend' && !b.regel.ereignis).regel.id);
  await page.waitForLoadState('networkidle');
  assert.equal(await ki.count(), 0);

  // Vorschau: Ersatznamen, Freigabe, Häkchen
  await befund();
  await bild('ki-analyse-1');
  await klick('KI-Analyse vorbereiten', ki);
  const sendung = ki.getByRole('group', { name: 'Übertragung an die KI' }), senden = sendung.getByRole('button', { name: 'Übertragen', exact: true });
  const angaben = sendung.getByRole('list', { name: 'Angaben' });
  const fokus = () => page.evaluate(() => document.activeElement.getAttribute('aria-label') ?? document.activeElement.dataset.name ?? document.activeElement.className);
  await angaben.getByText('Modul Modul A').waitFor();
  assert.equal(await fokus(), 'Übertragung an die KI');
  assert.ok(!/CTX|dokuplus|Treuhand/i.test(await angaben.innerText()));
  assert.ok(await senden.isDisabled());
  await sendung.getByLabel('Die Angaben verraten den Kunden nicht').check();
  assert.ok(await senden.isEnabled());
  await sendung.getByRole('row').filter({ hasText: 'dokuplus.dll' }).getByRole('checkbox').check();
  await angaben.getByText('Modul dokuplus.dll').waitFor();
  await page.waitForFunction(() => document.activeElement.dataset.name === 'dokuplus.dll');
  assert.ok(await senden.isDisabled(), 'Eine neue Vorschau braucht ein neues Häkchen');
  await sendung.getByRole('row').filter({ hasText: 'dokuplus.dll' }).getByRole('checkbox').uncheck();
  await angaben.getByText('Modul Modul A').waitFor();
  assert.match(await sendung.getByRole('row').filter({ hasText: 'CTX-W001' }).innerText(), /Namen von Servern gehen nie mit[^]*nicht möglich/);
  assert.match(await sendung.getByRole('row').filter({ hasText: 'dokuplus.dll' }).innerText(), /Unbekanntes Programm\. Der Name könnte den Kunden verraten\./);
  await sendung.getByText('Den ganzen Text ansehen').click();
  await sendung.locator('pre').getByText('Feste Anweisung der App').waitFor();
  await sendung.getByText('Den ganzen Text ansehen').click();
  await schmal('ki-analyse-2');
  await bild('ki-analyse-2');

  // Neue Daten nach der Vorschau: Nichts geht hinaus, die Vorschau erscheint neu
  const einziger = sammlerZip({ 'CTX-W004': worker(14) }, { beginn: '2026-12-26T19:00:00' });
  assert.ok((await anfragen(page).post(`${URL}/api/akten/${id}/import?ersetzen=true`, { data: einziger, headers: { 'Content-Type': 'application/zip' } })).ok());
  await sendung.getByLabel('Die Angaben verraten den Kunden nicht').check();
  await senden.click();
  await ki.getByText('Die Daten haben sich geändert. Bitte die neue Vorschau prüfen.').waitFor();
  assert.equal(kiAnfragen.length, 0);
  assert.ok(await senden.isDisabled());
  await angaben.getByText(/auf 3 von 4 Workern/).waitFor();
  // Während die KI antwortet: Auch nach dem Neuladen steht da, dass eine Anfrage läuft
  halte.an();
  await sendung.getByLabel('Die Angaben verraten den Kunden nicht').check();
  await senden.click();
  await ki.getByText(/^Die KI antwortet gleich/).waitFor();
  assert.equal(await sendung.getByRole('checkbox', { disabled: false }).count(), 0);
  await befund();
  await ki.getByText(/^Die KI antwortet noch auf eine frühere Anfrage/).waitFor();
  assert.equal(await ki.getByRole('button').count(), 0);
  halte.los();

  // Ergebnis mit echten Namen
  await ki.getByText('KI-Vermutung, nicht geprüft').waitFor();
  assert.equal(kiAnfragen.length, 1);
  assert.ok(!/CTX|dokuplus|Muster|Treuhand/i.test(kiAnfragen[0]));
  assert.match(await ki.innerText(), /Claude Opus 5\.6 · \d\d\.\d\d\.\d{4}, \d\d:\d\d/);
  await ki.getByText('Am ehesten dokuplus.dll.').waitFor();
  const sicht = page.getByRole('region', { name: 'Befund', exact: true });
  await sicht.getByText(/^\d+-mal auf 3 von 4 Workern · zuletzt/).waitFor(); // Bleibt sichtbar, obwohl der Rest zugeklappt ist
  await sicht.locator('summary').filter({ hasText: /^Auswertung der App: ./ }).waitFor();
  await ki.getByRole('heading', { name: 'dokuplus.dll in Outlook' }).waitFor();
  await ki.getByText('Das Add-in auf CTX-W004 abschalten.').waitFor();
  await ki.getByText('ohne Beleg in den Angaben').first().waitFor();
  await ki.getByText('<img src=k onerror=alert(9)>').waitFor();
  await ki.getByText('Angabe 3 und 4', { exact: true }).click();
  await ki.getByRole('listitem').filter({ hasText: 'dokuplus.dll in Outlook' }).getByText(/^CTX-W004: 14 Ereignisse/).waitFor();
  assert.equal(await page.locator('img[src^="k"]').count(), 0);
  await bild('ki-analyse-3');
  await schmal('ki-analyse-3');

  // Nachfragen
  await ki.getByLabel('Nachfragen').fill('Betrifft es auch ctx w002 bei Treuhand?');
  await klick('Frage vorbereiten', ki);
  const nachfrage = ki.getByRole('group', { name: 'Übertragung an die KI' });
  await nachfrage.getByText('Betrifft es auch Worker 3 bei [entfernt]?', { exact: true }).waitFor();
  assert.ok(await nachfrage.getByRole('button', { name: 'Übertragen', exact: true }).isDisabled());
  await nachfrage.getByText('Dazu die bisherigen Angaben, Antworten und Fragen dieser Analyse').click();
  await nachfrage.locator('pre').getByText('Betrifft es auch Worker 3 bei [entfernt]?').waitFor();
  await bild('ki-analyse-4');
  // Wer die Frage ändert, braucht eine neue Vorschau
  await ki.getByLabel('Nachfragen').press('End');
  await ki.getByLabel('Nachfragen').pressSequentially(' Danke');
  await nachfrage.waitFor({ state: 'detached' });
  await klick('Frage vorbereiten', ki);
  await nachfrage.getByLabel('Die Frage verrät den Kunden nicht').check();
  await klick('Übertragen', nachfrage);
  await ki.getByText('Ja, zuerst CTX-W004 <img src=k2 onerror=alert(10)>.').waitFor();
  await ki.getByText('Betrifft es auch CTX-W002 bei [entfernt]? Danke').waitFor();
  await page.waitForFunction(() => document.activeElement.classList.contains('letzte'));
  assert.equal(kiAnfragen.length, 2);
  assert.ok(!/CTX|dokuplus|Muster|Treuhand/i.test(kiAnfragen[1]));
  assert.equal(await ki.getByLabel('Nachfragen').inputValue(), '');
  await schmal('ki-analyse-4');

  // Nach der zehnten Nachfrage ist das Feld weg
  const { analyse } = await (await api(`akten/${id}/ki-analysen/EVT-001`, 'GET')).json();
  for (let i = 2; i <= 10; i++) {
    const { pruefsumme } = await (await api(`akten/${id}/ki-analysen/${analyse.id}/fragen/vorschau`, 'POST', { text: `Frage ${i}?` })).json();
    await api(`akten/${id}/ki-analysen/${analyse.id}/fragen`, 'POST', { text: `Frage ${i}?`, pruefsumme });
  }
  await befund();
  await ki.getByText('Mehr als 10 Nachfragen sind zu einer Analyse nicht möglich.').waitFor();
  assert.equal(await ki.getByLabel('Nachfragen').count(), 0);

  // Übernehmen, neuer Import, neu analysieren
  await klick('In den Bericht übernehmen', ki);
  await ki.getByRole('button', { name: 'Für den Bericht vorgemerkt ✓' }).waitFor();
  await importiere('2026-12-27T18:00:00');
  await befund();
  await ki.getByText(/^Beruht auf Daten vom 26\.12\.2026/).waitFor();
  await klick('Neu analysieren', ki);
  await ki.getByText('Neu analysieren?').waitFor();
  await klick('Neue Vorschau zeigen', ki);
  await sendung.getByLabel('Die Angaben verraten den Kunden nicht').check();
  await senden.click();
  await ki.getByLabel('Nachfragen').waitFor();
  assert.equal(await ki.getByText(/^Beruht auf Daten vom/).count(), 0);
  assert.equal(await ki.getByText('Frage 9?').count(), 0);

  // Jede Übertragung steht im Reiter «KI», wörtlich
  await reiter('KI');
  await page.getByText('Was bisher übertragen wurde (12)').click();
  const uebertragen = page.getByRole('region', { name: 'An die KI übertragen' });
  assert.equal(await uebertragen.getByText('Inhalt ansehen').count(), 12);
  const letzte = uebertragen.getByRole('listitem').filter({ hasText: 'Outlook stürzt ab' }).first();
  await letzte.getByText('Inhalt ansehen').click();
  await letzte.locator('pre').getByText('Worker 1').waitFor();
  await bild('ki-analyse-5');
  await schmal('ki-analyse-5');

  // Widerruf: lesbar, aber nichts Neues
  await klick('Zustimmung ändern');
  await page.getByRole('checkbox', { name: 'Befunde analysieren' }).uncheck();
  await klick('Speichern');
  await page.getByText('Zustimmung des Kunden bestätigen').waitFor();
  await befund();
  await ki.getByRole('heading', { name: 'dokuplus.dll in Outlook' }).waitFor();
  assert.deepEqual([await ki.getByLabel('Nachfragen').count(), await ki.getByRole('button', { name: 'Neu analysieren' }).count()], [0, 0]);

  // Abgeschlossen: lesbar, ohne Knöpfe
  await api(`akten/${id}/auswahl`, 'PUT', { regelIds: ['EVT-001', 'DEF-001'] });
  await reiter('Bericht');
  await klick('Akte abschliessen');
  await klick('Trotzdem abschliessen');
  await page.getByRole('button', { name: 'Wieder öffnen' }).waitFor();
  await befund();
  await ki.getByRole('heading', { name: 'dokuplus.dll in Outlook' }).waitFor();
  assert.deepEqual(await ki.getByRole('button').allInnerTexts(), ['Angabe 3 und 4']);

  // Löschen
  await api(`akten/${id}/abschluss`, 'PUT', { abgeschlossen: false });
  await befund();
  await klick('In den Bericht übernehmen', ki);
  await ki.getByRole('button', { name: 'Für den Bericht vorgemerkt ✓' }).waitFor();
  // Weicht der Befund nicht mehr ab, kommt auch eine vorgemerkte Analyse nicht in den Bericht
  // Erst nach 14 Tagen: Solange zählen die Abstürze früherer Abende mit
  const still = { ...worker(0), ereignis: { ...worker(0).ereignis, Bis: '2027-01-20T18:00:00' } };
  const ruhig = sammlerZip({ 'CTX-W001': still, 'CTX-W002': still, 'CTX-W003': still, 'CTX-W004': still }, { beginn: '2027-01-20T18:00:00' });
  assert.ok((await anfragen(page).post(`${URL}/api/akten/${id}/import?ersetzen=true&trotzdem=true`, { data: ruhig, headers: { 'Content-Type': 'application/zip' } })).ok());
  const { status } = (await (await api(`akten/${id}/befunde`, 'GET')).json()).befunde.find(b => b.regel.id === 'EVT-001');
  assert.notEqual(status, 'Abweichend');
  await page.goto(`${URL}/#/akte/${id}/befunde?status=${status}&befund=EVT-001`);
  await ki.getByText('Der Befund weicht nicht mehr ab. Die Analyse kommt deshalb nicht in den Bericht.').waitFor();
  await klick('Analyse löschen', ki);
  await klick('Löschen', ki);
  await ki.waitFor({ state: 'detached' });
};
