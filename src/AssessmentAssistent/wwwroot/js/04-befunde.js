'use strict';

async function seiteBefunde(frage, id) {
  const [kopf, b] = await Promise.all([api(`akten/${id}/kopf`), api(`akten/${id}/befunde`)]), { akte } = kopf;
  const status = STATUS[frage.get('status')] ? frage.get('status') : 'Abweichend';
  // Ein Filter oder ein bestimmter Befund meint die Liste. Sonst zeigt die Seite zusammengefasst, was zu tun ist.
  const einzeln = !GRUPPEN[status] || frage.get('ansicht') === 'einzeln' || (frage.get('ansicht') !== 'aufgaben' && ['befund', 'bereich', 'schwere', 'akzeptiert', 'system'].some(f => frage.get(f)));
  if (b.regelstand === null) return h('div', null, aktenkopf(kopf, 'befunde'), h('p', { class: 'karte schmal' }, OHNE_WORKER));
  if (einzeln) return einzelansicht(frage, status, kopf, b);
  const filter = [statusknoepfe(status, s => b.befunde.filter(x => x.status === s).length, s => befundadresse(id, { status: s })), h('span', { class: 'dehnen' }), umschalter(status, false, befundadresse(id, { status }), befundadresse(id, { status, ansicht: 'einzeln' }))];
  if (status === 'NichtPruefbar') return h('div', null, aktenkopf(kopf, 'befunde'), veraltethinweis(b, akte), h('div', { class: 'reihe filter' }, filter), gruendeansicht(b, akte));
  return h('div', { class: 'befundseite' }, aktenkopf(kopf, 'befunde'), veraltethinweis(b, akte), h('div', { class: 'reihe filter' }, filter), aufgabenansicht(frage.get('aufgabe'), b, akte));
}

const GRUPPEN = { Abweichend: 'Nach Aufgabe', NichtPruefbar: 'Nach Grund' };

const statusknoepfe = (status, zahl, ziel) => h('div', { class: 'reihe filter', role: 'group', 'aria-label': 'Ergebnis' }, Object.entries(STATUS).map(([s, text]) =>
  h('a', { class: 'knopf', href: ziel(s), 'aria-current': s === status && 'true' }, `${text} ${zahl(s)}`)));

const umschalter = (status, einzeln, gruppiert, liste) => GRUPPEN[status] && h('div', { class: 'umschalter', role: 'group', 'aria-label': 'Ansicht' },
  h('a', { href: gruppiert, 'aria-current': !einzeln && 'true' }, GRUPPEN[status]), h('a', { href: liste, 'aria-current': einzeln && 'true' }, 'Einzeln'));

function einzelansicht(frage, status, kopf, b) {
  const { akte } = kopf, id = akte.id;
  const bereich = frage.get('bereich') ?? '', stufe = frage.get('schwere') ?? '', akzeptiert = frage.get('akzeptiert') ?? '', system = frage.get('system') ?? '';
  const adresse = neu => {
    const f = new URLSearchParams(Object.entries({ status, bereich, schwere: stufe, akzeptiert, system, ansicht: 'einzeln', ...neu }).filter(([, w]) => w));
    return `/akte/${id}/befunde?${f}`;
  };
  // Dieselbe Zählung wie unter «Systeme»: ohne akzeptierte, ohne Verzeichnis und Mandant
  const aufSystem = x => !x.akzeptiert && !['ad', 'entra'].includes(x.regel.bereich) && x.einzeln.some(e => gleich(e.system, system) && e.status === x.status);

  // Die Zahlen auf den Knöpfen zählen dieselbe Liste, die ein Klick zeigt.
  const imFilter = b.befunde.filter(x => (!bereich || x.regel.bereich === bereich) && (!stufe || x.regel.schwere === stufe) && (!akzeptiert || x.akzeptiert) && (!system || aufSystem(x)));
  const sichtbar = imFilter.filter(x => x.status === status).sort(nachWirkung);
  const aktiv = sichtbar.find(x => x.regel.id === frage.get('befund')) ?? sichtbar[0];
  const aufgabe = aktiv && status === 'Abweichend' && b.aufgaben.find(a => a.regelIds.includes(aktiv.regel.id));

  const auswahlfeld = (text, name, wert, werte) => h('label', { class: 'neben' }, text, h('select', { 'aria-label': text, change: e => gehe(adresse({ [name]: e.target.value })) },
    h('option', { value: '' }, 'alle'), Object.entries(werte).map(([w, t]) => h('option', { value: w, selected: w === wert }, t))));
  const bereiche = Object.fromEntries(Object.keys(b.zahlen).map(n => [n, BEREICH[n] ?? n]));

  return h('div', { class: 'befundseite' }, aktenkopf(kopf, 'befunde'), veraltethinweis(b, akte),
    h('div', { class: 'reihe filter' }, statusknoepfe(status, s => imFilter.filter(x => x.status === s).length, s => '#' + adresse({ status: s })), h('span', { class: 'dehnen' }),
      umschalter(status, true, befundadresse(id, { status, ...(aufgabe && { aufgabe: aufgabe.id }) }), '#' + adresse({}))),
    h('div', { class: 'reihe filter' }, auswahlfeld('Schwere', 'schwere', stufe, SCHWERE), auswahlfeld('Bereich', 'bereich', bereich, bereiche),
      system && verweis(`Nur offene auf ${system} ✕`, '#' + adresse({ system: '' })), akzeptiert && verweis('Nur bewusst akzeptierte ✕', '#' + adresse({ akzeptiert: '' }))),
    h('div', { class: 'zweispaltig' },
      sichtbar.length ? h('div', { class: 'spalte1' }, h('p', { class: 'leise klein sortierung' }, 'Sortiert nach Schwere, Aufwand und Anzahl Systeme'),
        h('ul', { class: 'karte liste', 'aria-label': 'Befunde' }, sichtbar.map(x => zeile(x, x === aktiv, adresse, b))), status === 'Abweichend' && behobenenliste(b, akte))
        : h('div', { class: 'spalte1' }, h('div', { class: 'karte' }, h('p', { class: 'leise' }, 'Keine Befunde mit diesem Filter.')), status === 'Abweichend' && behobenenliste(b, akte)),
      aktiv ? befund(aktiv, akte, b) : h('div', { class: 'karte' })));
}

/** Eine Bewertung bleibt, wie sie ist. Gibt es neuere Regeln, soll das niemand übersehen. */
function veraltethinweis(b, akte) {
  if (!b.veraltet) return '';
  const meldung = h('div');
  const neu = e => {
    const gedrueckt = e.currentTarget;
    return mitRueckfrage(() => versuche(meldung, async () => { await api(`akten/${akte.id}/bewerten`, 'POST'); await zeige(); }, gedrueckt));
  };
  return h('section', { class: 'karte breit veraltet', 'aria-label': 'Bewertung ist veraltet' }, h('div', { class: 'reihe' },
    h('p', { class: 'dehnen' }, h('b', { class: 'warnung' }, b.veraltet), akte.stand === 'Abgeschlossen' ? ' Die Akte ist abgeschlossen. Zum Neubewerten wieder öffnen.' : ' Befunde und Berichte zeigen noch den alten Stand.'),
    akte.stand !== 'Abgeschlossen' && knopf('Neu bewerten', neu)), meldung);
}

function zeile(x, aktiv, adresse, b) {
  const platz = b.auswahl.indexOf(x.regel.id) + 1;
  const zusatz = platz ? `Befund ${platz} ✓` : x.akzeptiert ? 'akzeptiert' : x.hinweis ? 'Wert geändert' : '';
  return h('li', null, h('a', { href: '#' + adresse({ befund: x.regel.id }), 'aria-current': aktiv && 'true' },
    h('div', { class: 'titel' }, x.titel),
    h('div', { class: 'angaben' }, stufe(x), h('span', { class: 'leise' }, `${x.regel.id} · ${BEREICH[x.regel.bereich] ?? x.regel.bereich}`), x.regel.aufwand && h('span', { class: 'leise' }, `Aufwand ${AUFWAND[x.regel.aufwand]}`), fortschrittsfeld(x), zusatz && h('span', null, zusatz))));
}

function vorgabe({ vergleich, sollwerte }) {
  const oder = sollwerte.join(' oder ');
  const ohne = sollwerte.slice(0, 3).join(', ') + (sollwerte.length > 3 ? ` und ${sollwerte.length - 3} weitere` : '');
  return { Gleich: oder, Mindestens: `mindestens ${oder}`, Hoechstens: `höchstens ${oder}`, Enthaelt: `enthält ${sollwerte.join(', ')}`, Fehlt: sollwerte.length ? `ohne ${ohne}` : 'nicht gesetzt', FehltMuster: `ohne ${ohne}`, EnthaeltMuster: `Eintrag wie ${sollwerte.join(' und ')}`, NurMuster: `nur Einträge wie ${sollwerte.join(', ')}`, Anzahl: `Anzahl ${oder}` }[vergleich];
}

/** Name der Einstellung, des Programms oder des Ereignisses */
const kurzname = x => x.name ?? x.regel.programm?.produktname ?? x.titel;

/** Wie Windows die Einstellung nennt, was dort steht und was die Regel verlangt. Verzeichnis und Mandant haben keinen solchen Namen. */
function technisch(x) {
  if (!x.regel.pruefung || ['ad', 'entra'].includes(x.regel.bereich)) return '';
  const teile = x.regel.pruefung.pfade[0].split('/').slice(1), name = teile[0]?.startsWith('HK') ? teile.join('\\') : teile.at(-1);
  return h('details', { class: 'klein technisch' }, h('summary', { class: 'leise' }, 'Technischer Name'), h('code', null, name), h('div', { class: 'leise' }, `gelesen ${x.gelesen || 'nichts'}, Soll ${vorgabe(x.regel.pruefung)} · Regel ${x.regel.id}`));
}

const NAMEN_SOFORT = 20;

/** Betroffene Konten oder Ausnahmen von Richtlinien, untereinander. Lange Listen klappen auf. */
function namenzeile(x) {
  if (!x.einzelheiten?.length || nenntKonten(x)) return '';
  const zeilen = namen => namen.map(n => h('div', null, n)), rest = x.einzelheiten.slice(NAMEN_SOFORT), fehlen = x.einzelheitenGesamt - x.einzelheiten.length;
  return h('tr', null, h('td', null, x.regel.einzelheiten?.endsWith('/Ausnahmen') ? 'Ausnahmen' : 'Namen'), h('td', { colspan: 2, class: 'namen' }, zeilen(x.einzelheiten.slice(0, NAMEN_SOFORT)),
    rest.length > 0 && h('details', null, h('summary', null, `${rest.length} weitere anzeigen`), zeilen(rest)),
    fehlen > 0 && h('div', { class: 'leise' }, `und ${fehlen} weitere, die das ZIP nicht nennt`)));
}

/** Wie viele Systeme abweichen. Hat die Regel Worker und Server geprüft, stehen sie getrennt. */
function betroffene(x) {
  const von = `von ${anzahl(x.geprueft, 'geprüften System', 'geprüften Systemen')}`, abweichend = x.einzeln.filter(e => e.status === 'Abweichend');
  if (!abweichend.some(e => e.rolle)) return `${x.betroffen} ${von}`;
  return [['Worker', 'Server'].map(rolle => [rolle, abweichend.filter(e => e.rolle === rolle).map(e => e.system)]).filter(([, namen]) => namen.length)
    .map(([rolle, namen], i) => [i > 0 && ', ', h('b', null, `${namen.length} ${rolle}`), ` (${aufzaehlung(namen, 5)})`]), ` ${von}`];
}

/** Was gelesen wurde und was gilt: bei einer Einstellung der Wert, bei einer Ereignisregel die Häufungen. */
function gelesenes(x, b) {
  const kopf = (...texte) => h('thead', null, h('tr', null, texte.map(t => h('th', { scope: 'col' }, t))));
  const systeme = [h('tr', null, h('td', null, 'Betroffen'), h('td', { colspan: 2 }, betroffene(x))),
    x.grund && h('tr', null, h('td', null, x.regel.programm ? 'Hinweis' : 'Lücken'), h('td', { colspan: 2 }, x.grund))];
  if (x.regel.pruefung)
    return h('table', null, kopf('', 'Gelesen', x.regel.erfahrungswert ? 'Erfahrungswert fleXunite' : 'Vorgabe des Herstellers'), h('tbody', null,
      h('tr', null, h('td', null, kurzname(x), technisch(x)), h('td', null, x.gelesenWorte || '–'), h('td', null, x.sollWorte)), namenzeile(x), systeme));
  if (x.regel.programm)
    return h('div', null, h('table', null, kopf('', 'Gelesen', 'Behoben ab'), h('tbody', null, h('tr', null, h('td', null, 'Version'), h('td', null, x.gelesen || '–'), h('td', null, x.behobenAb || '–')), systeme)), lueckentabelle(x));
  return h('div', null,
    x.auffaellig?.length ? h('table', { class: 'haeufungen' }, h('thead', null, h('tr', null, h('th', { scope: 'col' }, 'Ereignis'), zahlkopf('Anzahl'), zahlkopf(system(x)))),
      h('tbody', null, x.auffaellig.map(a => h('tr', null, h('td', null, a.programm || a.modul || x.titel, a.programm && a.modul && h('div', { class: 'leise klein' }, `auffällig in Verbindung mit ${a.modul}`),
        a.code && h('div', { class: 'leise klein' }, `Code ${a.code}`)), zahlfeld(a.anzahl), zahlfeld(a.worker))))) : '',
    h('table', null, h('tbody', null, !x.auffaellig?.length && h('tr', null, h('td', null, 'Gelesen'), h('td', { colspan: 2 }, x.gelesen || '–')),
      h('tr', null, h('td', null, 'Auffällig'), h('td', { colspan: 2 }, `${x.regel.ereignis.abEinem ? 'Schon ab einem Ereignis' : (x.fuerServer ? serverschwelle : schwellentext)(b.schwellen)}, Erfahrungswert fleXunite`)), systeme)));
}

function befund(x, akte, b) {
  const pfad = `akten/${akte.id}/befunde/${encodeURIComponent(x.regel.id)}`;
  const kasten = h('section', { class: 'karte befund', 'aria-label': 'Befund' });
  const meldung = h('div');
  const speichere = (tun, gedrueckt) => versuche(meldung, async () => { await tun(); await zeige(); }, gedrueckt);
  const bearbeitbar = akte.stand !== 'Abgeschlossen';

  function lesen() {
    const platz = b.auswahl.indexOf(x.regel.id) + 1, offen = x.status === 'Abweichend' && !x.akzeptiert;
    const waehle = e => speichere(() => api(`akten/${akte.id}/auswahl`, 'PUT',
      { regelIds: platz ? b.auswahl.filter(r => r !== x.regel.id) : [...b.auswahl, x.regel.id] }), e.currentTarget);
    const uebernimm = e => speichere(() => api(`akten/${akte.id}/auswahl`, 'PUT', { regelIds: b.vorschlag }), e.currentTarget);

    const ereignis = x.regel.ereignis && !(x.status === 'Abweichend' && !x.vorkommen);
    const auswertung = h('div', null, ereignis ? ereignisansicht(x, b) : x.regel.ereignis ? gelesenes(x, b) : einstellungsansicht(x, b));
    // Mit einer Anleitung ist die kurze Massnahme überflüssig, ausser der Berater hat sie selbst geschrieben
    const warum = [h('h3', null, 'Warum wichtig'), h('p', null, x.begruendung), ...(x.fortschritt && x.massnahme === x.regel.massnahme ? [] : [h('h3', null, 'Massnahme'), h('p', null, x.massnahme)])], klappe = klappbar(auswertung);
    kasten.replaceChildren(
      h('div', { class: 'reihe' }, stufe(x), h('span', { class: 'leise' }, `${x.regel.id} · ${BEREICH[x.regel.bereich] ?? x.regel.bereich} · ${STATUS[x.status].toLowerCase()}${x.regel.aufwand ? ` · Aufwand ${AUFWAND[x.regel.aufwand]}` : ''}`)),
      h('h2', null, x.titel),
      kontrollkasten(x, akte),
      auswertung,
      x.fortschritt ? anleitungsansicht(akte, x, klappe) : '',
      x.regel.ereignis ? kiAnalyse(akte, x, klappe) : '',
      x.einzeln.length > 0 && !(ereignis && ohneTreffer(x)) && !['defender', 'fslogix', 'version', 'zustand'].includes(x.regel.bereich) ? h('details', null, h('summary', null, 'Einzelne Systeme'), h('table', null, h('tbody', null, x.einzeln.map(e =>
        h('tr', null, h('td', null, e.system), h('td', null, STATUS[e.status]), h('td', null, e.grund || e.gelesenWorte)))))) : '',
      ...(!x.regel.ereignis ? [] : ereignis && ohneTreffer(x) ? [h('details', null, h('summary', null, 'Falls es auftritt'), warum)] : warum),
      ereignis ? ereignisangaben(x, b) : '',
      h('p', { class: 'leise klein meldung' }, 'Quelle: ', h('a', { href: x.regel.quelle, target: '_blank', rel: 'noopener noreferrer' }, x.regel.quelle), x.regel.quelleStandard && [', ', h('a', { href: x.regel.quelleStandard, target: '_blank', rel: 'noopener noreferrer' }, x.regel.quelleStandard)], ` · Stand der Quelle: ${datum(x.regel.geprueftAm)}`,
        x.bearbeitet && ' · Text angepasst', x.regel.programm && [h('br'), schwerebegruendung(x)]),
      x.akzeptiert ? h('p', { class: 'meldung' }, `Bewusst akzeptiert: ${x.akzeptiertWeil}`) : '',
      x.hinweis ? h('p', { class: 'meldung fehler' }, `${x.hinweis}. Bisherige Begründung: ${x.akzeptiertWeil}`) : '',
      meldung,
      bearbeitbar ? h('div', { class: 'reihe aktionen' },
        offen && (platz ? knopf(`Als Befund ${platz} gewählt ✓`, waehle, 'haupt')
          : b.auswahl.length < 3 ? knopf('Als Befund wählen', waehle) : h('span', { class: 'leise' }, 'Drei Befunde sind gewählt')),
        offen && !b.auswahl.length && b.vorschlag.length > 0 && knopf(`Vorschlag übernehmen (${b.vorschlag.length})`, uebernimm),
        knopf('Text bearbeiten', bearbeiten), h('span', { class: 'dehnen' }),
        offen && knopf('Bewusst akzeptieren', akzeptieren),
        x.akzeptiert && knopf('Nicht mehr akzeptieren', e => speichere(() => api(pfad + '/akzeptiert', 'DELETE'), e.currentTarget))) : '');
  }

  function formular(ueberschrift, felder, ja, tun) {
    meldung.replaceChildren();
    const senden = h('button', { class: 'knopf haupt' }, ja);
    kasten.replaceChildren(h('h2', null, ueberschrift), h('form', { class: 'bewahren', novalidate: true, submit: e => { e.preventDefault(); speichere(tun, senden); } },
      Object.entries(felder).map(([text, feld]) => h('label', null, text, feld)), meldung,
      h('div', { class: 'reihe aktionen' }, senden, knopf('Abbrechen', lesen)), h('div', { class: 'verlassen' })));
    Object.values(felder)[0].focus();
  }

  function bearbeiten() {
    const titel = h('input'), warum = h('textarea', { rows: 5 }), massnahme = h('textarea', { rows: 5 });
    // Woran die App erkennt, dass etwas noch nicht gespeichert ist
    [titel.defaultValue, warum.defaultValue, massnahme.defaultValue] = [x.titel, x.begruendung, x.massnahme];
    formular('Text bearbeiten', { 'Titel': titel, 'Warum wichtig': warum, 'Massnahme': massnahme }, 'Speichern',
      () => api(pfad, 'PUT', { titel: titel.value, begruendung: warum.value, massnahme: massnahme.value }));
    kasten.querySelector('form').append(h('p', { class: 'leise klein meldung' }, 'Ein leeres Feld stellt den Text der Regel wieder her.'));
  }

  function akzeptieren() {
    const weil = h('textarea', { rows: 4 });
    formular(x.titel, { 'Begründung': weil }, 'Akzeptieren', () => api(pfad + '/akzeptiert', 'PUT', { weil: weil.value }));
    kasten.querySelector('form').append(h('p', { class: 'leise klein meldung' }, 'Der Kunde sieht diese Begründung in Bericht und Präsentation.'));
  }

  lesen();
  return kasten;
}
