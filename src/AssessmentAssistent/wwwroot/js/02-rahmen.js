'use strict';

// Lädt zuletzt: kennt alle Seiten und zeigt die, zu der die Adresse gehört.
const SEITEN = [
  [/^\/$/, seiteKunden],
  [/^\/kunde-neu$/, seiteNeuerKunde],
  [/^\/sammler$/, seiteSammler],
  [/^\/import$/, seiteImport],
  [/^\/akte\/(\d+)$/, seiteAkte],
  [/^\/akte\/(\d+)\/befunde$/, seiteBefunde],
  [/^\/akte\/(\d+)\/ereignisse$/, seiteEreignisse],
  [/^\/akte\/(\d+)\/umgebung$/, seiteUmgebung],
  [/^\/akte\/(\d+)\/betrieb$/, seiteBetrieb],
  [/^\/akte\/(\d+)\/programme$/, seiteProgramme],
  [/^\/akte\/(\d+)\/systeme$/, seiteSysteme],
  [/^\/akte\/(\d+)\/ki$/, seiteKi],
  [/^\/akte\/(\d+)\/bericht$/, seiteBericht],
  [/^\/akte\/(\d+)\/verwalten$/, seiteVerwalten],
  [/^\/regeln$/, seiteRegeln],
  [/^\/einstellungen$/, seiteEinstellungen],
  [/^\/beenden$/, seiteBeenden],
];

async function zeichneRahmen(pfad = ort().pfad) {
  const [akten, zustand] = await Promise.all([api('akten'), api('zustand')]);
  document.getElementById('band').replaceChildren(...(zustand.demo ? [h('b', null, 'DEMO'),
    h('span', null, 'Demo-Modus: Alle Namen, Firmen und Zahlen sind erfunden. Ihre echten Akten sind unberührt.'),
    h('span', { class: 'dehnen' }), h('a', { href: '#/einstellungen?beenden' }, 'Demo-Modus beenden')] : []));
  const eintrag = (text, ziel, aktiv = pfad === ziel, art) => h('a', { href: '#' + ziel, class: art, 'aria-current': aktiv && 'page' }, text);
  document.getElementById('seitenleiste').replaceChildren(
    h('img', { src: 'bilder/logo-hell.png', alt: 'fleXunite' }),
    eintrag('Übersicht', '/'), eintrag('Sammler', '/sammler'), eintrag('ZIP importieren', '/import'), eintrag('Regeln', '/regeln'), eintrag('Einstellungen', '/einstellungen'),
    ...(akten.length ? [h('p', null, 'Kunden')] : []),
    ...akten.map(a => eintrag(a.name, `/akte/${a.id}`, (pfad + '/').startsWith(`/akte/${a.id}/`))),
    ...(zustand.imContainer ? [] : [eintrag('App beenden', '/beenden', pfad === '/beenden', 'unten')]));
}

function ort() {
  const [pfad, frage] = (location.hash.slice(1) || '/').split('?');
  return { pfad, frage: new URLSearchParams(frage) };
}

let lauf = 0, letzterPfad = null;

async function zeige() {
  const meiner = ++lauf;
  const { pfad, frage } = ort();
  const inhalt = document.getElementById('inhalt');
  let seite;
  try {
    const [muster, bauen] = SEITEN.find(([m]) => m.test(pfad)) ?? [];
    if (!bauen) throw new Error('Diese Seite gibt es nicht.');
    [seite] = await Promise.all([bauen(frage, ...pfad.match(muster).slice(1)), zeichneRahmen(pfad)]);
  } catch (e) {
    seite = h('div', null, h('h1', null, 'Das hat nicht geklappt'), fehlertext(e.message));
  }
  if (meiner !== lauf) return; // Inzwischen wurde eine andere Seite geöffnet
  const gescrollt = inhalt.querySelector('.liste')?.scrollTop;
  inhalt.replaceChildren(seite);
  const titel = seite.querySelector('h1');
  document.title = `${titel.dataset.seite ? titel.dataset.seite + ' · ' : ''}${titel.textContent} · Assessment Assistent`;
  if (pfad === letzterPfad) {
    const liste = inhalt.querySelector('.liste');
    if (liste) liste.scrollTop = gescrollt ?? 0;
  } else if (letzterPfad !== null) {
    titel.tabIndex = -1;
    titel.focus();
  }
  letzterPfad = pfad;
  // Eine Zeile der Kundenakte führt zur passenden Karte
  const karte = frage.has('karte') && document.getElementById('karte-' + frage.get('karte'));
  if (karte) {
    karte.focus({ preventScroll: true });
    karte.closest('section').scrollIntoView();
  }
}

/** Wechselt die Seite. Ist sie schon offen, wird sie neu gezeichnet. */
function gehe(adresse) {
  if (location.hash === '#' + adresse) return zeige();
  location.hash = adresse;
}

/** Das Formular mit ungespeichertem Text, falls es eines gibt */
const ungespeichert = () => [...document.querySelectorAll('form.bewahren')].find(f => [...f.elements].some(e => 'defaultValue' in e && e.value !== e.defaultValue));

window.addEventListener('hashchange', e => {
  const formular = ungespeichert();
  if (!formular) return zeige();
  const ziel = location.hash;
  history.replaceState(null, '', e.oldURL);
  rueckfrage(formular.querySelector('.verlassen'), 'Änderungen verwerfen?', 'Der Text ist noch nicht gespeichert.', 'Verwerfen',
    () => { formular.classList.remove('bewahren'); location.hash = ziel; }, 'gefahr', 'Weiter bearbeiten');
});
window.addEventListener('beforeunload', e => { if (ungespeichert()) e.preventDefault(); });
// Antwortet die App nicht, meldet das die Seite selbst.
api('zustand').then(z => { bestand = z.bestand; }, () => {}).then(zeige);
