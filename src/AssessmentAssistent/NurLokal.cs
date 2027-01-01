namespace AssessmentAssistent;

/// <summary>
/// Der Browser schickt den Zugang bei jeder Anfrage mit. Deshalb darf keine fremde Webseite im Browser des Beraters sie ansprechen:
/// weder über einen fremden Namen, der auf 127.0.0.1 zeigt, noch mit einem Formular oder Skript.
/// </summary>
public sealed class NurLokal(RequestDelegate weiter)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        var anfrage = ctx.Request;
        if (anfrage.Host.Host is not ("localhost" or "127.0.0.1"))
        {
            await Ablehnen(ctx, StatusCodes.Status400BadRequest, "Die App ist nur über 127.0.0.1 erreichbar.");
            return;
        }

        // Schon eine Ablehnung verriete einer fremden Seite, dass die App läuft. Ein abgebrochener Aufruf sieht aus wie ein freier Port.
        if (anfrage.Headers["Sec-Fetch-Site"] is [{ } ort, ..] && ort is not ("same-origin" or "none") && anfrage.Headers["Sec-Fetch-Mode"] != "navigate")
        {
            ctx.Abort();
            return;
        }

        var liest = HttpMethods.IsGet(anfrage.Method) || HttpMethods.IsHead(anfrage.Method);
        if (!liest && anfrage.Headers.Origin is [var herkunft, ..] && !EigeneSeite(herkunft, anfrage) && !Starterseite(herkunft, anfrage))
        {
            await Ablehnen(ctx, StatusCodes.Status403Forbidden, "Anfrage von einer fremden Seite abgelehnt.");
            return;
        }

        ctx.Response.Headers.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'";
        ctx.Response.Headers.XContentTypeOptions = "nosniff";
        ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
        ctx.Response.Headers.XFrameOptions = "DENY"; // Keine fremde Seite darf die App einrahmen und Klicks unterschieben
        // Antworten nennen Kunden und Konten. Sie dürfen nicht im Zwischenspeicher des Browsers liegen bleiben.
        if (anfrage.Path.StartsWithSegments("/api")) ctx.Response.Headers.CacheControl = "no-store";
        await weiter(ctx);
    }

    private static bool EigeneSeite(string? herkunft, HttpRequest anfrage) =>
        string.Equals(herkunft, $"{anfrage.Scheme}://{anfrage.Host.Value}", StringComparison.OrdinalIgnoreCase);

    /// <summary>Der Starter meldet den Browser mit einer Datei an. Dateien haben die Herkunft «null». Ohne den Code bewirkt die Anfrage nichts.</summary>
    private static bool Starterseite(string? herkunft, HttpRequest anfrage) => herkunft == "null" && anfrage.Path == "/api/zugang";

    private static Task Ablehnen(HttpContext ctx, int status, string fehler)
    {
        ctx.Response.StatusCode = status;
        return ctx.Response.WriteAsJsonAsync(new { fehler });
    }
}
