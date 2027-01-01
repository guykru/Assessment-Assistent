'use strict';

// Steht über jeder Seite einer Akte: Kunde, Stand und die Reiter

/** Alles über die gelesenen Systeme liegt an einem Ort, als zweite Zeile unter dem Reiter «Systeme» */
const UNTERREITER = { Systeme: ['Alle Systeme', 'systeme'], Programme: ['Programme', 'programme'], Ereignisse: ['Ereignisse', 'ereignisse'], Umgebung: ['Umgebung', 'umgebung'], Betrieb: ['Betrieb', 'betrieb'] };

const REITER = { ueberblick: ['Überblick', ''], befunde: ['Befunde', '/befunde'], systeme: ['Systeme', '/systeme'], ki: ['KI', '/ki'], bericht: ['Bericht', '/bericht'], verwalten: ['Verwalten', '/verwalten'] };

/** @param kopf Antwort von «akten/:id/kopf»
 * @param seite Name im Titel des Fensters. Bei Unterseiten ein anderer als der des Reiters. */
function aktenkopf({ akte, systeme, worker, offen }, aktiv, seite = REITER[aktiv][0]) {
  const menge = [worker > 0 && `${worker} Worker`, systeme > worker && `${systeme - worker} ${worker ? (systeme - worker === 1 ? 'weiteres System' : 'weitere Systeme') : systeme === 1 ? 'System' : 'Systeme'}`].filter(Boolean).join(', ');
  const zahl = { befunde: offen > 0 && `${offen} offen`, systeme: systeme > 0 && systeme }, zu = akte.stand === 'Abgeschlossen';
  return h('header', { class: 'aktenkopf' }, h('h1', { 'data-seite': seite }, akte.name),
    h('p', { class: 'leise' }, zu && [h('span', { class: 'marke fertig' }, 'Abgeschlossen'), ' '], [!zu && STAND[akte.stand], menge, akte.datenVom ? `Daten vom ${datum(akte.datenVom)}` : 'Noch keine Daten'].filter(Boolean).join(' · ')),
    h('nav', { class: 'reiter', 'aria-label': 'Akte' }, Object.entries(REITER).map(([name, [text, pfad]]) =>
      h('a', { href: `#/akte/${akte.id}${pfad}`, class: name === 'verwalten' && 'rechts', 'aria-current': name === aktiv && 'page' }, text, zahl[name] && [' ', h('span', { class: 'leise' }, zahl[name])]))),
    aktiv === 'systeme' && h('nav', { class: 'unterreiter', 'aria-label': 'Systeme' }, Object.entries(UNTERREITER).map(([name, [text, pfad]]) =>
      h('a', { href: `#/akte/${akte.id}/${pfad}`, 'aria-current': name === seite && 'page' }, text))));
}

/** Überschrift einer Seite unter «Systeme» */
const unterkopf = (titel, angaben) => h('div', { class: 'unterkopf' },
  h('div', { class: 'reihe' }, h('h2', null, titel), angaben && h('span', { class: 'leise' }, angaben)));

/** Statt einer Auswertung, solange die Akte nicht bewertet ist. Nennt den einen Schritt, der fehlt. */
function ohneBewertung({ akte, bewertbar, systeme }) {
  const ort = h('div'), offen = akte.stand !== 'Abgeschlossen';
  const bewerte = e => versuche(ort, async () => { await api(`akten/${akte.id}/bewerten`, 'POST'); await zeige(); melde('Die Akte ist bewertet.'); }, e.currentTarget);
  return h('div', { class: 'karte schmal' }, h('p', null, bewertbar ? 'Die Daten sind importiert, aber noch nicht bewertet.'
      : `${systeme || akte.datenVom ? 'Noch nicht bewertet' : 'Noch keine Daten'}. Importieren Sie ein ZIP des Sammlers. Bewerten lassen sich Worker, Server, Active Directory und Entra ID.`),
    offen && h('div', { class: 'reihe meldung' }, bewertbar ? knopf('Jetzt bewerten', bewerte, 'haupt') : verweis('ZIP importieren', `#/import?akte=${akte.id}`, 'haupt')), ort);
}

/** Was in einer Akte als Nächstes zu tun ist: Lage, Knopf und Ziel. Der Server entscheidet, hier stehen nur die Worte. */
function naechsterSchritt({ akte, naechster, nochZuWaehlen, berichtVom }) {
  const bericht = berichtVom && `Bericht vom ${tag(berichtVom)}`, seite = `#/akte/${akte.id}/bericht`;
  return {
    Importieren: [akte.datenVom ? 'Noch kein Worker oder Server gelesen' : 'Noch keine Daten', 'ZIP importieren', `#/import?akte=${akte.id}`],
    Bewerten: ['Importiert, noch nicht bewertet', 'Bewerten', `#/akte/${akte.id}`],
    BefundeWaehlen: [`Noch ${anzahl(nochZuWaehlen, 'Befund', 'Befunde')} fürs Gespräch wählen`, 'Befunde wählen', seite],
    BerichtErstellen: ['Bericht noch nicht erstellt', 'Bericht erstellen', seite],
    BerichtErneuern: [`Seit dem ${bericht} hat sich etwas geändert`, 'Bericht erneuern', seite],
    Abschliessen: [bericht || 'Bericht erstellt', 'Akte abschliessen', seite],
    AkteOeffnen: [bericht || 'Kein Bericht erstellt', 'Akte öffnen', `#/akte/${akte.id}`],
  }[naechster];
}
