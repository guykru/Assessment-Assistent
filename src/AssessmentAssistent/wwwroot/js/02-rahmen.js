'use strict';

// Lädt zuletzt: kennt alle Seiten und zeigt die, zu der die Adresse gehört.
const SEITEN = [
  [/^\/$/, seiteKunden],
  [/^\/kunde-neu$/, seiteNeuerKunde],
  [/^\/sammler$/, seiteSammler],
  [/^\/import$/, seiteImport],
  [/^\/akte\/(\d+)$/, seiteAkte],
  [/^\/akte\/(\d+)\/vergleich$/, seiteVergleich],
  [/^\/akte\/(\d+)\/befunde$/, seiteBefunde],
  [/^\/akte\/(\d+)\/ereignisse$/, seiteEreignisse],
  [/^\/akte\/(\d+)\/umgebung$/, seiteUmgebung],
  [/^\/akte\/(\d+)\/betrieb$/, seiteBetrieb],
  [/^\/akte\/(\d+)\/programme$/, seiteProgramme],
  [/^\/akte\/(\d+)\/systeme$/, seiteSysteme],
  [/^\/akte\/(\d+)\/ki$/, seiteKi],
  [/^\/akte\/(\d+)\/bericht$/, seiteBericht],
  [/^\/akte\/(\d+)\/verwalten$/, seiteVerwalten],
  [/^\/applikationen$/, () => seiteApplikationen(false)],
  [/^\/applikationen\/alle$/, () => seiteApplikationen(true)],
  [/^\/regeln$/, seiteRegeln],
  [/^\/einstellungen$/, seiteEinstellungen],
  [/^\/beenden$/, seiteBeenden],
];

async function zeichneRahmen(pfad = ort().pfad) {
  const [akten, zustand, sammler] = await Promise.all([api('akten'), api('zustand'), api('sammler')]);
  document.getElementById('band').replaceChildren(...(zustand.demo ? [h('b', null, 'DEMO'),
    h('span', null, 'Demo-Modus: Alle Namen, Firmen und Zahlen sind erfunden. Ihre echten Akten sind unberührt.'),
    h('span', { class: 'dehnen' }), h('a', { href: '#/einstellungen?beenden', click: e => { if (location.hash === '#/einstellungen?beenden') { e.preventDefault(); zeige(); } } }, 'Demo-Modus beenden')] : []));
  // Abgeschlossene stehen auf der Übersicht
  const offen = a => (pfad + '/').startsWith(`/akte/${a.id}/`), gezeigt = akten.filter(a => a.stand !== 'Abgeschlossen' || offen(a));
  const eintrag = (text, ziel, aktiv = pfad === ziel, art) => h('a', { href: '#' + ziel, class: art, 'aria-current': aktiv && 'page' }, text);
  document.getElementById('seitenleiste').replaceChildren(
    h('img', { src: 'bilder/logo-hell.png', alt: 'fleXunite' }),
    eintrag('Übersicht', '/'), eintrag('Sammler', '/sammler'), eintrag('ZIP importieren', '/import'), eintrag('Bekannte Applikationen', '/applikationen', /^\/applikationen(\/alle)?$/.test(pfad)), eintrag('Regeln', '/regeln'), eintrag('Einstellungen', '/einstellungen'),
    ...(gezeigt.length ? [h('p', null, 'Kunden'), h('div', { class: 'kunden' }, gezeigt.map(a => {
      const e = eintrag(a.name, `/akte/${a.id}`, offen(a));
      e.title = a.name;
      return e;
    }))] : []),
    ...(zustand.imContainer ? [] : [eintrag('App beenden', '/beenden', pfad === '/beenden', 'unten')]),
    h('p', { class: 'versionen' }, `App ${zustand.version}`, h('br'), `Sammler ${sammler.version}`));
}

function ort() {
  const [pfad, frage] = (location.hash.slice(1) || '/').split('?');
  return { pfad, frage: new URLSearchParams(frage) };
}

let lauf = 0, letzterPfad = null;

/** Woran sich ein Element nach dem Neuzeichnen wiederfinden lässt */
const merkmal = e => e.id ? `#${e.id}` : [e.tagName, e.name, e.getAttribute('href'), e.getAttribute('aria-label'), e.tagName === 'BUTTON' && e.textContent,
  e.closest('[aria-label]:not(a, button, input, select, textarea)')?.getAttribute('aria-label')].join('|');

/** Setzt eine Scrollstelle. Was noch lädt, macht die Seite erst länger, deshalb gilt sie eine kurze Zeit. */
function scrolle(element, stand) {
  if (!element) return;
  element.scrollTop = stand;
  if (Math.abs(element.scrollTop - stand) < 2) return;
  const wache = new MutationObserver(() => { element.scrollTop = stand; if (Math.abs(element.scrollTop - stand) < 2) ende(); });
  const ende = () => { wache.disconnect(); element.removeEventListener('wheel', ende); element.removeEventListener('pointerdown', ende); element.removeEventListener('keydown', ende); };
  for (const art of ['wheel', 'pointerdown', 'keydown']) element.addEventListener(art, ende, { passive: true });
  wache.observe(element, { childList: true, subtree: true });
  setTimeout(ende, 3000);
}

/** Alles auf der Seite, was für sich scrollt */
const scrollorte = inhalt => ({ seite: inhalt, fenster: document.scrollingElement, liste: inhalt.querySelector('.liste'), befund: inhalt.querySelector('.befund') });
/** Je Eintrag im Verlauf, wie weit gescrollt war. «Zurück» führt an dieselbe Stelle. */
const scrollstellen = new Map();
let gezeigteStelle = null;

/** Beim Neuzeichnen verschwindet das Element mit dem Fokus. Er geht an dasselbe neue, sonst an den gewählten Eintrag der Liste, in dieselbe Karte oder an die Überschrift. */
function setzeFokus(inhalt, gesucht, karte, titel) {
  const gleiches = gesucht && [...inhalt.querySelectorAll('a, button, input, select, textarea')].find(e => merkmal(e) === gesucht && !e.disabled);
  if (gleiches?.type === 'search') gleiches.setSelectionRange(gleiches.value.length, gleiches.value.length);
  const ziel = gleiches || inhalt.querySelector('.liste [aria-current=true]')
    || (karte && [...inhalt.querySelectorAll('section[aria-label]')].find(s => s.getAttribute('aria-label') === karte)?.querySelector('a, button:not(:disabled), input, select, textarea')) || titel;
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
  if (gezeigteStelle !== null) scrollstellen.set(gezeigteStelle, Object.fromEntries(Object.entries(scrollorte(inhalt)).map(([name, e]) => [name, e?.scrollTop ?? 0])));
  const listeVorher = inhalt.querySelector('.liste')?.scrollTop ?? 0, befundVorher = inhalt.querySelector('.befund')?.dataset.befund;
  const vorher = document.activeElement, mitFokus = inhalt.contains(vorher) && merkmal(vorher), karteVorher = mitFokus && vorher.closest('section[aria-label]')?.getAttribute('aria-label');
  inhalt.replaceChildren(seite);
  const titel = seite.querySelector('h1');
  document.title = `${titel.dataset.seite ? titel.dataset.seite + ' · ' : ''}${titel.textContent} · Assessment Assistent`;
  if (pfad === letzterPfad) {
    setzeFokus(inhalt, mitFokus, karteVorher, titel);
  } else if (letzterPfad !== null) {
    titel.tabIndex = -1;
    titel.focus();
  }
  const orte = scrollorte(inhalt), gemerkt = scrollstellen.get(stelle);
  const andererBefund = gezeigteStelle === stelle && orte.befund?.dataset.befund !== befundVorher;
  if (gemerkt) for (const [name, e] of Object.entries(orte)) scrolle(e, name === 'befund' && andererBefund ? 0 : gemerkt[name]);
  else if (pfad === letzterPfad) {
    if (orte.liste) orte.liste.scrollTop = listeVorher;
    // Schmal steht der Befund unter der Liste
    if (frage.has('befund') && orte.befund?.dataset.befund !== befundVorher && orte.befund && getComputedStyle(orte.befund.parentElement).gridTemplateColumns.split(' ').length === 1) orte.befund.scrollIntoView();
  } else orte.seite.scrollTop = orte.fenster.scrollTop = 0;
  const gewaehlt = orte.liste?.querySelector('[aria-current=true]');
  if (gewaehlt && (!gemerkt || andererBefund)) {
    const [a, l] = [gewaehlt.getBoundingClientRect(), orte.liste.getBoundingClientRect()];
    if (a.top < l.top || a.bottom > l.bottom) orte.liste.scrollTop += a.top - l.top - l.height / 3;
  }
  gezeigteStelle = stelle;
  if (pfad === '/einstellungen' && frage.has('beenden')) {
    const offeneFrage = inhalt.querySelector('.rueckfrage');
    offeneFrage?.scrollIntoView({ block: 'center' });
    offeneFrage?.querySelector('button').focus({ preventScroll: true });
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

/** Merkt sich Filter und Suche in der Adresse, ohne die Seite neu zu zeichnen. */
function ersetzeAdresse(neu) {
  history.replaceState(history.state, '', '#' + neu);
  adresse = location.href;
}

/** Das Formular mit ungespeichertem Text, falls es eines gibt */
const ungespeichert = () => [...document.querySelectorAll('form.bewahren')].find(f => [...f.elements].some(e => 'defaultValue' in e && e.value !== e.defaultValue));

/** Fragt zuerst nach, wenn sonst ungespeicherter Text verloren ginge. */
function mitRueckfrage(tun) {
  const formular = ungespeichert();
  if (!formular) return tun();
  rueckfrage(formular.querySelector('.verlassen'), 'Änderungen verwerfen?', 'Die Änderung ist noch nicht gespeichert.', 'Verwerfen', () => tun(formular), 'gefahr', 'Weiter bearbeiten');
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
  if (!history.state) {
    history.replaceState({ stelle: stelle + 1 }, '');
    // Ein neuer Eintrag löst ab, was bisher «Vorwärts» war
    for (const alte of [...scrollstellen.keys()]) if (alte > stelle) scrollstellen.delete(alte);
  }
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
