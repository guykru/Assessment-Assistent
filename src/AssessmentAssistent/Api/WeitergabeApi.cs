using AssessmentAssistent.Regeln;
using AssessmentAssistent.Weitergabe;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace AssessmentAssistent.Api;

public sealed record PasswortEingabe(string? Passwort);

public static class WeitergabeApi
{
    private const long GroessteDatei = 1_000_000_000;

    public static void Einbinden(WebApplication app)
    {
        app.MapPost("/api/akten/{id:long}/weitergabe", (long id, PasswortEingabe e, Aktenweitergabe weitergabe) =>
        {
            var (datei, name) = weitergabe.Ausgeben(id, e.Passwort ?? "");
            return Results.File(datei, "application/octet-stream", name);
        });

        // Ein Formular, damit das Passwort nicht in der Adresse steht.
        app.MapPost("/api/akten/einlesen", async (bool? ersetzen, HttpRequest anfrage, Aktenweitergabe weitergabe, Regelsatz satz) =>
        {
            if (!anfrage.HasFormContentType) throw new Abgelehnt(400, "Bitte eine Datei wählen.");
            IFormCollection formular;
            try { formular = await anfrage.ReadFormAsync(new FormOptions { MultipartBodyLengthLimit = GroessteDatei }); }
            catch (InvalidDataException) { throw new Abgelehnt(400, "Die Anfrage ist ungültig."); }
            var datei = formular.Files.GetFile("datei") ?? throw new Abgelehnt(400, "Bitte eine Datei wählen.");
            if (formular["passwort"].ToString() is not { Length: > 0 } passwort) throw new Abgelehnt(400, "Bitte das Passwort eingeben.");

            using var strom = datei.OpenReadStream();
            var (neu, schon) = weitergabe.Einlesen(strom, passwort, ersetzen == true, satz.Programme?.Produkte);
            return schon is null ? Results.Ok(neu) : Results.Json(new { fehler = "Diesen Kunden gibt es schon.", vorhanden = schon }, statusCode: StatusCodes.Status409Conflict);
        }).WithMetadata(new RequestSizeLimitAttribute(GroessteDatei));
    }
}
