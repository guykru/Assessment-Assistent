'use strict';

// Eigenes Fenster für das Kundengespräch. Fragt nur nach dieser einen Akte und führt nirgends hin: kein Menü, keine Verweise.

function praesentationsbefund(b, i) {
  return h('section', { class: `karte oben ${SCHWERE[b.schwere]}`, 'aria-label': b.titel },
    h('div', { class: 'reihe' }, schwere(b.schwere), h('span', { class: 'dehnen' }), h('span', { class: 'leise' }, BEREICH[b.bereich])),
    h('h2', null, `${i + 1}. ${b.titel}`), h('p', { class: 'text' }, b.begruendung),
    h('div', { class: 'tun' }, h('div', null, h('b', null, 'Was zu tun ist'), h('p', { class: 'text' }, b.massnahme))),
    b.erfahrungswert && h('p', { class: 'leise klein meldung' }, 'Vorgabe: Erfahrungswert fleXunite'));
}

function praesentationsbereiche(bereiche) {
  const spalten = { hoch: 'Hoch', mittel: 'Mittel', tief: 'Tief', nichtPruefbar: 'Nicht prüfbar', erfuellt: 'Erfüllt' };
  const art = feld => feld === 'nichtPruefbar' && 'luecke';
  return h('section', { class: 'karte', 'aria-label': 'Bereiche' }, h('table', { class: 'zahlen' },
    h('thead', null, h('tr', null, h('th', { scope: 'col' }, 'Bereich'), Object.entries(spalten).map(([feld, t]) => h('th', { scope: 'col', class: art(feld) }, t)))),
    h('tbody', null, bereiche.filter(z => z.zahlen && z.gelesen).map(z => h('tr', null, h('th', { scope: 'row' }, BEREICH[z.bereich]),
      Object.keys(spalten).map(feld => h('td', { class: art(feld) }, z.zahlen[feld])))))),
  Object.values(bereichsluecken(bereiche)).filter(Boolean).map(t => h('p', { class: 'leise klein meldung' }, t)));
}

function praesentationsstabilitaet(s) {
  return h('section', { class: 'karte', 'aria-label': 'Stabilität' }, h('h2', null, 'Stabilität'),
    s ? [h('p', { class: 'leise klein' }, `${s.worker} Worker · ${anzahl(s.tageGewaehlt, 'Tag', 'Tage')}${s.verlauf ? `, ${s.verlauf.text}` : ''}`),
      kuerzer(s) && h('p', { class: 'leise klein' }, kuerzer(s)),
      s.oben.length ? [h('div', { class: 'zeilen' }, s.oben.map(o => h('div', { class: 'zeile' }, h('span', null, o.text), h('b', null, o.anzahl)))), s.offen && h('p', { class: 'meldung' }, s.offen)]
        : h('p', { class: 'meldung' }, s.ruhig),
      h('p', { class: 'leise klein meldung' }, `${schwellentext(s.schwellen)}, Erfahrungswert fleXunite`)]
      : h('p', { class: 'leise meldung' }, 'Keine Ereignisse gelesen.'));
}

function zeichnePraesentation(p) {
  document.title = `${p.kunde} · Präsentation`;
  document.getElementById('kopf').replaceChildren(h('img', { src: 'bilder/logo-hell.png', alt: 'fleXunite' }), h('h1', null, p.kunde),
    h('span', { class: 'leise' }, `Daten vom ${datum(p.datenVom)} · Regelstand ${p.regelstand}`), h('span', { class: 'dehnen' }), knopf('Präsentation beenden', beendePraesentation));
  document.getElementById('praesentation').replaceChildren(h('h2', null, 'Die wichtigsten Befunde'),
    p.befunde.length ? h('div', { class: 'befunde' }, p.befunde.map(praesentationsbefund)) : h('p', { class: 'karte meldung' }, ohneBefund(p.bereiche.map(z => z.zahlen))),
    h('div', { class: 'unten' }, praesentationsbereiche(p.bereiche), h('div', null, praesentationsstabilitaet(p.stabilitaet),
      p.akzeptiert.length > 0 && h('section', { class: 'karte', 'aria-label': 'Bewusst akzeptiert' }, h('h2', null, 'Bewusst akzeptiert'),
        p.akzeptiert.map(a => h('div', { class: 'meldung' }, schwere(a.schwere), h('p', null, h('b', null, a.titel)), h('p', { class: 'leise text' }, `Begründung: ${a.weil}`)))))));
}

function beendePraesentation() {
  // Ein Fenster, das nicht die App geöffnet hat, lässt der Browser offen. Dann soll wenigstens nichts mehr darin stehen.
  document.getElementById('kopf').replaceChildren();
  document.getElementById('praesentation').replaceChildren(h('p', null, 'Die Präsentation ist beendet. Dieses Fenster lässt sich schliessen.'));
  document.title = 'Präsentation';
  window.close();
}

window.addEventListener('keydown', e => { if (e.key === 'Escape' && document.getElementById('kopf').childElementCount) beendePraesentation(); });

async function praesentiere() {
  const [, id, eigener] = location.hash.match(/^#(\d+)\/([\w-]+)$/) ?? [];
  if (!id) throw new Error('Bitte öffnen Sie die Präsentation in der Kundenakte.');
  const zustand = await api('zustand');
  // Dieselbe Nummer meint in der Demo einen anderen Kunden als im echten Bestand.
  if (zustand.bestand !== eigener) throw new Error('Der Demo-Modus wurde umgeschaltet. Bitte öffnen Sie die Präsentation neu in der Kundenakte.');
  bestand = eigener;
  const inhalt = await api(`akten/${id}/praesentation`);
  if (zustand.demo) document.getElementById('band').replaceChildren(h('b', null, 'DEMO'), h('span', null, 'Alle Namen, Firmen und Zahlen sind erfunden.'));
  zeichnePraesentation(inhalt);
}

praesentiere().catch(e => document.getElementById('praesentation').replaceChildren(fehlertext(e.message)));
