'use strict';

const GRUPPEN = { Abweichend: 'Nach Aufgabe', NichtPruefbar: 'Nach Grund', NichtGelesen: 'Nach Grund' };
/** Befunde zu Verzeichnis und Mandant gehören zu keinem einzelnen System */
const mitSystemen = x => !['ad', 'entra', 'citrix'].includes(x.regel.bereich);

/** Was die Adresse verlangt. Ein Filter oder ein bestimmter Befund meint die Liste, sonst zeigt die Seite zusammengefasst, was zu tun ist. */
function befundfilter(frage, b) {
  const f = Object.fromEntries(['bereich', 'schwere', 'system', 'suche', 'befund', 'aufgabe', 'ansicht'].map(n => [n, frage.get(n) ?? '']));
  const gemeint = f.befund && b.befunde.find(x => x.regel.id === f.befund);
  const status = ERGEBNIS[frage.get('status')] ? frage.get('status') : frage.get('akzeptiert') ? 'Akzeptiert' : gemeint ? ergebnis(gemeint) : 'Abweichend';
  const einzeln = !GRUPPEN[status] || f.ansicht === 'einzeln' || (f.ansicht !== 'aufgaben' && Boolean(f.befund || f.bereich || f.schwere || f.system || f.suche));
  const wort = f.suche.trim().toLowerCase();
  const passt = x => (!f.bereich || x.regel.bereich === f.bereich) && (!f.schwere || x.regel.schwere === f.schwere)
    && (!f.system || (mitSystemen(x) && x.einzeln.some(e => gleich(e.system, f.system) && e.status === x.status)))
    && (!wort || [x.regel.id, x.titel, kurzname(x), ...x.einzeln.map(e => e.system)].some(t => t.toLowerCase().includes(wort)));
  return { ...f, status, einzeln, passt };
}

async function seiteBefunde(frage, id) {
  const [kopf, b] = await Promise.all([api(`akten/${id}/kopf`), api(`akten/${id}/befunde`)]), { akte } = kopf;
  if (b.regelstand === null) return h('div', null, aktenkopf(kopf, 'befunde'), ohneBewertung(kopf));
  const knoepfe = h('div', { class: 'teil' }), felder = h('div', { class: 'teil' }), inhalt = h('div', { class: 'teil' }), plan = h('div', { class: 'teil' }), meldung = h('div');
  const adresse = (f, neu) => `/akte/${id}/befunde?${new URLSearchParams(Object.entries({ status: f.status, bereich: f.bereich, schwere: f.schwere, system: f.system, suche: f.suche.trim(), ansicht: f.einzeln ? 'einzeln' : 'aufgaben', ...neu }).filter(([, w]) => w))}`;

  // Die Suche bleibt stehen, der Rest zeichnet sich beim Tippen neu
  let warte;
  const suchen = () => {
    ersetzeAdresse(adresse(befundfilter(ort().frage, b), { suche: suche.value.trim(), befund: '', aufgabe: '' }));
    zeichne(ort().frage);
  };
  const suche = h('input', { type: 'search', placeholder: 'Suchen', 'aria-label': 'Suchen in Befunden und Systemen', value: frage.get('suche') ?? '', input: () => {
    clearTimeout(warte);
    if (ungespeichert()) {
      // Bis zur Antwort zeigt das Feld, was gilt
      const wort = suche.value;
      suche.value = ort().frage.get('suche') ?? '';
      return mitRueckfrage(() => { suche.value = wort; suchen(); suche.focus(); });
    }
    warte = setTimeout(() => { if (suche.isConnected && !ungespeichert()) suchen(); }, 200);
  } });

  function zeichne(gefragt) {
    const f = befundfilter(gefragt, b), ziel = neu => adresse(f, neu), imFilter = b.befunde.filter(f.passt);
    const gezeigt = imFilter.filter(x => ergebnis(x) === f.status).sort(nachWirkung), gesucht = b.befunde.find(x => x.regel.id === f.befund);
    // Ist der gesuchte nicht mehr in der Liste, etwa nach dem Akzeptieren, geht es mit dem nächsten weiter
    const aktiv = f.einzeln && (gezeigt.includes(gesucht) ? gesucht : (gesucht && (gezeigt.find(x => nachWirkung(gesucht, x) < 0) ?? gezeigt.at(-1))) || gezeigt[0]);
    if (aktiv && gesucht && aktiv !== gesucht && ort().pfad === `/akte/${id}/befunde` && ort().frage.get('befund') === f.befund) ersetzeAdresse(ziel({ befund: aktiv.regel.id }));
    const aufgabe = aktiv && f.status === 'Abweichend' && b.aufgaben.find(a => a.regelIds.includes(aktiv.regel.id));
    knoepfe.replaceChildren(statusknoepfe(f.status, s => imFilter.filter(x => ergebnis(x) === s).length, s => '#' + ziel({ status: s })), h('span', { class: 'dehnen' }),
      umschalter(f, '#' + ziel({ ansicht: 'aufgaben', aufgabe: aufgabe?.id }), '#' + ziel({ ansicht: 'einzeln' })) ?? '');
    felder.replaceChildren(...filterfelder(f, ziel, b));
    plan.replaceChildren(f.status === 'Abweichend' && !f.einzeln && b.aufgaben.length > 0 ? planknopf(id, meldung) : '');
    inhalt.replaceChildren(f.einzeln ? einzelansicht(f, ziel, gezeigt, aktiv, akte, b) : f.status === 'Abweichend' ? aufgabenansicht(f, ziel, b, akte) : gruendeansicht(f, b, akte));
    seite.classList.toggle('befundseite', f.einzeln || f.status === 'Abweichend');
  }

  const seite = h('div', null, aktenkopf(kopf, 'befunde'), veraltethinweis(b, akte), h('div', { class: 'reihe filter' }, knoepfe), h('div', { class: 'reihe filter' }, suche, felder, h('span', { class: 'dehnen' }), plan), meldung, inhalt);
  zeichne(frage);
  return seite;
}

/** Alle Aufgaben als Excel, mit Feldern für Verantwortliche und Termine. Der Filter gilt dafür nicht. */
const planknopf = (id, ort) => knopf('Massnahmenplan (Excel)', e => versuche(ort, async () => { await ladeDatei(`akten/${id}/massnahmenplan`); melde('Der Massnahmenplan liegt bei den Downloads.'); }, e.currentTarget));

/** Akzeptiertes und nicht Gelesenes gibt es nicht in jeder Akte */
const statusknoepfe = (status, zahl, ziel) => h('div', { class: 'reihe filter', role: 'group', 'aria-label': 'Ergebnis' }, Object.entries(ERGEBNIS).map(([s, text]) => [s, text, zahl(s)])
  .filter(([s, , n]) => n || s === status || !['Akzeptiert', 'NichtGelesen'].includes(s)).map(([s, text, n]) => h('a', { class: 'knopf', href: ziel(s), 'aria-current': s === status && 'true' }, `${text} ${n}`)));

const umschalter = ({ status, einzeln }, gruppiert, liste) => GRUPPEN[status] && h('div', { class: 'umschalter', role: 'group', 'aria-label': 'Ansicht' },
  h('a', { href: gruppiert, 'aria-current': !einzeln && 'true' }, GRUPPEN[status]), h('a', { href: liste, 'aria-current': einzeln && 'true' }, 'Einzeln'));

function filterfelder(f, ziel, b) {
  const feld = (text, name, werte) => h('label', { class: `neben${f[name] ? ' gesetzt' : ''}` }, text, h('select', { 'aria-label': text, change: e => {
      const wahl = e.target.value;
      if (ungespeichert()) e.target.value = f[name]; // Bis zur Antwort zeigt das Feld, was gilt
      gehe(ziel({ [name]: wahl }));
    } },
    h('option', { value: '' }, 'alle'), werte.map(([w, t]) => h('option', { value: w, selected: w === f[name] }, t))));
  const bereiche = [...new Set([...Object.keys(BEREICH), ...Object.keys(b.zahlen)])].filter(n => b.zahlen[n]).map(n => [n, BEREICH[n] ?? n]);
  const systeme = [...new Set([...b.befunde.filter(mitSystemen).flatMap(x => x.einzeln.map(e => e.system)), f.system].filter(Boolean))].sort((a, c) => a.localeCompare(c, 'de-CH', { numeric: true }));
  return [feld('Schwere', 'schwere', Object.entries(SCHWERE)), feld('Bereich', 'bereich', bereiche), systeme.length > 1 && feld('System', 'system', systeme.map(n => [n, n])),
    (f.schwere || f.bereich || f.system || f.suche) && verweis('Filter zurücksetzen', '#' + ziel({ schwere: '', bereich: '', system: '', suche: '' }))].filter(Boolean);
}

/** Wie weit die Auswahl für das Gespräch ist. Steht über den offenen Befunden, damit niemand sie suchen muss. */
function gespraechszeile(akte, b) {
  const offen = b.befunde.filter(x => ergebnis(x) === 'Abweichend').length, n = b.auswahl.length;
  return akte.stand !== 'Abgeschlossen' && offen > 0 && h('p', { class: 'klein gespraechszeile' }, n ? `Fürs Gespräch gewählt: ${n} von ${Math.min(GEWAEHLT_HOECHSTENS, offen)}` : 'Fürs Gespräch ist noch nichts gewählt', ' · ',
    h('a', { href: `#/akte/${akte.id}/bericht` }, n ? 'Zum Bericht' : 'Vorschlag ansehen'));
}

/** In einer langen Liste führt Tab zu langsam zum Ziel: Pfeile wandern durch die Liste, «Zum Befund» führt hinaus. */
function mitPfeilen(e) {
  const weg = { ArrowDown: 1, ArrowUp: -1 }[e.key], eintraege = [...e.currentTarget.querySelectorAll('a')], ziel = weg && eintraege[eintraege.indexOf(document.activeElement) + weg];
  if (!ziel) return;
  e.preventDefault();
  ziel.focus();
}

function einzelansicht(f, ziel, gezeigt, aktiv, akte, b) {
  const offene = f.status === 'Abweichend';
  return h('div', { class: 'zweispaltig' }, h('div', { class: 'spalte1' },
    offene && gespraechszeile(akte, b), f.status === 'Erfuellt' && gezeigt.length > 0 && h('p', { class: 'leise klein sortierung' }, 'Die Titel nennen das Problem. Bei «Erfüllt» trifft es nicht zu.'),
    gezeigt.length ? [h('ul', { class: 'karte liste', 'aria-label': 'Befunde', keydown: mitPfeilen }, gezeigt.map(x => zeile(x, x === aktiv, ziel, b))), h('p', { class: 'leise klein meldung' }, 'Sortiert nach Schwere, Aufwand und Anzahl Systeme')]
      : h('div', { class: 'karte' }, h('p', { class: 'leise' }, f.bereich || f.schwere || f.system || f.suche ? 'Keine Befunde mit diesem Filter.' : 'Keine Befunde.')),
    offene && behobenenliste(b, akte)), aktiv ? befund(aktiv, akte, b) : h('div', { class: 'karte' }));
}

/** Eine Bewertung bleibt, wie sie ist. Gibt es neuere Regeln, soll das niemand übersehen. */
function veraltethinweis(b, akte) {
  if (!b.veraltet) return '';
  const meldung = h('div');
  const neu = e => {
    const gedrueckt = e.currentTarget;
    return mitRueckfrage(() => versuche(meldung, async () => { await api(`akten/${akte.id}/bewerten`, 'POST'); await zeige(); melde('Neu bewertet.'); }, gedrueckt));
  };
  return h('section', { class: 'karte breit veraltet', 'aria-label': 'Bewertung ist veraltet' }, h('div', { class: 'reihe' },
    h('p', { class: 'dehnen' }, h('b', { class: 'warnung' }, b.veraltet), akte.stand === 'Abgeschlossen' ? ' Die Akte ist abgeschlossen. Zum Neubewerten wieder öffnen.' : ' Befunde und Berichte zeigen noch den alten Stand.'),
    akte.stand !== 'Abgeschlossen' && knopf('Neu bewerten', neu)), meldung);
}

function zeile(x, aktiv, ziel, b) {
  const platz = b.auswahl.indexOf(x.regel.id) + 1;
  const zusatz = platz ? `Gespräch ${platz} ✓` : x.hinweis ? 'Annahme gilt nicht mehr' : !b.auswahl.length && b.vorschlag.includes(x.regel.id) && ergebnis(x) === 'Abweichend' ? 'Vorschlag fürs Gespräch' : '';
  return h('li', null, h('a', { href: '#' + ziel({ befund: x.regel.id }), 'aria-current': aktiv && 'true' },
    h('div', { class: 'titel' }, x.titel),
    h('div', { class: 'angaben' }, stufe(x), h('span', { class: 'leise' }, `${x.regel.id} · ${BEREICH[x.regel.bereich] ?? x.regel.bereich}`), x.regel.aufwand && h('span', { class: 'leise' }, `Aufwand ${AUFWAND[x.regel.aufwand]}`), fortschrittsfeld(x), zusatz && h('span', null, zusatz))),
  aktiv && knopf('Zum Befund', () => document.querySelector('.befund').focus(), 'zumbefund'));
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
  if (!x.regel.pruefung || ['ad', 'entra', 'citrix'].includes(x.regel.bereich)) return '';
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

const waehlknopf = (platz, waehle) => h('button', { type: 'button', id: 'waehlen', class: `knopf${platz ? ' haupt' : ''}`, 'aria-pressed': String(platz > 0), title: platz ? 'Klicken, um die Wahl aufzuheben' : 'Steht dann auf «Eine Seite» und in der Präsentation', click: waehle }, platz ? `Gespräch ${platz} ✓` : 'Fürs Gespräch wählen');

function befund(x, akte, b) {
  const pfad = `akten/${akte.id}/befunde/${encodeURIComponent(x.regel.id)}`;
  const kasten = h('section', { class: 'karte befund', 'aria-label': 'Befund', tabindex: '-1', 'data-befund': x.regel.id });
  const meldung = h('div');
  const speichere = (tun, gedrueckt, ...danach) => versuche(meldung, async () => { await tun(); await zeige(); melde(danach); }, gedrueckt);
  const bearbeitbar = akte.stand !== 'Abgeschlossen';

  function lesen() {
    const platz = b.auswahl.indexOf(x.regel.id) + 1, offen = x.status === 'Abweichend' && !x.akzeptiert;
    const waehle = e => speichere(() => api(`akten/${akte.id}/auswahl`, 'PUT',
      { regelIds: platz ? b.auswahl.filter(r => r !== x.regel.id) : [...b.auswahl, x.regel.id] }), e.currentTarget, platz ? 'Nicht mehr fürs Gespräch gewählt.' : `Fürs Gespräch gewählt, ${b.auswahl.length + 1} von ${GEWAEHLT_HOECHSTENS}.`);

    const ereignis = x.regel.ereignis && !(x.status === 'Abweichend' && !x.vorkommen);
    const auswertung = h('div', null, ereignis ? ereignisansicht(x, b) : x.regel.ereignis ? gelesenes(x, b) : einstellungsansicht(x, b));
    // Mit einer Anleitung ist die kurze Massnahme überflüssig, ausser der Berater hat sie selbst geschrieben
    const spruenge = h('div', { class: 'spruenge klein' });
    const warum = [h('h3', { class: 'warum' }, 'Warum wichtig'), h('p', null, x.begruendung), ...(x.fortschritt && x.massnahme === x.regel.massnahme ? [] : [h('h3', null, 'Massnahme'), h('p', null, x.massnahme)])], klappe = klappbar(auswertung);
    kasten.replaceChildren(
      h('div', { class: 'reihe' }, stufe(x), h('span', { class: 'leise' }, `${x.regel.id} · ${BEREICH[x.regel.bereich] ?? x.regel.bereich} · ${ERGEBNIS[ergebnis(x)].toLowerCase()}${x.regel.aufwand ? ` · Aufwand ${AUFWAND[x.regel.aufwand]}` : ''}`)),
      h('h2', null, x.titel),
      x.status === 'Erfuellt' ? h('p', { class: 'leise' }, 'Der Titel nennt das Problem. Hier trifft es nicht zu.') : '',
      spruenge,
      x.gelesenVorHaekchen && !x.kontrolle && bearbeitbar ? vorherhinweis() : '',
      kontrollkasten(x, akte),
      auswertung,
      ...(x.regel.ereignis && !(ereignis && ohneTreffer(x)) ? warum : []),
      x.fortschritt ? anleitungsansicht(akte, x, klappe) : '',
      x.regel.ereignis ? kiAnalyse(akte, x, klappe) : '',
      x.einzeln.length > 0 && !(ereignis && ohneTreffer(x)) && !['defender', 'fslogix', 'version', 'zustand'].includes(x.regel.bereich) ? h('details', null, h('summary', null, 'Einzelne Systeme'), h('table', null, h('tbody', null, x.einzeln.map(e =>
        h('tr', null, h('td', null, e.system), h('td', null, STATUS[e.status]), h('td', null, e.grund || e.gelesenWorte)))))) : '',
      ...(!x.regel.ereignis ? [] : ereignis && ohneTreffer(x) ? [h('details', null, h('summary', null, 'Falls es auftritt'), warum)] : []),
      ereignis ? ereignisangaben(x, b) : '',
      h('p', { class: 'leise klein meldung' }, 'Quelle: ', h('a', { href: x.regel.quelle, target: '_blank', rel: 'noopener noreferrer' }, x.regel.quelle), x.regel.quelleStandard && [', ', h('a', { href: x.regel.quelleStandard, target: '_blank', rel: 'noopener noreferrer' }, x.regel.quelleStandard)], ` · Stand der Quelle: ${datum(x.regel.geprueftAm)}`,
        x.bearbeitet && ' · Text angepasst', x.regel.programm && [h('br'), schwerebegruendung(x)]),
      x.akzeptiert ? h('p', { class: 'meldung' }, `Bewusst akzeptiert: ${x.akzeptiertWeil}`) : '',
      x.hinweis ? h('p', { class: 'meldung fehler' }, `${x.hinweis}. Bisherige Begründung: ${x.akzeptiertWeil}`) : '',
      meldung,
      bearbeitbar ? h('div', { class: 'reihe aktionen fest' },
        offen && (platz || b.auswahl.length < GEWAEHLT_HOECHSTENS ? waehlknopf(platz, waehle) : h('span', { class: 'leise' }, 'Drei Befunde sind gewählt. ', h('a', { href: `#/akte/${akte.id}/bericht` }, 'Auswahl ändern'))),
        knopf('Text bearbeiten', bearbeiten), h('span', { class: 'dehnen' }),
        offen && knopf('Bewusst akzeptieren', akzeptieren),
        x.akzeptiert && knopf('Nicht mehr akzeptieren', e => speichere(() => api(pfad + '/akzeptiert', 'DELETE'), e.currentTarget, 'Wieder offen: ', h('a', { href: befundadresse(akte.id, { befund: x.regel.id }) }, x.titel)))) : '');
    zeichneSpruenge(spruenge);
  }

  /** Ein langer Befund braucht Wegweiser. Ein Ziel, das er nicht hat, fehlt. */
  function zeichneSpruenge(ort) {
    const ziele = [['Anleitung', '.anleitung'], ['KI-Analyse', '.ki'], ['Warum wichtig', 'h3.warum']].filter(([, wo]) => kasten.querySelector(wo) && !kasten.querySelector(wo).closest('details'));
    const neu = ziele.map(([name]) => name).join();
    if (ort.dataset.ziele === neu) return;
    ort.dataset.ziele = neu;
    if (ziele.length > 1) ort.replaceChildren(h('span', { class: 'leise' }, 'Springen zu'), ...ziele.map(([name, wo]) => h('button', { type: 'button', class: 'sprung', click: () => {
      const da = kasten.querySelector(wo);
      da.scrollIntoView({ block: 'start' });
      da.tabIndex = -1;
      da.focus({ preventScroll: true });
    } }, name)));
  }

  function vorherhinweis() {
    return h('section', { class: 'kontrolle', 'aria-label': 'Vor dem Beheben gelesen' }, h('div', { class: 'verdacht' }, h('b', null, 'Gelesen, bevor der letzte Schritt abgehakt war.'),
      h('p', null, 'Ob die Änderung wirkt, zeigt erst ein neues Lesen. War sie beim Lesen schon gemacht, zählt das Gelesene als Kontrolle.'), h('div', { class: 'meldung' }, warSchonBehoben(akte.id, x, zeige))));
  }

  function formular(ueberschrift, felder, ja, tun, ...danach) {
    meldung.replaceChildren();
    const senden = h('button', { class: 'knopf haupt' }, ja);
    kasten.replaceChildren(h('h2', null, ueberschrift), h('form', { class: 'bewahren', novalidate: true, submit: e => { e.preventDefault(); speichere(tun, senden, ...danach); } },
      Object.entries(felder).map(([text, feld]) => h('label', null, text, feld)), meldung,
      h('div', { class: 'reihe aktionen' }, senden, knopf('Abbrechen', lesen)), h('div', { class: 'verlassen' })));
    Object.values(felder)[0].focus();
  }

  function bearbeiten() {
    const titel = h('input'), warum = h('textarea', { rows: 5 }), massnahme = h('textarea', { rows: 5 });
    // Woran die App erkennt, dass etwas noch nicht gespeichert ist
    [titel.defaultValue, warum.defaultValue, massnahme.defaultValue] = [x.titel, x.begruendung, x.massnahme];
    formular('Text bearbeiten', { 'Titel': titel, 'Warum wichtig': warum, 'Massnahme': massnahme }, 'Speichern',
      () => api(pfad, 'PUT', { titel: titel.value, begruendung: warum.value, massnahme: massnahme.value }), 'Der Text ist gespeichert.');
    kasten.querySelector('form').append(h('p', { class: 'leise klein meldung' }, 'Ein leeres Feld stellt den Text der Regel wieder her.'));
  }

  function akzeptieren() {
    const weil = h('textarea', { rows: 4 });
    formular(x.titel, { 'Begründung': weil }, 'Akzeptieren', () => api(pfad + '/akzeptiert', 'PUT', { weil: weil.value }),
      `Akzeptiert${b.auswahl.includes(x.regel.id) ? ' und nicht mehr fürs Gespräch gewählt' : ''}: `, h('a', { href: befundadresse(akte.id, { status: 'Akzeptiert', befund: x.regel.id }) }, x.titel));
    kasten.querySelector('form').append(h('p', { class: 'leise klein meldung' }, 'Der Kunde sieht diese Begründung in Bericht und Präsentation.'));
  }

  lesen();
  // Anleitung und KI-Analyse laden erst nachher
  new MutationObserver(() => { const ort = kasten.querySelector('.spruenge'); if (ort) zeichneSpruenge(ort); }).observe(kasten, { childList: true, subtree: true });
  return kasten;
}
