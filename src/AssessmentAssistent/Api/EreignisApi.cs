using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Api;

public static class EreignisApi
{
    public static void Einbinden(WebApplication app) => app.MapGet("/api/akten/{id:long}/ereignisse", Zeige);

    private static object Zeige(long id, Aktenablage akten, Bewertungen bewertungen, Bearbeitungen bearbeitungen, Importe importe, Uebersicht uebersicht,
        KiHinweise ki, Datenbank db, Regelsatz satz, [FromKeyedServices("ki")] ISchluesselablage ablage)
    {
        var akte = akten.Hole(id);
        var bewertung = bewertungen.Aktuelle(id);
        var daten = importe.Daten(id);
        SystemDaten[] worker = [.. daten.Where(s => s.Modus == "Worker")], server = [.. daten.Where(s => s.Modus == "Server")];
        var befunde = bearbeitungen.Befunde(id);
        return new
        {
            akte.DatenVom,
            bewertung?.Regelstand,
            Zeitraeume = Ereignisse.Zeitraeume(worker),
            Verlauf = bewertung is null ? null : Ereignistage.Rechne(akte.EreignisTage, daten, bewertung.Ergebnisse, satz.Ausnahmen),
            bewertung?.Schwellen,
            Stabilitaet = uebersicht.Stabilitaet(id),
            Auffaellig = Auffaellig(befunde.Where(b => !b.Ergebnis.Regel.NurServer)),
            OhneRegel = ki.Offene(id),
            Server = server.Length == 0 || bewertung is null ? null : new
            {
                Zeitraeume = Ereignisse.Zeitraeume(server),
                OhneEreignisse = server.Where(s => !s.Daten.ContainsKey(Ereignisse.Bereich)).Select(s => s.System).Order(StringComparer.Ordinal),
                Auffaellig = Auffaellig(befunde.Where(b => b.Ergebnis.Regel.NurServer)),
                OhneAussage = !befunde.Any(b => b.Ergebnis is { Regel.NurServer: true, Status: Status.Erfuellt or Status.Abweichend }),
                NichtPruefbar = befunde.Count(b => b.Ergebnis is { Regel.NurServer: true, Status: Status.NichtPruefbar }),
                OhneRegel = Ereignisse.OhneGeprueft(satz with { Regeln = [.. bewertung.Ergebnisse.Select(e => e.Regel)] }, server),
            },
            Ki = new { Erlaubt = akte.KiErlaubt, SchluesselVorhanden = ablage.Vorhanden, Demo = db.IstDemo },
        };
    }

    private static IEnumerable<object> Auffaellig(IEnumerable<Befund> befunde) => befunde
        .SelectMany(b => (b.Ergebnis.Auffaellig ?? []).Select(a => new
        {
            RegelId = b.Ergebnis.Regel.Id, b.Titel, b.Ergebnis.Regel.Schwere, b.Ergebnis.Regel.Ereignis!.AbEinem, b.Akzeptiert, Codeart = BefundApi.Codeart(b.Ergebnis.Regel),
            a.Programm, a.Modul, a.Anzahl, a.Worker, Muster = a.Muster ?? [],
        }))
        .OrderBy(a => a.Schwere).ThenByDescending(a => a.Anzahl).ThenBy(a => a.RegelId, StringComparer.Ordinal);
}
