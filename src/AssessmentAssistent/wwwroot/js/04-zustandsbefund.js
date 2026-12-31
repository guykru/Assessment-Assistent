'use strict';

// Zustand der Systeme beim Lesen: Platz, Uhrzeit, Neustart, Auslagerungsdatei. Immer ein Moment, nie ein Verlauf.

const PLATZ = ['zustand/System/FreiProzent', 'zustand/Andere/FreiProzent'], UHR = 'zustand/Uhr/Betrag';
const pfad = x => x.regel.pruefung.pfade[0];
const befundverweis = (regelId, text) => h('a', { href: `${location.hash.split('?')[0]}?${new URLSearchParams({ status: 'Abweichend', befund: regelId })}` }, text);

function lesezeit(z) {
  if (!z?.von) return '';
  const um = t => `${datum(t)} um ${t.slice(11, 16)}`;
  return z.von.slice(0, 16) === z.bis.slice(0, 16) ? `Gelesen am ${um(z.von)}, ein Moment und kein Verlauf.` : `Gelesen zwischen ${um(z.von)} und ${um(z.bis)}, je System ein Moment und kein Verlauf.`;
}

const uhrwort = s => s === 0 ? 'keine Abweichung' : `geht ${anzahl(Math.abs(s), 'Sekunde', 'Sekunden')} ${s < 0 ? 'nach' : 'vor'}`;

/** Platz je Laufwerk oder Abweichung der Uhr. Systeme mit gleichem Wert stehen in einer Zeile, die auffälligen zuoberst. */
function zustandstabelle(x) {
  const p = pfad(x), platz = PLATZ.includes(p), weitere = p === PLATZ[1], grenze = +x.regel.pruefung.sollwerte[0], rolle = new Map(x.einzeln.map(e => [e.system, e.rolle]));
  const mitRolle = new Set(rolle.values()).size > 1, soll = x.regel.erfahrungswert ? 'Soll, Erfahrungswert' : 'Soll';
  const zeilen = platz ? x.zustand.laufwerke.map(l => ({ ...l, schlecht: l.freiProzent < grenze, rang: l.freiProzent, gleich: [l.laufwerk, l.freiProzent] }))
    : x.zustand.uhren.map(u => ({ ...u, schlecht: Math.abs(u.sekunden) > grenze, rang: -Math.abs(u.sekunden), gleich: [u.sekunden] }));
  const gruppen = gruppiert(zeilen.sort((a, b) => a.rang - b.rang), z => JSON.stringify([z.gleich, mitRolle && rolle.get(z.system)])).map(([, g]) => g);
  const offen = gruppiert(x.einzeln.filter(e => e.status === 'NichtPruefbar' || e.status === 'NichtAnwendbar'), e => JSON.stringify([e.status, e.grund, mitRolle && e.rolle])).map(([, g]) => g);
  const namen = g => aufzaehlung(namensreihen([...new Set(g.map(e => e.system))]), 5), leer = platz ? (weitere ? ['–', '–'] : ['–']) : [];
  const frei = g => [h(g[0].schlecht ? 'b' : 'span', null, `${g[0].freiProzent} %`), new Set(g.map(l => `${l.freiMB} ${l.groesseMB}`)).size === 1 && `, ${speichermenge(g[0].freiMB / 1024, g[0].groesseMB / 1024)}`];
  const belegt = g => svg('svg', { class: `fuellstand${g[0].schlecht ? ' voll' : ''}`, height: 8, 'aria-hidden': 'true' }, svg('rect', { class: 'grund', width: '100%', height: 8, rx: 4 }), svg('rect', { width: `${100 - g[0].freiProzent}%`, height: 8, rx: 4 }));
  const tabelle = ereignistabelle('Zustand der Systeme', ['System', mitRolle && 'Rolle', weitere && 'Laufwerk', platz && 'Belegt', platz ? 'Frei' : 'Uhr', soll].filter(Boolean), [
    ...gruppen.map(g => ({ klasse: g[0].schlecht && 'betroffen', felder: [namen(g), ...(mitRolle ? [rolle.get(g[0].system)] : []), ...(weitere ? [g[0].laufwerk] : []),
      ...(platz ? [belegt(g), frei(g)] : [h(g[0].schlecht ? 'b' : 'span', null, uhrwort(g[0].sekunden))]), x.sollWorte] })),
    ...offen.map(g => ({ felder: [namen(g), ...(mitRolle ? [g[0].rolle] : []), ...leer, `${STATUS[g[0].status].toLowerCase()}: ${g[0].grund}`, x.sollWorte] })),
  ].map((z, i) => ({ ...z, versteckt: i >= ZEILEN_SOFORT })));
  tabelle.querySelector('table').classList.add('stapel');
  return tabelle;
}

function zustandsansicht(x) {
  const eigene = x.zustand && (PLATZ.includes(pfad(x)) || pfad(x) === UHR) && (x.zustand.laufwerke.length || x.zustand.uhren.length);
  return [h('p', { class: 'leise' }, lesezeit(x.zustand)),
    eigene ? [h('h3', null, 'Gelesen'), h('p', { class: 'leise' }, 'Betroffen: ', betroffene(x)), zustandstabelle(x), technisch(x)] : x.einzeln.length ? vergleichstabelle(x) : gelesenes(x),
    ereignisseDazu(x)];
}

/** Ereignisse, die auf denselben Systemen auftraten. */
const ereignisseDazu = x => x.zustandBei?.length > 0 && [h('h3', null, 'Hängt vielleicht zusammen'), h('ul', { class: 'hinweise' }, x.zustandBei.map(v => h('li', { class: 'offen' }, befundverweis(v.regelId, v.titel), ' trat auf einem Teil dieser Systeme oder auf allen auf. Möglicherweise beteiligt, nicht bewiesen.')))];

/** Bei Abstürzen und knappem Speicher: was an denselben Systemen auffiel, und ob es auch dort so ist, wo nichts geschah. */
function zustandshinweis(x) {
  const z = x.zustandsbezug;
  if (!z) return '';
  const wort = x.codeart === 'absturz' ? 'diesen Absturz' : 'diese Meldung', betroffen = [...new Set(z.hinweise.flatMap(n => n.betroffen.map(b => b.system)))].sort();
  const werte = n => n.betroffen.length === 1 ? null : aufzaehlung(n.betroffen.map(b => `${b.system} ${b.gelesen} %`), 5);
  const satz = n => n.platz ? (werte(n) ? `Laufwerk C hatte nur noch wenig Platz frei: ${werte(n)}. ` : `Laufwerk C hatte${betroffen.length > 1 ? ` auf ${n.betroffen[0].system}` : ''} nur noch ${n.betroffen[0].gelesen} % frei. `)
    : werte(n) ? `Die Auslagerungsdatei war seit dem letzten Start fast voll: ${werte(n)}. ` : `Die Auslagerungsdatei war${betroffen.length > 1 ? ` auf ${n.betroffen[0].system}` : ''} seit dem letzten Start bis ${n.betroffen[0].gelesen} % belegt. `;
  const vergleich = (n, was) => n.ohneEreignis === 0 ? `Ein Vergleich fehlt, kein ${system(x)} ohne ${wort} ist gelesen.`
    : n.auch === 0 ? `Auf ${n.ohneEreignis === 1 ? `dem einzigen ${system(x)}` : `den ${n.ohneEreignis} ${system(x)}n`} ohne ${wort} ist ${was} unauffällig.`
    : `${n.auch} von ${systeme(x, n.ohneEreignis)} ohne ${wort} ${n.auch === 1 ? 'ist' : 'sind'} ebenfalls auffällig${n.auch * 2 >= n.ohneEreignis ? ', das spricht eher gegen einen Zusammenhang' : ''}.`;
  const einig = new Set(z.hinweise.map(n => `${n.ohneEreignis} ${n.auch}`)).size === 1 && z.hinweise[0].auch === 0 || z.hinweise.every(n => n.ohneEreignis === 0);
  const vergleiche = einig ? vergleich(z.hinweise[0], z.hinweise.length > 1 ? 'beides' : 'das') : z.hinweise.map(n => `${z.hinweise.length > 1 ? `«${n.titel}»: ` : ''}${vergleich(n, 'das')}`).join(' ');
  return h('div', { class: 'verdacht' }, h('div', { class: 'warnung' }, 'Möglicherweise beteiligt, nicht bewiesen'), h('b', { class: 'gross' }, `Auffällig an ${betroffen.length > 3 ? systeme(x, betroffen.length) : aufzaehlung(betroffen)} beim Lesen`),
    h('ul', { class: 'hinweise' }, z.hinweise.map(n => h('li', { class: 'offen' }, satz(n), befundverweis(n.regelId, 'Befund ansehen'))),
      z.arbeitsspeicher.length > 0 && h('li', { class: 'keiner' }, `Der Arbeitsspeicher ist nicht überall gleich gross: ${z.arbeitsspeicher.map(g => `${g.gb} GB auf ${aufzaehlung(namensreihen(g.systeme), 5)}`).join('; ')}.`)),
    h('p', { class: 'leise klein' }, `${vergleiche} ${lesezeit(z)} Wie es im Moment ${x.codeart === 'absturz' ? 'des Absturzes' : 'der Meldung'} war, ist nicht bekannt.`));
}
