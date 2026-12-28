using AssessmentAssistent.Akten;
using AssessmentAssistent.Demo;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Api;

public sealed record SchluesselEingabe(string? Schluessel);
public sealed record ZustimmungEingabe(bool Erteilt);
public sealed record HinweisEingabe(string? Quelle, int Id, bool NameGeprueft);
public sealed record UebernahmeEingabe(bool Uebernommen);

public static class KiApi
{
    public static void Einbinden(WebApplication app)
    {
        var akte = app.MapGroup("/api/akten/{id:long}");
        akte.MapPut("/ki-zustimmung", (long id, ZustimmungEingabe e, KiHinweise ki) => { ki.SetzeZustimmung(id, e.Erteilt); return Results.NoContent(); });
        akte.MapPost("/ki-hinweise", async (long id, HinweisEingabe e, KiHinweise ki) => { await ki.Hole(id, new EreignisId(e.Quelle ?? "", e.Id), e.NameGeprueft); return Results.NoContent(); });
        akte.MapPut("/ki-hinweise/{nr:long}", (long id, long nr, UebernahmeEingabe e, KiHinweise ki) => { ki.Uebernehmen(id, nr, e.Uebernommen); return Results.NoContent(); });
        akte.MapDelete("/ki-hinweise/{nr:long}", (long id, long nr, KiHinweise ki) => { ki.Verwerfen(id, nr); return Results.NoContent(); });

        app.MapGet("/api/ki", ([FromKeyedServices("ki")] ISchluesselablage ablage) => new { SchluesselVorhanden = ablage.Vorhanden, SchluesselAenderbar = ablage.Aenderbar });
        app.MapPut("/api/ki/schluessel", (SchluesselEingabe e, [FromKeyedServices("ki")] ISchluesselablage ablage, DemoModus demo) =>
        {
            Pruefe(ablage, demo);
            ablage.Speichern(Schluesselart.Ki.Geprueft(e.Schluessel));
            return Results.NoContent();
        });
        app.MapDelete("/api/ki/schluessel", ([FromKeyedServices("ki")] ISchluesselablage ablage, DemoModus demo) =>
        {
            Pruefe(ablage, demo);
            ablage.Entfernen();
            return Results.NoContent();
        });
    }

    private static void Pruefe(ISchluesselablage ablage, DemoModus demo)
    {
        if (demo.Aktiv) throw new Abgelehnt(409, "Im Demo-Modus sind KI-Hinweise gesperrt.");
        if (!ablage.Aenderbar) throw new Abgelehnt(409, "Den Schlüssel bekommt der Container aus einer Datei. Die Anleitung steht in LIESMICH.md bei docker-compose.yml.");
    }
}
