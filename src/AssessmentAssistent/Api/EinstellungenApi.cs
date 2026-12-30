using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;

namespace AssessmentAssistent.Api;

public sealed record SchwellenEingabe(int? MindestensWorker, int? MindestensAnzahl, int? MindestensTage);

public sealed record WarnfristEingabe(int? Tage);

public sealed record GrenzwerteEingabe(int? SupportTage, int? ZertifikatTage, int? AnmeldungSekunden, int? AuslastungProzent);

public sealed record ProgrammschwellenEingabe(int? LueckenTage, int? ListeTage);

public static class EinstellungenApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/einstellungen/schwellen", (Einstellungen einstellungen) => einstellungen.Lesen());
        app.MapPut("/api/einstellungen/schwellen", (SchwellenEingabe e, Einstellungen einstellungen) =>
        {
            einstellungen.Speichern(einstellungen.Lesen() with { MindestensWorker = Wert(e.MindestensWorker), MindestensAnzahl = Wert(e.MindestensAnzahl), MindestensTage = Wert(e.MindestensTage) });
            return Results.NoContent();
        });
        app.MapPut("/api/einstellungen/warnfrist", (WarnfristEingabe e, Einstellungen einstellungen) =>
        {
            einstellungen.Speichern(einstellungen.Lesen() with { WarnfristTage = e.Tage ?? 0 });
            return Results.NoContent();
        });
        app.MapGet("/api/einstellungen/grenzwerte", (Einstellungen einstellungen) => einstellungen.Grenzwerte());
        app.MapPut("/api/einstellungen/grenzwerte", (GrenzwerteEingabe g, Einstellungen einstellungen) =>
        {
            einstellungen.SpeichereGrenzwerte(einstellungen.Grenzwerte() with
            {
                SupportTage = Wert(g.SupportTage), ZertifikatTage = Wert(g.ZertifikatTage), AnmeldungSekunden = Wert(g.AnmeldungSekunden), AuslastungProzent = Wert(g.AuslastungProzent),
            });
            return Results.NoContent();
        });
        app.MapPut("/api/einstellungen/programme", (ProgrammschwellenEingabe g, Einstellungen einstellungen) =>
        {
            einstellungen.SpeichereGrenzwerte(einstellungen.Grenzwerte() with { LueckenTage = Wert(g.LueckenTage), ListeTage = Wert(g.ListeTage) });
            return Results.NoContent();
        });

        // Eine fehlende Angabe wäre sonst 0 oder der mitgelieferte Wert
        static int Wert(int? eingabe) => eingabe ?? throw new Abgelehnt(400, "Es fehlt ein Schwellenwert.");
    }
}
