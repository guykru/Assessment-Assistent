'use strict';

// Was seit einem früheren Assessment neu, behoben oder unverändert ist. Die gewählte Akte steht nur in der Adresse.

const VERGLEICH = { Neu: 'Neu', Behoben: 'Behoben', Unveraendert: 'Unverändert', NichtVergleichbar: 'Nicht vergleichbar' };
const vergleichszahl = (bild, stand) => bild.zeilen.filter(z => z.stand === stand).length;

/** «✓ 5 behoben · 3 neu · 12 unverändert» */
function vergleichszahlen(bild) {
  const [neu, behoben, gleich, offen] = Object.keys(VERGLEICH).map(s => vergleichszahl(bild, s));
  return [h('span', { class: behoben > 0 && 'gut' }, `${behoben > 0 ? '✓ ' : ''}${behoben} behoben`), ' · ', h('b', { class: neu > 0 && 'warnung' }, `${neu} neu`), ' · ', h('b', null, `${gleich} unverändert`),
    offen > 0 && [' · ', h('span', { class: 'leise' }, `${offen} nicht vergleichbar`)]];
}

/** Teil des Überblicks. Ohne passende Akte nur ein Verweis, damit niemand den Vergleich suchen muss. */
function vergleichszeile({ mit, bild }, id) {
  if (!bild) return h('p', { class: 'klein meldung' }, h('a', { href: `#/akte/${id}/vergleich` }, 'Mit einem früheren Assessment vergleichen'));
  return h('section', { class: 'karte breit reihe', 'aria-label': 'Seit dem letzten Assessment' }, h('p', { class: 'dehnen' }, h('span', { class: 'leise' }, `Seit «${mit.name}», Daten vom ${datum(mit.datenVom)}: `), vergleichszahlen(bild)),
    verweis('Vergleich ansehen', `#/akte/${id}/vergleich`));
}

async function seiteVergleich(frage, id) {
  const gewaehlt = frage.get('mit'), [kopf, v] = await Promise.all([api(`akten/${id}/kopf`), api(`akten/${id}/vergleich${gewaehlt ? `?mit=${encodeURIComponent(gewaehlt)}` : ''}`)]), { akte } = kopf;
  const oben = [aktenkopf(kopf, 'ueberblick', 'Vergleich'), unterkopf('Vergleich mit einem früheren Assessment')];
  if (v.regelstandHeute === null) return h('div', null, oben, ohneBewertung(kopf));
  if (!v.kandidaten.length) return h('div', null, oben, h('div', { class: 'karte schmal' }, h('p', null, 'Es gibt keine bewertete Akte mit älteren Daten.'),
    h('p', { class: 'meldung' }, `Ein neues ZIP in derselben Akte ersetzt den alten Stand. Legen Sie das nächste Assessment deshalb in eine eigene Akte, zum Beispiel «${akte.name} ${new Date().getFullYear() + 1}». Dann vergleicht die App die beiden.`)));
  const wahl = h('select', { 'aria-label': 'Frühere Akte', change: () => gehe(`/akte/${id}/vergleich?mit=${wahl.value}`) }, !v.mit && h('option', { value: '', disabled: true, selected: true }, 'Bitte wählen'),
    v.kandidaten.map(k => h('option', { value: k.id, selected: k.id === v.mit?.id }, `${k.name}, Daten vom ${datum(k.datenVom)}`)));
  const { bild } = v;
  return h('div', null, oben, h('section', { class: 'karte breit vergleichswahl', 'aria-label': 'Auswahl' }, h('label', null, 'Frühere Akte', wahl),
    bild ? h('p', { class: 'meldung' }, `Vom ${datum(v.mit.datenVom)} bis zum ${datum(akte.datenVom)}: `, vergleichszahlen(bild)) : h('p', { class: 'leise meldung' }, 'Kein Name passt zu diesem Kunden. Wählen Sie nur eine Akte desselben Kunden.')),
  bild && Object.keys(VERGLEICH).map(s => vergleichsteil(s, bild.zeilen.filter(z => z.stand === s), id)),
  bild && h('p', { class: 'leise klein meldung' }, [
    bild.erfuellt > 0 && `${anzahl(bild.erfuellt, 'Regel war', 'Regeln waren')} damals erfüllt und ${bild.erfuellt === 1 ? 'ist' : 'sind'} es heute.`,
    bild.ohneAussage > 0 && `${anzahl(bild.ohneAussage, 'weitere Regel weicht', 'weitere Regeln weichen')} nirgends ab, ${bild.ohneAussage === 1 ? 'liess' : 'liessen'} sich aber nicht beide Male prüfen.`,
    v.regelstandDamals !== v.regelstandHeute && `Regelstand damals ${v.regelstandDamals}, heute ${v.regelstandHeute}.`].filter(Boolean).join(' ')));
}

function vergleichsteil(stand, zeilen, id) {
  if (!zeilen.length) return '';
  const titel = z => z.heute === '–' ? z.titel : h('a', { href: befundadresse(id, { befund: z.regelId }) }, z.titel), dazu = z => [z.grund || z.hinweis, z.akzeptiert && 'Bewusst akzeptiert'].filter(Boolean).join('. ');
  const tabelle = h('div', { class: 'karte vergleich' }, ereignistabelle(VERGLEICH[stand], ['Schwere', 'Befund', 'Damals', 'Heute'], zeilen.map(z => ({ felder: [schwere(z.schwere), [titel(z), dazu(z) && h('div', { class: 'leise klein' }, dazu(z))], z.damals, z.heute] }))));
  tabelle.querySelector('table').classList.add('stapel');
  return h('section', { 'aria-label': VERGLEICH[stand] }, h('div', { class: 'reihe abschnittkopf' }, h('h2', null, VERGLEICH[stand]), h('span', { class: 'leise' }, anzahl(zeilen.length, 'Befund', 'Befunde'))),
    stand === 'NichtVergleichbar' ? h('details', null, h('summary', null, 'Befunde und Gründe anzeigen'), tabelle) : tabelle);
}
