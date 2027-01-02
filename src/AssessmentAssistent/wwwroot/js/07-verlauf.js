'use strict';

/* Ereignisse aus mehreren Abenden. Ein Tag, an dem nichts gelesen ist, zeigt «–» und nie 0: Er sagt nichts. */

const WOCHENTAG = ['So', 'Mo', 'Di', 'Mi', 'Do', 'Fr', 'Sa'];
const wochentag = tag => new Date(tag + 'T00:00:00Z').getUTCDay();
/** «2026-12-05» wird «5.12.» */
const kurztag = tag => `${Number(tag.slice(8))}.${Number(tag.slice(5, 7))}.`;
const tagkopf = tage => tage.map(t => h('th', { scope: 'col', class: 'tag' + ([0, 6].includes(wochentag(t)) ? ' frei' : '') }, WOCHENTAG[wochentag(t)], h('br'), kurztag(t)));
/** Vier Stufen, gemessen am stärksten Tag derselben Zeile */
const feldstufe = (n, hoechste) => 'feld s' + Math.ceil(n / hoechste * 4);

const verlaufstitel = v => `${kurztag(v.tage[0])} bis ${datum(v.tage.at(-1))}, aus ${v.abende} Abenden zusammengezählt`;

/** Gilt für die ganze Akte, auch für Befunde und Bericht */
function zeitraumwahl(v, akte) {
  const ort = h('div'), offen = akte.stand !== 'Abgeschlossen';
  return h('div', null, h('div', { class: 'reihe meldung', role: 'group', 'aria-label': 'Zeitraum' }, [7, 14, 30].map(tage => h('button', {
    type: 'button', class: 'knopf', 'aria-pressed': String(tage === v.zeitraum), 'aria-current': tage === v.zeitraum && 'true', disabled: !offen && tage !== v.zeitraum,
    click: e => tage !== v.zeitraum && versuche(ort, async () => {
      await api(`akten/${akte.id}/zeitraum`, 'PUT', { tage });
      await zeige();
      [...document.querySelectorAll('[aria-label=Zeitraum] button')].find(k => k.getAttribute('aria-pressed') === 'true')?.focus();
    }, e.currentTarget),
  }, `Letzte ${tage} Tage`))), ort);
}

/** @param a Zeile aus «Auffällig» der Seite, dazu passend die Zahlen je Tag */
function auffaelligProTag(liste, v, wort, zelle) {
  const systeme = v.gelesen.filter(g => g.rolle === wort), gelesen = v.tage.filter(t => systeme.some(g => t in g.stunden));
  const zeile = a => {
    const z = v.zeilen.find(x => x.regelId === a.regelId && x.programm === a.programm && x.modul === a.modul) ?? { jeTag: {}, ohneTag: a.anzahl };
    const hoechste = Math.max(1, ...Object.values(z.jeTag)), tage = gelesen.filter(t => z.jeTag[t]), davor = gelesen.indexOf(tage[0]);
    const wann = !tage.length ? '' : davor >= 7 ? `zum ersten Mal am ${kurztag(tage[0])}` : `an ${tage.length} von ${gelesen.length} gelesenen Tagen`;
    return h('tr', null, zelle(a, [wann, z.ohneTag > 0 && `${z.ohneTag}-mal ohne bekannten Tag`].filter(Boolean).join(', ')),
      v.tage.map(t => h('td', { class: 'tag' }, z.jeTag[t] ? h('span', { class: feldstufe(z.jeTag[t], hoechste) }, z.jeTag[t]) : gelesen.includes(t) ? h('span', { class: 'leise' }, '0') : h('span', { class: 'leise', title: 'Nicht gelesen' }, '–'))),
      zahlfeld(a.anzahl), zahlfeld(a.worker));
  };
  return breiteTabelle(`Auffällig pro Tag, ${wort}`, h('tr', null, h('th', { scope: 'col' }, 'Ereignis'), tagkopf(v.tage), zahlkopf('Anzahl'), zahlkopf(wort)), liste.map(zeile));
}

/** Die neusten Tage stehen rechts. Passt nicht alles hinein, beginnt die Tabelle dort. */
function breiteTabelle(name, kopf, zeilen) {
  const ort = h('div', { class: 'breitetabelle meldung', role: 'group', 'aria-label': name, tabindex: '0' }, h('table', { class: 'tage' }, h('thead', null, kopf), h('tbody', null, zeilen)));
  requestAnimationFrame(() => { ort.scrollLeft = ort.scrollWidth; });
  return ort;
}

function geleseneAbende(v, zeitraeume, wort) {
  const systeme = v.gelesen.filter(g => g.rolle === wort), niemand = v.tage.filter(t => !systeme.some(g => t in g.stunden)), vorStart = zeitraeume.filter(z => z.vorStart > 0);
  // Was vor dem ersten gelesenen Tag liegt, ist keine Lücke, sondern der Anfang
  const beginn = v.tage.find(t => !niemand.includes(t)), fehlt = g => v.tage.filter(t => t >= beginn && !niemand.includes(t) && !(t in g.stunden)), luecken = systeme.filter(g => fehlt(g).length);
  const innen = niemand.filter(t => t > beginn);
  return h('section', { class: 'karte breit', 'aria-label': `Gelesene Abende, ${wort}` }, h('h2', null, 'Gelesene Abende'),
    breiteTabelle(`Gelesene Tage pro ${wort}`, h('tr', null, h('th', { scope: 'col' }, wort), tagkopf(v.tage), zahlkopf('Gelesen')), systeme.map(g => h('tr', null, h('td', null, g.system),
      v.tage.map(t => h('td', { class: 'tag' }, t in g.stunden ? h('span', { class: 'feld ja', title: `${g.stunden[t] < 1 ? 'weniger als 1' : Math.round(g.stunden[t])} Stunden gelesen` }, '✓', h('span', { class: 'nurvorlesen' }, 'gelesen')) : h('span', { class: 'feld fehlt', title: 'Nicht gelesen' }, '–', h('span', { class: 'nurvorlesen' }, 'nicht gelesen')))),
      zahlfeld(`${v.tage.filter(t => t in g.stunden).length} von ${v.tage.length}`)))),
    beginn && beginn > v.tage[0] && h('p', { class: 'meldung' }, `Vor dem ${kurztag(beginn)} ist nichts gelesen.`),
    innen.length > 0 && h('p', { class: 'meldung' }, `Am ${aufzaehlung(innen.map(kurztag))} ist nichts gelesen. Diese Tage fehlen, sie zählen nicht als ruhig.`),
    luecken.slice(0, 5).map(g => h('p', { class: 'meldung' }, `${g.system}: am ${aufzaehlung(fehlt(g).map(kurztag))} nicht gelesen. Diese Tage fehlen, sie zählen nicht als ruhig.`)),
    luecken.length > 5 && h('p', { class: 'meldung' }, `Bei ${luecken.length - 5} weiteren Systemen fehlen ebenfalls Tage.`),
    v.ueberschnitten > 0 && h('p', { class: 'warnung meldung' }, `${anzahl(v.ueberschnitten, 'Abend zählt', 'Abende zählen')} nicht ganz mit: Die ZIPs decken dieselbe Zeit ab, und Sammler vor 1.29 nennen keine Anzahl pro Stunde. Dort gilt das neuere ZIP. Die Zahlen können zu tief sein.`),
    v.luecke && h('p', { class: 'warnung meldung' }, `Jede Nacht ${v.luecke.stunden === 1 ? 'fehlt rund 1 Stunde' : `fehlen rund ${v.luecke.stunden} Stunden`}: Der Sammler liest um ${v.luecke.liest}, die Protokolle beginnen um ${v.luecke.beginnt} neu. Den Zeitplan möglichst kurz vor das Löschen legen.`),
    vorstarthinweis(vorStart));
}
