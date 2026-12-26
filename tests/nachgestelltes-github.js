// Bietet eine Datei so an wie GitHub ein Release, signiert mit einem Schlüssel nur für diese Prüfung.
// Aufruf: node nachgestelltes-github.js <Datei> <Version> <Ablage für den öffentlichen Schlüssel>
// Nur der Debug-Bau der App nimmt diese Quelle an, siehe Updates/Probe.cs.
const http = require('http'), fs = require('fs'), path = require('path'), crypto = require('crypto');
const [datei, version, ablage] = process.argv.slice(2);
const api = 'http://127.0.0.1:5099/', name = path.basename(datei);
const { privateKey, publicKey } = crypto.generateKeyPairSync('ec', { namedCurve: 'prime256v1' });
const inhalt = fs.readFileSync(datei);
const sha256 = crypto.createHash('sha256').update(inhalt).digest('hex');
const signatur = crypto.sign('sha256', Buffer.from(`AssessmentAssistent-Update\n${name}\n${version}\n${sha256}`), { key: privateKey, dsaEncoding: 'ieee-p1363' });
const sig = JSON.stringify({ datei: name, version, sha256, signatur: signatur.toString('base64') });

http.createServer((anfrage, antwort) => {
  if (anfrage.headers.authorization !== 'Bearer github_pat_ERFUNDEN123') antwort.writeHead(401).end();
  else if (anfrage.url === '/datei') antwort.end(inhalt);
  else if (anfrage.url === '/sig') antwort.end(sig);
  else if (anfrage.url.endsWith('/releases/latest')) antwort.end(JSON.stringify({ tag_name: 'v' + version, body: 'Prüfung', published_at: '2026-12-26T00:00:00Z',
    assets: [{ name, url: api + 'datei', size: inhalt.length }, { name: name + '.sig', url: api + 'sig', size: sig.length }] }));
  else antwort.writeHead(404).end();
}).listen(5099, '127.0.0.1', () => fs.writeFileSync(ablage, publicKey.export({ type: 'spki', format: 'pem' })));
