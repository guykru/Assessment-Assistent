using AssessmentAssistent.Demo;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Api;

public static class ProgrammApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/zustand", (DemoModus demo) => new { bereit = true, demo = demo.Aktiv, app = Programm.Kennung, version = Programm.Version });
        app.MapPost("/api/beenden", (HttpContext ctx, IHostApplicationLifetime leben) =>
        {
            // Erst nach der Antwort, sonst sieht die Seite einen Abbruch.
            ctx.Response.OnCompleted(() => { leben.StopApplication(); return Task.CompletedTask; });
            return Results.StatusCode(StatusCodes.Status202Accepted);
        });
    }
}
