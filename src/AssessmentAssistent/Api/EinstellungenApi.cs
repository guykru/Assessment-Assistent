using AssessmentAssistent.Akten;

namespace AssessmentAssistent.Api;

public sealed record SchwellenEingabe(int MindestensWorker, int MindestensAnzahl);

public static class EinstellungenApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/einstellungen/schwellen", (Einstellungen einstellungen) => einstellungen.Lesen());
        app.MapPut("/api/einstellungen/schwellen", (SchwellenEingabe e, Einstellungen einstellungen) =>
        {
            einstellungen.Speichern(einstellungen.Lesen() with { MindestensWorker = e.MindestensWorker, MindestensAnzahl = e.MindestensAnzahl });
            return Results.NoContent();
        });
    }
}
