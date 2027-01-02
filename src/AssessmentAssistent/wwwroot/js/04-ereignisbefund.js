'use strict';

// Ein Befund zu Ereignissen: wann, wo, was es sein könnte und was als Nächstes zu tun ist

const OUTLOOK = 'OUTLOOK.EXE';
const WINDOWSMODULE = ['ntdll.dll', 'kernel32.dll', 'kernelbase.dll'];
const ZEILEN_SOFORT = 10, ZEITEN_SOFORT = 4;
const ALTE_CODES = ['absturz', 'bluescreen'];
const VERSCHIEBEN = { quelle: 'https://learn.microsoft.com/en-us/troubleshoot/windows-server/application-management/move-event-viewer-log-files', stand: '2026-11-10' };

/** Ein Befund gilt für Worker oder für gewöhnliche Server. Beide Wörter beugen sich gleich. */
const system = x => x.fuerServer ? 'Server' : 'Worker';
const systeme = (x, zahl) => anzahl(zahl, system(x), `${system(x)}n`);

const gleich = (a, b) => (a ?? '').toLowerCase() === (b ?? '').toLowerCase();
const summe = zahlen => zahlen.reduce((a, b) => a + b, 0);
const ohneTreffer = x => x.status !== 'Abweichend';
const zuWenig = e => e.grund.startsWith('zu wenig gelesen');
const unterSchwelle = x => x.vorkommen?.length > 0 || x.gelesen.endsWith('unter der Schwelle');

/** Rot, Orange und Blau nur für etwas, das vorkam. Sonst sieht ein ruhiges System aus wie ein krankes. */
function stufe(x) {
  if (!x.regel.ereignis || x.status === 'Abweichend') return schwere(x.regel.schwere);
  if (x.status === 'Erfuellt') return h('span', { class: 'gut' }, unterSchwelle(x) ? '✓ unter der Schwelle' : x.weggelassen ? '✓ kein eigener Befund' : '✓ nicht aufgetreten');
  if (x.status === 'NichtPruefbar') return h('span', { class: 'warnung' }, x.einzeln.some(zuWenig) ? 'zu wenig gelesen' : 'nicht prüfbar');
  return h('span', { class: 'leise' }, 'nicht anwendbar');
}

/** Tabelle, die in einer schmalen Spalte jede Zeile als Block zeigt. Lange Listen klappen auf. */
function ereignistabelle(name, spalten, zeilen) {
  const zahlen = ['Anzahl', 'Benutzer', 'Abstürze'];
  const koerper = h('tbody', null, zeilen.map(z => h('tr', { class: z.klasse, hidden: z.versteckt }, z.voll ? h('td', { colspan: spalten.length }, z.voll)
    : z.felder.map((f, i) => h('td', { class: zahlen.includes(spalten[i]) && 'zahl', 'data-spalte': spalten[i] }, h('div', null, f))))));
  const versteckt = zeilen.filter(z => z.versteckt && !z.voll).length;
  const mehr = versteckt > 0 && knopf(`${versteckt} weitere anzeigen`, () => { for (const z of koerper.children) z.hidden = false; mehr.remove(); });
  return h('div', null, h('table', { class: 'ev haeufungen', 'aria-label': name }, h('thead', null, h('tr', null, spalten.map(s => h('th', { scope: 'col', class: zahlen.includes(s) && 'zahl' }, s)))), koerper), mehr);
}

const kurzzeit = t => `${t.slice(8, 10)}.${t.slice(5, 7)}.\u00A0${t.slice(11, 16)}`;

/** Der Sammler liefert je Ereignis höchstens die neusten 20 Zeitpunkte. */
function zeitpunkte(vor, liste, anzahl) {
  const rest = liste.slice(ZEITEN_SOFORT), ohne = anzahl - liste.length;
  return [vor, liste.slice(0, ZEITEN_SOFORT).map(kurzzeit).join(' · '),
    rest.length > 0 && h('details', null, h('summary', null, `${rest.length} ${rest.length === 1 ? 'weiteren' : 'weitere'} anzeigen`), rest.map(kurzzeit).join(' · ')), ohne > 0 && ` · ${ohne} ältere ohne Zeitpunkt`];
}

/** Über mehrere Abende ist nicht erkennbar, ob es dieselben Benutzer waren: Gezählt ist der Abend mit den meisten. */
function vorkommenstabelle(liste, codespalte, verlauf) {
  const benutzer = liste.some(v => v.benutzer > 0);
  const spalten = ['System', 'Zuletzt', 'Erstmals', 'Anzahl', benutzer && 'Benutzer', codespalte].filter(Boolean);
  return ereignistabelle('Betroffene Systeme', spalten, liste.flatMap((v, i) => {
    const versteckt = i >= ZEILEN_SOFORT, zeiten = v.zeitpunkte?.length > 2;
    return [{ versteckt, klasse: zeiten && 'ohne', felder: [v.system, uhrzeit(v.letztes) || '–', uhrzeit(v.erstes) || '–', v.anzahl, benutzer && (v.benutzer ? (verlauf ? 'mind. ' : '') + v.benutzer : '–'), codespalte && (v.code || '–')].filter(f => f !== false && f !== null) },
      ...(zeiten ? [{ versteckt, klasse: 'zeiten', voll: zeitpunkte(v.anzahl > v.zeitpunkte.length ? 'Neuste Zeitpunkte: ' : 'Alle Zeitpunkte: ', v.zeitpunkte, v.anzahl) }] : [])];
  }));
}

const quellenzeile = (adresse, stand) => h('p', { class: 'leise klein' }, 'Quelle: ', h('a', { href: adresse, target: '_blank', rel: 'noopener noreferrer' }, adresse), ` · Stand der Quelle: ${datum(stand)}`);

/** Was Microsoft zu den gemeldeten Codes sagt. Nie als Beweis. */
function ursachen(liste, x) {
  if (!ALTE_CODES.includes(x.codeart)) return [];
  const codes = [...new Map(liste.filter(v => v.code).map(v => [v.code, v.ursache])).entries()], opfer = WINDOWSMODULE.find(m => liste.some(v => gleich(v.modul, m)));
  const mitCode = (code, ...rest) => codes.length > 1 ? [`${code}: `, ...rest] : rest;
  if (!codes.length && !opfer) return [];
  return [h('h3', null, 'Mögliche Ursache'), h('div', { class: 'ursache' },
    codes.map(([code, u]) => u ? [h('p', null, mitCode(code, h('b', null, `${u.name}.`), ` ${u.text}`)), quellenzeile(u.quelle, u.geprueftAm)] : h('p', null, mitCode(code, 'Zu diesem Code ist keine Ursache hinterlegt.'))),
    opfer && x.codeart === 'absturz' && [h('p', null, `${opfer} gehört zu Windows und ist laut Microsoft oft nur das Opfer: Ein anderes Modul hat den Fehler vorher ausgelöst.`), quellenzeile(x.regel.quelle, x.regel.geprueftAm)])];
}

const HINWEISART = { Direkt: '', Indirekt: '', Offen: 'offen', Keiner: 'keiner' };
const hinweisliste = liste => h('ul', { class: 'hinweise' }, liste.map(t => h('li', { class: HINWEISART[t.art] }, t.text)));

function outlookansicht(x) {
  const e = x.eingrenzung, eigene = x.vorkommen.filter(v => gleich(v.programm, OUTLOOK)), worker = new Set(eigene.map(v => v.system)).size;
  const zeiten = eigene.map(v => v.letztes).filter(Boolean).sort(), erste = eigene.map(v => v.erstes).filter(Boolean).sort();
  const kopf = [`${summe(eigene.map(v => v.anzahl))}-mal auf ${worker} von ${anzahl(Math.max(x.geprueft, worker), 'Worker', 'Workern')}`, zeiten.length > 0 && `zuletzt ${uhrzeit(zeiten.at(-1))}`, erste.length > 0 && `erstmals ${uhrzeit(erste[0])}`];
  const jeSystem = [...new Set(eigene.map(v => v.system))].map(s => [s, eigene.filter(v => v.system === s)]).filter(([, v]) => v.some(w => w.zeitpunkte?.length));
  // Ein Unterschied, der nicht zum Add-in gehört, spricht nicht für den Verdacht, sondern für eine andere Erklärung
  const daneben = e.offen.map(t => t.art === 'Indirekt' ? { ...t, art: 'Offen' } : t);
  return [h('p', { class: 'leise' }, kopf.filter(Boolean).join(' · ')),
    e.verdaechtige.map((v, i) => h('div', { class: 'verdacht' }, h('div', { class: 'leise' }, 'Wahrscheinlich beteiligt, nicht bewiesen'), h('b', { class: 'gross' }, `Add-in «${v.name}»`),
      h('div', { class: 'leise' }, [v.datei, v.version && `Version ${v.version}`, v.hersteller].filter(Boolean).join(' · ')),
      hinweisliste([...v.hinweise, ...(i === e.verdaechtige.length - 1 ? daneben : [])]))),
    !e.verdaechtige.length && h('div', { class: 'verdacht' }, h('div', { class: 'warnung' }, 'Ursache offen'), h('b', { class: 'gross' }, 'Kein Add-in eindeutig beteiligt'), hinweisliste(e.offen)),
    zustandshinweis(x),
    x.auffaellig.filter(a => gleich(a.programm, OUTLOOK) && mustertext(a.muster)).map(a => h('p', { class: 'absatz' }, `Muster${a.modul ? ` mit ${a.modul}` : ''}: ${klein(mustertext(a.muster))} (Erfahrungswert fleXunite).`)),
    h('h3', null, 'Vergleich der Worker'),
    e.vergleich.length ? ereignistabelle('Vergleich der Worker', ['Worker', 'Abstürze', e.vergleichAddin, 'Office', 'Windows'].filter(Boolean),
      e.vergleich.map((w, i) => ({ versteckt: i >= ZEILEN_SOFORT, klasse: w.abstuerze > 0 && 'betroffen', felder: [w.system, w.abstuerze, ...(e.vergleichAddin ? [w.addin || '–'] : []), w.office || '–', w.windows || '–'] })))
      : h('p', null, `${e.ohneVergleich}. Ein Vergleich ist deshalb nicht möglich.`),
    naechsteSchritte(x, schrittliste(e.schritte)),
    jeSystem.length > 0 && [h('h3', null, 'Zeitpunkte'), ereignistabelle('Zeitpunkte', ['Worker', 'Zeitpunkte'], jeSystem.map(([s, v], i) => ({ versteckt: i >= ZEILEN_SOFORT,
      felder: [s, zeitpunkte('', v.flatMap(w => w.zeitpunkte).sort().reverse(), summe(v.map(w => w.anzahl)))] })))]];
}

/** Kopfzeile: wie oft, wo und wann */
function kopfzeile(x, liste) {
  const worker = new Set(liste.map(v => v.system)).size, letzte = liste.map(v => v.letztes).filter(Boolean).sort().at(-1), erste = liste.map(v => v.erstes).filter(Boolean).sort()[0];
  return h('p', { class: 'leise' }, [`${summe(liste.map(v => v.anzahl))}-mal auf ${worker} von ${systeme(x, Math.max(x.geprueft, worker))}`,
    letzte && `zuletzt ${uhrzeit(letzte)}`, erste && erste !== letzte && `erstmals ${uhrzeit(erste)}`].filter(Boolean).join(' · '));
}

/** Link zu einem anderen Befund. Fehlt er oder ist er erfüllt, gibt es dort nichts zu tun. */
function befundlink(x, regelId, text, sonst = '') {
  const ziel = x.zusammenhang?.verweise?.[regelId];
  if (!ziel || !['Abweichend', 'NichtPruefbar'].includes(ziel.status)) return sonst;
  return h('a', { href: `${location.hash.split('?')[0]}?${new URLSearchParams({ status: ziel.status, befund: regelId })}` }, text ?? `Befund «${ziel.titel}» öffnen`);
}

const kasten = (vor, titel, hinweise, dringend) => h('div', { class: 'verdacht' }, h('div', { class: dringend ? 'warnung' : 'leise' }, vor), h('b', { class: 'gross' }, titel),
  h('ul', { class: 'hinweise' }, hinweise.filter(Boolean).map(([art, ...inhalt]) => h('li', { class: art }, inhalt))));
const schrittliste = schritte => h('ol', { class: 'folge' }, schritte.map(s => h('li', null, s)));
/** Gibt es eine Anleitung, stehen diese Schritte dort, zum Abhaken */
const naechsteSchritte = (x, ...inhalt) => x.fortschritt ? '' : [h('h3', null, 'Nächste Schritte'), inhalt, h('p', { class: 'leise klein' }, 'Reihenfolge: Erfahrungswert fleXunite')];
const einzelheitenFehlen = x => x.zusammenhang?.einzelheitenFehlen && h('p', { class: 'warnung absatz' }, 'Einzelheiten fehlen. Ein älterer Sammler hat diese Ereignisse nur gezählt. Mit Sammler 1.9 oder neuer neu lesen.');

/** Ein anderer Befund kam oft kurz davor auf demselben Worker vor */
function gemeinsameUrsache(x) {
  const alle = summe(x.vorkommen.map(v => v.anzahl));
  return (x.zusammenhang?.ausloeser ?? []).filter(a => a.ablauf.length > 0).map(a => {
    const meldungen = a.bekannt < alle ? `${a.bekannt} Meldungen mit bekanntem Zeitpunkt` : `${a.bekannt} Meldungen`, start = summe(x.vorkommen.map(v => v.nachStart ?? 0));
    return [kasten('Wahrscheinlich beteiligt, nicht bewiesen', a.titel, [
      ['', `Bei ${a.treffer} von ${meldungen} kam das bis 10 Minuten davor auf demselben ${system(x)} vor. `, befundlink(x, a.regelId)],
      start * 2 >= a.bekannt && ['', `${start} von ${meldungen} kamen innert 5 Minuten nach einem Start des ${system(x)}s.`],
      a.ohneBeide.length > 0 && ['keiner', `${aufzaehlung(a.ohneBeide, 5)}: keine der beiden Meldungen.`]]),
    h('p', { class: 'leise klein' }, 'Zeitspannen: Erfahrungswert fleXunite'),
    h('h3', null, `Ablauf auf ${a.system} am ${datum(a.ablauf.at(-1).zeit)}`),
    ereignistabelle('Ablauf', ['Zeit', 'Ereignis'], a.ablauf.map(s => ({ klasse: s.selbst && 'betroffen', felder: [s.zeit.slice(11, 16), s.selbst ? h('b', null, s.text) : s.ereignis ? `${s.text} (${s.ereignis.replace('Microsoft-Windows-', '')})` : s.text] })))];
  });
}

/** Zuerst den Auslöser beheben. Ist es dieselbe Ursache, verschwinden beide Befunde. */
function schritteZurUrsache(x) {
  const a = x.zusammenhang?.ausloeser.find(u => u.ablauf.length > 0);
  if (!a) return [];
  return [naechsteSchritte(x, schrittliste([['Zuerst den Befund ', befundlink(x, a.regelId, `«${a.titel}»`, `«${a.titel}»`), ' beheben.'], 'Danach neu lesen. Verschwinden beide Befunde, war es dieselbe Ursache.', `Bleibt dieser Befund: ${x.massnahme}`]))];
}

// Was der Name im Ereignis bedeutet
const NAMENSART = { 'Group Policy Environment': 'Richtlinie', 'Group Policy Drive Maps': 'Richtlinie', 'Service Control Manager': 'Wartet auf den Dienst', 'Microsoft-Windows-Resource-Exhaustion-Detector': 'Grösste Verbraucher', 'Microsoft-Windows-User Profiles Service': 'Hält das Profil offen',
  disk: 'Betroffen', Ntfs: 'Betroffenes Laufwerk', 'Microsoft-Windows-Ntfs': 'Betroffenes Laufwerk', 'Microsoft-Windows-Windows Defender': 'Betroffen' };
const GRUNDART = { Computer: 'Richtlinien für Computer', Benutzer: 'Richtlinien für Benutzer', Engine: 'Update der Engine', Signaturen: 'Update der Signaturen' };

const gruppiert = (liste, schluessel) => [...liste.reduce((m, x) => m.set(schluessel(x), [...(m.get(schluessel(x)) ?? []), x]), new Map())];
const menge = (liste, x) => `${summe(liste.map(v => v.anzahl))}-mal auf ${systeme(x, new Set(liste.map(v => v.system)).size)}`;

/** Was im Ereignis selbst steht, ausser dem Code */
function einzelheiten(liste, x) {
  const art = NAMENSART[x.regel.ereignis.ereignisse[0].quelle] ?? 'Betroffen';
  return [...gruppiert(liste.filter(v => v.name), v => v.name).map(([name, eigene]) => ['', `${art}: ${name}, ${menge(eigene, x)}.`]),
    ...gruppiert(liste.filter(v => GRUNDART[v.grund]), v => v.grund).map(([grund, eigene]) => ['', `${GRUNDART[grund]}: ${menge(eigene, x)}.`])];
}

function startHinweis(liste, x) {
  const bekannt = summe(liste.map(v => v.zeitpunkte.length)), start = summe(liste.map(v => v.nachStart ?? 0));
  return start > 0 && start * 2 >= bekannt && ['', `${start === bekannt ? 'Immer' : `${start} von ${bekannt}-mal`} innert 5 Minuten nach einem Start des ${system(x)}s (Erfahrungswert fleXunite).`];
}

/** «Start» steht schon mit Zahlen da */
function musterpunkt(muster) {
  const text = mustertext(muster.filter(m => m.art !== 'Start'));
  return text && ['', `Muster: ${klein(text)} (Erfahrungswert fleXunite).`];
}

const LAUFABSTAND = { quelle: 'https://learn.microsoft.com/en-us/windows-server/identity/ad-ds/manage/group-policy/group-policy-processing', stand: '2026-12-19' };

/** Dienste, die oft kurz nach einer Aktualisierung der Gruppenrichtlinien ausfallen */
function richtlinienansicht(x) {
  const b = x.zusammenhang?.richtlinien;
  if (!b) return '';
  const alle = summe(x.auffaellig.filter(a => b.programme.some(p => gleich(p, a.programm))).map(a => a.anzahl)), dienste = aufzaehlung(b.programme.map(p => `«${p}»`), 5), mehrere = b.programme.length > 1;
  return [kasten('Wahrscheinlich beteiligt, nicht bewiesen', 'Aktualisierung der Gruppenrichtlinien', [
    x.auffaellig.length > 1 && ['', `Betrifft ${mehrere ? 'die Dienste' : 'den Dienst'} ${dienste}.`],
    b.minuten > 0 && ['', `Muster: alle rund ${dauertext(b.minuten)}.`],
    ['', 'Windows aktualisiert Richtlinien standardmässig alle 90 bis 120 Minuten.'],
    ['', `${b.treffer} von ${b.vergleichbar} ${b.vergleichbar < alle ? 'vergleichbaren Meldungen' : 'Meldungen'} kamen innert 2 Minuten nach einer Aktualisierung (Erfahrungswert fleXunite).`]]),
  quellenzeile(LAUFABSTAND.quelle, LAUFABSTAND.stand), zeitstrahl(b, x),
  naechsteSchritte(x, schrittliste([`Auf ${b.systeme[0].system} als Administrator «gpresult /h $env:TEMP\\richtlinien.html /f» ausführen und im Bericht nachsehen, welche Richtlinie ${mehrere ? 'die Dienste' : 'den Dienst'} ${dienste} einstellt. Den Bericht danach löschen.`,
    `Diese Einstellung auf einem ${system(x)} ausnehmen und einen halben Tag warten.`, `${mehrere ? 'Bleiben die Dienste' : 'Bleibt der Dienst'} dort aktiv, die Richtlinie berichtigen. Sonst liegt es nicht an ihr.`]))];
}

/** 12 Stunden je System: Striche für die Aktualisierung, Punkte für die Meldung. Die Lage in Prozent hält die Schrift auf jeder Breite gleich gross. */
function zeitstrahl(b, x) {
  const ms = t => Date.parse(`${t.slice(0, 19)}Z`), [von, bis] = [ms(b.von), ms(b.bis)], lage = t => `${((ms(t) - von) / (bis - von) * 100).toFixed(2)}%`;
  const stunden = [0, 3, 6, 9, 12].map(n => new Date(von + n * 36e5).toISOString().slice(11, 16));
  const marke = (name, angaben, t, text) => svg(name, angaben, svg('title', {}, `${kurzzeit(t)} ${text}`));
  const zeile = s => [h('span', { class: 'leise' }, s.system), svg('svg', { height: 34, 'aria-hidden': 'true' }, svg('line', { class: 'achse', x1: '0%', x2: '100%', y1: 17, y2: 17 }),
    s.laeufe.map(t => marke('line', { class: 'lauf', x1: lage(t), x2: lage(t), y1: 5, y2: 29 }, t, 'Richtlinien aktualisiert')), s.ereignisse.map(t => marke('circle', { cx: lage(t), cy: 17, r: 5 }, t, x.titel)))];
  const tage = b.von.slice(0, 10) === b.bis.slice(0, 10) ? `${uhrzeit(b.von)} bis ${b.bis.slice(11, 16)}` : `${uhrzeit(b.von)} bis ${uhrzeit(b.bis)}`;
  return [h('h3', null, tage), h('p', { class: 'legende leise klein' }, h('span', null, h('i', { class: 'lauf' }), 'Richtlinien aktualisiert'), h('span', null, h('i', { class: 'punkt' }), x.titel)),
    h('div', { class: 'strahl' }, b.systeme.map(zeile), h('span'), h('div', { class: 'stunden leise klein', 'aria-hidden': 'true' }, stunden.map(s => h('span', null, s)))),
    h('details', null, h('summary', null, 'Als Tabelle anzeigen'), ereignistabelle('Zeitpunkte im Vergleich', [system(x), 'Richtlinien aktualisiert', x.titel],
      b.systeme.map(s => ({ felder: [s.system, s.laeufe.map(kurzzeit).join(' · ') || '–', s.ereignisse.map(kurzzeit).join(' · ')] }))))];
}

/** Ursache und Schritte aus dem Code im Ereignis */
function codeansicht(liste, x, muster = []) {
  const alle = summe(liste.map(v => v.anzahl)), mit = gruppiert(liste.filter(v => v.code), v => v.code), ohne = liste.filter(v => !v.code), verbunden = x.zusammenhang?.ausloeser.some(a => a.ablauf.length > 0);
  const bei = eigene => { const n = summe(eigene.map(v => v.anzahl)); return n === alle ? `bei allen ${alle} Meldungen` : `bei ${n} von ${alle} Meldungen`; };
  const angaben = eigene => [...einzelheiten(eigene, x), !verbunden && startHinweis(eigene, x), eigene.length === liste.length && musterpunkt(muster)];
  const teile = mit.map(([code, eigene]) => {
    const u = eigene[0].ursache;
    return [kasten(u ? 'Mögliche Ursache' : 'Ursache offen', u?.titel || `Fehler ${code}`, [
      ['', `Fehler ${code} ${alle === 1 ? 'im Ereignis' : bei(eigene)}, auf ${systeme(x, new Set(eigene.map(v => v.system)).size)}.`],
      u ? ['', u.text] : ['offen', 'Zu diesem Code ist keine Ursache hinterlegt.'], ...angaben(eigene)], !u),
    u && quellenzeile(u.quelle, u.geprueftAm), u?.schritte.length > 0 && naechsteSchritte(x, schrittliste(u.schritte))];
  });
  const rest = ohne.length > 0 ? angaben(ohne).filter(Boolean) : [];
  const quer = mit.length + (ohne.length > 0) > 1 && musterpunkt(muster);
  return [quer && h('p', null, quer[1]), teile, rest.length > 0 && kasten(verbunden ? 'Aus dem Ereignis' : 'Ursache offen', 'Angaben im Ereignis', rest, !verbunden)];
}

const NEUSTART = { Bluescreen: 'Bluescreen', Einschaltknopf: 'Einschaltknopf', 'keine Angabe': 'keine Angabe', '': 'keine Angabe', 'nicht gelesen': 'nicht gelesen' };

function neustartansicht(x) {
  const z = x.zusammenhang, arten = gruppiert(z.vorfaelle, v => `${NEUSTART[v.grund] ?? v.grund} ${v.code}`.trim()), oft = z.ausloeser[0], alle = summe(x.vorkommen.map(v => v.anzahl));
  const stopp = z.vorfaelle.filter(v => v.grund === 'Bluescreen').length, worker = liste => aufzaehlung([...new Set(liste.map(v => v.system))], 5);
  const titel = oft ? (oft.ablauf.length ? oft.titel : `Bluescreen bei ${oft.treffer} von ${oft.bekannt} Neustarts`) : arten.length === 1 ? arten[0][1][0].ursache?.titel : 'Mehrere Ursachen';
  const offen = v => !['Bluescreen', 'Einschaltknopf'].includes(v.grund);
  const hinweise = arten.map(([, liste]) => {
    const v = liste[0], text = v.stoppcode ? `${v.stoppcode.name}. ${v.stoppcode.text}` : v.grund === 'Bluescreen' ? 'Zu diesem Code ist keine Ursache hinterlegt.' : v.ursache?.text ?? 'Der ältere Sammler hat die Art des Neustarts nicht gelesen.';
    return [offen(v) ? 'offen' : '', `${worker(liste)}: ${liste.length}-mal ${offen(v) ? (v.ursache ? 'ohne Angabe' : 'Art unbekannt') : v.grund === 'Bluescreen' ? `Bluescreen ${v.code}` : 'Einschaltknopf'}. ${text ?? ''} `, v.grund === 'Bluescreen' && z.bluescreen && befundlink(x, z.bluescreen.regelId)];
  });
  const quellen = [...new Map(z.vorfaelle.flatMap(v => [v.ursache, v.stoppcode]).filter(Boolean).map(u => [u.quelle, u.geprueftAm])).entries()];
  const davor = v => v.davor.length ? v.davor.map((d, i) => [i > 0 && ', ', befundlink(x, d.regelId, d.titel, d.titel)]) : '–';
  const schritte = gruppiert(z.vorfaelle, v => NEUSTART[v.grund] ?? v.grund);
  return [z.vorfaelle.length > 0 && [kasten(oft ? 'Wahrscheinlich beteiligt, nicht bewiesen' : arten.every(([, l]) => offen(l[0])) ? 'Ursache offen' : 'Mögliche Ursache', titel ?? 'Unerwarteter Neustart',
    [...z.ausloeser.filter(a => a.ablauf.length).map(a => ['', `Bei ${a.treffer} von ${a.bekannt} Neustarts kam bis 10 Minuten davor «${a.titel}» auf demselben ${system(x)} vor. `, befundlink(x, a.regelId)]), ...hinweise], arten.every(([, l]) => offen(l[0]))),
  quellen.map(([q, stand]) => quellenzeile(q, stand)),
  h('h3', null, 'Zeitpunkte'), ereignistabelle('Zeitpunkte', [system(x), 'Neustart', 'Wie es dazu kam', 'Bis 10 Minuten davor'], z.vorfaelle.map((v, i) => ({ versteckt: i >= ZEILEN_SOFORT,
    felder: [v.system, uhrzeit(v.zeit), [NEUSTART[v.grund] ?? v.grund, v.code && ` ${v.code}`], davor(v)] }))),
  alle > z.vorfaelle.length && h('p', { class: 'leise klein' }, `Von ${alle} Neustarts sind hier die ${z.vorfaelle.length} neusten mit bekanntem Zeitpunkt.`),
  naechsteSchritte(x, schritte.map(([art, liste]) => [schritte.length > 1 && h('p', { class: 'absatz' }, h('b', null, art), ` (${worker(liste)})`), schrittliste(liste[0].ursache?.schritte ?? [x.massnahme])]))]];
}

const BEHOBEN = { Quarantäne: 'in Quarantäne', Entfernen: 'entfernt', Bereinigen: 'bereinigt' };
const NICHT_BEHOBEN = { Zulassen: 'zugelassen', Blockieren: 'nur blockiert', keine: 'keine Aktion' };

function fundansicht(x) {
  const funde = x.zusammenhang.funde, offen = funde.filter(f => !f.bereinigt);
  const ergebnis = f => f.bereinigt ? BEHOBEN[f.aktion] : f.gescheitert ? `${f.aktion || 'Aktion'} fehlgeschlagen${f.code ? `, Code ${f.code}` : ''}` : BEHOBEN[f.aktion] ? `nach «${f.aktion}» erneut gefunden` : NICHT_BEHOBEN[f.aktion] ?? 'keine Aktion gemeldet';
  const codes = [...new Map(offen.filter(f => f.ursache).map(f => [f.ursache.code, f.ursache])).values()], betroffen = [...new Set(offen.flatMap(f => f.worker))];
  const schritte = [...(codes.length ? codes.flatMap(u => u.schritte) : offen.length ? [`${aufzaehlung(betroffen, 5)} ${x.fuerServer ? 'in einem Wartungsfenster' : 'in den Wartungsmodus nehmen und'} vollständig scannen: Start-MpScan -ScanType FullScan.`] : []),
    `Auf dem ${system(x)} prüfen: Get-MpThreatDetection zeigt Datei und Ergebnis.`, `Klären, wie die Datei auf den ${system(x)} kam.${x.fuerServer ? ' Liegt sie in einer Freigabe, auch die Geräte prüfen, die darauf zugreifen.' : ' Liegt sie im Image oder im Profil, dort entfernen.'}`];
  return [kasten(offen.length ? 'Sofort ansehen' : 'Kein offener Fund', offen.length ? `${offen.length} von ${anzahl(funde.length, 'Fund', 'Funden')} ${offen.length === 1 ? 'ist' : 'sind'} nicht bereinigt` : 'Alle Funde sind bereinigt',
    funde.slice(0, ZEILEN_SOFORT).map(f => [f.bereinigt ? '' : 'offen', `${f.name} auf ${aufzaehlung(f.worker, 5)}: ${ergebnis(f)}.${f.ursache ? ` ${f.ursache.text}` : ''}`]), offen.length > 0),
  codes.length > 0 && quellenzeile(codes[0].quelle, codes[0].geprueftAm),
  h('h3', null, 'Funde'), ereignistabelle('Funde', ['Fund', system(x), 'Zuletzt', 'Ergebnis'], funde.map((f, i) => ({ versteckt: i >= ZEILEN_SOFORT, klasse: !f.bereinigt && 'betroffen',
    felder: [[f.name, f.einstufung && h('div', { class: 'leise' }, f.einstufung)], aufzaehlung(f.worker, 5), uhrzeit(f.zuletzt) || '–', h('span', { class: f.bereinigt ? 'gut' : 'warnung' }, f.bereinigt ? `✓ ${ergebnis(f)}` : 'nicht bereinigt')] }))),
  h('p', { class: 'leise klein' }, `Pfad, Dateiname und Benutzer liest der Sammler absichtlich nicht. Sie stehen im Schutzverlauf auf dem ${system(x)}.`),
  naechsteSchritte(x, schrittliste(schritte))];
}

/** Alles zu einem Programm mit seinem Modul */
function haeufungsansicht(a, x) {
  const eigene = x.vorkommen.filter(v => gleich(v.programm, a.programm) && gleich(v.modul, a.modul));
  const codes = new Set(eigene.map(v => v.code).filter(Boolean)), name = (x.codeart === 'einstellung' ? einstellungsbereich(a.programm) : a.programm) || a.modul, bluescreen = x.codeart === 'bluescreen';
  const versionen = feld => [...new Set(eigene.map(v => v[feld]).filter(Boolean))].join(', ');
  const [programm, modul] = [versionen('programmVersion'), versionen('modulVersion')];
  const angaben = [a.programm && a.modul && `auffällig in Verbindung mit ${a.modul}`, !bluescreen && codes.size === 1 && `Code ${[...codes][0]}`, x.auffaellig.length > 1 && `${a.anzahl}-mal auf ${systeme(x, a.worker)}`].filter(Boolean);
  const zeitpunkte = summe(eigene.map(v => v.zeitpunkte?.length ?? 0)), dotnet = summe(eigene.map(v => v.dotnet ?? 0)), fehler = [...new Set(eigene.flatMap(v => (v.dotnetfehler ?? '').split(', ')).filter(Boolean))];
  // Was schon beim Bezug zu den Richtlinien steht, kommt hier nicht noch einmal
  const bezug = x.zusammenhang?.richtlinien?.programme.some(p => gleich(p, a.programm)), muster = (a.muster ?? []).filter(m => !bezug || !['Richtlinien', 'Abstand'].includes(m.art));
  return [name && h('h3', null, name),
    angaben.length > 0 && h('p', { class: 'leise' }, angaben.join(' · ')),
    (programm || modul) && h('p', { class: 'leise' }, [programm && `Version ${programm}`, modul && `Modul ${modul}`].filter(Boolean).join(', ')),
    dotnet > 0 && h('p', null, h('b', null, fehler.length ? `.NET-Fehler: ${fehler.join(', ')}. ` : '.NET-Fehler. '), `Bei ${dotnet} von ${anzahl(zeitpunkte, 'Absturz', 'Abstürzen')} meldete .NET innert 1 Minute einen Fehler desselben Programms (Erfahrungswert fleXunite).`),
    ALTE_CODES.includes(x.codeart) ? mustertext(muster) && h('p', null, `Muster: ${klein(mustertext(muster))} (Erfahrungswert fleXunite).`) : codeansicht(eigene, x, muster),
    x.codeart === 'einstellung' && h('p', { class: 'leise klein' }, 'Namen von Benutzern, Laufwerken und Pfaden liest der Sammler absichtlich nicht.'), vorkommenstabelle(eigene, codes.size > 0 && (bluescreen ? 'Stoppcode' : codes.size > 1 && 'Code'), x.lesestand?.verlauf), ursachen(eigene, x)];
}

function ereignisansicht(x, b) {
  if (ohneTreffer(x)) return ruhigeansicht(x);
  const outlook = x.eingrenzung && x.auffaellig.some(a => gleich(a.programm, OUTLOOK));
  const rahmen = (...inhalt) => h('div', { class: 'ereignis' }, kopfzeile(x, x.vorkommen), einzelheitenFehlen(x), ...inhalt, weggelassenes(x));
  if (x.zusammenhang?.funde.length) return rahmen(fundansicht(x));
  if (x.codeart === 'neustart' && x.zusammenhang?.vorfaelle.length) return rahmen(neustartansicht(x));
  if (!outlook) return rahmen(zustandshinweis(x), verbindungshinweis(x), gemeinsameUrsache(x), schritteZurUrsache(x), richtlinienansicht(x), x.auffaellig.map(a => haeufungsansicht(a, x)));
  return h('div', { class: 'ereignis' }, outlook && [x.auffaellig.some(a => !gleich(a.programm, OUTLOOK)) && h('h3', null, 'Outlook'), outlookansicht(x)],
    x.auffaellig.filter(a => !outlook || !gleich(a.programm, OUTLOOK)).map(a => haeufungsansicht(a, x)));
}

/** Was die Regel nicht zählt, mit dem Grund. So stimmt «nicht aufgetreten» wörtlich. */
function weggelassenes(x) {
  return (x.weggelassen ?? []).map(w => w.quelle
    ? [h('p', null, `${w.anzahl}-mal auf ${aufzaehlung(w.systeme, 5)}: laut Hersteller harmlos, zählt nicht als Befund.`), quellenzeile(w.quelle, w.stand)]
    : h('p', null, `${w.anzahl}-mal auf ${aufzaehlung(w.systeme, 5)}: `, w.regelId ? ['steht beim Befund ', h('a', { href: `${location.hash.split('?')[0]}?${new URLSearchParams({ status: w.status ?? 'Abweichend', befund: w.regelId })}` }, `«${w.titel}»`), '.'] : 'steht bei einem anderen Befund.'));
}

function ruhigeansicht(x) {
  const lesestand = new Map((x.lesestand?.systeme ?? []).map(s => [s.system, s])), offen = x.einzeln.filter(e => e.status === 'NichtPruefbar');
  const anwendbar = x.einzeln.filter(e => e.status !== 'NichtAnwendbar');
  const gefunden = unterSchwelle(x) ? 'Aufgetreten, aber unter der Schwelle' : x.weggelassen ? 'Aufgetreten, aber kein eigener Befund' : 'Nichts gefunden';
  const satz = x.status === 'NichtAnwendbar' ? x.grund || 'Auf keinem System anwendbar.' : !offen.length ? `${gefunden}.`
    : `${gefunden}${gefunden !== 'Nichts gefunden' ? '. ' : ', aber '}${anzahl(offen.length, 'System', 'Systeme')} ${offen.length === 1 ? 'lässt' : 'lassen'} keine Aussage zu.`;
  const ergebnis = e => e.status === 'NichtPruefbar' ? [h('span', { class: 'warnung' }, zuWenig(e) ? 'zu wenig gelesen' : 'nicht prüfbar'), !zuWenig(e) && h('div', { class: 'leise klein' }, e.grund), e.gelesen && h('div', { class: 'leise klein' }, e.gelesen)]
    : h('span', { class: 'gut' }, e.gelesen === 'kein Ereignis' ? '✓ nicht aufgetreten' : e.gelesen.endsWith('-mal') ? `✓ ${e.gelesen}, unter der Schwelle` : `✓ ${e.gelesen}`);
  // Offene zuerst: Dort ist etwas zu tun
  const zeilen = [...offen, ...anwendbar.filter(e => e.status !== 'NichtPruefbar')].map((e, i) => {
    const s = lesestand.get(e.system);
    return { versteckt: i >= ZEILEN_SOFORT, felder: [e.system, ergebnis(e), s ? `${s.tageGelesen < 1 ? 'weniger als 1' : Math.floor(s.tageGelesen)} von ${anzahl(s.tageGewaehlt, 'Tag', 'Tagen')}` : '–', uhrzeit(s?.aeltesterEintrag) || '–'] };
  });
  return h('div', { class: 'ereignis' }, h('p', { class: 'satz' }, h('b', null, satz)), weggelassenes(x),
    x.eingrenzung && x.vorkommen ? outlookansicht(x) : '',
    x.vorkommen?.length > 0 && [vorkommenstabelle(x.vorkommen, x.vorkommen.some(v => v.code) && 'Code', x.lesestand?.verlauf), ursachen(x.vorkommen, x), einzelheitenFehlen(x), !ALTE_CODES.includes(x.codeart) && codeansicht(x.vorkommen, x), h('h3', null, 'Gelesene Systeme')],
    zeilen.length > 0 && ereignistabelle('Gelesene Systeme', ['System', 'Ergebnis', 'Gelesen', 'Ältester Eintrag'], zeilen), wasTun(offen, lesestand, x));
}

const protokollanleitung = () => [h('p', { class: 'absatz' }, 'Dauerhaft: In der Ereignisanzeige unter «Eigenschaften» des Protokolls einen Pfad auf einem Laufwerk eintragen, das den Neustart übersteht. «NT SERVICE\\EventLog» braucht dort Vollzugriff.'), quellenzeile(VERSCHIEBEN.quelle, VERSCHIEBEN.stand)];

function wasTun(offen, lesestand, x) {
  const neu = [...lesestand.values()].filter(s => s.seitStart).map(s => s.system), kurz = offen.filter(e => zuWenig(e) && !neu.includes(e.system)).map(e => e.system);
  if (!neu.length && !kurz.length) return '';
  return [h('h3', null, 'Was tun'),
    kurz.length > 0 && h('p', null, x.lesestand?.verlauf ? `Weitere Abende von ${aufzaehlung(kurz, 5)} importieren, bis genug gelesen ist.` : `${aufzaehlung(kurz, 5)} später noch einmal lesen, sobald die Protokolle weiter zurückreichen. Werden sie vorher gelöscht: an mehreren Abenden lesen und alle ZIPs importieren.`),
    neu.length > 0 && [h('p', { class: 'absatz' }, `Die Protokolle von ${aufzaehlung(neu, 5)} beginnen mit jedem Neustart neu. Diese ${system(x)} kurz vor dem nächsten Neustart lesen.`),
      protokollanleitung()]];
}

function ereignisangaben(x, b) {
  const e = x.regel.ereignis, protokolle = x.lesestand?.protokolle ?? [], systeme = x.lesestand?.systeme ?? [];
  const zeile = (name, wert) => wert && h('tr', null, h('td', null, name), h('td', null, wert));
  const voll = systeme.length > 0 && systeme.every(s => s.tageGelesen >= s.tageGewaehlt);
  return h('div', null, h('h3', null, 'Angaben zum Ereignis'), h('table', null, h('tbody', null,
    zeile('Ereignis', e.ereignisse.map(q => h('div', null, `ID ${q.id}, ${q.quelle}`))),
    zeile(protokolle.length === 1 ? 'Protokoll' : 'Protokolle', protokolle.length > 0 && protokolle.map(p => `«${p}»`).join(', ')),
    zeile('Auffällig', `${e.abEinem ? 'Schon ab einem Ereignis' : (x.fuerServer ? serverschwelle : schwellentext)(b.schwellen)}, Erfahrungswert fleXunite`),
    zeile('Zusammengezählt', x.lesestand?.verlauf?.text),
    ohneTreffer(x) ? [b.schwellen.mindestensTage && zeile('Genug gelesen', `Ab ${anzahl(b.schwellen.mindestensTage, 'Tag', 'Tagen')}, Erfahrungswert fleXunite`), zeile('Schwere', `${SCHWERE[x.regel.schwere]}, falls es auftritt`)]
      : [zeile('Betroffen', betroffene(x)), voll && zeile('Gelesen', 'Ganzer gewählter Zeitraum auf allen gelesenen Systemen')],
    zeile('Lücken', x.status !== 'NichtAnwendbar' && x.grund))));
}
