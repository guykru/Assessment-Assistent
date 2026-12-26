'use strict';

async function seiteKunden() {
  const akten = await api('akten');
  const kopf = h('div', { class: 'reihe' }, h('h1', null, 'Wo stehen die Kunden?'), h('span', { class: 'dehnen' }),
    verweis('+ Kunde', '#/kunde-neu'), verweis('ZIP importieren', '#/import', 'haupt'));
  if (!akten.length)
    return h('div', null, kopf, h('p', { class: 'schmal' }, 'Noch keine Kunden. Importieren Sie ein ZIP des Sammlers.'));
  return h('div', null, kopf, h('div', { class: 'karte schmal' }, h('table', null,
    h('thead', null, h('tr', null, ['Kunde', 'Stand', 'Daten vom'].map(t => h('th', { scope: 'col' }, t)))),
    h('tbody', null, akten.map(a => h('tr', null, h('td', null, h('a', { href: `#/akte/${a.id}` }, a.name)),
      h('td', null, STAND[a.stand]), h('td', { class: 'leise' }, datum(a.datenVom) || 'noch keine')))))));
}

async function seiteNeuerKunde() {
  const name = h('input', { required: true, maxlength: 200, autocomplete: 'off' });
  const meldung = h('div'), anlegen = h('button', { class: 'knopf haupt' }, 'Anlegen');
  return h('div', null, h('h1', null, 'Neuer Kunde'), h('form', {
    class: 'karte schmal', novalidate: true,
    submit: e => {
      e.preventDefault();
      versuche(meldung, async () => gehe(`/akte/${(await api('akten', 'POST', { name: name.value })).id}`), anlegen);
    },
  }, h('label', null, 'Name des Kunden', name), h('div', { class: 'reihe meldung' }, anlegen, verweis('Abbrechen', '#/')), meldung));
}

async function seiteImport(frage) {
  const akten = (await api('akten')).filter(a => a.stand !== 'Abgeschlossen');
  const kunde = h('select', { 'aria-label': 'Kunde', change: zeigeName }, akten.map(a => h('option', { value: a.id }, a.name)), h('option', { value: '' }, 'Neuer Kunde'));
  const gewuenscht = akten.find(a => String(a.id) === frage.get('akte'));
  kunde.value = gewuenscht ? gewuenscht.id : akten.length ? akten[0].id : '';
  const name = h('input', { maxlength: 200, autocomplete: 'off' });
  const namensfeld = h('label', null, 'Name des Kunden', name);
  const datei = h('input', { type: 'file', accept: '.zip', multiple: true });
  const meldung = h('div'), ergebnisse = h('div', { role: 'status' }), importieren = h('button', { class: 'knopf haupt' }, 'Importieren');

  function zeigeName() { namensfeld.hidden = kunde.value !== ''; }
  zeigeName();

  async function starte() {
    ergebnisse.replaceChildren();
    if (!datei.files.length) throw new Error('Bitte ein ZIP wählen.');
    if (kunde.value === '') {
      const neu = await api('akten', 'POST', { name: name.value });
      // Scheitert der Import, geht der nächste Versuch an denselben Kunden.
      kunde.prepend(h('option', { value: neu.id }, neu.name));
      kunde.value = neu.id;
      zeigeName();
    }
    for (const f of datei.files) await sende(kunde.value, f, ergebnisse.appendChild(h('div', { class: 'karte meldung' })));
  }

  async function sende(akte, f, kasten, ersetzen = false) {
    const kopf = h('b', null, f.name);
    kasten.replaceChildren(kopf, h('p', { class: 'leise' }, 'Wird gelesen …'));
    try {
      const e = await api(`akten/${akte}/import?ersetzen=${ersetzen}`, 'POST', f);
      kasten.replaceChildren(kopf,
        e.neueSysteme > 0 && h('p', null, `${anzahl(e.neueSysteme, 'System', 'Systeme')} importiert.`) || '',
        e.ersetzt.length > 0 && h('p', null, `${anzahl(e.ersetzt.length, 'System', 'Systeme')} ersetzt.`) || '',
        e.fehlendeModi.length > 0 && h('p', { class: 'leise' }, 'Noch nicht importiert: ' + e.fehlendeModi.map(m => MODUS[m]).join(', ')) || '',
        h('div', { class: 'reihe meldung' }, e.fehlendeModi.includes('Worker') ? verweis('Akte öffnen', `#/akte/${akte}`) : verweis('Befunde ansehen', `#/akte/${akte}/befunde`, 'haupt')));
      await zeichneRahmen();
    } catch (fehler) {
      const doppelt = fehler.antwort?.ersetzt;
      if (!doppelt) { kasten.replaceChildren(kopf, fehlertext(fehler.message)); return; }
      const frageOrt = h('div');
      kasten.replaceChildren(kopf, frageOrt);
      rueckfrage(frageOrt, 'Durch den neuen Stand ersetzen?', `Schon in der Akte: ${doppelt.join(', ')}`, 'Ersetzen', () => sende(akte, f, kasten, true), 'haupt');
    }
  }

  return h('div', null, h('h1', null, 'ZIP importieren'), h('form', {
    class: 'karte schmal', novalidate: true, submit: e => { e.preventDefault(); versuche(meldung, starte, importieren); },
  }, h('label', null, 'Kunde', kunde), namensfeld, h('label', null, 'ZIP des Sammlers', datei),
  h('div', { class: 'reihe meldung' }, importieren), meldung), h('div', { class: 'schmal' }, ergebnisse));
}

async function seiteAkte(_, id) {
  const [akte, b] = await Promise.all([api(`akten/${id}`), api(`akten/${id}/befunde`)]);
  const meldung = h('div'), offen = akte.stand !== 'Abgeschlossen', bewertet = b.regelstand !== null;
  const zahl = s => Object.values(b.zahlen).reduce((summe, z) => summe + z[s], 0);
  const neuBewerten = e => versuche(meldung, async () => {
    await api(`akten/${id}/bewerten`, 'POST');
    await zeige();
  }, e.currentTarget);
  const loeschen = () => rueckfrage(meldung, `${akte.name} löschen?`, 'Alle Daten, Befunde und Texte dieses Kunden werden endgültig gelöscht.', 'Endgültig löschen',
    async () => { await api(`akten/${id}`, 'DELETE'); gehe('/'); });

  return h('div', null,
    h('div', { class: 'reihe' }, h('h1', null, akte.name), h('span', { class: 'dehnen' }),
      offen && verweis('ZIP importieren', `#/import?akte=${id}`, bewertet ? '' : 'haupt'),
      bewertet && verweis('Ereignisse ansehen', `#/akte/${id}/ereignisse`),
      bewertet && verweis('Befunde ansehen', `#/akte/${id}/befunde`, 'haupt')),
    h('p', { class: 'leise' }, [STAND[akte.stand], akte.datenVom && `Daten vom ${datum(akte.datenVom)}`, bewertet && `Regelstand ${b.regelstand}`].filter(Boolean).join(' · ')),
    h('div', { class: 'karte schmal' },
      bewertet ? h('div', { class: 'reihe' }, Object.entries(STATUS).map(([s, text]) => verweis(`${text} ${zahl(s)}`, `#/akte/${id}/befunde?status=${s}`)))
        : h('p', null, 'Noch nicht bewertet. Dafür fehlt das ZIP «Worker».'),
      h('div', { class: 'reihe aktionen' }, bewertet && offen && knopf('Neu bewerten', neuBewerten), h('span', { class: 'dehnen' }), knopf('Kunde löschen', loeschen)),
      meldung));
}

async function seiteRegeln() {
  const r = await api('regeln');
  return h('div', null, h('h1', null, 'Regeln'), h('p', { class: 'leise' }, `Regelstand ${r.stand} · ${anzahl(r.anzahl, 'Regel', 'Regeln')}`),
    h('div', { class: 'karte schmal' },
      r.anzahl === 0 && h('p', null, 'Es sind noch keine Regeln vorhanden. Ohne Regeln gibt es keine Befunde.'),
      h('h2', null, 'Prüfdatum zu alt'), h('p', { class: r.veraltet.length ? '' : 'leise' }, r.veraltet.length ? r.veraltet.join(', ') : 'Keine'),
      h('h2', { class: 'meldung' }, 'Nicht geladen'), r.fehler.length
        ? h('table', null, h('tbody', null, r.fehler.map(f => h('tr', null, h('td', null, f.datei), h('td', null, f.grund)))))
        : h('p', { class: 'leise' }, 'Keine')));
}
