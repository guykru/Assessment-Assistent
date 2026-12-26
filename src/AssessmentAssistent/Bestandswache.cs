using AssessmentAssistent.Akten;

namespace AssessmentAssistent;

/// <summary>
/// Ein Fenster nennt mit jeder Anfrage den Datenbestand, aus dem seine Seite stammt. Wurde der Demo-Modus inzwischen in einem
/// anderen Fenster umgeschaltet, gilt die Anfrage nicht mehr: Dieselbe Nummer meint jetzt einen anderen Kunden.
/// </summary>
public sealed class Bestandswache(RequestDelegate weiter)
{
    public const string Kopfzeile = "X-Bestand";

    public async Task InvokeAsync(HttpContext ctx)
    {
        // Die Datenbank gehört zur Anfrage: Mit genau dieser arbeitet sie danach, auch wenn dazwischen umgeschaltet wird.
        if (ctx.Request.Headers[Kopfzeile] is [{ } bestand, ..] && bestand != ctx.RequestServices.GetRequiredService<Datenbank>().Kennung)
        {
            ctx.Response.StatusCode = StatusCodes.Status409Conflict;
            await ctx.Response.WriteAsJsonAsync(new { fehler = "Der Demo-Modus wurde in einem anderen Fenster umgeschaltet. Bitte laden Sie die Seite neu.", veraltet = true });
            return;
        }
        await weiter(ctx);
    }
}
