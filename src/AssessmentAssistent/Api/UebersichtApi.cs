using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Api;

public static class UebersichtApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/uebersicht", (Uebersicht uebersicht, Berichtsliste berichte) => uebersicht.Karten().Select(berichte.MitBericht));
        app.MapGet("/api/akten/{id:long}/uebersicht", (long id, Uebersicht uebersicht, Bearbeitungen bearbeitungen, Listen listen, Berichtsliste berichte) =>
        {
            var (karte, bereiche, befunde) = (berichte.MitBericht(uebersicht.Karte(id)), uebersicht.Bereiche(id), bearbeitungen.Befunde(id));
            var aufgaben = Aufgaben.Aus(befunde, listen.Aufgaben);
            return new
            {
                Karte = karte,
                Bereiche = bereiche,
                Stabilitaet = uebersicht.Stabilitaet(id),
                Fazit = karte.Zahlen is null ? null : Fazit.Aus(befunde, aufgaben, bereiche),
                Aufgaben = aufgaben,
            };
        });
        app.MapGet("/api/akten/{id:long}/kopf", (long id, Uebersicht uebersicht) => uebersicht.Kopf(id));
        app.MapGet("/api/akten/{id:long}/systeme", (long id, Uebersicht uebersicht) => uebersicht.Systeme(id));
    }
}
