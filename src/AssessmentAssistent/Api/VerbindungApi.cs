using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Api;

public static class VerbindungApi
{
    public static void Einbinden(WebApplication app) => app.MapGet("/api/akten/{id:long}/verbindungen", Zeige);

    private static object Zeige(long id, Aktenablage akten, Importe importe, Bearbeitungen bearbeitungen)
    {
        akten.Hole(id);
        var befunde = bearbeitungen.Befunde(id);
        var bild = Verbindungsbild.Berechne(importe.Daten(id), [.. befunde.Select(b => b.Ergebnis)]);
        return new
        {
            bild.Von, bild.Bis, bild.Worker,
            Befunde = befunde.Where(b => b.Ergebnis.Regel.Bereich == Verbindungen.Bereich && b.Ergebnis.Status == Status.Abweichend)
                .OrderBy(b => b.Ergebnis.Regel.Schwere).ThenBy(b => b.Ergebnis.Regel.Id, StringComparer.Ordinal)
                .Select(b => new { RegelId = b.Ergebnis.Regel.Id, b.Titel, b.Ergebnis.Regel.Schwere, b.Ergebnis.Regel.Erfahrungswert, b.Akzeptiert, Systeme = b.Ergebnis.Einzeln.Where(e => e.Status == Status.Abweichend).Select(e => e.System) }),
        };
    }
}
