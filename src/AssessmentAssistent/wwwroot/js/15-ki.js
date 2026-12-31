'use strict';

// Der Reiter «KI»: was zum Einschalten fehlt, und alles, wozu die KI etwas sagen kann. Übertragen wird erst nach einer Vorschau.

const KI_BEFUNDE_SOFORT = 4;
const KI_ZWECK = [
  ['kiAnalyseErlaubt', 'Befunde analysieren', 'Übertragen werden Anzahl, Zeitpunkte, Versionen, Programme, Module und Codes. Namen von Servern und unbekannten Programmen sind ersetzt, einzelne Programmnamen können Sie freigeben. Ihre Nachfragen gehen als freier Text mit, ohne die Namen aus der Akte.'],
  ['kiErlaubt', 'Unbekannte Ereignisse erklären', 'Übertragen werden nur Quelle und ID eines Ereignisses.'],
];

async function seiteKi(_, id) {
  const [kopf, ki, uebertragungen] = await Promise.all(['kopf', 'ki', 'ki-uebertragungen'].map(teil => api(`akten/${id}/${teil}`)));
  const { akte } = kopf, offen = akte.stand !== 'Abgeschlossen', ereignisse = kiEreignisse(ki.ereignisse), zustimmung = akte.kiErlaubt || akte.kiAnalyseErlaubt;
  const bereit = ki.schluesselVorhanden && zustimmung, einrichten = offen && !ki.demo && !bereit;
  // Wer noch nicht fertig eingerichtet hat, sieht schon Vorhandenes, aber keine Knöpfe, die nicht gehen
  const befunde = einrichten ? ki.befunde.filter(b => b.analyseVom) : ki.befunde, gezeigt = einrichten ? ereignisse.filter(e => e.hinweis) : ereignisse;
  const darf = offen && !ki.demo && bereit, leer = !ki.befunde.length && !ereignisse.length;
  return h('div', null, aktenkopf(kopf, 'ki'),
    ki.demo ? h('p', { class: 'karte breit' }, 'Im Demo-Modus sind Anfragen an die KI gesperrt. Die gezeigten Antworten sind erfunden.')
      : einrichten ? kiEinrichten(akte, ki) : kiStand(akte, offen),
    leer ? h('p', { class: 'karte breit' }, NICHTS_FUER_KI) : einrichten && danachMoeglich(ki.befunde.filter(b => b.moeglich && !b.akzeptiert && !b.analyseVom), ereignisse.filter(e => !e.hinweis && e.urteil !== 'Gesperrt')),
    befunde.length > 0 && kiBefundliste(befunde, akte, darf && akte.kiAnalyseErlaubt, darf && !akte.kiAnalyseErlaubt),
    gezeigt.length > 0 && kiEreignisliste(gezeigt, akte, offen, darf && akte.kiErlaubt, darf && !akte.kiErlaubt),
    kiUebertragungen(uebertragungen));
}

const NICHTS_FUER_KI = 'Zurzeit gibt es nichts, wozu die KI etwas sagen kann.';
const OHNE_ZUSTIMMUNG = 'Dafür fehlt die Zustimmung des Kunden.';

function kiEinrichten(akte, ki) {
  const ort = h('div'), fertig = akte.kiErlaubt || akte.kiAnalyseErlaubt;
  const schritt = (ja, nr, titel, text, rechts, darunter) => h('li', { class: ja && 'ja' }, h('span', { class: 'nummer', 'aria-hidden': 'true' }, ja ? '✓' : nr),
    h('div', null, h('b', null, titel), h('p', { class: 'leise klein' }, text), darunter), rechts);
  const bestaetige = knopf('Zustimmung bestätigen', () => {
    bestaetige.hidden = true;
    ort.replaceChildren(zustimmungskasten(akte, zeige, () => { ort.replaceChildren(); bestaetige.hidden = false; bestaetige.focus(); }));
    ort.querySelector('input').focus();
  }, ki.schluesselVorhanden ? 'haupt' : '');
  return h('section', { class: 'karte breit', 'aria-label': 'KI einrichten' }, h('h2', null, `KI für ${akte.name} einrichten`),
    h('p', { class: 'leise' }, 'Claude sucht nach möglichen Ursachen. Vor jeder Übertragung sehen Sie, was hinausgeht.'),
    h('ol', { class: 'schritte' },
      ki.schluesselVorhanden ? schritt(true, 1, 'Schlüssel eingetragen', ['Gilt für alle Kunden auf diesem Gerät. ', h('a', { href: '#/einstellungen' }, 'Ändern')])
        : schritt(false, 1, 'Schlüssel eintragen', 'Gilt für alle Kunden auf diesem Gerät.', null, schluesseleingabe(ki.schluesselAenderbar)),
      fertig ? schritt(true, 2, 'Zustimmung des Kunden bestätigt', KI_ZWECK.filter(([feld]) => akte[feld]).map(([, name]) => name).join(', '))
        : schritt(false, 2, 'Zustimmung des Kunden bestätigen', 'Ohne Zustimmung geht nichts an die KI.', bestaetige)), ort);
}

function danachMoeglich(befunde, ereignisse) {
  if (!befunde.length && !ereignisse.length) return false;
  const [erster] = befunde;
  return h('section', { class: 'karte breit', 'aria-label': 'Danach möglich' }, h('h2', null, 'Danach möglich'),
    erster && h('p', null, `${anzahl(befunde.length, 'Befund', 'Befunde')} zu Ereignissen analysieren${befunde.length > 1 ? ', zum Beispiel' : ':'} «${erster.titel}»`),
    ereignisse.length > 0 && h('p', null, `${anzahl(ereignisse.length, 'Ereignis', 'Ereignisse')} ohne geprüfte Regel erklären`));
}

/** Eine Zeile, wenn alles eingerichtet ist. In einer abgeschlossenen Akte geht nur noch der Widerruf. */
function kiStand(akte, offen) {
  const ort = h('div'), erteilt = KI_ZWECK.filter(([feld]) => akte[feld]), daten = erteilt.map(([feld]) => akte[feld + 'Am']).filter(Boolean).sort();
  const aendern = knopf('Zustimmung ändern', () => {
    ort.replaceChildren(zustimmungskasten(akte, zeige, () => { ort.replaceChildren(); aendern.focus(); }));
    ort.querySelector('input:enabled')?.focus();
  });
  return h('div', { class: 'kistand' }, h('div', { class: 'reihe' },
    offen ? [h('span', { class: 'gut' }, '✓ Bereit'), h('span', { class: 'leise' }, `Schlüssel eingetragen · ${daten.length ? `Zustimmung erteilt am ${datum(daten.at(-1))}` : 'Zustimmung erteilt'}`)]
      : h('span', null, 'Die Akte ist abgeschlossen. Neue Anfragen an die KI sind gesperrt.'),
    h('span', { class: 'dehnen' }), erteilt.length > 0 && aendern), ort);
}

/** Zwei Häkchen, weil jede Zustimmung für sich gilt. Vorab gesetzt ist nur, was schon bestätigt ist.
 * @param fertig läuft nach dem Speichern, die Akte ist dann nachgeführt
 * @param abbrechen fehlt, wo der Kasten von selbst da steht */
function zustimmungskasten(akte, fertig, abbrechen) {
  const ort = h('div'), hatte = KI_ZWECK.some(([feld]) => akte[feld]), zu = akte.stand === 'Abgeschlossen';
  const felder = KI_ZWECK.map(([feld]) => h('input', { type: 'checkbox', checked: akte[feld], disabled: zu && !akte[feld], change: () => { speichern.disabled = unveraendert(); } }));
  const unveraendert = () => KI_ZWECK.every(([feld], i) => felder[i].checked === akte[feld]);
  const speichern = knopf(hatte ? 'Speichern' : 'Zustimmung liegt vor', async e => {
    const neu = Object.fromEntries(KI_ZWECK.map(([feld], i) => [feld, felder[i].checked]));
    await versuche(ort, async () => {
      await api(`akten/${akte.id}/ki-zustimmungen`, 'PUT', { hinweis: neu.kiErlaubt, analyse: neu.kiAnalyseErlaubt });
      Object.assign(akte, neu);
      await fertig();
    }, e.currentTarget);
  }, 'haupt');
  speichern.disabled = true;
  return h('div', { class: 'rueckfrage zustimmung', role: 'group', 'aria-label': 'Zustimmung des Kunden' }, h('b', null, `Wozu hat ${akte.name} zugestimmt?`),
    KI_ZWECK.map(([, name, text], i) => h('label', { class: 'wahl' }, felder[i], h('span', null, h('b', null, name), h('span', { class: 'leise klein' }, text)))),
    h('p', { class: 'leise klein meldung' }, KI_SPEICHERT), h('div', { class: 'reihe' }, speichern, abbrechen && knopf('Abbrechen', abbrechen)), ort);
}

/** Das Feld für den Schlüssel, hier und in den Einstellungen */
function schluesseleingabe(aenderbar) {
  if (!aenderbar) return h('p', { class: 'meldung' }, 'Der Container bekommt den Schlüssel aus einer Datei. Die Anleitung steht in LIESMICH.md bei docker-compose.yml.');
  const ort = h('div'), feld = h('input', { type: 'password', autocomplete: 'off', spellcheck: 'false' });
  return h('div', null, h('label', null, 'Schlüssel von Anthropic', feld),
    h('p', { class: 'leise klein' }, 'Wird verschlüsselt auf diesem Gerät abgelegt und danach nicht mehr angezeigt. ',
      h('a', { href: 'https://platform.claude.com/settings/keys', target: '_blank', rel: 'noopener noreferrer' }, 'Schlüssel erstellen')),
    h('div', { class: 'reihe meldung' }, knopf('Speichern', e => versuche(ort, async () => { await api('ki/schluessel', 'PUT', { schluessel: feld.value }); await zeige(); }, e.currentTarget), 'haupt')), ort);
}

/** Die ersten Zeilen, dazu alles, was schon eine Antwort hat. Der Rest kommt auf Klick. */
function kiListe(zeilen, sofort, alle) {
  const elemente = zeilen.map(([inhalt, hatAntwort], i) => h('li', { hidden: i >= sofort && !hatAntwort }, inhalt));
  const mehr = elemente.some(e => e.hidden) && h('div', { class: 'reihe meldung' }, knopf(alle, () => { for (const e of elemente) e.hidden = false; mehr.remove(); }));
  return [h('ul', { class: 'zeilen' }, elemente), mehr];
}

function kiBefundliste(liste, akte, darf, ohneZustimmung) {
  const zeile = b => {
    const ziel = ki => befundadresse(akte.id, { status: b.status, befund: b.regelId, ki });
    const menge = b.moeglich ? `${b.anzahl}-mal auf ${anzahl(b.systeme, b.fuerServer ? 'Server' : 'Worker', b.fuerServer ? 'Servern' : 'Workern')}` : 'weicht nicht mehr ab';
    return h('div', { class: 'reihe' }, schwere(b.schwere), h('div', { class: 'dehnen' }, h('b', null, b.titel), h('p', { class: 'leise klein' }, [menge, b.akzeptiert && 'bewusst akzeptiert'].filter(Boolean).join(' · '))),
      b.analyseVom ? [h('span', { class: 'leise' }, `Analyse vom ${datum(b.analyseVom)}`), verweis('Ansehen', ziel('ansehen'), 'haupt')] : darf && verweis('Analysieren', ziel('vorschau')));
  };
  return h('section', { class: 'karte breit', 'aria-label': 'Befunde analysieren' }, h('h2', null, 'Befunde analysieren'),
    h('p', { class: 'leise' }, 'Mögliche Ursachen mit Beleg und Prüfschritt. Immer eine KI-Vermutung, nie ein Befund.'), ohneZustimmung && h('p', { class: 'meldung' }, OHNE_ZUSTIMMUNG),
    kiListe(liste.map(b => [zeile(b), b.analyseVom]), KI_BEFUNDE_SOFORT, `Alle ${liste.length} Befunde anzeigen`));
}

/** Dasselbe Ereignis kann als Warnung und als Fehler vorkommen. An die KI gehen nur Quelle und ID, deshalb steht es hier einmal. Zuerst, was schon eine Antwort hat. */
function kiEreignisse(liste) {
  const gruppen = new Map();
  for (const e of liste) {
    const name = `${e.quelle.toUpperCase()} ${e.id}`, da = gruppen.get(name);
    gruppen.set(name, da ? { ...da, stufen: [...new Set([...da.stufen, e.stufe])], anzahl: da.anzahl + e.anzahl, worker: Math.max(da.worker, e.worker) } : { ...e, stufen: [e.stufe] });
  }
  return [...gruppen.values()].sort((a, b) => Boolean(b.hinweis) - Boolean(a.hinweis));
}

function kiEreignisliste(liste, akte, offen, darf, ohneZustimmung) {
  const zeile = e => {
    const darunter = h('div'), zu = () => { darunter.replaceChildren(); erklaeren.hidden = false; erklaeren.focus(); };
    const erklaeren = knopf('Erklären', () => {
      erklaeren.hidden = true;
      darunter.replaceChildren(uebertragung(e, akte, zu));
      darunter.querySelector('input, button:enabled').focus();
    });
    if (e.hinweis) darunter.append(hinweis(e.hinweis, akte, offen));
    return h('div', null, h('div', { class: 'reihe' }, h('div', { class: 'dehnen' }, h('b', null, `${e.quelle} ${e.id}`), h('p', { class: 'leise klein' }, `${e.stufen.sort().join(' und ')} · ${e.anzahl}-mal auf ${anzahl(e.worker, 'Worker', 'Workern')}`)),
      !e.hinweis && (e.urteil === 'Gesperrt' ? h('span', { class: 'leise klein' }, 'Name könnte den Kunden verraten') : darf && erklaeren)), darunter);
  };
  return h('section', { class: 'karte breit', 'aria-label': 'Unbekannte Ereignisse erklären' }, h('h2', null, 'Unbekannte Ereignisse erklären'),
    h('p', { class: 'leise' }, 'Warnungen und Fehler ohne geprüfte Regel.'), ohneZustimmung && h('p', { class: 'meldung' }, OHNE_ZUSTIMMUNG),
    kiListe(liste.map(e => [zeile(e), e.hinweis]), ZEILEN_SOFORT, `Alle ${liste.length} Ereignisse anzeigen`));
}

const KI_FUNKTION = { Hinweis: 'KI-Hinweis', Analyse: 'KI-Analyse', Nachfrage: 'Nachfrage' };
const KI_ERGEBNIS = { beantwortet: '', gescheitert: 'Keine verwendbare Antwort', offen: 'Ausgang offen oder unbekannt' };

/** Alles, was zu diesem Kunden hinausging, wörtlich */
function kiUebertragungen(liste) {
  // Das Thema steht im Übertragenen selbst: Quelle und ID eines Hinweises, der Titel des Befunds einer Analyse
  const thema = u => u.funktion === 'Hinweis' ? /Quelle: (.*)\s+ID: (\d+)/.exec(u.inhalt ?? '')?.slice(1).join(' ') : /1\. Befund: (.*?)\. Ereignis/.exec(u.inhalt ?? '')?.[1];
  const zeile = u => h('li', null, h('b', null, [KI_FUNKTION[u.funktion], thema(u)].filter(Boolean).join(': ')), h('p', { class: 'leise klein' }, `${zeitpunkt(u.am)} · ${KI_ERGEBNIS[u.ergebnis] || u.modell}`),
    u.inhalt === null ? h('p', { class: 'leise klein' }, 'Der Inhalt wurde mit dem Import entfernt.') : h('details', null, h('summary', null, 'Inhalt ansehen'), h('pre', null, u.inhalt)));
  return h('section', { class: 'karte breit', 'aria-label': 'An die KI übertragen' }, liste.length
    ? h('details', null, h('summary', null, `Was bisher übertragen wurde (${liste.length})`), h('ul', { class: 'zeilen' }, liste.map(zeile)))
    : h('p', { class: 'leise' }, 'Zu diesem Kunden wurde bisher nichts an die KI übertragen.'));
}
