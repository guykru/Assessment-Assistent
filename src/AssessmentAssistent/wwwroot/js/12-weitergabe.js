'use strict';

/** Fünf Gruppen zu vier Zeichen, zusammen 117 Bit. Ohne Zeichen, die sich am Telefon oder auf Papier verwechseln lassen. */
function passwortVorschlag() {
  const zeichen = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789';
  const gewaehlt = [];
  while (gewaehlt.length < 20)
    // Was über dem letzten vollen Durchgang liegt, fällt weg. Sonst kämen die ersten Zeichen häufiger vor.
    for (const zahl of crypto.getRandomValues(new Uint8Array(32)))
      if (zahl < 256 - 256 % zeichen.length && gewaehlt.length < 20) gewaehlt.push(zeichen[zahl % zeichen.length]);
  return gewaehlt.join('').match(/.{4}/g).join('-');
}

const imDemoGesperrt = () => h('p', { class: 'leise meldung' }, 'Im Demo-Modus gesperrt.');

/** Passwort und Stand der Karte, solange dieselbe Kundenakte offen ist. Nur im Speicher dieser Seite. */
let weitergabe = null;
window.addEventListener('hashchange', () => { weitergabe = null; });

/** Teil von «Verwalten» */
function karteWeitergeben(akte, demo) {
  // Die Seite zeichnet sich nach jeder Änderung neu. Ein neues Passwort würde dann das der eben erstellten Datei verdrängen.
  if (weitergabe?.akte !== akte.id) weitergabe = { akte: akte.id, passwort: passwortVorschlag(), erstellt: false, offen: false };
  const merke = weitergabe;
  const ort = h('div'), feld = h('input', { type: 'text', autocomplete: 'off', spellcheck: 'false', value: merke.passwort, input: () => aendere(feld.value) });
  const aendere = passwort => { Object.assign(merke, { passwort, erstellt: false }); ort.replaceChildren(); };
  const zeigeErstellt = () => ort.replaceChildren(h('p', { class: 'meldung', role: 'status' }, 'Die Datei liegt bei den Downloads. Notieren Sie das Passwort, bevor Sie diese Seite verlassen.'));
  if (merke.erstellt) zeigeErstellt();
  const erstellen = h('button', { class: 'knopf haupt' }, 'Datei erstellen');
  const starte = async () => {
    await ladeDatei(`akten/${akte.id}/weitergabe`, { passwort: feld.value });
    merke.erstellt = true;
    zeigeErstellt();
  };
  const mehr = h('div', { hidden: !merke.offen }), weitergeben = !merke.offen && knopf('Weitergeben', () => { merke.offen = true; mehr.hidden = false; weitergeben.remove(); feld.focus(); });
  if (!demo) mehr.append(h('form', { class: 'halb', novalidate: true, submit: e => { e.preventDefault(); versuche(ort, starte, erstellen); } },
      h('label', null, 'Passwort, mindestens 12 Zeichen', feld),
      h('p', { class: 'leise klein' }, 'Geben Sie das Passwort auf einem anderen Weg weiter als die Datei. Die App speichert es nicht. Ohne Passwort lässt sich die Datei nicht öffnen.'),
      h('div', { class: 'reihe meldung' }, erstellen, knopf('Neues Passwort vorschlagen', () => { feld.value = passwortVorschlag(); aendere(feld.value); }))), ort,
    h('p', { class: 'leise klein meldung' }, 'Die Datei enthält auch Servernamen und Kontonamen. Arbeiten Sie danach nur an einem Ort weiter: Zwei Stände lassen sich nicht zusammenführen.'));
  return verwaltungskarte('Akte weitergeben', 'Eine verschlüsselte Datei mit allen Daten, Befunden und Texten für eine andere Person. Sie liest die Datei in ihrer App unter «ZIP importieren» ein.', !demo && weitergeben, demo ? imDemoGesperrt() : mehr);
}

/** Teil von «ZIP importieren» */
function karteEinlesen(demo) {
  const ort = h('div'), datei = h('input', { type: 'file', accept: '.akte' }), passwort = h('input', { type: 'password', autocomplete: 'off' });
  const einlesen = h('button', { class: 'knopf haupt' }, 'Einlesen');

  async function sende(formular, ersetzen) {
    const { akteId, neueApplikationen: neue } = await api(`akten/einlesen?ersetzen=${ersetzen}`, 'POST', formular);
    gehe(`/akte/${akteId}`);
    if (neue.length) melde(`${anzahl(neue.length, 'neue Applikation', 'neue Applikationen')} ${neue.length === 1 ? 'ist' : 'sind'} jetzt bekannt: ${aufzaehlung(neue, 4)}.`);
  }

  const starte = async () => {
    if (!datei.files.length) throw new Error('Bitte eine Datei wählen.');
    // Dieselben Angaben gelten nachher auch für «Ersetzen». Was inzwischen in den Feldern steht, zählt nicht.
    const formular = new FormData();
    formular.append('passwort', passwort.value);
    formular.append('datei', datei.files[0]);
    try { await sende(formular, false); }
    catch (e) {
      if (!e.antwort?.vorhanden) throw e;
      vergleiche(formular, e.antwort.vorhanden);
    }
  };

  function vergleiche(formular, { kunde, hier, datei: neu, ausgegebenAm }) {
    const zeile = (name, a, b) => h('tr', null, h('th', { scope: 'row' }, name), h('td', null, a), h('td', null, b));
    const tabelle = h('table', { class: 'meldung' }, h('thead', null, h('tr', null, h('td'), h('th', { scope: 'col' }, 'Auf diesem Gerät'), h('th', { scope: 'col' }, 'In der Datei'))),
      h('tbody', null, zeile('Stand', STAND[hier.stand], STAND[neu.stand]), zeile('Daten vom', datum(hier.datenVom) || 'keine Daten', datum(neu.datenVom) || 'keine Daten'),
        zeile('Systeme', hier.systeme, neu.systeme), zeile('Datei erstellt am', '', zeitpunkt(ausgegebenAm))));
    rueckfrage(ort, `«${kunde}» gibt es schon. Ersetzen?`, 'Die Akte auf diesem Gerät wird mit allen Texten endgültig gelöscht und durch die Datei ersetzt.', 'Ersetzen', () => sende(formular, true));
    ort.querySelector('p').before(tabelle);
  }

  return h('section', { class: 'karte schmal', 'aria-label': 'Akte einer anderen Person einlesen' }, h('h2', null, 'Akte einer anderen Person einlesen'),
    h('p', { class: 'meldung' }, 'Eine Datei mit der Endung «.akte», erstellt in der Kundenakte unter «Verwalten».'),
    demo ? imDemoGesperrt() : [h('form', { novalidate: true, submit: e => { e.preventDefault(); versuche(ort, starte, einlesen); } },
      h('label', null, 'Datei', datei), h('label', null, 'Passwort', passwort), h('div', { class: 'reihe meldung' }, einlesen)), ort]);
}
