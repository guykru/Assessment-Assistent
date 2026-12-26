using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Api;

public static class EreignisApi
{
    public static void Einbinden(WebApplication app) => app.MapGet("/api/akten/{id:long}/ereignisse", Uebersicht);

    private static object Uebersicht(long id, Aktenablage akten, Bewertungen bewertungen, Bearbeitungen bearbeitungen, Importe importe, Regelsatz satz)
    {
        var akte = akten.Hole(id);
        var bewertung = bewertungen.Aktuelle(id);
        SystemDaten[] worker = [.. importe.Daten(id).Where(s => s.Modus == "Worker")];
        // Massgebend sind die Regeln der gespeicherten Bewertung. So steht jedes Ereignis an genau einem Ort, auch wenn die App inzwischen neue Regeln hat.
        var bewertet = satz with { Regeln = [.. (bewertung?.Ergebnisse ?? []).Select(e => e.Regel)] };
        return new
        {
            akte.DatenVom,
            bewertung?.Regelstand,
            Zeitraeume = Ereignisse.Zeitraeume(worker),
            bewertung?.Schwellen,
            Auffaellig = bearbeitungen.Befunde(id)
                .SelectMany(b => (b.Ergebnis.Auffaellig ?? []).Select(a => new
                {
                    RegelId = b.Ergebnis.Regel.Id, b.Titel, b.Ergebnis.Regel.Schwere, b.Ergebnis.Regel.Ereignis!.AbEinem, b.Akzeptiert,
                    a.Programm, a.Modul, a.Anzahl, a.Worker,
                }))
                .OrderBy(a => a.Schwere).ThenByDescending(a => a.Anzahl).ThenBy(a => a.RegelId, StringComparer.Ordinal),
            OhneRegel = Ereignisse.OhneGeprueft(bewertet, worker),
        };
    }
}
