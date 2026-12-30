'use strict';

const HOECHSTENS_ZEILEN = 20;

/** Quelle eines Herstellers mit ihrem Stand */
const herstellerquelle = q => h('a', { href: q.quelle, target: '_blank', rel: 'noopener noreferrer' }, `${/citrix\.com\//.test(q.quelle) ? 'Citrix' : 'Microsoft'}, Stand ${datum(q.geprueftAm)}`);
/** «4» für die meisten, «1 (CTX-W005)» für die wenigen, die abweichen */
const workertext = (namen, alle) => namen.length * 2 > alle ? `${namen.length}` : `${namen.length} (${aufzaehlung(namen, 4)})`;
/** Support-Ende und Zertifikate zählen auch gewöhnliche Server */
const systemspalte = u => u.server ? 'Systeme' : 'Worker';
const fristtext = z => h('span', { class: z.frist !== 'Spaeter' && 'warnung' }, z.stand);

async function seiteUmgebung(_, id) {
  const [akte, u] = await Promise.all([api(`akten/${id}`), api(`akten/${id}/umgebung`)]);
  const kopf = h('div', { class: 'reihe' }, h('h1', null, 'Umgebung'), h('span', { class: 'leise' }, h('a', { href: `#/akte/${id}` }, akte.name)),
    u.worker > 0 && h('span', { class: 'leise' }, `${u.worker} Worker${u.server ? `, ${u.server} Server` : ''} · Daten vom ${datum(u.datenVom)}`));
  if (!u.worker) return h('div', null, kopf, h('p', { class: 'karte schmal' }, 'Dafür fehlt ein gelesener Worker.'));
  const karte = (name, titel, a, zeichne) => auswertungskarte(akte, name, titel, a, zeichne);
  return h('div', null, kopf,
    karte('supportende', 'Support-Ende', u.supportende, s => supportende(s, u)),
    karte('unterschiede', 'Unterschiede zwischen den Workern', u.unterschiede, unterschiede),
    h('div', { class: 'spalten zwei' }, karte('zertifikate', 'Zertifikate', u.zertifikate, z => zertifikate(z, u)), karte('teams-edge', 'Teams und Edge', u.teamsEdge, t => teamsEdge(t, u))),
    karte('ballast', 'Möglicher Ballast', u.ballast, b => ballast(b, u)));
}

/** Rahmen jeder Auswertung: Titel, Häkchen für den Bericht und was fehlt. Der Titel ist Ziel der Zeilen in der Kundenakte. */
function auswertungskarte(akte, name, titel, { imBericht, luecken, inhalt }, zeichne) {
  const ort = h('div');
  const haken = h('input', { type: 'checkbox', checked: imBericht, disabled: akte.stand === 'Abgeschlossen', change: () => versuche(ort, async () => {
    try { await api(`akten/${akte.id}/auswertungen/${name}/bericht`, 'PUT', { imBericht: haken.checked }); }
    catch (e) { haken.checked = !haken.checked; throw e; }
  }, haken) });
  return h('section', { class: 'karte breit auswertung', 'aria-label': titel },
    h('div', { class: 'reihe' }, h('h2', { id: 'karte-' + name, tabindex: -1 }, titel), h('span', { class: 'dehnen' }), h('label', { class: 'neben leise klein' }, haken, 'Im vollen Bericht')),
    ort, luecken.length > 0 && h('div', { class: 'meldung' }, luecken.map(l => h('p', { class: inhalt ? 'leise klein' : '' }, l + '.'))), inhalt && zeichne(inhalt));
}

const spaltenkopf = namen => h('thead', null, h('tr', null, namen.map(t => h('th', { scope: 'col' }, t))));

/** Lange Tabellen zeigen zuerst den Anfang, der Rest klappt auf. */
function tabelle(spalten, zeilen) {
  // Schmal steht jede Zeile als Block, die Spalte links davon
  const teil = z => h('table', { class: spalten.length > 2 ? 'meldung stapel' : 'meldung' }, spaltenkopf(spalten), h('tbody', null, z.map(felder => h('tr', null, felder.map((f, i) => h('td', { 'data-spalte': spalten[i] }, h('div', null, f)))))));
  const rest = zeilen.slice(HOECHSTENS_ZEILEN);
  return [teil(zeilen.slice(0, HOECHSTENS_ZEILEN)), rest.length > 0 && h('details', { class: 'meldung' }, h('summary', null, `${rest.length} weitere anzeigen`), teil(rest))];
}

function supportende({ zeilen, ohneTermin, aelter }, u) {
  const zuAlt = aelter.map(w => [w.text, workertext(w.worker, u.worker + u.server), h('span', { class: 'leise' }, 'kein belegter Termin'), h('span', { class: 'warnung' }, 'älter als Versionen mit belegtem Termin'), '']);
  return [zeilen.length + zuAlt.length ? tabelle(['Produkt', systemspalte(u), 'Termin', 'Stand', 'Quelle'], zuAlt.concat(zeilen.map(z =>
    [[z.produkt, z.termin.hinweis && h('div', { class: 'leise klein' }, z.termin.hinweis)], workertext(z.worker, u.worker + u.server), z.termin.anzeige, fristtext(z), herstellerquelle(z.termin)])))
    : h('p', { class: 'meldung' }, 'Kein Produkt mit belegtem Termin gefunden.'),
  ohneTermin.length > 0 && h('details', { class: 'leise klein meldung' }, h('summary', null, `${anzahl(ohneTermin.length, 'Produkt', 'Produkte')} ohne belegten Termin`), h('p', null, ohneTermin.join(' · '))),
  h('p', { class: 'leise klein meldung' }, `Vorwarnung ab ${anzahl(u.grenzwerte.supportTage, 'Tag', 'Tagen')}, Erfahrungswert fleXunite.`)];
}

function unterschiede({ gleich, unterschiede: liste }) {
  const wert = w => [h('b', null, aufzaehlung(w.worker, 6)), ' ', w.text];
  return [h('p', { class: 'leise' }, `Hinweis, keine Abweichung von einer Vorgabe. ${gleich === 1 ? '1 Merkmal ist' : `${gleich} Merkmale sind`} überall gleich.`),
    liste.length ? tabelle(['Merkmal', 'Die meisten Worker', 'Anders'], liste.map(m => [m.merkmal, m.meiste ? m.meiste.text : h('span', { class: 'leise' }, 'kein häufigster Wert'), m.andere.map(a => h('div', null, wert(a)))]))
      : h('p', { class: 'meldung' }, 'Keine Unterschiede gefunden.')];
}

function zertifikate(liste, u) {
  return [liste.length ? tabelle(['Name', systemspalte(u), 'Läuft ab'], liste.map(z => [
    [z.name, h('div', { class: 'leise klein' }, `${z.zweck} · ${z.selbstSigniert ? 'selbst signiert' : z.herausgeber}`)],
    workertext(z.worker, u.worker + u.server), [datum(z.gueltigBis), z.frist !== 'Spaeter' && h('div', null, fristtext(z))]]))
    : h('p', { class: 'meldung' }, 'Im Speicher des Computers liegen keine Zertifikate.'),
  h('p', { class: 'leise klein meldung' }, `Vorwarnung ab ${anzahl(u.grenzwerte.zertifikatTage, 'Tag', 'Tagen')}, Erfahrungswert fleXunite.`)];
}

function teamsEdge({ voraussetzungen, klassisch, edgeVersionen, edgeRichtlinien }, u) {
  const jeWert = werte => werte.map((w, i) => [i > 0 && ', ', `${w.text} auf ${workertext(w.worker, u.worker)}`]);
  return [tabelle(['Voraussetzung', 'Stand'], [
    ...voraussetzungen.map(v => [v.text, [h('span', { class: v.stand === 'Fehlt' && 'warnung' }, v.anzeige), v.stand !== 'Erfuellt' && v.worker.length > 0 && v.worker.length < u.worker && ` (${aufzaehlung(v.worker, 4)})`,
      v.stand === 'Fehlt' && v.grund && h('div', { class: 'leise klein' }, v.grund)]]),
    ...(klassisch ? [['Klassisches Teams', [klassisch.anzeige, klassisch.worker.length > 0 && klassisch.worker.length < u.worker && ` (${aufzaehlung(klassisch.worker, 4)})`, h('div', { class: 'klein' }, herstellerquelle(u.quellen.klassisch))]]] : []),
    ...(edgeVersionen.length ? [['Edge', jeWert(edgeVersionen)]] : []),
    ...edgeRichtlinien.map(r => [`Edge: ${r.merkmal}`, jeWert([r.meiste, ...r.andere])])]),
  h('p', { class: 'leise klein meldung' }, 'Geprüft sind die Voraussetzungen, nicht ob eine Sitzung optimiert lief. Zu Edge nur Angaben, kein Urteil. ', herstellerquelle(u.quellen.teams))];
}

function ballast(b, u) {
  const { quellen: { ballast: q } } = u;
  const zeile = (art, liste, titel) => [art, [h('b', null, titel), h('div', { class: 'leise klein' }, liste.map(w => w.worker.length === u.worker ? w.text : `${w.text} (${w.worker.length} von ${u.worker})`).join(', '))]];
  return [h('p', { class: 'leise' }, 'Microsoft nennt diese Punkte als Kandidaten zum Abschalten auf VDI. Ob sie gebraucht werden, entscheidet der Kunde.'),
    tabelle(['Art', 'Aktiv'], [
      zeile('Dienste', b.dienste, `${b.dienste.length} von ${q.dienste} Kandidaten`),
      zeile('Geplante Aufgaben', b.aufgaben, `${b.aufgaben.length} von ${q.aufgaben} Kandidaten`),
      zeile('Autostarts des Computers', b.autostarts, [anzahl(b.autostarts.length, 'Eintrag', 'Einträge'), h('span', { class: 'leise klein' }, ' ohne Empfehlung des Herstellers')])]),
    h('p', { class: 'leise klein meldung' }, herstellerquelle(q))];
}

/** Eine Zeile einer Karte in der Kundenakte. @param fasse liefert [Wert, auffällig, Zusatz] */
function aktenzeile(id, seite, name, titel, { luecken, kurz, inhalt }, fasse) {
  const [wert, warnung, zusatz] = inhalt ? fasse(inhalt) : [kurz, false, null];
  return h('a', { class: 'zeile', href: `#/akte/${id}/${seite}?karte=${name}` },
    h('span', null, titel, zusatz && h('span', { class: 'leise klein' }, zusatz), inhalt && luecken.length > 0 && h('span', { class: 'leise klein' }, 'nicht alles gelesen')), ' ',
    h('span', { class: warnung ? 'warnung' : inhalt ? '' : 'leise' }, wert));
}

/** Statt der Karte, wenn die App die Auswertung nicht liefern konnte. Der Rest der Kundenakte bleibt benutzbar. */
const ausgefallen = titel => h('section', { class: 'karte breit', 'aria-label': titel }, h('h2', null, titel), h('p', { class: 'leise meldung' }, 'Konnte nicht geladen werden. Bitte die Seite neu laden.'));

/** Karte in der Kundenakte: je Auswertung eine Zeile, die zur passenden Karte führt. */
function umgebungskarte(u, id) {
  const zeile = (name, titel, a, fasse) => aktenzeile(id, 'umgebung', name, titel, a, fasse);
  const faellig = liste => liste.filter(z => z.frist !== 'Spaeter');
  return h('section', { class: 'karte breit', 'aria-label': 'Umgebung' }, h('h2', null, h('a', { href: `#/akte/${id}/umgebung` }, 'Umgebung')), h('div', { class: 'zeilen' },
    zeile('supportende', 'Support-Ende', u.supportende, s => {
      const f = faellig(s.zeilen), alle = [...s.aelter.map(w => w.text), ...f.map(z => z.produkt)];
      return alle.length ? [`${alle.length} ${s.aelter.length ? 'bald, abgelaufen oder zu alt' : 'bald oder abgelaufen'}`, true, aufzaehlung(alle, 4)] : ['nichts bald fällig', false, null];
    }),
    zeile('zertifikate', 'Zertifikate', u.zertifikate, liste => {
      const f = faellig(liste), naechstes = liste.find(z => z.tage >= 0);
      return f.length ? [`${f.length} bald oder abgelaufen`, true, naechstes && `das nächste am ${datum(naechstes.gueltigBis)}`] : ['nichts bald fällig', false, null];
    }),
    zeile('unterschiede', 'Unterschiede zwischen den Workern', u.unterschiede, v => [v.unterschiede.length, false, null]),
    zeile('teams-edge', 'Teams und Edge', u.teamsEdge, t => {
      const n = t.voraussetzungen.filter(v => v.stand === 'Fehlt').length;
      return n ? [n === 1 ? '1 Voraussetzung fehlt' : `${n} Voraussetzungen fehlen`, true, null] : [t.voraussetzungen.every(v => v.stand === 'Erfuellt') ? 'Voraussetzungen erfüllt' : 'nicht alles prüfbar', false, null];
    }),
    zeile('ballast', 'Möglicher Ballast', u.ballast, b => [anzahl(b.dienste.length + b.aufgaben.length, 'Kandidat', 'Kandidaten'), false, null])));
}

/** Teil der Einstellungen */
function bereichGrenzwerte(g) {
  const ort = h('div'), felder = {};
  const zeile = (name, vor, nach) => h('label', { class: 'zahlfeld' }, h('span', null, vor), felder[name] = h('input', { type: 'number', min: 1, step: 1, value: g[name] }), h('span', { class: 'leise' }, nach));
  const speichern = h('button', { class: 'knopf haupt' }, 'Speichern');
  return h('section', { class: 'karte schmal', 'aria-label': 'Schwellen für Auswertungen' }, h('h2', null, 'Schwellen für Auswertungen'),
    h('p', { class: 'leise klein' }, 'Erfahrungswerte fleXunite. Bewertete Akten ändern sich erst mit «Neu bewerten».'),
    h('form', { novalidate: true, submit: e => {
      e.preventDefault();
      versuche(ort, async () => {
        const werte = Object.fromEntries(Object.entries(felder).map(([n, f]) => [n, Number(f.value)]));
        if (!Object.values(werte).every(Number.isInteger)) throw new Error('Bitte ganze Zahlen eingeben.');
        await api('einstellungen/grenzwerte', 'PUT', { ...g, ...werte });
        ort.replaceChildren(h('p', { class: 'meldung', role: 'status' }, 'Gespeichert.'));
      }, speichern);
    } }, zeile('supportTage', 'Support-Ende: Vorwarnung ab', 'Tagen'), zeile('zertifikatTage', 'Zertifikate: Vorwarnung ab', 'Tagen'),
      zeile('anmeldungSekunden', 'Anmeldung: auffällig ab', 'Sekunden'), zeile('auslastungProzent', 'CPU und Speicher: auffällig ab', 'Prozent'),
      h('div', { class: 'reihe meldung' }, speichern)), ort);
}
