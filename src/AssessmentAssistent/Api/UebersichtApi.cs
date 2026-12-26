using AssessmentAssistent.Akten;

namespace AssessmentAssistent.Api;

public static class UebersichtApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/uebersicht", (Uebersicht uebersicht) => uebersicht.Karten());
        app.MapGet("/api/akten/{id:long}/uebersicht", (long id, Uebersicht uebersicht) => new
        {
            Karte = uebersicht.Karte(id),
            Bereiche = uebersicht.Bereiche(id),
            Stabilitaet = uebersicht.Stabilitaet(id),
        });
    }
}
