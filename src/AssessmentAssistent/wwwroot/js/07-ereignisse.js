'use strict';

const zahlkopf = text => h('th', { scope: 'col', class: 'zahl' }, text);
const zahlfeld = wert => h('td', { class: 'zahl' }, wert);

async function seiteEreignisse(_, id) {
  const [kopfdaten, e] = await Promise.all([api(`akten/${id}/kopf`), api(`akten/${id}/ereignisse`)]);
  const { akte } = kopfdaten, kopf = [aktenkopf(kopfdaten, 'systeme', 'Ereignisse'), unterkopf('Ereignisse', e.regelstand === null ? 'Noch nicht bewertet' : `${e.verlauf ? verlaufstitel(e.verlauf) : `Daten vom ${datum(e.datenVom)}`} · Regelstand ${e.regelstand}`)], v = e.verlauf, zeiten = (liste, wort) => v ? geleseneAbende(v, liste, wort) : zeitraeume(liste, wort);
  if (e.regelstand === null) return h('div', null, kopf, ohneBewertung(kopfdaten));
  if (!e.zeitraeume.length && !e.server?.zeitraeume.length) return h('div', null, kopf, h('p', { class: 'karte schmal' }, 'In den importierten Daten sind keine Ereignisse. Lesen Sie die Worker mit der aktuellen Version des Sammlers neu ein.'));
  return h('div', null, kopf, v && zeitraumwahl(v, akte),
    e.zeitraeume.length > 0 && [!v && zeiten(e.zeitraeume, 'Worker'), auffaellige(e, id), v && zeiten(e.zeitraeume, 'Worker'), ohneRegel(e, akte)], e.server && serverabschnitt(e, id, zeiten));
}

/** Gewöhnliche Server stehen für sich. Ihre Zahlen gehören nicht zu denen der Worker. */
function serverabschnitt({ server: s, schwellen, verlauf }, id, zeiten) {
  const alt = s.ohneEreignisse.length > 0 && h('p', { class: 'warnung meldung' }, `Von ${aufzaehlung(s.ohneEreignisse, 5)} sind keine Ereignisse gelesen. Mit Sammler 1.10 oder neuer neu lesen.`);
  if (!s.zeitraeume.length) return h('section', { class: 'karte breit', 'aria-label': 'Ereignisse von Servern' }, h('h2', null, 'Server'), alt);
  const offen = s.nichtPruefbar > 0 && `${s.nichtPruefbar} ${s.nichtPruefbar === 1 ? 'Regel zu Ereignissen von Servern liess' : 'Regeln zu Ereignissen von Servern liessen'} sich nicht überall prüfen.`;
  const ruhig = s.ohneAussage ? 'Die Ereignisse liessen sich nicht prüfen. Zur Stabilität der Server gibt es keine Aussage.' : 'Keine Häufung über der Schwelle gefunden.';
  return h('div', { role: 'region', 'aria-label': 'Ereignisse von Servern' }, h('h2', { class: 'abschnitt' }, 'Server'), alt, zeiten(s.zeitraeume, 'Server'),
    auffaellige({ auffaellig: s.auffaellig, schwellen, verlauf, stabilitaet: { ruhig, offen } }, id, 'Server', serverschwelle),
    s.ohneRegel.length > 0 && h('section', { class: 'karte breit', 'aria-label': 'Server ohne geprüfte Regel' }, h('h2', null, 'Ohne geprüfte Regel'),
      h('p', { class: 'leise klein' }, 'Warnungen und Fehler, zu denen keine Herstellerquelle geprüft ist. Sie zählen in keiner Übersicht mit.', musterhinweis(s.ohneRegel)),
      ereignistabelle('Server ohne geprüfte Regel', ['Quelle', 'ID', 'Stufe', 'Anzahl', 'Server', 'Zuletzt'], s.ohneRegel.map((o, i) => ({ versteckt: i >= ZEILEN_SOFORT, felder: [[o.quelle, musterzeile(o)], o.id, o.stufe, o.anzahl, o.worker, uhrzeit(o.letzte) || '–'] })))));
}

const musterzeile = e => mustertext(e.muster) && h('div', { class: 'leise klein' }, mustertext(e.muster));
const musterhinweis = liste => liste.some(e => mustertext(e.muster)) && ` ${MUSTERWERT}`;

function zeitraeume(liste, wort) {
  const kuerzer = liste.filter(z => z.tageGelesen !== null && z.tageGelesen < z.tageGewaehlt).length;
  const vorStart = liste.filter(z => z.vorStart > 0);
  const gewaehlt = [...new Set(liste.map(z => z.tageGewaehlt))].sort((a, b) => a - b).join(' oder ');
  return h('section', { class: 'karte breit' },
    h('div', { class: 'reihe' }, h('b', null, `${liste.length} ${wort} · ${gewaehlt === '1' ? '1 Tag' : gewaehlt + ' Tage'} gewählt`),
      kuerzer > 0 && h('span', { class: 'warnung' }, `${kuerzer} ${wort} ${kuerzer === 1 ? 'reicht' : 'reichen'} weniger weit zurück`)),
    h('details', { class: 'meldung', open: kuerzer > 0 }, h('summary', null, `Gelesener Zeitraum pro ${wort}`), h('table', null,
      h('thead', null, h('tr', null, [wort, 'Ältester Eintrag', 'Letzter Start'].map(t => h('th', { scope: 'col' }, t)), zahlkopf('Gelesen'))),
      h('tbody', null, liste.map(z => h('tr', null, h('td', null, z.system), h('td', null, datum(z.aeltesterEintrag) || '–'), h('td', null, datum(z.letzterStart) || '–'),
        zahlfeld(z.tageGelesen === null ? 'keine Einträge' : tagetext(z.tageGelesen) + (z.seitStart ? ', seit letztem Start' : ''))))))),
    vorstarthinweis(vorStart));
}

const vorstarthinweis = liste => liste.length > 0 && h('p', { class: 'leise meldung' }, `${liste.map(z => `${z.system}: ${anzahl(z.vorStart, 'Ereignis', 'Ereignisse')}`).join(', ')} aus der Zeit vor dem letzten Start. Sie stammen vermutlich aus dem Abbild und zählen nicht mit.`);

function auffaellige({ auffaellig, schwellen, stabilitaet, verlauf }, id, wort = 'Worker', schwelle = schwellentext) {
  const titelzelle = (a, wann) => {
    const programm = a.codeart === 'einstellung' ? einstellungsbereich(a.programm) : a.programm, name = a.modul && a.programm ? `${a.titel}: ${a.programm}` : a.titel;
    const zusatz = [a.modul ? `auffällig in Verbindung mit ${a.modul}` : programm, a.akzeptiert && 'bewusst akzeptiert'].filter(Boolean).join(' · ');
    return h('td', null, verlauf && h('div', null, schwere(a.schwere)), h('a', { href: `#/akte/${id}/befunde?befund=${encodeURIComponent(a.regelId)}` }, name), zusatz && h('div', { class: 'leise klein' }, zusatz), wann && h('div', { class: 'leise klein' }, wann), musterzeile(a));
  };
  const zeile = a => h('tr', null, h('td', null, schwere(a.schwere)), titelzelle(a), zahlfeld(a.anzahl), zahlfeld(a.worker));
  return h('section', { class: 'karte breit' }, h('h2', null, verlauf ? 'Auffällig pro Tag' : 'Auffällig'),
    h('p', { class: 'leise klein' }, `${schwelle(schwellen)}, Erfahrungswert fleXunite${auffaellig.some(a => a.abEinem) ? '. Schwere Ereignisse schon ab dem ersten Mal.' : ''}${verlauf ? '. Gezählt im gewählten Zeitraum, die Zahl im Feld ist die Anzahl an diesem Tag.' : ''}`.replace('.. ', '. ')),
    musterhinweis(auffaellig) && h('p', { class: 'leise klein' }, MUSTERWERT),
    auffaellig.length && verlauf ? auffaelligProTag(auffaellig, verlauf, wort, titelzelle) : auffaellig.length ? h('table', { class: 'meldung' }, h('thead', null, h('tr', null, h('th', { scope: 'col' }, 'Schwere'), h('th', { scope: 'col' }, 'Ereignis'), zahlkopf('Anzahl'), zahlkopf(wort))),
      h('tbody', null, auffaellig.map(zeile))) : h('p', { class: 'meldung' }, stabilitaet.ruhig),
    auffaellig.length > 0 && stabilitaet.offen && h('p', { class: 'meldung' }, stabilitaet.offen));
}

function ohneRegel({ ohneRegel: liste, ki }, akte) {
  const offen = akte.stand !== 'Abgeschlossen', bereit = offen && !ki.demo && ki.erlaubt && ki.schluesselVorhanden;
  const gezeigt = new Set(); // Dasselbe Ereignis kann als Warnung und als Fehler vorkommen, der Hinweis erscheint nur einmal
  const zeilen = liste.flatMap(o => {
    const name = `${o.quelle.toUpperCase()} ${o.id}`, erste = !gezeigt.has(name);
    gezeigt.add(name);
    const darunter = h('tr', { hidden: true }, h('td', { colspan: 7 }));
    const zeigeDarunter = inhalt => { darunter.hidden = !inhalt; darunter.firstChild.replaceChildren(...(inhalt ? [inhalt] : [])); };
    if (o.hinweis && erste) zeigeDarunter(hinweis(o.hinweis, akte, offen));
    const rechts = o.hinweis ? h('span', { class: 'leise klein' }, erste ? 'Hinweis geholt' : 'Hinweis siehe oben')
      : !bereit || !erste ? ''
      : o.urteil === 'Gesperrt' ? h('span', { class: 'leise klein' }, 'Name könnte den Kunden verraten')
      : knopf('KI-Hinweis holen', () => zeigeDarunter(uebertragung(o, akte, () => zeigeDarunter(null))));
    return [h('tr', null, h('td', null, o.quelle, musterzeile(o)), zahlfeld(o.id), h('td', null, o.stufe), zahlfeld(o.anzahl), zahlfeld(o.worker), h('td', null, uhrzeit(o.letzte) || '–'), h('td', { class: 'zahl' }, rechts)), darunter];
  });
  return h('section', { class: 'karte breit', 'aria-label': 'Ohne geprüfte Regel' }, h('h2', null, 'Ohne geprüfte Regel'),
    h('p', { class: 'leise klein' }, 'Warnungen und Fehler, zu denen keine Herstellerquelle geprüft ist. Sie zählen in keiner Übersicht mit.', musterhinweis(liste)),
    liste.length ? [offen && zustimmung(ki, akte), h('table', { class: 'meldung' },
      h('thead', null, h('tr', null, h('th', { scope: 'col' }, 'Quelle'), zahlkopf('ID'), h('th', { scope: 'col' }, 'Stufe'), zahlkopf('Anzahl'), zahlkopf('Worker'), h('th', { scope: 'col' }, 'Zuletzt'), h('td'))),
      h('tbody', null, zeilen))] : h('p', { class: 'meldung' }, 'Keine'));
}

/** Ob KI-Hinweise zu diesem Kunden möglich sind, und was dafür fehlt. */
function zustimmung(ki, akte) {
  if (ki.demo) return h('p', { class: 'meldung' }, 'Im Demo-Modus sind KI-Hinweise gesperrt. Der gezeigte Hinweis ist ein erfundenes Beispiel.');
  if (!ki.schluesselVorhanden) return h('p', { class: 'meldung' }, 'Für KI-Hinweise fehlt der Schlüssel. ', h('a', { href: `#/akte/${akte.id}/ki` }, 'Schlüssel eintragen'));
  return h('p', { class: 'meldung' }, ki.erlaubt ? 'Der Kunde hat KI-Hinweisen zugestimmt. ' : 'KI-Hinweise sind für diesen Kunden ausgeschaltet. ', h('a', { href: `#/akte/${akte.id}/ki` }, 'Im Reiter «KI» ändern'));
}

function uebertragung(o, akte, schliesse) {
  const ort = h('div', { role: 'status' }), geprueft = h('input', { type: 'checkbox', change: () => { senden.disabled = !geprueft.checked; } });
  const eigene = o.urteil === 'Bestaetigen';
  const senden = knopf('Übertragen', () => {
    const fertig = versuche(ort, async () => {
      await api(`akten/${akte.id}/ki-hinweise`, 'POST', { quelle: o.quelle, id: o.id, nameGeprueft: eigene && geprueft.checked });
      await zeige();
    }, senden);
    ort.replaceChildren(h('p', { class: 'meldung' }, 'Der KI-Dienst antwortet gleich. Das kann bis zu einer Minute dauern.'));
    return fertig;
  }, 'haupt');
  senden.disabled = eigene;
  return h('div', { class: 'rueckfrage', role: 'group', 'aria-label': 'Übertragung an den KI-Dienst' }, h('b', null, 'Das wird an den KI-Dienst übertragen'),
    h('pre', null, `Quelle: ${o.quelle}\nID: ${o.id}`),
    eigene && h('p', { class: 'meldung' }, 'Die App kennt diese Quelle nicht. Der Name könnte den Kunden verraten.'),
    eigene && h('label', { class: 'wahl' }, geprueft, 'Der Name verrät den Kunden nicht'),
    h('div', { class: 'reihe' }, senden, knopf('Abbrechen', schliesse)), ort);
}

function hinweis(k, akte, offen) {
  const pfad = `akten/${akte.id}/ki-hinweise/${k.id}`, ort = h('div');
  const tue = arbeit => e => versuche(ort, async () => { await arbeit(); await zeige(); }, e.currentTarget);
  return h('div', { class: 'vermutung' }, h('b', null, 'KI-Vermutung, nicht geprüft'),
    h('p', { class: 'meldung' }, h('b', null, 'Mögliche Ursache: '), k.ursache), h('p', null, h('b', null, 'Empfehlung: '), k.empfehlung),
    h('p', { class: 'leise klein' }, `${k.modell} · ${zeitpunkt(k.am)}`),
    offen && h('div', { class: 'reihe meldung' },
      k.uebernommen ? knopf('Für den Bericht vorgemerkt ✓', tue(() => api(pfad, 'PUT', { uebernommen: false })), 'haupt')
        : knopf('In den Bericht übernehmen', tue(() => api(pfad, 'PUT', { uebernommen: true }))),
      knopf('Verwerfen', tue(() => api(pfad, 'DELETE')))), ort);
}

/** Teil der Einstellungen */
function bereichSchwellen(s) {
  return h('section', { class: 'karte schmal', 'aria-label': 'Schwellen für Ereignisse' }, h('h2', null, 'Schwellen für Ereignisse'),
    h('p', { class: 'leise klein' }, 'Erfahrungswerte fleXunite. Bewertete Akten ändern sich erst mit «Neu bewerten».'),
    zahlenformular({ mindestensWorker: ['Gleiches Ereignis auf mindestens', s.mindestensWorker, 'Workern', 1000], mindestensAnzahl: ['oder insgesamt mindestens', s.mindestensAnzahl, 'Mal', 10000],
      mindestensTage: ['«Kein Ereignis» gilt ab', s.mindestensTage, 'gelesenen Tagen als erfüllt', 30] }, werte => api('einstellungen/schwellen', 'PUT', werte)));
}

/** Teil der Einstellungen */
function bereichKi(stand, demo) {
  const ort = h('div');
  const tue = arbeit => e => versuche(ort, async () => { await arbeit(); await zeige(); }, e.currentTarget);
  const schluessel = demo ? h('p', { class: 'meldung' }, 'Im Demo-Modus sind KI-Hinweise gesperrt.')
    : stand.schluesselVorhanden ? stand.schluesselAenderbar && h('div', { class: 'reihe meldung' }, knopf('Schlüssel entfernen', tue(() => api('ki/schluessel', 'DELETE'))))
    : schluesseleingabe(stand.schluesselAenderbar);
  return h('section', { class: 'karte schmal', 'aria-label': 'KI-Hinweise' },
    h('div', { class: 'reihe' }, h('h2', null, 'KI-Hinweise'), h('span', { class: 'dehnen' }), h('span', { class: 'leise' }, stand.schluesselVorhanden ? 'Schlüssel gespeichert' : 'Ausgeschaltet')),
    h('p', { class: 'meldung' }, 'Einmal eintragen, gilt für alle Kunden. Danach liegt alles zur KI im Reiter «KI» der Kundenakte. Übertragen wird nur auf Klick und nur mit bestätigter Zustimmung des Kunden.'),
    h('p', { class: 'leise klein' }, 'Dienst: Anthropic, Claude Opus 5.6 · rund 3 US-Cent pro Hinweis (eigene Schätzung)'), schluessel, ort);
}
