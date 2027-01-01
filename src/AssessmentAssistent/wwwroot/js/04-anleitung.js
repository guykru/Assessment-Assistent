'use strict';

// Die Anleitung in einem Befund: Schritte zum Abhaken, Befehle zum Kopieren. Die App führt nichts davon aus.

const PHASEN = [['Vorbereiten', 'Vorbereiten'], ['Ursache', 'Ursache finden'], ['Beheben', 'Beheben'], ['Pruefen', 'Prüfen']];
const BEFEHLSART = { Liest: 'liest nur', Aendert: 'ändert das System' };
const OHNE_RUECKWEG = 'keiner';

const WEGNAME = { Gruppenrichtlinie: 'Gruppenrichtlinie', Intune: 'Intune', Lokal: 'Image oder lokal' };

/** Vorgewählt wird nur, was für alle abweichenden Systeme gilt. Sonst ändert jemand am falschen Ort. */
function wegvorschlag(x) {
  const orte = x.herkunft?.orte ?? [], art = orte[0]?.art;
  if (orte.length > 1) return { grund: 'Nicht vorgewählt: Der Wert kommt nicht auf allen Systemen vom selben Ort. Für jeden Ort den passenden Weg gehen.' };
  if (art === 'Standard') return { grund: 'Nicht vorgewählt: Bisher ist nirgends etwas eingestellt. Den Weg nehmen, über den Sie diese Systeme sonst verwalten.' };
  const weg = { Richtlinie: 'Gruppenrichtlinie', Mdm: 'Intune', Lokal: 'Lokal' }[art];
  return weg ? { weg, grund: { Gruppenrichtlinie: 'Vorgewählt, weil der Wert am Ort für Richtlinien steht.', Intune: 'Vorgewählt, weil der Wert über Intune kommt.', Lokal: 'Vorgewählt, weil weder eine Richtlinie noch Intune den Wert setzt.' }[weg] }
    : { grund: 'Nicht vorgewählt: Woher der Wert kommt, ist nicht bekannt. Zuerst nachsehen, welche Richtlinie wirkt.' };
}

const fortschrittstext = f => ({ NichtBegonnen: 'nicht begonnen', KontrolleOffen: 'Kontrolle offen' })[f.stand] ?? `${f.erledigt} von ${f.gesamt} Schritten`;
/** Steht auch in Liste und Aufgabe. Ein Häkchen führt alle nach, ohne die Seite neu zu zeichnen. */
const fortschrittsfeld = x => x.kontrolle ? kontrollzeichen(x.kontrolle.stand) : x.fortschritt && h('span', { class: 'leise', 'data-fortschritt': x.regel.id }, fortschrittstext(x.fortschritt));

/** Anführungszeichen beenden in PowerShell den Text, auch die typografischen. Unsichtbare Zeichen täuschen beim Lesen. */
const HEIKEL = /['"‘’‚‛“”„]|\p{C}|\p{Zl}|\p{Zp}/u;
const MUSTERZEICHEN = /[*?[\]]/;

/** Setzt Werte ein, die aus fremden Systemen oder aus einem Eingabefeld stammen. Was nicht sicher ist, bleibt ein Platzhalter. */
function befehlstext(befehl, art, werte, namen = {}) {
  const fehlt = [];
  const text = befehl.replace(/\{([a-z]+)\}/g, (_, name) => {
    const wert = werte[name] ?? '';
    if (wert.trim() && wert.length <= 200 && !HEIKEL.test(wert) && !(art === 'Aendert' && MUSTERZEICHEN.test(wert))) return `'${wert}'`;
    if (!fehlt.some(f => f.name === name)) fehlt.push({ name, wert });
    return `<${namen[name] ?? name.charAt(0).toUpperCase() + name.slice(1)}>`;
  });
  return { text, fehlt };
}

/** Ist die Zwischenablage gesperrt, wird der Text markiert. Dann genügt die Tastatur. */
async function kopiere(text, feld, gedrueckt, meldung) {
  const alt = gedrueckt.dataset.text ??= gedrueckt.textContent;
  try {
    await navigator.clipboard.writeText(text);
    gedrueckt.textContent = 'Kopiert ✓';
    meldung.textContent = '';
    setTimeout(() => { gedrueckt.textContent = alt; }, 2000);
  } catch {
    getSelection().selectAllChildren(feld);
    meldung.textContent = 'Der Browser sperrt die Zwischenablage. Der Text ist markiert, bitte von Hand kopieren.';
  }
}

/** Klappt die Auswertung der App zu, solange jemand das wünscht. Sichtbar bleibt, wie oft es auftrat und was die App dazu sagt. */
function klappbar(auswertung) {
  const huelle = h('div'), marke = document.createComment(''), wer = new Set();
  return {
    zu(name) {
      wer.add(name);
      if (huelle.isConnected) return;
      const kopf = auswertung.querySelector('.ereignis > p.leise'), fund = auswertung.querySelector('.verdacht');
      kopf?.replaceWith(marke);
      auswertung.replaceWith(huelle);
      huelle.replaceChildren(kopf ?? '', h('details', { class: 'appsicht' }, h('summary', null, 'Auswertung der App', fund && `: ${fund.children[0].textContent}. ${fund.children[1].textContent}`), auswertung));
    },
    auf(name) {
      wer.delete(name);
      if (wer.size || !huelle.isConnected) return;
      if (marke.isConnected) marke.replaceWith(huelle.firstChild);
      huelle.replaceWith(auswertung);
    },
  };
}

/** Ändert etwas weiter oben, ohne dass das angegebene Element auf dem Bildschirm springt. */
function ohneSprung(element, tun) {
  const vorher = element.getBoundingClientRect().top;
  tun();
  for (const ort of [element.closest('.befund'), document.getElementById('inhalt'), document.scrollingElement]) {
    const weg = element.getBoundingClientRect().top - vorher;
    if (weg && ort) ort.scrollTop += weg;
  }
}

/** @param auswertung aus klappbar() */
function anleitungsansicht(akte, x, auswertung) {
  const kasten = h('section', { class: 'anleitung', 'aria-label': 'Anleitung' }, h('h3', null, 'Anleitung'), h('p', { class: 'leise' }, 'Wird geladen.'));
  const pfad = `akten/${akte.id}/anleitungen/${encodeURIComponent(x.regel.id)}`, offen = akte.stand !== 'Abgeschlossen';
  api(pfad).then(bild => {
    if (bild.fortschritt.erledigt) auswertung.zu('anleitung');
    kasten.replaceChildren(...zeichne(bild));
  }).catch(e => kasten.replaceChildren(h('h3', null, 'Anleitung'), fehlertext(e.message), h('p', null, x.massnahme)));
  return kasten;

  function zeichne({ anleitung, zuerst, werte, erledigt, fortschritt, wege }) {
    const balken = h('progress', { max: fortschritt.gesamt, value: fortschritt.erledigt, 'aria-label': 'Fortschritt' }), stand = h('p', { class: 'leise klein', role: 'status' });
    const nachfuehren = f => {
      x.fortschritt = f;
      balken.max = f.gesamt;
      balken.value = f.erledigt;
      stand.textContent = `${f.erledigt} von ${f.gesamt} Schritten erledigt${f.stand === 'KontrolleOffen' && !x.kontrolle ? '. Die Kontrolle ist noch offen.' : ''}`;
      for (const feld of document.querySelectorAll('[data-fortschritt]')) if (feld.dataset.fortschritt === x.regel.id) feld.textContent = fortschrittstext(f);
      vonVorne.hidden = !offen || !f.erledigt;
      if (offen && !x.kontrolle && (f.stand === 'KontrolleOffen') !== auftragsort.hasChildNodes()) auftragsort.replaceChildren(f.stand === 'KontrolleOffen' ? auftragskasten(akte).ort : '');
    };
    const rueckfrageort = h('div'), auftragsort = h('div');
    const vonVorne = knopf('Von vorne beginnen', () => rueckfrage(rueckfrageort, 'Von vorne beginnen?', 'Alle Häkchen dieser Anleitung verschwinden.', 'Häkchen löschen', async () => { await api(pfad, 'DELETE'); await zeige(); }));
    nachfuehren(fortschritt);

    // Eines nach dem anderen: So gilt am Schluss die Antwort auf den letzten Klick
    let reihe = Promise.resolve();
    const haken = new Set(Object.keys(erledigt)), behebend = new Set([...zuerst, ...anleitung.schritte.filter(s => s.phase === 'Beheben')].map(s => s.id));
    const abhaken = (id, meldung) => e => {
      const feld = e.currentTarget, ja = feld.checked, zeile = feld.closest('li');
      zeile.classList.toggle('erledigt', ja);
      if (ja) ohneSprung(feld, () => auswertung.zu('anleitung'));
      reihe = reihe.then(async () => {
        meldung.replaceChildren();
        try {
          nachfuehren(await api(`${pfad}/schritte/${id}`, 'PUT', { erledigt: ja, weg: ja ? gewaehlt.get(id) : undefined }));
          if (ja) haken.add(id); else haken.delete(id);
          if (x.kontrolle && behebend.has(id)) await zeige(); // Sie zählt ab dem letzten Schritt zum Beheben
        } catch (fehler) {
          feld.checked = haken.has(id);
          zeile.classList.toggle('erledigt', feld.checked);
          meldung.replaceChildren(fehlertext(fehler.message));
        }
      });
    };

    const springe = id => {
      const feld = kasten.querySelector(`#schritt-${CSS.escape(id)}`), zeile = feld.closest('li'), zu = zeile.querySelector('details.erledigtes');
      if (zu) zu.open = true;
      zeile.scrollIntoView({ block: 'start' });
      (feld.disabled ? zeile : feld).focus({ preventScroll: true });
    };

    function schritt(id, titel, ...inhalt) {
      const meldung = h('div'), fertig = haken.has(id), rest = inhalt.flat(Infinity).filter(Boolean);
      return h('li', { class: fertig && 'erledigt', tabindex: -1, 'aria-label': titel }, h('input', { type: 'checkbox', id: `schritt-${id}`, checked: fertig, disabled: !offen, change: abhaken(id, meldung) }),
        h('div', null, h('label', { for: `schritt-${id}` }, titel), meldung, rest.length > 0 && (fertig ? h('details', { class: 'erledigtes klein' }, h('summary', { class: 'leise' }, 'Einzelheiten'), rest) : rest)));
    }

    // Eine Angabe gilt für alle Befehle dieser Anleitung. Gespeichert wird sie nicht.
    const angaben = Object.fromEntries(Object.entries(werte).map(([name, liste]) => [name, liste[0] ?? '']));
    const namen = { system: x.fuerServer ? 'Server' : 'Worker', ...Object.fromEntries(anleitung.schritte.flatMap(s => s.eingaben).map(e => [e.name, e.text])) };
    const befehle = [];
    const setze = (name, wert, von) => {
      angaben[name] = wert;
      for (const feld of kasten.querySelectorAll('[data-angabe]')) if (feld !== von && feld.dataset.angabe === name) feld.value = wert;
      for (const neu of befehle) neu();
    };

    function befehl(s) {
      const text = h('code', { tabindex: 0, 'aria-label': 'Befehl' }), hinweis = h('div', { class: 'klein', role: 'status' }), daneben = h('div', { class: 'klein' });
      const kopieren = knopf('Kopieren', () => kopiere(text.textContent, text, kopieren, hinweis));
      kopieren.setAttribute('aria-label', `Befehl kopieren: ${s.titel}`);
      const neu = () => {
        const { text: t, fehlt } = befehlstext(s.befehl, s.art, angaben, namen), mitWert = fehlt.filter(f => f.wert);
        text.textContent = t;
        kopieren.disabled = fehlt.length > 0;
        hinweis.replaceChildren();
        daneben.replaceChildren(...mitWert.map(f => h('p', null, `${namen[f.name] ?? f.name.charAt(0).toUpperCase() + f.name.slice(1)}: `, h('code', null, f.wert))),
          ...(mitWert.length ? [h('p', { class: 'warnung' }, 'Zuerst den Platzhalter von Hand ersetzen.')] : fehlt.length ? [h('p', { class: 'leise' }, s.eingaben.length ? 'Zuerst das Feld ausfüllen.' : 'Zuerst den Platzhalter von Hand ersetzen.')] : []));
      };
      befehle.push(neu);
      neu();
      const auswahl = Object.entries(werte).filter(([name, liste]) => liste.length > 1 && s.befehl.includes(`{${name}}`)).map(([name, liste]) => h('label', { class: 'neben' }, namen[name] ?? name.charAt(0).toUpperCase() + name.slice(1),
        h('select', { 'data-angabe': name, change: e => setze(name, e.target.value, e.target) }, liste.map(w => h('option', { value: w, selected: w === angaben[name] }, w)))));
      const felder = s.eingaben.map(e => h('label', { class: 'angabe' }, e.text, h('input', { 'data-angabe': e.name, autocomplete: 'off', spellcheck: 'false', input: ev => setze(e.name, ev.target.value.trim(), ev.target) })));
      return [auswahl, felder, h('div', { class: 'befehlszeile' }, h('div', { class: 'befehlskasten' }, text), kopieren), h('p', { class: `klein ${s.art === 'Aendert' ? 'warnung' : 'leise'}` }, `Dieser Befehl ${BEFEHLSART[s.art]}.${s.befehl.startsWith('Get-WinEvent') ? ' Findet er nichts, meldet PowerShell das in Rot. Das ist kein Fehler.' : ''}`), daneben, hinweis];
    }

    // Je Schritt der Weg. Ein gespeicherter gilt auch für die nächsten Schritte, bis der Berater einen anderen nimmt. Gespeichert wird er mit dem Häkchen
    const gewaehlt = new Map(), vorschlag = wegvorschlag(x), wegwahlen = [];
    function wegwahl(s) {
      const gibt = name => s.wege.some(w => w.name === name), feld = h('div', { class: 'weg' }), grund = h('p', { class: 'leise klein' });
      const zeigeWeg = (name, warum) => {
        const weg = s.wege.find(w => w.name === name);
        if (weg) gewaehlt.set(s.id, name);
        for (const k of auswahl.children) k.setAttribute('aria-pressed', k.dataset.weg === name);
        grund.textContent = warum;
        const gpo = name === 'Gruppenrichtlinie' && x.herkunft?.gruppenrichtlinien?.length > 0;
        feld.replaceChildren(...(weg ? [gpo && h('p', null, richtlinienweg(x.herkunft)),
          weg.punkte.length > 0 && schrittliste(weg.punkte), weg.befehl && befehl({ ...s, befehl: weg.befehl, art: weg.art })].flat(Infinity).filter(Boolean) : []));
      };
      const auswahl = h('div', { class: 'umschalter', role: 'group', 'aria-label': `Weg: ${s.titel}` }, s.wege.map(w => h('button', { type: 'button', 'data-weg': w.name, 'aria-pressed': 'false', click: () => {
        for (const andere of wegwahlen) if (!haken.has(andere.id) || andere.id === s.id) andere.nimm(w.name);
      } }, WEGNAME[w.name])));
      const fehlt = vorschlag.weg && !gibt(vorschlag.weg);
      wegwahlen.push({ id: s.id, nimm: name => gibt(name) && zeigeWeg(name, '') });
      const frueher = wege[s.id] ?? Object.values(wege).find(gibt);
      if (frueher) zeigeWeg(frueher, '');
      else if (fehlt) zeigeWeg(null, `Der Wert kommt über ${WEGNAME[vorschlag.weg]}. Dafür nennt der Hersteller hier keinen Weg.`);
      else zeigeWeg(vorschlag.weg ?? null, vorschlag.grund);
      return [h('p', { class: 'leise' }, 'Wo ändern?'), auswahl, grund, feld];
    }

    const einzeln = s => schritt(s.id, s.titel, s.rueckweg === OHNE_RUECKWEG && h('p', { class: 'warnung' }, 'Lässt sich nicht rückgängig machen.'), s.risiko && h('p', null, h('span', { class: 'leise' }, 'Risiko: '), s.risiko),
      s.text && h('p', null, s.text), s.punkte.length > 0 && schrittliste(s.punkte), s.befehl && befehl(s), s.wege.length > 0 && wegwahl(s), s.erwartet && h('p', null, h('span', { class: 'leise' }, 'Erwartet: '), s.erwartet),
      s.folgen.length > 0 && h('ul', { class: 'folgen' }, s.folgen.map(f => h('li', null, h('b', null, f.wenn), ': ', f.weiter ? h('button', { type: 'button', class: 'sprung', click: () => springe(f.weiter) }, f.dann) : `${f.dann}.`))));
    const abschnitt = (titel, ...listen) => h('div', null, h('h4', null, titel), listen);
    const liste = zeilen => h('ul', { class: 'abhaken' }, zeilen);

    const gruppen = gruppiert(zuerst, s => s.gruppe ?? ''), rueckwege = anleitung.schritte.filter(s => s.rueckweg && s.rueckweg !== OHNE_RUECKWEG);
    return [h('h3', null, 'Anleitung'), anleitung.einleitung && h('p', { class: 'leise' }, anleitung.einleitung), balken, stand,
      zuerst.length > 0 && abschnitt('Bekannte Ursache', gruppen.map(([name, eigene]) => [name && h('p', { class: 'gruppe' }, h('b', null, name)), liste(eigene.map(s => schritt(s.id, s.text, s.regelId && h('p', null, befundlink(x, s.regelId)))))])),
      PHASEN.map(([phase, titel]) => { const eigene = anleitung.schritte.filter(s => s.phase === phase); return eigene.length > 0 && abschnitt(titel, liste(eigene.map(einzeln))); }),
      abschnitt('Kontrolle', [h('p', { class: 'absatz' }, h('b', null, 'Mit dem Sammler neu lesen und ZIP importieren')), h('p', null, 'Erst das neue Lesen zeigt, ob der Fehler weg ist. Das Ergebnis steht danach zuoberst in diesem Befund.'), auftragsort, offen && h('p', { class: 'absatz' }, verweis('ZIP importieren', `#/import?akte=${akte.id}`))]),
      rueckwege.length > 0 && h('details', null, h('summary', null, 'Rückgängig machen'), h('ul', { class: 'folgen' }, rueckwege.map(s => h('li', null, h('b', null, s.titel), ': ', s.rueckweg, s.wege.filter(w => w.rueckweg).map(w => ` ${WEGNAME[w.name]}: ${w.rueckweg}`))))),
      x.regel.ereignis && support(anleitung, zuerst, haken),
      h('p', { class: 'leise klein meldung' }, anleitung.quellen.length === 1 ? 'Quelle: ' : 'Quellen: ', anleitung.quellen.map((q, i) => [i > 0 && ', ', h('a', { href: q.adresse, target: '_blank', rel: 'noopener noreferrer' }, q.adresse), ` (Stand der Quelle: ${datum(q.stand)})`]), '. Reihenfolge: Erfahrungswert fleXunite.'),
      h('div', { class: 'reihe meldung' }, vonVorne), rueckfrageort].flat(Infinity).filter(Boolean);
  }

  function support(anleitung, zuerst, haken) {
    const text = h('pre', { hidden: true }), hinweis = h('div', { class: 'klein', role: 'status' });
    const los = knopf('Angaben kopieren', () => {
      text.textContent = angabentext(x, [...zuerst.map(s => ({ id: s.id, titel: s.text })), ...anleitung.schritte].filter(s => haken.has(s.id)).map(s => s.titel));
      text.hidden = false; // Wer es weitergibt, soll es zuerst sehen
      return kopiere(text.textContent, text, los, hinweis);
    });
    return h('div', null, h('h4', null, 'Hilft nichts davon?'), h('p', null, `Diese Angaben für den Support von ${anleitung.hersteller} kopieren: Ereignisse, Zeitpunkte, Versionen und was Sie geprüft haben.`),
      h('p', { class: 'warnung' }, 'Enthält Namen Ihrer Systeme. Vor dem Weitergeben prüfen.'), h('p', null, los), hinweis, text);
  }
}

/** Alles, wonach ein Hersteller zuerst fragt. Benutzer und Pfade liest der Sammler nicht. */
function angabentext(x, geprueft) {
  const vorkommen = (x.vorkommen ?? []).map(v => [`${v.system}: ${v.anzahl}-mal`, v.programm && `Programm ${v.programm}${v.programmVersion ? ` ${v.programmVersion}` : ''}`, v.modul && `Modul ${v.modul}${v.modulVersion ? ` ${v.modulVersion}` : ''}`, v.code && `Code ${v.code}`,
    v.zeitpunkte?.length > 0 && `Zeitpunkte ${v.zeitpunkte.map(uhrzeit).join('; ')}`].filter(Boolean).join(', '));
  return [x.titel, `Ereignisse: ${x.regel.ereignis.ereignisse.map(e => `ID ${e.id}, ${e.quelle}`).join('; ')}`, `Betroffen: ${x.betroffen} von ${anzahl(x.geprueft, 'geprüften System', 'geprüften Systemen')}`, ...vorkommen,
    ...(geprueft.length ? ['', 'Schon erledigt:', ...geprueft.map(t => `- ${t}`)] : [])].join('\n');
}
