// Anleitung im Befund, mit den mitgelieferten Regeln und einem eigenen Bestand. Läuft als Teil von durchlauf.js,
// allein mit NUR=anleitung node durchlauf.js. Alle Namen sind erfunden.
const assert = require('assert/strict');
const { anfragen } = require('./anfragen');
const { sammlerZip, ereignisse } = require('./zip-erzeugen');

/** @param tag Tag der Ereignisse */
const worker = (Anzahl, tag = '2026-12-26') => {
  const zeiten = Array.from({ length: Math.min(Anzahl, 3) }, (_, i) => `${tag}T0${7 - i}:12:00`);
  return { ereignis: { ...ereignisse([]), Bis: '2026-12-26T18:00:00', Quellen: [{ Quelle: 'Citrix Desktop Service', Protokoll: 'Application', Ids: [1001, 1017, 1022], Gelesen: true, Grund: '' }],
    Gruppen: Anzahl ? [{ Quelle: 'Citrix Desktop Service', Id: 1022, Stufe: 'Fehler', Programm: '', Modul: '', Code: '', Textklasse: '', Anzahl, AnzahlBenutzer: 0, Grund: '', Name: '', Datei: '', Einstufung: '', ProgrammVersion: '', ModulVersion: '', Erste: zeiten.at(-1), Letzte: zeiten[0], Zeitpunkte: zeiten }] : [] } };
};

/** DEF-008 weicht ab, wenn die Verhaltensüberwachung aus ist. */
const defender = (aus, richtlinie = []) => ({ defender: { Zustand: { AMRunningMode: 'Normal' }, Einstellungen: { DisableBehaviorMonitoring: aus }, Herkunft: { Richtlinie: richtlinie, Mdm: [], AusschluesseRichtlinie: [], AusschluesseMdm: [] } } });

exports.anleitung = async (page, URL, bild) => {
  const klick = (name, ort = page) => ort.getByRole('button', { name, exact: true }).click();
  const api = async (pfad, methode, data) => { const a = await anfragen(page).fetch(`${URL}/api/${pfad}`, { method: methode, data }); assert.ok(a.ok(), `${pfad}: ${await a.text()}`); return a; };
  const { id } = await (await api('akten', 'POST', { name: 'Muster Garten AG' })).json();
  const antwort = await anfragen(page).post(`${URL}/api/akten/${id}/import`, { data: sammlerZip({ 'CTX-W001': worker(6), 'CTX-W002': worker(0), 'CTX-W003': worker(14) }), headers: { 'Content-Type': 'application/zip' } });
  assert.ok(antwort.ok(), await antwort.text());

  const befund = page.getByRole('region', { name: 'Befund', exact: true }), teil = befund.getByRole('region', { name: 'Anleitung', exact: true });
  const feld = name => teil.getByRole('checkbox', { name, exact: true }), eintrag = page.getByRole('list', { name: 'Befunde' }).getByRole('link').filter({ hasText: 'EVT-050' });
  const oeffne = async () => { await page.goto(`${URL}/#/akte/${id}/befunde?befund=EVT-050`); await page.reload(); await teil.getByRole('progressbar').waitFor(); };
  const DIENST = 'Dienst «Citrix Desktop Service» ansehen', NEU_STARTEN = 'Dienst «Citrix Desktop Service» neu starten';

  // Vor dem ersten Häkchen: Auswertung offen, keine doppelten Schritte
  await oeffne();
  await eintrag.getByText('nicht begonnen').waitFor();
  assert.deepEqual(await teil.getByRole('heading', { level: 4 }).allInnerTexts(), ['Ursache finden', 'Beheben', 'Prüfen', 'Kontrolle', 'Hilft nichts davon?']);
  assert.deepEqual([await befund.getByRole('heading', { name: 'Nächste Schritte' }).count(), await befund.getByRole('heading', { name: 'Massnahme' }).count(), await befund.getByText(/^Auswertung der App/).count()], [0, 0, 0]);
  await befund.getByRole('heading', { name: 'Warum wichtig' }).waitFor();
  await bild('anleitung-1');

  // Zwei Schritte mit der Tastatur abhaken. Seite und Fokus bleiben, die Auswertung klappt zu.
  await feld(DIENST).focus();
  const lage = () => feld(DIENST).evaluate(e => Math.round(e.getBoundingClientRect().top));
  const vorher = await lage();
  await page.keyboard.press('Space');
  await eintrag.getByText(/^1 von \d+ Schritten$/).waitFor();
  await befund.locator('summary').filter({ hasText: /^Auswertung der App/ }).waitFor();
  assert.ok(Math.abs(await lage() - vorher) <= 1, 'Der Schritt bleibt an seinem Platz');
  assert.equal(await page.evaluate(() => document.activeElement.id), 'schritt-dienst');
  await feld('Uhrzeit vergleichen').check();
  await eintrag.getByText(/^2 von \d+ Schritten$/).waitFor();
  await oeffne();
  await eintrag.getByText(/^2 von \d+ Schritten$/).waitFor();
  assert.deepEqual([await feld(DIENST).isChecked(), await feld('Uhrzeit vergleichen').isChecked(), await feld(NEU_STARTEN).isChecked()], [true, true, false]);

  // Ein Ergebnis springt zum passenden Schritt, auch mit der Tastatur
  await teil.getByRole('button', { name: 'Controller berichtigen' }).focus();
  await page.keyboard.press('Enter');
  assert.equal(await page.evaluate(() => document.activeElement.id), 'schritt-controller-berichtigen');
  assert.ok(await feld('Controller berichtigen').evaluate(e => { const r = e.getBoundingClientRect(); return r.top >= 0 && r.bottom <= innerHeight; }));

  // Befehle: Kennzeichen, Eingabe, Zwischenablage
  const zeile = name => teil.getByRole('listitem', { name, exact: true });
  const netz = zeile('Verbindung zum Controller prüfen');
  await netz.getByText('Dieser Befehl liest nur.').waitFor();
  await zeile(NEU_STARTEN).getByText('Dieser Befehl ändert das System.').waitFor();
  await zeile('Uhrzeit abgleichen').getByText('Lässt sich nicht rückgängig machen.').waitFor();
  const kopieren = netz.getByRole('button', { name: /^Befehl kopieren/ });
  assert.ok(await kopieren.isDisabled());
  await netz.getByText('Zuerst das Feld ausfüllen.').waitFor();
  await netz.getByLabel('Name des Controllers').fill('ctx-ddc1.muster.example');
  await netz.getByLabel('Port').fill('443');
  await page.context().grantPermissions(['clipboard-read', 'clipboard-write'], { origin: URL });
  await kopieren.click();
  await netz.getByText('Kopiert ✓').waitFor();
  const BEFEHL = "Test-NetConnection -ComputerName 'ctx-ddc1.muster.example' -Port '443'";
  assert.deepEqual([await page.evaluate(() => navigator.clipboard.readText()), await netz.getByLabel('Befehl', { exact: true }).innerText()], [BEFEHL, BEFEHL]);
  await bild('anleitung-2');
  await netz.getByLabel('Name des Controllers').fill("x'; Remove-Item");
  await netz.getByText('Zuerst den Platzhalter von Hand ersetzen.').waitFor();
  assert.ok(await kopieren.isDisabled());
  assert.ok(!(await netz.getByLabel('Befehl', { exact: true }).innerText()).includes('Remove-Item'));
  await page.evaluate(() => { navigator.clipboard.writeText = () => Promise.reject(new Error('gesperrt')); });
  await zeile(NEU_STARTEN).getByRole('button', { name: /^Befehl kopieren/ }).click();
  await zeile(NEU_STARTEN).getByText(/^Der Browser sperrt die Zwischenablage\./).waitFor();
  assert.equal(await page.evaluate(() => getSelection().toString()), "Restart-Service -DisplayName 'Citrix Desktop Service'");

  // Angaben für den Hersteller
  await klick('Angaben kopieren', teil);
  const angaben = await teil.locator('pre').innerText();
  assert.match(angaben, /ID 1022, Citrix Desktop Service[^]*CTX-W003: 14-mal, Zeitpunkte 26\.12\.2026, 07:12[^]*Schon erledigt:\n- Dienst «Citrix Desktop Service» ansehen\n- Uhrzeit vergleichen/);
  await teil.getByText('Enthält Namen Ihrer Systeme. Vor dem Weitergeben prüfen.').waitFor();

  // Nur sichere Werte kommen in einen Befehl
  const setze = (wert, art = 'Liest') => page.evaluate(([w, a]) => { const e = befehlstext('Get-Service {dienst}', a, { dienst: w }); return [e.text, e.fehlt.length]; }, [wert, art]);
  for (const w of ['Beispieldienst', '$(calc)', 'a`b', '{system}']) assert.deepEqual(await setze(w), [`Get-Service '${w}'`, 0]);
  for (const w of ["a'b", 'a’b', 'a„b', 'a"b', 'a\nb', 'a\u202Eb', 'a\u2028b', '', ' ', 'x'.repeat(201)]) assert.deepEqual(await setze(w), ['Get-Service <Dienst>', 1], JSON.stringify(w));
  assert.deepEqual([await setze('a*'), await setze('a*', 'Aendert'), await setze('a[1]', 'Aendert')], [["Get-Service 'a*'", 0], ['Get-Service <Dienst>', 1], ['Get-Service <Dienst>', 1]]);

  // Gespeichert ist davon nichts
  await oeffne();
  assert.equal(await netz.getByLabel('Name des Controllers').inputValue(), '');

  // Schmal ohne waagrechtes Scrollen
  await page.setViewportSize({ width: 390, height: 800 });
  assert.deepEqual(await page.evaluate(() => [document.scrollingElement, document.getElementById('inhalt'), document.querySelector('.befund')].map(e => e.scrollWidth - e.clientWidth)), [0, 0, 0]);
  await bild('anleitung-schmal');
  await page.setViewportSize({ width: 1280, height: 800 });

  // Scheitert das Speichern, springt das Häkchen zurück
  await page.route('**/schritte/*', r => r.fulfill({ status: 409, json: { fehler: 'Erfundene Ablehnung.' } }));
  await feld(NEU_STARTEN).click();
  await zeile(NEU_STARTEN).getByText('Erfundene Ablehnung.').waitFor();
  assert.equal(await feld(NEU_STARTEN).isChecked(), false);
  await page.unroute('**/schritte/*');

  // Beheben und Prüfen erledigt: Die Kontrolle ist noch offen, «behoben» steht nirgends
  await feld(NEU_STARTEN).check();
  await feld('Registrierung prüfen').check();
  await eintrag.getByText('Kontrolle offen').waitFor();
  await teil.getByRole('link', { name: 'ZIP importieren' }).waitFor();

  // Text bearbeiten und abbrechen behält den Stand. Eine eigene Massnahme bleibt sichtbar.
  await klick('Text bearbeiten', befund);
  await klick('Abbrechen', befund);
  await teil.getByRole('progressbar').waitFor();
  assert.ok(await feld(NEU_STARTEN).isChecked());
  await api(`akten/${id}/befunde/EVT-050`, 'PUT', { titel: '', begruendung: '', massnahme: 'Eigene Massnahme.' });
  await oeffne();
  await befund.getByText('Eigene Massnahme.').waitFor();

  // Von vorne beginnen fragt nach
  await klick('Von vorne beginnen', teil);
  await klick('Abbrechen', teil);
  assert.ok(await feld(DIENST).isChecked());
  await klick('Von vorne beginnen', teil);
  await klick('Häkchen löschen', teil);
  await eintrag.getByText('nicht begonnen').waitFor();

  // Abgeschlossen: lesbar, aber gesperrt
  await api(`akten/${id}/auswahl`, 'PUT', { regelIds: ['EVT-050'] });
  await api(`akten/${id}/abschluss`, 'PUT', { abgeschlossen: true });
  await oeffne();
  assert.ok(await feld(DIENST).isDisabled());
  assert.deepEqual([await teil.getByRole('button', { name: 'Von vorne beginnen' }).count(), await teil.getByRole('link', { name: 'ZIP importieren' }).count()], [0, 0]);

  // Kontrolle: Nach dem Beheben neu lesen. Ohne neues ZIP sagt die App nichts, danach vergleicht sie.
  const zweite = (await (await api('akten', 'POST', { name: 'Muster Hof AG' })).json()).id;
  const inTagen = n => new Date(Date.now() + n * 86400000).toLocaleDateString('sv');
  const importiere = async (systeme, beginn) => { for (const s of Object.values(systeme)) if (s.ereignis) s.ereignis.Bis = beginn.slice(0, 11) + '18:00:00'; const a = await anfragen(page).post(`${URL}/api/akten/${zweite}/import?ersetzen=true&trotzdem=true`, { data: sammlerZip(systeme, { beginn }), headers: { 'Content-Type': 'application/zip' } }); assert.ok(a.ok(), await a.text()); };
  const kontrolle = befund.getByRole('region', { name: 'Kontrolle', exact: true });
  const zeige = async status => { await page.goto(`${URL}/#/akte/${zweite}/befunde?status=${status}&befund=EVT-050`); await page.reload(); };
  await importiere({ 'CTX-W001': worker(6), 'CTX-W002': worker(5), 'CTX-W003': worker(14) }, '2026-12-26T09:00:00');
  await zeige('Abweichend');
  await feld(NEU_STARTEN).check();
  await feld('Registrierung prüfen').check();
  await eintrag.getByText('Kontrolle offen').waitFor();
  assert.equal(await kontrolle.count(), 0);

  await importiere({ 'CTX-W001': worker(0), 'CTX-W002': worker(5), 'CTX-W003': worker(14, inTagen(3)) }, `${inTagen(9)}T09:00:00`);
  await zeige('Abweichend');
  await kontrolle.getByText(/^Auch nach dem \d\d\.\d\d\.\d{4} aufgetreten: CTX-W003\.$/).waitFor();
  await eintrag.getByText('tritt weiter auf').waitFor();
  const zelle = name => kontrolle.getByRole('row').filter({ hasText: name }).innerText();
  assert.match(await zelle('CTX-W003'), /14-mal[^]*mindestens 3-mal[^]*tritt weiter auf/);
  assert.match(await zelle('CTX-W002'), /5-mal[^]*0-mal[^]*nicht mehr aufgetreten/);
  await bild('kontrolle-tritt-weiter-auf');
  await page.setViewportSize({ width: 390, height: 800 });
  assert.deepEqual(await page.evaluate(() => [document.scrollingElement, document.getElementById('inhalt'), document.querySelector('.befund')].map(e => e.scrollWidth - e.clientWidth)), [0, 0, 0]);
  await bild('kontrolle-schmal');
  await page.setViewportSize({ width: 1280, height: 800 });

  await importiere({ 'CTX-W001': worker(0), 'CTX-W002': worker(0), 'CTX-W003': worker(1, inTagen(12)) }, `${inTagen(20)}T09:00:00`);
  await zeige('Erfuellt');
  await kontrolle.getByText(/ nicht mehr auffällig, nur noch vereinzelt aufgetreten\.$/).waitFor();
  await page.goto(`${URL}/#/akte/${zweite}/befunde`);
  await page.getByText('Behoben (1)', { exact: true }).click();
  await page.getByRole('list', { name: 'Behobene Befunde' }).getByText('✓ nicht mehr auffällig').waitFor();
  await bild('kontrolle-behoben');
  await page.goto(`${URL}/#/akte/${zweite}`);
  await page.getByText('✓ 1 Befund behoben.').waitFor();

  // Kommt er zurück, heisst er so. Ein neuer Schritt zum Beheben beginnt eine neue Runde.
  await importiere({ 'CTX-W003': worker(14, inTagen(22)) }, `${inTagen(25)}T09:00:00`);
  await zeige('Abweichend');
  await kontrolle.getByText('Der Fehler war weg und ist wieder da: CTX-W003.').waitFor();
  await feld('Uhrzeit abgleichen').check();
  await kontrolle.waitFor({ state: 'detached' });
  await eintrag.getByText('Kontrolle offen').waitFor();

  // Einstellung: Der Weg ist nach der Herkunft vorgewählt, bleibt wählbar und wird mit dem Häkchen gespeichert
  const dritte = (await (await api('akten', 'POST', { name: 'Muster Wald AG' })).json()).id;
  const liesDefender = async (systeme, beginn) => { const a = await anfragen(page).post(`${URL}/api/akten/${dritte}/import?ersetzen=true&trotzdem=true`, { data: sammlerZip(systeme, { beginn }), headers: { 'Content-Type': 'application/zip' } }); assert.ok(a.ok(), await a.text()); };
  const zeigeDefender = async status => { await page.goto(`${URL}/#/akte/${dritte}/befunde?status=${status}&befund=DEF-008`); await page.reload(); };
  const einstellung = page.getByRole('list', { name: 'Befunde' }).getByRole('link').filter({ hasText: 'DEF-008' }), AENDERN = 'Verhaltensüberwachung einschalten';
  const wege = teil.getByRole('group', { name: `Weg: ${AENDERN}` }), gedrueckt = () => wege.locator('[aria-pressed=true]').allInnerTexts();
  const GPO = ['Real-Time Protection\\DisableBehaviorMonitoring'];
  await liesDefender({ 'CTX-W001': defender(true, GPO), 'CTX-W002': defender(true) }, '2026-12-26T09:00:00');
  await zeigeDefender('Abweichend');
  await teil.getByText(/^Nicht vorgewählt: Der Wert kommt nicht auf allen Systemen vom selben Ort\./).waitFor();
  assert.deepEqual(await gedrueckt(), []);
  await liesDefender({ 'CTX-W001': defender(true, GPO), 'CTX-W002': defender(true, GPO) }, '2026-12-26T09:00:00');
  await zeigeDefender('Abweichend');
  await teil.getByText('Vorgewählt, weil der Wert am Ort für Richtlinien steht.').waitFor();
  assert.deepEqual(await gedrueckt(), ['Gruppenrichtlinie']);
  await teil.getByText('«Turn on behavior monitoring» auf «Enabled» stellen.').waitFor();
  assert.deepEqual([await befund.getByRole('heading', { name: 'Nächste Schritte' }).count(), await teil.getByRole('heading', { name: 'Hilft nichts davon?' }).count()], [0, 0]);
  await bild('anleitung-einstellung');
  await page.setViewportSize({ width: 390, height: 800 });
  assert.deepEqual(await page.evaluate(() => [document.scrollingElement, document.getElementById('inhalt'), document.querySelector('.befund')].map(e => e.scrollWidth - e.clientWidth)), [0, 0, 0]);
  await wege.scrollIntoViewIfNeeded();
  await bild('anleitung-einstellung-schmal');
  await page.setViewportSize({ width: 1280, height: 800 });
  await wege.getByRole('button', { name: 'Image oder lokal' }).click();
  assert.equal(await zeile(AENDERN).getByLabel('Befehl', { exact: true }).innerText(), 'Set-MpPreference -DisableBehaviorMonitoring $false');
  await feld(AENDERN).check();
  await einstellung.getByText('Kontrolle offen').waitFor(); // Die übrigen Prüfungen sind freiwillig
  await page.reload();
  await zeile(AENDERN).getByText('Einzelheiten').click();
  assert.deepEqual(await gedrueckt(), ['Image oder lokal']);
  await feld('Den Wert auf einem System prüfen').check();
  await einstellung.getByText('Kontrolle offen').waitFor();

  // Der Auftrag nennt nur, was die Kontrolle braucht. Das ZIP ersetzt nur das, und was fehlt, wartet weiter
  await teil.getByText('1 Befund wartet auf die Kontrolle. Der Sammler liest dafür nur 2 Systeme.').waitFor();
  assert.match(await teil.getByRole('table', { name: 'Auftrag für den Sammler' }).innerText(), /CTX-W001[^]*CTX-W002[^]*Defender/);
  await teil.getByRole('button', { name: 'Nur Auftrag' }).scrollIntoViewIfNeeded();
  await bild('kontrolle-auftrag');
  await page.setViewportSize({ width: 390, height: 800 });
  assert.deepEqual(await page.evaluate(() => [document.scrollingElement, document.getElementById('inhalt'), document.querySelector('.befund')].map(e => e.scrollWidth - e.clientWidth)), [0, 0, 0]);
  await teil.getByRole('button', { name: 'Nur Auftrag' }).scrollIntoViewIfNeeded();
  await bild('kontrolle-auftrag-schmal');
  await page.setViewportSize({ width: 1280, height: 800 });
  const [auftrag] = await Promise.all([page.waitForEvent('download'), teil.getByRole('button', { name: 'Nur Auftrag' }).click()]);
  assert.equal(auftrag.suggestedFilename(), 'kontrolle.json');
  const inhalt = JSON.parse(require('fs').readFileSync(await auftrag.path(), 'utf8'));
  assert.deepEqual(inhalt.Systeme, ['CTX-W001', 'CTX-W002'].map(Name => ({ Name, Rolle: 'Worker', Bereiche: ['defender'] })));

  await page.goto(`${URL}/#/import?akte=${dritte}`);
  await page.getByLabel('ZIP des Sammlers').setInputFiles({ name: 'kontrolle.zip', mimeType: 'application/zip', buffer: sammlerZip({ 'CTX-W001': defender(false), 'CTX-W002': { defender: null } }, { beginn: `${inTagen(9)}T09:00:00`, kontrolle: true }) });
  await klick('Importieren', page);
  await klick('Trotzdem importieren', page); // Das erfundene Datum liegt in der Zukunft
  await page.getByText('In «Muster Wald AG» 1 Bereich von CTX-W001 und CTX-W002 neu gelesen. Alles andere bleibt.').waitFor();
  await page.getByText('Nicht gelesen, der alte Stand bleibt: CTX-W002: Modul fehlt.').waitFor();
  await zeigeDefender('Abweichend');
  await kontrolle.getByText('Nicht prüfbar: CTX-W002.').waitFor();
  await kontrolle.getByText('1 Befund wartet auf die Kontrolle. Der Sammler liest dafür nur 1 System statt 2.').waitFor();
  assert.equal(await page.getByRole('button', { name: 'Nur Auftrag' }).count(), 1);
  await bild('kontrolle-nicht-pruefbar');
  await page.goto(`${URL}/#/akte/${dritte}/verwalten`);
  await page.getByText('Kontrolle nach dem Beheben', { exact: true }).waitFor();
  await bild('kontrolle-importiert');

  await liesDefender({ 'CTX-W001': defender(false), 'CTX-W002': defender(false) }, `${inTagen(10)}T09:00:00`);
  await zeigeDefender('Erfuellt');
  await kontrolle.getByText(/behoben/).first().waitFor();
};
