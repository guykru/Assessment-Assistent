'use strict';

// Ein Befund zu Ereignissen: wann, wo, was es sein könnte und was als Nächstes zu tun ist

const OUTLOOK = 'OUTLOOK.EXE';
const WINDOWSMODULE = ['ntdll.dll', 'kernel32.dll', 'kernelbase.dll'];
const ZEILEN_SOFORT = 10, ZEITEN_SOFORT = 4;
const VERSCHIEBEN = { quelle: 'https://learn.microsoft.com/en-us/troubleshoot/windows-server/application-management/move-event-viewer-log-files', stand: '2026-11-10' };

const gleich = (a, b) => (a ?? '').toLowerCase() === (b ?? '').toLowerCase();
const summe = zahlen => zahlen.reduce((a, b) => a + b, 0);
const ohneTreffer = x => x.status !== 'Abweichend';
const zuWenig = e => e.grund.startsWith('zu wenig gelesen');
const unterSchwelle = x => x.vorkommen?.length > 0 || x.gelesen.endsWith('unter der Schwelle');

/** Stürzt nur Outlook ab, sagt das schon der Titel. Ein eigener Titel des Beraters bleibt. */
const befundtitel = x => x.eingrenzung && x.status === 'Abweichend' && x.titel === x.regel.titel && x.auffaellig.every(a => gleich(a.programm, OUTLOOK)) ? 'Outlook stürzt ab' : x.titel;

/** Rot, Orange und Blau nur für etwas, das vorkam. Sonst sieht ein ruhiges System aus wie ein krankes. */
function stufe(x) {
  if (!x.regel.ereignis || x.status === 'Abweichend') return schwere(x.regel.schwere);
  if (x.status === 'Erfuellt') return h('span', { class: 'gut' }, unterSchwelle(x) ? '✓ unter der Schwelle' : '✓ nicht aufgetreten');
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

function vorkommenstabelle(liste, codespalte) {
  const benutzer = liste.some(v => v.benutzer > 0);
  const spalten = ['System', 'Zuletzt', 'Erstmals', 'Anzahl', benutzer && 'Benutzer', codespalte].filter(Boolean);
  return ereignistabelle('Betroffene Systeme', spalten, liste.flatMap((v, i) => {
    const versteckt = i >= ZEILEN_SOFORT, zeiten = v.zeitpunkte?.length > 2;
    return [{ versteckt, klasse: zeiten && 'ohne', felder: [v.system, uhrzeit(v.letztes) || '–', uhrzeit(v.erstes) || '–', v.anzahl, benutzer && (v.benutzer || '–'), codespalte && (v.code || '–')].filter(f => f !== false && f !== null) },
      ...(zeiten ? [{ versteckt, klasse: 'zeiten', voll: zeitpunkte(v.anzahl > v.zeitpunkte.length ? 'Neuste Zeitpunkte: ' : 'Alle Zeitpunkte: ', v.zeitpunkte, v.anzahl) }] : [])];
  }));
}

const quellenzeile = (adresse, stand) => h('p', { class: 'leise klein' }, 'Quelle: ', h('a', { href: adresse, target: '_blank', rel: 'noopener noreferrer' }, adresse), ` · Stand der Quelle: ${datum(stand)}`);

/** Was Microsoft zu den gemeldeten Codes sagt. Nie als Beweis. */
function ursachen(liste, x) {
  if (!x.codeart) return [];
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
    h('h3', null, 'Vergleich der Worker'),
    e.vergleich.length ? ereignistabelle('Vergleich der Worker', ['Worker', 'Abstürze', e.vergleichAddin, 'Office', 'Windows'].filter(Boolean),
      e.vergleich.map((w, i) => ({ versteckt: i >= ZEILEN_SOFORT, klasse: w.abstuerze > 0 && 'betroffen', felder: [w.system, w.abstuerze, ...(e.vergleichAddin ? [w.addin || '–'] : []), w.office || '–', w.windows || '–'] })))
      : h('p', null, `${e.ohneVergleich}. Ein Vergleich ist deshalb nicht möglich.`),
    h('h3', null, 'Nächste Schritte'), h('ol', { class: 'folge' }, e.schritte.map(s => h('li', null, s))), h('p', { class: 'leise klein' }, 'Reihenfolge: Erfahrungswert fleXunite'),
    jeSystem.length > 0 && [h('h3', null, 'Zeitpunkte'), ereignistabelle('Zeitpunkte', ['Worker', 'Zeitpunkte'], jeSystem.map(([s, v], i) => ({ versteckt: i >= ZEILEN_SOFORT,
      felder: [s, zeitpunkte('', v.flatMap(w => w.zeitpunkte).sort().reverse(), summe(v.map(w => w.anzahl)))] })))]];
}

/** Alles zu einem Programm mit seinem Modul */
function haeufungsansicht(a, x) {
  const eigene = x.vorkommen.filter(v => gleich(v.programm, a.programm) && gleich(v.modul, a.modul));
  const codes = new Set(eigene.map(v => v.code).filter(Boolean)), name = a.programm || a.modul, bluescreen = x.codeart === 'bluescreen';
  const versionen = feld => [...new Set(eigene.map(v => v[feld]).filter(Boolean))].join(', ');
  const [programm, modul] = [versionen('programmVersion'), versionen('modulVersion')];
  return [name && h('h3', null, name),
    h('p', { class: 'leise' }, [a.programm && a.modul && `auffällig in Verbindung mit ${a.modul}`, !bluescreen && codes.size === 1 && `Code ${[...codes][0]}`, `${a.anzahl}-mal auf ${anzahl(a.worker, 'Worker', 'Workern')}`].filter(Boolean).join(' · ')),
    (programm || modul) && h('p', { class: 'leise' }, [programm && `Version ${programm}`, modul && `Modul ${modul}`].filter(Boolean).join(', ')),
    vorkommenstabelle(eigene, codes.size > 0 && (bluescreen ? 'Stoppcode' : codes.size > 1 && 'Code')), ursachen(eigene, x)];
}

function ereignisansicht(x, b) {
  if (ohneTreffer(x)) return ruhigeansicht(x);
  const outlook = x.eingrenzung && x.auffaellig.some(a => gleich(a.programm, OUTLOOK));
  return h('div', { class: 'ereignis' }, outlook && [x.auffaellig.some(a => !gleich(a.programm, OUTLOOK)) && h('h3', null, 'Outlook'), outlookansicht(x)],
    x.auffaellig.filter(a => !outlook || !gleich(a.programm, OUTLOOK)).map(a => haeufungsansicht(a, x)));
}

function ruhigeansicht(x) {
  const lesestand = new Map((x.lesestand?.systeme ?? []).map(s => [s.system, s])), offen = x.einzeln.filter(e => e.status === 'NichtPruefbar');
  const anwendbar = x.einzeln.filter(e => e.status !== 'NichtAnwendbar');
  const gefunden = unterSchwelle(x) ? 'Aufgetreten, aber unter der Schwelle' : 'Nichts gefunden';
  const satz = x.status === 'NichtAnwendbar' ? x.grund || 'Auf keinem System anwendbar.' : !offen.length ? `${gefunden}.`
    : `${gefunden}${unterSchwelle(x) ? '. ' : ', aber '}${anzahl(offen.length, 'System', 'Systeme')} ${offen.length === 1 ? 'lässt' : 'lassen'} keine Aussage zu.`;
  const ergebnis = e => e.status === 'NichtPruefbar' ? [h('span', { class: 'warnung' }, zuWenig(e) ? 'zu wenig gelesen' : 'nicht prüfbar'), !zuWenig(e) && h('div', { class: 'leise klein' }, e.grund)]
    : h('span', { class: 'gut' }, e.gelesen === 'kein Ereignis' ? '✓ nicht aufgetreten' : `✓ ${e.gelesen}, unter der Schwelle`);
  // Offene zuerst: Dort ist etwas zu tun
  const zeilen = [...offen, ...anwendbar.filter(e => e.status !== 'NichtPruefbar')].map((e, i) => {
    const s = lesestand.get(e.system);
    return { versteckt: i >= ZEILEN_SOFORT, felder: [e.system, ergebnis(e), s ? `${s.tageGelesen < 1 ? 'weniger als 1' : Math.floor(s.tageGelesen)} von ${anzahl(s.tageGewaehlt, 'Tag', 'Tagen')}` : '–', uhrzeit(s?.aeltesterEintrag) || '–'] };
  });
  return h('div', { class: 'ereignis' }, h('p', { class: 'satz' }, h('b', null, satz)),
    x.eingrenzung && x.vorkommen ? outlookansicht(x) : '',
    x.vorkommen?.length > 0 && [vorkommenstabelle(x.vorkommen, x.vorkommen.some(v => v.code) && 'Code'), ursachen(x.vorkommen, x), h('h3', null, 'Gelesene Systeme')],
    zeilen.length > 0 && ereignistabelle('Gelesene Systeme', ['System', 'Ergebnis', 'Gelesen', 'Ältester Eintrag'], zeilen), wasTun(offen, lesestand));
}

function wasTun(offen, lesestand) {
  const neu = [...lesestand.values()].filter(s => s.seitStart).map(s => s.system), kurz = offen.filter(e => zuWenig(e) && !neu.includes(e.system)).map(e => e.system);
  if (!neu.length && !kurz.length) return '';
  return [h('h3', null, 'Was tun'),
    kurz.length > 0 && h('p', null, `${aufzaehlung(kurz, 5)} später noch einmal lesen, sobald die Protokolle weiter zurückreichen.`),
    neu.length > 0 && [h('p', { class: 'absatz' }, `Die Protokolle von ${aufzaehlung(neu, 5)} beginnen mit jedem Neustart neu. Diese Worker kurz vor dem nächsten Neustart lesen.`),
      h('p', { class: 'absatz' }, 'Dauerhaft: In der Ereignisanzeige unter «Eigenschaften» des Protokolls einen Pfad auf einem Laufwerk eintragen, das den Neustart übersteht. «NT SERVICE\\EventLog» braucht dort Vollzugriff.'),
      quellenzeile(VERSCHIEBEN.quelle, VERSCHIEBEN.stand)]];
}

function ereignisangaben(x, b) {
  const e = x.regel.ereignis, protokolle = x.lesestand?.protokolle ?? [], systeme = x.lesestand?.systeme ?? [];
  const zeile = (name, wert) => wert && h('tr', null, h('td', null, name), h('td', null, wert));
  const voll = systeme.length > 0 && systeme.every(s => s.tageGelesen >= s.tageGewaehlt);
  return h('div', null, h('h3', null, 'Angaben zum Ereignis'), h('table', null, h('tbody', null,
    zeile('Ereignis', e.ereignisse.map(q => h('div', null, `ID ${q.id}, ${q.quelle}`))),
    zeile(protokolle.length === 1 ? 'Protokoll' : 'Protokolle', protokolle.length > 0 && protokolle.map(p => `«${p}»`).join(', ')),
    zeile('Auffällig', `${e.abEinem ? 'Schon ab einem Ereignis' : schwellentext(b.schwellen)}, Erfahrungswert fleXunite`),
    ohneTreffer(x) ? [b.schwellen.mindestensTage && zeile('Genug gelesen', `Ab ${anzahl(b.schwellen.mindestensTage, 'Tag', 'Tagen')}, Erfahrungswert fleXunite`), zeile('Schwere', `${SCHWERE[x.regel.schwere]}, falls es auftritt`)]
      : [zeile('Betroffen', betroffene(x)), voll && zeile('Gelesen', 'Ganzer gewählter Zeitraum auf allen gelesenen Systemen')],
    zeile('Lücken', x.status !== 'NichtAnwendbar' && x.grund))));
}
