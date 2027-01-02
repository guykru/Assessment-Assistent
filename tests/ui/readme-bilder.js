// Nimmt die Bilder der App für README.md auf, nur mit den erfundenen Kunden des Demo-Modus.
// Vorher bauen: dotnet build src/AssessmentAssistent. Danach: node readme-bilder.js, nötig ist pdftoppm
// Die Bilder des Sammlers (sammler-*.png) macht tests/sammler-windows.ps1 unter Windows.
const { chromium } = require('playwright');
const { spawn, spawnSync } = require('child_process');
const fs = require('fs'), os = require('os'), path = require('path');

const APP = path.join(__dirname, '../../src/AssessmentAssistent'), PROGRAMM = path.join(APP, 'bin/Debug/net10.0/AssessmentAssistent.dll');
const ZIEL = process.env.BILDER || path.join(__dirname, '../../docs/bilder/readme');
const URL = 'http://127.0.0.1:5090';

(async () => {
  if (await fetch(URL).then(() => true, () => false)) throw new Error('Auf Port 5090 läuft schon eine App. Bitte zuerst beenden.');
  const daten = fs.mkdtempSync(path.join(os.tmpdir(), 'aa-readme-'));
  const env = { ...process.env, Datenordner: daten, Regelordner: path.join(APP, '../../regeln') };
  const app = spawn('dotnet', [PROGRAMM, 'dienst'], { cwd: APP, env, stdio: 'ignore' });
  let browser;
  try {
    for (let i = 0; !(fs.existsSync(path.join(daten, 'zugangscode.txt')) && await fetch(URL + '/api/zustand').then(a => a.ok, () => false)); i++) {
      if (i > 100 || app.exitCode !== null) throw new Error('App startet nicht');
      await new Promise(r => setTimeout(r, 100));
    }
    if (spawnSync('dotnet', [PROGRAMM], { env }).status !== 0) throw new Error('App öffnet sich nicht');
    browser = await chromium.launch();
    const page = await (await browser.newContext({ viewport: { width: 1280, height: 800 }, deviceScaleFactor: 2, locale: 'de-CH' })).newPage();
    page.setDefaultTimeout(5000);
    const bild = async (name, seite = page) => { await seite.evaluate(() => document.fonts.ready); await seite.screenshot({ path: path.join(ZIEL, name + '.png') }); };
    const link = (name, ort = page) => ort.getByRole('link', { name, exact: typeof name === 'string' }).first().click();
    const seite = name => page.locator(`h1[data-seite="${name}"]`).waitFor();
    const kunde = async name => { await link(name, page.getByRole('navigation', { name: 'Hauptmenü' })); await seite('Überblick'); };
    const reiter = async name => { await link(new RegExp(`^${name}( \\d+( offen)?)?$`), page.getByRole('navigation', { name: 'Akte' })); await seite(name); };
    const system = async name => { await reiter('Systeme'); await link(name); await seite(name); };
    const befund = async name => {
      await reiter('Befunde');
      await page.getByRole('group', { name: 'Ansicht' }).getByRole('link', { name: 'Einzeln' }).click();
      await page.getByRole('list', { name: 'Befunde' }).getByRole('link').filter({ has: page.getByText(name, { exact: true }) }).click();
      await page.getByRole('heading', { level: 2, name, exact: true }).waitFor();
    };

    await page.goto('file://' + path.join(daten, 'oeffnen.html'));
    await page.waitForURL(URL + '/');
    await link('Einstellungen');
    await page.getByRole('button', { name: 'Demo-Modus einschalten' }).click();
    await page.getByRole('article', { name: 'Muster AG', exact: true }).waitFor();
    await bild('app-start');

    await link('Bekannte Applikationen');
    await page.getByRole('region', { name: 'Muster AG', exact: true }).waitFor();
    await bild('app-applikationen');

    await kunde('Muster AG');
    await bild('app-ueberblick');
    await link('Vergleich ansehen');
    await seite('Vergleich');
    await bild('app-vergleich');
    await reiter('Befunde');
    await bild('app-aufgaben');
    await befund('Unerwarteter Neustart');
    await bild('app-ereignis');
    await befund('VDA kann sich bei keinem Delivery Controller registrieren');
    const anleitung = page.getByRole('region', { name: 'Anleitung', exact: true });
    await anleitung.getByRole('progressbar').waitFor();
    await anleitung.evaluate(e => e.scrollIntoView({ block: 'start' }));
    await bild('app-anleitung');
    // Sind alle Schritte abgehakt, bietet die App den Sammler mit Auftrag für die Kontrolle an
    await befund('Laufwerk oder heikler Ordner ist vom Virenschutz ausgenommen');
    await anleitung.getByRole('progressbar').waitFor();
    const offen = anleitung.locator('input[type=checkbox]:enabled:not(:checked):not(#schritt-kontrolle)'), gesamt = await offen.count();
    for (let i = gesamt; i > 0; i--) { await offen.first().click(); await page.waitForFunction(n => document.querySelectorAll('.anleitung input[type=checkbox]:enabled:not(:checked):not(#schritt-kontrolle)').length < n, i); }
    const auftrag = anleitung.getByRole('button', { name: 'Sammler mit Auftrag herunterladen' });
    await auftrag.waitFor();
    await anleitung.getByRole('heading', { name: 'Kontrolle', exact: true }).evaluate(e => e.scrollIntoView({ block: 'start' }));
    await bild('app-kontrolle');
    await befund('Outlook stürzt ab');
    await anleitung.getByRole('progressbar').waitFor(); // Sie lädt nach und verschiebt sonst die KI-Analyse
    await page.getByRole('region', { name: 'KI-Analyse' }).evaluate(e => e.scrollIntoView({ block: 'start' }));
    await bild('app-ki-analyse');
    await reiter('KI');
    await bild('app-ki');
    await reiter('Systeme');
    const verbindungen = page.getByRole('region', { name: 'Verbindungen der Worker' });
    await verbindungen.waitFor();
    await verbindungen.evaluate(e => e.scrollIntoView({ block: 'start' }));
    await bild('app-verbindungen');
    await system('Programme');
    await bild('app-programme');
    await system('Betrieb');
    await bild('app-betrieb');

    await kunde('Test AG');
    await system('Ereignisse');
    await bild('app-verlauf');
    await reiter('Bericht');
    await bild('app-bericht');
    const [fenster] = await Promise.all([page.waitForEvent('popup'), page.getByRole('button', { name: 'Öffnen', exact: true }).click()]);
    await fenster.getByRole('heading').first().waitFor();
    await bild('app-praesentation', fenster);
    for (const [art, name] of [['Eine Seite', 'eine-seite'], ['Voller Bericht', 'voller-bericht']]) {
      const [d] = await Promise.all([page.waitForEvent('download'), page.getByRole('region', { name: art, exact: true }).getByRole('button', { name: 'Als PDF' }).click()]);
      await d.saveAs(path.join(daten, name + '.pdf'));
      const ergebnis = spawnSync('pdftoppm', ['-png', '-r', '110', '-singlefile', path.join(daten, name + '.pdf'), path.join(ZIEL, 'bericht-' + name)]);
      if (ergebnis.status !== 0) throw new Error('Für die Bilder der Berichte fehlt pdftoppm (Paket poppler-utils)');
    }
    await link('Sammler');
    await page.getByRole('heading', { level: 1, name: 'Sammler bereitstellen' }).waitFor();
    await bild('app-sammler');
    console.log('Bilder liegen in ' + ZIEL);
  } finally {
    await browser?.close();
    app.kill();
    await new Promise(r => app.exitCode === null ? app.on('exit', r) : r());
    fs.rmSync(daten, { recursive: true, force: true });
  }
})().catch(e => { console.error(e); process.exitCode = 1; });
