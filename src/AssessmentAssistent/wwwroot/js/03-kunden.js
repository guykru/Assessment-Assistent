'use strict';

/** Adresse der Befundliste, die genau das zeigt, was eine Zahl zählt. */
const befundadresse = (id, filter) => `#/akte/${id}/befunde?${new URLSearchParams(filter)}`;

async function seiteKunden() {
  const [karten, regeln] = await Promise.all([api('uebersicht'), api('regeln')]);
  const kopf = h('div', { class: 'reihe' }, h('h1', null, 'Wo stehen die Kunden?'), h('span', { class: 'dehnen' }),
    verweis('+ Kunde', '#/kunde-neu'), verweis('ZIP importieren', '#/import', 'haupt'));
  const fehlen = regelhinweis(regeln.fehler);
  if (!karten.length)
    return h('div', null, kopf, fehlen, h('section', { class: 'karte schmal', 'aria-label': 'Erste Schritte' }, h('h2', null, 'Noch keine Kunden'),
      h('ol', { class: 'folge meldung' }, h('li', null, h('a', { href: '#/sammler' }, 'Sammler bereitstellen'), ': Der Kunde startet ihn und gibt Ihnen das ZIP.'),
        h('li', null, h('a', { href: '#/import' }, 'ZIP importieren'), ': Die App bewertet die Daten sofort.'), h('li', null, 'Befunde ansehen und den Bericht erstellen.')),
      h('p', { class: 'leise meldung' }, 'Zum Ausprobieren gibt es den ', h('a', { href: '#/einstellungen' }, 'Demo-Modus'), ' mit erfundenen Kunden.')));
  const alt = regeln.veraltet.length, keine = h('p', { class: 'leise meldung', hidden: true }, 'Kein Kunde mit diesem Namen.');
  const suche = karten.length >= SUCHE_AB && h('input', { type: 'search', placeholder: 'Kunde suchen', 'aria-label': 'Kunde suchen', input: () => {
    const wort = suche.value.trim().toLowerCase(), treffer = [...spalten.querySelectorAll('.kunde')].filter(k => !(k.hidden = !k.getAttribute('aria-label').toLowerCase().includes(wort)));
    keine.hidden = treffer.length > 0;
  } });
  if (suche) kopf.children[1].after(suche);
  const spalten = h('div', { class: 'spalten' }, Object.entries(STAND).map(([stand, text]) => {
      const eigene = karten.filter(k => k.akte.stand === stand);
      return h('section', { class: 'spalte', 'aria-label': text }, h('h2', null, text), eigene.length ? eigene.map(kundenkarte) : h('p', { class: 'leise' }, 'Keine'));
    }));
  return h('div', null, kopf, fehlen, keine, spalten,
    alt > 0 && h('div', { class: 'karte breit reihe' }, h('b', null, `${alt} ${alt === 1 ? 'Regel ist' : 'Regeln sind'} älter als ${anzahl(regeln.warnfristTage, 'Tag', 'Tage')}.`),
      h('span', { class: 'leise' }, 'Vor dem nächsten Bericht prüfen.'), h('span', { class: 'dehnen' }), verweis('Regeln ansehen', '#/regeln')));
}

const SUCHE_AB = 8;

function kundenkarte(karte) {
  const { akte, zahlen, naechster } = karte, [text, knopftext, ziel] = naechsterSchritt(karte);
  const zahl = (name, wert, filter) => h('a', { class: 'zeile', href: befundadresse(akte.id, filter) }, name, ' ', h('span', { class: 'wert' }, wert));
  return h('article', { class: `karte kunde${zahlen ? '' : ' leer'}`, 'aria-label': akte.name },
    h('h3', null, h('a', { href: `#/akte/${akte.id}` }, akte.name)),
    akte.datenVom && h('p', { class: 'leise klein' }, `Daten vom ${datum(akte.datenVom)}`),
    zahlen ? h('div', { class: 'zeilen' }, RANG.map(s => zahl(schwere(s), zahlen[SCHWERE[s]], { schwere: s })),
      zahl(h('span', { class: 'leise' }, 'nicht prüfbar'), zahlen.nichtPruefbar, { status: 'NichtPruefbar' }),
      zahlen.nichtGelesen > 0 && zahl(h('span', { class: 'leise' }, 'nicht gelesen'), zahlen.nichtGelesen, { status: 'NichtGelesen' }))
      : '',
    h('p', { class: 'naechster ' + (naechster === 'AkteOeffnen' ? 'leise' : '') }, text),
    verweis(knopftext, ziel, naechster === 'AkteOeffnen' ? '' : 'haupt'));
}

async function seiteNeuerKunde() {
  const name = h('input', { required: true, maxlength: 200, autocomplete: 'off' });
  const meldung = h('div'), anlegen = h('button', { class: 'knopf haupt' }, 'Anlegen');
  return h('div', null, h('h1', null, 'Neuer Kunde'), h('form', {
    class: 'karte schmal', novalidate: true,
    submit: e => {
      e.preventDefault();
      versuche(meldung, async () => gehe(`/akte/${(await api('akten', 'POST', { name: name.value })).id}`), anlegen);
    },
  }, h('label', null, 'Name des Kunden', name), h('div', { class: 'reihe meldung' }, anlegen, verweis('Abbrechen', '#/')), meldung));
}

async function seiteImport(frage) {
  const [alle, { demo }] = await Promise.all([api('akten'), api('zustand')]), akten = alle.filter(a => a.stand !== 'Abgeschlossen');
  const kunde = h('select', { 'aria-label': 'Kunde', change: zeigeName }, akten.length > 0 && h('option', { value: '', disabled: true }, 'Bitte wählen'),
    akten.map(a => h('option', { value: a.id }, a.name)), h('option', { value: 'neu' }, 'Neuer Kunde'));
  const zu = alle.find(a => a.stand === 'Abgeschlossen' && String(a.id) === frage.get('akte'));
  const gewuenscht = akten.find(a => String(a.id) === frage.get('akte'));
  // Nie von selbst einen Kunden wählen: Ein ZIP beim falschen Kunden vermischt zwei Umgebungen.
  kunde.value = gewuenscht ? gewuenscht.id : akten.length ? '' : 'neu';
  const name = h('input', { maxlength: 200, autocomplete: 'off' });
  const namensfeld = h('label', null, 'Name des Kunden', name);
  const datei = h('input', { type: 'file', accept: '.zip', multiple: true, change: () => { meldung.replaceChildren(); zeigeWahl(); } });
  const wahl = h('p', { class: 'leise klein', hidden: true }), meldung = h('div'), leer = h('div'), ergebnisse = h('div', { role: 'status' }), importieren = h('button', { class: 'knopf haupt' }, 'Importieren');

  function zeigeName() { namensfeld.hidden = kunde.value !== 'neu'; }
  zeigeName();
  function zeigeWahl() {
    const tage = [...datei.files].map(f => zipdatum(f.name)?.slice(0, 10)).filter(Boolean).sort();
    wahl.hidden = datei.files.length < 2;
    wahl.textContent = `${datei.files.length} ZIPs gewählt${tage.length === datei.files.length && tage[0] !== tage.at(-1) ? `, vom ${datum(tage[0])} bis ${datum(tage.at(-1))}` : ''}`;
  }

  async function starte() {
    ergebnisse.replaceChildren();
    if (!kunde.value) throw new Error('Bitte einen Kunden wählen.');
    if (!datei.files.length) throw new Error('Bitte ein ZIP wählen.');
    if ([...datei.files].some(f => f.name.toLowerCase().endsWith('.akte'))) throw new Error('Das ist eine Kundenakte, kein ZIP des Sammlers. Lesen Sie sie unten unter «Akte einer anderen Person einlesen» ein.');
    leer.replaceChildren();
    if (kunde.value === 'neu') {
      const neu = await api('akten', 'POST', { name: name.value });
      // Scheitert der Import, geht der nächste Versuch an denselben Kunden.
      kunde.prepend(h('option', { value: neu.id }, neu.name));
      kunde.value = neu.id;
      zeigeName();
      leer.replaceChildren(h('p', { class: 'leise meldung' }, `«${neu.name}» ist angelegt, aber noch leer.`));
      await zeichneRahmen();
    }
    if (datei.files.length > 1) { await sendeMehrere(kunde.value, [...datei.files]); return; }
    for (const f of datei.files) await sende(kunde.value, f, ergebnisse.appendChild(h('div', { class: 'karte meldung' })));
  }

  /** Mehrere Abende auf einmal: höchstens eine Frage zum Ersetzen und eine gemeinsame Meldung. Das neuste zuerst, dann ergänzen die übrigen nur noch. */
  async function sendeMehrere(akte, dateien) {
    const kasten = ergebnisse.appendChild(h('div', { class: 'karte meldung' })), abend = f => zipdatum(f.name) ?? '';
    dateien.sort((a, b) => abend(b).localeCompare(abend(a)) || b.name.localeCompare(a.name));
    const fertig = [], gescheitert = [], frage = (...inhalt) => new Promise(antwort => {
      const ort = h('div');
      kasten.replaceChildren(ort);
      rueckfrage(ort, ...inhalt.slice(0, 3), () => antwort(true), inhalt[3], 'Abbrechen', () => antwort(false));
    });
    let ersetzen = false;
    for (const [i, f] of dateien.entries()) {
      for (let trotzdem = false; ;) {
        kasten.replaceChildren(h('p', { class: 'leise' }, `ZIP ${i + 1} von ${dateien.length} wird gelesen …`));
        try { fertig.push({ f, e: await api(`akten/${akte}/import?ersetzen=${ersetzen}&trotzdem=${trotzdem}`, 'POST', f) }); break; }
        catch (fehler) {
          const { ersetzt, rueckfrage: nochmals } = fehler.antwort ?? {};
          if (nochmals && !trotzdem) {
            if (await frage('Trotzdem importieren?', `${f.name}: ${fehler.message}`, 'Trotzdem importieren', 'gefahr')) { trotzdem = true; continue; }
            gescheitert.push([f, 'Nicht importiert.']);
          } else if (ersetzt && !ersetzen) {
            // Was erst dieser Durchgang brachte, braucht keine Frage
            const eben = new Set(fertig.flatMap(x => x.e.systeme.map(s => s.toLowerCase())));
            if (ersetzt.every(s => eben.has(s.toLowerCase())) || await frage('Durch den neuen Stand ersetzen?', `Schon in der Akte: ${ersetzt.join(', ')}. Ersetzt wird nur, was älter ist. Die Ereignisse früherer Abende bleiben. Das gilt für alle gewählten ZIPs.`, 'Ersetzen', 'haupt')) { ersetzen = true; continue; }
            for (const rest of dateien.slice(i)) gescheitert.push([rest, 'Nicht importiert.']);
            await zeigeErgebnis(); return;
          } else gescheitert.push([f, fehler.message]);
          break;
        }
      }
    }
    await zeigeErgebnis();

    async function zeigeErgebnis() {
      const kontrollen = fertig.filter(x => x.e.bereiche !== null), abende = fertig.filter(x => x.e.bereiche === null), alle = liste => [...new Set(liste)].sort();
      const [stand, kontrolliert] = fertig.length ? await nachDemImport(akte, kontrollen.length > 0) : [null, ''], name = fertig[0]?.e.kunde;
      const stumm = alle(abende.flatMap(x => x.e.nichtErreichbar)), ergaenzt = abende.filter(x => x.e.ergaenzt.length).length, neuster = abende.map(x => abend(x.f)).sort().at(-1);
      const fehlend = fertig.at(-1)?.e.fehlendeModi ?? [];
      if (fertig.length) leer.replaceChildren();
      kasten.replaceChildren(h('h2', null, fertig.length ? `${anzahl(fertig.length, 'ZIP', 'ZIPs')} in «${name}» übernommen` : 'Nichts importiert'),
        fertig.length > 0 && h('p', { class: 'meldung' }, `Gelesen: ${aufzaehlung(alle(fertig.flatMap(x => x.e.systeme)))}.`) || '',
        ergaenzt > 0 && h('p', { class: 'meldung' }, 'Die Ereignisse zählen über alle Abende zusammen, doppelt gelesene nur einmal.') || '',
        ergaenzt > 0 && h('p', { class: 'meldung' }, `Alles andere gilt vom neusten Abend${neuster ? `, ${datum(neuster)}` : ''}.`) || '',
        kontrollen.length > 0 && h('p', { class: 'meldung' }, `${anzahl(kontrollen.length, 'Kontrolle', 'Kontrollen')} nach dem Beheben übernommen.`) || '',
        ...stumm.slice(0, 5).map(n => h('p', { class: 'warnung meldung' }, `${n} war an ${anzahl(abende.filter(x => x.e.nichtErreichbar.includes(n)).length, 'Abend', 'Abenden')} nicht lesbar. Der letzte gelesene Stand bleibt.`)),
        stumm.length > 5 && h('p', { class: 'warnung meldung' }, `Weitere nicht immer lesbar: ${aufzaehlung(stumm.slice(5))}.`) || '',
        fehlend.length > 0 && h('p', { class: 'leise' }, 'Noch nicht importiert: ' + fehlend.map(m => MODUS[m]).join(', ')) || '',
        neueApplikationen(alle(fertig.flatMap(x => x.e.neueApplikationen))) || '', kontrolliert,
        gescheitert.length > 0 && h('div', { class: 'meldung' }, h('b', null, `${anzahl(gescheitert.length, 'ZIP', 'ZIPs')} nicht importiert`), gescheitert.map(([f, grund]) => h('p', null, `${f.name}: ${grund}`))) || '',
        fertig.length > 0 && h('div', { class: 'reihe meldung' }, stand.offen !== null && (ergaenzt ? verweis('Verlauf ansehen', `#/akte/${akte}/ereignisse`, 'haupt') : verweis('Befunde ansehen', `#/akte/${akte}/befunde`, 'haupt')), verweis('Akte öffnen', `#/akte/${akte}`)) || '');
      if (fertig.length) { kasten.querySelector('a.knopf').focus(); await zeichneRahmen(); }
    }
  }

  async function sende(akte, f, kasten, ersetzen = false, trotzdem = false) {
    const kopf = h('b', null, f.name);
    kasten.replaceChildren(kopf, h('p', { class: 'leise' }, 'Wird gelesen …'));
    try {
      const e = await api(`akten/${akte}/import?ersetzen=${ersetzen}&trotzdem=${trotzdem}`, 'POST', f);
      leer.replaceChildren();
      const [stand, kontrolliert] = await nachDemImport(akte, e.bereiche !== null);
      // «Ersetzt» nennt manchmal auch Bereiche, die danach fehlen: «CTX-W001 (danach ohne fslogix)»
      const kontrolle = e.bereiche !== null, neue = kontrolle ? [] : e.systeme.filter(s => !e.ergaenzt.includes(s) && !e.nichtErreichbar.includes(s) && !e.ersetzt.some(alt => alt.split(' (')[0].toLowerCase() === s.toLowerCase()));
      kasten.replaceChildren(kopf,
        kontrolle && h('p', null, `In «${e.kunde}» ${anzahl(e.bereiche, 'Bereich', 'Bereiche')} von ${aufzaehlung(e.systeme)} neu gelesen. Alles andere bleibt.`) || '',
        e.nichtGelesen.length > 0 && h('p', { class: 'warnung' }, `Nicht gelesen, der alte Stand bleibt: ${aufzaehlung(e.nichtGelesen)}.`) || '',
        neue.length > 0 && h('p', null, `In «${e.kunde}» importiert: ${aufzaehlung(neue)}.`) || '',
        e.ersetzt.length > 0 && h('p', null, `In «${e.kunde}» ersetzt: ${aufzaehlung(e.ersetzt)}.`) || '',
        e.ergaenzt.length > 0 && h('p', null, `In «${e.kunde}» ergänzt: die Ereignisse von ${aufzaehlung(e.ergaenzt)}. Alles andere bleibt, es ist neuer als dieses ZIP.`) || '',
        e.nichtErreichbar.length > 0 && h('p', { class: 'warnung' }, `Diesmal nicht gelesen: ${aufzaehlung(e.nichtErreichbar)}. Der letzte gelesene Stand bleibt.`) || '',
        !kontrolle && e.fehlendeModi.length > 0 && h('p', { class: 'leise' }, 'Noch nicht importiert: ' + e.fehlendeModi.map(m => MODUS[m]).join(', ')) || '',
        neueApplikationen(e.neueApplikationen) || '', kontrolliert,
        h('div', { class: 'reihe meldung' }, stand.offen !== null && verweis('Befunde ansehen', `#/akte/${akte}/befunde`, 'haupt'), verweis('Akte öffnen', `#/akte/${akte}`)));
      if (ersetzen || trotzdem) kasten.querySelector('a.knopf').focus();
      await zeichneRahmen();
    } catch (fehler) {
      const doppelt = fehler.antwort?.ersetzt;
      const nicht = () => kasten.replaceChildren(kopf, h('p', { class: 'leise' }, 'Nicht importiert.'));
      if (fehler.antwort?.rueckfrage) {
        const ort = h('div');
        kasten.replaceChildren(kopf, ort);
        rueckfrage(ort, 'Trotzdem importieren?', fehler.message, 'Trotzdem importieren', () => sende(akte, f, kasten, ersetzen, true), 'gefahr', 'Abbrechen', nicht);
        return;
      }
      if (!doppelt) { kasten.replaceChildren(kopf, fehlertext(fehler.message)); return; }
      const frageOrt = h('div');
      kasten.replaceChildren(kopf, frageOrt);
      rueckfrage(frageOrt, 'Durch den neuen Stand ersetzen?', `Schon in der Akte: ${doppelt.join(', ')}. Die Ereignisse früherer Abende bleiben.`, 'Ersetzen', () => sende(akte, f, kasten, true, trotzdem), 'haupt', 'Abbrechen', nicht);
    }
  }

  return h('div', null, h('h1', null, 'ZIP importieren'), zu && h('p', { class: 'karte schmal' }, `«${zu.name}» ist abgeschlossen. Zum Importieren die Akte unter `, h('a', { href: `#/akte/${zu.id}/bericht` }, 'Bericht'), ' wieder öffnen.'), h('form', {
    class: 'karte schmal', novalidate: true, submit: e => { e.preventDefault(); versuche(meldung, starte, importieren); },
  }, h('label', null, 'Kunde', kunde), namensfeld, h('label', null, 'ZIP des Sammlers', datei), wahl, h('p', { class: 'leise klein' }, 'Mehrere Abende lassen sich zusammen wählen.'),
  h('div', { class: 'reihe meldung' }, importieren), meldung, leer), h('div', { class: 'schmal' }, ergebnisse), karteEinlesen(demo));
}

/** Der Sammler nennt Tag und Uhrzeit im Dateinamen: «…_2026-12-13_200000.zip» */
const zipdatum = name => name.match(/_(\d{4}-\d\d-\d\d(?:_\d{6})?)[^/]*\.zip$/i)?.[1];

/** Liest nach einem Import den neuen Stand. Eine Kontrolle zeigt gleich, was sie ergab.
 * @returns Kopf der Akte und der Teil der Meldung zu den Kontrollen */
async function nachDemImport(id, kontrolle) {
  const kopf = await api(`akten/${id}/kopf`);
  if (kopf.offen === null) return [kopf, ''];
  const { befunde } = await api(`akten/${id}/befunde`), fertig = kontrolle ? befunde.filter(x => x.kontrolle) : [], vorher = befunde.filter(x => x.gelesenVorHaekchen);
  const zeile = (x, ...inhalt) => h('li', { class: 'zeile' }, h('a', { href: befundadresse(id, { befund: x.regel.id }) }, x.titel), h('span', null, inhalt));
  return [kopf, h('div', null,
    fertig.length > 0 && [h('h3', null, 'Ergebnis der Kontrolle'), h('ul', { class: 'zeilen' }, fertig.map(x => zeile(x, kontrollzeichen(x.kontrolle.stand))))],
    vorher.length > 0 && [h('h3', null, 'Vor dem Beheben gelesen'), h('p', null, 'Diese Daten sind älter als die Häkchen in der Anleitung. Die App kann deshalb nicht sagen, ob die Änderung wirkt.'),
      h('ul', { class: 'zeilen' }, vorher.map(x => { const teil = warSchonBehoben(id, x, () => li.remove()), li = zeile(x, teil); return li; }))])];
}

/** Das Häkchen kam später als das Lesen, obwohl die Änderung schon gemacht war */
function warSchonBehoben(id, x, danach) {
  const ort = h('div');
  return h('div', null, knopf('Schon vor dem Lesen behoben', e => versuche(ort, async () => {
    await api(`akten/${id}/anleitungen/${encodeURIComponent(x.regel.id)}/vorher`, 'PUT');
    await danach();
  }, e.currentTarget)), ort);
}

async function seiteAkte(_, id) {
  const [kopf, { karte, bereiche, fazit, aufgaben }, b, wartend, vergleich] = await Promise.all(['kopf', 'uebersicht', 'befunde', 'kontrolle', 'vergleich'].map(teil => api(`akten/${id}/${teil}`)));
  const { akte } = kopf;
  if (!fazit) return h('div', null, aktenkopf(kopf, 'ueberblick'), ohneBewertung(kopf));
  return h('div', null, aktenkopf(kopf, 'ueberblick'), fazitkarte(fazit, kopf.offen, id, behobene(b).length, karte.zahlen), veraltethinweis(b, akte), vergleich.bild && vergleichszeile(vergleich, id), schrittkarte(karte, wartend, b), aufgabenvorschau(aufgaben, b, kopf.offen, id), bereichstabelle(bereiche, karte.zahlen, id), !vergleich.bild && vergleichszeile(vergleich, id));
}

/** Ein Satz und ein Knopf: was in dieser Akte als Nächstes zu tun ist, dazu was auf ein neues Lesen wartet */
function schrittkarte(karte, wartend, b) {
  const [text, knopftext, ziel] = naechsterSchritt(karte), { akte } = karte, zu = akte.stand === 'Abgeschlossen', warten = wartend.reduce((n, a) => n + a.befunde, 0);
  if (zu || b.veraltet) return '';
  return h('section', { class: 'karte breit schritt', 'aria-label': 'Nächster Schritt' },
    karte.naechster !== 'AkteOeffnen' && h('div', { class: 'reihe' }, h('p', { class: 'dehnen' }, h('span', { class: 'leise' }, 'Nächster Schritt: '), h('b', null, knopftext), h('br'), h('span', { class: 'leise klein' }, text)), verweis(knopftext, ziel, 'haupt')),
    warten > 0 && h('details', null, h('summary', null, `${anzahl(warten, 'Befund wartet', 'Befunde warten')} nach dem Beheben auf ein neues Lesen`), auftragskasten(akte).ort));
}

function fazitkarte({ satz, fehlt, dringend }, offen, id, behoben, zahlen) {
  return h('section', { class: `karte breit fazit ${dringend ? 'hoch' : offen ? 'mittel' : fehlt ? '' : 'ruhig'}`, 'aria-label': 'Fazit' }, h('p', { class: 'satz' }, satz),
    fehlt && h('p', null, fehlt, ' ', h('a', { href: befundadresse(id, { status: zahlen.nichtGelesen > 0 ? 'NichtGelesen' : 'NichtPruefbar' }) }, 'Was dafür nötig ist')),
    behoben > 0 && h('p', null, h('span', { class: 'gut' }, `✓ ${anzahl(behoben, 'Befund', 'Befunde')} behoben.`), ' ', h('a', { href: `#/akte/${id}/befunde` }, 'Ansehen')));
}

const AUFGABEN_VORNE = 3, WORUM_VORNE = 4;

/** Die ersten Aufgaben und was sie bewirken */
function aufgabenvorschau(aufgaben, b, offen, id) {
  if (!aufgaben.length) return '';
  const vorne = aufgaben.slice(0, AUFGABEN_VORNE), erledigt = vorne.reduce((n, a) => n + a.regelIds.length, 0), eine = vorne.length === 1;
  const wirkung = `Mit ${eine ? 'dieser Aufgabe' : `diesen ${vorne.length} Aufgaben`} ${erledigt === 1 ? 'ist' : 'sind'} ${erledigt} von ${anzahl(offen, 'Befund', 'Befunden')} erledigt.`;
  return h('section', { 'aria-label': 'Was zuerst tun' }, h('div', { class: 'reihe abschnittkopf' }, h('h2', null, 'Was zuerst tun'), h('span', { class: 'leise' }, wirkung)),
    h('ol', { class: 'karte aufgaben' }, vorne.map(a => {
      const eigene = befundeZu(a, b), worum = eigene.length > 1 ? [...eigene.slice(0, WORUM_VORNE).map(kurzname), eigene.length > WORUM_VORNE && `${eigene.length - WORUM_VORNE} weitere`].filter(Boolean).join(' · ') : eigene[0] && eigene[0].titel !== a.titel && eigene[0].titel;
      return h('li', null, h('a', { href: befundadresse(id, { aufgabe: a.id }) }, h('span', { class: 'worum' }, h('b', null, a.titel), worum && h('span', { class: 'leise klein' }, worum)),
        schwere(a.schwere), h('span', { class: 'umfang' }, anzahl(a.regelIds.length, 'Befund', 'Befunde'), h('span', { class: 'leise klein' }, aufwandtext(a)))));
    })), h('p', { class: 'klein meldung' }, aufgaben.length > vorne.length && [h('a', { href: `#/akte/${id}/befunde` }, `Alle ${aufgaben.length} Aufgaben ansehen`), ' · '], h('span', { class: 'leise' }, 'Reihenfolge und Aufwand: Erfahrungswert fleXunite')));
}

/** Was nicht gelesen ist, steht mit seinem Grund da statt mit Nullen. */
function bereichstabelle(bereiche, zahlen, id) {
  const LAGE = { NichtGelesen: 'noch nicht gelesen', NichtInstalliert: 'auf keinem Worker installiert' };
  const mitLuecke = bereiche.some(z => z.zahlen?.nichtGelesen > 0 && !LAGE[z.lage]);
  const spalten = [...RANG.map(s => [SCHWERE[s], { schwere: s }, SCHWERE[s]]), ['nichtPruefbar', { status: 'NichtPruefbar' }, 'nicht prüfbar'], ...(mitLuecke ? [['nichtGelesen', { status: 'NichtGelesen' }, 'nicht gelesen']] : []), ['erfuellt', { status: 'Erfuellt' }, 'erfüllt']];
  const { teilweise, ohneRegeln } = bereichsluecken(bereiche), name = z => BEREICH[z.bereich] ?? z.bereich;
  const felder = z => LAGE[z.lage] ? h('td', { colspan: spalten.length, class: 'lage' }, z.zahlen ? h('a', { href: befundadresse(id, { bereich: z.bereich, status: z.lage === 'NichtGelesen' ? 'NichtGelesen' : 'NichtPruefbar' }), 'aria-label': `${name(z)}: ${LAGE[z.lage]}` }, LAGE[z.lage]) : LAGE[z.lage])
    : spalten.map(([feld, filter, text]) => h('td', null, z.zahlen[feld] > 0 ? h('a', { class: filter.schwere && `feld ${feld}`, href: befundadresse(id, { bereich: z.bereich, ...filter }), 'aria-label': `${name(z)}, ${text}: ${z.zahlen[feld]}` }, z.zahlen[feld]) : h('span', { class: 'leise' }, '–')));
  return h('section', { 'aria-label': 'Bereiche' }, h('div', { class: 'reihe abschnittkopf' }, h('h2', null, 'Bereiche')), h('div', { class: 'karte' }, h('table', { class: 'bereiche' },
    h('thead', null, h('tr', null, h('th', { scope: 'col' }, 'Bereich'), ['Hoch', 'Mittel', 'Tief', 'Nicht prüfbar', ...(mitLuecke ? ['Nicht gelesen'] : []), 'Erfüllt'].map(t => h('th', { scope: 'col' }, t)))),
    h('tbody', null, bereiche.filter(z => z.zahlen || LAGE[z.lage]).sort((a, c) => !!LAGE[a.lage] - !!LAGE[c.lage]).map(z => h('tr', null, h('th', { scope: 'row' }, name(z)), felder(z))))),
  (teilweise || ohneRegeln || zahlen.akzeptiert > 0) && h('p', { class: 'leise klein meldung' }, teilweise && `${teilweise} `, ohneRegeln && `${ohneRegeln} `,
    zahlen.akzeptiert > 0 && ['Dazu ', h('a', { href: befundadresse(id, { status: 'Akzeptiert' }) }, `${zahlen.akzeptiert} bewusst akzeptiert`), '.'])));
}

const nichtGeladen = fehler => `${anzahl(fehler.length, 'Regel ist', 'Regeln sind')} nicht geladen und ${fehler.length === 1 ? 'fehlt' : 'fehlen'} in jeder Bewertung`;

/** Hinweis auf anderen Seiten, wenn Regeln fehlen. Sonst nichts. */
const regelhinweis = fehler => fehler.length > 0 && h('div', { class: 'karte breit reihe stoerung', role: 'alert' }, h('b', { class: 'fehler' }, nichtGeladen(fehler) + '.'),
  h('span', { class: 'dehnen' }), verweis('Regeln ansehen', '#/regeln'));

const quellverweis = adresse => h('a', { href: adresse, target: '_blank', rel: 'noopener noreferrer' }, adresse);

/** Zeile zum Aufklappen. Der Inhalt kommt als zweite Zeile darunter. */
function klappzeile(name, zellen, inhalt, spalten) {
  const mehr = h('tr', { class: 'mehr', hidden: true }, h('td'), h('td', { colspan: spalten - 1 }, inhalt));
  const auf = h('button', { type: 'button', class: 'klappe', 'aria-expanded': 'false', click: () => {
    mehr.hidden = !mehr.hidden;
    auf.setAttribute('aria-expanded', String(!mehr.hidden));
  } }, name);
  return [h('tr', null, h('td', null, auf), zellen.map(z => h('td', null, z))), mehr];
}

async function seiteRegeln(frage) {
  const r = await api('regeln');
  const alt = new Set(r.veraltet), tabelle = h('tbody'), leer = h('p', { class: 'leise meldung', hidden: true }, 'Keine Regel mit diesem Filter.');
  const stand = (id, tag) => h('span', { class: alt.has(id) && 'warnung' }, datum(tag));
  const kopf = (...texte) => h('thead', null, h('tr', null, texte.map(t => h('th', { scope: 'col' }, t))));
  const nach = bereich => r.regeln.filter(x => !bereich || x.bereich === bereich);
  let bereich = BEREICH[frage.get('bereich')] ? frage.get('bereich') : '';
  const merke = () => {
    const filter = Object.entries({ bereich, suche: suche.value.trim() }).filter(([, w]) => w);
    ersetzeAdresse('/regeln' + (filter.length ? `?${new URLSearchParams(filter)}` : ''));
  };

  const suche = h('input', { type: 'search', placeholder: 'Suchen', 'aria-label': 'Suchen in ID und Titel', value: frage.get('suche') ?? '', input: () => { filtere(); merke(); } });
  const knoepfe = Object.entries({ '': 'Alle', ...BEREICH }).filter(([b]) => !b || nach(b).length)
    .map(([b, text]) => [b, h('button', { type: 'button', class: 'knopf', click: () => { bereich = b; filtere(); merke(); } }, `${text} ${nach(b).length}`)]);

  function filtere() {
    const wort = suche.value.trim().toLowerCase();
    const treffer = nach(bereich).filter(x => `${x.id} ${x.titel}`.toLowerCase().includes(wort));
    tabelle.replaceChildren(...treffer.flatMap(regelzeile));
    leer.hidden = treffer.length > 0;
    for (const [b, k] of knoepfe) b === bereich ? k.setAttribute('aria-current', 'true') : k.removeAttribute('aria-current');
  }

  const regelzeile = x => klappzeile(x.id, [x.titel, schwere(x.schwere), stand(x.id, x.geprueftAm)], [
    h('p', { class: 'nurschmal leise klein' }, `Stand der Quelle: ${datum(x.geprueftAm)}`), h('p', null, x.begruendung), h('p', null, h('span', { class: 'leise' }, 'Massnahme: '), x.massnahme),
    h('p', null, h('span', { class: 'leise' }, 'Vorgabe: '), x.vorgabe, x.erfahrungswert && [', ', h('b', null, 'Erfahrungswert fleXunite')]),
    h('p', { class: 'klein' }, h('span', { class: 'leise' }, 'Quelle: '), quellverweis(x.quelle)),
    x.quelleStandard && h('p', { class: 'klein' }, h('span', { class: 'leise' }, 'Quelle zum Standardwert: '), quellverweis(x.quelleStandard))], 4);

  const ausnahme = a => h('tr', null, h('td', null, a.id), h('td', null, `${a.ereignis.quelle}, ID ${a.ereignis.id}`, a.code && ` · Code ${a.code}`), h('td', null, quellverweis(a.quelle)), h('td', null, stand(a.id, a.geprueftAm)));
  const liste = l => h('details', null, h('summary', null, `${l.name} (${anzahl(l.eintraege.length, 'Eintrag', 'Einträge')})`), h('table', null, kopf('Eintrag', 'Angabe', 'Quelle', 'Stand der Quelle'),
    h('tbody', null, l.eintraege.map(e => h('tr', null, h('td', null, e.text), h('td', null, e.wert), h('td', null, quellverweis(e.quelle)), h('td', null, datum(e.geprueftAm)))))));

  filtere();
  return h('div', { class: 'regelseite' }, h('h1', null, 'Regeln'),
    h('p', { class: 'leise' }, `Regelstand ${r.stand} · ${anzahl(r.anzahl, 'Regel', 'Regeln')} geladen · ${anzahl(r.ausnahmen.length, 'Ausnahme', 'Ausnahmen')}`),
    r.fehler.length > 0 && h('section', { class: 'karte breit stoerung', 'aria-label': 'Nicht geladen' }, h('h2', { class: 'fehler' }, nichtGeladen(r.fehler)),
      h('table', null, h('tbody', null, r.fehler.map(f => h('tr', null, h('td', null, f.datei), h('td', null, f.grund)))))),
    r.veraltet.length > 0 && h('section', { class: 'karte breit', 'aria-label': 'Stand der Quelle zu alt' }, h('h2', null, `Stand der Quelle älter als ${anzahl(r.warnfristTage, 'Tag', 'Tage')}`), h('p', null, r.veraltet.join(', '))),
    r.anzahl === 0 ? h('p', { class: 'karte breit' }, 'Es sind keine Regeln vorhanden. Ohne Regeln gibt es keine Befunde.') : [
      h('div', { class: 'reihe filter' }, h('div', { class: 'reihe filter', role: 'group', 'aria-label': 'Bereich' }, knoepfe.map(([, k]) => k)), h('span', { class: 'dehnen' }), suche),
      h('section', { class: 'karte', 'aria-label': 'Geladene Regeln' }, h('table', { class: 'regeln' }, kopf('Regel', 'Titel', 'Schwere', 'Stand der Quelle'), tabelle), leer)],
    h('section', { class: 'karte breit', 'aria-label': 'Listen' }, h('h2', null, 'Listen'), h('p', { class: 'leise klein' }, 'Angaben der Hersteller für «Umgebung», «Entra ID» und Ereignisse. Eine geänderte Liste gilt in einer Akte erst mit «Neu bewerten».'), r.listen.map(liste)),
    r.ausnahmen.length > 0 && h('section', { class: 'karte breit', 'aria-label': 'Ausnahmen' }, h('h2', null, 'Ausnahmen'), h('p', { class: 'leise klein' }, 'Ereignisse, die der Hersteller als harmlos beschreibt.'),
      h('table', null, kopf('Ausnahme', 'Ereignis', 'Quelle', 'Stand der Quelle'), h('tbody', null, r.ausnahmen.map(ausnahme)))));
}
