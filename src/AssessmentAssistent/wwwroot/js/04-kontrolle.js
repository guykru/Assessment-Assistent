'use strict';

// Was nach dem neuen Lesen aus einem Befund wurde. Der Server rechnet, hier stehen nur die Worte.

const KONTROLLE = {
  Behoben: ['✓ behoben', 'gut'], NichtMehrAufgetreten: ['✓ nicht mehr aufgetreten', 'gut'], NichtMehrAuffaellig: ['✓ nicht mehr auffällig', 'gut'],
  BestehtNoch: ['besteht noch', 'warnung'], TrittWeiterAuf: ['tritt weiter auf', 'warnung'], WiederAufgetreten: ['wieder aufgetreten', 'warnung'],
  NichtNeuGelesen: ['nicht neu gelesen', 'leise'], NichtPruefbar: ['Kontrolle nicht möglich', 'leise'], ZuFrueh: ['zu früh für eine Aussage', 'leise'],
};
const kontrollzeichen = stand => h('span', { class: KONTROLLE[stand][1] }, KONTROLLE[stand][0]);

const mitStand = (k, ...staende) => k.systeme.filter(s => staende.includes(s.stand));
const kontrollnamen = liste => aufzaehlung(namensreihen(liste.map(s => s.system)), 5);

function kontrollsatz(x) {
  const k = x.kontrolle, seit = tag(k.behebend), schlecht = mitStand(k, 'BestehtNoch', 'TrittWeiterAuf');
  return {
    Behoben: () => 'Der Befund ist behoben.',
    BestehtNoch: () => `Auf ${schlecht.length} von ${anzahl(k.systeme.length, 'System', 'Systemen')} besteht der Befund noch.`,
    WiederAufgetreten: () => `Der Fehler war weg und ist wieder da: ${kontrollnamen(schlecht)}.`,
    NichtNeuGelesen: () => `Noch nicht neu gelesen: ${kontrollnamen(mitStand(k, 'NichtNeuGelesen'))}.`,
    NichtPruefbar: () => `Nicht prüfbar: ${kontrollnamen(mitStand(k, 'NichtPruefbar'))}.`,
    NichtMehrAufgetreten: () => `Seit dem ${seit} nicht mehr aufgetreten.`,
    NichtMehrAuffaellig: () => `Seit dem ${seit} nicht mehr auffällig, nur noch vereinzelt aufgetreten.`,
    TrittWeiterAuf: () => `Auch nach dem ${seit} aufgetreten: ${kontrollnamen(schlecht)}.`,
    ZuFrueh: () => `Seit dem ${seit} ${k.systeme.some(s => s.stand === 'ZuFrueh' && s.grund) ? 'nur vereinzelt' : 'nicht'} aufgetreten. Für eine Aussage ist es noch zu früh.`,
  }[k.stand]();
}

function kontrollrat(x, akte) {
  const k = x.kontrolle, fehlen = mitStand(k, 'NichtNeuGelesen'), noch = mitStand(k, 'BestehtNoch');
  if (k.weg) return '';
  const lesen = akte.stand !== 'Abgeschlossen' && h('p', null, verweis('ZIP importieren', `#/import?akte=${akte.id}`));
  if (noch.length) return [h('p', null, `Nachsehen, warum ${kontrollnamen(noch)} die Änderung nicht ${noch.length === 1 ? 'erhielt' : 'erhielten'}${noch.some(s => s.rolle === 'Worker') ? ', zum Beispiel weil noch das alte Image läuft' : ''}.`),
    h('p', null, 'Danach unten «Von vorne beginnen» und die Schritte noch einmal durchgehen.')];
  if (k.stand === 'TrittWeiterAuf' || k.stand === 'WiederAufgetreten') return h('p', null, 'Es war vermutlich eine andere Ursache. Unten die übrigen Prüfungen durchgehen oder die Angaben für den Hersteller kopieren.');
  if (k.stand === 'ZuFrueh') return h('p', null, `Sind ${k.noetig} Tage seit dem Beheben vergangen, noch einmal lesen.`);
  return [h('p', null, fehlen.length ? `${kontrollnamen(fehlen)} mit dem Sammler neu lesen und das ZIP importieren.` : 'Den Grund in der Tabelle beheben und noch einmal lesen.'), akte.stand !== 'Abgeschlossen' && auftragskasten(akte).ort, lesen];
}

const AUFTRAGSBEREICH = { ...BEREICH, 'teams-edge': 'Teams und Edge', 'entra-rollen': 'Administratoren' };
const auftragsbereiche = (a, s) => s.bereiche.map(b => b === 'ereignis' ? `Ereignisse der letzten ${a.tage} Tage` : AUFTRAGSBEREICH[b] ?? b).join(', ');

/** Was der Sammler für alle wartenden Befunde dieses Kunden neu lesen muss. Lädt sich selbst, leer ohne wartende Befunde. */
function auftragskasten(akte) {
  const ort = h('div', { class: 'auftrag' });
  const neu = () => api(`akten/${akte.id}/kontrolle`).then(auftraege => ort.replaceChildren(...auftraege.flatMap(a => {
    const pfad = `/api/akten/${akte.id}/kontrolle/${a.modus}`, n = a.systeme.length, entra = a.modus === 'EntraId', gleiche = gruppiert(a.systeme, s => auftragsbereiche(a, s));
    const namen = new Set(a.systeme.map(s => s.name)).size;
    return [h('p', null, `${a.befunde === 1 ? '1 Befund wartet' : `${a.befunde} Befunde warten`} auf die Kontrolle${entra ? ' in Entra ID' : ''}.${entra ? '' : ` Der Sammler liest dafür nur ${anzahl(namen, 'System', 'Systeme')}${namen < a.gesamt ? ` statt ${a.gesamt}` : ''}.`}`),
      h('table', { class: 'stapel', 'aria-label': entra ? 'Auftrag für Entra ID' : 'Auftrag für den Sammler' }, h('thead', null, h('tr', null, ['System', 'Bereiche'].map(t => h('th', { scope: 'col' }, t)))),
        h('tbody', null, gleiche.map(([bereiche, eigene]) => h('tr', null, h('td', { 'data-spalte': 'System' }, h('div', null, entra ? 'Entra ID' : aufzaehlung(namensreihen(eigene.map(s => s.name)), 5))), h('td', { 'data-spalte': 'Bereiche' }, h('div', null, bereiche)))))),
      a.ohne.length > 0 && h('p', { class: 'warnung' }, `Nicht im Auftrag, weil der Sammler den Namen nicht annimmt: ${aufzaehlung(a.ohne, 5)}.`),
      h('div', { class: 'reihe meldung' }, h('a', { href: `${pfad}/paket`, download: '', class: 'knopf haupt' }, 'Sammler mit Auftrag herunterladen'), h('a', { href: `${pfad}/auftrag`, download: '', class: 'knopf' }, 'Nur Auftrag')),
      h('p', { class: 'leise klein' }, entra ? 'Der Auftrag enthält keine Angaben über den Kunden. Den Sammler auf einem Rechner mit Zugang zum Internet starten.'
        : `Der Auftrag enthält ${n === 1 ? 'den Namen dieses Systems' : `die Namen dieser ${namen} Systeme`}, sonst nichts über den Kunden. Den Sammler auf dem Verwaltungsserver starten.`, ' Danach das ZIP importieren. Alle anderen Angaben in der Akte bleiben.')].filter(Boolean);
  }))).catch(e => ort.replaceChildren(fehlertext(e.message)));
  neu();
  return { ort, neu };
}

/** Steht zuoberst im Befund, sobald ein betroffenes System nach dem Beheben neu gelesen ist */
function kontrollkasten(x, akte) {
  const k = x.kontrolle;
  if (!k) return '';
  const ereignis = Boolean(x.regel.ereignis), rat = kontrollrat(x, akte);
  const wert = (text, vom) => [text || '–', vom && h('div', { class: 'leise klein' }, datum(vom))];
  const zeilen = gruppiert(k.systeme, s => JSON.stringify([s.vorher, s.vorherGelesen, s.nachher, s.nachherGelesen, s.stand, s.grund])).map(([, eigene]) => eigene);
  const spalten = ['System', 'Vorher', ereignis ? 'Seit dem Beheben' : 'Nachher', ...(ereignis || !x.sollWorte ? [] : ['Soll']), 'Ergebnis'];
  const tabelle = ereignistabelle('Vorher und nachher', spalten, zeilen.map(eigene => {
    const s = eigene[0];
    return { felder: [aufzaehlung(namensreihen(eigene.map(e => e.system)), 5), s.vorherGelesen ? wert(s.vorher, s.vorherGelesen) : 'neu dazugekommen', wert(s.nachher, s.nachherGelesen),
      ...(spalten.includes('Soll') ? [x.sollWorte] : []), [kontrollzeichen(s.stand), s.grund && h('div', { class: 'leise klein' }, s.grund)]] };
  }));
  tabelle.firstChild.classList.add('stapel');
  return h('section', { class: 'kontrolle', 'aria-label': 'Kontrolle' },
    h('div', { class: 'verdacht' }, h('b', { class: KONTROLLE[k.stand][1] === 'leise' ? 'gross' : `gross ${KONTROLLE[k.stand][1]}` }, kontrollsatz(x)),
      h('p', null, `Neu gelesen am ${datum(k.gelesen)}, letzter Schritt zum Beheben am ${tag(k.behebend)}.`),
      k.tage !== null && h('p', null, `Seither sind ${k.tage < 1 ? 'weniger als 1 Tag' : anzahl(Math.floor(k.tage), 'Tag', 'Tage')} gelesen, nötig ${k.noetig === 1 ? 'ist 1' : `sind ${k.noetig}`} (Erfahrungswert fleXunite).`),
      k.weg && x.status === 'Abweichend' && ereignis && h('p', { class: 'leise' }, 'Der Befund bleibt in der Liste, solange ältere Ereignisse im gelesenen Zeitraum liegen.'),
      k.regelGeaendert && h('p', { class: 'warnung' }, 'Die Regel hat sich seit dem ersten Häkchen geändert. Vorher und nachher lassen sich nur bedingt vergleichen.')),
    h('h3', null, 'Vorher und nachher'),
    tabelle,
    rat && [h('h3', null, 'Als Nächstes'), rat]);
}

/** Behoben und nicht mehr abweichend. Sie stehen sonst nur noch unter «Erfüllt». */
const behobene = b => b.befunde.filter(x => x.kontrolle?.weg && x.status !== 'Abweichend');

function behobenenliste(b, akte) {
  const liste = behobene(b);
  return liste.length > 0 && h('details', { class: 'behoben meldung' }, h('summary', null, `Behoben (${liste.length})`),
    h('ul', { class: 'karte liste', 'aria-label': 'Behobene Befunde' }, liste.map(x => h('li', null, h('a', { href: befundadresse(akte.id, { status: x.status, befund: x.regel.id }) }, h('div', { class: 'titel' }, x.titel),
      h('div', { class: 'angaben' }, kontrollzeichen(x.kontrolle.stand)))))));
}
