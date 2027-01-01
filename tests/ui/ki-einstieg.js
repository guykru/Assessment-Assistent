// Der Reiter «KI» im Browser: einrichten, zustimmen, mit einem Klick zu jeder Vorschau. Läuft vor ki-analyse.js, noch ohne Schlüssel.
// Alle Namen und Antworten sind erfunden.
const assert = require('assert/strict');
const { anfragen } = require('./anfragen');
const { sammlerZip } = require('./zip-erzeugen');

exports.kiEinstieg = async (page, URL, kiAnfragen, schluessel, bild, worker) => {
  const klick = (name, ort = page) => ort.getByRole('button', { name, exact: true }).click();
  const reiter = async name => { await page.getByRole('navigation', { name: 'Akte' }).getByRole('link', { name: new RegExp(`^${name}( \\d+( offen)?)?$`) }).click(); await page.locator(`h1[data-seite="${name}"]`).waitFor(); };
  const api = async (pfad, methode, data) => { const a = await anfragen(page).fetch(`${URL}/api/${pfad}`, { method: methode, data }); assert.ok(a.ok(), `${pfad}: ${await a.text()}`); return a; };
  const schmal = async n => {
    await page.setViewportSize({ width: 390, height: 800 });
    assert.deepEqual(await page.evaluate(() => [document.scrollingElement, document.getElementById('inhalt')].map(e => e.scrollWidth - e.clientWidth)), [0, 0], `${n}: kein waagrechtes Scrollen bei Breite 390`);
    await bild(n + '-schmal');
    await page.setViewportSize({ width: 1280, height: 800 });
  };
  const karte = name => page.getByRole('region', { name, exact: true });
  const einrichten = karte('KI einrichten'), befunde = karte('Befunde analysieren'), ereignisse = karte('Unbekannte Ereignisse erklären');
  const kasten = page.getByRole('group', { name: 'Zustimmung des Kunden' }), feld = name => kasten.getByRole('checkbox', { name });
  const NICHTS = 'Zurzeit gibt es nichts, wozu die KI etwas sagen kann.';

  const { id } = await (await api('akten', 'POST', { name: 'Beispiel Handels AG' })).json();
  await page.goto(`${URL}/#/akte/${id}/ki`);
  await page.getByText(NICHTS).waitFor(); // Noch keine Daten

  const daten = w => ({ ...worker(w), ereignis: { ...worker(w).ereignis, Weitere: [
    { Quelle: 'Application Hang', Id: 1002, Protokoll: 'Application', Stufe: 'Fehler', Anzahl: 5 }, { Quelle: 'Application Hang', Id: 1002, Protokoll: 'Application', Stufe: 'Warnung', Anzahl: 2 },
    { Quelle: 'Beispiel Handels Dienst', Id: 7, Protokoll: 'Application', Stufe: 'Fehler', Anzahl: 1 }] } });
  const zip = sammlerZip({ 'CTX-W001': daten(12), 'CTX-W002': daten(6) }, { beginn: '2026-12-26T18:00:00' });
  assert.ok((await anfragen(page).post(`${URL}/api/akten/${id}/import`, { data: zip, headers: { 'Content-Type': 'application/zip' } })).ok());

  // Einrichten: Schritt 1 Schlüssel, Schritt 2 Zustimmung
  await page.reload();
  await karte('Danach möglich').getByText('1 Befund zu Ereignissen analysieren: «Outlook stürzt ab»').waitFor();
  await karte('Danach möglich').getByText('1 Ereignis ohne geprüfte Regel erklären').waitFor(); // Das andere bleibt wegen seines Namens gesperrt
  assert.deepEqual((await page.getByRole('navigation', { name: 'Akte' }).getByRole('link').allInnerTexts()).map(t => t.replace(/ ?\d+( offen)?$/, '').trim()), ['Überblick', 'Befunde', 'Systeme', 'KI', 'Bericht', 'Verwalten']);
  await einrichten.getByLabel('Schlüssel von Anthropic').fill('falsch');
  await klick('Speichern', einrichten);
  await einrichten.getByRole('alert').waitFor();
  await einrichten.getByLabel('Schlüssel von Anthropic').fill(schluessel);
  await klick('Speichern', einrichten);
  await einrichten.getByText('Schlüssel eingetragen').waitFor();
  assert.ok(!(await page.content()).includes('ERFUNDEN-1234'));
  await bild('ki-einstieg-1');
  await schmal('ki-einstieg-1');

  // Nichts ist vorab gewählt, und ohne Häkchen geht es nicht weiter
  await klick('Zustimmung bestätigen', einrichten);
  const ja = kasten.getByRole('button', { name: 'Zustimmung liegt vor' });
  assert.deepEqual([await feld('Befunde analysieren').isChecked(), await feld('Unbekannte Ereignisse erklären').isChecked(), await ja.isDisabled()], [false, false, true]);
  await kasten.getByText(/^Anthropic speichert Anfragen und Antworten 30 Tage in den USA/).waitFor();
  await bild('ki-einstieg-2');
  await schmal('ki-einstieg-2');
  await feld('Unbekannte Ereignisse erklären').check();
  await ja.click();

  // Bereit, aber nur für Ereignisse
  await page.getByText('Bereit').waitFor();
  await befunde.getByText('Dafür fehlt die Zustimmung des Kunden.').waitFor();
  assert.equal(await befunde.getByRole('link', { name: 'Analysieren' }).count(), 0);

  // Erklären: Vorschau in der Zeile, erst danach geht etwas hinaus. Dasselbe Ereignis steht nur einmal da.
  const hang = ereignisse.getByRole('listitem').filter({ hasText: 'Application Hang 1002' });
  assert.equal(await hang.count(), 1);
  await hang.getByText('Fehler und Warnung · 14-mal auf 2 Workern').waitFor();
  await ereignisse.getByRole('listitem').filter({ hasText: 'Beispiel Handels Dienst' }).getByText('Name könnte den Kunden verraten').waitFor();
  assert.equal(await ereignisse.getByRole('button', { name: 'Erklären' }).count(), 1);
  await klick('Erklären', hang);
  assert.equal(await hang.locator('pre').textContent(), 'Quelle: Application Hang\nID: 1002');
  assert.equal(kiAnfragen.length, 0);
  await klick('Übertragen', hang);
  await hang.getByText('KI-Vermutung, nicht geprüft').waitFor();
  await hang.getByText('Erfundene Empfehlung.').waitFor();
  assert.equal(kiAnfragen.length, 1);
  assert.ok(!/Handels|CTX/.test(kiAnfragen[0]));

  // Zweite Zustimmung dazu, die erste bleibt angekreuzt
  await klick('Zustimmung ändern');
  const speichern = kasten.getByRole('button', { name: 'Speichern' });
  assert.deepEqual([await feld('Befunde analysieren').isChecked(), await feld('Unbekannte Ereignisse erklären').isChecked(), await speichern.isDisabled()], [false, true, true]);
  await feld('Befunde analysieren').check();
  await speichern.click();

  // Analysieren führt direkt zur Vorschau, überträgt aber nichts
  await befunde.getByRole('listitem').filter({ hasText: 'Outlook stürzt ab' }).getByText('18-mal auf 2 Workern').waitFor();
  await befunde.getByRole('link', { name: 'Analysieren' }).waitFor();
  await bild('ki-einstieg-3');
  await schmal('ki-einstieg-3');
  await befunde.getByRole('link', { name: 'Analysieren' }).click();
  const analyse = karte('KI-Analyse'), sendung = analyse.getByRole('group', { name: 'Übertragung an die KI' });
  await sendung.waitFor();
  await page.waitForFunction(() => document.activeElement.getAttribute('aria-label') === 'Übertragung an die KI');
  assert.ok(!page.url().includes('ki='), 'Neu laden öffnet die Vorschau nicht wieder');
  assert.equal(kiAnfragen.length, 1);
  await sendung.getByLabel('Die Angaben verraten den Kunden nicht').check();
  await klick('Übertragen', sendung);
  await analyse.getByText('KI-Vermutung, nicht geprüft').waitFor();
  assert.equal(kiAnfragen.length, 2);

  // Zurück: «Ansehen» mit Datum, und alles Übertragene wörtlich
  await reiter('KI');
  await befunde.getByText(/^Analyse vom \d\d\.\d\d\.\d{4}$/).waitFor();
  await page.getByText('Was bisher übertragen wurde (2)').click();
  await page.getByText('KI-Analyse: Outlook stürzt ab').waitFor();
  await bild('ki-einstieg-uebertragen');
  await befunde.getByRole('link', { name: 'Ansehen' }).click();
  await analyse.getByText('KI-Vermutung, nicht geprüft').waitFor();
  await page.waitForFunction(() => document.activeElement.classList.contains('ki'));

  // «Verwalten» nennt den Stand und führt hierher
  await reiter('Verwalten');
  await karte('KI für diesen Kunden').getByRole('link', { name: 'Zum Reiter «KI»' }).click();
  await page.locator('h1[data-seite="KI"]').waitFor();

  // Widerruf der einen lässt die andere stehen. Vorhandenes bleibt lesbar.
  await klick('Zustimmung ändern');
  await feld('Befunde analysieren').uncheck();
  await speichern.click();
  await befunde.getByText('Dafür fehlt die Zustimmung des Kunden.').waitFor();
  await befunde.getByRole('link', { name: 'Ansehen' }).waitFor();

  // Abgeschlossen: lesen und widerrufen, sonst nichts
  await api(`akten/${id}/auswahl`, 'PUT', { regelIds: ['EVT-001', 'DEF-001'] });
  await api(`akten/${id}/abschluss`, 'PUT', { abgeschlossen: true });
  await page.reload();
  await page.getByText('Die Akte ist abgeschlossen. Neue Anfragen an die KI sind gesperrt.').waitFor();
  assert.deepEqual([await page.getByRole('button', { name: 'Erklären' }).count(), await page.getByRole('link', { name: 'Analysieren' }).count(), await page.getByRole('button', { name: 'Verwerfen' }).count()], [0, 0, 0]);
  await befunde.getByRole('link', { name: 'Ansehen' }).waitFor();
  await klick('Zustimmung ändern');
  assert.ok(await feld('Befunde analysieren').isDisabled(), 'Erteilen geht nicht mehr');
  await feld('Unbekannte Ereignisse erklären').uncheck();
  await speichern.click();
  await page.getByRole('button', { name: 'Zustimmung ändern' }).waitFor({ state: 'detached' });

  await api(`akten/${id}`, 'DELETE');
  await api('ki/schluessel', 'DELETE');
  kiAnfragen.length = 0;
};
