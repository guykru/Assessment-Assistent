using AssessmentAssistent.Import;
using Microsoft.AspNetCore.Mvc;

namespace AssessmentAssistent.Api;

public static class ImportApi
{
    private const long GroesstesZip = 500_000_000;

    public static void Einbinden(WebApplication app) =>
        // Das ZIP kommt als Inhalt der Anfrage, ohne Formular darum herum.
        app.MapPost("/api/akten/{id:long}/import", async (long id, bool? ersetzen, HttpRequest anfrage, Importe importe) =>
        {
            using var zip = new MemoryStream();
            await anfrage.Body.CopyToAsync(zip);
            zip.Position = 0;
            return importe.Importieren(id, SammlerZip.Lesen(zip), ersetzen ?? false);
        }).WithMetadata(new RequestSizeLimitAttribute(GroesstesZip));
}
