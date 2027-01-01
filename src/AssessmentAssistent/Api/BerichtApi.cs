using AssessmentAssistent.Akten;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Api;

public sealed record AbschlussEingabe(bool Abgeschlossen);

public static class BerichtApi
{
    private static readonly Dictionary<string, Berichtsart> Arten = new() { ["eine-seite"] = Berichtsart.EineSeite, ["voll"] = Berichtsart.Voll };
    private static readonly Dictionary<string, string> Typen = new()
    {
        ["pdf"] = "application/pdf", ["docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
    };

    public static void Einbinden(WebApplication app)
    {
        var akte = app.MapGroup("/api/akten/{id:long}");
        akte.MapGet("/berichte", Seite);
        akte.MapGet("/praesentation", (long id, Praesentationssammler p) => p.Sammle(id));
        akte.MapPost("/berichte/{art}/{format}", (long id, string art, string format, HttpContext ctx, Berichtsliste berichte) =>
        {
            if (!Arten.TryGetValue(art, out var a) || !Typen.TryGetValue(format, out var typ)) throw new Abgelehnt(404, "Diesen Bericht gibt es nicht.");
            var (datei, name) = berichte.Erstelle(id, a, format);
            ctx.Response.Headers.CacheControl = "no-store";
            return Results.File(datei, typ, name);
        });
        akte.MapPost("/massnahmenplan", (long id, HttpContext ctx, Plansammler sammler) =>
        {
            var plan = sammler.Sammle(id);
            ctx.Response.Headers.CacheControl = "no-store";
            return Results.File(ExcelPlan.Erstelle(plan), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", plan.Dateiname);
        });
        akte.MapPut("/abschluss", (long id, AbschlussEingabe e, Bearbeitungen b) =>
        {
            b.Abschliessen(id, e.Abgeschlossen);
            return Results.NoContent();
        });
    }

    private static object Seite(long id, Berichtsliste berichte, Uebersicht uebersicht, Bearbeitungen bearbeitungen, Bewertungen bewertungen, KiHinweise ki, KiAnalysen analysen, Regelsatz satz, Einstellungen einstellungen)
    {
        var karte = berichte.MitBericht(uebersicht.Karte(id));
        var bewertung = bewertungen.Aktuelle(id);
        var befunde = bearbeitungen.Befunde(id).ToDictionary(b => b.Ergebnis.Regel.Id);
        return new
        {
            karte.Akte, karte.Zahlen, bewertung?.Regelstand, Veraltet = Bewertungen.Veraltet(bewertung, satz, einstellungen.Lesen(), einstellungen.Grenzwerte()),
            karte.NochZuWaehlen, karte.Naechster,
            Gewaehlt = bearbeitungen.Gewaehlt(id).Where(befunde.ContainsKey).Select(r => new { RegelId = r, befunde[r].Titel, befunde[r].Ergebnis.Regel.Schwere }),
            NenntLuecken = befunde.Values.Any(b => b.Ergebnis is { Status: Status.Abweichend, Regel.Programm: not null }) || bewertung?.Programme?.Offen.Count > 0,
            Ki = ki.Offene(id).Count(o => o.Hinweis is { Uebernommen: true }) + analysen.Uebernommene(id).Count(a => befunde.GetValueOrDefault(a.RegelId)?.Ergebnis.Status == Status.Abweichend),
            EineSeite = berichte.Stand(id, Berichtsart.EineSeite),
            Voll = berichte.Stand(id, Berichtsart.Voll),
        };
    }
}
