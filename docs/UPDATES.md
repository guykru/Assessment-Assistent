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

## Neue Version veröffentlichen

Nur nach Freigabe von Guy: ein Tag `v` mit drei Zahlen auf `main`, zum Beispiel `v0.2.0`. Der Ablauf «Pakete» baut, prüft und signiert alle Dateien und veröffentlicht erst dann das Release.
