using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;

namespace AssessmentAssistent.Api;

public sealed record SchwellenEingabe(int? MindestensWorker, int? MindestensAnzahl);

public sealed record WarnfristEingabe(int? Tage);

public sealed record GrenzwerteEingabe(int? SupportTage, int? ZertifikatTage, int? AnmeldungSekunden, int? AuslastungProzent);

public static class EinstellungenApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/einstellungen/schwellen", (Einstellungen einstellungen) => einstellungen.Lesen());
        app.MapPut("/api/einstellungen/schwellen", (SchwellenEingabe e, Einstellungen einstellungen) =>
        {
            einstellungen.Speichern(einstellungen.Lesen() with { MindestensWorker = Wert(e.MindestensWorker), MindestensAnzahl = Wert(e.MindestensAnzahl) });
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
            einstellungen.SpeichereGrenzwerte(new(Wert(g.SupportTage), Wert(g.ZertifikatTage), Wert(g.AnmeldungSekunden), Wert(g.AuslastungProzent)));
            return Results.NoContent();
        });

        // Eine fehlende Angabe wäre sonst 0 oder der mitgelieferte Wert
        static int Wert(int? eingabe) => eingabe ?? throw new Abgelehnt(400, "Es fehlt ein Schwellenwert.");
    }
}
