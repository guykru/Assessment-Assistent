using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Api;

public static class BetriebApi
{
    public static void Einbinden(WebApplication app) => app.MapGet("/api/akten/{id:long}/betrieb", Zeige);

    private static object Zeige(long id, Aktenablage akten, Importe importe, Einstellungen einstellungen, Berichtswahl wahl)
    {
        var akte = akten.Hole(id);
        var grenzwerte = einstellungen.Grenzwerte(id);
        var bild = Betriebsbild.Berechne(importe.Daten(id), grenzwerte);
        var ohne = wahl.Abgewaehlt(id);
        object Mit<T>(string name, Auswertung<T> a) where T : class => new { ImBericht = !ohne.Contains(name), a.Luecken, a.Kurz, a.Inhalt };
        return new
        {
            akte.DatenVom,
            bild.Vorhanden,
            Grenzwerte = grenzwerte,
            Anmeldung = Mit(Berichtswahl.Anmeldung, bild.Anmeldung),
            Auslastung = Mit(Berichtswahl.Auslastung, bild.Auslastung),
            Container = Mit(Berichtswahl.Container, bild.Container),
            Fehlschlaege = Mit(Berichtswahl.Fehlschlaege, bild.Fehlschlaege),
            FehlschlaegeAb = Verbindungsfehler.AuffaelligProzent,
            Quellen = new
            {
                Phasen = new { Quelle = Betrieb.QuellePhasen, Betrieb.GeprueftAm },
                Container = new { Quelle = Betrieb.QuelleContainer, Betrieb.GeprueftAm },
                Fehlschlaege = new { Verbindungsfehler.Quelle, GeprueftAm = Verbindungsfehler.StandDerQuelle },
            },
        };
    }
}
