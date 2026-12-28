# Updates

Die App sucht nur auf Klick nach einer neuen Version. Sie liest dafür die öffentlichen Releases bei GitHub, prüft die Signatur jeder Datei und sichert vor der Installation die Akten. Einen Schlüssel oder ein Konto bei GitHub braucht das Gerät nicht. Wird das Repository wieder privat, finden installierte Apps keine Updates mehr.

## Einmalig: Signierschlüssel

Damit prüft jede installierte App, dass ein Update wirklich von hier stammt. Den privaten Teil sieht nur GitHub.

1. Im Terminal (auf dem Mac, unter Windows in «Git Bash»):

   ```
   openssl ecparam -genkey -name prime256v1 -noout -out update-schluessel.pem
   openssl ec -in update-schluessel.pem -pubout
   ```

2. Bei GitHub unter [Settings, Environments](https://github.com/guykru/Assessment-Assistent/settings/environments) «New environment» wählen, Name `release`. Dort:
   - «Required reviewers» einschalten und sich selbst eintragen. Die Signatur wartet dann auf die Freigabe.
   - Unter «Deployment branches and tags» «Selected branches and tags» wählen und die Regel `v*` für Tags hinzufügen.
   - «Add environment secret» wählen. Name `UPDATE_SIGNING_KEY`, Inhalt die ganze Datei `update-schluessel.pem`. Nicht als «Repository secret» ablegen: Das könnte jeder Ablauf in jedem Branch lesen.
3. Die Ausgabe des zweiten Befehls («BEGIN PUBLIC KEY») kommt nach `src/AssessmentAssistent/Updates/Vertrauen.cs`. Sie ist nicht geheim.
4. `update-schluessel.pem` im Passwortmanager ablegen und auf dem Gerät löschen. Die Datei nie verschicken und nie in einen Chat geben. Geht sie verloren, muss jede installierte App einmal von Hand erneuert werden.

## Einmalig: `main` schützen

Unter [Settings, Rules, Rulesets](https://github.com/guykru/Assessment-Assistent/settings/rules) zwei Regeln anlegen und einschalten:

1. «New branch ruleset» für den Default branch: «Restrict deletions», «Block force pushes», «Require a pull request before merging» und «Require status checks to pass» mit der Prüfung `test`.
2. «New tag ruleset» für `v*`: «Restrict creations», «Restrict updates» und «Restrict deletions», in der «Bypass list» nur sich selbst.

## Auf dem Mac nach dem ersten Herunterladen

Die App ist nicht bei Apple notarisiert. Solange sie die Markierung «aus dem Internet geladen» trägt, führt macOS sie aus einem temporären, schreibgeschützten Ordner aus, auch wenn sie in «Programme» liegt. Akten lassen sich so bearbeiten, Updates gehen nicht. Die App zeigt das unter «Einstellungen», «Updates».

1. Die App in den Ordner «Programme» ziehen.
2. `xattr -dr com.apple.quarantine "/Applications/Assessment Assistent.app"` im Terminal ausführen.
3. Die App neu öffnen. Sie ersetzt die laufende von selbst.

Offen: Der Befehl ist noch auf keinem echten Mac bestätigt.

## Vor jeder Version: Pakete und Abbilder erneuern

Was in ein Paket kommt, ist festgelegt: die Pakete von NuGet in `packages.lock.json`, die Abbilder von Microsoft im `Dockerfile` mit Prüfsumme. Sicherheitskorrekturen kommen deshalb nicht von selbst.

1. `dotnet list src/AssessmentAssistent package --vulnerable --include-transitive` zeigt bekannte Lücken. Version in der `.csproj` anheben, `dotnet restore tests/AssessmentAssistent.Tests`, beide `packages.lock.json` mit committen. PDFsharp bleibt auf 6.2.4.
2. `docker buildx imagetools inspect mcr.microsoft.com/dotnet/sdk:10.0` und dasselbe für `aspnet:10.0`. Den Wert neben «Digest» ins `Dockerfile` übernehmen.
3. WiX steht im Ablauf «Pakete» fest auf 5.0.2. Für solche Werkzeuge kennt .NET keine Datei mit Prüfsummen.

## Neue Version veröffentlichen

Nur nach Freigabe von Guy: ein Tag `v` mit drei Zahlen auf `main`, die erste ist `v0.2.0`. Tags mit `v0.1.` bricht der Ablauf ab: So heissen die Probebauten. Der Ablauf «Pakete» baut, prüft und signiert alle Dateien und veröffentlicht erst dann das Release.
