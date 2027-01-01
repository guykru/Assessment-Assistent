using Microsoft.Data.Sqlite;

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
            await ctx.Response.WriteAsJsonAsync<object>(e.Rueckfrage ? new { fehler = e.Message, rueckfrage = e.Message } : e.Ersetzt is null ? new { fehler = e.Message } : new { fehler = e.Message, ersetzt = e.Ersetzt, aelter = e.Aelter });
        }
        catch (BadHttpRequestException e) when (!ctx.Response.HasStarted)
        {
            ctx.Response.StatusCode = e.StatusCode;
            var fehler = e.StatusCode == StatusCodes.Status413PayloadTooLarge ? "Die Datei ist zu gross." : "Die Anfrage ist ungültig.";
            await ctx.Response.WriteAsJsonAsync(new { fehler });
        }
        catch (SqliteException e) when (!ctx.Response.HasStarted && Stoerung(e) is not null)
        {
            var (status, fehler) = Stoerung(e)!.Value;
            ctx.Response.StatusCode = status;
            await ctx.Response.WriteAsJsonAsync(new { fehler });
        }
    }

    private static (int Status, string Fehler)? Stoerung(SqliteException e) => e.SqliteErrorCode switch
    {
        5 or 6 => (StatusCodes.Status503ServiceUnavailable, "Die Akten sind gerade gesperrt. Bitte gleich noch einmal versuchen."),
        13 => (StatusCodes.Status507InsufficientStorage, "Der Datenträger ist voll. Bitte Platz schaffen und noch einmal versuchen."),
        _ => null,
    };
}
