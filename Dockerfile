# Assessment Assistent als Container: App und SQLite, kein zweiter Dienst. Anleitung: docker/LIESMICH.md
# Bau: docker build -t assessment-assistent:aktuell .

# Die Prüfsummen halten die Abbilder fest, vor jeder Version erneuern, siehe docs/UPDATES.md.
# Übersetzt immer auf dem Bau-Rechner, auch für eine andere Architektur.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0@sha256:20ea3ff66cb468380b277c332b64cf816a385e44179a11f43fbd9385de4b0f60 AS bau
ARG TARGETARCH
ARG VERSION=0.0.0
WORKDIR /quelle
COPY src/AssessmentAssistent/AssessmentAssistent.csproj src/AssessmentAssistent/packages.lock.json src/AssessmentAssistent/
RUN dotnet restore src/AssessmentAssistent -a $TARGETARCH --locked-mode
COPY src/ src/
COPY regeln/ regeln/
COPY listen/ listen/
COPY anleitungen/ anleitungen/
COPY demo/ demo/
COPY sammler/ sammler/
RUN dotnet publish src/AssessmentAssistent --no-restore -c Release -a $TARGETARCH --self-contained false -p:Version=$VERSION -o /app \
    # Diese Marke öffnet die App für alle Adressen des Containers, siehe Start/Umgebung.cs.
    && touch /app/im-container \
    && mkdir /daten

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:482bca7e7729e4a3231f67968b91a9ae167943e8d9f1c9b3e8f4ec0216c3afeb
ARG VERSION=0.0.0
LABEL org.opencontainers.image.title="Assessment Assistent" org.opencontainers.image.version="$VERSION"
WORKDIR /app
COPY --from=bau /app .
COPY --from=bau --chown=$APP_UID:$APP_UID --chmod=700 /daten /data
ENV Datenordner=/data
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "AssessmentAssistent.dll", "dienst"]
