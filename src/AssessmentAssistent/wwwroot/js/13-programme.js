'use strict';

const LUECKEN_SOFORT = 3, UNBEKANNT_SOFORT = 10;

/** «1 Worker (CTX-W005), 2 Server». Namen helfen bei den wenigen. */
const systemtext = (z, p) => [['Worker', z.worker, p.worker], ['Server', z.server, p.server]].filter(([, namen]) => namen.length)
  .map(([rolle, namen, alle]) => namen.length * 2 > alle ? `${namen.length} ${rolle}` : `${namen.length} ${rolle} (${aufzaehlung(namen, 4)})`).join(', ');

async function seiteProgramme(_, id) {
  const [akte, p] = await Promise.all([api(`akten/${id}`), api(`akten/${id}/programme`)]);
  const menge = [p.worker > 0 && `${p.worker} Worker`, p.server > 0 && `${p.server} Server`].filter(Boolean).join(', ');
  const kopf = h('div', { class: 'reihe' }, h('h1', null, 'Programme'), h('span', { class: 'leise' }, h('a', { href: `#/akte/${id}` }, akte.name)),
    menge && h('span', { class: 'leise' }, [menge, `Daten vom ${datum(p.datenVom)}`, p.luecken && (p.listeVom ? `Sicherheitsliste vom ${tag(p.listeVom)}` : 'keine Sicherheitsliste')].filter(Boolean).join(' · ')));
  if (!p.luecken) return h('div', null, kopf, h('p', { class: 'karte schmal' }, menge ? 'Diese Bewertung ist älter als die Prüfung der Programme. Bitte die Akte neu bewerten.' : 'Dafür fehlt ein gelesener Worker.'));
  const karte = (name, titel, a, zeichne) => auswertungskarte(akte, name, titel, a, x => zeichne(x, p, id));
  const luecken = karte('luecken', 'Bekannte Sicherheitslücken', p.luecken, lueckenkarte);
  if (!p.listeVom) luecken.append(h('p', { class: 'meldung' }, h('a', { href: '#/einstellungen' }, 'In den Einstellungen'), ' die Sicherheitsliste laden, danach die Akte neu bewerten.'));
  return h('div', null, kopf, luecken, karte('nicht-geprueft', 'Nicht geprüft', p.nichtGeprueft, ungeprueft), karte('neuere-version', 'Neuere Version vorhanden', p.neuereVersion, neuereVersion));
}

function lueckenkarte({ offen, geprueft, seitDemLesen }, p, id) {
  const zeile = z => [h('b', null, z.name), z.gelesen, z.behobenAb,
    [z.luecken, z.ausgenutzt > 0 && [', ', h('span', { class: 'warnung' }, `davon ${z.ausgenutzt} ausgenutzt`)],
      h('div', { class: 'leise klein' }, z.schwere ? `älteste Korrektur seit ${anzahl(z.aeltesteTage, 'Tag', 'Tagen')}` : `Korrektur seit ${anzahl(z.aeltesteTage, 'Tag', 'Tagen')}, noch in der Frist`)],
    systemtext(z, p),
    z.schwere ? [schwere(z.schwere), ' ', h('a', { href: befundadresse(id, { bereich: 'programm', befund: z.id }), 'aria-label': `Befund zu ${z.name} ansehen` }, 'ansehen')] : h('span', { class: 'leise' }, 'noch keiner')];
  return [h('p', { class: 'leise' }, offen.length ? `${offen.length} von ${anzahl(geprueft, 'geprüften Produkt', 'geprüften Produkten')} ${offen.length === 1 ? 'hat' : 'haben'} offene Lücken, für die es eine Korrektur gibt.`
    : geprueft ? `${anzahl(geprueft, 'geprüftes Produkt', 'geprüfte Produkte')}, keine offenen Lücken gefunden.` : 'Es liess sich kein Produkt prüfen.'),
  offen.length > 0 && tabelle(['Programm', 'Gelesen', 'Behoben ab', 'Offene Lücken', 'Systeme', 'Befund'], offen.map(zeile)),
  h('p', { class: 'leise klein meldung' }, `«Ausgenutzt» laut Verzeichnis der US-Behörde CISA. Schwere und Frist von ${anzahl(p.frist, 'Tag', 'Tagen')} sind Erfahrungswerte fleXunite.`,
    seitDemLesen > 0 && [h('br'), `Seit dem Lesen am ${datum(p.datenVom)} ${seitDemLesen === 1 ? 'ist 1 weitere Lücke' : `sind ${seitDemLesen} weitere Lücken`} bekannt geworden. Für eine Aussage dazu bitte neu lesen.`])];
}

function ungeprueft({ unbekannt, nichtPruefbar, ohneUpdates }) {
  const rest = unbekannt.slice(UNBEKANNT_SOFORT);
  return [unbekannt.length > 0 && [h('p', null, h('b', null, anzahl(unbekannt.length, 'Programm', 'Programme')), ` kennt die Liste nicht. Das heisst nicht, dass ${unbekannt.length === 1 ? 'es sicher ist' : 'sie sicher sind'}.`),
    h('p', { class: 'leise klein' }, unbekannt.slice(0, UNBEKANNT_SOFORT).join(' · ')),
    rest.length > 0 && h('details', { class: 'leise klein' }, h('summary', null, `${rest.length} weitere anzeigen`), h('p', null, rest.join(' · ')))],
  nichtPruefbar.length > 0 && [h('p', { class: 'meldung' }, h('b', null, anzahl(nichtPruefbar.length, 'bekanntes Produkt', 'bekannte Produkte')), nichtPruefbar.length === 1 ? ' ist nicht prüfbar:' : ' sind nicht prüfbar:'),
    nichtPruefbar.map(t => h('p', { class: 'leise klein' }, t))],
  !unbekannt.length && !nichtPruefbar.length && h('p', { class: 'meldung' }, 'Alle gelesenen Programme sind geprüft.'),
  ohneUpdates && h('p', { class: 'leise klein meldung' }, 'Updates mit KB-Nummer, meist zu Office, sind nicht mitgezählt.')];
}

function neuereVersion(zeilen, p) {
  return [h('p', { class: 'leise' }, zeilen.length ? 'Hinweis, kein Befund. Eine ältere Version kann gewollt sein.' : 'Keine neuere Version bekannt.'),
    zeilen.length > 0 && tabelle(['Programm', 'Gelesen', 'Neuste Version', 'Systeme'], zeilen.map(z => [z.name, z.gelesen, z.neuste, systemtext(z, p)])),
    h('p', { class: 'leise klein meldung' }, `Neuste Version laut Paketverzeichnis winget, Stand ${tag(p.listeVom)}. Die Angaben pflegt dort die Gemeinschaft, nicht immer der Hersteller.`)];
}

/** Karte in der Kundenakte */
function programmkarte(p, id) {
  const zeile = (name, titel, a, fasse) => aktenzeile(id, 'programme', name, titel, a, fasse);
  return h('section', { class: 'karte breit', 'aria-label': 'Programme' }, h('h2', null, h('a', { href: `#/akte/${id}/programme` }, 'Programme')), h('div', { class: 'zeilen' },
    zeile('luecken', 'Bekannte Sicherheitslücken', p.luecken, l => l.offen.length ? [anzahl(l.offen.length, 'Programm', 'Programme'), l.offen.some(z => z.schwere), aufzaehlung(l.offen.map(z => z.name), 4)] : [l.geprueft ? 'keine gefunden' : 'nicht prüfbar', false, null]),
    zeile('nicht-geprueft', 'Nicht geprüft', p.nichtGeprueft, u => [anzahl(u.unbekannt.length + u.nichtPruefbar.length, 'Programm', 'Programme'), false, null]),
    zeile('neuere-version', 'Neuere Version vorhanden', p.neuereVersion, n => [new Set(n.map(z => z.name)).size, false, null])));
}

/** Im Befund: die schwersten zuerst, der Rest klappt auf. */
function lueckentabelle(x) {
  if (!x.luecken?.length) return '';
  const zeile = l => [h('a', { href: l.quelle, target: '_blank', rel: 'noopener noreferrer' }, l.cve), [l.cvss == null ? '–' : l.cvss.toFixed(1).replace('.', ','), l.ausgenutzt && [' ', h('span', { class: 'warnung' }, 'ausgenutzt')]], l.behobenAb, datum(l.veroeffentlicht)];
  const teil = liste => h('table', null, spaltenkopf(['Lücke', 'Bewertung', 'Behoben ab', 'Veröffentlicht']), h('tbody', null, liste.map(l => h('tr', null, zeile(l).map(f => h('td', null, f))))));
  const rest = x.luecken.slice(LUECKEN_SOFORT), fehlen = x.lueckenGesamt - x.luecken.length;
  return h('div', null, h('h3', null, 'Offene Lücken'), teil(x.luecken.slice(0, LUECKEN_SOFORT)),
    rest.length > 0 && h('details', { class: 'klein' }, h('summary', null, `${rest.length} weitere anzeigen`), teil(rest)),
    fehlen > 0 && h('p', { class: 'leise klein' }, `Dazu ${fehlen} weitere, die hier nicht aufgeführt sind.`));
}

/** Woher die Schwere stammt. Der Hersteller nennt sie nicht so. */
const schwerebegruendung = x => 'Schwere: Erfahrungswert fleXunite.' + (!x.luecken?.length ? '' : x.lueckenAusgenutzt > 0 ? ' Hoch, weil eine Lücke ausgenutzt wird.'
  : { Hoch: ' Hoch, weil eine Lücke mit 9,0 oder höher bewertet ist.', Mittel: ' Mittel, weil eine Lücke mit 7,0 oder höher oder noch nicht bewertet ist.', Tief: ' Tief, weil alle Lücken unter 7,0 bewertet sind.' }[x.regel.schwere]);

/** Teile der Einstellungen */
function bereichSicherheitsliste(stand, demo) {
  const ort = h('div'), inhalt = h('div');
  const zeichne = s => inhalt.replaceChildren(h('table', { class: 'meldung' }, h('tbody', null,
    h('tr', null, h('td', null, 'Stand der Liste'), h('td', null, s.erstellt ? [h('b', null, tag(s.erstellt)), s.tage > 0 && [' · ', h('span', { class: s.alt && 'warnung' }, `${anzahl(s.tage, 'Tag', 'Tage')} alt`)]] : h('span', { class: 'warnung' }, 'noch keine geladen'))),
    h('tr', null, h('td', null, 'Inhalt'), h('td', null, s.erstellt ? `${s.produkte} Produkte${s.nichtAusgewertet ? `, ${anzahl(s.nichtAusgewertet, 'Meldung', 'Meldungen')} noch nicht ausgewertet` : ''}` : 'Ohne Liste sind bekannte Lücken nicht prüfbar.')))));
  zeichne(stand);
  const lade = async () => {
    ort.replaceChildren(h('p', { class: 'meldung', role: 'status' }, 'Die Liste wird geladen und geprüft …'));
    let neu;
    try { neu = await api('sicherheitsliste', 'POST'); }
    catch (e) { ort.replaceChildren(); throw e; }
    zeichne(neu);
    ort.replaceChildren(h('p', { class: 'meldung', role: 'status' }, `Geladen: Sicherheitsliste vom ${tag(neu.erstellt)}.`));
  };
  return h('section', { class: 'karte schmal', 'aria-label': 'Sicherheitsliste' }, h('h2', null, 'Sicherheitsliste'),
    h('p', { class: 'leise klein' }, `Bekannte Lücken und neuste Versionen von ${stand.produkte} Produkten. Die App lädt immer die ganze Liste und vergleicht auf diesem Gerät. Über Ihre Kunden wird nichts übertragen.`), inhalt,
    demo ? h('p', { class: 'meldung' }, 'Im Demo-Modus gilt eine erfundene Liste. Laden ist gesperrt.')
      : h('div', { class: 'reihe meldung' }, knopf('Neue Liste laden', e => versuche(ort, lade, e.currentTarget), 'haupt'), h('span', { class: 'leise klein' }, 'Lädt eine Datei von GitHub.')),
    ort, h('p', { class: 'leise klein meldung' }, 'Bewertete Akten ändern sich erst mit «Neu bewerten».'));
}

function bereichProgrammschwellen(g) {
  const ort = h('div'), speichern = h('button', { class: 'knopf haupt' }, 'Speichern');
  const feld = name => h('input', { type: 'number', min: 1, step: 1, value: g[name] });
  const luecken = feld('lueckenTage'), liste = feld('listeTage');
  return h('section', { class: 'karte schmal', 'aria-label': 'Schwellen für Programme' }, h('h2', null, 'Schwellen für Programme'), h('p', { class: 'leise klein' }, 'Erfahrungswerte fleXunite.'),
    h('form', { novalidate: true, submit: e => {
      e.preventDefault();
      versuche(ort, async () => {
        const werte = { lueckenTage: Number(luecken.value), listeTage: Number(liste.value) };
        if (!Object.values(werte).every(Number.isInteger)) throw new Error('Bitte ganze Zahlen eingeben.');
        await api('einstellungen/programme', 'PUT', werte);
        ort.replaceChildren(h('p', { class: 'meldung', role: 'status' }, 'Gespeichert.'));
      }, speichern);
    } }, h('label', { class: 'zahlfeld' }, h('span', null, 'Befund erst, wenn die Korrektur älter ist als'), luecken, h('span', { class: 'leise' }, 'Tage')),
      h('label', { class: 'zahlfeld' }, h('span', null, 'Liste gilt als alt nach'), liste, h('span', { class: 'leise' }, 'Tagen')),
      h('p', { class: 'leise klein meldung' }, 'Wird eine Lücke bereits ausgenutzt, gilt keine Frist.'), h('div', { class: 'reihe meldung' }, speichern)), ort);
}
