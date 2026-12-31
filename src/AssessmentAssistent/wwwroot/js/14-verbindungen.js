'use strict';

// Was die Worker beim Lesen erreichten: Tabelle unter «Systeme», eigene Ansicht der Befunde und Hinweis bei Ereignissen

const ZIELART = { Controller: 'Delivery Controller', Domaene: 'Domänencontroller', Profil: 'Profilfreigabe' };
const PORTNAME = { 88: 'Kerberos', 389: 'LDAP', 3268: 'globaler Katalog' };
const dauer = ms => `${ms < 1 ? 'unter 1' : Math.floor(ms)}\u00A0ms`;

function zielzeile(z) {
  const zeit = z.millisekunden === null ? '' : dauer(z.millisekunden), ports = z.geschlossen.map(p => PORTNAME[p] ? `${p} (${PORTNAME[p]})` : p);
  const langsam = z.auffaellig && z.stand === 'Erreichbar' && !z.andererStandort;
  return h('div', { class: 'ziel' }, z.stand === 'Erreichbar' ? [h('span', { class: langsam ? 'warnung' : 'gut' }, langsam ? '! ' : '✓ '), z.name, ' ', langsam ? h('b', { class: 'warnung' }, zeit) : h('span', { class: 'leise' }, zeit)]
    : z.stand === 'NichtErreichbar' ? [h('b', { class: 'warnung' }, `${z.name} ${ports.length === 0 ? 'nicht gefunden' : ports.length < z.ports.length ? `nur teilweise erreichbar, Port ${ports.join(', ')} ist zu` : 'nicht erreichbar'}`)]
    : h('span', { class: 'leise' }, `${z.name} nicht geprüft: ${z.grund}`),
    z.andererStandort && h('div', { class: 'klein warnung' }, `anderer Standort: ${z.andererStandort}`));
}

/** Worker mit gleichem Bild stehen in einer Zeile, die auffälligen zuoberst. */
function verbindungskarte(v, id) {
  const gemessen = v.worker.filter(w => w.ziele.length), rahmen = (...inhalt) => h('section', { class: 'karte breit', 'aria-label': 'Verbindungen der Worker' }, h('h2', null, 'Verbindungen der Worker'), inhalt);
  if (!v.worker.length) return '';
  if (!gemessen.length) return rahmen(h('p', { class: 'leise meldung' }, `Nicht gemessen: ${[...new Set(v.worker.map(w => w.grund || 'kein Ziel eingetragen'))].join('. ')}.`));
  const arten = Object.keys(ZIELART).filter(a => gemessen.some(w => w.ziele.some(z => z.art === a)));
  const bild = w => JSON.stringify([w.grund, w.ziele.map(z => [z.art, z.name, z.stand, z.geschlossen, z.grund, z.andererStandort, z.millisekunden === null ? null : dauer(z.millisekunden)])]);
  const rang = w => !w.ziele.length ? 2 : w.ziele.some(z => z.auffaellig) ? 0 : 1;
  const gruppen = gruppiert(v.worker, bild).map(([, g]) => g).sort((a, b) => rang(a[0]) - rang(b[0]));
  const zelle = (w, art) => {
    const ziele = w.ziele.filter(z => z.art === art);
    return ziele.length ? ziele.map(zielzeile) : h('span', { class: 'leise' }, w.ziele.length ? '–' : `nicht gemessen: ${w.grund}`);
  };
  const tabelle = ereignistabelle('Verbindungen der Worker', ['Worker', ...arten.map(a => ZIELART[a])], gruppen.map((g, i) => ({ versteckt: i >= ZEILEN_SOFORT, klasse: rang(g[0]) === 0 && 'betroffen',
    felder: [aufzaehlung(namensreihen(g.map(w => w.system)), 5), ...arten.map(a => zelle(g[0], a))] })));
  return rahmen(h('p', { class: 'leise klein' }, `${lesezeit(v)} Mittlerer Wert aus drei Messungen, wie lange der Aufbau der Verbindung dauert. Ob die Rechte reichen, prüft der Sammler nicht.`), tabelle,
    v.befunde.length > 0 && [h('h3', null, 'Was daran auffällt'), h('ul', { class: 'auffaellig' }, v.befunde.map(b => h('li', null, schwere(b.schwere), ' ', `${b.titel}: ${aufzaehlung(namensreihen(b.systeme), 5)}.${b.erfahrungswert ? ' Grenze: Erfahrungswert fleXunite.' : ''}${b.akzeptiert ? ' Bewusst akzeptiert.' : ''} `,
      h('a', { href: befundadresse(id, { befund: b.regelId }), 'aria-label': `Befund «${b.titel}» ansehen` }, 'Befund ansehen'))))]);
}

/** Befund zu einer Verbindung: je Worker das Ziel, um das es geht. */
function verbindungsansicht(x) {
  const mitWert = x.regel.pruefung.pfade[0].endsWith('/Millisekunden');
  const wert = e => e.status === 'Abweichend' && e.einzelheiten?.length ? `${e.einzelheiten.join('; ')}${mitWert ? `: ${e.gelesenWorte}` : ''}` : e.status === 'Abweichend' || e.status === 'Erfuellt' ? e.gelesenWorte : `${STATUS[e.status].toLowerCase()}: ${e.grund}`;
  const rang = { Abweichend: 0, NichtPruefbar: 1, Erfuellt: 2, NichtAnwendbar: 3 };
  const gruppen = gruppiert(x.einzeln, e => JSON.stringify([e.status, wert(e)])).map(([, g]) => g).sort((a, b) => rang[a[0].status] - rang[b[0].status]);
  return [h('h3', null, 'Gemessen'), x.status === 'Abweichend' && h('p', { class: 'leise' }, 'Betroffen: ', betroffene(x)),
    ereignistabelle('Verbindungen', ['Worker', 'Beim Lesen', x.regel.erfahrungswert ? 'Soll, Erfahrungswert' : 'Soll'], gruppen.map((g, i) => ({ versteckt: i >= ZEILEN_SOFORT, klasse: g[0].status === 'Abweichend' && 'betroffen',
      felder: [aufzaehlung(namensreihen(g.map(e => e.system)), 5), wert(g[0]), x.sollWorte] }))),
    h('p', { class: 'klein' }, 'Ein Moment, kein Verlauf. ', h('a', { href: location.hash.split('?')[0].replace(/\/befunde$/, '/systeme') }, 'Alle Verbindungen ansehen')), technisch(x), ereignisseDazu(x)];
}

/** Bei Ereignissen zur Registrierung und zur Domäne: Was denselben Workern beim Lesen fehlte. */
const verbindungshinweis = x => x.verbindungsbezug?.length > 0 && h('div', { class: 'verdacht' }, h('div', { class: 'warnung' }, 'Möglicherweise beteiligt, nicht bewiesen'), h('b', { class: 'gross' }, 'Beim Lesen fehlte eine Verbindung'),
  h('ul', { class: 'hinweise' }, x.verbindungsbezug.map(v => h('li', { class: 'offen' }, `${v.titel}: ${aufzaehlung(namensreihen(v.systeme), 5)}. `, befundverweis(v.regelId, 'Befund ansehen')))));
