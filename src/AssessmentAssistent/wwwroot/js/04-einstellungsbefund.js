'use strict';

// Ein Befund zu Einstellungen, Versionen, Konten oder Programmen: woher der Wert kommt, welche Systeme abweichen und was als Nächstes zu tun ist

const HERKUNFT = { Richtlinie: 'Richtlinie', Mdm: 'Intune', Lokal: 'lokal oder Standard', Standard: 'nicht gesetzt', Offen: 'offen', NichtGelesen: 'nicht gelesen' };
const AUFWAND = { Klein: 'klein', Mittel: 'mittel', Gross: 'gross' };
const KONTEN_SOFORT = 10;

const eigenerText = x => x.massnahme !== x.regel.massnahme;

/** Ereignisse haben keinen Aufwand. Sie stehen in ihrer Schwere bei «mittel», damit sie weder vorne noch hinten untergehen. */
const aufwandrang = x => Object.keys(AUFWAND).indexOf(x.regel.aufwand ?? 'Mittel');
const nachWirkung = (x, y) => RANG.indexOf(x.regel.schwere) - RANG.indexOf(y.regel.schwere) || aufwandrang(x) - aufwandrang(y) || y.betroffen - x.betroffen || (x.regel.id < y.regel.id ? -1 : 1);

/** «CTX-W001 bis CTX-W005» für drei oder mehr aufeinanderfolgende Nummern */
function namensreihen(namen) {
  const teile = [], zerlegt = n => /^(.*?)(\d+)$/.exec(n);
  for (const n of namen) {
    const letzte = teile.at(-1), a = letzte && zerlegt(letzte.at(-1)), z = zerlegt(n);
    if (a && z && a[1] === z[1] && a[2].length === z[2].length && +z[2] === +a[2] + 1) letzte.push(n);
    else teile.push([n]);
  }
  return teile.flatMap(t => t.length > 2 ? [`${t[0]} bis ${t.at(-1)}`] : t);
}

const guillemets = namen => aufzaehlung(namen.map(n => `«${n}»`), 5);
const gpoName = (namen, mehr, eine) => namen.length === 1 ? `Die Gruppenrichtlinie «${namen[0]}» ${eine}` : `Die Gruppenrichtlinien ${guillemets(namen)} ${mehr}`;

/** Was zu den Gruppenrichtlinien gelesen ist. Ob eine davon wirkt, steht nur da, wenn die Systeme es selbst nennen. */
function gruppenrichtlinien(k, auch) {
  if (!k.richtlinienGelesen) return [['keiner', `Gruppenrichtlinien sind nicht gelesen. Im Modus «Verwaltungsserver» lassen sie sich dazuwählen, dann stehen hier ihre Namen.${auch ? ` ${auch}` : ''}`]];
  if (!k.gruppenrichtlinien.length) return [['keiner', `Keine gelesene Gruppenrichtlinie setzt diese Einstellung.${k.lueckenhaft ? ' Einzelne Richtlinien waren nicht lesbar.' : ''}${auch ? ` ${auch}` : ''}`]];
  if (k.wirkung) return [wirkungssatz(k), auch && !wirksame(k).length && ['keiner', auch]];
  return [['', gpoName(k.gruppenrichtlinien, 'setzen diese Einstellung.', 'setzt diese Einstellung.')],
    ['keiner', `Ob sie auf diesen Systemen ${k.gruppenrichtlinien.length === 1 ? 'wirkt' : 'wirken'}, ist nicht gelesen.${auch ? ` ${auch}` : ''}`]];
}

/** Nur wenn alle betroffenen Systeme Auskunft geben, darf dort «keine wirkt» stehen. */
const wirksame = k => (k.wirkung ?? []).filter(w => w.systeme.length > 0);
function wirkungssatz(k) {
  const da = wirksame(k), unbekannt = k.wirkung[0].unbekannt;
  if (da.length === 1) return ['', `Ändern Sie «${da[0].name}». ${da[0].systeme.length === 1 ? `Windows hat sie auf ${da[0].systeme[0]} angewendet.` : `Windows hat sie auf ${da[0].systeme.length} betroffenen Systemen angewendet.`}`];
  if (da.length > 1) return ['', 'Mehrere dieser Richtlinien wirken auf betroffene Systeme. Welche gewinnt, zeigt «gpresult /h».'];
  return ['offen', unbekannt.length ? `Auf den Systemen mit Angaben wirkt keine davon. ${aufzaehlung(unbekannt, 5)} ${unbekannt.length === 1 ? 'nennt' : 'nennen'} die angewendeten Richtlinien nicht.` : 'Keine davon wirkt auf den betroffenen Systemen.'];
}
/** Für den Weg «Gruppenrichtlinie» der Anleitung: Wirkt genau eine, ist sie die richtige. Sonst zuerst nachsehen. */
function richtlinienweg(k) {
  const da = wirksame(k);
  if (da.length === 1) return `«${da[0].name}» anpassen. Windows hat sie auf ${aufzaehlung(namensreihen(da[0].systeme), 5)} angewendet.`;
  const namen = da.length ? da.map(w => w.name) : k.gruppenrichtlinien;
  return `Gelesen, dass ${guillemets(namen)} diese Einstellung ${namen.length === 1 ? 'setzt' : 'setzen'}. Zuerst mit «gpresult /h» bestätigen, ${namen.length === 1 ? 'dass die Richtlinie auf dem System wirkt' : 'welche auf dem System gewinnt'}.`;
}
function wirkungstabelle(k) {
  if (!k?.wirkung) return '';
  const auf = w => [w.systeme.length ? aufzaehlung(namensreihen(w.systeme), 5) : w.unbekannt.length ? '' : 'keinem betroffenen System', w.unbekannt.length > 0 && h('span', { class: 'leise' }, `${w.systeme.length ? ', ' : ''}nicht bekannt bei ${aufzaehlung(namensreihen(w.unbekannt), 5)}`)];
  return ereignistabelle('Gruppenrichtlinien', ['Gruppenrichtlinie mit dieser Einstellung', 'Wirkt auf'], [...k.wirkung].sort((a, b) => b.systeme.length - a.systeme.length).map(w => ({ klasse: w.systeme.length > 0 && 'betroffen', felder: [w.name, auf(w)] })));
}

/** Regeln zu Listen: Gemeldet werden Einträge, nicht ein Wert. */
const IST_AUSSCHLUSS = p => ['Fehlt', 'FehltMuster', 'NurMuster'].includes(p.vergleich);

const AUCH_RICHTLINIE = 'Möglich sind auch Configuration Manager oder Defender for Endpoint.';

function herkunftskasten(x) {
  const k = x.herkunft;
  if (!k) return '';
  const arten = k.orte.map(o => o.art), office = x.regel.bereich === 'fslogix', ausschluss = IST_AUSSCHLUSS(x.regel.pruefung), wo = o => aufzaehlung(namensreihen(o.systeme), 5), auf = o => o.eintraege.length ? `${aufzaehlung(o.eintraege, 5)}: auf ${wo(o)}` : `Auf ${wo(o)}`;
  const satz = {
    Richtlinie: o => ['', office ? `${wo(o)}: Der Wert steht am Ort für Richtlinien. Dort landet er auch, wenn ihn jemand nach Anleitung von Microsoft von Hand setzt.` : `${auf(o)} per Richtlinie gesetzt.`],
    Mdm: o => ['', `${auf(o)} über Intune gesetzt. Möglich ist auch Configuration Manager mit Anbindung an Intune.`],
    Lokal: o => ['', `${auf(o)} setzt weder eine Richtlinie noch Intune den Wert. Er ist lokal eingestellt, zum Beispiel im Image oder mit PowerShell${ausschluss ? '' : ', oder Standard von Windows'}.`],
    Standard: o => ['', `Auf ${wo(o)} ist nichts eingestellt. Es gilt der Standard des Herstellers.`],
    Offen: o => ['offen', office ? `${wo(o)}: Gruppenrichtlinie, Image und Handarbeit schreiben an denselben Ort. Woher der Wert kommt, ist dort nicht zu erkennen.` : `Auf ${wo(o)} ist keine Richtlinie gefunden. Wie diese Einstellung bei Intune heisst, ist nicht belegt.`],
    NichtGelesen: o => ['offen', `${wo(o)}: Dieser Stand sagt nicht, ob eine Richtlinie den Wert setzt. Mit Sammler 1.12 oder neuer neu lesen.`],
  };
  const titel = arten.length > 1 ? 'Nicht überall gleich' : {
    Richtlinie: office ? 'Am Ort für Richtlinien gesetzt' : 'Per Richtlinie verteilt', Mdm: 'Über Intune verteilt', Lokal: 'Weder Richtlinie noch Intune', Standard: 'Nirgends eingestellt',
    Offen: k.gruppenrichtlinien.length ? 'Eine Gruppenrichtlinie setzt diese Einstellung' : k.richtlinienGelesen ? 'Keine gelesene Gruppenrichtlinie setzt diese Einstellung' : 'Der Ort des Werts verrät es nicht', NichtGelesen: 'Herkunft nicht gelesen',
  }[arten[0]];
  const offen = arten.every(a => a === 'Offen' || a === 'NichtGelesen'), nurAlt = arten.every(a => a === 'NichtGelesen');
  const nichtAngekommen = arten.every(a => a === 'Standard' || a === 'Lokal') && k.gruppenrichtlinien.length > 0;
  const hinweise = [...k.orte.map(o => satz[o.art](o)),
    arten.includes('Richtlinie') && arten.includes('Mdm') && ['keiner', 'Setzen beide denselben Wert, hat die Gruppenrichtlinie laut Microsoft Vorrang vor Intune.'],
    ...(nichtAngekommen && wirksame(k).length ? [['offen', `${gpoName(wirksame(k).map(w => w.name), 'sind', 'ist')} laut Windows angewendet, der Wert stammt aber nicht daraus. Mit «gpresult /h» nachsehen.`]]
      : nichtAngekommen ? [['offen', `${gpoName(k.gruppenrichtlinien, 'setzen diese Einstellung, sind', 'setzt diese Einstellung, ist')} auf diesen Systemen aber nicht angekommen.`]]
      : nurAlt && !k.gruppenrichtlinien.length ? [] : gruppenrichtlinien(k, arten.includes('Richtlinie') && !office && AUCH_RICHTLINIE)),
    k.bleibtStehen && ['offen', 'Der Wert kann auch von einer früheren Richtlinie stammen. Laut Microsoft bleibt er stehen, wenn sie entfernt wird.']];
  const eindeutig = hinweise.filter(z => z && z[1] !== `${titel}.`);
  return kasten(offen ? 'Herkunft offen' : 'Woher der Wert kommt', titel, eindeutig, offen);
}

/** Systeme mit gleichem Ergebnis stehen in einer Zeile, die abweichenden zuoberst. */
function vergleichstabelle(x) {
  const p = x.regel.pruefung, ausschluss = IST_AUSSCHLUSS(p), herkunft = e => (x.herkunft?.orte ?? []).filter(o => o.systeme.includes(e.system)).map(o => ausschluss && o.art === 'Lokal' ? 'lokal' : HERKUNFT[o.art]).join(' und ');
  const mitHerkunft = x.herkunft?.orte.length > 0 && (x.regel.bereich === 'defender' || x.herkunft.orte.length > 1), mitRolle = x.einzeln.some(e => e.rolle === 'Server') && x.einzeln.some(e => e.rolle === 'Worker');
  const wert = e => e.status === 'Abweichend' ? h('b', null, e.gelesenWorte || 'nicht gesetzt') : e.status === 'Erfuellt' ? e.gelesenWorte || (ausschluss ? 'kein solcher Eintrag' : 'nicht gesetzt') : `${STATUS[e.status].toLowerCase()}: ${e.grund || e.gelesenWorte}`;
  const gruppen = new Map();
  for (const e of x.einzeln) {
    const schluessel = JSON.stringify([e.status, e.gelesen, e.grund, mitRolle && e.rolle, e.status === 'Abweichend' && herkunft(e)]);
    gruppen.set(schluessel, [...(gruppen.get(schluessel) ?? []), e]);
  }
  const rang = ['Abweichend', 'NichtPruefbar', 'Erfuellt', 'NichtAnwendbar'];
  const zeilen = [...gruppen.values()].sort(([a], [b]) => rang.indexOf(a.status) - rang.indexOf(b.status) || (a.rolle ?? '').localeCompare(b.rolle ?? '') * -1);
  const namen = g => { const reihen = namensreihen(g.map(e => e.system)); return reihen.length <= 5 ? reihen.join(', ') : [`${g.length} Systeme`, h('details', null, h('summary', null, 'Namen anzeigen'), reihen.join(', '))]; };
  return [h('h3', null, 'Vergleich der Systeme'), h('p', null, x.regel.bereich === 'zustand' ? 'Geprüft: ' : 'Einstellung: ', h('b', null, kurzname(x))), h('p', { class: 'leise' }, 'Betroffen: ', betroffene(x)),
    ereignistabelle('Vergleich der Systeme', ['System', mitRolle && 'Rolle', 'Gelesen', !ausschluss && (x.regel.erfahrungswert ? 'Soll, Erfahrungswert' : 'Soll'), mitHerkunft && 'Herkunft'].filter(Boolean),
      zeilen.map((g, i) => ({ versteckt: i >= ZEILEN_SOFORT, klasse: g[0].status === 'Abweichend' && 'betroffen',
        felder: [namen(g), ...(mitRolle ? [g[0].rolle] : []), wert(g[0]), ...(ausschluss ? [] : [x.sollWorte]), ...(mitHerkunft ? [g[0].status === 'Abweichend' ? herkunft(g[0]) : '–'] : [])] }))),
    ausschluss && h('p', { class: 'leise klein' }, `Soll: ${x.sollWorte}`), technisch(x)];
}

const nenntKonten = x => x.einzelheiten?.length > 0 && x.weitereBefunde !== null && x.weitereBefunde !== undefined;

/** Auffällige Konten zuerst: Wer in mehreren Befunden steht, ist am dringendsten. */
function kontenansicht(x, b) {
  const andere = konto => x.weitereBefunde[konto] ?? [];
  const link = id => { const ziel = b.befunde.find(y => y.regel.id === id); return h('div', null, h('a', { href: `${location.hash.split('?')[0]}?${new URLSearchParams({ status: 'Abweichend', befund: id })}` }, ziel ? `${ziel.titel} (${id})` : id)); };
  const zeilen = [...x.einzelheiten].sort((p, q) => andere(q).length - andere(p).length), fehlen = x.einzelheitenGesamt - x.einzelheiten.length;
  const gruppe = x.regel.einzelheiten.startsWith('ad/Gruppen/') || x.regel.bereich === 'entra';
  return [kasten('Ursache nicht belegbar', anzahl(x.einzelheitenGesamt, 'Konto betroffen', 'Konten betroffen'),
    [['keiner', gruppe ? 'Das Verzeichnis nennt die Mitglieder, aber nicht, wer sie warum aufgenommen hat.' : 'Das Verzeichnis nennt den Zustand der Konten, aber nicht, wie es dazu kam.'],
      Object.keys(x.weitereBefunde).length > 0 && ['', `${anzahl(Object.keys(x.weitereBefunde).length, 'Konto steht', 'Konten stehen')} auch in anderen Befunden. Mit ${Object.keys(x.weitereBefunde).length === 1 ? 'ihm' : 'ihnen'} beginnen.`]], true),
  h('h3', null, 'Betroffene Konten'),
  ereignistabelle('Betroffene Konten', ['Konto', 'Weitere Befunde'], zeilen.map((k, i) => ({ versteckt: i >= KONTEN_SOFORT, klasse: andere(k).length > 0 && 'betroffen', felder: [k, andere(k).length ? andere(k).map(link) : 'keine'] }))),
  fehlen > 0 && h('p', { class: 'leise' }, `und ${fehlen} weitere, die das ZIP nicht nennt`)];
}

/** Ist eine Gruppenrichtlinie bekannt, zuerst prüfen, ob sie wirkt. Sonst ändert jemand die falsche. */
function ersterSchritt(x) {
  const k = x.herkunft, ort = k?.orte.find(o => ['Richtlinie', 'Offen'].includes(o.art));
  const da = k ? wirksame(k) : [];
  if (ort && da.length === 1) return [`Die Gruppenrichtlinie «${da[0].name}» anpassen, nicht den einzelnen Wert auf dem System.`];
  if (k?.wirkung && !da.length && !k.wirkung[0].unbekannt.length) return false;
  return ort && k.gruppenrichtlinien.length > 0 && [`Auf ${ort.systeme[0]} mit «gpresult /h» bestätigen, dass ${guillemets(k.gruppenrichtlinien)} ${k.gruppenrichtlinien.length === 1 ? 'wirkt' : 'wirken'}.`];
}

/** Mit einer Anleitung stehen Schritte, Risiko und Prüfbefehl dort. */
const eigeneMassnahme = x => eigenerText(x) && [h('h3', null, 'Massnahme'), h('p', null, x.massnahme)];

/** Bewertungen von früher kennen keine Schritte. Dort bleibt die Massnahme. */
function schritteansicht(x) {
  const r = x.regel;
  if (!r.schritte?.length) return [h('h3', null, 'Massnahme'), h('p', null, x.massnahme)];
  const schritte = [...(ersterSchritt(x) || []), ...r.schritte];
  const ausRegel = [schrittliste(schritte), h('p', { class: 'leise klein' }, `Was gilt: ${r.programm ? 'Hersteller' : r.erfahrungswert ? 'Microsoft, Grenze fleXunite' : 'Microsoft'}. Reihenfolge und Aufwand: Erfahrungswert fleXunite`)];
  return [h('h3', null, x.status === 'Abweichend' ? 'Nächste Schritte' : 'Falls es abweicht'), eigenerText(x) ? [h('p', null, x.massnahme), h('details', null, h('summary', null, 'Schritte aus der Regel'), ausRegel)] : ausRegel,
    r.risiko && [h('h3', null, 'Risiko der Änderung'), h('p', null, r.risiko)],
    r.pruefbefehl && [h('h3', null, 'Danach prüfen'), h('p', null, h('code', { class: 'befehl' }, r.pruefbefehl)), h('p', { class: 'leise klein' }, 'Der Befehl liest nur.')]];
}

function einstellungsansicht(x, b) {
  const vergleich = ['defender', 'fslogix', 'version'].includes(x.regel.bereich) && x.einzeln.length > 0;
  return h('div', { class: 'ereignis' }, x.regel.bereich === 'zustand' ? zustandsansicht(x) : x.regel.bereich === 'verbindung' ? verbindungsansicht(x) : vergleich ? [herkunftskasten(x), wirkungstabelle(x.herkunft), vergleichstabelle(x)] : [nenntKonten(x) && kontenansicht(x, b), gelesenes(x, b)],
    x.fortschritt ? eigeneMassnahme(x) : schritteansicht(x), h('h3', null, 'Warum wichtig'), h('p', null, x.begruendung));
}
