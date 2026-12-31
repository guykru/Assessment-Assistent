'use strict';

/** Adresse der Befundliste, die genau das zeigt, was eine Zahl zählt. */
const befundadresse = (id, filter) => `#/akte/${id}/befunde?${new URLSearchParams(filter)}`;

async function seiteKunden() {
  const [karten, regeln] = await Promise.all([api('uebersicht'), api('regeln')]);
  const kopf = h('div', { class: 'reihe' }, h('h1', null, 'Wo stehen die Kunden?'), h('span', { class: 'dehnen' }),
    verweis('+ Kunde', '#/kunde-neu'), verweis('ZIP importieren', '#/import', 'haupt'));
  const fehlen = regelhinweis(regeln.fehler);
  if (!karten.length)
    return h('div', null, kopf, fehlen, h('p', { class: 'schmal' }, 'Noch keine Kunden. Importieren Sie ein ZIP des Sammlers.'));
  const alt = regeln.veraltet.length;
  return h('div', null, kopf, fehlen,
    h('div', { class: 'spalten' }, Object.entries(STAND).map(([stand, text]) => {
      const eigene = karten.filter(k => k.akte.stand === stand);
      return h('section', { class: 'spalte', 'aria-label': text }, h('h2', null, text), eigene.length ? eigene.map(kundenkarte) : h('p', { class: 'leise' }, 'Keine'));
    })),
    alt > 0 && h('div', { class: 'karte breit reihe' }, h('b', null, `${alt} ${alt === 1 ? 'Regel ist' : 'Regeln sind'} älter als ${anzahl(regeln.warnfristTage, 'Tag', 'Tage')}.`),
      h('span', { class: 'leise' }, 'Vor dem nächsten Bericht prüfen.'), h('span', { class: 'dehnen' }), verweis('Regeln ansehen', '#/regeln')));
}

function kundenkarte({ akte, zahlen, naechster, nochZuWaehlen, berichtVom }) {
  const bericht = berichtVom && `Bericht vom ${tag(berichtVom)}`;
  const [text, knopftext, ziel] = {
    WorkerImportieren: ['Kein Worker gelesen', 'ZIP importieren', `#/import?akte=${akte.id}`],
    BefundeWaehlen: [`${anzahl(nochZuWaehlen, 'Befund', 'Befunde')} noch nicht ausgewählt`, 'Befunde wählen', befundadresse(akte.id, { ansicht: 'einzeln' })],
    BerichtErstellen: [bericht || 'Bericht noch nicht erstellt', 'Bericht erstellen', `#/akte/${akte.id}/bericht`],
    AkteOeffnen: [bericht || 'Kein Bericht erstellt', 'Akte öffnen', `#/akte/${akte.id}`],
  }[naechster];
  const zahl = (name, wert, filter) => h('a', { class: 'zeile', href: befundadresse(akte.id, filter) }, name, ' ', h('span', { class: 'wert' }, wert));
  return h('article', { class: 'karte kunde', 'aria-label': akte.name },
    h('h3', null, h('a', { href: `#/akte/${akte.id}` }, akte.name)),
    h('p', { class: 'leise klein' }, akte.datenVom ? `Daten vom ${datum(akte.datenVom)}` : 'Noch keine Daten'),
    zahlen ? h('div', { class: 'zeilen' }, RANG.map(s => zahl(schwere(s), zahlen[SCHWERE[s]], { schwere: s })),
      zahl(h('span', { class: 'leise' }, 'nicht prüfbar'), zahlen.nichtPruefbar, { status: 'NichtPruefbar' }))
      : h('p', { class: 'leise meldung' }, 'Noch nicht bewertet'),
    h('p', { class: 'naechster ' + (naechster === 'AkteOeffnen' ? 'leise' : '') }, text),
    verweis(knopftext, ziel, naechster === 'AkteOeffnen' ? '' : 'haupt'));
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
  const [alle, { demo }] = await Promise.all([api('akten'), api('zustand')]), akten = alle.filter(a => a.stand !== 'Abgeschlossen');
  const kunde = h('select', { 'aria-label': 'Kunde', change: zeigeName }, akten.length > 0 && h('option', { value: '', disabled: true }, 'Bitte wählen'),
    akten.map(a => h('option', { value: a.id }, a.name)), h('option', { value: 'neu' }, 'Neuer Kunde'));
  const gewuenscht = akten.find(a => String(a.id) === frage.get('akte'));
  // Nie von selbst einen Kunden wählen: Ein ZIP beim falschen Kunden vermischt zwei Umgebungen.
  kunde.value = gewuenscht ? gewuenscht.id : akten.length ? '' : 'neu';
  const name = h('input', { maxlength: 200, autocomplete: 'off' });
  const namensfeld = h('label', null, 'Name des Kunden', name);
  const datei = h('input', { type: 'file', accept: '.zip', multiple: true });
  const meldung = h('div'), ergebnisse = h('div', { role: 'status' }), importieren = h('button', { class: 'knopf haupt' }, 'Importieren');

  function zeigeName() { namensfeld.hidden = kunde.value !== 'neu'; }
  zeigeName();

  async function starte() {
    ergebnisse.replaceChildren();
    if (!kunde.value) throw new Error('Bitte einen Kunden wählen.');
    if (!datei.files.length) throw new Error('Bitte ein ZIP wählen.');
    if (kunde.value === 'neu') {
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
      // «Ersetzt» nennt manchmal auch Bereiche, die danach fehlen: «CTX-W001 (danach ohne fslogix)»
      const kontrolle = e.bereiche !== null, neue = kontrolle ? [] : e.systeme.filter(s => !e.ersetzt.some(alt => alt.split(' (')[0].toLowerCase() === s.toLowerCase()));
      kasten.replaceChildren(kopf,
        kontrolle && h('p', null, `In «${e.kunde}» ${anzahl(e.bereiche, 'Bereich', 'Bereiche')} von ${aufzaehlung(e.systeme)} neu gelesen. Alles andere bleibt.`) || '',
        e.nichtGelesen.length > 0 && h('p', { class: 'warnung' }, `Nicht gelesen, der alte Stand bleibt: ${aufzaehlung(e.nichtGelesen)}.`) || '',
        neue.length > 0 && h('p', null, `In «${e.kunde}» importiert: ${aufzaehlung(neue)}.`) || '',
        e.ersetzt.length > 0 && h('p', null, `In «${e.kunde}» ersetzt: ${aufzaehlung(e.ersetzt)}.`) || '',
        !kontrolle && e.fehlendeModi.length > 0 && h('p', { class: 'leise' }, 'Noch nicht importiert: ' + e.fehlendeModi.map(m => MODUS[m]).join(', ')) || '',
        h('div', { class: 'reihe meldung' }, e.fehlendeModi.includes('Worker') ? verweis('Akte öffnen', `#/akte/${akte}`) : verweis('Befunde ansehen', `#/akte/${akte}/befunde`, 'haupt')));
      await zeichneRahmen();
    } catch (fehler) {
      const doppelt = fehler.antwort?.ersetzt, aelter = fehler.antwort?.aelter;
      if (!doppelt) { kasten.replaceChildren(kopf, fehlertext(fehler.message)); return; }
      const frageOrt = h('div');
      kasten.replaceChildren(kopf, frageOrt);
      const tun = () => sende(akte, f, kasten, true), schon = `Schon in der Akte: ${doppelt.join(', ')}`;
      if (aelter) rueckfrage(frageOrt, 'Durch einen älteren Stand ersetzen?', `${aelter} Die neueren Werte gehen verloren. ${schon}`, 'Trotzdem ersetzen', tun);
      else rueckfrage(frageOrt, 'Durch den neuen Stand ersetzen?', schon, 'Ersetzen', tun, 'haupt');
    }
  }

  return h('div', null, h('h1', null, 'ZIP importieren'), h('form', {
    class: 'karte schmal', novalidate: true, submit: e => { e.preventDefault(); versuche(meldung, starte, importieren); },
  }, h('label', null, 'Kunde', kunde), namensfeld, h('label', null, 'ZIP des Sammlers', datei),
  h('div', { class: 'reihe meldung' }, importieren), meldung), h('div', { class: 'schmal' }, ergebnisse), karteEinlesen(demo));
}

async function seiteAkte(_, id) {
  const [kopf, { karte, bereiche, fazit, aufgaben }, b] = await Promise.all(['kopf', 'uebersicht', 'befunde'].map(teil => api(`akten/${id}/${teil}`)));
  const { akte } = kopf, offen = akte.stand !== 'Abgeschlossen';
  if (!fazit) return h('div', null, aktenkopf(kopf, 'ueberblick'), h('div', { class: 'karte schmal' }, h('p', null, OHNE_WORKER), offen && h('div', { class: 'reihe meldung' }, verweis('ZIP importieren', `#/import?akte=${id}`, 'haupt'))));
  return h('div', null, aktenkopf(kopf, 'ueberblick'), fazitkarte(fazit, kopf.offen, id, behobene(b).length), veraltethinweis(b, akte), aufgabenvorschau(aufgaben, b, kopf.offen, id), bereichstabelle(bereiche, karte.zahlen, id));
}

function fazitkarte({ satz, fehlt, dringend }, offen, id, behoben) {
  return h('section', { class: `karte breit fazit ${dringend ? 'hoch' : offen ? 'mittel' : fehlt ? '' : 'ruhig'}`, 'aria-label': 'Fazit' }, h('p', { class: 'satz' }, satz),
    fehlt && h('p', null, fehlt, ' ', h('a', { href: befundadresse(id, { status: 'NichtPruefbar' }) }, 'Was dafür nötig ist')),
    behoben > 0 && h('p', null, h('span', { class: 'gut' }, `✓ ${anzahl(behoben, 'Befund', 'Befunde')} behoben.`), ' ', h('a', { href: `#/akte/${id}/befunde` }, 'Ansehen')));
}

const AUFGABEN_VORNE = 3, WORUM_VORNE = 4;

/** Die ersten Aufgaben und was sie bewirken */
function aufgabenvorschau(aufgaben, b, offen, id) {
  if (!aufgaben.length) return '';
  const vorne = aufgaben.slice(0, AUFGABEN_VORNE), erledigt = vorne.reduce((n, a) => n + a.regelIds.length, 0), eine = vorne.length === 1;
  const wirkung = `Mit ${eine ? 'dieser Aufgabe' : `diesen ${vorne.length} Aufgaben`} ${erledigt === 1 ? 'ist' : 'sind'} ${erledigt} von ${anzahl(offen, 'Befund', 'Befunden')} erledigt.`;
  return h('section', { 'aria-label': 'Was zuerst tun' }, h('div', { class: 'reihe abschnittkopf' }, h('h2', null, 'Was zuerst tun'), h('span', { class: 'leise' }, wirkung)),
    h('ol', { class: 'karte aufgaben' }, vorne.map(a => {
      const eigene = befundeZu(a, b), worum = eigene.length > 1 ? [...eigene.slice(0, WORUM_VORNE).map(kurzname), eigene.length > WORUM_VORNE && `${eigene.length - WORUM_VORNE} weitere`].filter(Boolean).join(' · ') : eigene[0] && eigene[0].titel !== a.titel && eigene[0].titel;
      return h('li', null, h('a', { href: befundadresse(id, { aufgabe: a.id }) }, h('span', { class: 'worum' }, h('b', null, a.titel), worum && h('span', { class: 'leise klein' }, worum)),
        schwere(a.schwere), h('span', { class: 'umfang' }, anzahl(a.regelIds.length, 'Befund', 'Befunde'), h('span', { class: 'leise klein' }, aufwandtext(a)))));
    })), h('p', { class: 'klein meldung' }, aufgaben.length > vorne.length && [h('a', { href: `#/akte/${id}/befunde` }, `Alle ${aufgaben.length} Aufgaben ansehen`), ' · '], h('span', { class: 'leise' }, 'Reihenfolge und Aufwand: Erfahrungswert fleXunite')));
}

/** Was nicht gelesen ist, steht mit seinem Grund da statt mit Nullen. */
function bereichstabelle(bereiche, zahlen, id) {
  const spalten = [...RANG.map(s => [SCHWERE[s], { schwere: s }, SCHWERE[s]]), ['nichtPruefbar', { status: 'NichtPruefbar' }, 'nicht prüfbar'], ['erfuellt', { status: 'Erfuellt' }, 'erfüllt']];
  const { teilweise, ohneRegeln } = bereichsluecken(bereiche), name = z => BEREICH[z.bereich] ?? z.bereich;
  const abweichungen = zahlen.hoch + zahlen.mittel + zahlen.tief, LAGE = { NichtGelesen: 'noch nicht gelesen', NichtInstalliert: 'auf keinem Worker installiert' };
  const felder = z => LAGE[z.lage] ? h('td', { colspan: spalten.length, class: 'lage' }, z.zahlen ? h('a', { href: befundadresse(id, { bereich: z.bereich, status: 'NichtPruefbar' }), 'aria-label': `${name(z)}: ${LAGE[z.lage]}` }, LAGE[z.lage]) : LAGE[z.lage])
    : spalten.map(([feld, filter, text]) => h('td', null, z.zahlen[feld] > 0 ? h('a', { class: filter.schwere && `feld ${feld}`, href: befundadresse(id, { bereich: z.bereich, ...filter }), 'aria-label': `${name(z)}, ${text}: ${z.zahlen[feld]}` }, z.zahlen[feld]) : h('span', { class: 'leise' }, '–')));
  return h('section', { 'aria-label': 'Bereiche' }, h('div', { class: 'reihe abschnittkopf' }, h('h2', null, 'Bereiche')), h('div', { class: 'karte' }, h('table', { class: 'bereiche' },
    h('thead', null, h('tr', null, h('th', { scope: 'col' }, 'Bereich'), ['Hoch', 'Mittel', 'Tief', 'Nicht prüfbar', 'Erfüllt'].map(t => h('th', { scope: 'col' }, t)))),
    h('tbody', null, bereiche.filter(z => z.zahlen || LAGE[z.lage]).sort((a, c) => !!LAGE[a.lage] - !!LAGE[c.lage]).map(z => h('tr', null, h('th', { scope: 'row' }, name(z)), felder(z))))),
  (teilweise || ohneRegeln || zahlen.akzeptiert > 0) && h('p', { class: 'leise klein meldung' }, teilweise && `${teilweise} `, ohneRegeln && `${ohneRegeln} `,
    zahlen.akzeptiert > 0 && [`Von ${anzahl(abweichungen, 'Abweichung', 'Abweichungen')} ${zahlen.akzeptiert === 1 ? 'ist' : 'sind'} `,
      h('a', { href: befundadresse(id, { akzeptiert: 'ja' }) }, `${zahlen.akzeptiert} bewusst akzeptiert`), '.'])));
}

const nichtGeladen = fehler => `${anzahl(fehler.length, 'Regel ist', 'Regeln sind')} nicht geladen und ${fehler.length === 1 ? 'fehlt' : 'fehlen'} in jeder Bewertung`;

/** Hinweis auf anderen Seiten, wenn Regeln fehlen. Sonst nichts. */
const regelhinweis = fehler => fehler.length > 0 && h('div', { class: 'karte breit reihe stoerung', role: 'alert' }, h('b', { class: 'fehler' }, nichtGeladen(fehler) + '.'),
  h('span', { class: 'dehnen' }), verweis('Regeln ansehen', '#/regeln'));

const quellverweis = adresse => h('a', { href: adresse, target: '_blank', rel: 'noopener noreferrer' }, adresse);

/** Zeile zum Aufklappen. Der Inhalt kommt als zweite Zeile darunter. */
function klappzeile(name, zellen, inhalt, spalten) {
  const mehr = h('tr', { class: 'mehr', hidden: true }, h('td'), h('td', { colspan: spalten - 1 }, inhalt));
  const auf = h('button', { type: 'button', class: 'klappe', 'aria-expanded': 'false', click: () => {
    mehr.hidden = !mehr.hidden;
    auf.setAttribute('aria-expanded', String(!mehr.hidden));
  } }, name);
  return [h('tr', null, h('td', null, auf), zellen.map(z => h('td', null, z))), mehr];
}

async function seiteRegeln(frage) {
  const r = await api('regeln');
  const alt = new Set(r.veraltet), tabelle = h('tbody'), leer = h('p', { class: 'leise meldung', hidden: true }, 'Keine Regel mit diesem Filter.');
  const stand = (id, tag) => h('span', { class: alt.has(id) && 'warnung' }, datum(tag));
  const kopf = (...texte) => h('thead', null, h('tr', null, texte.map(t => h('th', { scope: 'col' }, t))));
  const nach = bereich => r.regeln.filter(x => !bereich || x.bereich === bereich);
  let bereich = BEREICH[frage.get('bereich')] ? frage.get('bereich') : '';

  const suche = h('input', { type: 'search', placeholder: 'Suchen', 'aria-label': 'Suchen in ID und Titel', input: () => filtere() });
  const knoepfe = Object.entries({ '': 'Alle', ...BEREICH }).filter(([b]) => !b || nach(b).length)
    .map(([b, text]) => [b, h('button', { type: 'button', class: 'knopf', click: () => { bereich = b; filtere(); } }, `${text} ${nach(b).length}`)]);

  function filtere() {
    const wort = suche.value.trim().toLowerCase();
    const treffer = nach(bereich).filter(x => `${x.id} ${x.titel}`.toLowerCase().includes(wort));
    tabelle.replaceChildren(...treffer.flatMap(regelzeile));
    leer.hidden = treffer.length > 0;
    for (const [b, k] of knoepfe) b === bereich ? k.setAttribute('aria-current', 'true') : k.removeAttribute('aria-current');
  }

  const regelzeile = x => klappzeile(x.id, [x.titel, schwere(x.schwere), stand(x.id, x.geprueftAm)], [
    h('p', null, x.begruendung), h('p', null, h('span', { class: 'leise' }, 'Massnahme: '), x.massnahme),
    h('p', null, h('span', { class: 'leise' }, 'Vorgabe: '), x.vorgabe, x.erfahrungswert && [', ', h('b', null, 'Erfahrungswert fleXunite')]),
    h('p', { class: 'klein' }, h('span', { class: 'leise' }, 'Quelle: '), quellverweis(x.quelle)),
    x.quelleStandard && h('p', { class: 'klein' }, h('span', { class: 'leise' }, 'Quelle zum Standardwert: '), quellverweis(x.quelleStandard))], 4);

  const ausnahme = a => h('tr', null, h('td', null, a.id), h('td', null, `${a.ereignis.quelle}, ID ${a.ereignis.id}`, a.code && ` · Code ${a.code}`), h('td', null, quellverweis(a.quelle)), h('td', null, stand(a.id, a.geprueftAm)));
  const liste = l => h('details', null, h('summary', null, `${l.name} (${anzahl(l.eintraege.length, 'Eintrag', 'Einträge')})`), h('table', null, kopf('Eintrag', 'Angabe', 'Quelle', 'Stand der Quelle'),
    h('tbody', null, l.eintraege.map(e => h('tr', null, h('td', null, e.text), h('td', null, e.wert), h('td', null, quellverweis(e.quelle)), h('td', null, datum(e.geprueftAm)))))));

  filtere();
  return h('div', { class: 'regelseite' }, h('h1', null, 'Regeln'),
    h('p', { class: 'leise' }, `Regelstand ${r.stand} · ${anzahl(r.anzahl, 'Regel', 'Regeln')} geladen · ${anzahl(r.ausnahmen.length, 'Ausnahme', 'Ausnahmen')}`),
    r.fehler.length > 0 && h('section', { class: 'karte breit stoerung', 'aria-label': 'Nicht geladen' }, h('h2', { class: 'fehler' }, nichtGeladen(r.fehler)),
      h('table', null, h('tbody', null, r.fehler.map(f => h('tr', null, h('td', null, f.datei), h('td', null, f.grund)))))),
    r.veraltet.length > 0 && h('section', { class: 'karte breit', 'aria-label': 'Stand der Quelle zu alt' }, h('h2', null, `Stand der Quelle älter als ${anzahl(r.warnfristTage, 'Tag', 'Tage')}`), h('p', null, r.veraltet.join(', '))),
    r.anzahl === 0 ? h('p', { class: 'karte breit' }, 'Es sind keine Regeln vorhanden. Ohne Regeln gibt es keine Befunde.') : [
      h('div', { class: 'reihe filter' }, h('div', { class: 'reihe filter', role: 'group', 'aria-label': 'Bereich' }, knoepfe.map(([, k]) => k)), h('span', { class: 'dehnen' }), suche),
      h('section', { class: 'karte', 'aria-label': 'Geladene Regeln' }, h('table', { class: 'regeln' }, kopf('Regel', 'Titel', 'Schwere', 'Stand der Quelle'), tabelle), leer)],
    h('section', { class: 'karte breit', 'aria-label': 'Listen' }, h('h2', null, 'Listen'), h('p', { class: 'leise klein' }, 'Angaben der Hersteller für «Umgebung», «Entra ID» und Ereignisse. Eine geänderte Liste gilt in einer Akte erst mit «Neu bewerten».'), r.listen.map(liste)),
    r.ausnahmen.length > 0 && h('section', { class: 'karte breit', 'aria-label': 'Ausnahmen' }, h('h2', null, 'Ausnahmen'), h('p', { class: 'leise klein' }, 'Ereignisse, die der Hersteller als harmlos beschreibt.'),
      h('table', null, kopf('Ausnahme', 'Ereignis', 'Quelle', 'Stand der Quelle'), h('tbody', null, r.ausnahmen.map(ausnahme)))));
}
