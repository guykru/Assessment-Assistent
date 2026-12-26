using AssessmentAssistent.Akten;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Api;

public static class ProgrammApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/zustand", (Datenbank db, Umgebung umgebung) =>
            new { bereit = true, demo = db.IstDemo, bestand = db.Kennung, app = Programm.Kennung, version = Programm.Version, umgebung.ImContainer });
        app.MapPost("/api/beenden", (HttpContext ctx, Umgebung umgebung, IHostApplicationLifetime leben) =>
        {
            if (umgebung.ImContainer) throw new Abgelehnt(409, "Der Container lässt sich nur mit «docker compose stop» beenden.");
            // Erst nach der Antwort, sonst sieht die Seite einen Abbruch.
            ctx.Response.OnCompleted(() => { leben.StopApplication(); return Task.CompletedTask; });
            return Results.StatusCode(StatusCodes.Status202Accepted);
        });
    }
}
