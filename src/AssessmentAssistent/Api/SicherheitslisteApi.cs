using AssessmentAssistent.Akten;
using AssessmentAssistent.Demo;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;

namespace AssessmentAssistent.Api;

public static class SicherheitslisteApi
{
    public static void Einbinden(WebApplication app)
    {
        // Im Demo-Modus nennt der Regelsatz die erfundene Liste
        app.MapGet("/api/sicherheitsliste", (Regelsatz satz, Einstellungen einstellungen) => Listenstand.Aus(satz.Programme!, einstellungen.Grenzwerte().ListeTage));
        app.MapPost("/api/sicherheitsliste", (Listenablage ablage, DemoModus demo, Einstellungen einstellungen, CancellationToken ct) =>
            demo.Aktiv ? throw new Abgelehnt(409, "Im Demo-Modus lässt sich keine Liste laden.") : ablage.Laden(einstellungen.Grenzwerte().ListeTage, ct));
    }
}
