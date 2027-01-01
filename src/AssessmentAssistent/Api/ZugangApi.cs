using System.Text.RegularExpressions;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Api;

/// <summary>Lässt nur den Browser an die Akten, der den Code des eigenen Datenordners kennt.</summary>
public sealed class Zugangswache(RequestDelegate weiter, Zugang zugang, Zugangsseite seite)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        var pfad = ctx.Request.Path;
        var cookie = zugang.Stimmt(ctx.Request.Cookies[Zugang.Cookiename]);
        var vertraulich = pfad.StartsWithSegments("/api") || ctx.GetEndpoint() is not null;
        if (vertraulich ? zugang.StimmtSeite(ctx.Request) : cookie)
        {
            await weiter(ctx);
            return;
        }
        if (pfad.Equals("/api/zustand", StringComparison.OrdinalIgnoreCase) || pfad.Equals("/api/zugang", StringComparison.OrdinalIgnoreCase)
            || (pfad.Equals("/api/beenden", StringComparison.OrdinalIgnoreCase) && zugang.DarfBeenden(ctx.Request.Headers[Zugang.Kopfzeile])))
        {
            await weiter(ctx);
            return;
        }
        // Alles mit einer eigenen Antwort ist gesperrt, nicht nur bekannte Adressen: Neues ist so von Anfang an geschützt.
        if (vertraulich)
        {
            // Das Cookie allein genügt nicht. Ohne es zeigt die Startseite beim Neuladen den Weg zum Anmelden. Eine Adresse im Browser meldet niemanden ab.
            if (cookie && ctx.Request.Headers["Sec-Fetch-Mode"] != "navigate") ctx.Response.Cookies.Delete(Zugang.Cookiename, new() { Path = "/" });
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new { fehler = "Dieser Browser ist nicht mehr angemeldet. Bitte öffnen Sie die App neu.", zugang = true });
            return;
        }
        // Bilder, Schriften und Skripte enthalten nichts Vertrauliches. Sie stehen im öffentlichen Repository.
        if (pfad == "/" || pfad.Value!.EndsWith(".html", StringComparison.OrdinalIgnoreCase)) await seite.Zeige(StatusCodes.Status401Unauthorized).ExecuteAsync(ctx);
        else await weiter(ctx);
    }
}

public sealed class Zugangsseite(Umgebung umgebung, IWebHostEnvironment ort)
{
    public IResult Zeige(int status, bool falsch = false)
    {
        var text = File.ReadAllText(Path.Combine(ort.WebRootPath, "zugang.html"));
        foreach (var (teil, zeigen) in new[] { ("Geraet", !umgebung.ImContainer), ("Container", umgebung.ImContainer), ("Falsch", falsch) })
            text = Regex.Replace(text, $@"[ ]*<!-- {teil} -->\s*?\n(.*?)[ ]*<!-- /{teil} -->\s*?\n", zeigen ? "$1" : "", RegexOptions.Singleline);
        return new OhneSpeichern(Results.Content(text, "text/html; charset=utf-8", statusCode: status));
    }

    /// <summary>Sonst zeigte der Browser nach der Anmeldung noch einmal diese Seite.</summary>
    private sealed class OhneSpeichern(IResult seite) : IResult
    {
        public Task ExecuteAsync(HttpContext ctx)
        {
            ctx.Response.Headers.CacheControl = "no-store";
            return seite.ExecuteAsync(ctx);
        }
    }
}

public static class ZugangApi
{
    public static void Einbinden(WebApplication app) =>
        app.MapPost("/api/zugang", async (HttpContext ctx, Zugang zugang, Zugangsseite seite, Umgebung umgebung) =>
        {
            var code = ctx.Request.HasFormContentType ? (await ctx.Request.ReadFormAsync())["code"].ToString() : null;
            if (!zugang.StimmtCode(code)) return seite.Zeige(StatusCodes.Status403Forbidden, falsch: true);
            ctx.Response.Cookies.Append(Zugang.Cookiename, zugang.Cookiewert, new()
            {
                HttpOnly = true, SameSite = SameSiteMode.Lax, Path = "/",
                // Das Symbol meldet bei jedem Öffnen neu an. Der Container hat kein Symbol. Länger als 400 Tage behält kein Browser ein Cookie.
                MaxAge = umgebung.ImContainer ? TimeSpan.FromDays(400) : null,
            });
            // Eine Seite statt einer Weiterleitung: So kommt die nächste Anfrage von der App selbst und bringt das Cookie mit. Das Skript merkt sich den zweiten Wert.
            return Results.Content($"""<!doctype html><html lang="de-CH" data-seite="{zugang.Seitenwert}"><meta charset="utf-8"><title>Assessment Assistent</title><script src="/js/00-anmelden.js"></script></html>""", "text/html; charset=utf-8");
        });
}
