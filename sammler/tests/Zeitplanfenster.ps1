# Seiten des Zeitplans im Fenster, mit nachgestellten Elementen. Test-Sammler.ps1 lädt diese Datei. Alle Namen sind erfunden.
Set-Lage; $skriptort = $script:Skript; $laufwerk = ${function:Get-Laufwerksfehler}; $sidalt = ${function:Get-Kontosid}
function Get-Laufwerksfehler([string]$Ordner) { '' }
function Get-Kontosid([string]$Konto) { if ($Konto -eq 'MUSTER\svc-sammler$') { 'S-1-5-21-1-2-3-1150' } else { '' } }
function Plan-Fenster([hashtable]$Anders, [string]$Ordner) {
    if (-not $Ordner) { $Ordner = New-Testordner; Set-Content -LiteralPath (Join-Path $Ordner 'Sammler.ps1') -Value 'x' }
    $script:Skript = Join-Path $Ordner 'Sammler.ps1'
    $a = @{ Modus = 'Verwaltungsserver'; Tage = 14; Worker = @(); Systeme = @(@{ Name = 'CTX-W002'; Adresse = 'ctx-w002.geheim.test'; System = ''; Rolle = 'Worker'; Gruppe = ''; Hinweis = ''; Bestaetigt = $true }); Dieser = $false; DeliveryController = 'ddc01'; Containerfreigabe = ''; ActiveDirectory = $true; Gruppenrichtlinien = $false; Zielordner = $Ordner }
    if ($Anders) { foreach ($k in $Anders.Keys) { $a[$k] = $Anders[$k] } }
    Show-Fenster $a; $Ordner
}
function Sichtbar([string[]]$Namen) { @($Namen | Where-Object { (Teil $_).Visibility -ne 'Visible' }).Count -eq 0 }
function Verborgen([string[]]$Namen) { @($Namen | Where-Object { (Teil $_).Visibility -ne 'Collapsed' }).Count -eq 0 }
$env:USERDOMAIN = 'MUSTER'; $null = Get-Aufgabenrufe

$o = Plan-Fenster
Pruefe "Zeitplanfenster: Zeile «aus», einrichten ($((Teil 'PlanStand').Text))" ((Teil 'PlanStand').Text -eq 'aus' -and (Teil 'PlanOeffnen').Content -eq 'einrichten' -and (Teil 'PlanOeffnen').Visibility -eq 'Visible')
Klick 'PlanOeffnen'
Pruefe 'Zeitplanfenster: Seite zum Einrichten' ((Teil 'Titel').Text -eq 'Zeitplan einrichten' -and (Teil 'Untertitel').Text -match 'auf CTX-W001, ohne Rückfrage' -and (Teil 'PlanMeinText').Text -match 'MUSTER\\erika\.muster' -and (Teil 'PlanMeinText').Text -match 'nicht schliessen' -and (Sichtbar 'PlanInhalt', 'PlanEinrichten', 'PlanEin', 'PlanDarf', 'Zurueck', 'Untertitel') -and (Verborgen 'PlanAktiv', 'Auswahl', 'Inhalt', 'Geprueft', 'Starten', 'VorabPruefen', 'Abbrechen', 'PlanAendern'))
Pruefe 'Zeitplanfenster: Vorschlag Montag bis Freitag, 20:00, Dienstkonto, Häkchen offen' ((@($script:Wochentage | Where-Object { (Teil "Plan$($_.Kurz)").IsChecked } | ForEach-Object { $_.Kurz }) -join ',') -eq 'Mo,Di,Mi,Do,Fr' -and (Teil 'PlanAnzahl').Text -eq '5-mal pro Woche' -and (Teil 'PlanUhrzeit').Text -eq '20:00' -and (Teil 'PlanDienst').IsChecked -and -not (Teil 'PlanMein').IsChecked -and (Teil 'PlanKonto').Text -eq 'MUSTER\' -and -not (Teil 'PlanDarf').IsChecked -and -not (Teil 'PlanEin').IsEnabled)
Pruefe "Zeitplanfenster: was gelesen wird ($((Teil 'PlanAuswahl').Text), $($script:Auftrag.ActiveDirectory), $((Teil 'Verzeichnis').IsChecked))" ((Teil 'PlanAuswahl').Text -eq '1 Worker, Citrix, Active Directory' -and (Teil 'PlanAuswahlText').Text -match 'letzten 14 Tage' -and (Teil 'PlanBisher').Visibility -eq 'Collapsed')
Pruefe 'Zeitplanfenster: verspricht nicht «Ändert nichts»' ((Teil 'Zusagesatz').Text -match '^Legt nur die eigene Aufgabe an' -and (Teil 'Zusagesatz').Text -notmatch 'Ändert nichts')
(Teil 'PlanFr').IsChecked = $false; Klick 'PlanFr'; $vier = (Teil 'PlanAnzahl').Text; foreach ($t in 'Di', 'Mi', 'Do') { (Teil "Plan$t").IsChecked = $false; Klick "Plan$t" }
Pruefe 'Zeitplanfenster: zählt die Tage' ($vier -eq '4-mal pro Woche' -and (Teil 'PlanAnzahl').Text -eq 'einmal pro Woche')
(Teil 'PlanDarf').IsChecked = $true; Klick 'PlanDarf' 'Checked'; $an = (Teil 'PlanEin').IsEnabled; (Teil 'PlanKonto').Text = 'MUSTER\svc-falsch$'; Klick 'PlanKonto' 'LostFocus'; $falsch = (Teil 'PlanSchutz').Text; Klick 'PlanEin'
Pruefe 'Zeitplanfenster: unbekanntes Konto wird gemeldet, es entsteht nichts' ($an -and $falsch -match 'nicht gefunden' -and (Teil 'Meldung').Text -match 'nicht gefunden' -and @(Get-Aufgabenrufe).Count -eq 0)
(Teil 'PlanKonto').Text = ' MUSTER\svc-sammler$ '; Klick 'PlanKonto' 'LostFocus'; $schutztext = (Teil 'PlanSchutz').Text; (Teil 'PlanUhrzeit').Text = '7.30'; Klick 'PlanEin'
Pruefe "Zeitplanfenster: eingeschaltet, Übersicht ($((Teil 'Untertitel').Text), $((Teil 'Meldung').Text))" ($schutztext -match '^Geschützt' -and "$(Get-Aufgabenrufe)" -match '^Register' -and (Teil 'Titel').Text -eq 'Zeitplan ist eingeschaltet' -and (Teil 'Untertitel').Text -eq 'Montag um 07:30, nächster Lauf am Dienstag, 12.01.2027.' -and (Sichtbar 'PlanAktiv', 'PlanAendern', 'Zurueck') -and (Verborgen 'PlanEinrichten', 'PlanEin', 'PlanDarf'))
Pruefe 'Zeitplanfenster: Übersicht nennt Auswahl, Konto und Ablage' ((Teil 'PlanGelesen').Text -eq '1 Worker, Citrix, Active Directory' -and (Teil 'PlanKontotext').Text -eq 'MUSTER\svc-sammler$' -and (Teil 'PlanAblage').Text -eq $o -and (Teil 'PlanZip').Text -eq 'Noch keine ZIP.' -and (Teil 'PlanLetzter').Text -eq 'Noch keiner')
Set-Content -LiteralPath (Join-Path $o 'MGMT-01_2027-01-05.zip') -Value 'x'; Set-Content -LiteralPath (Join-Path $o 'MGMT-01_2027-01-04_200011.zip') -Value 'x'; Set-Content -LiteralPath (Join-Path $o 'fleXunite-Sammler-1.25.zip') -Value 'x'
Klick 'PlanJetzt'
Pruefe 'Zeitplanfenster: läuft, der Knopf fragt den Stand ab, statt nochmals zu starten' ("$(Get-Aufgabenrufe)" -match '^Start' -and (Teil 'PlanLetzter').Text -eq 'Läuft gerade' -and (Teil 'PlanJetzt').Content -eq 'Stand aktualisieren')
Pruefe "Zeitplanfenster: Anzahl und Alter der ZIP ($((Teil 'PlanZip').Text))" ((Teil 'PlanZip').Text -match '^2 ZIP, zusammen .+ MB\. Das älteste ist vom 04\.01\.2027\.')
(Get-Lage 'Aufgabe').State = 'Ready'; Klick 'PlanJetzt'
Pruefe 'Zeitplanfenster: Stand aktualisiert ohne zweiten Start' (@(Get-Aufgabenrufe).Count -eq 0 -and (Teil 'PlanJetzt').Content -eq 'Jetzt einmal laufen lassen')
Klick 'PlanZeigen'; $p = @(Get-Prozesse); Pruefe 'Zeitplanfenster: öffnet die Ablage' ($p[0].Argumente -match [regex]::Escape($o))

Klick 'PlanAendern'
Pruefe 'Zeitplanfenster: «ändern» behält Tag, Zeit und Konto' ((Teil 'Titel').Text -eq 'Zeitplan ändern' -and (Teil 'PlanMo').IsChecked -and -not (Teil 'PlanDi').IsChecked -and (Teil 'PlanUhrzeit').Text -eq '07:30' -and (Teil 'PlanKonto').Text -eq 'MUSTER\svc-sammler$' -and (Teil 'PlanDienst').IsChecked -and -not (Teil 'PlanEin').IsEnabled -and (Teil 'PlanBisher').Visibility -eq 'Collapsed')
Klick 'Zurueck'
Pruefe "Zeitplanfenster: zurück zur Startseite ($((Teil 'PlanStand').Text))" ((Teil 'PlanStand').Text -eq 'Montag um 07:30' -and (Teil 'PlanOeffnen').Content -eq 'ansehen' -and (Teil 'Titel').Text -match '^Das wird' -and (Sichtbar 'Auswahl', 'Inhalt', 'Geprueft', 'Starten', 'VorabPruefen', 'Abbrechen') -and (Verborgen 'PlanInhalt', 'PlanEin', 'PlanDarf', 'PlanAendern', 'Zurueck', 'Untertitel', 'Fusstext') -and (Teil 'Zusagesatz').Text -match '^Ändert nichts')
(Teil 'Controller').Text = ''; Klick 'Controller' 'TextChanged'; Klick 'PlanOeffnen'; $anzeige = (Teil 'PlanGelesen').Text; Klick 'PlanAendern'
Pruefe 'Zeitplanfenster: geänderte Auswahl ist sichtbar, die bisherige einen Klick entfernt' ($anzeige -match 'Citrix' -and (Teil 'PlanAuswahl').Text -eq '1 Worker, Active Directory' -and (Teil 'PlanAuswahlText').Text -match 'Bisher im Zeitplan: 1 Worker, Citrix, Active Directory' -and (Teil 'PlanBisher').Visibility -eq 'Visible')
Klick 'PlanBisher'
Pruefe 'Zeitplanfenster: bisherige Auswahl übernommen' ((Teil 'PlanAuswahl').Text -eq '1 Worker, Citrix, Active Directory' -and (Teil 'PlanBisher').Visibility -eq 'Collapsed' -and (Teil 'Controller').Text -eq 'ddc01' -and (Teil 'PlanEinrichten').Visibility -eq 'Visible' -and (Teil 'VorabPruefen').Visibility -eq 'Collapsed')
(Teil 'PlanDienst').IsChecked = $false; (Teil 'PlanMein').IsChecked = $true; Klick 'PlanMein' 'Checked'; Klick 'PlanEin'
Pruefe 'Zeitplanfenster: mein Konto' ((Get-Lage 'Aufgabe').Principal.LogonType -eq 'Interactive' -and (Teil 'PlanKontotext').Text -match '^MUSTER\\erika\.muster, nur solange')

# Ohne Angaben gestartet: Die Auswahl des Zeitplans steht im Fenster, sonst ginge sie beim Ändern verloren
$null = Plan-Fenster @{ Modus = ''; Systeme = @(); DeliveryController = ''; ActiveDirectory = $null; Gruppenrichtlinien = $null } $o
Pruefe 'Zeitplanfenster: ohne Angaben gilt die Auswahl des Zeitplans' ($script:Auftrag.Modus -eq 'Verwaltungsserver' -and (Teil 'SystemeText').Text -eq '1 Worker' -and (Teil 'Controller').Text -eq 'ddc01')
$null = Plan-Fenster @{ Systeme = @(); DeliveryController = '' } $o; Klick 'PlanOeffnen'; Klick 'PlanAendern'
Pruefe 'Zeitplanfenster: nichts gewählt, dann gilt beim Ändern die bisherige Auswahl' ((Teil 'PlanAuswahl').Text -eq '1 Worker, Citrix, Active Directory')
$neu = Plan-Fenster; Klick 'PlanOeffnen'
Pruefe 'Zeitplanfenster: Zeitplan in einem anderen Ordner' ((Teil 'PlanNotiz').Text -match [regex]::Escape($o) -and (Teil 'PlanNotiz').Text -match 'ändern')
$null = Get-Aufgabenrufe; Klick 'PlanWeg'
Pruefe 'Zeitplanfenster: entfernt' ("$(Get-Aufgabenrufe)" -match '^Unregister' -and (Teil 'PlanStand').Text -eq 'aus' -and (Teil 'Meldung').Text -match 'entfernt' -and (Teil 'Auswahl').Visibility -eq 'Visible')

# Neustart als Administrator nennt nur Namen: Rolle und Adresse kommen aus dem Zeitplan zurück
$o = Plan-Fenster; $null = Save-Zeitplan $script:Auftrag @('Mo') '20:00' '' $o
$null = Plan-Fenster @{ Systeme = @(Get-Handsysteme @('CTX-W002', 'NEU01')) } $o; $s = $script:Auftrag.Systeme
Pruefe "Zeitplanfenster: nach dem Neustart bleibt der Worker ein Worker ($((Teil 'SystemeText').Text))" ($s.Count -eq 2 -and $s[0].Rolle -eq 'Worker' -and $s[0].Adresse -eq 'ctx-w002.geheim.test' -and $s[0].Bestaetigt -and $s[1].Name -eq 'NEU01' -and $s[1].Rolle -eq 'Server')
# Plan ohne Systeme: Änderungen im Fenster bleiben beim Ändern stehen
$leer = @{ Modus = ''; Systeme = @(); DeliveryController = ''; ActiveDirectory = $null; Gruppenrichtlinien = $null }
$o = Plan-Fenster @{ Systeme = @() }; $null = Save-Zeitplan $script:Auftrag @('Mo') '20:00' '' $o; $null = Plan-Fenster $leer $o
(Teil 'Controller').Text = 'ddc02'; Klick 'Controller' 'TextChanged'; Klick 'PlanOeffnen'; Klick 'PlanAendern'
Pruefe "Zeitplanfenster: Plan ohne Systeme, geänderter Controller bleibt ($((Teil 'Controller').Text))" ((Teil 'Controller').Text -eq 'ddc02' -and (Teil 'PlanBisher').Visibility -eq 'Visible')
$o = Plan-Fenster @{ Systeme = @(); DeliveryController = ''; Dieser = $true }; $null = Save-Zeitplan $script:Auftrag @('Mo') '20:00' '' $o; $null = Plan-Fenster $leer $o
$war = (Teil 'Dieser').IsChecked; (Teil 'Dieser').IsChecked = $false; Klick 'Dieser' 'Unchecked'; Klick 'PlanOeffnen'; Klick 'PlanAendern'
Pruefe "Zeitplanfenster: «dieser Server» lässt sich abwählen ($((Teil 'PlanAuswahl').Text))" ($war -and (Teil 'PlanAuswahl').Text -eq 'Active Directory')
# Aufgabe von Hand gelöscht, die Datei liegt noch da
Set-Lage; $null = Plan-Fenster $leer $o
Pruefe 'Zeitplanfenster: ohne Aufgabe zählt eine übrige Datei nicht' ($script:Auftrag.Modus -eq 'Worker' -and -not (Teil 'Dieser').IsChecked)
# Der Schutz kann später verloren gehen
$o = Plan-Fenster; $null = Save-Zeitplan $script:Auftrag @('Mo') '20:00' '' $o; Set-Lage @{ Aufgabe = (Get-Lage 'Aufgabe'); Rechte = @{ $o = 'O:BAG:BAD:PAI(A;OICI;FA;;;BA)(A;OICI;0x1301bf;;;BU)' } }; $null = Plan-Fenster @{} $o; $text = (Teil 'PlanHinweis').Text; Klick 'PlanOeffnen'
Pruefe "Zeitplanfenster: Ordner nicht mehr geschützt, sichtbar auf beiden Seiten ($text)" ($text -match 'nicht mehr geschützt' -and (Teil 'PlanNotiz').Text -match 'nicht mehr geschützt.*Benutzer' -and (Teil 'PlanNotiz').Foreground -eq '#FFBA4A')
Set-Lage @{ Aufgabe = (Get-Lage 'Aufgabe') }; $null = New-Item -ItemType Directory -Path (Join-Path $o 'Sammler-Arbeit_x'); $null = Plan-Fenster @{} $o; Klick 'PlanOeffnen'
Pruefe 'Zeitplanfenster: Rest eines abgebrochenen Laufs' ((Teil 'PlanNotiz').Text -match 'Sammler-Arbeit_' -and (Teil 'PlanNotiz').Text -notmatch 'geschützt')
# Inzwischen hat jemand die Aufgabe durch eine fremde ersetzt
$null = Get-Aufgabenrufe; $eigen = Get-Lage 'Aufgabe'; Set-Lage @{ Aufgabe = (New-Objekt @{ State = 'Ready'; Actions = @(New-Objekt @{ Execute = 'C:\x.exe'; Arguments = '' }); Triggers = @(); Principal = $null }) }; Klick 'PlanJetzt'
Pruefe 'Zeitplanfenster: startet nie eine fremde Aufgabe' (@(Get-Aufgabenrufe).Count -eq 0)
Set-Lage @{ Aufgabe = $eigen }; $null = Plan-Fenster @{} $o; Klick 'PlanOeffnen'; (Get-Lage 'Aufgabe').State = 'Running'; Klick 'PlanWeg'
Pruefe "Zeitplanfenster: während eines Laufs entfernt ($((Teil 'Meldung').Text))" ((Teil 'Meldung').Text -match 'noch' -and (Teil 'PlanStand').Text -eq 'aus'); $null = Get-Aufgabenrufe

# Was nicht geht
$o = Plan-Fenster; Set-Lage @{ Rechte = @{ $o = 'O:BAG:BAD:PAI(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;OICI;0x1301bf;;;BU)' } }; Klick 'PlanOeffnen'; (Teil 'PlanDienst').IsChecked = $false; (Teil 'PlanMein').IsChecked = $true; Klick 'PlanMein' 'Checked'
$text = (Teil 'PlanSchutz').Text; (Teil 'PlanDarf').IsChecked = $true; Klick 'PlanDarf' 'Checked'; Klick 'PlanEin'
Pruefe 'Zeitplanfenster: ungeschützter Ordner' ($text -match 'Benutzer' -and (Teil 'Meldung').Text -match 'Benutzer' -and @(Get-Aufgabenrufe).Count -eq 0 -and (Teil 'PlanEinrichten').Visibility -eq 'Visible')
foreach ($t in $script:Wochentage) { (Teil "Plan$($t.Kurz)").IsChecked = $false }; Klick 'PlanMo'; Klick 'PlanEin'
Pruefe 'Zeitplanfenster: kein Tag' ((Teil 'PlanAnzahl').Text -eq 'kein Tag gewählt' -and (Teil 'Meldung').Text -match 'Wochentag')
Set-Lage; $null = Plan-Fenster @{ Systeme = @(); DeliveryController = ''; ActiveDirectory = $false }; Klick 'PlanOeffnen'
Pruefe 'Zeitplanfenster: ohne Auswahl bleibt die Startseite mit dem Grund' ((Teil 'Meldung').Text -match 'mindestens einen Bereich' -and (Teil 'Auswahl').Visibility -ne 'Collapsed')
Set-Lage @{ Admin = $false }; $null = Plan-Fenster; $null = Get-Prozesse; $text = (Teil 'PlanStand').Text; Klick 'PlanOeffnen'; $p = @(Get-Prozesse)
Pruefe 'Zeitplanfenster: ohne Administratorrechte nicht «aus», sondern Neustart' ($text -notmatch '^aus' -and $text -match 'Administrator' -and $p.Count -eq 1 -and $p[0].Verb -eq 'RunAs' -and $script:Fenster.Offen -eq $false)
Set-Lage @{ Aufgabe = (New-Objekt @{ State = 'Ready'; Actions = @(New-Objekt @{ Execute = 'C:\x.exe'; Arguments = '' }); Triggers = @(); Principal = $null }) }; $null = Plan-Fenster
Pruefe 'Zeitplanfenster: fremde Aufgabe' ((Teil 'PlanOeffnen').Visibility -eq 'Collapsed' -and (Teil 'PlanHinweis').Text -match 'nicht vom Sammler')
Set-Lage; $o = Plan-Fenster; $null = Save-Zeitplan $script:Auftrag @('Mo', 'Di', 'Mi', 'Do', 'Fr') '20:00' '' $o; $null = Start-Geplant $o; Set-Lage @{ Aufgabe = (Get-Lage 'Aufgabe'); Info = @{ LastRunTime = (Get-Date).AddDays(1); LastTaskResult = 2147943785 } }; $null = Plan-Fenster @{} $o
Pruefe "Zeitplanfenster: gescheiterter Lauf steht schon auf der Startseite ($((Teil 'PlanHinweis').Text))" ((Teil 'PlanStand').Text -eq 'Montag bis Freitag um 20:00' -and (Teil 'PlanHinweis').Text -match 'gescheitert')
Set-Content -LiteralPath (Join-Path $o 'zeitplan.json') -Value 'x'; $null = Plan-Fenster @{} $o; Klick 'PlanOeffnen'; $text = (Teil 'PlanGelesen').Text; Klick 'PlanAendern'
Pruefe 'Zeitplanfenster: kaputte Datei lässt sich neu einrichten' ($text -match 'ungültig' -and (Teil 'PlanAuswahl').Text -eq '1 Worker, Citrix, Active Directory')
(Get-Lage 'Aufgabe').State = 'Disabled'; $null = Plan-Fenster @{} $o; Klick 'PlanOeffnen'
Pruefe 'Zeitplanfenster: in der Aufgabenplanung deaktiviert' ((Teil 'Titel').Text -eq 'Zeitplan ist deaktiviert')
Pruefe 'Zeitplanfenster: Wochentage als Text' ((Get-Tagetext @('Mo', 'Mi')) -eq 'Montag und Mittwoch' -and (Get-Tagetext @('Mo', 'Di', 'Fr')) -eq 'Montag, Dienstag und Freitag' -and (Get-Tagetext @('Mo', 'Di', 'Mi', 'Do', 'Fr', 'Sa', 'So')) -eq 'Täglich' -and (Get-Tagetext @('Sa', 'So')) -eq 'Samstag und Sonntag')

$script:Skript = $skriptort; Set-Item -Path function:Get-Laufwerksfehler -Value $laufwerk; Set-Item -Path function:Get-Kontosid -Value $sidalt; Set-Lage
