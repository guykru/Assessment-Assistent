'use strict';

// KI-Analyse zu einem Befund aus Ereignissen. Vor jeder Übertragung steht eine Vorschau mit dem genauen Inhalt.

const KI_SPEICHERT = 'Anthropic speichert Anfragen und Antworten 30 Tage in den USA, bei Verdacht auf Missbrauch bis zu 2 Jahre. Gerechnet wird weltweit. Für das Training braucht es eine ausdrückliche Erlaubnis.';
const KI_WARTEN = 'Die KI antwortet gleich. Das kann ein paar Minuten dauern. Sie können inzwischen weiterarbeiten.';
const KI_NACHSEHEN = 3000;
const KI_ERFAHRUNG = 'Die Zeitspannen in Minuten sind Erfahrungswerte fleXunite, ebenso die Grenze von mindestens zwei Treffern.';

/** An die KI geht nur «Erfahrungswert». Wessen Wert das ist, steht hier. */
const erfahrungswerte = angaben => angaben.some(a => /höchstens \d+ Minuten/i.test(a.text)) && h('p', { class: 'leise klein meldung' }, KI_ERFAHRUNG);

/** @param auswertung Was die App selbst zeigt. Gibt es eine Analyse, klappt es zu. */
function kiAnalyse(akte, befund, auswertung) {
  const kasten = h('div'), offen = akte.stand !== 'Abgeschlossen', pfad = `akten/${akte.id}/ki-analysen`;
  const stand = () => api(`${pfad}/${encodeURIComponent(befund.regel.id)}`);
  /** @param fokus Wohin der Fokus geht, wenn das Gedrückte beim Neuzeichnen verschwindet. */
  const lade = async (fokus, meldung) => { zeichne(await stand(), meldung); if (fokus) kasten.querySelector(fokus)?.focus(); };
  const huelle = h('div'), marke = document.createComment('');

  /** Zugeklappt bleibt sichtbar, wie oft es auftrat und was die App selbst dazu sagt. */
  function klappeZu() {
    if (huelle.isConnected) return;
    const kopf = auswertung.querySelector('.ereignis > p.leise'), fund = auswertung.querySelector('.verdacht');
    kopf?.replaceWith(marke);
    auswertung.replaceWith(huelle);
    huelle.replaceChildren(kopf ?? '', h('details', { class: 'appsicht' }, h('summary', null, 'Auswertung der App', fund && `: ${fund.children[0].textContent}. ${fund.children[1].textContent}`), auswertung));
  }

  function klappeAuf() {
    if (!huelle.isConnected) return;
    if (marke.isConnected) marke.replaceWith(huelle.firstChild);
    huelle.replaceWith(auswertung);
  }

  /** Eine Anfrage aus einem anderen Fenster oder von vor dem Neuladen. */
  function warte(vorher) {
    setTimeout(async () => {
      if (!kasten.isConnected) return;
      let neu;
      try { neu = await stand(); } catch { warte(vorher); return; }
      if (neu.laeuft) warte(vorher);
      else zeichne(neu, umfang(neu) === vorher && 'Die letzte Anfrage brachte keine verwendbare Antwort.');
    }, KI_NACHSEHEN);
  }
  const umfang = s => `${s.analyse?.id} ${s.analyse?.fragen.length}`;

  function zeichne(stand, meldung) {
    const { analyse } = stand;
    if (!analyse && (!stand.moeglich || !offen)) { kasten.replaceChildren(); return; }
    if (analyse) klappeZu(); else klappeAuf();
    const ort = h('div', null, meldung && fehlertext(meldung)), darf = offen && !stand.laeuft && stand.erlaubt && stand.schluesselVorhanden && !stand.demo;
    const bereite = () => versuche(ort, async () => { ort.replaceChildren(await sendung([])); ort.querySelector('.rueckfrage').focus(); }, null);
    const inhalt = analyse ? ergebnis(stand, darf, ort, bereite) : [h('h3', null, 'KI-Analyse'), !stand.laeuft && einstieg(stand, bereite), ort];
    kasten.replaceChildren(h('section', { class: 'ki', 'aria-label': 'KI-Analyse', tabindex: -1 }, inhalt, stand.laeuft && h('p', { class: 'meldung', role: 'status' }, 'Die KI antwortet noch auf eine frühere Anfrage. Die Antwort erscheint hier von selbst.')));
    if (stand.laeuft) warte(umfang(stand));
  }

  function einstieg(stand, bereite) {
    if (stand.demo) return h('p', { class: 'leise' }, 'Im Demo-Modus ist die KI-Analyse gesperrt.');
    if (!stand.schluesselVorhanden) return h('p', null, 'Für die KI-Analyse fehlt der Schlüssel des KI-Dienstes. ', h('a', { href: '#/einstellungen' }, 'Schlüssel eintragen'));
    if (!stand.erlaubt) return h('p', null, 'Dieser Kunde hat der KI-Analyse noch nicht zugestimmt. ', h('a', { href: `#/akte/${akte.id}/verwalten` }, 'Zustimmung bestätigen'));
    return [h('p', null, 'Claude Opus 5.6 sucht nach möglichen Ursachen in den Angaben zu diesem Befund und in dem, was zur gleichen Zeit geschah.'),
      h('div', { class: 'reihe meldung' }, knopf('KI-Analyse vorbereiten', bereite, 'haupt'), h('span', { class: 'leise' }, 'Sie sehen zuerst, was übertragen wird.'))];
  }

  /** Die Vorschau einer Analyse. Jede Freigabe eines Namens holt sie neu und nimmt das Häkchen weg. */
  async function sendung(freigegeben, meldung) {
    const v = await api(pfad + '/vorschau', 'POST', { regelId: befund.regel.id, freigegeben });
    const { analyse } = await stand();
    const block = h('div'), ort = h('div', { role: 'status' }, meldung && fehlertext(meldung));
    const neu = async (frei, text) => block.replaceChildren(await sendung(frei, text));
    const schalte = name => e => {
      senden.disabled = true;
      versuche(ort, async () => {
        await neu(e.target.checked ? [...freigegeben, name] : freigegeben.filter(n => n !== name));
        [...block.querySelectorAll('input[data-name]')].find(f => f.dataset.name === name)?.focus();
      });
    };
    const senden = absenden('Die Angaben verraten den Kunden nicht', ort, () => api(pfad, 'POST', { regelId: befund.regel.id, freigegeben, pruefsumme: v.pruefsumme, ersetzt: analyse?.id ?? null }), async text => { await neu(freigegeben, text); block.querySelector('.rueckfrage').focus(); }, '.ki');
    block.append(h('div', { class: 'rueckfrage', role: 'group', tabindex: -1, 'aria-label': 'Übertragung an die KI' },
      v.namen.length > 0 && [h('h4', null, '1. Namen prüfen'), h('p', null, 'Diese Namen ersetzt die App. Die echten Namen bleiben auf diesem Gerät.'),
        h('table', { class: 'namen' }, h('thead', null, h('tr', null, ['Name', 'Wird übertragen als', 'Echten Namen übertragen'].map(t => h('th', { scope: 'col' }, t)))),
          h('tbody', null, namenszeilen(v.namen, schalte)))],
      h('h4', null, `${v.namen.length ? '2. ' : ''}Das wird an Claude von Anthropic übertragen`),
      h('ol', { class: 'angaben', 'aria-label': 'Angaben' }, v.angaben.map(a => h('li', { value: a.nr }, markiert(a.text, v.namen)))), erfahrungswerte(v.angaben),
      h('details', null, h('summary', null, 'Den ganzen Text ansehen'), h('pre', null, v.text)),
      h('p', { class: 'leise klein meldung' }, 'Nie dabei: Namen von Kunde, Benutzern, Servern und Domäne, Pfade und Texte aus Meldungen.'),
      senden, ort));
    return block;
  }

  /** Häkchen, «Übertragen» und «Abbrechen». Hat sich etwas geändert, kommt die neue Vorschau statt der Übertragung. */
  function absenden(satz, ort, tun, neueVorschau, fokus) {
    const geprueft = h('input', { type: 'checkbox', change: () => { senden.disabled = !geprueft.checked; } });
    const senden = knopf('Übertragen', async () => {
      // Während die KI antwortet, soll nichts dazwischenkommen, auch keine zweite Anfrage
      const gesperrt = [...kasten.querySelectorAll('input, textarea, button:not(.beleg)')].filter(f => !f.disabled);
      for (const f of gesperrt) f.disabled = true;
      ort.replaceChildren(h('p', { class: 'meldung' }, KI_WARTEN));
      ort.tabIndex = -1;
      ort.focus();
      try { await tun(); await lade(fokus); }
      catch (e) {
        for (const f of gesperrt) f.disabled = false;
        if (/neue Vorschau/.test(e.message)) await versuche(ort, () => neueVorschau(e.message));
        else ort.replaceChildren(fehlertext(e.message));
      }
    }, 'haupt');
    senden.disabled = true;
    return h('div', null, h('label', { class: 'wahl' }, geprueft, satz), h('div', { class: 'reihe meldung' }, senden, knopf('Abbrechen', e => { e.currentTarget.closest('.rueckfrage').remove(); kasten.firstChild.focus(); })));
  }

  function ergebnis(stand, darf, ort, bereite) {
    const a = stand.analyse, eigener = `${pfad}/${a.id}`, meldung = h('div'), texte = new Map(a.angaben.map(x => [x.nr, x.text]));
    const tue = arbeit => e => versuche(meldung, async () => { await arbeit(); await lade('.ki'); }, e.currentTarget);
    const neu = () => rueckfrage(ort, 'Neu analysieren?', 'Die neue Analyse ersetzt diese, samt Nachfragen. Zuerst sehen Sie wieder, was übertragen wird.', 'Neue Vorschau zeigen', bereite, 'haupt');
    const loeschen = () => rueckfrage(ort, 'Analyse löschen?', 'Die Analyse und ihre Nachfragen werden gelöscht. Was übertragen wurde, bleibt unter «Verwalten» sichtbar.', 'Löschen', async () => { await api(eigener, 'DELETE'); await lade('.ki'); });
    return [h('div', { class: 'reihe' }, h('h3', null, 'KI-Analyse'), h('span', { class: 'marke' }, 'KI-Vermutung, nicht geprüft'), h('span', { class: 'leise klein' }, `${a.modell} · ${zeitpunkt(a.am)}`)),
      a.veraltet && h('p', { class: 'meldung warnung' }, `Beruht auf Daten vom ${datum(a.datenVom)}. Seither kamen andere Daten dazu.`),
      a.uebernommen && !stand.moeglich && h('p', { class: 'meldung warnung' }, 'Der Befund weicht nicht mehr ab. Die Analyse kommt deshalb nicht in den Bericht.'),
      a.analyse.zusammenfassung && h('p', { class: 'meldung' }, h('b', null, a.analyse.zusammenfassung)),
      h('details', null, h('summary', null, 'Übertragene Angaben ansehen'), h('ol', { class: 'angaben' }, a.angaben.map(x => h('li', { value: x.nr }, x.text))), erfahrungswerte(a.angaben)),
      !a.analyse.ursachen.length && h('p', { class: 'meldung' }, 'Die KI nennt keine Ursache, die sich mit den Angaben belegen lässt.'),
      h('ol', { class: 'vermutungen' }, a.analyse.ursachen.map((u, i) => h('li', null, h('h4', null, h('span', { 'aria-hidden': 'true' }, `${i + 1}. `), h('span', null, u.titel)),
        begruendungen('Dafür', u.dafuer, texte), begruendungen('Dagegen', u.dagegen, texte),
        h('div', { class: 'beweis' }, h('span', { class: 'leise' }, 'Prüfen'), h('div', null, h('p', null, h('b', null, u.pruefen)), h('p', { class: 'leise' }, u.bedeutung)))))),
      a.analyse.fehlt.length > 0 && h('div', { class: 'meldung' }, h('b', null, 'Was der KI fehlt:'), h('ul', { class: 'folge' }, a.analyse.fehlt.map(f => h('li', null, f)))),
      a.fragen.map((f, i) => h('div', { class: i === a.fragen.length - 1 ? 'vermutung letzte' : 'vermutung', tabindex: -1 }, h('p', null, h('b', null, 'Ihre Frage: '), f.frage), h('p', { class: 'meldung' }, f.antwort), beleg(f.angaben, texte), h('p', { class: 'leise klein' }, `KI-Vermutung, nicht geprüft · ${f.modell} · ${zeitpunkt(f.am)}`))),
      darf && nachfrage(a, eigener, stand),
      offen && !stand.laeuft && h('div', { class: 'reihe aktionen' },
        a.uebernommen ? knopf('Für den Bericht vorgemerkt ✓', tue(() => api(eigener, 'PUT', { uebernommen: false })), 'haupt') : knopf('In den Bericht übernehmen', tue(() => api(eigener, 'PUT', { uebernommen: true }))),
        darf && stand.moeglich && knopf('Neu analysieren', neu), knopf('Analyse löschen', loeschen)), meldung, ort];
  }

  const begruendungen = (wort, liste, texte) => liste.length > 0 && h('div', { class: 'beweis' }, h('span', { class: 'leise' }, wort), h('ul', null, liste.map(b => h('li', null, b.text, ' ', beleg(b.angaben, texte)))));

  /** «Angabe 3 und 4»: Ein Klick zeigt, worauf sich die KI stützt. */
  function beleg(nummern, texte) {
    if (!nummern.length) return h('span', { class: 'warnung klein' }, 'ohne Beleg in den Angaben');
    const liste = h('ol', { class: 'angaben', hidden: true }, nummern.map(n => h('li', { value: n }, texte.get(n))));
    const link = h('button', { type: 'button', class: 'beleg', 'aria-expanded': 'false', click: () => { liste.hidden = !liste.hidden; link.setAttribute('aria-expanded', String(!liste.hidden)); } }, `Angabe ${aufzaehlung(nummern.map(String), 99)}`);
    return [link, liste];
  }

  function nachfrage(a, eigener, stand) {
    if (a.fragen.length >= stand.hoechstensFragen) return h('p', { class: 'leise meldung' }, `Mehr als ${stand.hoechstensFragen} Nachfragen sind zu einer Analyse nicht möglich.`);
    const ort = h('div'), vorbereiten = h('button', { class: 'knopf haupt' }, 'Frage vorbereiten');
    let lauf = 0; // Eine Vorschau zu einem Text, der so nicht mehr im Feld steht, darf nicht erscheinen
    const feld = h('textarea', { rows: 3, maxlength: stand.laengsteFrage, placeholder: 'Zum Beispiel: Was, wenn die Abstürze trotzdem weitergehen?', input: () => { lauf++; ort.replaceChildren(); } });
    const vorschau = async text => {
      const meiner = ++lauf, frage = feld.value, v = await api(eigener + '/fragen/vorschau', 'POST', { text: frage });
      if (meiner !== lauf) return;
      const status = h('div', { role: 'status' }, text && fehlertext(text));
      ort.replaceChildren(h('div', { class: 'rueckfrage', role: 'group', tabindex: -1, 'aria-label': 'Übertragung an die KI' }, h('h4', null, 'Das wird zusätzlich übertragen'), h('p', { class: 'frage' }, v.text),
        h('details', null, h('summary', null, 'Dazu die bisherigen Angaben, Antworten und Fragen dieser Analyse'), h('pre', null, v.uebertragen)),
        h('p', { class: 'meldung' }, 'Namen, die nicht in der Akte stehen, erkennt die App nicht sicher. Bitte lesen Sie die Frage vor dem Senden durch.'),
        absenden('Die Frage verrät den Kunden nicht', status, () => api(eigener + '/fragen', 'POST', { text: frage, pruefsumme: v.pruefsumme }), vorschau, '.letzte'), status));
      ort.firstChild.focus();
    };
    return h('form', { class: 'nachfrage', novalidate: true, submit: e => { e.preventDefault(); versuche(ort, () => vorschau(), vorbereiten); } }, h('label', null, 'Nachfragen', feld), h('div', { class: 'reihe meldung' }, vorbereiten), ort);
  }

  versuche(kasten, lade);
  return kasten;
}

/** Warum ein Name ersetzt wird. Viele Worker oder Server stehen zusammen in einer Zeile. */
function namenszeilen(namen, schalte) {
  const zeile = (name, als, grund, wahl) => h('tr', null, h('td', null, name, h('div', { class: 'leise klein' }, grund)), h('td', null, als), h('td', null, wahl));
  const nie = () => h('span', { class: 'leise' }, 'nicht möglich'), ersatz = n => h('span', { class: 'ersatz' }, n.ersatzname);
  const systeme = ['Worker', 'Server'].flatMap(art => {
    const alle = namen.filter(n => n.art === art), grund = 'Namen von Servern gehen nie mit.';
    if (alle.length <= 2) return alle.map(n => zeile(n.name, ersatz(n), grund, nie()));
    return zeile([`${alle.length} ${art}`, h('details', null, h('summary', null, 'Einzeln ansehen'), h('ul', { class: 'folge' }, alle.map(n => h('li', null, `${n.name}: `, ersatz(n)))))],
      h('span', { class: 'ersatz' }, `${art} 1 bis ${alle.length}`), grund, nie());
  });
  return [...namen.filter(n => !['Worker', 'Server'].includes(n.art)).map(n => zeile(n.name, n.freigegeben ? n.name : ersatz(n),
    n.freigebbar ? 'Unbekanntes Programm. Der Name könnte den Kunden verraten.' : n.art === 'Richtlinie' ? 'Namen von Richtlinien gehen nie mit.' : 'Enthält den Namen des Kunden oder eines Systems.',
    n.freigebbar ? h('label', { class: 'wahl' }, h('input', { type: 'checkbox', checked: n.freigegeben, 'data-name': n.name, change: schalte(n.name) }), 'erlauben') : nie())), ...systeme];
}

/** Hebt die Ersatznamen hervor. Der längste zuerst, sonst träfe «Modul A» in «Modul AB». */
function markiert(text, namen) {
  const ersatz = namen.filter(n => !n.freigegeben).map(n => n.ersatzname).sort((a, b) => b.length - a.length);
  if (!ersatz.length) return text;
  return text.split(new RegExp(`(${ersatz.map(e => e.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('|')})(?![\\p{L}\\d])`, 'u')).map((t, i) => i % 2 ? h('span', { class: 'ersatz' }, t) : t);
}

// ---------- Teil von «Verwalten» ----------

/** Zwei Zustimmungen, die nichts miteinander zu tun haben */
function karteKi(akte, demo) {
  const ort = h('div'), offen = akte.stand !== 'Abgeschlossen';
  const zeile = (name, was, erlaubt, am, weg) => {
    const setze = erteilt => async () => { await api(`akten/${akte.id}/${weg}`, 'PUT', { erteilt }); await zeige(); };
    const frage = () => rueckfrage(ort, `Hat ${akte.name} der Funktion «${name}» zugestimmt?`, `Auf Klick gehen an Anthropic: ${was} ${KI_SPEICHERT}`, 'Zustimmung liegt vor', setze(true), 'haupt');
    return h('li', { class: 'reihe' }, h('div', { class: 'dehnen' }, h('b', null, name), h('p', { class: 'leise klein' }, was)), erlaubt ? h('span', { class: 'gut' }, am ? `Zustimmung erteilt am ${zeitpunkt(am)}` : 'Zustimmung erteilt') : h('span', null, 'Zustimmung fehlt'),
      !demo && (erlaubt ? knopf('Widerrufen', e => versuche(ort, setze(false), e.currentTarget)) : offen && knopf('Zustimmung bestätigen', frage)));
  };
  return verwaltungskarte('KI für diesen Kunden', 'Beides ist ausgeschaltet, bis der Kunde zustimmt. Die Zustimmung zu KI-Hinweisen gilt nicht für die KI-Analyse.', null, [
    h('ul', { class: 'zeilen' },
      zeile('KI-Hinweis', 'Quelle und ID eines Ereignisses.', akte.kiErlaubt, akte.kiErlaubtAm, 'ki-zustimmung'),
      zeile('KI-Analyse', 'Anzahl, Zeitpunkte und Versionen zu einem Befund, dazu Programme, Module und Codes. Namen von Servern und unbekannten Programmen sind ersetzt, einzelne Programmnamen kann der Berater freigeben. Nachfragen des Beraters gehen als freier Text mit, ohne die Namen aus der Akte.', akte.kiAnalyseErlaubt, akte.kiAnalyseErlaubtAm, 'ki-analyse-zustimmung')),
    h('p', { class: 'leise klein meldung' }, KI_SPEICHERT), demo && imDemoGesperrt(), ort]);
}

const KI_FUNKTION = { Hinweis: 'KI-Hinweis', Analyse: 'KI-Analyse', Nachfrage: 'Nachfrage' };
const KI_ERGEBNIS = { beantwortet: '', gescheitert: 'Keine verwendbare Antwort', offen: 'Ausgang offen oder unbekannt' };

/** Alles, was zu diesem Kunden hinausging, wörtlich */
function karteKiUebertragungen(liste) {
  // Das Thema steht im Übertragenen selbst: Quelle und ID eines Hinweises, der Titel des Befunds einer Analyse
  const thema = u => u.funktion === 'Hinweis' ? /Quelle: (.*)\s+ID: (\d+)/.exec(u.inhalt ?? '')?.slice(1).join(' ') : /1\. Befund: (.*?)\. Ereignis/.exec(u.inhalt ?? '')?.[1];
  const zeile = u => h('li', null, h('b', null, [KI_FUNKTION[u.funktion], thema(u)].filter(Boolean).join(': ')), h('p', { class: 'leise klein' }, `${zeitpunkt(u.am)} · ${KI_ERGEBNIS[u.ergebnis] || u.modell}`),
    u.inhalt === null ? h('p', { class: 'leise klein' }, 'Der Inhalt wurde mit dem Import entfernt.') : h('details', null, h('summary', null, 'Inhalt ansehen'), h('pre', null, u.inhalt)));
  return verwaltungskarte('An die KI übertragen', 'Jede Übertragung zu diesem Kunden, mit dem genauen Inhalt.', null, liste.length ? h('ul', { class: 'zeilen' }, liste.map(zeile)) : h('p', { class: 'meldung' }, 'Bisher nichts.'));
}
