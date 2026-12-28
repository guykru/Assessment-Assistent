# Updates

Die App sucht nur auf Klick nach einer neuen Version. Sie liest dafür die öffentlichen Releases bei GitHub, prüft die Signatur jeder Datei und sichert vor der Installation die Akten. Einen Schlüssel oder ein Konto bei GitHub braucht das Gerät nicht. Wird das Repository wieder privat, finden installierte Apps keine Updates mehr.

## Einmalig: Signierschlüssel

Damit prüft jede installierte App, dass ein Update wirklich von hier stammt. Den privaten Teil sieht nur GitHub.

1. Im Terminal (auf dem Mac, unter Windows in «Git Bash»):

   ```
   openssl ecparam -genkey -name prime256v1 -noout -out update-schluessel.pem
   openssl ec -in update-schluessel.pem -pubout
   ```

2. Bei GitHub unter [Settings, Secrets and variables, Actions](https://github.com/guykru/Assessment-Assistent/settings/secrets/actions) «New repository secret» wählen. Name `UPDATE_SIGNING_KEY`, Inhalt die ganze Datei `update-schluessel.pem`.
3. Die Ausgabe des zweiten Befehls («BEGIN PUBLIC KEY») kommt nach `src/AssessmentAssistent/Updates/Vertrauen.cs`. Sie ist nicht geheim.
4. `update-schluessel.pem` im Passwortmanager ablegen und auf dem Gerät löschen. Die Datei nie verschicken und nie in einen Chat geben. Geht sie verloren, muss jede installierte App einmal von Hand erneuert werden.

## Auf dem Mac nach dem ersten Herunterladen

Die App ist nicht bei Apple notarisiert. Solange sie die Markierung «aus dem Internet geladen» trägt, führt macOS sie aus einem temporären, schreibgeschützten Ordner aus, auch wenn sie in «Programme» liegt. Akten lassen sich so bearbeiten, Updates gehen nicht. Die App zeigt das unter «Einstellungen», «Updates».

1. Die App in den Ordner «Programme» ziehen.
2. `xattr -dr com.apple.quarantine "/Applications/Assessment Assistent.app"` im Terminal ausführen.
3. Die App neu öffnen. Sie ersetzt die laufende von selbst.

Offen: Der Befehl ist noch auf keinem echten Mac bestätigt.

## Neue Version veröffentlichen

Nur nach Freigabe von Guy: ein Tag `v` mit drei Zahlen auf `main`, die erste ist `v0.2.0`. Tags mit `v0.1.` bricht der Ablauf ab: So heissen die Probebauten. Der Ablauf «Pakete» baut, prüft und signiert alle Dateien und veröffentlicht erst dann das Release.
