using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using Microsoft.AspNetCore.Mvc;

namespace AssessmentAssistent.Api;

public static class ImportApi
{
    private const long GroesstesZip = 500_000_000;

    public static void Einbinden(WebApplication app) =>
        // Das ZIP kommt als Inhalt der Anfrage, ohne Formular darum herum.
        app.MapPost("/api/akten/{id:long}/import", async (long id, bool? ersetzen, HttpRequest anfrage, Importe importe,
            Aktenablage akten, Bewertungen bewertungen, Regelsatz satz) =>
        {
            using var zip = new MemoryStream();
            await anfrage.Body.CopyToAsync(zip);
            zip.Position = 0;
            var ergebnis = importe.Importieren(id, SammlerZip.Lesen(zip), ersetzen ?? false);
            // Vor dem ersten ZIP «Worker» gäbe es fast nur Lücken zu zeigen.
            if (akten.Hole(id).Stand != Aktenstand.ImportOffen) bewertungen.Bewerten(id, satz);
            return ergebnis;
        }).WithMetadata(new RequestSizeLimitAttribute(GroesstesZip));
}
