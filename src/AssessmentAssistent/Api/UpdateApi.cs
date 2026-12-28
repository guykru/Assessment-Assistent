using AssessmentAssistent.Updates;

namespace AssessmentAssistent.Api;

public static class UpdateApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/updates", (Updatedienst updates) => updates.Stand());
        app.MapPost("/api/updates/suchen", async (Updatedienst updates, CancellationToken ct) => new { neu = await updates.Suchen(ct) });
        app.MapPost("/api/updates/aktualisieren", async (HttpContext ctx, Updatedienst updates, IHostApplicationLifetime leben, CancellationToken ct) =>
        {
            if (await updates.Aktualisieren(ct) is { } befehle) return Results.Ok(new { befehle });
            ctx.Response.OnCompleted(() => { leben.StopApplication(); return Task.CompletedTask; });
            return Results.StatusCode(StatusCodes.Status202Accepted);
        });
    }
}
