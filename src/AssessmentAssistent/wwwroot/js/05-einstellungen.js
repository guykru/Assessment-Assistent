'use strict';

const zeitpunkt = text => new Date(text).toLocaleString('de-CH', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });

async function seiteEinstellungen(frage) {
  const demo = await api('demo');
  const ort = h('div');
  // Nach dem Umschalten gibt es die offene Akte nicht mehr, deshalb immer zurück zur Startseite.
  const schalte = was => async () => { await api('demo/' + was, 'POST'); gehe('/'); };
  const beenden = () => rueckfrage(ort, 'Demo-Modus beenden?', 'Alles, was in der Demo erfasst wurde, wird gelöscht.', 'Beenden', schalte('aus'), 'hell');
  const zurueck = () => rueckfrage(ort, 'Demo-Daten zurücksetzen?', 'Alles, was in der Demo erfasst wurde, wird durch den Anfangsstand ersetzt.', 'Zurücksetzen', schalte('zurueck'), 'hell');
  if (demo.aktiv && frage.has('beenden')) beenden();

  return h('div', null, h('h1', null, 'Einstellungen'), h('section', { class: 'karte schmal' },
    h('div', { class: 'reihe' }, h('h2', null, 'Demo-Modus'), h('span', { class: 'dehnen' }),
      demo.aktiv ? h('b', null, `Eingeschaltet seit ${zeitpunkt(demo.seit)}`) : h('span', { class: 'leise' }, 'Ausgeschaltet')),
    h('p', { class: 'meldung' }, demo.aktiv
      ? 'Sie sehen vier erfundene Kunden. Ihre echten Akten sind unberührt und kommen nach dem Beenden zurück.'
      : 'Zeigt die App mit vier erfundenen Kunden, zum Beispiel für eine Vorführung. Ihre echten Akten sind in dieser Zeit ausgeblendet und unberührt.'),
    h('div', { class: 'reihe meldung' }, demo.aktiv
      ? [knopf('Demo-Modus beenden', beenden, 'hell'), knopf('Demo-Daten zurücksetzen', zurueck)]
      : knopf('Demo-Modus einschalten', e => versuche(ort, schalte('ein'), e.currentTarget), 'haupt')),
    ort));
}

/** Den Browser zu schliessen genügt nicht: Die App läuft im Hintergrund weiter. */
async function seiteBeenden() {
  const ort = h('div');
  const beenden = async () => {
    await api('beenden', 'POST');
    for (const id of ['band', 'seitenleiste']) document.getElementById(id).replaceChildren();
    document.title = 'Beendet · Assessment Assistent';
    document.getElementById('inhalt').replaceChildren(h('h1', null, 'Die App ist beendet'),
      h('p', { class: 'meldung' }, 'Dieses Fenster lässt sich schliessen. Zum Weiterarbeiten öffnen Sie die App wieder über ihr Symbol.'));
  };
  return h('div', null, h('h1', null, 'App beenden?'), h('section', { class: 'karte schmal' },
    h('p', null, 'Alle Akten sind gespeichert.'),
    h('div', { class: 'reihe meldung' }, knopf('App beenden', e => versuche(ort, beenden, e.currentTarget), 'haupt'), knopf('Abbrechen', () => gehe('/'))), ort));
}
