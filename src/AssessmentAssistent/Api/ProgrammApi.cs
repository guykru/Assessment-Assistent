using AssessmentAssistent.Akten;
using AssessmentAssistent.Start;
using AssessmentAssistent.Updates;

namespace AssessmentAssistent.Api;

public static class ProgrammApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/zustand", (HttpContext ctx, string? anfrage, Datenbank db, Umgebung umgebung, IInstallierer installierer, Zugang zugang) =>
            zugang.Stimmt(ctx.Request.Cookies[Zugang.Cookiename])
                ? new { bereit = true, demo = db.IstDemo, bestand = db.Kennung, app = Programm.Kennung, version = Programm.Version, umgebung.ImContainer, installierer.Temporaer }
                // Das liest der Starter, und jeder andere Benutzer dieses Geräts.
                : (object)new { app = Programm.Kennung, version = Programm.Version, umgebung.ImContainer, installierer.Temporaer, nachweis = anfrage is { Length: > 0 and <= 100 } ? zugang.Nachweis(anfrage) : null });
        app.MapPost("/api/beenden", (HttpContext ctx, Umgebung umgebung, IHostApplicationLifetime leben) =>
        {
            if (umgebung.ImContainer) throw new Abgelehnt(409, "Der Container lässt sich nur mit «docker compose stop» beenden.");
            // Erst nach der Antwort, sonst sieht die Seite einen Abbruch.
            ctx.Response.OnCompleted(() => { leben.StopApplication(); return Task.CompletedTask; });
            return Results.StatusCode(StatusCodes.Status202Accepted);
        });
    }
}
