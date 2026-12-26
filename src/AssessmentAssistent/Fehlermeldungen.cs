namespace AssessmentAssistent;

/// <summary>Macht aus einer abgelehnten Eingabe eine Antwort, die die Oberfläche anzeigen kann.</summary>
public sealed class Fehlermeldungen(RequestDelegate weiter)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await weiter(ctx);
        }
        catch (Abgelehnt e) when (!ctx.Response.HasStarted)
        {
            ctx.Response.StatusCode = e.Status;
            await ctx.Response.WriteAsJsonAsync<object>(e.Ersetzt is null ? new { fehler = e.Message } : new { fehler = e.Message, ersetzt = e.Ersetzt });
        }
        catch (BadHttpRequestException e) when (!ctx.Response.HasStarted)
        {
            ctx.Response.StatusCode = e.StatusCode;
            var fehler = e.StatusCode == StatusCodes.Status413PayloadTooLarge ? "Die Datei ist zu gross." : "Die Anfrage ist ungültig.";
            await ctx.Response.WriteAsJsonAsync(new { fehler });
        }
    }
}
