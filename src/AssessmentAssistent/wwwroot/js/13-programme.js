'use strict';

const LUECKEN_SOFORT = 3;

/** «1 Worker (CTX-W005), 2 Server». Namen helfen bei den wenigen. */
const systemtext = (z, p) => [['Worker', z.worker, p.worker], ['Server', z.server, p.server]].filter(([, namen]) => namen.length)
  .map(([rolle, namen, alle]) => namen.length * 2 > alle ? `${namen.length} ${rolle}` : `${namen.length} ${rolle} (${aufzaehlung(namen, 4)})`).join(', ');

async function seiteProgramme(_, id) {
  const [kopfdaten, p, applikationen] = await Promise.all(['kopf', 'programme', 'applikationen'].map(teil => api(`akten/${id}/${teil}`)));
  const menge = [p.worker > 0 && `${p.worker} Worker`, p.server > 0 && `${p.server} Server`].filter(Boolean).join(', ');
  const { akte } = kopfdaten, kopf = [aktenkopf(kopfdaten, 'systeme', 'Programme'), unterkopf('Programme', menge && [menge, `Daten vom ${datum(p.datenVom)}`, p.luecken && (p.listeVom ? `Sicherheitsliste vom ${tag(p.listeVom)}` : 'keine Sicherheitsliste')].filter(Boolean).join(' · '))];
  if (!p.luecken) return h('div', null, kopf, kopfdaten.offen === null ? ohneBewertung(kopfdaten) : h('p', { class: 'karte schmal' }, menge ? 'Diese Bewertung ist älter als die Prüfung der Programme. Bitte die Akte neu bewerten.' : 'Dafür fehlt ein gelesener Worker oder Server.'));
  const karte = (name, titel, a, zeichne) => auswertungskarte(akte, name, titel, a, x => zeichne(x, p, id));
  const luecken = karte('luecken', 'Bekannte Sicherheitslücken', p.luecken, lueckenkarte);
  if (!p.listeVom) luecken.append(h('p', { class: 'meldung' }, h('a', { href: '#/einstellungen' }, 'In den Einstellungen'), ' die Sicherheitsliste laden, danach die Akte neu bewerten.'));
  // Im Bericht sind es zwei Teile, hier eine Liste mit einem Häkchen
  return h('div', null, kopf, luecken, auswertungskarte(akte, ['nicht-geprueft', 'neuere-version'], 'Alle Applikationen dieses Kunden', { imBericht: p.nichtGeprueft.imBericht && p.neuereVersion.imBericht, teilweise: p.nichtGeprueft.imBericht !== p.neuereVersion.imBericht, luecken: [], inhalt: applikationen },
    zeilen => applikationenDerAkte(zeilen, p, p.nichtGeprueft.inhalt.ohneUpdates)));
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

/** Karte in der Kundenakte */
function programmkarte([p, applikationen], id) {
  const zeile = (name, titel, a, fasse) => aktenzeile(id, 'programme', name, titel, a, fasse);
  return h('section', { class: 'karte breit', 'aria-label': 'Programme' }, h('h2', null, h('a', { href: `#/akte/${id}/programme` }, 'Programme')), h('div', { class: 'zeilen' },
    zeile('luecken', 'Bekannte Sicherheitslücken', p.luecken, l => l.offen.length ? [`${anzahl(l.offen.length, 'Programm', 'Programme')}${l.offen.some(z => !z.schwere) ? `, ${l.offen.filter(z => !z.schwere).length} noch in der Frist` : ''}`, l.offen.some(z => z.schwere), aufzaehlung(l.offen.map(z => z.name), 4)] : [l.geprueft ? 'keine gefunden' : 'nicht prüfbar', false, null]),
    zeile('nicht-geprueft', 'Nicht prüfbar', p.nichtGeprueft, () => [anzahl(applikationen.filter(istNichtPruefbar).length, 'Applikation', 'Applikationen'), false, null]),
    aktenzeile(id, 'programme', 'nicht-geprueft', 'Neuere Version vorhanden', p.neuereVersion, n => [new Set(n.map(z => z.name)).size, false, null])));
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
  return h('section', { class: 'karte schmal', 'aria-label': 'Schwellen für Programme' }, h('h2', null, 'Schwellen für Programme'), h('p', { class: 'leise klein' }, 'Erfahrungswerte fleXunite.'),
    zahlenformular({ lueckenTage: ['Befund erst, wenn die Korrektur älter ist als', g.lueckenTage, 'Tage', 3650], listeTage: ['Liste gilt als alt nach', g.listeTage, 'Tagen', 3650] },
      werte => api('einstellungen/programme', 'PUT', werte), h('p', { class: 'leise klein meldung' }, 'Wird eine Lücke bereits ausgenutzt, gilt keine Frist.')));
}
