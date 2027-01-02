// Bedient die echte App im Browser. Vorher bauen: dotnet build src/AssessmentAssistent
// Der Debug-Bau ist nötig, weil nur er ein nachgestelltes GitHub zulässt (Updates/Probe.cs).
// Mit BILDER=<Ordner> entstehen Bildschirmfotos. Mit NUR=ki laufen nur ki-einstieg.js und ki-analyse.js, mit NUR=anleitung nur anleitung.js, mit NUR=verlauf nur verlauf.js.
const { chromium } = require('playwright');
const { spawn, spawnSync } = require('child_process');
const assert = require('assert/strict');
const http = require('http'), fs = require('fs'), os = require('os'), path = require('path');
const { anfragen } = require('./anfragen');
const { sammlerZip, ereignisse } = require('./zip-erzeugen');
const { kiAnalyse, antwort: analyseantwort, worker: kiWorker } = require('./ki-analyse');
const { kiEinstieg } = require('./ki-einstieg');
const { anleitung } = require('./anleitung');
const { verlauf } = require('./verlauf');

const APP = path.join(__dirname, '../../src/AssessmentAssistent');
const URL = 'http://127.0.0.1:5090';
const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'aa-ui-'));
const daten = path.join(tmp, 'daten'), PROGRAMM = path.join(APP, 'bin/Debug/net10.0/AssessmentAssistent.dll');
const regeln = path.join(tmp, 'regeln');
fs.mkdirSync(regeln);
fs.writeFileSync(path.join(regeln, 'STAND'), '0.1');
const regel = (id, titel, bereich, feld, schwere) => fs.writeFileSync(path.join(regeln, id + '.yaml'),
  `id: ${id}\ntitel: ${titel}\nbereich: ${bereich}\ngilt_fuer: citrix-worker\npfad: ${bereich}/${feld}\nvergleich: gleich\nsollwert: 1\nschwere: ${schwere}
begruendung: Erfundene Begründung.\nmassnahme: Erfundene Massnahme.\nquelle: https://example.com/quelle\nstand_der_quelle: 2026-12-26\n`);
regel('DEF-001', 'Erfundener Befund eins', 'defender', 'A', 'hoch');
regel('DEF-002', 'Erfundener Befund zwei', 'defender', 'B', 'mittel');
regel('DEF-003', 'Erfundener Befund drei', 'defender', 'C', 'tief');
regel('FSL-001', 'Erfundener Befund vier', 'fslogix', 'A', 'hoch');
regel('FSL-002', 'Erfundener Befund fünf', 'fslogix', 'B', 'mittel');
fs.writeFileSync(path.join(regeln, 'FSL-099.yaml'), 'id: FSL-099\n'); // unvollständig, fehlt in jeder Bewertung

const system = { defender: { A: 0, B: 0, C: 0 }, fslogix: { A: 0, B: 1 },
  ereignis: ereignisse([['<img src=x onerror=alert(1)>', 300, 'Fehler', 4], ['Beispiel-Fachanwendung', 7, 'Warnung', 2]]) };
const datei = path.join(tmp, 'worker.zip');
fs.writeFileSync(datei, sammlerZip({ 'CTX-W001': system, 'CTX-W002': system }));
const neuer = path.join(tmp, 'neuer.zip'), aelter = path.join(tmp, 'aelter.zip');
fs.writeFileSync(aelter, sammlerZip({ 'CTX-W001': system }, { beginn: '2026-11-01T09:00:00' }));
fs.writeFileSync(neuer, sammlerZip({ 'CTX-W001': system }, { beginn: '2026-12-27T09:00:00' }));

// Zwei Worker mit 25 abweichenden Programmen und einem Zertifikat, dessen Name wie HTML aussieht
const umgebungsdaten = i => ({
  version: { Windows: { ProductName: 'Windows Server 2016 Standard', Build: '10.0.14393.1', InstallationType: 'Server' }, Office: {}, Updates: [],
    Programme: Array.from({ length: 25 }, (_, n) => ({ Name: `Beispiel ${n + 10}`, Version: `${i}.0`, Hersteller: 'Beispiel', Bit32: false })).concat(i === 1 ? { Name: 'Teams Machine-Wide Installer', Version: '1.0', Hersteller: 'Beispiel', Bit32: false } : []) },
  zertifikate: { Zertifikate: [{ Name: '<img src=q onerror=alert(4)>', Herausgeber: 'Muster CA', GueltigBis: '2020-01-01T00:00:00', Zwecke: ['1.3.6.1.5.5.7.3.1'], SelbstSigniert: false }] },
  'teams-edge': { Teams: [i === 1 ? '26032.1.1.1' : '3.1.1.1'], EdgeRichtlinien: {} },
});
const umgebungszip = path.join(tmp, 'umgebung.zip');
const alt = { version: { Windows: { ProductName: 'Windows Server 2008 R2 Standard', Build: '6.1.7601.1', InstallationType: 'Server' }, Office: {}, Updates: [], Programme: [] } };
fs.writeFileSync(umgebungszip, sammlerZip({ 'CTX-W001': umgebungsdaten(1), 'CTX-W002': umgebungsdaten(2), 'CTX-W003': alt }));

// Betriebsdaten eines Verwaltungsservers. In der Nacht sind die Worker aus, dort bleibt die Kurve leer.
const stunden = spitze => Array.from({ length: 24 }, (_, h) => ({ Stunde: h, Anzahl: 20, Cpu: 20, CpuMax: h === 9 ? spitze : 30, Speicher: 40, SpeicherMax: 52 })).filter(s => s.Stunde > 5 && s.Stunde !== 12);
const betriebszip = path.join(tmp, 'betrieb.zip');
fs.writeFileSync(betriebszip, sammlerZip({ 'MGMT-01': {
  citrix: { Von: '2026-11-26T00:00:00', Bis: '2026-12-26T09:00:00', Verschluesselt: true, Einzelplaetze: 23,
    Verbindungen: { Von: '2026-11-26T01:00:00', Bis: '2026-12-25T01:00:00', Anmeldungen: 4812, Gruppen: [
      { Art: 'Mehrere', Gruppe: '<img src=b onerror=alert(7)>', Anmeldungen: 3000, Fehler: [{ Code: 3, Anzahl: 71, Letztes: '2026-12-24T01:00:00' }, { Code: 26, Anzahl: 22, Letztes: '2026-12-24T01:00:00' }, { Code: 100, Anzahl: 204, Letztes: '2026-12-23T01:00:00' }] },
      { Art: 'Persönlich', Anmeldungen: 1812, Fehler: [{ Code: 4, Anzahl: 43, Letztes: '2026-12-22T01:00:00' }] }] },
    Anmeldung: { Von: '2026-12-20T07:00:00', Bis: '2026-12-26T08:00:00', Anzahl: 3412, MedianMs: 47000, P90Ms: 82000, Phasen: [{ Name: 'Brokering', Anzahl: 3412, MedianMs: 1200 }, { Name: 'Start der Maschine', Anzahl: 0, MedianMs: null }, { Name: 'Gruppenrichtlinien', Anzahl: 3380, MedianMs: 18600 }] },
    Worker: [{ Name: 'CTX-W001', Gruppe: '<img src=b onerror=alert(5)>', SitzungenMax: 31, CpuMax: 91, SpeicherMax: 52, Stunden: stunden(91) }, { Name: 'CTX-W002', Gruppe: 'Büro Grafik', SitzungenMax: 6, CpuMax: 44, SpeicherMax: 52, Stunden: stunden(44) }] },
  container: { Anzahl: 412, GroesseGB: 4100, Klassen: { Bis5: 161, Bis15: 148, Bis30: 84, Ueber30: 19 }, Ohne90Tage: 58, Verwaist: null, KontoNichtPruefbar: 412, FreiGB: 1638, GesamtGB: 8192 },
} }, { modus: 'Verwaltungsserver' }));

// Ein Programm mit Lücken, ein bekanntes ohne, eines mit einem Namen, der wie HTML aussieht
const programm = (Name, Version, Hersteller) => ({ Name, Version, Hersteller, Bit32: false });
const programmzip = path.join(tmp, 'programme.zip');
fs.writeFileSync(programmzip, sammlerZip(Object.fromEntries([['CTX-W001', '24.01'], ['CTX-W002', '25.00'], ['CTX-W003', '25.00']].map(([name, version]) => [name, { version: {
  Windows: { ProductName: 'Windows Server 2022 Standard', Build: '10.0.20348.1', InstallationType: 'Server' }, Office: {}, Updates: [],
  Programme: [programm(`7-Zip ${version} (x64)`, version, 'Igor Pavlov'), programm('Update for Beispiel Office 2013 (KB1234567) 32-Bit Edition', '', 'Beispiel'), programm('WinSCP 6.1', '6.1', 'Martin Prikryl'), programm('<img src=p onerror=alert(6)>', '1.0', 'Beispiel')] } }]))));
const luecke = (nr, cvss, ausgenutzt) => ({ cve: `CVE-0000-000${nr}`, fassungen: [{ bereich: { von: null, bis: '24.09', bisEingeschlossen: false }, behobenAb: '24.09' }], ausgenutzt,
  veroeffentlicht: `2026-11-0${nr}`, quelle: 'https://www.7-zip.org/history.txt', standDerQuelle: '2026-11-10', cvss });
const sicherheitsliste = tage => JSON.stringify({ format: 1, erstellt: new Date(Date.now() - tage * 864e5).toISOString(), hinweis: 'Erfundene Liste.', produkte: [
  { id: 'PRG-013', luecken: [luecke(1, 7.5, false), luecke(2, 7.8, false), luecke(3, 5.1, false), luecke(4, 7, true)], offen: [], neuste: [{ version: '26.06' }] },
  { id: 'PRG-017', luecken: [], offen: [], neuste: [{ version: '6.7.2' }] }] });
let listenalter = null;

// Nachgestellter KI-Dienst und nachgestelltes GitHub: eine neue Version mit Notizen, die wie HTML aussehen
const GITHUB = 'http://127.0.0.1:5099/';
let gebremst = false;
const KI_SCHLUESSEL = 'sk-ant-ERFUNDEN-1234567890-1234', kiAnfragen = [];
let kiFrei = Promise.resolve(); // Hält die Antwort der KI zurück
const halte = { an: () => { kiFrei = new Promise(los => { halte.los = los; }); } };
const github = http.createServer((anfrage, antwort) => {
  if (anfrage.url === '/sicherheitsliste.json') {
    if (listenalter === null) { antwort.writeHead(404).end(); return; }
    antwort.setHeader('Content-Type', 'text/plain');
    antwort.end(sicherheitsliste(listenalter));
    return;
  }
  if (anfrage.url.startsWith('/v1/messages')) {
    let inhalt = '';
    anfrage.on('data', d => { inhalt += d; }).on('end', async () => {
      kiAnfragen.push(inhalt);
      await kiFrei;
      antwort.setHeader('Content-Type', 'application/json');
      antwort.end(JSON.stringify({ id: 'msg_1', type: 'message', role: 'assistant', model: 'claude-opus-5-6', stop_reason: 'end_turn', stop_sequence: null,
        content: [{ type: 'text', text: JSON.stringify(inhalt.includes('empfehlung') ? { ursache: 'Erfunden <img src=z onerror=alert(3)>', empfehlung: 'Erfundene Empfehlung.' } : analyseantwort(inhalt)) }], usage: { input_tokens: 1, output_tokens: 1 } }));
    });
    return;
  }
  if (gebremst || anfrage.headers.authorization) { antwort.writeHead(gebremst ? 403 : 401).end('{}'); return; }
  const arch = process.arch === 'arm64' ? 'arm64' : 'amd64';
  const datei = `AssessmentAssistent-99.0.0-docker-${arch}.tar.gz`;
  antwort.end(JSON.stringify({ tag_name: 'v99.0.0', body: 'Schnellerer Import.\n<img src=y onerror=alert(2)>', published_at: '2027-01-09T08:00:00Z',
    assets: [datei, datei + '.sig'].map((name, i) => ({ name, size: 48000000, url: `${GITHUB}datei/${i}` })) }));
});

async function starte(daten, regeln) {
  const app = spawn('dotnet', [PROGRAMM, 'dienst'],
    { cwd: APP, env: { ...process.env, Datenordner: daten, Regelordner: regeln, Probe__Api: GITHUB, Probe__Ki: GITHUB }, stdio: ['ignore', 'pipe', 'pipe'] });
  let ausgabe = '';
  for (const s of [app.stdout, app.stderr]) s.on('data', d => { ausgabe += d; });
  for (let i = 0; i < 100; i++) {
    if (app.exitCode !== null) break;
    // Der Code entsteht mit unserer eigenen App. Antwortet eine andere auf dem Port, scheitert danach das Anmelden.
    if (fs.existsSync(path.join(daten, 'zugangscode.txt')) && await fetch(URL + '/api/zustand').then(a => a.ok, () => false)) return app;
    await new Promise(r => setTimeout(r, 100));
  }
  await beende(app);
  throw new Error('App startet nicht:\n' + ausgabe);
}

async function beende(app) {
  if (app && app.exitCode === null) { app.kill(); await new Promise(r => app.on('exit', r)); }
}

async function durchlauf(page, app) {
  const klick = (name, ort = page) => ort.getByRole('button', { name, exact: true }).click();
  const titel = t => page.getByRole('heading', { level: 1, name: t, exact: true }).waitFor();
  // Auf jeder Seite einer Akte ist der Kunde die Überschrift. Welche Seite offen ist, sagen Fenstertitel und Reiter.
  const seite = async (name, reiter = ['Umgebung', 'Programme', 'Betrieb', 'Ereignisse'].includes(name) ? 'Systeme' : name) => {
    await page.locator(`h1[data-seite="${name}"]`).waitFor();
    assert.match(await page.title(), new RegExp(`^${name} · .* · Assessment Assistent$`));
    assert.deepEqual((await page.locator('.reiter [aria-current=page]').allInnerTexts()).map(t => t.replace(/ ?\d+( offen)?$/, '').trim()), [reiter]);
  };
  const akte = async name => { await page.locator('h1[data-seite="Überblick"]').getByText(name, { exact: true }).waitFor(); await seite('Überblick'); };
  const reiter = async name => { await page.getByRole('navigation', { name: 'Akte' }).getByRole('link', { name: new RegExp(`^${name}( \\d+( offen)?)?$`) }).click(); await seite(name); };
  // Programme, Ereignisse, Umgebung und Betrieb liegen als zweite Zeile unter «Systeme»
  const unter = async name => { await reiter('Systeme'); await page.getByRole('navigation', { name: 'Systeme' }).getByRole('link', { name, exact: true }).click(); await seite(name); };
  const einzeln = async () => { await reiter('Befunde'); await page.getByRole('group', { name: 'Ansicht' }).getByRole('link', { name: 'Einzeln' }).click(); await befunde().first().waitFor(); };
  const text = t => page.getByText(t, { exact: true }).first().waitFor();
  const bild = async n => { if (process.env.BILDER) await page.screenshot({ path: path.join(process.env.BILDER, n + '.png') }); };
  const liste = page.getByRole('list', { name: 'Befunde' });
  const befunde = () => liste.getByRole('link');

  // Startseite: vier Spalten, je Kunde eine Karte
  const spalte = stand => page.getByRole('region', { name: stand, exact: true });
  const karte = name => page.getByRole('article', { name, exact: true });
  const inSpalte = (stand, name) => spalte(stand).getByRole('article', { name, exact: true }).waitFor();
  const menue = name => page.getByRole('navigation', { name: 'Hauptmenü' }).getByRole('link', { name, exact: true });
  const schmal = async n => {
    await page.setViewportSize({ width: 400, height: 800 });
    const breiten = await page.evaluate(() => [document.scrollingElement, document.getElementById('inhalt')].map(e => e.scrollWidth - e.clientWidth));
    assert.deepEqual(breiten, [0, 0], `${n}: kein waagrechtes Scrollen bei Breite 400`);
    // Fünf Spalten nebeneinander brechen mitten im Wort
    assert.deepEqual(await page.locator('table.stapel td').evaluateAll(z => [...new Set(z.map(e => getComputedStyle(e).display))].filter(d => d !== 'flex' && d !== 'none')), [], `${n}: breite Tabellen stehen gestapelt`);
    await bild(n + '-schmal');
    await page.setViewportSize({ width: 1280, height: 800 });
  };
  const ladeBericht = async (art, format, name, anfang) => {
    const [d] = await Promise.all([page.waitForEvent('download'), klick(format, page.getByRole('region', { name: art, exact: true }))]);
    assert.equal(d.suggestedFilename(), name);
    assert.ok(fs.readFileSync(await d.path()).toString('latin1').startsWith(anfang));
    await page.getByRole('region', { name: art, exact: true }).getByText(/^Zuletzt erstellt am \d\d\.\d\d\.\d{4} als (PDF|Word)/).waitFor();
  };

  const praesAnfragen = [];
  const praesentiere = async () => {
    // Am Kontext mithören: Die ersten Anfragen des neuen Fensters kämen sonst vor dem Zuhörer
    const kontext = page.context(), zuhoerer = a => { if (a.url().includes('/api/') && a.frame().page() !== page) praesAnfragen.push(a.url().replace(URL, '')); };
    kontext.on('request', zuhoerer);
    const [fenster] = await Promise.all([page.waitForEvent('popup'), klick('Öffnen')]);
    fenster.setDefaultTimeout(5000);
    await fenster.getByRole('heading', { level: 1 }).waitFor();
    kontext.off('request', zuhoerer);
    return fenster;
  };
  const praesBreiten = async (fenster, n) => {
    for (const width of [400, 1440, 1920]) {
      await fenster.setViewportSize({ width, height: 900 });
      const zuBreit = await fenster.evaluate(() => [document.scrollingElement, ...document.querySelectorAll('main *, header *')].filter(e => e.scrollWidth > e.clientWidth + 1 && e.clientWidth > 0).map(e => e.outerHTML.slice(0, 120)));
      assert.deepEqual(zuBreit, [], `${n}: nichts läuft bei Breite ${width} über den Rand`);
      if (process.env.BILDER) await fenster.screenshot({ path: path.join(process.env.BILDER, `${n}-${width}.png`), fullPage: true });
    }
  };

  // Ohne Code keine Akten. Das Symbol meldet den Browser an.
  await page.goto(URL);
  await titel('Bitte über das Symbol öffnen');
  await bild('zugang');
  const symbol = spawnSync('dotnet', [PROGRAMM], { env: { ...process.env, Datenordner: daten } });
  assert.equal(symbol.status, 0, String(symbol.stderr));
  await page.goto('file://' + path.join(daten, 'oeffnen.html'));
  await page.waitForURL(URL + '/');

  // Leere Startseite
  await page.getByRole('region', { name: 'Erste Schritte' }).getByRole('link', { name: 'Sammler bereitstellen' }).waitFor();
  await bild('leer');

  // Ein Name mit HTML erscheint als Text
  const boese = '<img src=x onerror=alert(1)>';
  await page.getByRole('link', { name: '+ Kunde' }).click();
  await page.getByLabel('Name des Kunden').fill(boese);
  await klick('Anlegen');
  await akte(boese);
  assert.equal(await page.locator('img[src="x"]').count(), 0);

  // Kurze Zeiträume und Dauern sind nie «0»
  assert.deepEqual(await page.evaluate(() => [tagetext(0.5), tagetext(1), tagetext(9.4), sekundentext(0), sekundentext(1.24)]), ['weniger als 1 Tag', '1 Tag', '9 Tage', 'unter 1 s', '1,2 s']);

  // Kunde mit dem Import anlegen
  await page.getByRole('link', { name: 'ZIP importieren' }).first().click();
  await titel('ZIP importieren');
  // Kein Kunde ist vorausgewählt: Der falsche wäre schnell übersehen
  assert.equal(await page.getByLabel('Kunde', { exact: true }).locator('option:checked').innerText(), 'Bitte wählen');
  await page.getByLabel('ZIP des Sammlers').setInputFiles(datei);
  await klick('Importieren');
  await text('Bitte einen Kunden wählen.');
  await page.getByLabel('Kunde', { exact: true }).selectOption({ label: 'Neuer Kunde' });
  await page.getByLabel('Name des Kunden').fill('Muster AG');
  await page.getByLabel('ZIP des Sammlers').setInputFiles(datei);
  await klick('Importieren');
  await text('In «Muster AG» importiert: CTX-W001 und CTX-W002.');
  await text('Noch nicht importiert: Verwaltungsserver, Entra ID');
  await bild('import');

  // Startseite nach dem Import. Jede Zahl öffnet genau die Befunde, die sie zählt.
  await menue('Übersicht').click();
  await inSpalte('Import offen', boese);
  await inSpalte('In Bewertung', 'Muster AG');
  await karte('Muster AG').getByText('Noch 3 Befunde fürs Gespräch wählen').waitFor();
  await schmal('start');
  await karte('Muster AG').getByRole('link', { name: 'tief 1' }).click();
  await seite('Befunde');
  assert.deepEqual([await befunde().count(), /Erfundener Befund drei/.test(await befunde().first().innerText())], [1, true]);
  await menue('Übersicht').click();
  await karte('Muster AG').getByRole('link', { name: 'nicht gelesen 16' }).click(); // Ohne «Versionen» ist kein Programm prüfbar
  await seite('Befunde');
  assert.equal((await page.locator('article.grund .menge b').allInnerTexts()).reduce((n, t) => n + Number(t), 0), 16);

  // Kundenakte
  await menue('Muster AG').click();
  await akte('Muster AG');
  // Überblick: zuerst das Fazit, dann höchstens drei Aufgaben, deren Zahlen zur Schnittstelle passen
  const uebersicht = async () => (await anfragen(page).get(`${URL}/api/akten/${/akte\/(\d+)/.exec(page.url())[1]}/uebersicht`)).json();
  const u = await uebersicht(), erledigt = u.aufgaben.slice(0, 3).flatMap(x => x.regelIds).length, offene = u.aufgaben.flatMap(x => x.regelIds).length;
  assert.equal(await page.locator('.aktenkopf + *').getAttribute('aria-label'), 'Fazit');
  await page.getByRole('region', { name: 'Fazit' }).getByText(u.fazit.satz, { exact: true }).waitFor();
  await page.getByRole('region', { name: 'Fazit' }).getByText('Programme sind noch nicht gelesen.').waitFor();
  const zuerst = page.getByRole('region', { name: 'Was zuerst tun' });
  await zuerst.getByText(`Mit diesen 3 Aufgaben sind ${erledigt} von ${offene} Befunden erledigt.`).waitFor();
  assert.deepEqual([await zuerst.getByRole('listitem').count(), offene], [3, 4]);
  assert.deepEqual((await page.getByRole('navigation', { name: 'Akte' }).getByRole('link').allInnerTexts()).map(t => t.replace(/\s+/g, ' ').trim()), ['Überblick', 'Befunde 4 offen', 'Systeme 2', 'KI', 'Bericht', 'Verwalten']);
  await page.getByText('In Bewertung · 2 Worker · Daten vom 26.12.2026').waitFor();
  assert.deepEqual(await page.getByRole('row').filter({ hasText: 'Defender' }).getByRole('cell').allInnerTexts(), ['1', '1', '1', '–', '–']);
  assert.deepEqual(await page.getByRole('row').filter({ hasText: 'noch nicht gelesen' }).getByRole('rowheader').allInnerTexts(), ['Versionen', 'Programme', 'Active Directory', 'Entra ID']);
  await schmal('akte');

  // Eine Aufgabe öffnet sich unter «Befunde». Mit mehreren Befunden steht dort, was danach erledigt ist.
  const mehrere = u.aufgaben.find(x => x.regelIds.length > 1), aufgabenliste = page.getByRole('list', { name: 'Aufgaben' }), aufgabe = page.getByRole('region', { name: 'Aufgabe', exact: true });
  if (mehrere) await zuerst.getByRole('link', { name: mehrere.titel }).click();
  else await zuerst.getByRole('link').first().click();
  await seite('Befunde');
  assert.equal(await aufgabenliste.locator(':scope > li').count(), u.aufgaben.length);
  await page.goBack();
  await akte('Muster AG');

  // «Was dafür nötig ist» führt zu den Gründen. Jede Regel zählt genau einmal.
  await page.getByRole('link', { name: 'Was dafür nötig ist' }).click();
  await seite('Befunde');
  const gruende = page.locator('article.grund');
  await gruende.first().waitFor();
  const summeRegeln = (await gruende.locator('.menge b').allInnerTexts()).reduce((n, t) => n + Number(t), 0);
  await page.getByRole('group', { name: 'Ergebnis' }).getByRole('link', { name: `Nicht gelesen ${summeRegeln}` }).waitFor();
  assert.equal(await page.getByRole('region', { name: 'Weitere Gründe' }).getByRole('button').count(), 0);
  await gruende.first().locator('summary').focus();
  await page.keyboard.press('Enter');
  await gruende.first().getByRole('listitem').first().waitFor();
  await bild('gruende');
  await schmal('gruende');
  await gruende.first().getByRole('listitem').first().getByRole('link').click();
  await page.getByRole('region', { name: 'Befund', exact: true }).waitFor();
  await page.goBack();
  await gruende.first().waitFor();

  // Systeme: Jede Zahl öffnet genau so viele Befunde, wie sie nennt
  await reiter('Systeme');
  await page.getByRole('region', { name: 'Ereignisse' }).getByText('Keine Regel zu Ereignissen ist anwendbar. Zur Stabilität gibt es keine Aussage.').waitFor();
  assert.match(await page.getByRole('row').filter({ hasText: 'CTX-W001' }).innerText(), /^CTX-W001\s+Worker\s+–\s+26\.12\.2026\s+2$/);
  await bild('systeme');
  await schmal('systeme');
  await page.getByRole('link', { name: '2 dringende Befunde auf CTX-W001' }).click();
  await seite('Befunde');
  assert.equal(await befunde().count(), 2);
  await menue('Muster AG').click();
  await akte('Muster AG');
  await page.getByRole('row').filter({ hasText: 'FSLogix' }).getByRole('link', { name: 'FSLogix, erfüllt: 1' }).click();
  await seite('Befunde');
  assert.equal(await befunde().count(), 1);

  // Bericht vor der Auswahl
  await menue('Muster AG').click();
  await akte('Muster AG');
  await reiter('Bericht');
  await page.getByRole('alert').getByText('1 Regel ist nicht geladen und fehlt in jeder Bewertung.').waitFor();
  await page.getByRole('region', { name: 'Eine Seite' }).getByText('Bitte zuerst Befunde wählen.').waitFor();
  await page.getByRole('region', { name: 'Präsentation' }).getByText('Bitte zuerst Befunde wählen.').waitFor();
  assert.ok(await page.getByRole('button', { name: 'Öffnen', exact: true }).isDisabled());
  await page.getByRole('region', { name: 'Befunde für das Gespräch' }).getByText('Vorschlag, noch nicht gewählt').waitFor();
  assert.ok(await page.getByRole('region', { name: 'Eine Seite' }).getByRole('button', { name: 'Als PDF' }).isDisabled());
  assert.ok(await page.getByRole('button', { name: 'Akte abschliessen' }).isDisabled());

  // Befundliste
  await menue('Muster AG').click();
  await akte('Muster AG');
  await einzeln();
  assert.deepEqual(await page.getByRole('group', { name: 'Ergebnis' }).getByRole('link').allInnerTexts(),
    ['Offen 4', 'Erfüllt 1', 'Nicht prüfbar 0', 'Nicht gelesen 16', 'Nicht anwendbar 0']);
  assert.equal(await befunde().count(), 4);
  for (const t of await befunde().allInnerTexts()) assert.match(t, /\b(hoch|mittel|tief)\b/);
  assert.match((await befunde().allInnerTexts())[1], /Erfundener Befund vier/, 'Nach Schwere geordnet');
  await bild('befunde');

  await page.getByLabel('Bereich').selectOption({ label: 'Defender' });
  await page.waitForURL(/bereich=defender/);
  await liste.getByText('Erfundener Befund vier').waitFor({ state: 'detached' });
  assert.equal(await befunde().count(), 3);

  // Text ändern. Der Befund steht schon offen: Ein Klick vor dem Neuzeichnen träfe die alte Seite.
  const offenerTitel = await page.getByRole('heading', { level: 2, name: 'Erfundener Befund eins' }).elementHandle();
  await befunde().filter({ hasText: 'Erfundener Befund eins' }).click();
  await offenerTitel.waitForElementState('hidden');
  await page.getByRole('heading', { level: 2, name: 'Erfundener Befund eins' }).waitFor();
  await klick('Text bearbeiten');
  await page.getByLabel('Titel').fill('Eigener Titel & mehr');
  await page.getByLabel('Massnahme').fill('Eigene Massnahme.');
  await bild('bearbeiten');
  // Ungespeicherter Text geht nicht ohne Rückfrage verloren
  await menue('Übersicht').click();
  await text('Änderungen verwerfen?');
  await bild('verwerfen');
  await schmal('verwerfen');
  assert.equal(await page.evaluate(() => document.activeElement.textContent), 'Weiter bearbeiten');
  await klick('Weiter bearbeiten');
  assert.equal(await page.getByLabel('Titel').inputValue(), 'Eigener Titel & mehr');
  await seite('Befunde');
  // Filter und Suche zeigen nach «Weiter bearbeiten» wieder, was gilt
  await page.getByLabel('Schwere', { exact: true }).selectOption('Hoch');
  await text('Änderungen verwerfen?');
  await klick('Weiter bearbeiten');
  assert.equal(await page.getByLabel('Schwere', { exact: true }).inputValue(), '');
  await page.getByLabel('Suchen in Befunden und Systemen').fill('drei');
  await text('Änderungen verwerfen?');
  await klick('Weiter bearbeiten');
  assert.equal(await page.getByLabel('Suchen in Befunden und Systemen').inputValue(), '');
  assert.equal(await page.getByLabel('Titel').inputValue(), 'Eigener Titel & mehr');
  // «Zurück» fragt ebenso
  await page.evaluate(() => history.back());
  await text('Änderungen verwerfen?');
  await klick('Weiter bearbeiten');
  assert.equal(await page.getByLabel('Titel').inputValue(), 'Eigener Titel & mehr');
  // «Neu bewerten» zeichnet die Seite neu und fragt deshalb auch
  await menue('Übersicht').click();
  await klick('Verwerfen');
  await titel('Wo stehen die Kunden?');
  await page.goBack();
  await befunde().first().waitFor();
  const bewertungen = [], veralte = async r => { const a = await r.fetch(); await r.fulfill({ response: a, json: { ...await a.json(), veraltet: 'Erfunden veraltet.' } }); };
  const zaehleBewertung = a => { if (a.url().endsWith('/bewerten')) bewertungen.push(a.url()); };
  page.on('request', zaehleBewertung);
  await page.route(/\/akten\/\d+\/befunde$/, veralte);
  await page.reload();
  await klick('Text bearbeiten');
  await page.getByLabel('Titel').fill('Angefangener Titel');
  await klick('Neu bewerten');
  await text('Änderungen verwerfen?');
  await klick('Weiter bearbeiten');
  assert.equal(await page.getByLabel('Titel').inputValue(), 'Angefangener Titel');
  assert.equal(bewertungen.length, 0);
  await klick('Neu bewerten');
  await Promise.all([page.waitForResponse(a => a.url().endsWith('/bewerten') && a.ok()), klick('Verwerfen')]);
  await page.getByLabel('Titel').waitFor({ state: 'detached' });
  await klick('Text bearbeiten');
  await Promise.all([page.waitForResponse(a => a.url().endsWith('/bewerten') && a.ok()), klick('Neu bewerten')]); // Ohne Änderung keine Frage
  await page.getByLabel('Titel').waitFor({ state: 'detached' });
  assert.equal(bewertungen.length, 2);
  await page.unroute(/\/akten\/\d+\/befunde$/, veralte);
  page.off('request', zaehleBewertung);
  await page.reload();
  await befunde().filter({ hasText: 'Erfundener Befund eins' }).click();
  await page.getByRole('heading', { level: 2, name: 'Erfundener Befund eins' }).waitFor(); // Sonst trifft der Klick noch den vorherigen Befund
  await klick('Text bearbeiten');
  await menue('Übersicht').click();
  await titel('Wo stehen die Kunden?'); // Ohne Änderung fragt die App nicht
  await page.goBack();
  await klick('Text bearbeiten');
  await page.getByLabel('Titel').fill('Eigener Titel & mehr');
  await page.getByLabel('Massnahme').fill('Eigene Massnahme.');
  // Weiter bearbeiten, speichern: Einmal «Zurück» führt auf die Seite davor, nicht auf dieselbe
  await menue('Übersicht').click();
  await klick('Weiter bearbeiten');
  await klick('Speichern');
  await page.getByRole('heading', { level: 2, name: 'Eigener Titel & mehr' }).waitFor();
  await liste.getByText('Eigener Titel & mehr').waitFor();
  const hier = page.url();
  await page.evaluate(() => history.back());
  await page.waitForFunction(u => location.href !== u, hier);
  await page.evaluate(() => history.forward());
  await page.waitForURL(hier);
  await liste.getByText('Eigener Titel & mehr').waitFor();

  // Mit der Tastatur: Der Fokus bleibt, wo man war
  const fokus = () => page.evaluate(() => { const e = document.activeElement; return [e.tagName, e.getAttribute('aria-label') ?? '', e.getAttribute('aria-current') ?? ''].join('|'); });
  await befunde().nth(1).focus();
  await page.keyboard.press('Enter');
  await page.waitForFunction(() => document.querySelectorAll('.liste a')[1]?.getAttribute('aria-current') === 'true');
  assert.equal(await fokus(), 'A||true');
  // Von dort führt ein Schritt zum Befund, Pfeile wandern durch die Liste
  await page.keyboard.press('Tab');
  await page.keyboard.press('Enter');
  assert.equal(await fokus(), 'SECTION|Befund|');
  await befunde().first().focus();
  await page.keyboard.press('ArrowDown');
  assert.equal(await page.evaluate(() => [...document.querySelectorAll('.liste a')].indexOf(document.activeElement)), 1);
  await page.getByLabel('Schwere').focus();
  await page.getByLabel('Schwere').selectOption({ label: 'hoch' });
  await page.waitForURL(/schwere=Hoch/);
  await page.waitForFunction(() => document.querySelector('select[aria-label=Schwere]')?.value === 'Hoch');
  await page.waitForTimeout(200);
  assert.equal(await fokus(), 'SELECT|Schwere|');
  await page.getByLabel('Schwere').selectOption({ label: 'alle' });
  await page.waitForFunction(() => document.querySelectorAll('.liste a').length === 3);
  // Suchen, ohne dass der Fokus geht. Ein Filter lässt sich zurücknehmen.
  const suche = page.getByRole('searchbox');
  await suche.pressSequentially('befund DREI');
  await page.waitForURL(/suche=befund/);
  assert.deepEqual([await befunde().count(), await fokus()], [1, 'INPUT|Suchen in Befunden und Systemen|']);
  await page.getByRole('link', { name: 'Filter zurücksetzen' }).click();
  await page.waitForFunction(() => document.querySelectorAll('.liste a').length === 4);
  assert.equal(await suche.inputValue(), '');
  await page.getByLabel('Bereich').selectOption({ label: 'Defender' });
  await page.waitForFunction(() => document.querySelectorAll('.liste a').length === 3);

  // Akzeptieren braucht eine Begründung
  const nachbarn = await befunde().evaluateAll(a => a.map(e => ({ text: e.textContent, id: new URLSearchParams(e.getAttribute('href').split('?')[1]).get('befund') })));
  const stelleVorher = nachbarn.findIndex(n => n.text.includes('Erfundener Befund drei')), erwartet = (nachbarn[stelleVorher + 1] ?? nachbarn[stelleVorher - 1]).id;
  await befunde().filter({ hasText: 'Erfundener Befund drei' }).click();
  await page.getByRole('heading', { level: 2, name: 'Erfundener Befund drei' }).waitFor(); // Sonst trifft der Klick noch den vorherigen Befund
  await klick('Bewusst akzeptieren');
  await klick('Akzeptieren');
  await text('Bitte begründen, warum die Abweichung akzeptiert ist.');
  await text('Der Kunde sieht diese Begründung in Bericht und Präsentation.');
  await page.getByLabel('Begründung').fill('Anderswo geregelt.');
  await klick('Akzeptieren');
  // Akzeptiert ist nicht mehr offen. Die Meldung führt noch hin.
  await page.getByRole('group', { name: 'Ergebnis' }).getByRole('link', { name: 'Akzeptiert 1' }).waitFor();
  // Weiter geht es beim nächsten der Liste, und die Adresse nennt ihn
  await page.waitForFunction(() => new URLSearchParams(location.hash.split('?')[1]).get('befund') === document.querySelector('.befund').dataset.befund);
  assert.equal(await page.locator('.befund').getAttribute('data-befund'), erwartet);
  await page.locator('#nachricht').getByRole('link', { name: 'Erfundener Befund drei' }).click();
  await text('Bewusst akzeptiert: Anderswo geregelt.');
  await bild('akzeptiert');

  // Die drei übrigen Befunde wählen
  await einzeln();
  for (const [i, t] of ['Eigener Titel', 'Erfundener Befund vier', 'Erfundener Befund zwei'].entries()) {
    await befunde().filter({ hasText: t }).click();
    await page.getByRole('heading', { level: 2, name: t }).waitFor();
    await klick('Fürs Gespräch wählen');
    await page.getByRole('button', { name: `Gespräch ${i + 1} ✓` }).waitFor();
  }
  await bild('gewaehlt');

  // Gefilterte Liste ist als Adresse aufrufbar
  await page.reload();
  await page.getByRole('button', { name: 'Gespräch 3 ✓' }).waitFor();

  // Ereignisse: Eine Quelle mit HTML erscheint als Text
  await page.getByRole('navigation', { name: 'Hauptmenü' }).getByRole('link', { name: 'Muster AG' }).click();
  await unter('Ereignisse');
  await text('2 Worker · 14 Tage gewählt');
  await text('Keine Regel zu Ereignissen ist anwendbar. Zur Stabilität gibt es keine Aussage.');
  assert.deepEqual(await page.getByRole('row').filter({ hasText: boese }).getByRole('cell').allInnerTexts(), [boese, '300', 'Fehler', '8', '2', '–', '']);
  assert.equal(await page.locator('img[src="x"]').count(), 0);

  // Schwellen für Ereignisse
  await page.getByRole('link', { name: 'Einstellungen', exact: true }).click();
  const schwellen = page.getByRole('region', { name: 'Schwellen für Ereignisse' });
  await schwellen.getByLabel('oder insgesamt mindestens').fill('0');
  await klick('Speichern', schwellen);
  await text('Jeder Schwellenwert muss mindestens 1 sein.');
  await schwellen.getByLabel('oder insgesamt mindestens').fill('20');
  await klick('Speichern', schwellen);
  await schwellen.getByText('Gespeichert.').waitFor();
  await bild('schwellen');

  // Warnfrist für den Stand der Quellen
  const warnfrist = page.getByRole('region', { name: 'Stand der Quellen' });
  await warnfrist.getByLabel('Warnen nach').fill('0');
  await klick('Speichern', warnfrist);
  await warnfrist.getByText('Die Warnfrist muss zwischen 1 und 3650 Tagen liegen.').waitFor();
  await warnfrist.getByLabel('Warnen nach').fill('200');
  await klick('Speichern', warnfrist);
  await warnfrist.getByText('Gespeichert.').waitFor();
  await page.reload();
  await titel('Einstellungen');
  assert.deepEqual([await warnfrist.getByLabel('Warnen nach').inputValue(), await schwellen.getByLabel('oder insgesamt mindestens').inputValue()], ['200', '20']);
  await schmal('warnfrist');

  // KI-Hinweise: Schlüssel eintragen, Zustimmung, übertragen, übernehmen, verwerfen
  const kiKarte = page.getByRole('region', { name: 'KI-Hinweise' });
  await kiKarte.getByLabel('Schlüssel von Anthropic').fill('falsch');
  await klick('Speichern', kiKarte);
  await page.getByText('Das ist kein Schlüssel von Anthropic.').waitFor();
  await kiKarte.getByLabel('Schlüssel von Anthropic').fill(KI_SCHLUESSEL);
  await klick('Speichern', kiKarte);
  await kiKarte.getByText('Schlüssel gespeichert').waitFor();
  assert.ok(!(await page.content()).includes('ERFUNDEN-1234'));
  await page.getByRole('navigation', { name: 'Hauptmenü' }).getByRole('link', { name: 'Muster AG' }).click();
  await unter('Ereignisse');
  assert.equal(await page.getByRole('button', { name: 'KI-Hinweis holen' }).count(), 0);
  await page.getByRole('link', { name: 'Im Reiter «KI» ändern' }).click();
  await seite('KI');
  await klick('Zustimmung bestätigen');
  await bild('ki-zustimmung');
  await page.getByRole('checkbox', { name: 'Unbekannte Ereignisse erklären' }).check();
  await klick('Zustimmung liegt vor');
  await page.getByRole('button', { name: 'Zustimmung ändern' }).waitFor();
  await unter('Ereignisse');
  await page.getByText('Der Kunde hat KI-Hinweisen zugestimmt.').waitFor();
  await klick('KI-Hinweis holen', page.getByRole('row').filter({ hasText: 'Beispiel-Fachanwendung' }));
  const sendung = page.getByRole('group', { name: 'Übertragung an den KI-Dienst' });
  assert.equal(await sendung.locator('pre').textContent(), 'Quelle: Beispiel-Fachanwendung\nID: 7');
  assert.ok(await sendung.getByRole('button', { name: 'Übertragen' }).isDisabled());
  await bild('ki-uebertragung');
  await sendung.getByLabel('Der Name verrät den Kunden nicht').check();
  assert.equal(kiAnfragen.length, 0);
  await klick('Übertragen', sendung);
  await text('KI-Vermutung, nicht geprüft');
  await page.getByText('Erfunden <img src=z onerror=alert(3)>').waitFor();
  assert.equal(await page.locator('img[src="z"]').count(), 0);
  assert.equal(kiAnfragen.length, 1);
  assert.ok(!/Muster|CTX-W/.test(kiAnfragen[0]));
  await klick('In den Bericht übernehmen');
  await page.getByRole('button', { name: 'Für den Bericht vorgemerkt ✓' }).waitFor();
  await bild('ki-hinweis');
  await klick('Verwerfen');
  await page.getByText('KI-Vermutung, nicht geprüft').waitFor({ state: 'detached' });
  await reiter('KI');
  await klick('Zustimmung ändern');
  await page.getByRole('checkbox', { name: 'Unbekannte Ereignisse erklären' }).uncheck();
  await klick('Speichern');
  await page.getByRole('button', { name: 'Zustimmung bestätigen' }).waitFor();
  await unter('Ereignisse');
  await page.getByText('KI-Hinweise sind für diesen Kunden ausgeschaltet.').waitFor();

  // Startseite zeigt den Stand
  await menue('Übersicht').click();
  await titel('Wo stehen die Kunden?');
  await inSpalte('Bereit für Bericht', 'Muster AG');
  await karte('Muster AG').getByText('Bericht noch nicht erstellt').waitFor();
  await bild('start');

  // Präsentation in eigenem Fenster
  await menue('Muster AG').click();
  await akte('Muster AG');
  await reiter('Bericht');
  await page.evaluate(() => { window.echtesOeffnen = window.open; window.open = () => null; });
  await klick('Öffnen');
  await text('Der Browser hat das Fenster blockiert. Bitte erlauben Sie Pop-ups für 127.0.0.1.');
  await page.evaluate(() => { window.open = window.echtesOeffnen; });
  const praes = await praesentiere();
  assert.deepEqual([await praes.title(), await praes.locator('.befunde h2').allInnerTexts()],
    ['Muster AG · Präsentation', ['1. Eigener Titel & mehr', '2. Erfundener Befund vier', '3. Erfundener Befund zwei']]);
  const gezeigt = await praes.locator('body').innerText();
  assert.ok(!gezeigt.includes(boese) && !/CTX-W/.test(gezeigt), 'Weder andere Kunden noch Server');
  await praes.getByText('Nicht gelesen: Versionen, Programme, Active Directory, Entra ID.').waitFor();
  await praes.getByText('Begründung: Anderswo geregelt.').waitFor();
  await praes.getByText('Keine Regel zu Ereignissen ist anwendbar. Zur Stabilität gibt es keine Aussage.').waitFor();
  assert.equal(await praes.locator('a, input, select, textarea').count(), 0, 'Die Präsentation führt nirgends hin');
  const nummer = /akte\/(\d+)/.exec(page.url())[1];
  assert.deepEqual([...new Set(praesAnfragen)], ['/api/zustand', `/api/akten/${nummer}/praesentation`]);
  await praesBreiten(praes, 'praesentation');
  // Lange Titel und ein einziger Befund
  await praes.route('**/praesentation', async r => {
    const p = await (await r.fetch()).json();
    p.befunde = [{ ...p.befunde[0], titel: 'Donaudampfschifffahrt'.repeat(10).slice(0, 200) }];
    p.kunde = 'M'.repeat(200);
    await r.fulfill({ json: p });
  });
  await praes.reload();
  await praes.getByRole('heading', { level: 1 }).waitFor();
  await praesBreiten(praes, 'praesentation-lang');
  // Ist nichts lesbar, heisst das nicht «in Ordnung»
  const leer = zahlen => Object.assign(zahlen, { hoch: 0, mittel: 0, tief: 0, erfuellt: 0, akzeptiert: 0, nichtPruefbar: 5 });
  await praes.unroute('**/praesentation');
  await praes.route('**/praesentation', async r => {
    const p = await (await r.fetch()).json();
    p.befunde = [];
    p.bereiche.forEach(b => b.zahlen && leer(b.zahlen));
    await r.fulfill({ json: p });
  });
  await praes.reload();
  await praes.getByText('Es liess sich nichts prüfen.').waitFor();
  assert.equal(await praes.getByText('Keine offenen Abweichungen.').count(), 0);
  await praes.unroute('**/praesentation');
  // Nochmals geöffnet, führt «Zurück» nicht zu dem, was vorher im Fenster stand
  const laengeVorher = await praes.evaluate(() => history.length);
  await klick('Öffnen');
  await praes.getByRole('heading', { level: 2, name: '3. Erfundener Befund zwei' }).waitFor();
  assert.equal(await praes.evaluate(() => history.length), laengeVorher);
  await Promise.all([praes.waitForEvent('close'), praes.keyboard.press('Escape').catch(() => {})]); // Mit dem Fenster endet auch der Tastendruck
  await page.route('**/berichte', async r => {
    const u = await (await r.fetch()).json();
    leer(u.zahlen);
    await r.fulfill({ json: u });
  });
  await page.route('**/befunde', async r => r.fulfill({ json: { ...await (await r.fetch()).json(), auswahl: [], vorschlag: [] } }));
  await page.reload();
  await reiter('Bericht');
  await text('Es liess sich nichts prüfen.');
  await page.unroute('**/berichte');
  await page.unroute('**/befunde');
  await page.reload();
  await seite('Bericht');
  await menue('Übersicht').click();
  await titel('Wo stehen die Kunden?');

  // Berichte laden
  await karte('Muster AG').getByRole('link', { name: 'Bericht erstellen' }).click();
  await seite('Bericht');
  await page.getByRole('region', { name: 'Befunde für das Gespräch' }).getByText('Eigener Titel & mehr').waitFor();
  await page.getByRole('region', { name: 'Voller Bericht' }).getByRole('link', { name: 'Bewusst akzeptiert 1' }).waitFor();
  await bild('bericht');
  await ladeBericht('Eine Seite', 'Als PDF', 'Muster AG - Eine Seite - 2026-12-26.pdf', '%PDF');
  await ladeBericht('Eine Seite', 'Als Word', 'Muster AG - Eine Seite - 2026-12-26.docx', 'PK');
  await ladeBericht('Voller Bericht', 'Als PDF', 'Muster AG - Voller Bericht - 2026-12-26.pdf', '%PDF');
  await ladeBericht('Voller Bericht', 'Als Word', 'Muster AG - Voller Bericht - 2026-12-26.docx', 'PK');
  await schmal('bericht');

  // Ein neuer Text macht den Bericht alt
  await page.getByRole('link', { name: 'Auswahl ändern' }).click();
  await befunde().filter({ hasText: 'Erfundener Befund vier' }).click();
  await page.getByRole('heading', { level: 2, name: 'Erfundener Befund vier' }).waitFor();
  await klick('Text bearbeiten');
  await page.getByLabel('Massnahme').fill('Andere Massnahme.');
  await klick('Speichern');
  await text('Andere Massnahme.');
  await menue('Muster AG').click();
  await akte('Muster AG');
  await bild('akte');
  await page.getByRole('link', { name: '1 bewusst akzeptiert' }).click();
  await seite('Befunde');
  assert.deepEqual([await befunde().count(), /Erfundener Befund drei/.test(await befunde().first().innerText())], [1, true]);
  await menue('Muster AG').click();
  await akte('Muster AG');
  await reiter('Bericht');
  assert.equal(await page.getByText(/^Seit der Word-Datei vom \d\d\.\d\d\.\d{4} hat sich etwas geändert\.$/).count(), 2);
  await bild('bericht-geaendert');

  // Abschliessen und wieder öffnen
  await klick('Akte abschliessen');
  await text('Mit veraltetem Stand abschliessen?');
  await klick('Trotzdem abschliessen');
  await page.getByRole('button', { name: 'Wieder öffnen' }).waitFor();
  assert.ok(await page.getByRole('region', { name: 'Voller Bericht' }).getByRole('button', { name: 'Als PDF' }).isEnabled());
  await menue('Übersicht').click();
  await inSpalte('Abgeschlossen', 'Muster AG');
  await karte('Muster AG').getByRole('link', { name: 'Akte öffnen' }).click();
  await akte('Muster AG');
  await reiter('Verwalten');
  for (const n of ['Neu bewerten', 'Import entfernen', 'Umbenennen']) assert.equal(await page.getByRole('button', { name: n }).count(), 0, 'Abgeschlossene Akte ist gesperrt');
  await reiter('Bericht');
  await klick('Wieder öffnen');
  await page.getByRole('button', { name: 'Akte abschliessen' }).waitFor();
  await reiter('Verwalten');
  await page.getByRole('button', { name: 'Neu bewerten' }).waitFor();
  await menue('Übersicht').click();
  await inSpalte('Bereit für Bericht', 'Muster AG');

  // Ein neuer Stand desselben Systems braucht eine Rückfrage
  await page.getByRole('link', { name: 'ZIP importieren' }).first().click();
  await page.getByLabel('Kunde', { exact: true }).selectOption({ label: 'Muster AG' });
  assert.equal(await page.getByLabel('Name des Kunden').isVisible(), false);
  await page.getByLabel('ZIP des Sammlers').setInputFiles(neuer);
  await klick('Importieren');
  await page.getByText('Schon in der Akte: CTX-W001. Die Ereignisse früherer Abende bleiben.').waitFor();
  await bild('ersetzen');
  await klick('Ersetzen');
  await text('In «Muster AG» ersetzt: CTX-W001.');
  // Ein ZIP, das zu alt ist, ändert nichts und sagt es
  await page.getByLabel('ZIP des Sammlers').setInputFiles(aelter);
  await klick('Importieren');
  await text('Das ZIP vom 01.11.2026 09:00 ist mehr als 30 Tage älter als der neuste Abend in der Akte. Seine Ereignisse zählen nicht mehr mit.');

  // Umgebung: Karte in der Kundenakte, Sprung zur Karte, Abwahl für den Bericht
  await page.getByLabel('Kunde', { exact: true }).selectOption({ label: 'Neuer Kunde' });
  await page.getByLabel('Name des Kunden').fill('Umgebung AG');
  await page.getByLabel('ZIP des Sammlers').setInputFiles(umgebungszip);
  await klick('Importieren');
  await text('In «Umgebung AG» importiert: CTX-W001, CTX-W002 und CTX-W003.');
  await menue('Umgebung AG').click();
  await akte('Umgebung AG');
  await reiter('Systeme');
  const umgebung = page.getByRole('region', { name: 'Umgebung' }), auswertung = name => page.getByRole('region', { name, exact: true });
  assert.deepEqual((await umgebung.locator('.zeile').allInnerTexts()).map(t => t.replace(/\s+/g, ' ').trim().replace(/noch .*/, '')), ['Support-Ende Windows Server 2008 R2 Standard, Build 7601, Klassisches Teams und Windows Server 2016 3 bald, abgelaufen oder zu alt', 'Zertifikate nicht alles gelesen 1 bald oder abgelaufen',
    'Unterschiede zwischen den Workern 27', 'Teams und Edge nicht alles gelesen 1 Voraussetzung fehlt', 'Möglicher Ballast nicht gelesen']);
  await bild('umgebung-akte');
  await schmal('umgebung-akte');
  await umgebung.getByRole('link', { name: /^Möglicher Ballast/ }).click();
  await seite('Umgebung');
  assert.equal(await page.evaluate(() => document.activeElement.id), 'karte-ballast');
  await auswertung('Möglicher Ballast').getByText('Mit diesem Sammler nicht gelesen.').waitFor();
  await auswertung('Zertifikate').getByText('<img src=q onerror=alert(4)>').waitFor();
  assert.equal(await page.locator('img[src="q"]').count(), 0);
  const viele = auswertung('Unterschiede zwischen den Workern');
  assert.equal(await viele.getByText('Beispiel 34').isVisible(), false);
  await viele.getByText('7 weitere anzeigen').click();
  await viele.getByText('Beispiel 34').waitFor();
  assert.match(await auswertung('Teams und Edge').getByRole('row').filter({ hasText: 'Neues Teams' }).innerText(), /fehlt auf 1 \(CTX-W002\)/);
  await auswertung('Teams und Edge').getByRole('row').filter({ hasText: 'Klassisches Teams' }).getByText('noch auf 1 (CTX-W001)').waitFor();
  await auswertung('Support-Ende').getByRole('row').filter({ hasText: 'Build 7601' }).getByText('älter als Versionen mit belegtem Termin').waitFor();
  const haken = auswertung('Zertifikate').getByLabel('Im vollen Bericht');
  await Promise.all([page.waitForResponse(r => r.request().method() === 'PUT' && r.ok()), haken.uncheck()]);
  await page.reload();
  await seite('Umgebung');
  assert.deepEqual([await haken.isChecked(), await auswertung('Support-Ende').getByLabel('Im vollen Bericht').isChecked()], [false, true]);
  await schmal('umgebung');

  // Betrieb: zweites ZIP zum selben Kunden, Karte in der Kundenakte, Kurven mit Lücke, Werte je Stunde
  await menue('Umgebung AG').click();
  await akte('Umgebung AG');
  await unter('Betrieb');
  await page.getByText('Dafür fehlt ein gelesener Verwaltungsserver.').waitFor();
  await reiter('Verwalten');
  await page.getByRole('region', { name: 'Importierte Daten' }).getByRole('link', { name: 'ZIP importieren' }).click();
  await page.getByLabel('ZIP des Sammlers').setInputFiles(betriebszip);
  await klick('Importieren');
  await text('In «Umgebung AG» importiert: MGMT-01.');
  await menue('Umgebung AG').click();
  await akte('Umgebung AG');
  await reiter('Systeme');
  const betrieb = page.getByRole('region', { name: 'Betrieb' });
  assert.deepEqual((await betrieb.locator('.zeile').allInnerTexts()).map(t => t.replace(/\s+/g, ' ').trim()), ['Anmeldedauer am längsten: Gruppenrichtlinien, 18,6 s 47 s', 'Fehlgeschlagene Verbindungen am häufigsten: Keine freie Maschine 6,2 %', 'Auslastung CPU auf CTX-W001 91 % in der Spitze', 'FSLogix-Container 412 Container, Konten nicht geprüft 19 % frei']);
  await bild('betrieb-akte');
  await schmal('betrieb-akte');
  await betrieb.getByRole('link', { name: /^Auslastung/ }).click();
  await seite('Betrieb');
  assert.equal(await page.evaluate(() => document.activeElement.id), 'karte-auslastung');
  await auswertung('Auslastung').getByText('Citrix-Daten vom 26.11.2026 bis 26.12.2026').waitFor();
  await auswertung('Anmeldedauer').getByText('Citrix-Daten vom 20.12.2026 bis 26.12.2026').waitFor();
  await auswertung('Auslastung').getByText('Dazu 23 persönliche Arbeitsplätze, nur gezählt').waitFor();
  await auswertung('Anmeldedauer').getByText('Median aus 3’412 Anmeldungen').waitFor();
  await auswertung('Anmeldedauer').getByText('keine Werte').waitFor();
  await auswertung('FSLogix-Container').getByText('unter 20 %', { exact: true }).waitFor();
  const gescheitert = auswertung('Fehlgeschlagene Verbindungen');
  await gescheitert.getByText('318 von 5’130 Verbindungen gescheitert').waitFor();
  await gescheitert.getByText('22 Abbrüche durch Benutzer nicht mitgezählt').waitFor();
  assert.match(await gescheitert.getByRole('row').filter({ hasText: 'Persönliche Arbeitsplätze' }).innerText(), /43\s+2,4 %\s+Endgerät verband sich nicht rechtzeitig/);
  const last = auswertung('Auslastung'), cpu = last.getByRole('slider', { name: 'CPU nach Stunde des Tages' });
  // Um 12 Uhr fehlen Werte: zwei Stücke statt einer durchgezogenen Linie
  assert.equal(await cpu.locator('polyline.hoch').count(), 2);
  assert.equal(await page.locator('img[src="b"]').count(), 0);
  await cpu.focus();
  assert.equal(await cpu.getAttribute('aria-valuetext'), '9 Uhr: höchster Wert 91 %, Mittel 20 %');
  for (const taste of ['ArrowRight', 'ArrowRight', 'ArrowRight']) await page.keyboard.press(taste);
  await last.getByText('12 Uhr: keine Werte').waitFor();
  const flaeche = await cpu.boundingBox();
  await page.mouse.move(flaeche.x + flaeche.width * 0.95, flaeche.y + flaeche.height / 2);
  await last.getByText('23 Uhr: höchster Wert 30 %, Mittel 20 %').waitFor();
  assert.match(await last.getByRole('row').filter({ hasText: 'CTX-W001' }).innerText(), /31\s+91 % \(CTX-W001\)\s+52 % \(CTX-W001\)/);
  await bild('betrieb');
  await schmal('betrieb');
  await menue('Einstellungen').click();
  const grenzen = auswertung('Schwellen für Auswertungen');
  await grenzen.getByLabel('Zertifikate: Vorwarnung ab').fill('0');
  await klick('Speichern', grenzen);
  await grenzen.getByText('Jeder Schwellenwert muss mindestens 1 sein.').waitFor();
  await grenzen.getByLabel('Zertifikate: Vorwarnung ab').fill('30');
  await grenzen.getByLabel('Anmeldung: auffällig ab').fill('40');
  await grenzen.getByLabel('CPU und Speicher: auffällig ab').fill('95');
  await klick('Speichern', grenzen);
  await grenzen.getByText('Gespeichert.').waitFor();
  await menue('Umgebung AG').click();
  await akte('Umgebung AG');
  await reiter('Systeme');
  await betrieb.waitFor();
  // Eine bewertete Akte behält ihre Schwellen bis zur nächsten Bewertung
  assert.deepEqual(await betrieb.locator('.zeile .warnung').allInnerTexts(), ['6,2 %', '91 % in der Spitze', '19 % frei']);
  await reiter('Verwalten');
  await Promise.all([page.waitForResponse(a => a.url().endsWith('/bewerten') && a.ok()), klick('Neu bewerten')]);
  await reiter('Systeme');
  await betrieb.locator('.zeile .warnung').getByText('47 s').waitFor();
  assert.deepEqual(await betrieb.locator('.zeile .warnung').allInnerTexts(), ['47 s', '6,2 %', '19 % frei']);
  // Scheitert eine Auswertung, bleibt die Kundenakte benutzbar
  await page.route('**/umgebung', r => r.fulfill({ status: 404, contentType: 'application/json', body: '{}' }));
  await page.reload();
  await betrieb.waitFor();
  await umgebung.getByText('Konnte nicht geladen werden').waitFor();
  await page.unroute('**/umgebung');
  await reiter('Verwalten');
  await klick('Kunde löschen');
  await klick('Endgültig löschen');
  await titel('Wo stehen die Kunden?');

  // Programme: ohne Liste nicht geprüft, Liste laden, neu bewerten, von der Seite zum Befund
  await page.getByRole('link', { name: 'ZIP importieren' }).first().click();
  await titel('ZIP importieren');
  await page.getByLabel('Kunde', { exact: true }).selectOption({ label: 'Neuer Kunde' });
  await page.getByLabel('Name des Kunden').fill('Programme AG');
  await page.getByLabel('ZIP des Sammlers').setInputFiles(programmzip);
  await klick('Importieren');
  await text('In «Programme AG» importiert: CTX-W001, CTX-W002 und CTX-W003.');
  await text(/^4 neue Applikationen sind jetzt bekannt: 7-Zip, <img src=p onerror=alert\(6\)>, Windows und WinSCP\. Bekannte Applikationen ansehen$/);
  await bild('applikationen-nach-import');
  await menue('Programme AG').click();
  await akte('Programme AG');
  await reiter('Systeme');
  const programme = page.getByRole('region', { name: 'Programme', exact: true });
  await programme.getByRole('link', { name: /^Bekannte Sicherheitslücken nicht geprüft/ }).click();
  await seite('Programme');
  await text(/3 Worker · Daten vom 26.12.2026 · keine Sicherheitsliste/);
  await auswertung('Bekannte Sicherheitslücken').getByText('Bekannte Sicherheitslücken wurden nicht geprüft: Es war keine Sicherheitsliste geladen.').waitFor();
  const alleKarte = auswertung('Alle Applikationen dieses Kunden');
  assert.match(await alleKarte.getByRole('row').filter({ hasText: '<img src=p onerror=alert(6)>' }).innerText(), /nicht prüfbar\s+es war keine Sicherheitsliste geladen$/);
  await alleKarte.getByText(/Updates mit KB-Nummer, meist zu Office, sind nicht mitgezählt\./).waitFor();
  assert.equal(await page.getByText('KB1234567').count(), 0);
  assert.equal(await page.locator('img[src="p"]').count(), 0);
  await bild('programme-ohne-liste');
  await page.getByRole('link', { name: 'In den Einstellungen' }).click();
  await titel('Einstellungen');
  const listenkarte = auswertung('Sicherheitsliste');
  await listenkarte.getByText('noch keine geladen').waitFor();
  await klick('Neue Liste laden', listenkarte);
  await listenkarte.getByText('Bei GitHub liegt keine Sicherheitsliste. Die bisherige Liste bleibt.').waitFor();
  listenalter = 9;
  await klick('Neue Liste laden', listenkarte);
  await listenkarte.getByText(/^Geladen: Sicherheitsliste vom /).waitFor();
  assert.equal(await listenkarte.locator('.warnung').innerText(), '9 Tage alt');
  await listenkarte.scrollIntoViewIfNeeded();
  await bild('programme-einstellungen');
  const fristen = auswertung('Schwellen für Programme');
  await fristen.getByLabel('Befund erst, wenn die Korrektur älter ist als').fill('0');
  await klick('Speichern', fristen);
  await fristen.getByText('Jeder Schwellenwert muss mindestens 1 sein.').waitFor();
  await fristen.getByLabel('Befund erst, wenn die Korrektur älter ist als').fill('20');
  await fristen.getByLabel('Liste gilt als alt nach').fill('10');
  await klick('Speichern', fristen);
  await fristen.getByText('Gespeichert.').waitFor();
  await page.reload();
  await titel('Einstellungen');
  await listenkarte.getByText('9 Tage alt').waitFor();
  assert.equal(await listenkarte.locator('.warnung').count(), 0);
  await schmal('programme-einstellungen');
  await menue('Programme AG').click();
  await akte('Programme AG');
  await reiter('Systeme');
  await programme.getByText('nicht geprüft').first().waitFor(); // Die Akte ändert sich nicht von selbst
  await reiter('Überblick');
  await page.getByRole('region', { name: 'Bewertung ist veraltet' }).waitFor();
  await bild('programme-veraltet');
  await Promise.all([page.waitForResponse(a => a.url().endsWith('/bewerten') && a.ok()), klick('Neu bewerten')]);
  await reiter('Systeme');
  await programme.getByRole('link', { name: /^Bekannte Sicherheitslücken 7-Zip 1 Programm/ }).waitFor();
  await bild('programme-akte');
  await schmal('programme-akte');
  await programme.getByRole('link', { name: /^Bekannte Sicherheitslücken/ }).click();
  await seite('Programme');
  assert.equal(await page.evaluate(() => document.activeElement.id), 'karte-luecken');
  const lueckenkarte = auswertung('Bekannte Sicherheitslücken');
  await lueckenkarte.getByText('1 von 1 geprüften Produkt hat offene Lücken, für die es eine Korrektur gibt.').waitFor();
  assert.match(await lueckenkarte.getByRole('row').nth(1).innerText(), /^7-Zip\s+24\.01\s+24\.09\s+4, davon 1 ausgenutzt\s+älteste Korrektur seit 55 Tagen\s+1 Worker \(CTX-W001\)\s+hoch ansehen$/);
  await lueckenkarte.getByText(/Frist von 20 Tagen sind Erfahrungswerte fleXunite/).waitFor();
  assert.match(await alleKarte.getByRole('row').filter({ hasText: '7-Zip' }).innerText(), /^7-Zip\s+Igor Pavlov\s+24\.01, 25\.00\s+3 Worker\s+4 Lücken\s+betrifft 1 Worker \(CTX-W001\)/);
  await klick('Nicht prüfbar 3', alleKarte); // Auch WinSCP (Liste ohne Lücke in 24 Monaten) und Windows (fehlt in der Liste) heissen nie sicher
  assert.equal(await alleKarte.getByRole('row').count(), 4);
  await klick('Alle 4', alleKarte);
  await alleKarte.getByRole('searchbox').fill('pavlov');
  assert.equal(await alleKarte.getByRole('row').count(), 2);
  const berichtshaken = alleKarte.getByLabel('Im vollen Bericht');
  await berichtshaken.uncheck();
  await berichtshaken.and(page.locator(':enabled')).waitFor();
  await page.reload();
  await seite('Programme');
  assert.equal(await berichtshaken.isChecked(), false);
  await berichtshaken.check();
  await berichtshaken.and(page.locator(':enabled')).waitFor();
  await bild('programme');
  await schmal('programme');
  await lueckenkarte.getByRole('link', { name: 'Befund zu 7-Zip ansehen' }).click();
  await seite('Befunde');
  const programmbefund = page.getByRole('region', { name: 'Befund', exact: true });
  await programmbefund.getByRole('heading', { level: 2, name: '7-Zip hat bekannte Sicherheitslücken' }).waitFor();
  assert.match(await programmbefund.getByRole('row').nth(1).innerText(), /^Version\s+24\.01.*\s24\.09$/s);
  assert.deepEqual(await programmbefund.getByRole('link', { name: /^CVE-/ }).allInnerTexts(), ['CVE-0000-0004', 'CVE-0000-0002', 'CVE-0000-0001']);
  await programmbefund.getByText('1 weitere anzeigen').click();
  await programmbefund.getByRole('link', { name: 'CVE-0000-0003' }).waitFor();
  await programmbefund.getByText(/Schwere: Erfahrungswert fleXunite\. Hoch, weil eine Lücke ausgenutzt wird\./).waitFor();
  await bild('programme-befund');
  await schmal('programme-befund');
  await klick('Fürs Gespräch wählen');
  await page.getByRole('button', { name: 'Gespräch 1 ✓' }).waitFor();
  await menue('Programme AG').click();
  await akte('Programme AG');
  await reiter('Bericht');
  await page.getByRole('region', { name: 'Voller Bericht' }).getByText('Der Bericht nennt Systeme mit offenen Lücken. Bitte nur verschlüsselt weitergeben.').waitFor();
  assert.equal(await page.getByRole('region', { name: 'Eine Seite' }).getByText('verschlüsselt').count(), 0);
  await bild('programme-bericht');

  // Bekannte Applikationen: Warnungen je Kunde, darin je Applikation. Mit dem Kunden verschwindet, was nur er hatte
  const bekannte = async () => { await page.getByRole('navigation', { name: 'Hauptmenü' }).getByRole('link', { name: 'Bekannte Applikationen' }).click(); await titel('Bekannte Applikationen'); };
  await bekannte();
  const warnung = page.getByRole('region', { name: 'Programme AG', exact: true });
  assert.match(await warnung.getByRole('row').nth(1).innerText(), /^7-Zip\s+24\.01\s+[\d.]+\s+\d+, davon 1 ausgenutzt/);
  await page.getByRole('region', { name: 'Ohne Warnung' }).getByText(/Nicht geprüft: Die Programme sind nicht gelesen/).first().waitFor();
  await bild('applikationen-warnungen');
  await schmal('applikationen-warnungen');
  await page.getByRole('link', { name: /^Alle Applikationen \d+$/ }).click();
  const applikationen = page.getByRole('region', { name: 'Applikationen', exact: true });
  assert.match(await applikationen.getByRole('row').filter({ hasText: '7-Zip' }).innerText(), /^7-Zip\s+Igor Pavlov\s+prüfbar[\s\S]*neu\s+1 Akte$/);
  assert.equal(await page.locator('img[src="p"]').count(), 0);
  await bild('applikationen-alle');
  await schmal('applikationen-alle');
  await page.getByRole('searchbox').fill('gibt es nicht');
  await text('Keine Applikation mit diesem Filter.');
  await page.goBack();
  await warnung.waitFor();
  await page.goForward();
  await text('Keine Applikation mit diesem Filter.'); // Filter und Suche überleben «Zurück» und «Vor»
  assert.equal(await page.getByRole('searchbox').inputValue(), 'gibt es nicht');
  await page.goBack();
  await warnung.getByRole('link', { name: 'Programme AG', exact: true }).click();
  await seite('Programme');
  await menue('Programme AG').click();
  await akte('Programme AG');
  await reiter('Verwalten');
  await klick('Kunde löschen');
  await klick('Endgültig löschen');
  await titel('Wo stehen die Kunden?');
  await bekannte();
  await page.getByRole('link', { name: /^Alle Applikationen \d+$/ }).click();
  await text('Es ist noch keine Applikation bekannt.');

  // Nur Betriebsdaten: ohne Bewertung sichtbar
  await page.getByRole('link', { name: 'ZIP importieren' }).first().click();
  await titel('ZIP importieren');
  await page.getByLabel('Kunde', { exact: true }).selectOption({ label: 'Neuer Kunde' });
  await page.getByLabel('Name des Kunden').fill('Betrieb AG');
  await page.getByLabel('ZIP des Sammlers').setInputFiles(betriebszip);
  await klick('Importieren');
  await text('In «Betrieb AG» importiert: MGMT-01.');
  await menue('Betrieb AG').click();
  await akte('Betrieb AG');
  await page.getByText('Bewerten lassen sich Worker, Server, Active Directory und Entra ID.').waitFor();
  await reiter('Systeme');
  await betrieb.getByText('91 % in der Spitze').waitFor();
  await unter('Betrieb');
  await menue('Betrieb AG').click();
  await akte('Betrieb AG');
  await reiter('Verwalten');
  await klick('Kunde löschen');
  await klick('Endgültig löschen');
  await titel('Wo stehen die Kunden?');

  await page.getByRole('link', { name: 'ZIP importieren' }).first().click();
  await titel('ZIP importieren');
  await page.getByLabel('Kunde', { exact: true }).selectOption({ label: 'Muster AG' });

  // Fremde Datei
  await page.getByLabel('ZIP des Sammlers').setInputFiles(path.join(__dirname, 'package.json'));
  await klick('Importieren');
  await text('Das ist kein ZIP des Sammlers.');

  // Sammler bereitstellen: Paket laden, Signatur ändern
  const lade = async () => {
    const [d] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: 'Paket herunterladen' }).click()]);
    assert.match(d.suggestedFilename(), /^fleXunite-Sammler-[\d.]+\.zip$/);
    return fs.readFileSync(await d.path()).toString('latin1');
  };
  await page.getByRole('link', { name: 'Sammler', exact: true }).click();
  await titel('Sammler bereitstellen');
  await page.getByText('Unsigniert mit Prüfsumme.').waitFor();
  assert.match(await page.locator('pre').first().textContent(), /^[0-9A-F]{64}$/);
  await bild('sammler');
  assert.ok(!(await lade()).includes('SIGNIEREN.txt'));
  await page.getByRole('link', { name: 'Ändern', exact: true }).click();
  await titel('Einstellungen');
  assert.ok(await page.getByLabel('Zertifikat von fleXunite').isDisabled());
  await page.getByLabel('Kunde signiert selbst').check();
  await text('Gespeichert.');
  await bild('signatur');
  await page.getByRole('link', { name: 'Sammler', exact: true }).click();
  await page.getByText('Kunde signiert selbst.').waitFor();
  assert.ok((await lade()).includes('SIGNIEREN.txt'));

  // Regeln
  await page.getByRole('link', { name: 'Regeln', exact: true }).click();
  await titel('Regeln');
  await page.getByText('Regelstand 0.1 · 5 Regeln geladen · 0 Ausnahmen').waitFor();
  await page.getByRole('region', { name: 'Nicht geladen' }).getByText('FSL-099.yaml').waitFor();
  const zeilen = () => page.locator('.regeln .klappe').allInnerTexts();
  assert.equal((await zeilen()).length, 5);
  await klick('FSLogix 2');
  assert.deepEqual(await zeilen(), ['FSL-001', 'FSL-002']);
  await page.getByLabel('Suchen in ID und Titel').fill('FÜNF');
  assert.deepEqual(await zeilen(), ['FSL-002']);
  await page.getByLabel('Suchen in ID und Titel').fill('def-00');
  await text('Keine Regel mit diesem Filter.');
  await klick('Alle 5');
  assert.deepEqual(await zeilen(), ['DEF-001', 'DEF-002', 'DEF-003']);
  await klick('DEF-002');
  await page.getByText('Erfundene Massnahme.').filter({ visible: true }).waitFor();
  await page.getByText('Support-Ende (', { exact: false }).click();
  await page.getByText('Windows Server 2016', { exact: true }).waitFor();
  await bild('regeln');
  await schmal('regeln');
  await page.goto(`${URL}/#/`);
  await page.getByRole('alert').getByText('1 Regel ist nicht geladen und fehlt in jeder Bewertung.').waitFor();
  await page.getByRole('link', { name: 'Regeln ansehen' }).click();
  await titel('Regeln');

  // Demo-Modus: einschalten, umsehen, zurücksetzen, beenden
  const band = page.getByText('Demo-Modus: Alle Namen, Firmen und Zahlen sind erfunden. Ihre echten Akten sind unberührt.');
  assert.equal(await band.count(), 0);
  await menue('Einstellungen').click();
  await titel('Einstellungen');
  await bild('demo-aus');

  const updates = page.getByRole('region', { name: 'Updates' });
  // Mac im temporären Ordner: Anleitung statt Suche. Die Antwort ist nachgestellt.
  await page.route('**/api/updates', async r => r.fulfill({ json: { ...await (await r.fetch()).json(), hindernis: 'temporaerer-ordner' } }));
  await page.reload();
  await updates.getByText('Updates gehen im Moment nicht').waitFor();
  await updates.getByText('xattr -dr com.apple.quarantine "/Applications/Assessment Assistent.app"').waitFor();
  assert.equal(await updates.getByRole('button').count(), 0);
  await updates.scrollIntoViewIfNeeded();
  await bild('updates-mac');
  await page.unroute('**/api/updates');
  await page.reload();
  await titel('Einstellungen');
  // Updates: ohne Einrichtung suchen, danach zu viele Anfragen
  assert.equal(await updates.getByRole('textbox').count(), 0);
  await klick('Nach Updates suchen');
  await page.getByText('Version 99.0.0 ist da').waitFor();
  await page.getByText('vom 09.01.2027, 48 MB').waitFor();
  await page.getByText('<img src=y onerror=alert(2)>').waitFor();
  assert.equal(await page.locator('img[src="y"]').count(), 0);
  await bild('updates-neu');
  await klick('Jetzt aktualisieren');
  await text('Updates gibt es nur für Windows, Mac und Docker.');
  // Docker und Neustart: Antworten nachgestellt
  await page.route('**/api/updates/aktualisieren', r => r.fulfill({ json: { befehle: ['docker load -i daten/updates/x.tar.gz', 'docker compose up -d'] } }));
  await klick('Jetzt aktualisieren');
  await text('docker compose up -d');
  await bild('updates-docker');
  await page.unroute('**/api/updates/aktualisieren');
  await page.route('**/api/updates/aktualisieren', r => r.fulfill({ status: 202 }));
  await page.route('**/api/zustand', async r => {
    try { await r.fulfill({ json: { ...await (await r.fetch()).json(), version: '99.0.0' } }); }
    catch { } // Die Seite lädt neu, während die Antwort unterwegs ist
  });
  await klick('Nach Updates suchen');
  await Promise.all([page.waitForEvent('load'), klick('Jetzt aktualisieren')]);
  await titel('Einstellungen');
  await page.unrouteAll({ behavior: 'ignoreErrors' }); // Eine Abfrage kann noch unterwegs sein
  await titel('Einstellungen');
  gebremst = true;
  await klick('Nach Updates suchen');
  await text('GitHub nimmt im Moment keine weiteren Anfragen an. Bitte in einer Stunde noch einmal versuchen.');

  await klick('Demo-Modus einschalten');
  await titel('Wo stehen die Kunden?');
  await band.waitFor();
  for (const [stand, name] of [['Import offen', 'Beispiel AG'], ['In Bewertung', 'Muster AG'], ['Bereit für Bericht', 'Test AG'], ['Abgeschlossen', 'Demo GmbH']]) await inSpalte(stand, name);
  assert.equal(await page.getByRole('article').count(), 5);
  await bild('demo-start');
  await menue('Muster AG').click();
  await akte('Muster AG');
  await bild('demo-akte');
  // Vergleich mit dem früheren Assessment: Der Überblick nennt die Zahlen, die Seite jeden Befund, nichts davon ändert eine Akte
  const seither = page.getByRole('region', { name: 'Seit dem letzten Assessment' });
  assert.match(await seither.innerText(), /^Seit «Muster AG 2025», Daten vom 26\.12\.2025: ✓ 3 behoben · 5 neu · \d+ unverändert · \d+ nicht vergleichbar/);
  await seither.getByRole('link', { name: 'Vergleich ansehen' }).click();
  await page.locator('h1[data-seite="Vergleich"]').waitFor();
  const teil = name => page.getByRole('region', { name, exact: true });
  assert.match(await teil('Behoben').getByRole('row').nth(1).innerText(), /hoch\s+Das Konto Gast ist aktiv\s+weicht ab\s+erfüllt/);
  await teil('Neu').getByText('Ein heute betroffenes System war damals nicht gelesen').first().waitFor();
  await teil('Nicht vergleichbar').getByText('Befunde und Gründe anzeigen').click();
  await teil('Nicht vergleichbar').getByText('Damals nicht prüfbar').first().waitFor();
  await bild('demo-vergleich');
  await page.getByLabel('Frühere Akte').selectOption({ label: 'Demo GmbH, Daten vom 28.10.2026' });
  await page.waitForURL(/vergleich\?mit=/);
  await page.getByText('Vom 28.10.2026 bis zum 26.12.2026:').waitFor();
  await page.goBack();
  await teil('Behoben').getByRole('link', { name: 'Das Konto Gast ist aktiv' }).click();
  await page.getByRole('heading', { level: 2, name: 'Das Konto Gast ist aktiv' }).waitFor();
  await menue('Muster AG').click();
  await akte('Muster AG');
  // Massnahmenplan: nur bei den Aufgaben, als Excel bei den Downloads
  await reiter('Befunde');
  const [plan] = await Promise.all([page.waitForEvent('download'), klick('Massnahmenplan (Excel)')]);
  assert.equal(plan.suggestedFilename(), 'DEMO Muster AG - Massnahmenplan - 2026-12-26.xlsx');
  assert.equal(fs.readFileSync(await plan.path()).subarray(0, 2).toString(), 'PK');
  await text('Der Massnahmenplan liegt bei den Downloads.');
  await page.getByRole('group', { name: 'Ansicht' }).getByRole('link', { name: 'Einzeln' }).click();
  await page.getByRole('button', { name: 'Massnahmenplan (Excel)' }).waitFor({ state: 'detached' });
  await menue('Muster AG').click();
  await akte('Muster AG');
  await reiter('Systeme');
  await page.getByRole('row').filter({ hasText: 'FILES01' }).first().waitFor();
  // Verbindungen der Worker: Tabelle, was daran auffällt, zum Befund und zurück
  const verbindungen = page.getByRole('region', { name: 'Verbindungen der Worker' }), wege = verbindungen.getByRole('table', { name: 'Verbindungen der Worker' }).getByRole('row');
  await verbindungen.getByText('Gelesen am 26.12.2026 um 09:02, ein Moment und kein Verlauf. Mittlerer Wert aus drei Messungen').waitFor();
  assert.equal(await wege.count(), 4);
  assert.match(await wege.nth(1).innerText(), /^CTX-W004\s+✓ CTX-DDC01 1\sms\s+CTX-DDC02 nicht erreichbar\s+✓ DC01 1\sms\s+✓ ABLAGE\.EXAMPLE 1\sms$/);
  assert.match(await wege.nth(2).innerText(), /^CTX-W005\s[^]*✓ DC09 24\sms\s+anderer Standort: Genf\s+! ABLAGE\.EXAMPLE 28\sms$/);
  assert.match(await wege.nth(3).innerText(), /^CTX-W001 bis CTX-W003\s/);
  assert.equal(await verbindungen.getByRole('listitem').count(), 3);
  await verbindungen.scrollIntoViewIfNeeded();
  await bild('demo-verbindungen');
  await schmal('demo-verbindungen');
  await verbindungen.getByRole('link', { name: 'Befund «Worker erreicht einen Delivery Controller nicht» ansehen' }).click();
  await page.getByRole('heading', { level: 2, name: 'Worker erreicht einen Delivery Controller nicht' }).waitFor();
  assert.match(await page.getByRole('table', { name: 'Verbindungen', exact: true }).getByRole('row').nth(1).innerText(), /^CTX-W004\s+CTX-DDC02, Port 80\s+keiner$/);
  await bild('demo-befund-verbindung');
  await schmal('demo-befund-verbindung');
  await page.getByRole('link', { name: 'VDA kann sich bei keinem Delivery Controller registrieren', exact: true }).click();
  await page.locator('.verdacht').filter({ hasText: 'Beim Lesen fehlte eine Verbindung' }).getByText('Worker erreicht einen Delivery Controller nicht: CTX-W004.').waitFor();
  await page.locator('.verdacht').getByRole('link', { name: 'Befund ansehen' }).first().click();
  await page.getByRole('link', { name: 'Alle Verbindungen ansehen' }).click();
  await page.getByRole('row').filter({ hasText: 'FILES01' }).first().waitFor();
  await bild('demo-systeme');
  await page.getByRole('region', { name: 'Umgebung' }).getByRole('link', { name: /^Support-Ende/ }).click();
  await seite('Umgebung');
  await text(/5 Worker, 3 Server/);
  assert.match(await page.getByRole('region', { name: 'Support-Ende', exact: true }).getByRole('row').first().innerText(), /^Produkt\s+Systeme/);
  assert.match(await page.getByRole('region', { name: 'Support-Ende', exact: true }).getByRole('row').filter({ hasText: 'Windows Server 2016' }).innerText(), /2 \(CTX-W005 und PRINT01\)/);
  await bild('demo-umgebung');
  await schmal('demo-umgebung');
  await menue('Muster AG').click();
  await akte('Muster AG');
  await unter('Programme');
  await page.getByRole('link', { name: 'Befund zu Beispiel Browser ansehen' }).waitFor();
  await bild('demo-programme');
  await schmal('demo-programme');
  await menue('Muster AG').click();
  await akte('Muster AG');
  await reiter('Befunde');
  const tabelleDerAufgabe = page.getByRole('table', { name: 'Befunde der Aufgabe' }), oeffneAufgabe = async t => { await aufgabenliste.getByRole('link', { name: t }).click(); await page.getByRole('heading', { level: 2, name: t }).waitFor(); };
  await bild('demo-aufgaben');
  await schmal('demo-aufgaben');
  await menue('Test AG').click();
  await akte('Test AG');
  await reiter('Befunde');
  await oeffneAufgabe('Defender-Einstellungen anpassen');
  assert.match(await tabelleDerAufgabe.getByRole('row').filter({ hasText: 'Cloudschutz' }).first().innerText(), /^mittel\s+Cloudschutz\s+Technischer Name\s+aus.*\s+ein\s+nicht begonnen\s+ansehen$/);
  await tabelleDerAufgabe.getByText('Technischer Name').first().click();
  await tabelleDerAufgabe.getByText('MAPSReporting', { exact: true }).waitFor();
  await tabelleDerAufgabe.getByText(/^gelesen 0.*, Soll 1 oder 2 · Regel DEF-002$/).waitFor();
  await page.getByRole('region', { name: 'Aufgabe', exact: true }).getByRole('heading', { name: 'Nächste Schritte' }).waitFor();
  await bild('demo-aufgabe-worte');
  await schmal('demo-aufgabe-worte');
  // Ein Filter wirkt auch auf den Inhalt der Aufgabe
  const ungefiltert = page.url();
  await page.goto(`${URL}/#/akte/4/befunde?status=Abweichend&schwere=Tief&ansicht=aufgaben`);
  await page.getByRole('heading', { level: 2, name: 'FSLogix-Einstellungen anpassen' }).waitFor();
  await page.getByRole('region', { name: 'Aufgabe', exact: true }).getByText('2 von 4 Befunden').waitFor();
  assert.equal(await tabelleDerAufgabe.locator('tbody').getByRole('row').count(), 2);
  await page.goto(ungefiltert);
  await page.getByRole('link', { name: 'Filter zurücksetzen' }).waitFor({ state: 'detached' });
  await page.getByRole('heading', { level: 2, name: 'Defender-Einstellungen anpassen' }).waitFor();
  // «ansehen» führt zum Befund mit allen Knöpfen, der Umschalter zurück zur selben Aufgabe
  await tabelleDerAufgabe.getByRole('link', { name: /ansehen$/ }).first().click();
  await page.getByRole('button', { name: 'Bewusst akzeptieren' }).waitFor();
  await page.getByRole('table', { name: 'Vergleich der Systeme' }).getByText('aus', { exact: true }).first().waitFor();
  await page.getByRole('group', { name: 'Ansicht' }).getByRole('link', { name: 'Nach Aufgabe' }).click();
  await page.getByRole('heading', { level: 2, name: 'Defender-Einstellungen anpassen' }).waitFor();
  await page.goBack();
  await page.getByRole('button', { name: 'Bewusst akzeptieren' }).waitFor();
  // Akzeptiert zählt der Befund in keiner Aufgabe mehr
  const defenderbefunde = async () => (await uebersicht()).aufgaben.find(a => a.titel === 'Defender-Einstellungen anpassen').regelIds.length;
  const vorAkzeptieren = await defenderbefunde();
  await klick('Bewusst akzeptieren');
  await page.getByLabel('Begründung').fill('Erfunden.');
  await klick('Akzeptieren');
  await page.locator('#nachricht').getByRole('link').waitFor();
  assert.notEqual(await page.evaluate(() => document.activeElement.tagName), 'BODY', 'Nach dem Akzeptieren ist der Fokus noch auf der Seite');
  assert.equal(await defenderbefunde(), vorAkzeptieren - 1);
  await reiter('Befunde');
  await page.getByRole('group', { name: 'Ergebnis' }).getByRole('link', { name: 'Akzeptiert 1' }).click();
  await text('Bewusst akzeptiert: Erfunden.');
  assert.equal(await befunde().count(), 1);
  await reiter('Befunde');
  await aufgabenliste.waitFor(); // vorher steht noch die gefilterte Liste da, mit ihren Adressen
  await page.getByRole('group', { name: 'Ergebnis' }).getByRole('link', { name: /^Nicht prüfbar/ }).click();
  await gruende.first().waitFor();
  await bild('demo-gruende');
  await schmal('demo-gruende');
  await menue('Muster AG').click();
  await akte('Muster AG');
  await einzeln();
  await band.waitFor();
  await bild('demo-befunde');
  await befunde().filter({ hasText: 'Laufwerk oder heikler Ordner ist vom Virenschutz ausgenommen' }).click();
  await page.getByRole('heading', { level: 2, name: 'Laufwerk oder heikler Ordner ist vom Virenschutz ausgenommen' }).waitFor();
  const befundkarte = page.getByRole('region', { name: 'Befund' }), systemvergleich = befundkarte.getByRole('table', { name: 'Vergleich der Systeme' });
  assert.match(await befundkarte.innerText(), /Betroffen: 5 Worker.*, 1 Server \(FILES01\) von 8 geprüften Systemen/);
  // Herkunft: auf den Workern eine Richtlinie, auf dem Server von Hand
  await befundkarte.getByText('Nicht überall gleich').waitFor();
  await befundkarte.getByText('Ändern Sie «Muster Worker Basis». Windows hat sie auf 5 betroffenen Systemen angewendet.').waitFor();
  const wirkung = befundkarte.getByRole('table', { name: 'Gruppenrichtlinien' });
  assert.match(await wirkung.getByRole('row').nth(1).innerText(), /^Muster Worker Basis\s+CTX-W001 bis CTX-W005$/);
  assert.match(await wirkung.getByRole('row').nth(2).innerText(), /^Muster Worker Test\s+keinem betroffenen System$/);
  await page.waitForFunction(() => { const t = [...document.querySelectorAll('table')].find(t => t.innerText.includes('Wirkt auf')); t?.scrollIntoView({ block: 'center' }); return !!t; });
  await bild('demo-richtlinie');
  assert.match(await systemvergleich.getByRole('row').nth(1).innerText(), /^CTX-W001 bis CTX-W005\s+Worker\s+C:\\Temp\s+Richtlinie$/);
  assert.match(await systemvergleich.getByRole('row').nth(2).innerText(), /^FILES01\s+Server\s+C:\\Temp\s+lokal$/);
  assert.match(await systemvergleich.getByRole('row').nth(3).innerText(), /^DC01, PRINT01\s+Server\s+leer/, 'Abweichende Systeme stehen oben');
  // Zwei Orte: kein Weg vorgewählt. Beim Weg «Gruppenrichtlinie» steht, welche gelesen ist
  await befundkarte.getByText(/^Nicht vorgewählt: Der Wert kommt nicht auf allen Systemen vom selben Ort\./).waitFor();
  await befundkarte.getByRole('button', { name: 'Gruppenrichtlinie', exact: true }).click();
  await befundkarte.getByText('«Muster Worker Basis» anpassen. Windows hat sie auf CTX-W001 bis CTX-W005 angewendet.').waitFor();
  assert.equal(await befundkarte.getByRole('heading', { name: 'Nächste Schritte' }).count(), 0);
  for (const t of ['Anleitung', 'Warum wichtig']) await befundkarte.getByRole('heading', { level: 3, name: t }).waitFor();
  await befundkarte.getByText('(Get-MpPreference).ExclusionPath').waitFor();
  await text('Sortiert nach Schwere, Aufwand und Anzahl Systeme');
  // Eine eigene Massnahme bleibt neben der Anleitung sichtbar
  const eigene = async r => { const a = await r.fetch(), j = await a.json(); await r.fulfill({ response: a, json: { ...j, befunde: j.befunde.map(x => ({ ...x, massnahme: 'Erfundene eigene Massnahme.' })) } }); };
  await page.route(/\/akten\/\d+\/befunde$/, eigene);
  await page.reload();
  await befundkarte.getByText('Erfundene eigene Massnahme.').waitFor();
  await befundkarte.getByRole('heading', { name: 'Anleitung', exact: true }).waitFor(); // Sie bleibt daneben stehen
  await page.unroute(/\/akten\/\d+\/befunde$/, eigene);
  await page.reload();
  await befundkarte.getByText('Nicht überall gleich').waitFor();
  // Innerhalb derselben Schwere steht der kleinere Aufwand vorne
  const reihe = (await befunde().allInnerTexts()).map(t => [['hoch', 'mittel', 'tief'].findIndex(s => new RegExp(`\\b${s}\\b`).test(t.split('\n')[1] ?? '')), ['klein', 'mittel', 'gross'].indexOf(/Aufwand (\w+)/.exec(t)?.[1] ?? 'mittel')]);
  assert.deepEqual(reihe, [...reihe].sort((a, b) => a[0] - b[0] || a[1] - b[1]));
  const saetze = await page.evaluate(() => [...herkunftskasten({ regel: { bereich: 'defender', pruefung: { vergleich: 'Gleich' } },
    herkunft: { orte: ['Richtlinie', 'Mdm', 'Lokal', 'Standard', 'Offen'].map(art => ({ art, systeme: ['CTX-W001'], eintraege: [] })), gruppenrichtlinien: [], richtlinienGelesen: true } }).querySelectorAll('li')].map(z => z.textContent.trim()));
  assert.ok(saetze.length >= 5);
  assert.deepEqual(saetze.filter(t => !/^[A-ZÄÖÜ]/.test(t)), [], 'Sätze zur Herkunft beginnen gross');
  assert.match(await page.evaluate(() => ereigniskarte({ worker: 2, tageGewaehlt: 14, kuerzereWorker: 0, oben: [], ruhig: '', nichtPruefbar: 3, schwellen: { mindestensWorker: 3, mindestensAnzahl: 10 } }, 1).textContent), /3 Regeln zu Workern nicht prüfbar/);
  await bild('demo-befund-server');
  await schmal('demo-befund-server');
  // Der lange Name aus der Registry bricht um
  await page.getByLabel('Bereich').selectOption({ label: 'FSLogix' });
  await befunde().first().waitFor();
  await befundkarte.getByText('Technischer Name').click();
  await page.setViewportSize({ width: 400, height: 800 });
  assert.deepEqual(await page.evaluate(() => { const k = document.querySelector('.befund'); return [k.scrollWidth - k.clientWidth, Math.max(0, k.getBoundingClientRect().right - innerWidth)]; }), [0, 0], 'Befundkarte passt ins Fenster');
  await schmal('demo-befund-technisch');
  await page.getByLabel('Bereich').selectOption({ label: 'Active Directory' });
  await befunde().filter({ hasText: 'Dienstprinzipalnamen' }).click();
  const namen = befundkarte.getByRole('table', { name: 'Betroffene Konten' });
  await befundkarte.getByText('3 Konten betroffen').waitFor();
  assert.deepEqual(await namen.getByRole('row').evaluateAll(z => z.slice(1).map(r => r.cells[0].innerText.trim())), ['a.beispiel.adm', 'svc-backup-muster', 'svc-sql-muster']);
  assert.match(await namen.getByRole('row').nth(2).innerText(), /AD-005.*AD-006.*AD-011/s);
  assert.match(await befundkarte.getByRole('row', { name: 'Konten mit hohen Rechten und Dienstprinzipalnamen 3 0' }).innerText(), /3\s+0$/);
  await namen.getByRole('link', { name: /AD-006/ }).click();
  await page.getByRole('heading', { level: 2, name: 'Konten in den Operatoren-Gruppen' }).waitFor();
  await page.goBack();
  await befundkarte.getByText('3 Konten betroffen').waitFor();
  // Konten stehen im Befehl der Anleitung, mit Auswahl
  const entfernen = befundkarte.getByRole('listitem', { name: 'Den Namen vom alten Konto entfernen' });
  assert.match(await entfernen.getByLabel('Befehl', { exact: true }).innerText(), /^Set-ADUser -Identity 'a\.beispiel\.adm' -ServicePrincipalNames @\{Remove= <Dienstprinzipalname/);
  await entfernen.getByRole('combobox').selectOption('svc-sql-muster');
  await entfernen.getByLabel(/^Dienstprinzipalname/).fill('MSSQLSvc/muster:1433');
  assert.equal(await entfernen.getByLabel('Befehl', { exact: true }).innerText(), "Set-ADUser -Identity 'svc-sql-muster' -ServicePrincipalNames @{Remove= 'MSSQLSvc/muster:1433' }");
  await bild('demo-befund-konten');
  await schmal('demo-befund-konten');
  await befunde().filter({ hasText: 'ohne Anmeldung seit 90 Tagen' }).click();
  assert.equal(await namen.getByText('test-01', { exact: true }).isVisible(), false, 'Lange Liste ist eingeklappt');
  await befundkarte.getByText('14 weitere anzeigen').click();
  await namen.getByText('test-01', { exact: true }).waitFor();
  await page.getByLabel('Bereich').selectOption({ label: 'Entra ID' });
  await befunde().filter({ hasText: 'Anmeldung mit Gerätecode' }).click();
  await befundkarte.getByRole('row').filter({ hasText: 'Ausnahmen' }).waitFor();
  assert.match(await befundkarte.getByRole('row').nth(1).innerText(), /^Anmeldung mit Gerätecode gesperrt\s+Nein\s+Ja$/);
  assert.match(await befundkarte.getByRole('row').filter({ hasText: 'Ausnahmen' }).innerText(), /Richtlinie «Gerätecode sperren»: nur Berichtsmodus$/);
  await bild('demo-befund-entra');
  await schmal('demo-befund-entra');
  await befunde().filter({ hasText: 'Fünf oder mehr globale Administratoren' }).click();
  await namen.getByText('notfall1@muster.example', { exact: true }).waitFor();
  await menue('Muster AG').click();
  await akte('Muster AG');
  await unter('Ereignisse');
  await text('2 Worker reichen weniger weit zurück');
  await text('Ab 3 Workern oder 10-mal, Erfahrungswert fleXunite. Schwere Ereignisse schon ab dem ersten Mal.');
  await text('KI-Vermutung, nicht geprüft');
  assert.equal(await page.getByRole('button', { name: 'KI-Hinweis holen' }).count(), 0);
  assert.match(await page.getByRole('row').filter({ hasText: 'OUTLOOK.EXE' }).innerText(), /auffällig in Verbindung mit beispiel-addin\.dll\s+23\s+4/);
  const server = page.getByRole('region', { name: 'Ereignisse von Servern' });
  await server.getByText('3 Server · 14 Tage gewählt').waitFor();
  await server.getByText('Ab 10-mal auf demselben Server oder auf 3 Servern, Erfahrungswert fleXunite. Schwere Ereignisse schon ab dem ersten Mal.').waitFor();
  assert.match(await server.getByRole('row').filter({ hasText: 'Unerwarteter Neustart auf Servern' }).innerText(), /4\s+2$/);
  assert.match(await server.getByRole('table', { name: 'Server ohne geprüfte Regel' }).innerText(), /Microsoft-Windows-PrintService\s+372\s+Fehler\s+6\s+1/);
  // Muster in den Zeitpunkten: beobachtet, nicht bewiesen
  assert.match(await page.getByRole('row').filter({ hasText: 'Beispieldienst Scan' }).innerText(), /Meist kurz nach der Aktualisierung der Richtlinien, alle rund 100 Minuten\s+60\s+3$/);
  assert.match(await page.getByRole('row').filter({ hasText: 'Einstellung aus einer Gruppenrichtlinie' }).innerText(), /Laufwerke \(Drive Maps\)[\s\S]*Jeder betroffene Benutzer genau einmal je Worker, vermutlich bei der Anmeldung\s+38\s+4$/);
  assert.match(await page.getByRole('row').filter({ hasText: 'DistributedCOM' }).innerText(), /Alle rund 100 Minuten, auf allen Workern ähnlich oft, vermutlich im Abbild oder in einer Richtlinie/);
  assert.equal(await page.getByText('Muster in den Zeitpunkten: Erfahrungswert fleXunite.').count(), 2);
  await bild('demo-ereignisse');
  await schmal('demo-ereignisse');
  await page.getByRole('link', { name: 'Outlook hat ein Add-in abgeschaltet' }).click();
  await seite('Befunde');
  await page.getByRole('heading', { level: 2, name: 'Outlook hat ein Add-in abgeschaltet' }).waitFor();
  await befundkarte.getByRole('heading', { level: 3, name: 'Beispiel.Addin' }).waitFor();
  await befundkarte.getByText('6-mal auf 3 von 5 Workern · zuletzt 24.12.2026, 13:03 · erstmals 17.12.2026, 14:22').waitFor();
  await bild('demo-ereignisbefund');
  await schmal('demo-ereignisbefund');

  // Outlook: Was die Abstürze eingrenzt, als Hinweis und nie als Beweis
  await befunde().filter({ hasText: 'Outlook stürzt ab' }).click();
  await page.getByRole('heading', { level: 2, name: 'Outlook stürzt ab' }).waitFor();
  // Die Demo zeigt ein Beispiel einer KI-Analyse. Übertragen lässt sich nichts.
  const analyse = befundkarte.getByRole('region', { name: 'KI-Analyse' });
  await analyse.getByText('Erfundenes Beispiel').first().waitFor();
  await analyse.getByText('Was, wenn die Abstürze ohne das Add-in weitergehen?').waitFor();
  assert.deepEqual([await analyse.getByRole('button', { name: 'Neu analysieren' }).count(), await analyse.getByLabel('Nachfragen').count()], [0, 0]);
  await bild('demo-ki-analyse');
  await befundkarte.getByText('Auswertung der App').click();
  await befundkarte.locator('.verdacht').getByText('Wahrscheinlich beteiligt, nicht bewiesen').waitFor();
  await befundkarte.locator('.verdacht').getByText('Add-in «Beispiel Archiv»').waitFor();
  await befundkarte.getByText('26-mal auf 4 von 5 Workern · zuletzt 26.12.2026, 08:51 · erstmals 15.12.2026, 10:12').waitFor();
  await befundkarte.getByText('3 von 26 Abstürzen nennen ntdll.dll.').waitFor();
  assert.equal(await befundkarte.locator('.hinweise li.offen').filter({ hasText: 'Ein Unterschied: Windows' }).count(), 1, 'Eine andere Erklärung stützt den Verdacht nicht');
  const vergleich = befundkarte.getByRole('table', { name: 'Vergleich der Worker' });
  assert.equal(await vergleich.locator('tbody tr').count(), 5);
  assert.match(await vergleich.getByRole('row').filter({ hasText: 'CTX-W005' }).innerText(), /^CTX-W005\s+0\s+3\.0\.4\s/);
  await befundkarte.getByText('8 weitere anzeigen').first().click();
  await bild('demo-befund-outlook');
  for (const breite of [560, 960]) {
    await page.setViewportSize({ width: breite, height: 800 });
    assert.deepEqual(await page.evaluate(() => [document.scrollingElement, document.getElementById('inhalt'), document.querySelector('.befund')].map(e => e.scrollWidth - e.clientWidth)), [0, 0, 0], `Befund bei Breite ${breite}`);
  }
  await schmal('demo-befund-outlook');

  // Der Reiter «KI» zeigt in der Demo alles, sendet aber nichts
  const adresseBefund = page.url();
  await reiter('KI');
  await text('Im Demo-Modus sind Anfragen an die KI gesperrt. Die gezeigten Antworten sind erfunden.');
  const kiBefunde = page.getByRole('region', { name: 'Befunde analysieren' });
  assert.equal(await kiBefunde.getByRole('link', { name: 'Ansehen' }).count(), 1);
  assert.equal(await kiBefunde.getByRole('listitem').count(), 4);
  const alleKi = kiBefunde.getByRole('button', { name: /^Alle \d+ Befunde anzeigen$/ }), anzahlKi = Number(/\d+/.exec(await alleKi.innerText())[0]);
  await alleKi.click();
  assert.equal(await kiBefunde.getByRole('listitem').count(), anzahlKi);
  assert.deepEqual([await page.getByRole('link', { name: 'Analysieren' }).count(), await page.getByRole('button', { name: /^(Erklären|Zustimmung)/ }).count()], [0, 0]);
  await bild('demo-ki');
  await schmal('demo-ki');
  await page.goto(adresseBefund);
  await page.getByRole('heading', { level: 2, name: 'Outlook stürzt ab' }).waitFor();

  // Übrige Ereignisse: Ursache aus dem Code, gemeinsame Ursache und genaue Schritte
  const zeige = async (name, datei) => {
    await befunde().filter({ has: page.getByText(name, { exact: true }) }).click();
    await page.getByRole('heading', { level: 2, name, exact: true }).waitFor();
    await bild(datei);
    for (const breite of [560, 960]) {
      await page.setViewportSize({ width: breite, height: 800 });
      assert.deepEqual(await page.evaluate(() => [document.scrollingElement, document.getElementById('inhalt'), document.querySelector('.befund')].map(e => e.scrollWidth - e.clientWidth)), [0, 0, 0], `${name} bei Breite ${breite}`);
    }
    await schmal(datei);
  };
  await zeige('Unerwarteter Neustart', 'demo-befund-neustart');
  await befundkarte.getByText('4-mal auf 2 von 5 Workern · zuletzt 23.12.2026, 14:05 · erstmals 17.12.2026, 09:40').waitFor();
  await befundkarte.locator('.verdacht').getByText('Wahrscheinlich beteiligt, nicht bewiesen').waitFor();
  await befundkarte.getByText('Bluescreen bei 2 von 4 Neustarts').waitFor();
  await befundkarte.getByText(/^CTX-W004: 2-mal Bluescreen 0x0000009F\. DRIVER_POWER_STATE_FAILURE\./).waitFor();
  const neustarts = befundkarte.getByRole('table', { name: 'Zeitpunkte' });
  assert.equal(await neustarts.locator('tbody tr').count(), 4);
  assert.match(await neustarts.getByRole('row').filter({ hasText: 'Einschaltknopf' }).innerText(), /^CTX-W001\s+22\.12\.2026, 07:31\s+Einschaltknopf\s+Virtueller Speicher wird knapp$/);
  assert.equal(await neustarts.getByRole('link').count(), 0, 'Ein Befund unter der Schwelle ist kein Ziel');
  await befundkarte.getByRole('link', { name: 'Befund «Bluescreen» öffnen' }).click();
  await page.getByRole('heading', { level: 2, name: 'Bluescreen', exact: true }).waitFor();

  // Gewöhnliche Server haben eigene Befunde. Kein Text spricht dort von Workern, Images oder Wartungsmodus.
  await zeige('Unerwarteter Neustart auf Servern', 'demo-befund-neustart-server');
  await befundkarte.getByText('4-mal auf 2 von 3 Servern · zuletzt 23.12.2026, 14:05 · erstmals 17.12.2026, 09:40').waitFor();
  await befundkarte.getByText(/^FILES01: 2-mal Bluescreen 0x0000009F\. DRIVER_POWER_STATE_FAILURE\./).waitFor();
  assert.match(await befundkarte.getByRole('table', { name: 'Zeitpunkte' }).getByRole('row').filter({ hasText: 'Einschaltknopf' }).innerText(), /^PRINT01\s+22\.12\.2026, 07:31\s+Einschaltknopf\s+Virtueller Speicher auf Servern wird knapp$/);
  await befundkarte.getByText('Im Hypervisor nachsehen, wer den Server zu diesem Zeitpunkt ausgeschaltet hat.').waitFor();
  assert.doesNotMatch(await befundkarte.innerText(), /Worker|Image|Wartungsmodus|Citrix/);
  await befundkarte.getByRole('link', { name: 'Befund «Bluescreen auf Servern» öffnen' }).click();
  await page.getByRole('heading', { level: 2, name: 'Bluescreen auf Servern' }).waitFor();
  assert.doesNotMatch(await befundkarte.innerText(), /Worker|Image|Wartungsmodus|Citrix/);

  // Absicherung: nur der Domänencontroller, Worker und Mitgliedserver betrifft die Regel nicht
  await zeige('Domänencontroller verlangt keine LDAP-Signatur', 'demo-befund-ldap');
  assert.match(await befundkarte.innerText(), /DC01/);
  assert.doesNotMatch(await befundkarte.innerText(), /FILES01|CTX-W/);
  await zeige('Windows-Firewall ist ausgeschaltet', 'demo-befund-firewall');
  await befundkarte.getByText('Domäne', { exact: true }).first().waitFor();

  await zeige('Dienst startet nicht', 'demo-befund-dienst');
  await befundkarte.getByText('Anmeldung des Dienstkontos fehlgeschlagen', { exact: true }).waitFor();
  await befundkarte.getByText('Der Dienst meldet sich beim Start zu spät', { exact: true }).waitFor();
  await befundkarte.getByText('Fehler 1069 bei allen 8 Meldungen, auf 3 Workern.').waitFor();
  assert.equal(await befundkarte.getByText('Immer innert 5 Minuten nach einem Start des Workers').count(), 2);
  await befundkarte.getByText('Auf einem Worker in services.msc').waitFor();
  await befundkarte.getByRole('heading', { name: 'Bekannte Ursache' }).waitFor();
  assert.equal(await befundkarte.getByRole('heading', { name: 'Nächste Schritte' }).count(), 0); // Sie stehen in der Anleitung

  await zeige('Dienst unerwartet beendet', 'demo-befund-muster');
  await befundkarte.locator('.verdacht').getByText('Wahrscheinlich beteiligt, nicht bewiesen').waitFor();
  await befundkarte.getByText('Aktualisierung der Gruppenrichtlinien', { exact: true }).waitFor();
  await befundkarte.getByText('Muster: alle rund 100 Minuten.').waitFor();
  await befundkarte.getByText('57 von 60 Meldungen kamen innert 2 Minuten nach einer Aktualisierung (Erfahrungswert fleXunite).').waitFor();
  await befundkarte.getByRole('heading', { level: 3, name: '25.12.2026, 21:00 bis 26.12.2026, 09:00' }).waitFor();
  assert.equal(await befundkarte.locator('.strahl svg').count(), 3);
  assert.ok(await befundkarte.locator('.strahl svg').first().locator('circle').count() >= 6);
  await befundkarte.getByText('Als Tabelle anzeigen').click();
  assert.match(await befundkarte.getByRole('table', { name: 'Zeitpunkte im Vergleich' }).getByRole('row').filter({ hasText: 'CTX-W001' }).innerText(), /26\.12\.\s08:44[\s\S]*26\.12\.\s08:45/);
  await befundkarte.getByText('welche Richtlinie den Dienst «Beispieldienst Scan» einstellt').waitFor();
  assert.equal(await befundkarte.getByRole('heading', { name: 'Nächste Schritte' }).count(), 1);
  assert.equal(await befundkarte.getByRole('link', { name: /group-policy-processing/ }).count(), 1);

  await zeige('Einstellung aus einer Gruppenrichtlinie nicht übernommen', 'demo-befund-einstellung');
  await befundkarte.getByRole('heading', { level: 3, name: 'Laufwerke (Drive Maps)' }).waitFor();
  await befundkarte.getByText('Zugriff verweigert', { exact: true }).waitFor();
  await befundkarte.getByText('Richtlinie: Muster Laufwerke, 38-mal auf 4 Workern.').waitFor();
  await befundkarte.getByText('Muster: jeder betroffene Benutzer genau einmal je Worker, vermutlich bei der Anmeldung (Erfahrungswert fleXunite).').waitFor();
  await befundkarte.getByText('Namen von Benutzern, Laufwerken und Pfaden liest der Sammler absichtlich nicht.').waitFor();

  await zeige('VDA kann sich bei keinem Delivery Controller registrieren', 'demo-befund-vda');
  await befundkarte.getByText('Bei 8 von 9 Meldungen kam das bis 10 Minuten davor auf demselben Worker vor.').waitFor();
  await befundkarte.getByText('CTX-W002 und CTX-W003: keine der beiden Meldungen.').waitFor();
  const ablauf = befundkarte.getByRole('table', { name: 'Ablauf' });
  assert.match(await ablauf.innerText(), /03:10\s+Worker gestartet[\s\S]*Kein Netz zum Domänencontroller \(NETLOGON 5719\)[\s\S]*03:13\s+VDA kann sich/);
  await befundkarte.getByText('Danach neu lesen. Verschwinden beide Befunde, war es dieselbe Ursache.').waitFor();
  await befundkarte.getByRole('link', { name: 'Befund «Kein Netz zum Domänencontroller» öffnen' }).first().click();
  await page.getByRole('heading', { level: 2, name: 'Kein Netz zum Domänencontroller' }).waitFor();

  await zeige('Schadsoftware erkannt', 'demo-befund-schadsoftware');
  await befundkarte.getByText('1 von 2 Funden ist nicht bereinigt').waitFor();
  await befundkarte.getByText(/^Trojan:Win32\/Beispiel\.A auf CTX-W002: Entfernen fehlgeschlagen, Code 0x80508022\. Laut Microsoft/).waitFor();
  const funde = befundkarte.getByRole('table', { name: 'Funde' });
  assert.match(await funde.getByRole('row').nth(1).innerText(), /^Trojan:Win32\/Beispiel\.A\s+schwerwiegend\s+CTX-W002\s+23\.12\.2026, 10:18\s+nicht bereinigt$/);
  assert.match(await funde.getByRole('row').nth(2).innerText(), /CTX-W001 und CTX-W002\s+21\.12\.2026, 16:40\s+✓ in Quarantäne$/);
  await befunde().filter({ hasText: 'Outlook stürzt ab' }).click();
  await page.getByRole('heading', { level: 2, name: 'Outlook stürzt ab' }).waitFor();

  // Zustand der Systeme: vom Absturz zum vollen Laufwerk und zurück
  const auffaellig = befundkarte.locator('.verdacht').filter({ hasText: 'Auffällig an CTX-W003 beim Lesen' });
  if (!await auffaellig.isVisible()) await befundkarte.getByText('Auswertung der App').click();
  await auffaellig.getByText('Laufwerk C hatte nur noch 2 % frei.').waitFor();
  await auffaellig.getByText('Die Auslagerungsdatei war seit dem letzten Start bis 96 % belegt.').waitFor();
  await auffaellig.getByText('Auf dem einzigen Worker ohne diesen Absturz ist beides unauffällig. Gelesen am 26.12.2026 um 09:02, ein Moment und kein Verlauf. Wie es im Moment des Absturzes war, ist nicht bekannt.').waitFor();
  await auffaellig.scrollIntoViewIfNeeded();
  await bild('demo-zustandshinweis');
  await auffaellig.getByRole('link', { name: 'Befund ansehen' }).first().click();
  await page.getByRole('heading', { level: 2, name: 'Laufwerk C ist fast voll' }).waitFor();
  await befundkarte.getByText('Gelesen zwischen 26.12.2026 um 09:02 und 26.12.2026 um 09:31, je System ein Moment und kein Verlauf.').waitFor();
  const platz = befundkarte.getByRole('table', { name: 'Zustand der Systeme' });
  assert.match(await platz.getByRole('row').nth(1).innerText(), /^CTX-W003\s+Worker\s+2 %, 3,8 von 127 GB\s+mindestens 10 %$/);
  const breitenpruefung = async datei => {
    await bild(datei);
    for (const breite of [560, 960]) {
      await page.setViewportSize({ width: breite, height: 800 });
      assert.deepEqual(await page.evaluate(() => [document.scrollingElement, document.getElementById('inhalt'), document.querySelector('.befund')].map(e => e.scrollWidth - e.clientWidth)), [0, 0, 0], `${datei} bei Breite ${breite}`);
    }
    await schmal(datei);
  };
  await breitenpruefung('demo-befund-laufwerk');
  await befunde().filter({ hasText: 'Uhrzeit weicht ab' }).click();
  await page.getByRole('heading', { level: 2, name: 'Uhrzeit weicht ab' }).waitFor();
  await befundkarte.getByText('geht 73 Sekunden nach').waitFor();
  await breitenpruefung('demo-befund-uhr');
  await befunde().filter({ hasText: 'Neustart steht aus' }).click();
  await page.getByRole('heading', { level: 2, name: 'Neustart steht aus' }).waitFor();
  await breitenpruefung('demo-befund-neustart-steht-aus');
  await befunde().filter({ hasText: 'Laufwerk C ist fast voll' }).click();
  await befundkarte.getByRole('link', { name: 'Outlook stürzt ab' }).click();
  await page.getByRole('heading', { level: 2, name: 'Outlook stürzt ab' }).waitFor();

  // Nachgestellte Antworten: was die Demo nicht enthält
  await page.route('**/ki-analysen/*', async r => r.fulfill({ json: { ...await (await r.fetch()).json(), analyse: null } })); // Sie klappte die Auswertung zu
  const nachgestellt = async (aendern, status) => {
    await page.route('**/befunde', async r => {
      const j = await (await r.fetch()).json(), x = j.befunde.find(b => b.regel.id === 'DEMO-EVT-001');
      j.befunde = [Object.assign(x, aendern(x))];
      await r.fulfill({ json: j });
    });
    await page.goto('about:blank');
    await page.goto(`${URL}/#/akte/${akteId}/befunde?status=${status}&ansicht=einzeln`);
    await seite('Befunde');
    await befundkarte.getByRole('heading', { level: 2 }).waitFor();
    await page.unroute('**/befunde');
  };
  const akteId = page.url().match(/akte\/(\d+)/)[1];
  const system = (name, tage, seitStart = false) => ({ system: name, aeltesterEintrag: '2026-12-25T02:14:00', letzterStart: '2026-12-25T02:10:00', tageGelesen: tage, tageGewaehlt: 14, seitStart });
  const treffer = (name, weiter = {}) => ({ system: name, programm: '', modul: '', code: '0x000000AB', anzahl: 3, benutzer: 0, erstes: '2026-12-14T08:15:00', letztes: '2026-12-21T11:30:00',
    zeitpunkte: ['2026-12-21T11:30:00', '2026-12-18T16:54:00', '2026-12-14T08:15:00'], programmVersion: '', modulVersion: '', ursache: null, ...weiter });
  await nachgestellt(() => ({ titel: 'Bluescreen', codeart: 'bluescreen', eingrenzung: null, auffaellig: [{ programm: '', modul: '', code: '0x000000AB', anzahl: 6, worker: 2 }],
    vorkommen: [treffer('CTX-W001'), treffer('CTX-W002', { code: '0x0000009F', ursache: { code: '0x9F', name: 'DRIVER_POWER_STATE_FAILURE', text: 'Erfundener Text.', quelle: 'https://learn.microsoft.com/de-de/', geprueftAm: '2026-12-20' } })] }), 'Abweichend');
  await befundkarte.getByText('Zu diesem Code ist keine Ursache hinterlegt.').waitFor();
  await befundkarte.getByText('DRIVER_POWER_STATE_FAILURE.').waitFor();
  await befundkarte.getByText('Alle Zeitpunkte: 21.12. 11:30 · 18.12. 16:54 · 14.12. 08:15').first().waitFor();
  await bild('befund-bluescreen');
  await schmal('befund-bluescreen');

  // Namen aus dem ZIP bleiben Text, auch beim Zustand
  const wieHtml = '<img src=z onerror=alert(9)>';
  await nachgestellt(x => ({ titel: 'Ein weiteres Laufwerk ist fast voll', codeart: null, status: 'Abweichend', sollWorte: 'mindestens 10 %', name: 'Freier Platz', zustandsbezug: null, zustandBei: [{ regelId: 'SYS-X', titel: wieHtml }],
    regel: { ...x.regel, bereich: 'zustand', ereignis: null, erfahrungswert: true, schritte: ['Erfundener Schritt.'], pruefung: { pfade: ['zustand/Andere/FreiProzent'], vergleich: 'Mindestens', sollwerte: ['10'] } },
    einzeln: [{ system: wieHtml, status: 'Abweichend', gelesen: '4', gelesenWorte: '4 %', grund: '' }, { system: 'CTX-W002', status: 'NichtPruefbar', gelesen: '', gelesenWorte: '', grund: `Laufwerk ${wieHtml} gesperrt` }],
    zustand: { von: '2026-12-26T09:00:00', bis: '2026-12-26T09:00:00', uhren: [], laufwerke: [{ system: wieHtml, laufwerk: wieHtml, groesseMB: 102400, freiMB: 4100, freiProzent: 4 }] } }), 'Abweichend');
  assert.equal(await befundkarte.getByText(wieHtml).count(), 4, 'System, Laufwerk, Grund und Verweis stehen als Text da');
  assert.equal(await befundkarte.locator('img').count(), 0);
  await breitenpruefung('befund-weiteres-laufwerk');

  const ruhig = { titel: 'Bluescreen', codeart: 'bluescreen', eingrenzung: null, auffaellig: [], vorkommen: null, gelesen: 'kein Ereignis', betroffen: 0 };
  await nachgestellt(x => ({ ...ruhig, status: 'Erfuellt', grund: '', einzeln: [{ system: 'CTX-W001', status: 'Erfuellt', gelesen: 'kein Ereignis', grund: '' }], lesestand: { protokolle: ['System'], systeme: [system('CTX-W001', 14)] } }), 'Erfuellt');
  assert.equal(await page.locator('.schwere.hoch').count(), 0, 'Was nicht auftrat, ist nicht rot');
  assert.equal(await befundkarte.getByText('nicht aufgetreten').count(), 2);
  await liste.getByText('nicht aufgetreten').waitFor();
  await befundkarte.getByText('hoch, falls es auftritt').waitFor();
  await bild('befund-nicht-aufgetreten');

  await nachgestellt(x => ({ ...ruhig, status: 'Erfuellt', grund: '', gelesen: '3-mal auf 1 Worker, unter der Schwelle', vorkommen: [treffer('CTX-W001')], einzeln: [{ system: 'CTX-W001', status: 'Erfuellt', gelesen: '3-mal', grund: '' }], lesestand: { protokolle: ['System'], systeme: [system('CTX-W001', 14)] } }), 'Erfuellt');
  await liste.getByText('unter der Schwelle').waitFor();
  await befundkarte.getByText('21.12.2026, 11:30').waitFor();

  const kurz = 'zu wenig gelesen: Protokolle nur seit dem letzten Neustart, zusammen 1 statt 7 Tage';
  await nachgestellt(x => ({ ...ruhig, status: 'NichtPruefbar', grund: '2 Systeme nicht prüfbar', einzeln: [{ system: 'CTX-W001', status: 'NichtPruefbar', gelesen: '', grund: kurz }, { system: 'MGMT-01', status: 'Erfuellt', gelesen: 'kein Ereignis', grund: '' },
    { system: 'CTX-W002', status: 'NichtPruefbar', gelesen: '', grund: 'Kein Zugriff' }], lesestand: { protokolle: ['System'], systeme: [system('CTX-W001', 1.2, true), system('MGMT-01', 14)] } }), 'NichtPruefbar');
  await liste.getByText('zu wenig gelesen').waitFor();
  await befundkarte.getByText('Nichts gefunden, aber 2 Systeme lassen keine Aussage zu.').waitFor();
  assert.match(await befundkarte.getByRole('row').filter({ hasText: 'CTX-W002' }).innerText(), /Kein Zugriff/);
  await befundkarte.getByText(/beginnen mit jedem Neustart neu/).waitFor();
  assert.match(await befundkarte.getByRole('link', { name: /move-event-viewer-log-files/ }).getAttribute('href'), /^https:\/\/learn\.microsoft\.com\//);
  await bild('befund-zu-wenig-gelesen');
  await schmal('befund-zu-wenig-gelesen');

  // Ein älterer Sammler hat nur gezählt. Ein Name mit HTML bleibt Text, ein unbekannter Code heisst «offen».
  const ohneBild = { ausloeser: [], vorfaelle: [], funde: [], einzelheitenFehlen: true, bluescreen: null, verweise: {} };
  const dienst = { titel: 'Dienst startet nicht', codeart: 'dienst', eingrenzung: null, auffaellig: [{ programm: 'Beispieldienst', modul: '', code: '', anzahl: 6, worker: 2 }] };
  await nachgestellt(() => ({ ...dienst, zusammenhang: ohneBild, vorkommen: [treffer('CTX-W001', { programm: 'Beispieldienst', code: '' })] }), 'Abweichend');
  await befundkarte.getByText(/^Einzelheiten fehlen\..*Mit Sammler 1\.9 oder neuer neu lesen\.$/).waitFor();
  await nachgestellt(() => ({ ...dienst, zusammenhang: null, vorkommen: [treffer('CTX-W001', { programm: 'Beispieldienst', code: '4711', name: '<img src=n onerror=alert(7)>', grund: '', nachStart: 0 })] }), 'Abweichend');
  await befundkarte.getByText('Ursache offen').waitFor();
  await befundkarte.getByText('<img src=n onerror=alert(7)>').waitFor();
  assert.equal(await befundkarte.locator('img').count(), 0);
  await nachgestellt(() => ({ ...dienst, codeart: null, zusammenhang: { ...ohneBild, einzelheitenFehlen: false, funde: [
    { name: 'PUA:Win32/Beispiel', einstufung: '', worker: ['CTX-W001'], zuletzt: null, bereinigt: false, aktion: 'Quarantäne', gescheitert: false, code: '', ursache: null },
    { name: 'PUA:Win32/Muster', einstufung: 'niedrig', worker: ['CTX-W001'], zuletzt: null, bereinigt: false, aktion: 'Zulassen', gescheitert: false, code: '', ursache: null }] }, vorkommen: [treffer('CTX-W001')] }), 'Abweichend');
  await befundkarte.getByText('2 von 2 Funden sind nicht bereinigt').waitFor();
  await befundkarte.getByText('PUA:Win32/Beispiel auf CTX-W001: nach «Quarantäne» erneut gefunden.').waitFor();
  await befundkarte.getByText('PUA:Win32/Muster auf CTX-W001: zugelassen.').waitFor();

  await nachgestellt(() => ({ titel: 'Unerwarteter Neustart', codeart: 'neustart', eingrenzung: null, auffaellig: [{ programm: '', modul: '', code: '', anzahl: 3, worker: 1 }], vorkommen: [treffer('CTX-W001', { code: '' })],
    zusammenhang: { ...ohneBild, vorfaelle: [{ system: 'CTX-W001', zeit: '2026-12-21T11:30:00', grund: 'nicht gelesen', code: '', davor: [], ursache: null, stoppcode: null }] } }), 'Abweichend');
  await befundkarte.getByText(/Der ältere Sammler hat die Art des Neustarts nicht gelesen\./).waitFor();
  assert.equal(await befundkarte.getByText('Laut Microsoft').count(), 0);

  // Ein Worker mit wenigen Abstürzen kann trotzdem «nicht prüfbar» sein
  await nachgestellt(() => ({ geprueft: 3 }), 'Abweichend');
  await befundkarte.getByText(/^26-mal auf 4 von 4 Workern/).waitFor();

  // Bewertungen von früher kennen keine Zeitpunkte
  await nachgestellt(() => ({ vorkommen: null, eingrenzung: null }), 'Abweichend');
  assert.match(await befundkarte.getByRole('row').filter({ hasText: 'OUTLOOK.EXE' }).innerText(), /beispiel-addin\.dll[\s\S]*Code 0xC0000005\s+23\s+4$/);
  await menue('Muster AG').click();
  await akte('Muster AG');
  await einzeln();
  await liste.getByText('Vorschlag fürs Gespräch').first().waitFor();
  assert.equal(await liste.getByText('Vorschlag fürs Gespräch').count(), 3);
  await page.getByRole('link', { name: 'Vorschlag ansehen' }).click();
  await klick('Vorschlag übernehmen');
  await page.getByRole('button', { name: /entfernen$/ }).first().click();
  await text('1 Befund noch nicht ausgewählt');
  assert.ok(await page.getByRole('button', { name: 'Akte abschliessen' }).isDisabled());
  await einzeln();
  await liste.getByText('Gespräch 1 ✓').waitFor();
  // «Zurück» führt an dieselbe Stelle der Liste
  const roll = () => page.evaluate(() => document.querySelector('.liste').scrollTop);
  await page.evaluate(() => { document.querySelector('.liste').scrollTop = 900; });
  await reiter('Bericht');
  await page.goBack();
  await befunde().first().waitFor();
  assert.ok(Math.abs(await roll() - 900) < 5, 'Die Liste steht nach «Zurück» wieder am gleichen Ort');
  await liste.getByRole('link').filter({ hasNotText: 'Gespräch' }).first().click();
  await klick('Fürs Gespräch wählen');
  await page.getByRole('button', { name: 'Gespräch 3 ✓' }).waitFor();
  // Umbenennen
  await reiter('Verwalten');
  await page.getByRole('textbox', { name: 'Name des Kunden' }).fill('Muster AG');
  await klick('Umbenennen');
  await text('Der Name ist unverändert.');
  for (const name of ['Muster Neu AG', 'Muster AG']) {
    await page.getByRole('textbox', { name: 'Name des Kunden' }).fill(name);
    await klick('Umbenennen');
    await menue(name).waitFor();
    await page.locator('#nachricht').getByText(/^Umbenannt\./).waitFor();
  }
  await menue('Muster AG').click();
  await akte('Muster AG');
  await reiter('Verwalten');
  await page.getByText('FILES01 und PRINT01').waitFor();
  await page.getByRole('region', { name: 'Akte weitergeben' }).getByText('Im Demo-Modus gesperrt.').waitFor();
  assert.equal(await page.getByRole('button', { name: 'Datei erstellen' }).count(), 0);
  await menue('ZIP importieren').click();
  await page.getByRole('region', { name: 'Akte einer anderen Person einlesen' }).getByText('Im Demo-Modus gesperrt.').waitFor();
  assert.equal(await page.getByRole('button', { name: 'Einlesen' }).count(), 0);
  await menue('Muster AG').click();
  await akte('Muster AG');
  await reiter('Bericht');
  const demoPraes = await praesentiere();
  await demoPraes.getByText('Alle Namen, Firmen und Zahlen sind erfunden.').waitFor();
  assert.equal(await demoPraes.locator('#band').evaluate(e => getComputedStyle(e).backgroundColor), 'rgb(255, 255, 255)');
  assert.equal(await demoPraes.getByText('Beispiel Archiv').count(), 0, 'Ein Verdacht gehört nicht vor den Kunden');
  await praesBreiten(demoPraes, 'praesentation-demo');
  // Abgeschlossene stehen nur noch auf der Übersicht
  assert.equal(await menue('Demo GmbH').count(), 0);
  await menue('Übersicht').click();
  await karte('Demo GmbH').getByRole('link', { name: 'Akte öffnen' }).click();
  await akte('Demo GmbH');
  await reiter('Verwalten');
  for (const n of ['Neu bewerten', 'Import entfernen', 'Umbenennen']) assert.equal(await page.getByRole('button', { name: n }).count(), 0, 'Abgeschlossene Akte ist gesperrt');
  await menue('Einstellungen').click();
  await titel('Einstellungen');
  await band.waitFor();
  await text('Im Demo-Modus sind Updates gesperrt.');
  assert.equal(await page.getByRole('button', { name: 'Nach Updates suchen' }).count(), 0);
  // Die alte Seite darf nicht mehr zeichnen: Ihre Anfragen gälten dem alten Bestand, und sie würde ein zweites Mal neu laden
  const alteAnfragen = [], merke = a => { if (a.status() === 409) alteAnfragen.push(a.url()); };
  page.on('response', merke);
  for (let i = 0; i < 3; i++) {
    await menue('Einstellungen').click();
    await titel('Einstellungen');
    await klick('Demo-Daten zurücksetzen');
    await klick('Zurücksetzen');
    await titel('Wo stehen die Kunden?');
  }
  page.off('response', merke);
  assert.deepEqual(alteAnfragen, []);
  await inSpalte('In Bewertung', 'Muster AG');
  // Ein zweites Fenster bleibt auf einer erfundenen Akte stehen
  const altes = await page.context().newPage();
  await altes.goto(`${URL}/#/akte/1/verwalten`);
  await altes.getByRole('button', { name: 'Kunde löschen' }).click();
  await page.getByRole('link', { name: 'Demo-Modus beenden' }).click();
  await page.getByText('Alles, was in der Demo erfasst wurde, wird gelöscht.').waitFor();
  await bild('demo-beenden');
  // Nach dem Abbrechen fragt derselbe Link wieder
  await klick('Abbrechen');
  assert.notEqual(await page.evaluate(() => document.activeElement.tagName), 'BODY');
  await page.getByRole('link', { name: 'Demo-Modus beenden' }).click();
  await page.getByText('Alles, was in der Demo erfasst wurde, wird gelöscht.').waitFor();
  await klick('Beenden');
  await titel('Wo stehen die Kunden?');
  await band.waitFor({ state: 'detached' });
  await menue('Test AG').waitFor({ state: 'detached' });
  await inSpalte('Bereit für Bericht', 'Muster AG');
  // Es darf keine echte Akte löschen, die zufällig dieselbe Nummer hat
  const echte = (await (await anfragen(page).get(`${URL}/api/akten`)).json()).length;
  await altes.getByRole('button', { name: 'Endgültig löschen' }).click();
  await altes.getByRole('alert').first().waitFor();
  assert.equal((await (await anfragen(page).get(`${URL}/api/akten`)).json()).length, echte, 'Altes Demo-Fenster löscht nichts');
  await altes.close();
  // Auch eine Präsentation aus der Demo zeigt danach keine echte Akte
  await demoPraes.reload();
  await demoPraes.getByText('Der Demo-Modus wurde umgeschaltet. Bitte öffnen Sie die Präsentation neu in der Kundenakte.').waitFor();
  assert.equal(await demoPraes.getByRole('heading', { level: 1 }).count(), 0);
  await demoPraes.close();

  // Akte weitergeben: ausgeben, löschen, wieder einlesen
  const gewaehlt = async () => {
    await menue('Muster AG').click();
    await akte('Muster AG');
    await einzeln();
    await befunde().first().waitFor();
    const texte = await befunde().allInnerTexts();
    await menue('Muster AG').click();
    await akte('Muster AG');
    return texte;
  };
  const vorher = await gewaehlt();
  assert.ok(vorher.some(t => t.includes('Eigener Titel & mehr')));
  await reiter('Verwalten');
  await klick('Weitergeben');
  const geben = page.getByRole('region', { name: 'Akte weitergeben' }), kennwort = geben.getByLabel('Passwort, mindestens 12 Zeichen');
  const erstes = await kennwort.inputValue();
  assert.match(erstes, /^([A-HJ-NP-Za-km-z2-9]{4}-){4}[A-HJ-NP-Za-km-z2-9]{4}$/);
  await klick('Neues Passwort vorschlagen');
  const wort = await kennwort.inputValue();
  assert.notEqual(wort, erstes);
  await kennwort.fill('zu kurz');
  await klick('Datei erstellen');
  await geben.getByText('Das Passwort braucht mindestens 12 Zeichen.').waitFor();
  await kennwort.fill(wort);
  // Wird die Seite neu gezeichnet, bleibt das Passwort stehen
  await klick('Neu bewerten');
  await page.waitForTimeout(500);
  assert.equal(await kennwort.inputValue(), wort);
  const [aktendatei] = await Promise.all([page.waitForEvent('download'), klick('Datei erstellen')]);
  assert.match(aktendatei.suggestedFilename(), /^Muster AG - Akte - \d{4}-\d\d-\d\d\.akte$/);
  const akteAufPlatte = path.join(tmp, 'muster.akte');
  await aktendatei.saveAs(akteAufPlatte);
  await geben.getByText(/^Die Datei liegt bei den Downloads\./).waitFor();
  await geben.scrollIntoViewIfNeeded();
  await bild('weitergeben');
  await schmal('weitergeben');
  await klick('Neu bewerten');
  await page.waitForTimeout(500);
  assert.equal(await kennwort.inputValue(), wort);
  await geben.getByText(/^Die Datei liegt bei den Downloads\./).waitFor();
  await klick('Kunde löschen');
  assert.equal(await page.evaluate(() => document.activeElement.textContent), 'Abbrechen', 'Die Eingabetaste löscht nichts');
  await klick('Endgültig löschen');
  await titel('Wo stehen die Kunden?');

  const lesen = page.getByRole('region', { name: 'Akte einer anderen Person einlesen' }), wahl = lesen.getByLabel('Datei', { exact: true });
  await menue('ZIP importieren').click();
  await titel('ZIP importieren');
  await klick('Einlesen');
  await lesen.getByText('Bitte eine Datei wählen.').waitFor();
  await wahl.setInputFiles(akteAufPlatte);
  await lesen.getByLabel('Passwort').fill('ganz falsches Passwort');
  await klick('Einlesen');
  await lesen.getByText('Das Passwort stimmt nicht, oder die Datei ist beschädigt.').waitFor();
  assert.equal(await wahl.evaluate(e => e.files.length), 1, 'Die Datei bleibt gewählt');
  await lesen.getByLabel('Passwort').fill(wort);
  await klick('Einlesen');
  await akte('Muster AG');
  assert.deepEqual(await gewaehlt(), vorher);

  // Den Kunden gibt es schon: gegenüberstellen, abbrechen, ersetzen
  const nummerHier = page.url();
  await menue('ZIP importieren').click();
  await titel('ZIP importieren');
  await wahl.setInputFiles(akteAufPlatte);
  await lesen.getByLabel('Passwort').fill(wort);
  await klick('Einlesen');
  await lesen.getByText('«Muster AG» gibt es schon. Ersetzen?').waitFor();
  assert.deepEqual((await lesen.getByRole('row').allInnerTexts()).slice(0, 4).map(t => t.trim().split(/\s*\t\s*/)),
    [['Auf diesem Gerät', 'In der Datei'], ['Stand', 'Bereit für Bericht', 'Bereit für Bericht'], ['Daten vom', '26.12.2026', '26.12.2026'], ['Systeme', '2', '2']]);
  assert.match(await lesen.getByRole('row').last().innerText(), /^\s*Datei erstellt am\s+\d\d\.\d\d\.\d{4}, \d\d:\d\d\s*$/);
  await lesen.scrollIntoViewIfNeeded();
  await bild('einlesen');
  await schmal('einlesen');
  await klick('Abbrechen', lesen);
  await menue('Muster AG').click();
  await akte('Muster AG');
  assert.equal(page.url(), nummerHier, 'Abbrechen ändert nichts');
  await menue('ZIP importieren').click();
  await wahl.setInputFiles(akteAufPlatte);
  await lesen.getByLabel('Passwort').fill(wort);
  await klick('Einlesen');
  await lesen.getByText('«Muster AG» gibt es schon. Ersetzen?').waitFor();
  // Ersetzt wird mit der verglichenen Datei, auch wenn inzwischen eine andere gewählt ist
  await wahl.setInputFiles(datei);
  await lesen.getByLabel('Passwort').fill('inzwischen etwas anderes');
  await klick('Ersetzen', lesen);
  await akte('Muster AG');
  assert.equal(await page.getByRole('navigation', { name: 'Hauptmenü' }).getByRole('link', { name: 'Muster AG' }).count(), 1);
  assert.deepEqual(await gewaehlt(), vorher);
  // Das Passwort steht nirgends auf der Platte
  for (const d of fs.readdirSync(path.join(tmp, 'daten'), { withFileTypes: true })) if (d.isFile()) assert.ok(!fs.readFileSync(path.join(tmp, 'daten', d.name)).includes(wort), d.name);

  // Einen Import entfernen, zuerst den neueren
  await page.getByRole('navigation', { name: 'Hauptmenü' }).getByRole('link', { name: 'Muster AG' }).click();
  await akte('Muster AG');
  await reiter('Verwalten');
  const importe = page.getByRole('region', { name: 'Importierte Daten' }), importzeile = name => importe.getByRole('row').filter({ has: page.getByText(name, { exact: true }) });
  // Die erfundenen ZIP stammen vom Sammler 1.0, die App liefert einen neueren mit
  const { version: sammler } = await (await anfragen(page).get(URL + '/api/sammler')).json();
  assert.match(await importzeile('CTX-W002').innerText(), new RegExp(`1 Worker\\s+CTX-W002\\s+Dazu nur Ereignisse: CTX-W001\\s+1\\.0\\s+26\\.12\\.2026`));
  await importe.getByText(`Sammler ${sammler} ist verfügbar.`).waitFor();
  assert.match(await page.locator('#seitenleiste .versionen').innerText(), new RegExp(`^App \\d+\\.\\d+\\.\\d+\\s+Sammler ${sammler.replace('.', '\\.')}$`));
  await importzeile('CTX-W001').getByRole('button', { name: /^Import entfernen/ }).click();
  await importe.getByText('Import mit 1 Worker aus «Muster AG» entfernen?').waitFor();
  await importe.getByText(/^CTX-W001 wird mit allen Daten .* Die App bewertet den Rest neu\. Die Ereignisse früherer Abende bleiben/).waitFor();
  await bild('import-entfernen');
  await schmal('import-entfernen');
  await klick('Abbrechen', importe);
  await importzeile('CTX-W001').getByRole('button', { name: /^Import entfernen/ }).click();
  await klick('Endgültig entfernen', importe);
  await importzeile('CTX-W001').first().waitFor({ state: 'detached' });
  await page.getByRole('region', { name: 'Neu bewerten' }).waitFor(); // immer noch bewertet
  await importzeile('CTX-W002').getByRole('button', { name: /^Import entfernen/ }).click();
  await importe.getByText(/Danach hat der Kunde keine Daten mehr und steht wieder auf «Import offen»\.$/).waitFor();
  await klick('Endgültig entfernen', importe);
  await importe.getByText('Noch keine Daten.').waitFor();
  assert.equal(await page.getByRole('region', { name: 'Neu bewerten' }).count(), 0);
  await reiter('Überblick');
  await page.getByText('Bewerten lassen sich Worker, Server, Active Directory und Entra ID.').waitFor();
  await reiter('Verwalten');

  // Löschen mit Rückfrage
  await klick('Kunde löschen');
  await klick('Abbrechen');
  await reiter('Verwalten');
  await klick('Kunde löschen');
  await klick('Endgültig löschen');
  await titel('Wo stehen die Kunden?');
  await page.getByRole('navigation', { name: 'Hauptmenü' }).getByRole('link', { name: 'Muster AG' }).waitFor({ state: 'detached' });

  // App beenden
  await menue('App beenden').click();
  await titel('App beenden?');
  await bild('beenden');
  await klick('Abbrechen');
  await titel('Wo stehen die Kunden?');
  await menue('App beenden').click();
  await klick('App beenden');
  await titel('Die App ist beendet');
  await text('Dieses Fenster lässt sich schliessen. Zum Weiterarbeiten öffnen Sie die App wieder über ihr Symbol.');
  assert.equal(await page.getByRole('navigation', { name: 'Hauptmenü' }).getByRole('link').count(), 0);
  for (let i = 0; i < 50 && app.exitCode === null; i++) await new Promise(r => setTimeout(r, 100));
  assert.equal(app.exitCode, 0);
}

(async () => {
  let app, browser;
  try {
    await new Promise(r => github.listen(5099, '127.0.0.1', r));
    const nur = process.env.NUR, kiDaten = path.join(tmp, 'ki');
    if (!nur) app = await starte(daten, regeln);
    browser = await chromium.launch();
    const page = await (await browser.newContext({ viewport: { width: 1280, height: 800 }, locale: 'de-CH' })).newPage();
    page.setDefaultTimeout(5000);
    const fehler = [];
    const alleFenster = page.context(); // samt Präsentation
    alleFenster.on('weberror', e => fehler.push('Fehler in der Seite: ' + e.error().message));
    alleFenster.on('dialog', d => { fehler.push('Dialog: ' + d.message()); d.dismiss(); });
    alleFenster.on('console', m => { if (m.type() === 'error' && !/status of 4\d\d/.test(m.text()) || /Content Security Policy/.test(m.text())) fehler.push(m.text()); });
    alleFenster.on('request', r => { if (!/^(http:\/\/127\.0\.0\.1:5090\/|data:|blob:)/.test(r.url()) && r.url() !== 'file://' + path.join(daten, 'oeffnen.html') && r.url() !== 'file://' + path.join(kiDaten, 'oeffnen.html')) fehler.push('Fremde Adresse: ' + r.url()); });
    try {
      if (!nur) await durchlauf(page, app);
      await beende(app);
      // Eine KI-Analyse braucht Regeln zu Ereignissen: dieselbe App mit den mitgelieferten Regeln und leerem Bestand
      app = await starte(kiDaten, path.join(APP, '../../regeln'));
      assert.equal(spawnSync('dotnet', [PROGRAMM], { env: { ...process.env, Datenordner: kiDaten } }).status, 0);
      await page.goto('file://' + path.join(kiDaten, 'oeffnen.html'));
      await page.waitForURL(URL + '/');
      await page.unrouteAll();
      kiAnfragen.length = 0;
      const kiBild = async n => {
        if (!process.env.BILDER) return;
        const { width, height } = page.viewportSize();
        await page.setViewportSize({ width, height: 2000 }); // Die Analyse steht unter der Auswertung
        await page.screenshot({ path: path.join(process.env.BILDER, n + '.png') });
        await page.setViewportSize({ width, height });
      };
      if (!nur || nur === 'verlauf') await verlauf(page, URL, tmp, kiBild);
      if (!nur || nur === 'anleitung') await anleitung(page, URL, kiBild);
      if (!nur || nur === 'ki') await kiEinstieg(page, URL, kiAnfragen, KI_SCHLUESSEL, kiBild, kiWorker);
      if (!nur || nur === 'ki') await kiAnalyse(page, URL, kiAnfragen, KI_SCHLUESSEL, kiBild, halte);
      if (!nur) {
        // Ein Kundenname ohne Leerzeichen bricht auf jeder Seite um. Die Daten sind die ältesten, «Vergleich» hat deshalb nichts zu vergleichen.
        const { id } = await (await anfragen(page).post(`${URL}/api/akten`, { data: { name: 'Erfunden' + 'lang'.repeat(40) } })).json();
        assert.ok((await anfragen(page).post(`${URL}/api/akten/${id}/import`, { headers: { 'Content-Type': 'application/octet-stream' }, data: sammlerZip({ 'CTX-W001': system }, { beginn: '2019-11-01T09:00:00' }) })).ok());
        for (const [s, inhalt] of [['vergleich', 'Es gibt keine bewertete Akte mit älteren Daten.'], ['ki', 'Zustimmung des Kunden bestätigen']]) {
          await page.goto(`${URL}/#/akte/${id}/${s}`);
          await page.getByText(inhalt).first().waitFor();
          await page.setViewportSize({ width: 400, height: 800 });
          assert.equal(await page.evaluate(() => document.getElementById('inhalt').scrollWidth - document.getElementById('inhalt').clientWidth), 0, `${s}: langer Kundenname bricht um`);
          await page.setViewportSize({ width: 1280, height: 800 });
        }
      }
    }
    catch (e) { console.error(`Offen war: ${page.url()}, «${await page.locator('h1').allInnerTexts().catch(() => '?')}»`); if (process.env.BILDER) await page.screenshot({ path: path.join(process.env.BILDER, 'fehler.png') }); throw e; }
    assert.deepEqual(fehler, []);
    console.log('Durchlauf grün');
  } catch (e) {
    console.error(e);
    process.exitCode = 1;
  } finally {
    await browser?.close();
    github.close();
    await beende(app);
    fs.rmSync(tmp, { recursive: true, force: true });
  }
})();
