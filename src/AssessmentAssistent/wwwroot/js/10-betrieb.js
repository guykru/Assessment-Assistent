'use strict';

const dezimal = z => String(Math.round(z * 10) / 10).replace('.', ',');
/** Windows nennt die Dauer der Gruppenrichtlinien in ganzen Sekunden, 0 heisst dort nicht «sofort». */
const sekundentext = z => z <= 0 ? 'unter 1 s' : `${dezimal(z)} s`;
const tausend = n => String(n).replace(/\B(?=(\d{3})+$)/g, '’');
const prozent = z => `${Math.round(z)} %`;
/** Abgerundet: 19,9 % sollen nicht als «20 % frei» und zugleich als «unter 20 %» dastehen. */
const freitext = c => `${Math.floor(c.freiProzent)} % frei`;
const speichermenge = (frei, gesamt) => gesamt >= 1024 ? `${dezimal(frei / 1024)} von ${dezimal(gesamt / 1024)} TB` : `${dezimal(frei)} von ${dezimal(gesamt)} GB`;

async function seiteBetrieb(_, id) {
  const [kopfdaten, b] = await Promise.all([api(`akten/${id}/kopf`), api(`akten/${id}/betrieb`)]);
  const { akte } = kopfdaten, kopf = [aktenkopf(kopfdaten, 'systeme', 'Betrieb'), unterkopf('Betrieb')];
  if (!b.vorhanden) return h('div', null, kopf, h('div', { class: 'karte schmal' }, h('p', null, 'Dafür fehlt ein gelesener Verwaltungsserver.'),
    h('p', { class: 'leise' }, 'Beim Start des Sammlers gehören dazu der Name eines Delivery Controllers und die Freigabe der FSLogix-Container.')));
  const karte = (name, titel, a, zeichne) => auswertungskarte(akte, name, titel, a, x => zeichne(x, b));
  return h('div', null, kopf,
    h('div', { class: 'spalten zwei' }, karte('anmeldung', 'Anmeldedauer', b.anmeldung, anmeldedauer), karte('container', 'FSLogix-Container', b.container, container)),
    karte('fehlschlaege', 'Fehlgeschlagene Verbindungen', b.fehlschlaege, fehlschlaege),
    karte('auslastung', 'Auslastung', b.auslastung, auslastung));
}

/** Jede Karte nennt ihren eigenen Zeitraum: Citrix behält Anmeldungen und Auslastung verschieden lang. */
const zeitraum = x => x.von && x.bis && h('p', { class: 'leise klein' }, `Citrix-Daten vom ${datum(x.von)} bis ${datum(x.bis)}`);

function anmeldedauer(a, { grenzwerte, quellen }) {
  const laengste = Math.max(...a.phasen.map(p => p.sekunden ?? 0));
  const balken = p => {
    const strich = h('span', { class: 'strich' });
    strich.style.width = `${p.sekunden / laengste * 100}%`;
    return h('div', { class: 'balken' }, h('span', null, p.name), p.sekunden === null ? h('span', { class: 'leise' }, 'keine Werte')
      : h('span', { class: 'bahn' }, laengste > 0 && strich, h('span', null, sekundentext(p.sekunden))));
  };
  return [zeitraum(a), h('p', { class: 'meldung' }, h('span', { class: 'kennzahl ' + (a.auffaellig ? 'warnung' : '') }, sekundentext(a.median)), ' ',
    a.nurGruppenrichtlinien ? `für die Gruppenrichtlinien, mittlerer Worker, ${tausend(a.anzahl)} Anmeldungen` : `Median aus ${tausend(a.anzahl)} Anmeldungen`),
  h('p', { class: 'leise' }, a.langsamste10 > 0 && `Jede zehnte dauert länger als ${dezimal(a.langsamste10)} s. `, a.laengste && ['Am längsten dauert: ', h('b', { class: 'hell' }, a.laengste), '.']),
  h('div', { class: 'meldung' }, a.phasen.map(balken)),
  h('p', { class: 'leise klein meldung' }, a.nurGruppenrichtlinien ? 'Gezeigt sind die Erweiterungen der Gruppenrichtlinien. ' : ['Die Phasen laufen teils gleichzeitig, ihre Summe entspricht nicht der Gesamtdauer. ', herstellerquelle(quellen.phasen), '. '],
    `Auffällig ab ${grenzwerte.anmeldungSekunden} s, Erfahrungswert fleXunite.`)];
}

function fehlschlaege(f, { fehlschlaegeAb: ab, quellen }) {
  const anteil = z => z === null ? h('span', { class: 'leise' }, 'keine Angabe') : h('span', { class: z > ab && 'warnung' }, `${dezimal(z)} %`);
  const menge = f.gesamt === null ? `${tausend(f.gescheitert)} Verbindungen gescheitert, der Anteil fehlt` : `${tausend(f.gescheitert)} von ${tausend(f.gesamt)} Verbindungen gescheitert`;
  return [zeitraum(f), h('p', { class: 'meldung' }, f.anteilProzent !== null && [h('span', { class: 'kennzahl ' + (f.auffaellig ? 'warnung' : '') }, `${dezimal(f.anteilProzent)} %`), ' '], menge),
    f.gesamt !== null && f.anteilProzent === null && h('p', { class: 'leise' }, 'Zu wenige Verbindungen für einen Anteil.'),
    f.ursachen.length > 0 && [h('p', { class: 'leise' }, 'Am häufigsten: ', h('b', { class: 'hell' }, f.ursachen[0].name), '.'),
      tabelle(['Ursache', 'Anzahl', 'Zuletzt', 'Zuerst prüfen'], f.ursachen.map(u => [u.name, tausend(u.anzahl), u.letztes ? datum(u.letztes) : '', u.pruefen])),
      tabelle(['Bereitstellungsgruppe', 'Gescheitert', 'Anteil', 'Häufigste Ursache'], f.gruppen.map(g => [g.name, tausend(g.gescheitert), anteil(g.anteilProzent), g.haeufigste]))],
    h('p', { class: 'leise klein meldung' }, `Tageswerte aus dem Citrix Monitor Service, ohne angefangene Tage. ${f.abgebrochen > 0 ? `${anzahl(f.abgebrochen, 'Abbruch', 'Abbrüche')} durch Benutzer nicht mitgezählt. ` : ''}Wiederverbindungen zählt Citrix nicht als Anmeldung, der Anteil ist eine Näherung. `,
      herstellerquelle(quellen.fehlschlaege), `. Auffällig über ${ab} %, Erfahrungswert fleXunite.`)];
}

function container(c, { quellen }) {
  const zeile = (titel, zusatz, wert) => h('div', { class: 'zeile' }, h('span', null, titel, h('span', { class: 'leise klein' }, zusatz)), h('span', { class: typeof wert === 'number' ? 'kennzahl klein' : 'leise' }, wert));
  return [c.freiProzent === null ? h('p', { class: 'meldung leise' }, 'Freier Platz nicht gelesen')
    : [h('p', { class: 'meldung' }, h('span', { class: 'kennzahl' }, freitext(c)), ' ', c.wenigPlatz && h('span', { class: 'warnung' }, 'unter 20 %')),
      h('p', { class: 'leise' }, `${speichermenge(c.freiGB, c.gesamtGB)}. Microsoft empfiehlt unter 20 % einen Alarm.`)],
  h('table', { class: 'meldung' }, h('thead', null, h('tr', null, h('th', { scope: 'col' }, 'Grösse'), h('th', { scope: 'col', class: 'zahl' }, 'Anzahl'))),
    h('tbody', null, c.klassen.map(k => h('tr', null, h('td', null, k.name), h('td', { class: 'zahl' }, tausend(k.anzahl)))),
      h('tr', null, h('td', null, h('b', null, 'Alle Container')), h('td', { class: 'zahl' }, h('b', null, tausend(c.anzahl)))))),
  h('div', { class: 'zeilen' }, zeile('Ohne Änderung seit 90 Tagen', 'lange nicht benutzt', c.ohne90Tage),
    c.verwaist !== null && c.keinesPruefbar ? zeile('Konto existiert nicht mehr', 'Kein Konto liess sich prüfen', 'nicht prüfbar') : c.verwaist === null ? zeile('Konto existiert nicht mehr', 'Das Verzeichnis hat nicht geantwortet', 'nicht geprüft')
      : zeile('Konto existiert nicht mehr', [`verwaist, zusammen ${dezimal(c.verwaistGB ?? 0)} GB`, c.kontoNichtPruefbar > 0 && `. Bei ${tausend(c.kontoNichtPruefbar)} nicht prüfbar`], c.verwaist)),
  h('p', { class: 'leise klein meldung' }, herstellerquelle(quellen.container), '. Einteilung nach Grösse und 90 Tage: Erfahrungswert fleXunite.')];
}

function auslastung({ gruppen, stunden, einzelplaetze, ...zeit }, { grenzwerte: { auslastungProzent: schwelle } }) {
  const wert = (z, worker) => z === null ? h('span', { class: 'leise' }, 'keine Werte') : [h('span', { class: z >= schwelle && 'warnung' }, prozent(z)), ` (${worker})`];
  return [zeitraum(zeit), h('p', { class: 'legende leise klein' }, h('span', null, h('i', { class: 'hoch' }), 'höchster Wert eines Workers'), h('span', null, h('i', { class: 'mitte' }), 'Mittel aller Worker')),
    h('div', { class: 'kurven' }, kurve('CPU', stunden.map(s => [s.cpuMax, s.cpuMittel]), schwelle), kurve('Speicher', stunden.map(s => [s.speicherMax, s.speicherMittel]), schwelle)),
    tabelle(['Bereitstellungsgruppe', 'Worker', 'Sitzungen je Worker, höchstens', 'CPU, höchster Stundenwert', 'Speicher, höchster Stundenwert'],
      gruppen.map(g => [g.name, g.worker, g.sitzungenMax ?? '', wert(g.cpuMax, g.cpuWorker), wert(g.speicherMax, g.speicherWorker)])),
    h('p', { class: 'leise klein meldung' }, `Stundenwerte aus dem Citrix Monitor Service. ${einzelplaetze > 0 ? `Dazu ${anzahl(einzelplaetze, 'persönlicher Arbeitsplatz', 'persönliche Arbeitsplätze')}, nur gezählt. ` : ''}Auffällig ab ${schwelle} %, Erfahrungswert fleXunite.`)];
}

function svg(name, angaben, ...kinder) {
  const el = document.createElementNS('http://www.w3.org/2000/svg', name);
  for (const [k, w] of Object.entries(angaben)) el.setAttribute(k, w);
  el.append(...kinder.flat());
  return el;
}

/** Zwei Linien über 24 Stunden. Stunden ohne Werte unterbrechen die Linie. Maus und Pfeiltasten nennen die Werte einer Stunde.
 * @param werte je Stunde [höchster Wert, Mittel], null heisst «keine Werte» */
function kurve(titel, werte, schwelle) {
  const [breite, hoehe, links, rechts, oben, unten] = [500, 190, 34, 96, 12, 24];
  const x = stunde => links + (breite - links - rechts) * stunde / 23, y = z => oben + (hoehe - oben - unten) * (1 - z / 100);
  const linie = (nr, art) => {
    const stuecke = [[]];
    werte.forEach((w, i) => w[nr] === null ? stuecke.push([]) : stuecke.at(-1).push([x(i), y(w[nr])]));
    return stuecke.filter(s => s.length).map(s => s.length === 1 ? svg('circle', { class: art, cx: s[0][0], cy: s[0][1], r: 2.5 }) : svg('polyline', { class: art, points: s.map(p => p.map(z => z.toFixed(1)).join()).join(' ') }));
  };
  const spitze = werte.reduce((bis, w, i) => w[0] !== null && (bis < 0 || w[0] > werte[bis][0]) ? i : bis, -1);
  const zeiger = svg('line', { class: 'zeiger', y1: oben, y2: hoehe - unten }), punkte = [svg('circle', { class: 'punkt hoch', r: 4.5 }), svg('circle', { class: 'punkt mitte', r: 4.5 })];
  const bild = svg('svg', { viewBox: `0 0 ${breite} ${hoehe}`, tabindex: 0, role: 'slider', 'aria-label': `${titel} nach Stunde des Tages`, 'aria-valuemin': 0, 'aria-valuemax': 23 },
    [0, 50, 100].map(z => [svg('line', { class: 'gitter', x1: links, x2: breite - rechts, y1: y(z), y2: y(z) }), svg('text', { x: links - 6, y: y(z) + 4, 'text-anchor': 'end' }, z)]).flat(),
    [0, 6, 12, 18, 23].map(s => svg('text', { x: x(s), y: hoehe - 6, 'text-anchor': 'middle' }, String(s).padStart(2, '0'))),
    svg('line', { class: 'schwelle', x1: links, x2: breite - rechts, y1: y(schwelle), y2: y(schwelle) }), svg('text', { x: breite - rechts + 6, y: y(schwelle) + 4 }, `Schwelle ${schwelle}`),
    zeiger, linie(1, 'mitte'), linie(0, 'hoch'), punkte);
  const lesart = h('p', { class: 'leise klein' });
  let stunde = Math.max(spitze, 0);
  // In Ruhe ist nur die Spitze markiert
  const zeige = (neu, ruhe = false) => {
    stunde = Math.min(23, Math.max(0, neu));
    const [hoch, mitte] = werte[stunde], text = `${stunde} Uhr: ${hoch === null && mitte === null ? 'keine Werte' : `höchster Wert ${hoch === null ? 'fehlt' : prozent(hoch)}, Mittel ${mitte === null ? 'fehlt' : prozent(mitte)}`}`;
    bild.setAttribute('aria-valuenow', stunde);
    bild.setAttribute('aria-valuetext', text);
    lesart.textContent = ruhe ? 'Werte je Stunde: mit der Maus oder den Pfeiltasten' : text;
    zeiger.setAttribute('x1', x(stunde));
    zeiger.setAttribute('x2', x(stunde));
    zeiger.style.display = ruhe ? 'none' : '';
    [hoch, mitte].forEach((z, i) => {
      punkte[i].style.display = z === null || (ruhe && i === 1) ? 'none' : '';
      if (z !== null) { punkte[i].setAttribute('cx', x(stunde)); punkte[i].setAttribute('cy', y(z)); }
    });
  };
  const inRuhe = () => zeige(spitze, true);
  bild.addEventListener('pointermove', e => {
    const r = bild.getBoundingClientRect();
    zeige(Math.round(((e.clientX - r.left) / r.width * breite - links) / (breite - links - rechts) * 23));
  });
  bild.addEventListener('pointerleave', () => { if (document.activeElement !== bild) inRuhe(); });
  bild.addEventListener('focus', () => zeige(stunde));
  bild.addEventListener('blur', inRuhe);
  bild.addEventListener('keydown', e => {
    const ziel = { ArrowRight: stunde + 1, ArrowUp: stunde + 1, ArrowLeft: stunde - 1, ArrowDown: stunde - 1, Home: 0, End: 23 }[e.key];
    if (ziel === undefined) return;
    e.preventDefault();
    zeige(ziel);
  });
  inRuhe();
  return h('div', { class: 'kurve' }, h('p', null, h('b', null, titel), h('span', { class: 'leise klein' }, ' in Prozent, nach Stunde des Tages')), bild, lesart);
}

/** Karte in der Kundenakte, wie «Umgebung» */
function betriebskarte(b, id) {
  return h('section', { class: 'karte breit', 'aria-label': 'Betrieb' }, h('h2', null, h('a', { href: `#/akte/${id}/betrieb` }, 'Betrieb')), h('div', { class: 'zeilen' },
    aktenzeile(id, 'betrieb', 'anmeldung', 'Anmeldedauer', b.anmeldung, a => {
      const p = a.phasen.find(x => x.name === a.laengste);
      return [sekundentext(a.median), a.auffaellig, [a.nurGruppenrichtlinien && 'nur Gruppenrichtlinien', p && `am längsten: ${p.name}, ${sekundentext(p.sekunden)}`].filter(Boolean).join(', ')];
    }),
    aktenzeile(id, 'betrieb', 'fehlschlaege', 'Fehlgeschlagene Verbindungen', b.fehlschlaege, f =>
      [f.anteilProzent !== null ? `${dezimal(f.anteilProzent)} %` : f.gescheitert ? tausend(f.gescheitert) : 'keine', f.auffaellig, f.ursachen.length > 0 && `am häufigsten: ${f.ursachen[0].name}`]),
    aktenzeile(id, 'betrieb', 'auslastung', 'Auslastung', b.auslastung, ({ gruppen }) => {
      const werte = gruppen.flatMap(g => [['CPU', g.cpuMax, g.cpuWorker], ['Speicher', g.speicherMax, g.speicherWorker]]).filter(w => w[1] !== null).sort((x, y) => y[1] - x[1]);
      return werte.length ? [`${prozent(werte[0][1])} in der Spitze`, werte[0][1] >= b.grenzwerte.auslastungProzent, `${werte[0][0]} auf ${werte[0][2]}`] : ['keine Werte', false, null];
    }),
    aktenzeile(id, 'betrieb', 'container', 'FSLogix-Container', b.container, c =>
      [c.freiProzent === null ? 'freier Platz unbekannt' : freitext(c), c.wenigPlatz, `${tausend(c.anzahl)} Container, ${c.verwaist === null ? 'Konten nicht geprüft' : c.keinesPruefbar ? 'Konten nicht prüfbar' : `${tausend(c.verwaist)} verwaist${c.kontoNichtPruefbar > 0 ? `, ${tausend(c.kontoNichtPruefbar)} nicht prüfbar` : ''}`}`])));
}
