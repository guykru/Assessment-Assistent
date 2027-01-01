# Daten und Regeln des Demo-Modus

Alles hier ist erfunden: Firmen, Systeme, Werte, Versionsnummern und Regeln. Die Regeln sind Beispiele und nicht geprüft.
Ausserhalb des Demo-Modus lädt die App diesen Ordner nie.

`daten/*.json` beschreibt je Kunde die ZIP-Dateien des Sammlers. `Anders` nennt Werte, die nur auf einem System abweichen. `KiHinweise` sind von Hand geschriebene Beispiele, im Demo-Modus fragt die App keinen KI-Dienst.

`vorjahr-muster-ag.json` ist das frühere Assessment der Muster AG für den Vergleich.

`programme.yaml` und `sicherheitsliste.json` ersetzen im Demo-Modus die Produkte und die geladene Sicherheitsliste. Kennungen beginnen mit `CVE-0000-`, die gibt es im echten Verzeichnis nicht.
