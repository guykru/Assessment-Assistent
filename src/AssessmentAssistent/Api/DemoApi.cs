using AssessmentAssistent.Demo;

namespace AssessmentAssistent.Api;

public static class DemoApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/zustand", (DemoModus demo) => new { bereit = true, demo = demo.Aktiv });
        app.MapGet("/api/demo", (DemoModus demo) => new { demo.Aktiv, demo.Seit });
        app.MapPost("/api/demo/ein", (DemoModus demo) => { demo.Einschalten(); return Results.NoContent(); });
        app.MapPost("/api/demo/zurueck", (DemoModus demo) => { demo.Zuruecksetzen(); return Results.NoContent(); });
        app.MapPost("/api/demo/aus", (DemoModus demo) => { demo.Beenden(); return Results.NoContent(); });
    }
}
