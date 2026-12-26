'use strict';

const zahlkopf = text => h('th', { scope: 'col', class: 'zahl' }, text);
const zahlfeld = wert => h('td', { class: 'zahl' }, wert);
const schwellentext = s => `Ab ${anzahl(s.mindestensWorker, 'Worker', 'Workern')} oder ${s.mindestensAnzahl}-mal`;

async function seiteEreignisse(_, id) {
  const [akte, e] = await Promise.all([api(`akten/${id}`), api(`akten/${id}/ereignisse`)]);
  const kopf = h('div', { class: 'reihe' }, h('h1', null, 'Ereignisse'), h('span', { class: 'leise' }, h('a', { href: `#/akte/${id}` }, akte.name)),
    h('span', { class: 'leise' }, e.regelstand === null ? 'Noch nicht bewertet' : `Daten vom ${datum(e.datenVom)} · Regelstand ${e.regelstand}`));
  if (e.regelstand === null) return h('div', null, kopf, h('p', { class: 'karte schmal' }, 'Dafür fehlt das ZIP «Worker».'));
  if (!e.zeitraeume.length) return h('div', null, kopf, h('p', { class: 'karte schmal' }, 'In den importierten Daten sind keine Ereignisse. Lesen Sie die Worker mit der aktuellen Version des Sammlers neu ein.'));
  return h('div', null, kopf, zeitraeume(e.zeitraeume), auffaellige(e, id), ohneRegel(e.ohneRegel));
}

function zeitraeume(liste) {
  const kuerzer = liste.filter(z => z.tageGelesen !== null && z.tageGelesen < z.tageGewaehlt).length;
  const gewaehlt = [...new Set(liste.map(z => z.tageGewaehlt))].sort((a, b) => a - b).join(' oder ');
  return h('section', { class: 'karte breit' },
    h('div', { class: 'reihe' }, h('b', null, `${liste.length} Worker · ${gewaehlt === '1' ? '1 Tag' : gewaehlt + ' Tage'} gewählt`),
      kuerzer > 0 && h('span', { class: 'warnung' }, `${kuerzer} Worker ${kuerzer === 1 ? 'reicht' : 'reichen'} weniger weit zurück`)),
    h('details', { class: 'meldung', open: kuerzer > 0 }, h('summary', null, 'Gelesener Zeitraum pro Worker'), h('table', null,
      h('thead', null, h('tr', null, ['Worker', 'Ältester Eintrag', 'Letzter Start'].map(t => h('th', { scope: 'col' }, t)), zahlkopf('Gelesen'))),
      h('tbody', null, liste.map(z => h('tr', null, h('td', null, z.system), h('td', null, datum(z.aeltesterEintrag) || '–'), h('td', null, datum(z.letzterStart) || '–'),
        zahlfeld(z.tageGelesen === null ? 'keine Einträge' : anzahl(Math.floor(z.tageGelesen), 'Tag', 'Tage'))))))));
}

function auffaellige({ auffaellig, schwellen }, id) {
  const zeile = a => {
    const name = a.modul && a.programm ? `${a.titel}: ${a.programm}` : a.titel;
    const zusatz = [a.modul ? `auffällig in Verbindung mit ${a.modul}` : a.programm, a.akzeptiert && 'bewusst akzeptiert'].filter(Boolean).join(' · ');
    return h('tr', null, h('td', null, schwere(a.schwere)),
      h('td', null, h('a', { href: `#/akte/${id}/befunde?befund=${encodeURIComponent(a.regelId)}` }, name), zusatz && h('div', { class: 'leise klein' }, zusatz)),
      zahlfeld(a.anzahl), zahlfeld(a.worker));
  };
  return h('section', { class: 'karte breit' }, h('h2', null, 'Auffällig'),
    h('p', { class: 'leise klein' }, `${schwellentext(schwellen)}, Erfahrungswert fleXunite${auffaellig.some(a => a.abEinem) ? '. Schwere Ereignisse schon ab dem ersten Mal.' : ''}`),
    auffaellig.length ? h('table', { class: 'meldung' }, h('thead', null, h('tr', null, h('th', { scope: 'col' }, 'Schwere'), h('th', { scope: 'col' }, 'Ereignis'), zahlkopf('Anzahl'), zahlkopf('Worker'))),
      h('tbody', null, auffaellig.map(zeile))) : h('p', { class: 'meldung' }, 'Nichts Auffälliges.'));
}

function ohneRegel(liste) {
  return h('section', { class: 'karte breit' }, h('h2', null, 'Ohne geprüfte Regel'),
    h('p', { class: 'leise klein' }, 'Warnungen und Fehler, zu denen keine Herstellerquelle geprüft ist. Sie zählen in keiner Übersicht mit.'),
    liste.length ? h('table', { class: 'meldung' },
      h('thead', null, h('tr', null, h('th', { scope: 'col' }, 'Quelle'), zahlkopf('ID'), h('th', { scope: 'col' }, 'Stufe'), zahlkopf('Anzahl'), zahlkopf('Worker'))),
      h('tbody', null, liste.map(o => h('tr', null, h('td', null, o.quelle), zahlfeld(o.id), h('td', null, o.stufe), zahlfeld(o.anzahl), zahlfeld(o.worker)))))
      : h('p', { class: 'meldung' }, 'Keine'));
}

/** Teil der Einstellungen */
function bereichSchwellen(s) {
  const ort = h('div');
  const feld = (vor, wert, nach) => {
    const eingabe = h('input', { type: 'number', min: 1, step: 1, value: wert });
    return [eingabe, h('label', { class: 'zahlfeld' }, h('span', null, vor), eingabe, h('span', { class: 'leise' }, nach))];
  };
  const [worker, zeile1] = feld('Gleiches Ereignis auf mindestens', s.mindestensWorker, 'Workern');
  const [mal, zeile2] = feld('oder insgesamt mindestens', s.mindestensAnzahl, 'Mal');
  const speichern = h('button', { class: 'knopf haupt' }, 'Speichern');
  return h('section', { class: 'karte schmal', 'aria-label': 'Schwellen für Ereignisse' }, h('h2', null, 'Schwellen für Ereignisse'),
    h('p', { class: 'leise klein' }, 'Erfahrungswerte fleXunite. Bewertete Akten ändern sich erst mit «Neu bewerten».'),
    h('form', { novalidate: true, submit: e => {
      e.preventDefault();
      versuche(ort, async () => {
        const [w, m] = [worker, mal].map(f => Number(f.value));
        if (![w, m].every(Number.isInteger)) throw new Error('Bitte ganze Zahlen eingeben.');
        await api('einstellungen/schwellen', 'PUT', { mindestensWorker: w, mindestensAnzahl: m });
        ort.replaceChildren(h('p', { class: 'meldung', role: 'status' }, 'Gespeichert.'));
      }, speichern);
    } }, zeile1, zeile2, h('div', { class: 'reihe meldung' }, speichern)), ort);
}
