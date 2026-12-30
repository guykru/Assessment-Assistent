using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Sicherheit;

namespace AssessmentAssistent.Api;

/// <summary>Die Seite «Programme». Sie zeigt die gespeicherte Prüfung und rechnet nichts neu.</summary>
public static class ProgrammeApi
{
    public static void Einbinden(WebApplication app) => app.MapGet("/api/akten/{id:long}/programme", Zeige);

    private static object Zeige(long id, Aktenablage akten, Importe importe, Bewertungen bewertungen, Berichtswahl wahl)
    {
        var akte = akten.Hole(id);
        var (bild, ohne) = (bewertungen.Programme(id), wahl.Abgewaehlt(id));
        var (worker, server) = Programmpruefung.Anzahl(importe.Daten(id));
        object? Mit<T>(string name, Auswertung<T>? a) where T : class => a is null ? null : new { ImBericht = !ohne.Contains(name), a.Luecken, a.Kurz, a.Inhalt };
        return new
        {
            akte.DatenVom,
            Worker = worker,
            Server = server,
            bild?.ListeVom,
            bild?.Frist,
            // Leer, solange nichts bewertet ist, und bei Bewertungen von früher
            Luecken = Mit(Berichtswahl.Luecken, bild?.Luecken()),
            NichtGeprueft = Mit(Berichtswahl.NichtGeprueft, bild?.NichtGeprueft()),
            NeuereVersion = Mit(Berichtswahl.NeuereVersion, bild?.NeuereVersion()),
        };
    }
}
