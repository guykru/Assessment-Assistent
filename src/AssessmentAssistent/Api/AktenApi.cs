using AssessmentAssistent.Regeln;
using AssessmentAssistent.Akten;

namespace AssessmentAssistent.Api;

public sealed record AkteEingabe(string? Name);

public sealed record ZeitraumEingabe(int Tage);

public static class AktenApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/akten", (Aktenablage akten) => akten.Alle());
        app.MapGet("/api/akten/{id:long}", (long id, Aktenablage akten) => akten.Hole(id));
        app.MapPost("/api/akten", (AkteEingabe eingabe, Aktenablage akten) =>
        {
            var akte = akten.Anlegen(eingabe.Name ?? "");
            return Results.Created($"/api/akten/{akte.Id}", akte);
        });
        app.MapPut("/api/akten/{id:long}/zeitraum", (long id, ZeitraumEingabe eingabe, Aktenablage akten, Regelsatz satz) => { akten.SetzeZeitraum(id, eingabe.Tage, satz); return Results.NoContent(); });
        app.MapPut("/api/akten/{id:long}", (long id, AkteEingabe eingabe, Aktenablage akten) => akten.Umbenennen(id, eingabe.Name ?? ""));
        app.MapDelete("/api/akten/{id:long}", (long id, Aktenablage akten) =>
        {
            akten.Loeschen(id);
            return Results.NoContent();
        });
    }
}
