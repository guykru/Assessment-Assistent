'use strict';

async function seiteSammler() {
  const s = await api('sammler');
  const ort = h('div', { class: 'meldung' });
  const signiert = s.signatur === 'KundeSigniert';
  return h('div', null, h('h1', null, 'Sammler bereitstellen'),
    h('p', { class: 'leise meldung' }, 'Der Kunde startet den Sammler selbst. Er liest nur, ändert nichts und überträgt keine gesammelten Daten. Einzige Ausnahme ist seine eigene geplante Aufgabe, nur auf Klick des Kunden.'),
    h('section', { class: 'karte schmal' },
      h('div', { class: 'reihe' }, h('h2', null, 'Paket'), h('span', { class: 'dehnen' }), h('span', { class: 'leise' }, `Version ${s.version}`)),
      h('p', { class: 'meldung' }, signiert ? 'Kunde signiert selbst. ' : 'Unsigniert mit Prüfsumme. ', h('a', { href: '#/einstellungen' }, 'Ändern')),
      h('p', { class: 'leise klein' }, signiert ? 'Enthält Sammler.ps1, die Startdatei, eine Kurzanleitung und die Anleitung zum Signieren.'
        : 'Enthält Sammler.ps1, die Startdatei und eine Kurzanleitung.'),
      h('div', { class: 'reihe meldung' }, ladeknopf('sammler/paket', 'Paket herunterladen', 'haupt', ort)), ort),
    h('section', { class: 'karte schmal' }, h('h2', null, 'Prüfsumme (SHA-256) von Sammler.ps1'), h('pre', null, s.sha256),
      h('p', { class: 'leise klein meldung' }, 'Geben Sie die Prüfsumme auf einem anderen Weg weiter als das Paket, zum Beispiel am Telefon. Der Kunde vergleicht sie mit:'),
      h('pre', null, 'Get-FileHash .\\Sammler.ps1'),
      signiert && h('p', { class: 'leise klein meldung' }, 'Sie gilt vor dem Signieren. Danach ändert sie sich.')),
    h('section', { class: 'karte schmal' }, h('h2', null, 'Vor dem ersten Lauf'),
      h('p', { class: 'meldung' }, 'Der Kunde muss den Lauf schriftlich erlauben, auch auf Testsystemen.'),
      h('p', { class: 'meldung' }, 'Für die Seite «Betrieb» startet er den Sammler zusätzlich auf einem Verwaltungsserver. Dort liest der Sammler auch Active Directory. Alle vier Angaben sind freiwillig:'),
      h('ul', null, h('li', null, 'Delivery Controller. Nötig ist in Citrix die Rolle «Read Only Administrator».'),
        h('li', null, 'Freigabe der FSLogix-Container. Nötig ist Leserecht auf die Freigabe und alle Ordner darin.'),
        h('li', null, 'Active Directory, vorausgewählt. Der Kunde kann es abwählen. Die Abfragen können wie ein Angriff aussehen und einen Alarm auslösen. Der Kunde informiert vorher sein Sicherheitsteam.'),
        h('li', null, 'Gruppenrichtlinien, nicht vorausgewählt. Die App nennt damit, welche Richtlinie eine Einstellung von Defender oder FSLogix setzt.'))),
    h('section', { class: 'karte schmal' }, h('h2', null, 'Server und Worker zentral lesen'),
      h('p', { class: 'meldung' }, 'Vom Verwaltungsserver aus liest der Sammler auf Wunsch auch andere Server und Worker. Er schlägt sie aus Active Directory und vom Delivery Controller vor, der Kunde wählt aus. Der Kunde bereitet drei Dinge vor:'),
      h('ul', null, h('li', null, 'WinRM auf diesen Systemen und Port 5985 in der Firewall. Windows Server hat es ab Werk eingeschaltet.'),
        h('li', null, 'Ein Domänenkonto mit Administratorrechten auf diesen Systemen. Ein Domänen-Admin ist nicht nötig.'),
        h('li', null, 'Eine Meldung an das Sicherheitsteam. Viele Anmeldungen in kurzer Zeit können einen Alarm auslösen.')),
      h('p', { class: 'meldung' }, 'Mit «Vorab prüfen» sieht der Kunde vor dem Lesen, welche Systeme nicht antworten und wo ein Recht fehlt.'),
      h('p', { class: 'leise klein meldung' }, 'Auf den Systemen entstehen Einträge im Ereignisprotokoll wie bei jeder Anmeldung. Protokolliert Windows dort Skripte, steht auch der Text des Sammlers darin. Die Computernamen stehen im ZIP.')),
    h('section', { class: 'karte schmal' }, h('h2', null, 'Nach Zeitplan lesen'),
      h('p', { class: 'meldung' }, 'Auf Wunsch liest der Sammler auf dem Verwaltungsserver regelmässig von selbst, zum Beispiel Montag bis Freitag um 20:00. Ab Werk ist das aus. Der Kunde richtet es im Fenster des Sammlers ein, Wochentage und Uhrzeit sind frei. Dafür legt der Sammler eine Aufgabe in der Aufgabenplanung und die Datei «zeitplan.json» an. Der Kunde bereitet drei Dinge vor:'),
      h('ul', null, h('li', null, 'Einen Ordner, in dem nur Administratoren etwas ändern können. Sonst schaltet der Sammler den Zeitplan nicht ein. Die Befehle stehen in der Kurzanleitung.'),
        h('li', null, 'Ein verwaltetes Dienstkonto (gMSA) mit dem Recht «Anmelden als Stapelverarbeitungsauftrag» und denselben Rechten auf den Systemen wie eine Person. Zum Ausprobieren genügt das eigene Konto, solange es angemeldet ist.'),
        h('li', null, 'Eine Meldung an das Sicherheitsteam. Jeder Lauf erzeugt Anmeldungen auf allen Systemen.')),
      h('p', { class: 'meldung' }, 'Importieren Sie alle ZIPs der Abende in dieselbe Akte, auch mehrere auf einmal. Die Ereignisse zählen über die Abende zusammen, höchstens 30 Tage zurück. Alles andere gilt vom neusten Abend.'), h('p', { class: 'meldung' }, 'Werden die Protokolle jede Nacht gelöscht, liest der Sammler am besten täglich und kurz davor.'),
      h('p', { class: 'leise klein meldung' }, 'Jeder Lauf legt ein ZIP ab, auch mit Kontonamen. Alte löscht der Sammler nie, das macht der Kunde von Hand.')),
    h('section', { class: 'karte schmal' }, h('h2', null, 'Für Active Directory und Entra ID'),
      h('p', { class: 'meldung' }, 'Bei beiden stehen ', h('b', null, 'Kontonamen im ZIP und im vollen Bericht'), '. Die schriftliche Erlaubnis des Kunden muss das nennen.'),
      h('p', { class: 'meldung' }, 'Entra ID liest der Sammler an einem Gerät mit Internet und dem Modul «Microsoft.Graph.Authentication» ab Version 2. Der Kunde bereitet zwei Dinge vor:'),
      h('ul', null, h('li', null, 'Ein Konto mit der Rolle «Globaler Leser».'),
        h('li', null, 'Ein globaler Administrator stimmt drei Leserechten einmal für den Mandanten zu, mit dem Häkchen «Zustimmung im Namen Ihrer Organisation»:')),
      h('pre', null, 'Connect-MgGraph -Scopes User.Read, Policy.Read.All, RoleManagement.Read.Directory\nDisconnect-MgGraph'),
      h('p', { class: 'meldung' }, 'Freiwillig: Mit dem vierten Leserecht «Application.Read.All» prüft der Sammler auch, welche Anwendungen sich mit Geheimnissen oder lange gültigen Zertifikaten anmelden. Ohne das Recht bleiben nur diese zwei Regeln offen.'),
      h('p', { class: 'leise klein meldung' }, 'Die Zustimmung bleibt im Mandanten, bis der Kunde sie entfernt. Wie das geht, steht in der Kurzanleitung. Verlangt Microsoft bei der Anmeldung eine Genehmigung, fehlt sie noch: abbrechen und nachholen. Fehlt ein Recht, meldet der Sammler «nicht gelesen».')));
}

/** Teil der Einstellungen */
function bereichSignatur({ signatur }) {
  const ort = h('div');
  const wahl = (wert, text, hinweis) => h('label', { class: 'wahl' }, h('input', {
    type: 'radio', name: 'signatur', value: wert, checked: wert === signatur, disabled: wert === 'Zertifikat',
    change: () => versuche(ort, async () => {
      await api('einstellungen/signatur', 'PUT', { signatur: wert });
      ort.replaceChildren(h('p', { class: 'meldung', role: 'status' }, 'Gespeichert.'));
    }),
  }), h('span', { class: wert === 'Zertifikat' && 'leise' }, text, h('span', { class: 'leise klein' }, hinweis)));
  return h('section', { class: 'karte schmal' }, h('fieldset', null, h('legend', null, h('h2', null, 'Signatur des Sammlers')),
    wahl('Unsigniert', 'Unsigniert mit Prüfsumme', 'Startet nicht, wenn der Kunde nur signierte Skripte erlaubt'),
    wahl('KundeSigniert', 'Kunde signiert selbst', 'Paket mit Anleitung zum Signieren mit der PKI des Kunden'),
    wahl('Zertifikat', 'Zertifikat von fleXunite', 'Erst wählbar, wenn ein Zertifikat beschafft ist')), ort);
}
