'use strict';

// Die Reiter «Systeme» und «Verwalten» einer Akte

async function seiteSysteme(_, id) {
  const [kopf, systeme, { stabilitaet }, umgebung, betrieb, programme, verbindungen] = await Promise.all([...['kopf', 'systeme', 'uebersicht'].map(teil => api(`akten/${id}/${teil}`)),
    ...['umgebung', 'betrieb', 'programme', 'verbindungen'].map(teil => (teil === 'programme' ? Promise.all([teil, 'applikationen'].map(t => api(`akten/${id}/${t}`))) : api(`akten/${id}/${teil}`)).catch(() => null))]);
  const bewertet = kopf.offen !== null;
  const fehlt = (name, ziel, text) => h('section', { class: 'karte breit', 'aria-label': name }, h('h2', null, h('a', { href: `#/akte/${id}/${ziel}` }, name)), h('p', { class: 'leise meldung' }, text));
  const teil = (name, ziel, daten, da, karte, text) => daten === null ? ausgefallen(name) : da(daten) ? karte(daten, id) : fehlt(name, ziel, text);
  return h('div', null, aktenkopf(kopf, 'systeme'), systemtabelle(systeme, id, bewertet), verbindungen === null ? ausgefallen('Verbindungen der Worker') : verbindungskarte(verbindungen, id), h('div', { class: 'spalten zwei' },
    teil('Programme', 'programme', programme, ([p]) => p.luecken, programmkarte, bewertet ? 'Dafür die Akte neu bewerten.' : 'Noch nicht bewertet.'),
    bewertet ? ereigniskarte(stabilitaet, id) : fehlt('Ereignisse', 'ereignisse', 'Noch nicht bewertet.'),
    teil('Umgebung', 'umgebung', umgebung, u => u.worker > 0, umgebungskarte, 'Dafür fehlt ein gelesener Worker.'),
    teil('Betrieb', 'betrieb', betrieb, b => b.vorhanden, betriebskarte, 'Dafür fehlt ein gelesener Verwaltungsserver.')));
}

function systemtabelle(systeme, id, bewertet) {
  const zeile = s => [[bewertet && !s.grund && s.rolle !== 'Verwaltungsserver' ? h('a', { href: befundadresse(id, { system: s.name }), title: `Offene Befunde auf ${s.name}` }, h('b', null, s.name)) : h('b', null, s.name), s.grund && h('div', { class: 'klein' }, h('span', { class: 'warnung' }, 'nicht gelesen'), ' ', h('span', { class: 'leise' }, s.grund))], s.rolle, s.betriebssystem || '–', datum(s.datenVom),
    s.dringend > 0 ? h('a', { href: befundadresse(id, { system: s.name, schwere: 'Hoch' }), 'aria-label': `${anzahl(s.dringend, 'dringender Befund', 'dringende Befunde')} auf ${s.name}` }, s.dringend) : s.dringend ?? '–'];
  return h('section', { class: 'karte breit', 'aria-label': 'Systeme' }, systeme.length ? tabelle(['System', 'Rolle', 'Betriebssystem', 'Daten vom', 'Dringende Befunde'], systeme.map(zeile)) : h('p', { class: 'leise' }, 'Noch keine Daten.'),
    bewertet && h('p', { class: 'leise klein meldung' }, 'Dringend: Schwere «hoch», nicht bewusst akzeptiert. Befunde zu Active Directory und Entra ID gehören zu keinem einzelnen System.'));
}

function ereigniskarte(s, id) {
  const kasten = (...inhalt) => h('section', { class: 'karte breit', 'aria-label': 'Ereignisse' }, h('h2', null, h('a', { href: `#/akte/${id}/ereignisse` }, 'Ereignisse')), inhalt);
  if (!s) return kasten(h('p', { class: 'leise meldung' }, 'Von den Workern sind keine Ereignisse gelesen.'));
  return kasten(h('p', { class: 'leise klein meldung' }, `${s.worker} Worker · ${anzahl(s.tageGewaehlt, 'Tag', 'Tage')} gewählt${s.verlauf ? `, ${s.verlauf.text}` : ''}`),
    kuerzer(s) && h('p', { class: 'leise klein' }, kuerzer(s)),
    s.oben.length ? h('div', { class: 'zeilen' }, s.oben.map(o => h('a', { class: 'zeile', href: befundadresse(id, { befund: o.regelId }) },
      h('span', null, h('b', null, o.text), h('span', { class: 'leise klein' }, `${o.worker} Worker${o.modul ? ` · auffällig in Verbindung mit ${o.modul}` : ''}`)), ' ', h('span', { class: 'wert gross' }, o.anzahl))))
      : h('p', { class: 'meldung' }, s.ruhig),
    s.nichtPruefbar > 0 && h('p', { class: 'klein' }, h('a', { href: befundadresse(id, { bereich: 'ereignis', status: 'NichtPruefbar' }) }, `${anzahl(s.nichtPruefbar, 'Regel', 'Regeln')} zu Workern nicht prüfbar`)),
    h('p', { class: 'leise klein meldung' }, `${schwellentext(s.schwellen)}, Erfahrungswert fleXunite`));
}

async function seiteVerwalten(_, id) {
  const [kopf, b, importe, { demo }, sammler] = await Promise.all([...['kopf', 'befunde', 'importe'].map(teil => api(`akten/${id}/${teil}`)), api('zustand'), api('sammler')]);
  const { akte } = kopf, offen = akte.stand !== 'Abgeschlossen', bewertet = kopf.offen !== null, neu = h('div'), loeschen = h('div');
  const neuBewerten = e => versuche(neu, async () => { await api(`akten/${id}/bewerten`, 'POST'); await zeige(); melde('Neu bewertet.'); }, e.currentTarget);
  const frage = () => rueckfrage(loeschen, `${akte.name} löschen?`, 'Alle Daten, Befunde und Texte dieses Kunden werden endgültig gelöscht.', 'Endgültig löschen',
    async () => { await api(`akten/${id}`, 'DELETE'); gehe('/'); melde(`«${akte.name}» ist gelöscht.`); });
  const stand = `Bewertet mit Regelstand ${b.regelstand}${b.listeVom ? ` und der Sicherheitsliste vom ${tag(b.listeVom)}` : ''}.`;
  return h('div', null, aktenkopf(kopf, 'verwalten'),
    !offen && h('p', { class: 'karte breit' }, 'Die Akte ist abgeschlossen. Zum Ändern unter ', h('a', { href: `#/akte/${id}/bericht` }, 'Bericht'), ' wieder öffnen.'),
    karteName(akte, offen), importierteDaten(importe, akte, offen, sammler.version),
    bewertet && verwaltungskarte('Neu bewerten', offen ? `Wendet die neusten Regeln und Listen auf die importierten Daten an. ${stand}` : stand, offen && knopf('Neu bewerten', neuBewerten), neu),
    verwaltungskarte('KI für diesen Kunden', KI_ZWECK.map(([feld, name]) => `${name}: ${akte[feld] ? 'Zustimmung erteilt' : 'Zustimmung fehlt'}`).join(' · '), verweis('Zum Reiter «KI»', `#/akte/${id}/ki`)),
    karteWeitergeben(akte, demo),
    verwaltungskarte('Kunde löschen', 'Löscht alle Daten, Befunde und Texte dieses Kunden endgültig.', knopf('Kunde löschen', frage), loeschen));
}

function karteName(akte, offen) {
  const ort = h('div'), feld = h('input', { value: akte.name, maxlength: 200, autocomplete: 'off', input: () => ort.replaceChildren() }), speichern = h('button', { class: 'knopf haupt' }, 'Umbenennen');
  return offen && h('section', { class: 'karte breit', 'aria-label': 'Name des Kunden' }, h('h2', null, 'Name des Kunden'),
    h('form', { class: 'reihe meldung bewahren', novalidate: true, submit: e => {
      e.preventDefault();
      versuche(ort, async () => {
        if (feld.value.trim() === akte.name) throw new Error('Der Name ist unverändert.');
        await api(`akten/${akte.id}`, 'PUT', { name: feld.value }); feld.defaultValue = feld.value; await zeige(); melde('Umbenannt. Schon erstellte Berichte tragen noch den alten Namen.'); }, speichern);
    } }, h('label', { class: 'name' }, h('span', { class: 'nurvorlesen' }, 'Name des Kunden'), feld), speichern, h('div', { class: 'verlassen' })), ort);
}

const verwaltungskarte = (titel, text, tun, darunter) => h('section', { class: 'karte breit', 'aria-label': titel }, h('div', { class: 'reihe' }, h('div', { class: 'dehnen' }, h('h2', null, titel), h('p', { class: 'leise' }, text)), tun), darunter);

/** Version eines Imports. Ob die App einen neueren Sammler mitliefert, steht einmal über der Tabelle. */
const sammlerzelle = version => [version || '–'];
const aelterAls = (version, neuste) => version && version.localeCompare(neuste, 'de-CH', { numeric: true }) < 0;

function importierteDaten(importe, akte, offen, neuste) {
  // Hat ein neuerer Import ein System ersetzt, zählen vom alten nur noch die Ereignisse
  const eigene = i => i.nurEreignisse || i.kontrolle ? i.systeme : i.systeme.filter(s => !s.nurEreignisse), frueher = i => i.nurEreignisse || i.kontrolle ? [] : [...new Set(i.systeme.filter(s => s.nurEreignisse).map(s => s.name))];
  const gruppen = i => ['Worker', 'Server', 'Verwaltungsserver'].map(rolle => [rolle, eigene(i).filter(s => s.rolle === rolle)]).filter(([, s]) => s.length);
  const menge = i => i.kontrolle ? 'Kontrolle nach dem Beheben' : i.nurEreignisse ? 'Nur Ereignisse, früherer Abend' : i.modus === 'EntraId' ? 'Entra ID' : gruppen(i).map(([rolle, s]) => `${s.length} ${rolle}`).join(', ');
  const imDativ = i => gruppen(i).map(([rolle, s]) => `${s.length} ${rolle}${s.length > 1 ? 'n' : ''}`).join(', ');
  const ohneAntwort = i => i.modus === 'Verwaltungsserver' ? i.systeme.filter(s => s.grund && s.rolle !== 'Verwaltungsserver') : [];
  return h('section', { class: 'karte breit', 'aria-label': 'Importierte Daten' }, h('div', { class: 'reihe' }, h('h2', { class: 'dehnen' }, 'Importierte Daten'), offen && verweis('ZIP importieren', `#/import?akte=${akte.id}`, 'haupt')),
    importe.some(i => aelterAls(i.sammler, neuste)) && h('p', { class: 'klein meldung' }, h('span', { class: 'warnung' }, `Sammler ${neuste} ist verfügbar.`), ' Er liest mehr als die hier verwendeten Versionen. ', h('a', { href: '#/sammler' }, 'Sammler bereitstellen')),
    !importe.length ? h('p', { class: 'leise meldung' }, 'Noch keine Daten.') : h('table', { class: 'meldung stapel' },
    h('thead', null, h('tr', null, ['Systeme', 'Sammler', 'Daten vom', 'Importiert am'].map(t => h('th', { scope: 'col' }, t)), offen && h('td'))),
    h('tbody', null, importe.map(i => {
      const ort = h('td', { colspan: 5 }), darunter = h('tr', { hidden: true }, ort);
      const entfernen = () => {
        const rest = importe.length > 1, namen = [...new Set(eigene(i).map(s => s.name))], eines = namen.length === 1;
        darunter.hidden = false;
        rueckfrage(ort, i.nurEreignisse ? `Ereignisse vom ${datum(i.beginn)} aus «${akte.name}» entfernen?` : i.kontrolle ? `Kontrolle vom ${datum(i.beginn)} aus «${akte.name}» entfernen?` : i.modus === 'EntraId' ? `Import aus Entra ID von «${akte.name}» entfernen?` : `Import mit ${imDativ(i)} aus «${akte.name}» entfernen?`,
          i.nurEreignisse ? 'Dieser Abend zählt danach nicht mehr mit. Alle übrigen Angaben bleiben. Die App bewertet den Rest neu.' : i.kontrolle ? `Was sie auf ${i.modus === 'EntraId' ? 'Entra ID' : aufzaehlung(namen)} neu gelesen hat, verschwindet, ebenso frühere Bewertungen. Danach gilt wieder, was vorher gelesen war. Die übrigen Angaben bleiben, auch Ihre eigenen Texte.` : `${aufzaehlung(namen)} ${eines ? 'wird' : 'werden'} mit allen Daten und früheren Bewertungen endgültig gelöscht. Ihre eigenen Texte bleiben. ${frueher(i).length ? `Auch die Ereignisse dieses Abends von ${aufzaehlung(frueher(i))} zählen nicht mehr mit. ` : ''}`
          + (i.kontrolle ? '' : rest ? 'Die App bewertet den Rest neu.' + (importe.some(x => x !== i && x.systeme.some(s => s.nurEreignisse && namen.includes(s.name))) ? ' Die Ereignisse früherer Abende bleiben und zählen wieder mit, sobald Sie dieselben Systeme neu importieren.' : '') : 'Danach hat der Kunde keine Daten mehr und steht wieder auf «Import offen».'),
          'Endgültig entfernen', async () => { await api(`akten/${akte.id}/importe/${i.id}`, 'DELETE'); await zeige(); melde('Der Import ist entfernt.'); });
      };
      return [h('tr', null, h('td', { 'data-spalte': 'Systeme' }, h('div', null, h('b', null, menge(i)), h('p', { class: 'leise klein' }, i.modus === 'EntraId' ? '' : gruppen(i).map(([, s]) => aufzaehlung(namensreihen(s.map(x => x.name)))).join(' · ')),
        frueher(i).length > 0 && h('p', { class: 'leise klein' }, `Dazu nur Ereignisse: ${aufzaehlung(namensreihen(frueher(i)))}`),
        ohneAntwort(i).slice(0, 5).map(s => h('p', { class: 'klein' }, h('span', { class: 'warnung' }, `${s.name} nicht gelesen`), ' ', h('span', { class: 'leise' }, s.grund))),
        ohneAntwort(i).length > 5 && h('p', { class: 'klein warnung' }, `${ohneAntwort(i).length - 5} weitere nicht gelesen`))),
        h('td', { 'data-spalte': 'Sammler' }, h('div', null, sammlerzelle(i.sammler))),
        h('td', { 'data-spalte': 'Daten vom' }, h('div', null, datum(i.beginn))), h('td', { 'data-spalte': 'Importiert am' }, h('div', null, tag(i.importiert))), offen && h('td', { class: 'zahl' }, h('button', { type: 'button', class: 'knopf', 'aria-label': `Import entfernen: ${menge(i)} vom ${datum(i.beginn)}`, click: entfernen }, 'Import entfernen'))), darunter];
    }))));
}
