using AssessmentAssistent.Akten;
using AssessmentAssistent.Demo;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Api;

public sealed record SchluesselEingabe(string? Schluessel);
public sealed record ZustimmungEingabe(bool Erteilt);
public sealed record ZustimmungenEingabe(bool Hinweis, bool Analyse);
public sealed record HinweisEingabe(string? Quelle, int Id, bool NameGeprueft);
public sealed record UebernahmeEingabe(bool Uebernommen);
public sealed record AnalyseEingabe(string? RegelId, string[]? Freigegeben, string? Pruefsumme, long? Ersetzt)
{
    public IReadOnlySet<string> Frei => (Freigegeben ?? []).OfType<string>().ToHashSet();
}
public sealed record FrageEingabe(string? Text, string? Pruefsumme);

public static class KiApi
{
    public static void Einbinden(WebApplication app)
    {
        var akte = app.MapGroup("/api/akten/{id:long}");
        akte.MapGet("/ki", (long id, KiEinstieg einstieg, KiHinweise ki, Datenbank db, [FromKeyedServices("ki")] ISchluesselablage ablage) => new
        {
            SchluesselVorhanden = ablage.Vorhanden, SchluesselAenderbar = ablage.Aenderbar, Demo = db.IstDemo, Befunde = einstieg.Befunde(id), Ereignisse = ki.Offene(id),
        });
        akte.MapPut("/ki-zustimmungen", (long id, ZustimmungenEingabe e, KiZustimmungen ki) => { ki.Setze(id, e.Hinweis, e.Analyse); return Results.NoContent(); });
        akte.MapPut("/ki-zustimmung", (long id, ZustimmungEingabe e, KiHinweise ki) => { ki.SetzeZustimmung(id, e.Erteilt); return Results.NoContent(); });
        akte.MapPost("/ki-hinweise", async (long id, HinweisEingabe e, KiHinweise ki) => { await ki.Hole(id, new EreignisId(e.Quelle ?? "", e.Id), e.NameGeprueft); return Results.NoContent(); });
        akte.MapPut("/ki-hinweise/{nr:long}", (long id, long nr, UebernahmeEingabe e, KiHinweise ki) => { ki.Uebernehmen(id, nr, e.Uebernommen); return Results.NoContent(); });
        akte.MapDelete("/ki-hinweise/{nr:long}", (long id, long nr, KiHinweise ki) => { ki.Verwerfen(id, nr); return Results.NoContent(); });

        akte.MapPut("/ki-analyse-zustimmung", (long id, ZustimmungEingabe e, KiAnalysen ki) => { ki.SetzeZustimmung(id, e.Erteilt); return Results.NoContent(); });
        akte.MapPost("/ki-analysen/vorschau", (long id, AnalyseEingabe e, KiAnalysen ki) =>
        {
            var bild = ki.Vorschau(id, e.RegelId ?? "", e.Frei);
            return new { bild.Angaben, bild.Namen, bild.Pruefsumme, Text = KiDienst.Uebertragungstext(bild.Angaben) };
        });
        akte.MapPost("/ki-analysen", async (long id, AnalyseEingabe e, KiAnalysen ki) => { await ki.Analysiere(id, e.RegelId ?? "", e.Frei, e.Pruefsumme ?? "", e.Ersetzt); return Results.NoContent(); });
        akte.MapGet("/ki-analysen/{regelId}", (long id, string regelId, KiAnalysen ki, Aktenablage akten, Datenbank db, [FromKeyedServices("ki")] ISchluesselablage ablage) => new
        {
            Moeglich = ki.Moeglich(id, regelId), Erlaubt = akten.Hole(id).KiAnalyseErlaubt, SchluesselVorhanden = ablage.Vorhanden, Demo = db.IstDemo, Laeuft = ki.Laeuft(id, regelId),
            KiAnalysen.HoechstensFragen, KiAnalysen.LaengsteFrage, Analyse = ki.Hole(id, regelId),
        });
        akte.MapPut("/ki-analysen/{nr:long}", (long id, long nr, UebernahmeEingabe e, KiAnalysen ki) => { ki.Uebernehmen(id, nr, e.Uebernommen); return Results.NoContent(); });
        akte.MapDelete("/ki-analysen/{nr:long}", (long id, long nr, KiAnalysen ki) => { ki.Verwerfen(id, nr); return Results.NoContent(); });
        akte.MapPost("/ki-analysen/{nr:long}/fragen/vorschau", (long id, long nr, FrageEingabe e, KiAnalysen ki) => ki.Fragevorschau(id, nr, e.Text ?? ""));
        akte.MapPost("/ki-analysen/{nr:long}/fragen", async (long id, long nr, FrageEingabe e, KiAnalysen ki) => { await ki.Frage(id, nr, e.Text ?? "", e.Pruefsumme ?? ""); return Results.NoContent(); });
        akte.MapGet("/ki-uebertragungen", (long id, KiUebertragungen ki) => ki.Alle(id));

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
