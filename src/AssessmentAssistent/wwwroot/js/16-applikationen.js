'use strict';

/** Filter mit Anzahl und Suche über einer Tabelle
 * @param arten Name des Filters, Text und Prüfung je Zeile. Der erste gilt zu Beginn. */
function filterbar(zeilen, arten, zeichne, name) {
  // Filter und Suche stehen im Verlauf des Browsers: «Zurück» zeigt wieder dieselbe Liste
  const gemerkt = history.state?.filter;
  let art = gemerkt && arten[gemerkt.art] ? gemerkt.art : Object.keys(arten)[0];
  const ort = h('div'), gezeigt = h('p', { class: 'nurvorlesen', role: 'status' });
  const suche = h('input', { type: 'search', placeholder: 'Name oder Hersteller', 'aria-label': 'Suchen in Name und Hersteller', value: gemerkt?.wort ?? '', input: () => filtere() });
  const knoepfe = Object.entries(arten).map(([a, [text, passt]]) => [a, h('button', { type: 'button', class: 'knopf', click: () => { art = a; filtere(); } }, `${text} ${zeilen.filter(passt).length}`)]);
  function filtere(sagen = true) {
    const wort = suche.value.trim().toLowerCase(), treffer = zeilen.filter(arten[art][1]).filter(z => `${z.name} ${z.hersteller}`.toLowerCase().includes(wort));
    ort.replaceChildren(...(treffer.length ? [zeichne(treffer)].flat().filter(Boolean) : [h('p', { class: 'leise meldung' }, zeilen.length ? 'Keine Applikation mit diesem Filter.' : 'Es ist noch keine Applikation bekannt.')]));
    for (const [a, k] of knoepfe) a === art ? k.setAttribute('aria-current', 'true') : k.removeAttribute('aria-current');
    if (sagen) history.replaceState({ ...history.state, filter: { art, wort: suche.value } }, '');
    if (sagen) gezeigt.textContent = anzahl(treffer.length, 'Applikation', 'Applikationen');
  }
  filtere(false);
  return [h('div', { class: 'reihe filter' }, h('div', { class: 'reihe filter', role: 'group', 'aria-label': name }, knoepfe.map(([, k]) => k)), h('span', { class: 'dehnen' }), suche), gezeigt, ort];
}

const zusatz = text => h('div', { class: 'leise klein' }, text);
const teilweiseNicht = a => a.teilweise && zusatz(`nicht prüfbar auf ${a.teilweise}`);
const nichtPruefbar = grund => [h('span', { class: 'leise' }, 'nicht prüfbar'), zusatz(grund)];

async function seiteApplikationen(alle) {
  const [{ liste, kunden }, { zeilen }] = await Promise.all([api('applikationen/warnungen'), api('applikationen')]);
  const summe = kunden.reduce((n, k) => n + k.warnungen.length, 0);
  const reiter = (text, ziel, zahl, aktiv) => h('a', { href: '#/applikationen' + ziel, 'aria-current': aktiv && 'page' }, text, ' ', h('span', { class: 'leise' }, zahl));
  return h('div', null, h('h1', null, 'Bekannte Applikationen'),
    h('p', { class: 'leise' }, 'Aus allen Importen auf diesem Gerät · ', liste.erstellt ? `Sicherheitsliste vom ${tag(liste.erstellt)}` : 'keine Sicherheitsliste'),
    h('nav', { class: 'reiter', 'aria-label': 'Bekannte Applikationen' }, reiter('Warnungen', '', summe, !alle), reiter('Alle Applikationen', '/alle', zeilen.length, alle)),
    liste.alt && h('p', { class: 'karte schmal' }, h('span', { class: 'warnung' }, `Die Sicherheitsliste ist ${anzahl(liste.tage, 'Tag', 'Tage')} alt.`), ' Neuere Lücken fehlen hier. ', h('a', { href: '#/einstellungen' }, 'In den Einstellungen'), ' eine neue laden.'),
    !liste.erstellt && h('p', { class: 'karte schmal' }, h('a', { href: '#/einstellungen' }, 'In den Einstellungen'), ' die Sicherheitsliste laden. Ohne sie ist nichts auf Lücken geprüft.'),
    alle ? alleApplikationen(zeilen) : warnungenJeKunde(kunden));
}

function warnungenJeKunde(kunden) {
  const mit = kunden.filter(k => k.warnungen.length), ohne = kunden.filter(k => !k.warnungen.length);
  const zeile = (w, k) => [h('b', null, w.name), w.gelesen, w.behobenAb,
    [w.luecken, w.ausgenutzt > 0 && [', ', h('span', { class: 'warnung' }, `davon ${w.ausgenutzt} ausgenutzt`)], w.seitDemLesen > 0 && zusatz(w.seitDemLesen === w.luecken ? 'neu seit dem Lesen' : `${w.seitDemLesen} davon neu seit dem Lesen`)],
    [systemtext(w, { worker: k.workerGesamt, server: k.serverGesamt }), w.ungeprueft.length > 0 && zusatz(`nicht prüfbar auf ${aufzaehlung(w.ungeprueft, 4)}`)],
    w.schwere ? [schwere(w.schwere), ' ', w.imBefund ? h('a', { href: befundadresse(k.akteId, { bereich: 'programm', befund: w.produktId }), 'aria-label': `Befund zu ${w.name} bei ${k.kunde} ansehen` }, 'ansehen') : zusatz('neu, noch nicht im Befund')] : h('span', { class: 'leise' }, 'noch in der Frist')];
  const luecke = k => k.nichtGelesen.length > 0 && `Auf ${anzahl(k.nichtGelesen.length, 'System', 'Systemen')} nicht gelesen: ${aufzaehlung(k.nichtGelesen, 4)}.`;
  const karte = k => h('section', { class: 'karte breit auswertung', 'aria-label': k.kunde }, h('h2', null, h('a', { href: `#/akte/${k.akteId}/programme` }, k.kunde)),
    h('p', { class: 'leise' }, `${k.warnungen.length} von ${anzahl(k.applikationen, 'Applikation', 'Applikationen')} ${k.warnungen.length === 1 ? 'hat' : 'haben'} bekannte Lücken, ${k.nichtPruefbar} ${k.nichtPruefbar === 1 ? 'ist' : 'sind'} nicht prüfbar. Gelesen am ${datum(k.datenVom)}.`),
    tabelle(['Applikation', 'Installiert', 'Behoben ab', 'Lücken', 'Systeme', 'Warnung'], k.warnungen.map(w => zeile(w, k))), luecke(k) && h('p', { class: 'leise klein meldung' }, luecke(k)));
  return [mit.map(karte), !kunden.length && h('p', { class: 'karte schmal' }, 'Es gibt noch keine offene Akte. Importieren Sie ein ZIP des Sammlers.'),
    ohne.length > 0 && h('section', { class: 'karte breit', 'aria-label': 'Ohne Warnung' }, h('h2', null, 'Ohne Warnung'), h('p', { class: 'leise' }, '«Nicht prüfbar» heisst nicht, dass eine Applikation sicher ist.'),
      tabelle(['Kunde', 'Stand'], ohne.map(k => [h('a', { href: `#/akte/${k.akteId}/programme` }, k.kunde), k.grund ? h('span', { class: 'leise' }, `Nicht geprüft: ${k.grund}`)
        : [`${anzahl(k.applikationen, 'Applikation', 'Applikationen')}, ${k.nichtPruefbar} davon nicht prüfbar`, luecke(k) && zusatz(luecke(k))]]))),
    h('p', { class: 'leise klein meldung' }, 'Der Vergleich läuft auf diesem Gerät und rechnet mit dem heutigen Datum und der geladenen Sicherheitsliste. Seit dem Lesen kann der Kunde aktualisiert haben. Abgeschlossene Akten fehlen hier. «Ausgenutzt» laut Verzeichnis der US-Behörde CISA, Schwere und Frist sind Erfahrungswerte fleXunite.')];
}

function alleApplikationen(zeilen) {
  const zeile = a => [h('b', { class: 'umbruch' }, a.name), a.hersteller, a.geprueft ? ['prüfbar', a.neuste && zusatz(`neuste Version ${a.neuste}`)] : nichtPruefbar(a.grund),
    [datum(a.bekanntSeit), a.neu && [' ', h('span', { class: 'marke' }, 'neu')]], anzahl(a.kunden, 'Akte', 'Akten')];
  return [filterbar(zeilen, { alle: ['Alle', () => true], geprueft: ['Prüfbar', a => a.geprueft], offen: ['Nicht prüfbar', a => !a.geprueft] },
    treffer => h('section', { class: 'karte breit', 'aria-label': 'Applikationen' }, tabelle(['Applikation', 'Hersteller', 'Prüfung auf Lücken', 'Bekannt seit', 'Kommt vor in'], treffer.map(zeile))), 'Prüfung'),
  h('p', { class: 'leise klein meldung' }, 'Neue Applikationen kommen bei jedem Import von selbst dazu. Gespeichert sind nur Name, Hersteller und Datum, nicht der Kunde.', h('br'),
    'Kommt eine Applikation in keiner Akte mehr vor, verschwindet sie auch hier. Die Liste verlässt dieses Gerät nicht.')];
}

/** Ganz ohne Aussage. Fehlt sie nur auf einzelnen Systemen, steht das in der Zeile */
const istNichtPruefbar = a => a.aussage === 'NichtPruefbar';

/** Karte auf der Seite «Programme» einer Akte */
function applikationenDerAkte(zeilen, p, ohneUpdates) {
  const betroffen = a => systemtext({ worker: a.betroffeneWorker, server: a.betroffeneServer }, p);
  // Mit mehreren Versionen sagt erst das System, wo die ältere steht
  const neuer = a => a.neuer.map(n => zusatz(a.versionen.length > 1 || a.neuer.length > 1 ? `neuere Version: ${n.gelesen} → ${n.neuste}, ${systemtext(n, p)}` : `neuere Version ${n.neuste}`));
  const ergebnis = a => [a.aussage === 'NichtPruefbar' ? nichtPruefbar(a.grund) : a.aussage === 'Luecken' ? [h('span', { class: 'warnung' }, anzahl(a.luecken, 'Lücke', 'Lücken')), zusatz(`betrifft ${betroffen(a)}`)] : 'keine Lücke am Lesetag', teilweiseNicht(a),
    a.lautNeuerListe > 0 && h('div', { class: 'warnung klein' }, `laut neuerer Liste ${anzahl(a.lautNeuerListe, 'Lücke', 'Lücken')}, bitte neu bewerten`),
    a.seitDemLesen > 0 && zusatz(`seither ${a.seitDemLesen} bekannt geworden, behoben ab ${a.behobenAb}`), neuer(a)];
  return [filterbar(zeilen, { alle: ['Alle', () => true], luecken: ['Mit Lücken', a => a.aussage === 'Luecken'], keine: ['Ohne Lücken', a => a.aussage === 'Keine'], offen: ['Nicht prüfbar', istNichtPruefbar], neuer: ['Neuere Version', a => a.neuer.length > 0] },
    treffer => tabelle(['Applikation', 'Installiert', 'Systeme', 'Ergebnis'], treffer.map(a => [[h('b', { class: 'umbruch' }, a.name), a.hersteller && zusatz(a.hersteller)], a.versionen.join(', ') || '–', systemtext(a, p), ergebnis(a)])), 'Ergebnis'),
  h('p', { class: 'leise klein meldung' }, '«Nicht prüfbar» heisst nicht, dass eine Applikation sicher ist.', ohneUpdates && ' Updates mit KB-Nummer, meist zu Office, sind nicht mitgezählt.',
    p.listeVom && [h('br'), `Neuere Versionen laut Paketverzeichnis winget, Stand ${tag(p.listeVom)}. Die Angaben pflegt dort die Gemeinschaft, nicht immer der Hersteller. Eine ältere Version kann gewollt sein.`])];
}

/** Nach einem Import: was bisher in keiner Akte vorkam */
const neueApplikationen = namen => namen.length > 0 && h('p', null, h('b', null, anzahl(namen.length, 'neue Applikation', 'neue Applikationen')), ` ${namen.length === 1 ? 'ist' : 'sind'} jetzt bekannt: ${aufzaehlung(namen, 4)}. `, h('a', { href: '#/applikationen/alle' }, 'Bekannte Applikationen ansehen'));
