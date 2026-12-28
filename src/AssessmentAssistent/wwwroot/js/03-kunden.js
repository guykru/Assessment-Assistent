'use strict';

/** Adresse der Befundliste, die genau das zeigt, was eine Zahl zählt. */
const befundadresse = (id, filter) => `#/akte/${id}/befunde?${new URLSearchParams(filter)}`;

async function seiteKunden() {
  const [karten, regeln] = await Promise.all([api('uebersicht'), api('regeln')]);
  const kopf = h('div', { class: 'reihe' }, h('h1', null, 'Wo stehen die Kunden?'), h('span', { class: 'dehnen' }),
    verweis('+ Kunde', '#/kunde-neu'), verweis('ZIP importieren', '#/import', 'haupt'));
  if (!karten.length)
    return h('div', null, kopf, h('p', { class: 'schmal' }, 'Noch keine Kunden. Importieren Sie ein ZIP des Sammlers.'));
  const alt = regeln.veraltet.length;
  return h('div', null, kopf,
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
    WorkerImportieren: ['ZIP «Worker» fehlt', 'ZIP importieren', `#/import?akte=${akte.id}`],
    BefundeWaehlen: [`${anzahl(nochZuWaehlen, 'Befund', 'Befunde')} noch nicht ausgewählt`, 'Befunde wählen', `#/akte/${akte.id}/befunde`],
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
      const neue = e.systeme.filter(s => !e.ersetzt.some(alt => alt.split(' (')[0].toLowerCase() === s.toLowerCase()));
      kasten.replaceChildren(kopf,
        neue.length > 0 && h('p', null, `In «${e.kunde}» importiert: ${aufzaehlung(neue)}.`) || '',
        e.ersetzt.length > 0 && h('p', null, `In «${e.kunde}» ersetzt: ${aufzaehlung(e.ersetzt)}.`) || '',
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
  h('div', { class: 'reihe meldung' }, importieren), meldung), h('div', { class: 'schmal' }, ergebnisse), karteEinlesen(demo));
}

async function seiteAkte(_, id) {
  const [{ karte, bereiche, stabilitaet }, b, importe, { demo }, umgebung, betrieb] = await Promise.all([...['uebersicht', 'befunde', 'importe'].map(teil => api(`akten/${id}/${teil}`)), api('zustand'),
    ...['umgebung', 'betrieb'].map(teil => api(`akten/${id}/${teil}`).catch(() => null))]);
  const betriebsteil = betrieb === null ? ausgefallen('Betrieb') : betrieb.vorhanden && betriebskarte(betrieb, id);
  const { akte, zahlen } = karte;
  const meldung = h('div'), offen = akte.stand !== 'Abgeschlossen', bewertet = b.regelstand !== null;
  const neuBewerten = e => versuche(meldung, async () => {
    await api(`akten/${id}/bewerten`, 'POST');
    await zeige();
  }, e.currentTarget);
  const praesentieren = () => {
    const fenster = window.open('', 'praesentation', 'popup,width=1440,height=900');
    // Ersetzen statt öffnen: Sonst führte «Zurück» in einem schon offenen Fenster zum vorherigen Kunden.
    // Der Zeitstempel lädt neu. Der Bestand schützt vor derselben Nummer in der Demo.
    fenster?.location.replace(new URL(`praesentation.html?${Date.now()}#${id}/${bestand}`, location.href));
    meldung.replaceChildren(...(fenster ? [] : [fehlertext(`Der Browser hat das Fenster blockiert. Bitte erlauben Sie Pop-ups für ${location.hostname}.`)]));
    fenster?.focus();
  };
  const loeschen = () => rueckfrage(meldung, `${akte.name} löschen?`, 'Alle Daten, Befunde und Texte dieses Kunden werden endgültig gelöscht.', 'Endgültig löschen',
    async () => { await api(`akten/${id}`, 'DELETE'); gehe('/'); });

  return h('div', null,
    h('div', { class: 'reihe' }, h('h1', null, akte.name), h('span', { class: 'dehnen' }),
      offen && verweis('ZIP importieren', `#/import?akte=${id}`, bewertet ? '' : 'haupt'),
      !bewertet && betrieb?.vorhanden && verweis('Betrieb', `#/akte/${id}/betrieb`),
      bewertet && [verweis('Ereignisse', `#/akte/${id}/ereignisse`), verweis('Umgebung', `#/akte/${id}/umgebung`), verweis('Betrieb', `#/akte/${id}/betrieb`), verweis('Alle Befunde', `#/akte/${id}/befunde`), knopf('Präsentation', praesentieren), verweis('Bericht', `#/akte/${id}/bericht`, 'haupt')]),
    h('p', { class: 'leise' }, [STAND[akte.stand], akte.datenVom && `Daten vom ${datum(akte.datenVom)}`, bewertet && `Regelstand ${b.regelstand}`].filter(Boolean).join(' · ')),
    bewertet ? [dreiBefunde(b, karte, offen), h('div', { class: 'aktenraster' }, bereichstabelle(bereiche, zahlen, id, offen), stabil(stabilitaet, id)), h('div', { class: 'spalten zwei' }, umgebung === null ? ausgefallen('Umgebung') : umgebung.worker > 0 && umgebungskarte(umgebung, id), betriebsteil)]
      : [h('p', { class: 'karte schmal' }, 'Noch nicht bewertet. Dafür fehlt das ZIP «Worker».'), betriebsteil],
    importe.length > 0 && importierteDaten(importe, akte, offen),
    karteWeitergeben(akte, demo),
    h('div', { class: 'reihe breit' }, bewertet && offen && knopf('Neu bewerten', neuBewerten), h('span', { class: 'dehnen' }), knopf('Kunde löschen', loeschen)),
    meldung);
}

function importierteDaten(importe, akte, offen) {
  const menge = i => i.modus === 'Worker' ? `${i.systeme.length} Worker` : i.modus === 'Verwaltungsserver' ? `${i.systeme.length} Verwaltungsserver` : 'Entra ID';
  return h('section', { class: 'karte breit', 'aria-label': 'Importierte Daten' }, h('h2', null, 'Importierte Daten'), h('table', { class: 'meldung' },
    h('thead', null, h('tr', null, ['Systeme', 'Daten vom', 'Importiert am'].map(t => h('th', { scope: 'col' }, t)), offen && h('td'))),
    h('tbody', null, importe.map(i => {
      const ort = h('td', { colspan: 4 }), darunter = h('tr', { hidden: true }, ort);
      const entfernen = () => {
        const rest = importe.some(x => x !== i && x.modus === 'Worker'), eines = i.systeme.length === 1;
        darunter.hidden = false;
        rueckfrage(ort, i.modus === 'EntraId' ? `Import aus Entra ID von «${akte.name}» entfernen?` : `Import mit ${menge(i).replace(/^([2-9]|\d{2,}) Worker$/, '$1 Workern')} aus «${akte.name}» entfernen?`,
          `${aufzaehlung(i.systeme)} ${eines ? 'wird' : 'werden'} mit allen Daten und früheren Bewertungen endgültig gelöscht. Ihre eigenen Texte bleiben. `
          + (rest ? 'Die App bewertet den Rest neu.' : i.modus === 'Worker' ? 'Danach fehlt das ZIP «Worker», der Kunde steht wieder auf «Import offen».' : ''),
          'Endgültig entfernen', async () => { await api(`akten/${akte.id}/importe/${i.id}`, 'DELETE'); await zeige(); });
      };
      return [h('tr', null, h('td', null, h('b', null, menge(i)), h('p', { class: 'leise klein' }, i.modus === 'EntraId' ? '' : aufzaehlung(i.systeme))),
        h('td', null, datum(i.beginn)), h('td', null, tag(i.importiert)), offen && h('td', { class: 'zahl' }, knopf('Import entfernen', entfernen))), darunter];
    }))));
}

/** Die gewählten Befunde. Solange keiner gewählt ist, der Vorschlag. */
function dreiBefunde(b, { akte, zahlen, nochZuWaehlen }, offen) {
  const gewaehlt = b.auswahl.length > 0, ids = gewaehlt ? b.auswahl : b.vorschlag;
  const gezeigt = ids.map(id => b.befunde.find(x => x.regel.id === id)).filter(Boolean);
  if (!gezeigt.length) return h('p', { class: 'karte breit' }, ohneBefund([zahlen]));
  const fehlen = gewaehlt && offen ? nochZuWaehlen : 0, gesamt = gezeigt.length + fehlen;
  return h('div', { class: 'spalten drei' }, gezeigt.map((x, i) => {
    const adresse = befundadresse(akte.id, { befund: x.regel.id });
    return h('section', { class: `karte oben ${SCHWERE[x.regel.schwere]}`, 'aria-label': x.titel },
      h('div', { class: 'reihe' }, schwere(x.regel.schwere), h('span', { class: 'dehnen' }), h('span', { class: 'leise' }, BEREICH[x.regel.bereich] ?? x.regel.bereich)),
      h('h2', null, h('a', { href: adresse }, x.titel)),
      h('p', { class: 'leise klein' }, `${gewaehlt ? 'Gewählt' : 'Vorschlag'} ${i + 1} von ${gesamt}`, offen && [' · ', h('a', { href: adresse }, 'ändern')]));
  }), fehlen > 0 && h('div', { class: 'karte oben' }, h('p', null, `${anzahl(fehlen, 'Befund', 'Befunde')} noch nicht ausgewählt`),
    h('p', { class: 'klein' }, h('a', { href: `#/akte/${akte.id}/befunde` }, 'Befunde wählen'))));
}

function bereichstabelle(bereiche, zahlen, id, offen) {
  const spalten = [...RANG.map(s => [SCHWERE[s], { schwere: s }, SCHWERE[s]]), ['nichtPruefbar', { status: 'NichtPruefbar' }, 'nicht prüfbar'], ['erfuellt', { status: 'Erfuellt' }, 'erfüllt']];
  const { fehlen, teilweise, ohneRegeln } = bereichsluecken(bereiche);
  const abweichungen = zahlen.hoch + zahlen.mittel + zahlen.tief;
  return h('section', { class: 'karte', 'aria-label': 'Bereiche' }, h('table', { class: 'bereiche' },
    h('thead', null, h('tr', null, h('th', { scope: 'col' }, 'Bereich'), ['Hoch', 'Mittel', 'Tief', 'Nicht prüfbar', 'Erfüllt'].map(t => h('th', { scope: 'col' }, t)))),
    h('tbody', null, bereiche.filter(z => z.zahlen).map(z => h('tr', null, h('th', { scope: 'row' }, BEREICH[z.bereich] ?? z.bereich),
      spalten.map(([feld, filter, text]) => h('td', null, h('a', {
        class: z.zahlen[feld] > 0 && filter.schwere ? `feld ${feld}` : z.zahlen[feld] > 0 ? '' : 'leise',
        href: befundadresse(id, { bereich: z.bereich, ...filter }), 'aria-label': `${BEREICH[z.bereich] ?? z.bereich}, ${text}: ${z.zahlen[feld]}`,
      }, z.zahlen[feld]))))))),
  h('p', { class: 'leise klein meldung' },
    fehlen && [`${fehlen} `, offen && [h('a', { href: `#/import?akte=${id}` }, 'ZIP importieren'), '. ']],
    teilweise && `${teilweise} `, ohneRegeln && `${ohneRegeln} `,
    zahlen.akzeptiert > 0 && [`Von ${anzahl(abweichungen, 'Abweichung', 'Abweichungen')} ${zahlen.akzeptiert === 1 ? 'ist' : 'sind'} `,
      h('a', { href: befundadresse(id, { akzeptiert: 'ja' }) }, `${zahlen.akzeptiert} bewusst akzeptiert`), '.']));
}

function stabil(s, id) {
  const kasten = (...inhalt) => h('section', { class: 'karte', 'aria-label': 'Stabilität' }, h('h2', null, 'Stabilität'), inhalt);
  if (!s) return kasten(h('p', { class: 'leise meldung' }, 'In den importierten Daten sind keine Ereignisse.'));
  return kasten(h('p', { class: 'leise klein meldung' }, `${s.worker} Worker · ${anzahl(s.tageGewaehlt, 'Tag', 'Tage')} gewählt`),
    kuerzer(s) && h('p', { class: 'leise klein' }, kuerzer(s)),
    s.oben.length ? h('div', { class: 'zeilen' }, s.oben.map(o => h('a', { class: 'zeile', href: befundadresse(id, { befund: o.regelId }) },
      h('span', null, h('b', null, o.text), h('span', { class: 'leise klein' }, `${o.worker} Worker${o.modul ? ` · auffällig in Verbindung mit ${o.modul}` : ''}`)), ' ', h('span', { class: 'wert gross' }, o.anzahl))))
      : h('p', { class: 'meldung' }, s.ruhig),
    s.nichtPruefbar > 0 && h('p', { class: 'klein' }, h('a', { href: befundadresse(id, { bereich: 'ereignis', status: 'NichtPruefbar' }) }, `${anzahl(s.nichtPruefbar, 'Regel', 'Regeln')} nicht prüfbar`)),
    h('p', { class: 'leise klein meldung' }, `${schwellentext(s.schwellen)}, Erfahrungswert fleXunite`));
}

async function seiteRegeln() {
  const r = await api('regeln');
  return h('div', null, h('h1', null, 'Regeln'), h('p', { class: 'leise' }, `Regelstand ${r.stand} · ${anzahl(r.anzahl, 'Regel', 'Regeln')}`),
    h('div', { class: 'karte schmal' },
      r.anzahl === 0 && h('p', null, 'Es sind noch keine Regeln vorhanden. Ohne Regeln gibt es keine Befunde.'),
      h('h2', null, 'Stand der Quelle zu alt'), h('p', { class: r.veraltet.length ? '' : 'leise' }, r.veraltet.length ? r.veraltet.join(', ') : 'Keine'),
      h('h2', { class: 'meldung' }, 'Nicht geladen'), r.fehler.length
        ? h('table', null, h('tbody', null, r.fehler.map(f => h('tr', null, h('td', null, f.datei), h('td', null, f.grund)))))
        : h('p', { class: 'leise' }, 'Keine')));
}
