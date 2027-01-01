'use strict';

const zeitpunkt = text => new Date(text).toLocaleString('de-CH', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });

function bereichUpdates(stand, demo) {
  const ort = h('div'), fund = h('div');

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

  const inhalt = stand.hindernis ? updatehindernis(stand.hindernis) : demo ? h('p', { class: 'meldung' }, 'Im Demo-Modus sind Updates gesperrt.')
    : h('div', { class: 'reihe meldung' }, knopf('Nach Updates suchen', e => versuche(ort, suche, e.currentTarget)),
      h('span', { class: 'leise klein' }, 'Neue Versionen kommen von GitHub. Die App fragt nur auf Klick.'));
  return h('section', { class: 'karte schmal', 'aria-label': 'Updates' },
    h('div', { class: 'reihe' }, h('h2', null, 'Updates'), h('span', { class: 'dehnen' }), h('span', { class: 'leise' }, `Installiert: Version ${stand.version}`)),
    stand.letztesErgebnis && h('p', { class: 'meldung' }, h('b', null, stand.letztesErgebnis)), fund, inhalt, ort);
}

/** Was Updates im Moment verhindert, und was dagegen hilft. */
function updatehindernis(art) {
  const titel = h('p', { class: 'meldung warnung' }, 'Updates gehen im Moment nicht');
  if (art !== 'temporaerer-ordner') return h('div', null, titel, h('p', null, 'In dieser Version ist noch kein Signierschlüssel eingebaut. Ohne ihn liesse sich nicht prüfen, ob ein Update von fleXunite stammt.'));
  return h('div', null, titel, h('p', null, 'macOS führt die App aus einem temporären, schreibgeschützten Ordner aus. Ihre Akten sind davon nicht betroffen.'),
    h('ol', { class: 'schritte' }, h('li', null, 'Die App im Finder in den Ordner «Programme» ziehen, falls sie noch nicht dort liegt.'),
      h('li', null, 'Im Terminal diesen Befehl ausführen. Er entfernt die Markierung «aus dem Internet geladen» von dieser App:',
        h('pre', null, 'xattr -dr com.apple.quarantine "/Applications/Assessment Assistent.app"')),
      h('li', null, 'Die App über ihr Symbol neu öffnen. Sie ersetzt die laufende von selbst.')));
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

/** Formular mit ganzen Zahlen. Warnt vor dem Verlassen, solange etwas nicht gespeichert ist.
 * @param felder je Name [Text davor, Wert, Text danach, höchstens] */
function zahlenformular(felder, speichere, ...darunter) {
  const ort = h('div'), eingaben = {}, speichern = h('button', { class: 'knopf haupt' }, 'Speichern');
  const zeilen = Object.entries(felder).map(([name, [vor, wert, nach, hoechstens]]) => h('label', { class: 'zahlfeld' }, h('span', null, vor),
    eingaben[name] = h('input', { type: 'number', min: 1, max: hoechstens, step: 1, value: wert }), h('span', { class: 'leise' }, nach)));
  return [h('form', { class: 'bewahren', novalidate: true, input: () => ort.replaceChildren(), submit: e => {
    e.preventDefault();
    versuche(ort, async () => {
      for (const [name, [vor, , , hoechstens]] of Object.entries(felder)) {
        const wert = Number(eingaben[name].value);
        if (!Number.isInteger(wert)) throw new Error('Bitte ganze Zahlen eingeben.');
        if (wert > hoechstens) throw new Error(`«${vor}»: höchstens ${hoechstens}.`);
      }
      await speichere(Object.fromEntries(Object.entries(eingaben).map(([name, feld]) => [name, Number(feld.value)])));
      for (const feld of Object.values(eingaben)) feld.defaultValue = feld.value;
      ort.replaceChildren(h('p', { class: 'meldung', role: 'status' }, 'Gespeichert.'));
    }, speichern);
  } }, zeilen, darunter, h('div', { class: 'reihe meldung' }, speichern), h('div', { class: 'verlassen' })), ort];
}

function bereichWarnfrist(tage) {
  return h('section', { class: 'karte schmal', 'aria-label': 'Stand der Quellen' }, h('h2', null, 'Stand der Quellen'),
    zahlenformular({ tage: ['Warnen nach', tage, 'Tagen', 3650] }, werte => api('einstellungen/warnfrist', 'PUT', werte),
      h('p', { class: 'leise klein meldung' }, 'Liegt der Stand der Quelle einer Regel weiter zurück, meldet es die Übersicht. An den Befunden ändert sich nichts. Erfahrungswert fleXunite.')));
}

async function seiteEinstellungen(frage) {
  const [demo, updates, sammler, schwellen, grenzwerte, ki, liste] = await Promise.all([api('demo'), api('updates'), api('sammler'), api('einstellungen/schwellen'), api('einstellungen/grenzwerte'), api('ki'), api('sicherheitsliste')]);
  const ort = h('div');
  // Nach dem Umschalten gibt es die offene Akte nicht mehr, deshalb immer zurück zur Startseite.
  const schalte = was => async () => { await api('demo/' + was, 'POST'); history.replaceState(history.state, '', '#/'); location.reload(); };
  const beenden = () => rueckfrage(ort, 'Demo-Modus beenden?', 'Alles, was in der Demo erfasst wurde, wird gelöscht.', 'Beenden', schalte('aus'), 'hell');
  const zurueck = () => rueckfrage(ort, 'Demo-Daten zurücksetzen?', 'Alles, was in der Demo erfasst wurde, wird durch den Anfangsstand ersetzt.', 'Zurücksetzen', schalte('zurueck'), 'hell');
  if (demo.aktiv && frage.has('beenden')) beenden();

  const gruppe = (name, ...karten) => h('section', { class: 'gruppe', 'aria-label': name }, h('h2', { class: 'abschnitt', tabindex: -1 }, name), karten);
  const sprung = name => h('button', { type: 'button', class: 'sprung', click: () => {
    const titel = seite.querySelector(`.gruppe[aria-label="${name}"] > h2`);
    titel.scrollIntoView({ block: 'start' });
    titel.focus({ preventScroll: true });
  } }, name);
  const seite = h('div', { class: 'einstellungen' }, h('h1', null, 'Einstellungen'), h('div', { class: 'spruenge meldung' }, ['Bewertung', 'Daten und Dienste', 'App'].map(sprung)),
    gruppe('Bewertung', bereichSchwellen(schwellen), bereichGrenzwerte(grenzwerte), bereichProgrammschwellen(grenzwerte), bereichWarnfrist(schwellen.warnfristTage)),
    gruppe('Daten und Dienste', bereichSicherheitsliste(liste, demo.aktiv), bereichKi(ki, demo.aktiv), bereichSignatur(sammler)),
    gruppe('App', bereichUpdates(updates, demo.aktiv), h('section', { class: 'karte schmal', 'aria-label': 'Demo-Modus' },
    h('div', { class: 'reihe' }, h('h2', null, 'Demo-Modus'), h('span', { class: 'dehnen' }),
      demo.aktiv ? h('b', null, `Eingeschaltet seit ${zeitpunkt(demo.seit)}`) : h('span', { class: 'leise' }, 'Ausgeschaltet')),
    h('p', { class: 'meldung' }, demo.aktiv
      ? 'Sie sehen vier erfundene Kunden. Ihre echten Akten sind unberührt und kommen nach dem Beenden zurück.'
      : 'Zeigt die App mit vier erfundenen Kunden, zum Beispiel für eine Vorführung. Ihre echten Akten sind in dieser Zeit ausgeblendet und unberührt.'),
    h('div', { class: 'reihe meldung' }, demo.aktiv
      ? [knopf('Demo-Modus beenden', beenden, 'hell'), knopf('Demo-Daten zurücksetzen', zurueck)]
      : knopf('Demo-Modus einschalten', e => versuche(ort, schalte('ein'), e.currentTarget))),
    ort)));
  return seite;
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
