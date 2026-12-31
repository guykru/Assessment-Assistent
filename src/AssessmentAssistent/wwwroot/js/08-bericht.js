'use strict';

const DATEIART = { pdf: 'dem PDF', docx: 'der Word-Datei' };

async function seiteBericht(_, id) {
  const [b, regeln] = await Promise.all([api(`akten/${id}/berichte`), api('regeln')]);
  const { akte, zahlen } = b, meldung = h('div'), offen = akte.stand !== 'Abgeschlossen';
  const kopf = h('div', { class: 'reihe' }, h('h1', null, 'Bericht'), h('span', { class: 'leise' }, h('a', { href: `#/akte/${id}` }, akte.name)),
    h('span', { class: 'leise' }, [STAND[akte.stand], akte.datenVom && `Daten vom ${datum(akte.datenVom)}`, b.regelstand && `Regelstand ${b.regelstand}`].filter(Boolean).join(' · ')));
  if (!zahlen) return h('div', null, kopf, h('p', { class: 'karte schmal' }, 'Noch nicht bewertet. Dafür fehlt ein gelesener Worker.'));

  const zeile = (text, wert, filter) => h(filter ? 'a' : 'div', { class: 'zeile', href: filter && befundadresse(id, filter) }, h('span', null, text), ' ', h('span', { class: filter && 'wert' }, wert));
  const abweichungen = zahlen.hoch + zahlen.mittel + zahlen.tief;
  const schliesse = abgeschlossen => e => versuche(meldung, async () => { await api(`akten/${id}/abschluss`, 'PUT', { abgeschlossen }); await zeige(); }, e.currentTarget);

  return h('div', null, kopf, regelhinweis(regeln.fehler), veraltethinweis(b, akte), h('div', { class: 'spalten zwei' },
    berichtskarte(id, 'eine-seite', 'Eine Seite', 'Die gewählten Befunde für das erste Gespräch.', b.eineSeite,
      b.gewaehlt.map((x, i) => zeile(`${i + 1}. ${x.titel}`, schwere(x.schwere))), offen && h('a', { href: `#/akte/${id}/befunde` }, 'Auswahl ändern')),
    berichtskarte(id, 'voll', 'Voller Bericht', 'Alle Befunde nach Bereich, mit Quellen und Lücken.', b.voll, [
      zeile('Abweichungen', abweichungen + (zahlen.akzeptiert ? `, davon ${zahlen.akzeptiert} akzeptiert` : ''), { status: 'Abweichend' }),
      zeile('Nicht prüfbar, mit Grund', zahlen.nichtPruefbar, { status: 'NichtPruefbar' }),
      zeile('KI-Vermutungen, übernommen', b.ki)],
      null, b.nenntLuecken && h('p', { class: 'warnung klein' }, 'Der Bericht nennt Systeme mit offenen Lücken. Bitte nur verschlüsselt weitergeben.'))),
  h('section', { class: 'karte breit', 'aria-label': 'Abschluss' }, h('div', { class: 'reihe' },
    h('div', { class: 'dehnen' }, h('h2', null, offen ? 'Akte abschliessen' : 'Akte ist abgeschlossen'),
      h('p', { class: 'leise' }, !offen ? 'Berichte bleiben möglich. Zum Ändern die Akte wieder öffnen.'
        : b.eineSeite.moeglich ? 'Danach lässt sich nichts mehr ändern. Berichte bleiben möglich, und die Akte lässt sich wieder öffnen.' : b.eineSeite.grund)),
    offen ? h('button', { type: 'button', class: 'knopf', disabled: !b.eineSeite.moeglich, click: schliesse(true) }, 'Akte abschliessen') : knopf('Wieder öffnen', schliesse(false))), meldung));
}

function berichtskarte(id, art, titel, text, { moeglich, grund, letzter }, zeilen, aendern, hinweis) {
  const ort = h('div');
  const stand = !moeglich ? grund : !letzter ? 'Noch nicht erstellt'
    : letzter.geaendert ? h('b', { class: 'warnung' }, `Seit ${DATEIART[letzter.format]} vom ${tag(letzter.am)} hat sich etwas geändert.`)
    : `Zuletzt erstellt am ${tag(letzter.am)} als ${letzter.format === 'pdf' ? 'PDF' : 'Word'}`;
  const laden = (format, name, wie) => h('button', {
    type: 'button', id: `${art}-${format}`, class: 'knopf ' + wie, disabled: !moeglich,
    click: e => versuche(ort, async () => {
      await ladeDatei(`akten/${id}/berichte/${art}/${format}`);
      await zeige();
      document.getElementById(`${art}-${format}`)?.focus();
    }, e.currentTarget),
  }, name);
  return h('section', { class: 'karte bericht', 'aria-label': titel }, h('h2', null, titel), h('p', { class: 'leise' }, text), h('div', { class: 'zeilen' }, zeilen),
    h('p', { class: 'leise klein meldung' }, stand, aendern && [' · ', aendern]), hinweis || '',
    h('div', { class: 'reihe aktionen' }, laden('pdf', 'Als PDF', 'haupt'), laden('docx', 'Als Word', '')), ort);
}

/** Erstellt die Datei in der App und legt sie bei den Downloads ab. */
async function ladeDatei(pfad, inhalt) {
  const antwort = await anfrage(pfad, 'POST', inhalt);
  const name = /filename\*=UTF-8''([^;]+)/i.exec(antwort.headers.get('Content-Disposition') ?? '');
  const adresse = URL.createObjectURL(await antwort.blob());
  h('a', { href: adresse, download: name ? decodeURIComponent(name[1]) : 'Datei' }).click();
  setTimeout(() => URL.revokeObjectURL(adresse), 60000);
}
