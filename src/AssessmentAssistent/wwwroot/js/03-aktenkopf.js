'use strict';

// Steht über jeder Seite einer Akte: Kunde, Stand und die Reiter

const REITER = { ueberblick: ['Überblick', ''], befunde: ['Befunde', '/befunde'], systeme: ['Systeme', '/systeme'], ki: ['KI', '/ki'], bericht: ['Bericht', '/bericht'], verwalten: ['Verwalten', '/verwalten'] };

/** @param kopf Antwort von «akten/:id/kopf»
 * @param seite Name im Titel des Fensters. Bei Unterseiten ein anderer als der des Reiters. */
function aktenkopf({ akte, systeme, worker, offen, ki }, aktiv, seite = REITER[aktiv][0]) {
  const menge = [worker > 0 && `${worker} Worker`, systeme > worker && `${systeme - worker} ${worker ? (systeme - worker === 1 ? 'weiteres System' : 'weitere Systeme') : systeme === 1 ? 'System' : 'Systeme'}`].filter(Boolean).join(', ');
  const zahl = { befunde: offen, systeme, ki };
  return h('header', { class: 'aktenkopf' }, h('h1', { 'data-seite': seite }, akte.name),
    h('p', { class: 'leise' }, [STAND[akte.stand], menge, akte.datenVom ? `Daten vom ${datum(akte.datenVom)}` : 'Noch keine Daten'].filter(Boolean).join(' · ')),
    h('nav', { class: 'reiter', 'aria-label': 'Akte' }, Object.entries(REITER).map(([name, [text, pfad]]) =>
      h('a', { href: `#/akte/${akte.id}${pfad}`, class: name === 'verwalten' && 'rechts', 'aria-current': name === aktiv && 'page' }, text, zahl[name] > 0 && [' ', h('span', { class: 'leise' }, zahl[name])]))));
}

/** Überschrift einer Seite unter «Systeme» */
const unterkopf = (id, titel, angaben) => h('div', { class: 'unterkopf' }, h('p', { class: 'klein' }, h('a', { href: `#/akte/${id}/systeme` }, '‹ Systeme')),
  h('div', { class: 'reihe' }, h('h2', null, titel), angaben && h('span', { class: 'leise' }, angaben)));

const OHNE_WORKER = 'Noch nicht bewertet. Dafür fehlt ein gelesener Worker.';
