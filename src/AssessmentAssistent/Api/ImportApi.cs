using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using Microsoft.AspNetCore.Mvc;

namespace AssessmentAssistent.Api;

public static class ImportApi
{
    private const long GroesstesZip = 256_000_000;

    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/akten/{id:long}/importe", (long id, Importe importe) => importe.Alle(id));
        app.MapDelete("/api/akten/{id:long}/importe/{nr:long}", (long id, long nr, Importe importe, Regelsatz satz) =>
        {
            importe.Entfernen(id, nr, satz);
            return Results.NoContent();
        });
        // Das ZIP kommt als Inhalt der Anfrage, ohne Formular darum herum.
        app.MapPost("/api/akten/{id:long}/import", async (long id, bool? ersetzen, bool? aelter, bool? trotzdem, HttpRequest anfrage, Importe importe,
            Regelsatz satz) =>
        {
            using var zip = new MemoryStream();
            await anfrage.Body.CopyToAsync(zip);
            zip.Position = 0;
            var inhalt = SammlerZip.Lesen(zip);
            if (trotzdem != true) importe.PruefeHerkunft(id, inhalt);
            var ergebnis = importe.Importieren(id, inhalt, ersetzen ?? false, satz, aelter ?? false);
            if (ergebnis.Ersetzt.Count > 0 || ergebnis.Bereiche > 0) importe.BereinigeNachErsetzen();
            return ergebnis;
        }).WithMetadata(new RequestSizeLimitAttribute(GroesstesZip));
    }
}
