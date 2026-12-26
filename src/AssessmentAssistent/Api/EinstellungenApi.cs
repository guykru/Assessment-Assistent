using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;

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
        app.MapGet("/api/einstellungen/grenzwerte", (Einstellungen einstellungen) => einstellungen.Grenzwerte());
        app.MapPut("/api/einstellungen/grenzwerte", (Grenzwerte g, Einstellungen einstellungen) =>
        {
            einstellungen.SpeichereGrenzwerte(g);
            return Results.NoContent();
        });
    }
}
