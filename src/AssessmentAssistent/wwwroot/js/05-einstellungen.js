'use strict';

const zeitpunkt = text => new Date(text).toLocaleString('de-CH', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });

function bereichUpdates(stand, demo) {
  const ort = h('div'), fund = h('div');
  const neuZeichnen = tun => async () => { await tun(); await zeige(); };

  const suche = async () => {
    fund.replaceChildren();
    const { neu } = await api('updates/suchen', 'POST');
    if (!neu) { fund.replaceChildren(h('p', { class: 'meldung', role: 'status' }, `Version ${stand.version} ist aktuell.`)); return; }
    const meldung = h('div', { role: 'status' });
    const aktualisiere = async () => {
      meldung.replaceChildren(h('p', { class: 'meldung' }, 'Das Update wird geladen und geprüft. Bitte warten …'));
      let antwort;
      try { antwort = await api('updates/aktualisieren', 'POST'); }
      catch (e) { meldung.replaceChildren(); throw e; }
      if (antwort?.befehle) {
        meldung.replaceChildren(h('p', { class: 'meldung' }, 'Das neue Abbild ist geladen und geprüft. Diese Befehle im Ordner mit docker-compose.yml schliessen das Update ab:'),
          ...antwort.befehle.map(b => h('pre', null, b)));
        return;
      }
      meldung.replaceChildren(h('p', { class: 'meldung' }, 'Die App startet neu. Diese Seite lädt danach von selbst.'));
      await warteAufNeustart(stand.version);
    };
    fund.replaceChildren(h('div', { class: 'rueckfrage' },
      h('b', null, `Version ${neu.version} ist da`), h('span', { class: 'leise' }, ` vom ${datum(neu.veroeffentlicht)}, ${Math.max(1, Math.round(neu.groesse / 1e6))} MB`),
      h('p', { class: 'notizen' }, neu.notizen),
      h('p', { class: 'leise klein' }, stand.imContainer ? 'Die App sichert zuerst Ihre Akten und lädt dann das neue Abbild.'
        : 'Die App sichert zuerst Ihre Akten, startet neu und ist etwa eine Minute nicht erreichbar.'),
      h('div', { class: 'reihe' }, knopf('Jetzt aktualisieren', e => versuche(ort, aktualisiere, e.currentTarget), 'haupt'), knopf('Später', () => fund.replaceChildren())), meldung));
  };

  let inhalt;
  if (demo) inhalt = h('p', { class: 'meldung' }, 'Im Demo-Modus sind Updates gesperrt.');
  else if (stand.schluesselVorhanden) inhalt = h('div', { class: 'reihe meldung' }, knopf('Nach Updates suchen', e => versuche(ort, suche, e.currentTarget)),
    h('span', { class: 'leise klein' }, 'Leseschlüssel gespeichert'),
    stand.schluesselAenderbar && knopf('Schlüssel entfernen', e => versuche(ort, neuZeichnen(() => api('updates/schluessel', 'DELETE')), e.currentTarget)));
  else if (!stand.schluesselAenderbar) inhalt = h('p', { class: 'meldung' }, 'Für Updates braucht der Container einen Leseschlüssel. Die Anleitung steht in LIESMICH.md bei docker-compose.yml.');
  else {
    const feld = h('input', { type: 'password', autocomplete: 'off', spellcheck: 'false' });
    inhalt = h('div', null, h('p', { class: 'meldung' }, 'Neue Versionen kommen aus dem privaten GitHub-Repository. Dafür braucht es einen Leseschlüssel.'),
      h('label', null, 'Leseschlüssel von GitHub', feld),
      h('p', { class: 'leise klein' }, 'Wird verschlüsselt auf diesem Gerät abgelegt und danach nicht mehr angezeigt. ',
        h('a', { href: 'https://github.com/guykru/Assessment-Assistent/blob/main/docs/UPDATES.md', target: '_blank', rel: 'noreferrer' }, 'So erstellen Sie ihn')),
      h('div', { class: 'reihe meldung' }, knopf('Speichern', e => versuche(ort, neuZeichnen(() => api('updates/schluessel', 'PUT', { schluessel: feld.value })), e.currentTarget), 'haupt')));
  }
  return h('section', { class: 'karte schmal', 'aria-label': 'Updates' },
    h('div', { class: 'reihe' }, h('h2', null, 'Updates'), h('span', { class: 'dehnen' }), h('span', { class: 'leise' }, `Installiert: Version ${stand.version}`)),
    stand.letztesErgebnis && h('p', { class: 'meldung' }, h('b', null, stand.letztesErgebnis)), fund, inhalt, ort);
}

/** Lädt die Seite neu, sobald die neue Version antwortet, oder die alte nach einem Unterbruch wieder da ist. */
async function warteAufNeustart(alte) {
  let weg = false;
  for (const ende = Date.now() + 5 * 60000; Date.now() < ende;) {
    await new Promise(r => setTimeout(r, 1000));
    try {
      const { version } = await api('zustand');
      if (weg || version !== alte) { location.reload(); return; }
    } catch { weg = true; }
  }
  throw new Error('Die App ist noch nicht zurück. Öffnen Sie sie über ihr Symbol.');
}

function bereichWarnfrist(tage) {
  const ort = h('div'), feld = h('input', { type: 'number', min: 1, max: 3650, step: 1, value: tage }), speichern = h('button', { class: 'knopf haupt' }, 'Speichern');
  return h('section', { class: 'karte schmal', 'aria-label': 'Prüfdatum der Regeln' }, h('h2', null, 'Prüfdatum der Regeln'),
    h('form', { novalidate: true, submit: e => {
      e.preventDefault();
      versuche(ort, async () => {
        if (!Number.isInteger(Number(feld.value))) throw new Error('Bitte ganze Zahlen eingeben.');
        await api('einstellungen/warnfrist', 'PUT', { tage: Number(feld.value) });
        ort.replaceChildren(h('p', { class: 'meldung', role: 'status' }, 'Gespeichert.'));
      }, speichern);
    } }, h('label', { class: 'zahlfeld' }, h('span', null, 'Warnen nach'), feld, h('span', { class: 'leise' }, 'Tagen')),
    h('p', { class: 'leise klein meldung' }, 'Liegt das Prüfdatum einer Regel weiter zurück, meldet es die Übersicht. An den Befunden ändert sich nichts. Erfahrungswert fleXunite.'),
    h('div', { class: 'reihe meldung' }, speichern)), ort);
}

async function seiteEinstellungen(frage) {
  const [demo, updates, sammler, schwellen, grenzwerte, ki] = await Promise.all([api('demo'), api('updates'), api('sammler'), api('einstellungen/schwellen'), api('einstellungen/grenzwerte'), api('ki')]);
  const ort = h('div');
  // Nach dem Umschalten gibt es die offene Akte nicht mehr, deshalb immer zurück zur Startseite.
  const schalte = was => async () => { await api('demo/' + was, 'POST'); location.hash = '/'; location.reload(); };
  const beenden = () => rueckfrage(ort, 'Demo-Modus beenden?', 'Alles, was in der Demo erfasst wurde, wird gelöscht.', 'Beenden', schalte('aus'), 'hell');
  const zurueck = () => rueckfrage(ort, 'Demo-Daten zurücksetzen?', 'Alles, was in der Demo erfasst wurde, wird durch den Anfangsstand ersetzt.', 'Zurücksetzen', schalte('zurueck'), 'hell');
  if (demo.aktiv && frage.has('beenden')) beenden();

  return h('div', null, h('h1', null, 'Einstellungen'), bereichSignatur(sammler), bereichWarnfrist(schwellen.warnfristTage), bereichSchwellen(schwellen), bereichGrenzwerte(grenzwerte), bereichKi(ki, demo.aktiv), bereichUpdates(updates, demo.aktiv), h('section', { class: 'karte schmal' },
    h('div', { class: 'reihe' }, h('h2', null, 'Demo-Modus'), h('span', { class: 'dehnen' }),
      demo.aktiv ? h('b', null, `Eingeschaltet seit ${zeitpunkt(demo.seit)}`) : h('span', { class: 'leise' }, 'Ausgeschaltet')),
    h('p', { class: 'meldung' }, demo.aktiv
      ? 'Sie sehen vier erfundene Kunden. Ihre echten Akten sind unberührt und kommen nach dem Beenden zurück.'
      : 'Zeigt die App mit vier erfundenen Kunden, zum Beispiel für eine Vorführung. Ihre echten Akten sind in dieser Zeit ausgeblendet und unberührt.'),
    h('div', { class: 'reihe meldung' }, demo.aktiv
      ? [knopf('Demo-Modus beenden', beenden, 'hell'), knopf('Demo-Daten zurücksetzen', zurueck)]
      : knopf('Demo-Modus einschalten', e => versuche(ort, schalte('ein'), e.currentTarget))),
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
