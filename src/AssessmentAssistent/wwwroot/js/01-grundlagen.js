'use strict';

/** Baut ein Element. Text kommt nur als Textknoten hinein, nie als HTML: Namen und Werte stammen aus fremden Systemen. */
function h(name, angaben, ...kinder) {
  const el = document.createElement(name);
  for (const [k, wert] of Object.entries(angaben ?? {})) {
    if (wert === null || wert === undefined || wert === false) continue;
    if (typeof wert === 'function') el.addEventListener(k, wert);
    else el.setAttribute(k, wert === true ? '' : wert);
  }
  el.append(...kinder.flat(Infinity).filter(k => k !== null && k !== undefined && k !== false));
  return el;
}

/** Aus welchem Datenbestand diese Seite stammt. Steht fest, bis sie neu geladen wird, siehe Bestandswache.cs. */
let bestand = null;

/** Fragt die App. Bei einer Ablehnung trägt der Fehler die Meldung und die Antwort. */
async function anfrage(pfad, methode = 'GET', inhalt) {
  const roh = inhalt instanceof Blob || inhalt instanceof FormData;
  let antwort;
  try {
    antwort = await fetch('/api/' + pfad, {
      method: methode,
      headers: { 'X-Seite': localStorage.getItem('seite') ?? '', ...(bestand && { 'X-Bestand': bestand }), ...(inhalt !== undefined && !roh && { 'Content-Type': 'application/json' }) },
      body: inhalt === undefined || roh ? inhalt : JSON.stringify(inhalt),
    });
  } catch {
    throw new Error('Die App antwortet nicht. Läuft sie noch?');
  }
  if (antwort.ok) return antwort;
  const daten = await antwort.json().catch(() => null);
  if ((daten?.veraltet || daten?.zugang) && methode === 'GET') {
    // Noch nichts ist verloren: Die Seite zeigt gleich den neuen Bestand oder den Weg zum Anmelden.
    location.reload();
    return new Promise(() => {});
  }
  throw Object.assign(new Error(daten?.fehler ?? 'Das hat nicht geklappt.'), { antwort: daten });
}

const api = async (pfad, methode, inhalt) => (await anfrage(pfad, methode, inhalt)).json().catch(() => null);

const STAND = { ImportOffen: 'Import offen', InBewertung: 'In Bewertung', BerichtBereit: 'Bereit für Bericht', Abgeschlossen: 'Abgeschlossen' };
const STATUS = { Abweichend: 'Abweichend', Erfuellt: 'Erfüllt', NichtPruefbar: 'Nicht prüfbar', NichtAnwendbar: 'Nicht anwendbar' };
/** Was eine Liste von Befunden zählt. Jeder Befund gehört zu genau einem. «Abweichend» heisst hier: offen. */
const ERGEBNIS = { Abweichend: 'Offen', Akzeptiert: 'Akzeptiert', Erfuellt: 'Erfüllt', NichtPruefbar: 'Nicht prüfbar', NichtGelesen: 'Nicht gelesen', NichtAnwendbar: 'Nicht anwendbar' };
const ergebnis = x => x.status === 'Abweichend' && x.akzeptiert ? 'Akzeptiert' : x.nichtGelesen ? 'NichtGelesen' : x.status;
const SCHWERE = { Hoch: 'hoch', Mittel: 'mittel', Tief: 'tief' };
const RANG = Object.keys(SCHWERE);
const BEREICH = { defender: 'Defender', fslogix: 'FSLogix', version: 'Versionen', zustand: 'Zustand', verbindung: 'Verbindungen', absicherung: 'Absicherung', citrix: 'Citrix', programm: 'Programme', ereignis: 'Ereignisse', ad: 'Active Directory', entra: 'Entra ID' };
const MODUS = { Worker: 'Worker', Verwaltungsserver: 'Verwaltungsserver', EntraId: 'Entra ID' };

/** «2026-12-26T09:00:00» wird «26.12.2026», ohne Umrechnung in eine andere Zeitzone. */
const datum = text => text ? text.slice(0, 10).split('-').reverse().join('.') : '';
/** Zeitpunkt eines Ereignisses in der Ortszeit des Systems: «26.12.2026, 08:51» */
const uhrzeit = text => text ? `${datum(text)}, ${text.slice(11, 16)}` : '';
/** Zeitpunkte der App sind Weltzeit. Gezeigt wird der Tag, der hier gilt. */
const tag = text => new Date(text).toLocaleDateString('de-CH', { day: '2-digit', month: '2-digit', year: 'numeric' });
const anzahl = (n, eins, viele) => `${n} ${n === 1 ? eins : viele}`;
/** «A, B und C». Lange Listen enden mit «und 7 weitere». */
function aufzaehlung(namen, hoechstens = 10) {
  const teile = namen.length > hoechstens ? [...namen.slice(0, hoechstens - 1), `${namen.length - hoechstens + 1} weitere`] : namen;
  return teile.length < 2 ? teile.join('') : `${teile.slice(0, -1).join(', ')} und ${teile.at(-1)}`;
}

const MUSTER = {
  Richtlinien: () => 'Meist kurz nach der Aktualisierung der Richtlinien',
  Abstand: m => `Alle rund ${dauertext(m.minuten)}`,
  Start: () => 'Meist kurz nach dem Start',
  Benutzer: () => 'Jeder betroffene Benutzer genau einmal je Worker, vermutlich bei der Anmeldung',
  Ueberall: () => 'Auf allen Workern ähnlich oft, vermutlich im Abbild oder in einer Richtlinie',
};
/** Ab 3 Stunden liest sich die Zahl der Minuten schlecht */
const dauertext = minuten => minuten < 180 ? `${minuten} Minuten` : `${Math.round(minuten / 30) / 2} Stunden`;
const klein = text => text.charAt(0).toLowerCase() + text.slice(1);
/** Höchstens zwei Muster in einem Satz. Sie sind beobachtet und beweisen nichts. */
const mustertext = muster => (muster ?? []).filter(m => MUSTER[m.art]).slice(0, 2).map((m, i) => i ? klein(MUSTER[m.art](m)) : MUSTER[m.art](m)).join(', ');
const MUSTERWERT = 'Muster in den Zeitpunkten: Erfahrungswert fleXunite.';

/** Bereiche der Einstellungen aus Gruppenrichtlinien, wie sie im Editor heissen. Unbekannte bleiben, wie sie sind. */
const EINSTELLUNGSBEREICH = { 'Environment': 'Umgebungsvariablen', 'Local Users and Groups': 'Lokale Benutzer und Gruppen', 'Device Settings': 'Geräte', 'Network Options': 'Netzwerkoptionen', 'Drive Maps': 'Laufwerke',
  'Folders': 'Ordner', 'Network Shares': 'Netzwerkfreigaben', 'Files': 'Dateien', 'Data Sources': 'Datenquellen', 'Ini Files': 'INI-Dateien', 'Services': 'Dienste', 'Folder Options': 'Ordneroptionen',
  'Scheduled Tasks': 'Geplante Aufgaben', 'Applications': 'Anwendungen', 'Printers': 'Drucker', 'Shortcuts': 'Verknüpfungen', 'Internet Settings': 'Interneteinstellungen',
  'Start Menu Settings': 'Startmenü', 'Regional Options': 'Regionale Einstellungen', 'Power Options': 'Energieoptionen' };
const einstellungsbereich = name => EINSTELLUNGSBEREICH[name] ? `${EINSTELLUNGSBEREICH[name]} (${name})` : name;

const schwellentext = s => `Ab ${anzahl(s.mindestensWorker, 'Worker', 'Workern')} oder ${s.mindestensAnzahl}-mal`;
const serverschwelle = s => `Ab ${s.mindestensAnzahl}-mal auf demselben Server oder auf ${anzahl(s.mindestensWorker, 'Server', 'Servern')}`;

/** Was neben den Zahlen je Bereich offen bleibt. Leer, wenn nichts fehlt. */
function bereichsluecken(bereiche) {
  const name = z => BEREICH[z.bereich] ?? z.bereich, satz = (anfang, liste, text = name) => liste.length ? `${anfang}: ${liste.map(text).join(', ')}.` : '';
  return {
    fehlen: satz('Nicht gelesen', bereiche.filter(z => !z.gelesen)),
    teilweise: satz('Nur teilweise gelesen', bereiche.filter(z => z.teilweise > 0), z => z.bereich === 'entra' ? name(z) : `${name(z)} (${anzahl(z.teilweise, 'System', 'Systeme')})`),
    ohneRegeln: satz('Gelesen, aber noch ohne Regeln', bereiche.filter(z => z.gelesen && !z.zahlen)),
  };
}

const tagetext = z => z < 1 ? 'weniger als 1 Tag' : anzahl(Math.floor(z), 'Tag', 'Tage');

const kuerzer = s => s.kuerzereWorker > 0 && (s.verlauf ? `${s.kuerzereWorker} Worker nicht durchgehend gelesen, am wenigsten ${tagetext(s.kuerzesteTage)}`
  : `${s.kuerzereWorker} Worker ${s.kuerzereWorker === 1 ? 'reicht' : 'reichen'} weniger weit zurück, am kürzesten ${tagetext(s.kuerzesteTage)}`);

const knopf = (text, tun, art = '') => h('button', { type: 'button', class: 'knopf ' + art, click: tun }, text);
const verweis = (text, adresse, art = '') => h('a', { href: adresse, class: 'knopf ' + art }, text);
const schwere = s => h('span', { class: 'schwere ' + SCHWERE[s] }, SCHWERE[s]);
const fehlertext = text => h('p', { class: 'meldung fehler', role: 'alert' }, text);

/** Führt etwas aus, sperrt solange den Knopf und zeigt eine Ablehnung am angegebenen Ort. */
async function versuche(ort, tun, gedrueckt) {
  ort.replaceChildren();
  if (gedrueckt) gedrueckt.disabled = true;
  try { await tun(); }
  catch (e) { ort.replaceChildren(fehlertext(e.message)); }
  finally {
    if (gedrueckt) gedrueckt.disabled = false;
    // Ein gesperrter Knopf verliert den Fokus
    if (gedrueckt?.isConnected && document.activeElement === document.body) gedrueckt.focus();
  }
}

/** Meldet kurz, was geschehen ist, auch wenn sich die Seite danach neu zeichnet. */
function melde(...inhalt) {
  const ort = document.getElementById('nachricht'), text = h('p', null, inhalt);
  ort.style.top = `${document.getElementById('band').offsetHeight + 14}px`; // Das Band der Demo bleibt bedienbar
  ort.replaceChildren(text);
  setTimeout(() => text.remove(), 8000);
}

/** Statt der Befunde, wenn keine Abweichung offen ist. War nichts lesbar, ist das kein gutes Ergebnis. */
const ohneBefund = zahlen => zahlen.some(z => z && z.hoch + z.mittel + z.tief + z.akzeptiert + z.erfuellt > 0) ? 'Keine offenen Abweichungen.' : 'Es liess sich nichts prüfen.';

/** Zeigt eine Rückfrage am angegebenen Ort. «Abbrechen» entfernt sie wieder.
 * @param danach was nach dem Abbrechen noch geschieht */
function rueckfrage(ort, frage, text, ja, tun, art = 'gefahr', nein = 'Abbrechen', danach) {
  const vorher = document.activeElement;
  const meldung = h('div');
  const kasten = h('div', { class: 'rueckfrage', role: 'group', 'aria-label': frage }, h('b', null, frage), h('p', null, text),
    h('div', { class: 'reihe' }, knopf(ja, e => versuche(meldung, tun, e.currentTarget), art), knopf(nein, () => { kasten.remove(); danach?.(); const ziel = vorher?.isConnected && vorher !== document.body ? vorher : document.querySelector('h1'); if (ziel.tagName === 'H1') ziel.tabIndex = -1; ziel.focus(); })), meldung);
  ort.replaceChildren(kasten);
  // Wer bei etwas Endgültigem nur die Eingabetaste drückt, bricht ab.
  kasten.querySelectorAll('button')[art === 'gefahr' ? 1 : 0].focus();
}
