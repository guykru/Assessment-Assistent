using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;

namespace AssessmentAssistent.Api;

public sealed record BerichtswahlEingabe(bool? ImBericht);

public static class UmgebungApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/akten/{id:long}/umgebung", Zeige);
        app.MapPut("/api/akten/{id:long}/auswertungen/{name}/bericht", (long id, string name, BerichtswahlEingabe e, Berichtswahl wahl) =>
        {
            wahl.Setze(id, name, e.ImBericht ?? throw new Abgelehnt(400, "Die Angabe «imBericht» fehlt."));
            return Results.NoContent();
        });
    }

    /// <summary>Die Seite rechnet ab heute, der Bericht ab dem Datum der Bewertung. Beide nutzen die Listen der Bewertung.</summary>
    private static object Zeige(long id, Aktenablage akten, Importe importe, Listen mitgeliefert, Bewertungen bewertungen, Einstellungen einstellungen, Berichtswahl wahl)
    {
        var akte = akten.Hole(id);
        var listen = bewertungen.Listen(id) ?? mitgeliefert;
        var grenzwerte = einstellungen.Grenzwerte(id);
        var bild = Umgebungsbild.Berechne(importe.Daten(id), listen, grenzwerte, DateOnly.FromDateTime(DateTime.Now));
        var ohne = wahl.Abgewaehlt(id);
        object Mit<T>(string name, Auswertung<T> a) where T : class => new { ImBericht = !ohne.Contains(name), a.Luecken, a.Kurz, a.Inhalt };
        return new
        {
            akte.DatenVom,
            bild.Worker,
            bild.Server,
            Grenzwerte = grenzwerte,
            Supportende = Mit(Berichtswahl.Supportende, bild.Supportende),
            Unterschiede = Mit(Berichtswahl.Unterschiede, bild.Unterschiede),
            Zertifikate = Mit(Berichtswahl.Zertifikate, bild.Zertifikate),
            TeamsEdge = Mit(Berichtswahl.TeamsEdge, bild.TeamsEdge),
            Ballast = Mit(Berichtswahl.Ballast, bild.Ballast),
            Quellen = new
            {
                Teams = new { TeamsEdge.Quelle, TeamsEdge.GeprueftAm },
                Klassisch = new { Quelle = TeamsEdge.QuelleKlassisch, TeamsEdge.GeprueftAm },
                Ballast = new { listen.Ballast.Quelle, listen.Ballast.GeprueftAm, Dienste = listen.Ballast.Dienste.Count, Aufgaben = listen.Ballast.Aufgaben.Count },
            },
        };
    }
}
