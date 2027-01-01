'use strict';

const DATEIART = { pdf: 'dem PDF', docx: 'der Word-Datei' };

async function seiteBericht(_, id) {
  const [kopf, b, { auswahl, vorschlag, befunde }, regeln, ...seiten] = await Promise.all([...['kopf', 'berichte', 'befunde'].map(teil => api(`akten/${id}/${teil}`)), api('regeln'),
    ...['umgebung', 'programme', 'betrieb'].map(teil => api(`akten/${id}/${teil}`).catch(() => null))]);
  const { akte, zahlen } = b, meldung = h('div'), offen = akte.stand !== 'Abgeschlossen';
  if (!zahlen) return h('div', null, aktenkopf(kopf, 'bericht'), ohneBewertung(kopf));

  const zeile = (text, wert, filter) => h(filter ? 'a' : 'div', { class: 'zeile', href: filter && befundadresse(id, filter) }, h('span', null, text), ' ', h('span', { class: filter && 'wert' }, wert));
  const schliesse = abgeschlossen => async () => { await api(`akten/${id}/abschluss`, 'PUT', { abgeschlossen }); await zeige(); melde(abgeschlossen ? 'Die Akte ist abgeschlossen.' : 'Die Akte ist wieder offen.'); };
  const alt = b.veraltet || [b.eineSeite, b.voll].some(t => t.letzter?.geaendert), ohne = !b.eineSeite.letzter && !b.voll.letzter;
  const abschliessen = e => alt || ohne ? rueckfrage(meldung, alt ? 'Mit veraltetem Stand abschliessen?' : 'Ohne Bericht abschliessen?', alt ? 'Seit dem letzten Bericht oder der letzten Bewertung hat sich etwas geändert.' : 'Zu dieser Akte ist noch kein Bericht erstellt.', 'Trotzdem abschliessen', schliesse(true), 'haupt')
    : versuche(meldung, schliesse(true), e.currentTarget);
  const fehlen = Math.max(0, b.nochZuWaehlen), sperre = fehlen > 0 ? `Zuerst noch ${anzahl(fehlen, 'Befund', 'Befunde')} für das Gespräch wählen.` : b.eineSeite.moeglich ? '' : b.eineSeite.grund;

  return h('div', null, aktenkopf(kopf, 'bericht'), regelhinweis(regeln.fehler), veraltethinweis(b, akte),
    gespraechskarte((auswahl.length ? auswahl : vorschlag).map(r => befunde.find(x => x.regel.id === r)).filter(Boolean), auswahl.length > 0, kopf, zahlen, offen), h('div', { class: 'spalten drei' },
    praesentationskarte(id, b.eineSeite),
    berichtskarte(id, 'eine-seite', 'Eine Seite', 'Die gewählten Befunde für das erste Gespräch.', b.eineSeite),
    berichtskarte(id, 'voll', 'Voller Bericht', 'Alle Befunde nach Bereich, mit Quellen und Lücken.', b.voll, [
      zeile('Offene Abweichungen', zahlen.hoch + zahlen.mittel + zahlen.tief, { status: 'Abweichend', ansicht: 'einzeln' }),
      zahlen.akzeptiert > 0 && zeile('Bewusst akzeptiert', zahlen.akzeptiert, { status: 'Akzeptiert' }),
      zeile('Nicht prüfbar, mit Grund', zahlen.nichtPruefbar, { status: 'NichtPruefbar' }),
      zahlen.nichtGelesen > 0 && zeile('Nicht gelesen', zahlen.nichtGelesen, { status: 'NichtGelesen' }),
      zeile('KI-Vermutungen, übernommen', b.ki)],
      [berichtsabschnitte(seiten, id), b.nenntLuecken && h('p', { class: 'warnung klein' }, 'Der Bericht nennt Systeme mit offenen Lücken. Bitte nur verschlüsselt weitergeben.')])),
  h('section', { class: 'karte breit', 'aria-label': 'Abschluss' }, h('div', { class: 'reihe' },
    h('div', { class: 'dehnen' }, h('h2', null, offen ? 'Akte abschliessen' : 'Akte ist abgeschlossen'),
      h('p', { class: 'leise' }, !offen ? 'Berichte bleiben möglich. Zum Ändern die Akte wieder öffnen.'
        : !sperre ? 'Danach lässt sich nichts mehr ändern. Berichte bleiben möglich, und die Akte lässt sich wieder öffnen.' : sperre)),
    offen ? h('button', { type: 'button', class: 'knopf', disabled: Boolean(sperre), click: abschliessen }, 'Akte abschliessen') : knopf('Wieder öffnen', e => versuche(meldung, schliesse(false), e.currentTarget))), meldung));
}

const ABSCHNITT = { supportende: 'Support-Ende', unterschiede: 'Unterschiede', zertifikate: 'Zertifikate', teamsEdge: 'Teams und Edge', ballast: 'Ballast', luecken: 'Sicherheitslücken', nichtGeprueft: 'Nicht geprüfte Programme', neuereVersion: 'Neuere Versionen', anmeldung: 'Anmeldedauer', fehlschlaege: 'Fehlgeschlagene Verbindungen', container: 'FSLogix-Container', auslastung: 'Auslastung' };

/** Welche Auswertungen im vollen Bericht stehen. Gewählt werden sie dort, wo sie stehen, das soll hier niemand suchen müssen. */
function berichtsabschnitte(seiten, id) {
  const alle = seiten.flatMap(s => Object.entries(s ?? {}).filter(([name, a]) => ABSCHNITT[name] && a?.inhalt)), dabei = alle.filter(([, a]) => a.imBericht);
  return alle.length > 0 && h('p', { class: 'leise klein meldung' }, dabei.length ? `Dazu ${aufzaehlung(dabei.map(([name]) => ABSCHNITT[name]), 12)}. ` : 'Ohne Auswertungen. ', h('a', { href: `#/akte/${id}/systeme` }, 'Unter «Systeme» wählen'));
}

const GEWAEHLT_HOECHSTENS = 3;

/** Die gewählten Befunde. Solange keiner gewählt ist, der Vorschlag. */
function gespraechskarte(gezeigt, gewaehlt, { akte, offen: offene }, zahlen, offen) {
  const ort = h('div'), fehlen = gewaehlt && offen ? Math.min(GEWAEHLT_HOECHSTENS, offene) - gezeigt.length : 0;
  const waehle = (regelIds, text) => e => versuche(ort, async () => { await api(`akten/${akte.id}/auswahl`, 'PUT', { regelIds }); await zeige(); melde(text); }, e.currentTarget), ids = gezeigt.map(x => x.regel.id);
  return h('section', { class: 'karte breit', 'aria-label': 'Befunde für das Gespräch' },
    h('div', { class: 'reihe' }, h('h2', null, 'Befunde für das Gespräch'), h('span', { class: 'leise dehnen' }, !gezeigt.length ? '' : gewaehlt ? 'stehen auf «Eine Seite» und in der Präsentation' : 'Vorschlag, noch nicht gewählt'),
      offen && gezeigt.length > 0 && [!gewaehlt && knopf('Vorschlag übernehmen', waehle(ids, 'Der Vorschlag ist übernommen.'), 'haupt'), verweis(gewaehlt ? 'Auswahl ändern' : 'Selbst wählen', befundadresse(akte.id, { ansicht: 'einzeln' }))]),
    gezeigt.length ? h('ol', { class: 'zeilen gespraech' }, gezeigt.map(x => h('li', { class: 'zeile' }, h('a', { href: befundadresse(akte.id, { befund: x.regel.id }) }, x.titel), schwere(x.regel.schwere),
      gewaehlt && offen && h('button', { type: 'button', class: 'knopf', 'aria-label': `«${x.titel}» entfernen`, click: waehle(ids.filter(i => i !== x.regel.id), 'Nicht mehr fürs Gespräch gewählt.') }, 'Entfernen')))) : h('p', { class: 'meldung' }, ohneBefund([zahlen])),
    fehlen > 0 && h('p', { class: 'warnung meldung' }, `${anzahl(fehlen, 'Befund', 'Befunde')} noch nicht ausgewählt`), ort);
}

function praesentationskarte(id, { moeglich, grund }) {
  const ort = h('div');
  const oeffne = () => {
    const fenster = window.open('', 'praesentation', 'popup,width=1440,height=900');
    // Ersetzen statt öffnen: Sonst führte «Zurück» in einem schon offenen Fenster zum vorherigen Kunden.
    // Der Zeitstempel lädt neu. Der Bestand schützt vor derselben Nummer in der Demo.
    fenster?.location.replace(new URL(`praesentation.html?${Date.now()}#${id}/${bestand}`, location.href));
    ort.replaceChildren(...(fenster ? [] : [fehlertext(`Der Browser hat das Fenster blockiert. Bitte erlauben Sie Pop-ups für ${location.hostname}.`)]));
    fenster?.focus();
  };
  return h('section', { class: 'karte bericht', 'aria-label': 'Präsentation' }, h('h2', null, 'Präsentation'), h('p', { class: 'leise' }, 'Für das Gespräch am Bildschirm, ohne Namen von Servern und Konten.'),
    h('p', { class: 'leise klein meldung' }, moeglich ? 'Öffnet ein eigenes Fenster. Esc beendet die Präsentation.' : grund), h('div', { class: 'reihe aktionen' }, h('button', { type: 'button', class: 'knopf haupt', disabled: !moeglich, click: oeffne }, 'Öffnen')), ort);
}

function berichtskarte(id, art, titel, text, { moeglich, grund, letzter }, zeilen, hinweis) {
  const ort = h('div');
  const stand = !moeglich ? grund : !letzter ? 'Noch nicht erstellt'
    : letzter.geaendert ? h('b', { class: 'warnung' }, `Seit ${DATEIART[letzter.format]} vom ${tag(letzter.am)} hat sich etwas geändert.`)
    : `Zuletzt erstellt am ${tag(letzter.am)} als ${letzter.format === 'pdf' ? 'PDF' : 'Word'}`;
  const laden = (format, name, wie) => h('button', {
    type: 'button', id: `${art}-${format}`, class: 'knopf ' + wie, disabled: !moeglich,
    click: e => versuche(ort, async () => {
      await ladeDatei(`akten/${id}/berichte/${art}/${format}`);
      await zeige();
      document.getElementById(`${art}-${format}`)?.focus();
      melde(`«${titel}» liegt bei den Downloads.`);
    }, e.currentTarget),
  }, name);
  return h('section', { class: 'karte bericht', 'aria-label': titel }, h('h2', null, titel), h('p', { class: 'leise' }, text), zeilen && h('div', { class: 'zeilen' }, zeilen),
    h('p', { class: 'leise klein meldung' }, stand), hinweis || '',
    h('div', { class: 'reihe aktionen' }, laden('pdf', 'Als PDF', 'haupt'), laden('docx', 'Als Word', '')), ort);
}

/** Holt die Datei aus der App und legt sie bei den Downloads ab. Ein gewöhnlicher Link brächte den Zugang nicht mit, siehe Zugang.cs. */
async function ladeDatei(pfad, inhalt, methode = 'POST') {
  const antwort = await anfrage(pfad, methode, inhalt);
  const name = /filename\*=UTF-8''([^;]+)/i.exec(antwort.headers.get('Content-Disposition') ?? '');
  const adresse = URL.createObjectURL(await antwort.blob());
  h('a', { href: adresse, download: name ? decodeURIComponent(name[1]) : 'Datei' }).click();
  setTimeout(() => URL.revokeObjectURL(adresse), 60000);
}

const ladeknopf = (pfad, name, wie, ort) => h('button', { type: 'button', class: `knopf ${wie}`.trim(), click: e => versuche(ort, () => ladeDatei(pfad, undefined, 'GET'), e.currentTarget) }, name);
