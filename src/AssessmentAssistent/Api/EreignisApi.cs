using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Api;

public static class EreignisApi
{
    public static void Einbinden(WebApplication app) => app.MapGet("/api/akten/{id:long}/ereignisse", Zeige);

    private static object Zeige(long id, Aktenablage akten, Bewertungen bewertungen, Bearbeitungen bearbeitungen, Importe importe, Uebersicht uebersicht,
        KiHinweise ki, Datenbank db, [FromKeyedServices("ki")] ISchluesselablage ablage)
    {
        var akte = akten.Hole(id);
        var bewertung = bewertungen.Aktuelle(id);
        SystemDaten[] worker = [.. importe.Daten(id).Where(s => s.Modus == "Worker")];
        return new
        {
            akte.DatenVom,
            bewertung?.Regelstand,
            Zeitraeume = Ereignisse.Zeitraeume(worker),
            bewertung?.Schwellen,
            Stabilitaet = uebersicht.Stabilitaet(id),
            Auffaellig = bearbeitungen.Befunde(id)
                .SelectMany(b => (b.Ergebnis.Auffaellig ?? []).Select(a => new
                {
                    RegelId = b.Ergebnis.Regel.Id, b.Titel, b.Ergebnis.Regel.Schwere, b.Ergebnis.Regel.Ereignis!.AbEinem, b.Akzeptiert,
                    a.Programm, a.Modul, a.Anzahl, a.Worker,
                }))
                .OrderBy(a => a.Schwere).ThenByDescending(a => a.Anzahl).ThenBy(a => a.RegelId, StringComparer.Ordinal),
            OhneRegel = ki.Offene(id),
            Ki = new { Erlaubt = akte.KiErlaubt, SchluesselVorhanden = ablage.Vorhanden, Demo = db.IstDemo },
        };
    }
}
