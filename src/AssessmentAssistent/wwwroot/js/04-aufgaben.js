'use strict';

// «Befunde» zusammengefasst: Abweichungen nach Aufgabe, «Nicht prüfbar» nach Grund

const befundeZu = (aufgabe, b) => aufgabe.regelIds.map(id => b.befunde.find(x => x.regel.id === id)).filter(Boolean);
const aufwandtext = a => a.aufwand ? `Aufwand ${AUFWAND[a.aufwand]}` : 'Aufwand offen';
const stufenzeichen = s => h('span', { class: `schwere nurform ${SCHWERE[s]}`, title: SCHWERE[s] }, SCHWERE[s]);

function aufgabenansicht(f, ziel, b, akte) {
  const aufgaben = b.aufgaben.filter(a => befundeZu(a, b).some(f.passt));
  if (b.aufgaben.length && !aufgaben.length) return h('p', { class: 'karte schmal' }, 'Keine Aufgabe mit diesem Filter.');
  if (!b.aufgaben.length) return h('div', { class: 'karte schmal' }, h('p', null, b.befunde.some(x => ['Erfuellt', 'Abweichend'].includes(x.status)) ? 'Keine offenen Abweichungen.' : 'Es liess sich nichts prüfen.'), behobenenliste(b, akte));
  const aktiv = aufgaben.find(a => a.id === f.aufgabe) ?? aufgaben[0], passende = a => befundeZu(a, b).filter(f.passt), eigene = passende(aktiv);
  const menge = a => passende(a).length < a.regelIds.length ? `${passende(a).length} von ${a.regelIds.length} Befunden` : anzahl(a.regelIds.length, 'Befund', 'Befunde');
  const eintrag = a => h('li', null, h('a', { href: '#' + ziel({ aufgabe: a.id }), 'aria-current': a === aktiv && 'true' }, h('div', { class: 'titel' }, a.titel),
    h('div', { class: 'angaben' }, schwere(a.schwere), h('span', { class: 'leise' }, menge(a)), h('span', { class: 'leise' }, aufwandtext(a)))),
  a === aktiv && eigene.length > 1 && h('ul', { class: 'darin', 'aria-label': `Befunde zu ${a.titel}` }, eigene.map(x => h('li', null, h('a', { href: '#' + ziel({ ansicht: 'einzeln', befund: x.regel.id }) }, stufenzeichen(x.regel.schwere), h('span', null, x.titel))))));
  return h('div', { class: 'zweispaltig' }, h('div', { class: 'spalte1' }, gespraechszeile(akte, b), h('ul', { class: 'karte liste', 'aria-label': 'Aufgaben' }, aufgaben.map(eintrag)), behobenenliste(b, akte)),
    eigene.length === 1 ? befund(eigene[0], akte, b) : aufgabenkarte(aktiv, eigene, akte.id, menge(aktiv)));
}

function aufgabenkarte(a, eigene, id, menge) {
  return h('section', { class: 'karte befund', 'aria-label': 'Aufgabe' }, h('div', { class: 'reihe' }, schwere(a.schwere), h('span', { class: 'leise' }, `${menge} · ${aufwandtext(a)}`)), h('h2', null, a.titel),
    h('div', { class: 'ereignis' }, h('h3', null, 'Diese Befunde sind danach erledigt'), aufgabentabelle(eigene, id), h('h3', null, 'Nächste Schritte'), schrittliste(a.schritte),
      h('p', { class: 'leise klein' }, 'Reihenfolge und Aufwand: Erfahrungswert fleXunite')));
}

/** «5 Worker, 1 Server», ohne Rolle «3 Systeme» */
function betroffeneKurz(x) {
  const rollen = ['Worker', 'Server'].map(r => [r, x.einzeln.filter(e => e.status === 'Abweichend' && e.rolle === r).length]).filter(([, n]) => n);
  return rollen.length ? rollen.map(([r, n]) => `${n} ${r}`).join(', ') : anzahl(x.betroffen, 'System', 'Systeme');
}

function aufgabentabelle(eigene, id) {
  const ansehen = x => h('a', { href: befundadresse(id, { befund: x.regel.id }), 'aria-label': `Befund «${x.titel}» ansehen` }, 'ansehen');
  const programme = eigene.every(x => x.regel.programm), mitWert = eigene.every(x => x.regel.programm || x.regel.pruefung);
  const spalten = programme ? ['Schwere', 'Programm', 'Gelesen', 'Behoben ab', 'Systeme', 'Befund'] : mitWert ? ['Schwere', 'Einstellung', 'Heute', 'Soll', 'Befund'] : ['Schwere', 'Was', 'Systeme', 'Befund'];
  const felder = x => programme ? [h('b', null, kurzname(x)), x.gelesen, x.behobenAb || '–', betroffeneKurz(x)]
    : mitWert ? [[h('b', null, kurzname(x)), technisch(x)], h('b', { class: 'heute' }, x.gelesenWorte || x.gelesen || 'nicht gesetzt'), [x.sollWorte ?? `ab ${x.behobenAb || '–'}`, x.regel.erfahrungswert && h('div', { class: 'leise klein' }, 'Erfahrungswert fleXunite')]]
    : [h('b', null, x.titel), betroffeneKurz(x)];
  const mitAnleitung = eigene.some(x => x.fortschritt || x.kontrolle);
  if (mitAnleitung) spalten.splice(-1, 0, 'Anleitung');
  return ereignistabelle('Befunde der Aufgabe', spalten, eigene.map(x => ({ felder: [schwere(x.regel.schwere), ...felder(x), ...(mitAnleitung ? [fortschrittsfeld(x) || '–'] : []), ansehen(x)] })));
}

/** Jede Regel steht genau einmal, beim Grund mit den meisten Systemen. */
function gruendeansicht(f, b, akte) {
  const gruende = b.gruende.map(g => ({ ...g, regelIds: g.regelIds.filter(id => b.befunde.some(x => x.regel.id === id && ergebnis(x) === f.status && f.passt(x))) })).filter(g => g.regelIds.length);
  if (!gruende.length && b.gruende.length) return h('p', { class: 'karte schmal' }, 'Keine Befunde mit diesem Filter.');
  if (!gruende.length) return h('p', { class: 'karte schmal' }, 'Alles liess sich prüfen.');
  const gruppe = (titel, liste) => liste.length > 0 && h('section', { 'aria-label': titel }, h('div', { class: 'reihe abschnittkopf' }, h('h2', null, titel),
    h('span', { class: 'leise' }, `${anzahl(liste.length, 'Grund', 'Gründe')}, ${anzahl(liste.reduce((n, g) => n + g.regelIds.length, 0), 'Regel', 'Regeln')}`)), h('div', { class: 'karte gruende' }, liste.map(g => grundzeile(g, b, akte))));
  const art = a => gruende.filter(g => g.art === a);
  return h('div', null, gruppe('Mit einem Schritt lösbar', gruende.filter(g => !['FslogixFehlt', 'Weitere'].includes(g.art))), gruppe('Vielleicht nichts zu tun', art('FslogixFehlt')), gruppe('Weitere Gründe', art('Weitere')));
}

function grundzeile(g, b, akte) {
  const regeln = g.regelIds.map(id => b.befunde.find(x => x.regel.id === id)).filter(Boolean), anleitung = h('div', { hidden: true }, protokollanleitung());
  const zeigen = knopf('Anleitung', () => { anleitung.hidden = !anleitung.hidden; zeigen.setAttribute('aria-expanded', String(!anleitung.hidden)); });
  zeigen.setAttribute('aria-expanded', 'false');
  const tun = g.ziel === 'Anleitung' ? zeigen : akte.stand === 'Abgeschlossen' ? '' : g.ziel === 'Import' ? verweis('ZIP importieren', `#/import?akte=${akte.id}`) : g.ziel === 'Sicherheitsliste' ? verweis('Einstellungen', '#/einstellungen') : '';
  return h('article', { class: 'grund', 'aria-label': g.titel }, h('div', { class: 'menge' }, h('b', null, g.regelIds.length), ' ', h('span', { class: 'leise klein' }, g.regelIds.length === 1 ? 'Regel' : 'Regeln')),
    h('div', { class: 'inhalt' }, h('h3', null, g.titel), g.schritt && h('p', null, g.schritt), g.systeme.length > 0 && h('p', { class: 'leise klein' }, `Betrifft ${aufzaehlung(namensreihen(g.systeme), 5)}`), g.ziel === 'Anleitung' && anleitung,
      h('details', { class: 'klein' }, h('summary', { class: 'leise' }, regeln.length === 1 ? '1 Regel anzeigen' : `${regeln.length} Regeln anzeigen`),
        h('ul', null, regeln.map(x => h('li', null, h('a', { href: befundadresse(akte.id, { status: ergebnis(x), befund: x.regel.id }) }, kurzname(x)), h('span', { class: 'leise' }, ` ${x.regel.id}`)))))), tun);
}
