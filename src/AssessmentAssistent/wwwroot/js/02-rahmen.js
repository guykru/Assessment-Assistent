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
  const [akten, zustand, sammler] = await Promise.all([api('akten'), api('zustand'), api('sammler')]);
  document.getElementById('band').replaceChildren(...(zustand.demo ? [h('b', null, 'DEMO'),
    h('span', null, 'Demo-Modus: Alle Namen, Firmen und Zahlen sind erfunden. Ihre echten Akten sind unberührt.'),
    h('span', { class: 'dehnen' }), h('a', { href: '#/einstellungen?beenden' }, 'Demo-Modus beenden')] : []));
  const eintrag = (text, ziel, aktiv = pfad === ziel, art) => h('a', { href: '#' + ziel, class: art, 'aria-current': aktiv && 'page' }, text);
  document.getElementById('seitenleiste').replaceChildren(
    h('img', { src: 'bilder/logo-hell.png', alt: 'fleXunite' }),
    eintrag('Übersicht', '/'), eintrag('Sammler', '/sammler'), eintrag('ZIP importieren', '/import'), eintrag('Regeln', '/regeln'), eintrag('Einstellungen', '/einstellungen'),
    ...(akten.length ? [h('p', null, 'Kunden')] : []),
    ...akten.map(a => eintrag(a.name, `/akte/${a.id}`, (pfad + '/').startsWith(`/akte/${a.id}/`))),
    ...(zustand.imContainer ? [] : [eintrag('App beenden', '/beenden', pfad === '/beenden', 'unten')]),
    h('p', { class: 'versionen' }, `App ${zustand.version}`, h('br'), `Sammler ${sammler.version}`));
}

function ort() {
  const [pfad, frage] = (location.hash.slice(1) || '/').split('?');
  return { pfad, frage: new URLSearchParams(frage) };
}

let lauf = 0, letzterPfad = null;

/** Woran sich ein Element nach dem Neuzeichnen wiederfinden lässt */
const merkmal = e => [e.tagName, e.id, e.name, e.getAttribute('href'), e.getAttribute('aria-label')].join('|');

/** Beim Neuzeichnen verschwindet das Element mit dem Fokus. Er geht an dasselbe neue, sonst an den gewählten Eintrag der Liste oder die Überschrift. */
function setzeFokus(inhalt, gesucht, titel) {
  const gleiches = gesucht && [...inhalt.querySelectorAll('a, button, input, select, textarea')].find(e => merkmal(e) === gesucht && !e.disabled);
  const ziel = gleiches || inhalt.querySelector('.liste [aria-current=true]') || titel;
  if (ziel === titel) titel.tabIndex = -1;
  ziel.focus({ preventScroll: true });
}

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
  const vorher = document.activeElement, mitFokus = inhalt.contains(vorher) && vorher.tagName !== 'BUTTON' && merkmal(vorher);
  inhalt.replaceChildren(seite);
  const titel = seite.querySelector('h1');
  document.title = `${titel.dataset.seite ? titel.dataset.seite + ' · ' : ''}${titel.textContent} · Assessment Assistent`;
  if (pfad === letzterPfad) {
    const liste = inhalt.querySelector('.liste');
    if (liste) liste.scrollTop = gescrollt ?? 0;
    setzeFokus(inhalt, mitFokus, titel);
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

/** Fragt zuerst nach, wenn sonst ungespeicherter Text verloren ginge. */
function mitRueckfrage(tun) {
  const formular = ungespeichert();
  if (!formular) return tun();
  rueckfrage(formular.querySelector('.verlassen'), 'Änderungen verwerfen?', 'Der Text ist noch nicht gespeichert.', 'Verwerfen', () => tun(formular), 'gefahr', 'Weiter bearbeiten');
}

// Jeder Eintrag im Verlauf trägt eine Nummer. So lässt sich ein Wechsel zurücknehmen, ohne dass eine Seite doppelt im Verlauf steht.
let stelle = history.state?.stelle ?? 0, nachRueckkehr = null, adresse = location.href;
history.replaceState({ stelle }, '');

window.addEventListener('popstate', () => {
  // Ein Klick auf die offene Seite ersetzt den Eintrag durch einen ohne Nummer
  if (!history.state && location.href === adresse) history.replaceState({ stelle }, '');
});
window.addEventListener('hashchange', () => {
  if (nachRueckkehr) {
    const frage = nachRueckkehr;
    nachRueckkehr = null;
    return frage();
  }
  if (!history.state) history.replaceState({ stelle: stelle + 1 }, '');
  const neue = history.state.stelle, weg = neue - stelle;
  if (weg && ungespeichert()) {
    nachRueckkehr = () => mitRueckfrage(formular => { formular?.classList.remove('bewahren'); history.go(weg); });
    return history.go(-weg);
  }
  [stelle, adresse] = [neue, location.href];
  zeige();
});
window.addEventListener('beforeunload', e => { if (ungespeichert()) e.preventDefault(); });
// Antwortet die App nicht, meldet das die Seite selbst.
api('zustand').then(z => { bestand = z.bestand; }, () => {}).then(zeige);
