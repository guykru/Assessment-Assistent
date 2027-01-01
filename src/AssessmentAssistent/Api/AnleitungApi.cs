using AssessmentAssistent.Regeln;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Anleitungen;
using AssessmentAssistent.Auswertungen;

namespace AssessmentAssistent.Api;

public sealed record SchrittEingabe(bool? Erledigt, string? Weg = null);

/// <summary>Die Anleitung zu einem Befund und was davon erledigt ist. Die App führt keinen Befehl aus.</summary>
public static class AnleitungApi
{
    public static void Einbinden(WebApplication app)
    {
        var anleitung = app.MapGroup("/api/akten/{id:long}/anleitungen/{regelId}");
        anleitung.MapGet("", (long id, string regelId, Aktenablage akten, Bearbeitungen b, Behebungen behebungen, Anleitungssatz satz, Listen listen) => Hole(id, regelId, akten, b, behebungen, satz, listen));
        anleitung.MapPut("/schritte/{schritt}", (long id, string regelId, string schritt, SchrittEingabe e, Aktenablage akten, Bearbeitungen b, Behebungen behebungen, Anleitungssatz satz, Listen listen) =>
        {
            if (e.Erledigt is not { } erledigt) throw new Abgelehnt(400, "Die Angabe «erledigt» fehlt.");
            var bild = Hole(id, regelId, akten, b, behebungen, satz, listen);
            if (!bild.Kennt(schritt)) throw new Abgelehnt(404, "Diesen Schritt gibt es nicht.");
            if (e.Weg is { } weg && !bild.KenntWeg(schritt, weg)) throw new Abgelehnt(400, "Diesen Weg gibt es nicht.");
            behebungen.Setze(id, regelId, schritt, erledigt, bild.Behebt(schritt), e.Weg);
            return Hole(id, regelId, akten, b, behebungen, satz, listen).Fortschritt;
        });
        anleitung.MapPut("/vorher", (long id, string regelId, Behebungen behebungen, Regelsatz satz) => { behebungen.WarVorher(id, regelId, satz); return Results.NoContent(); });
        anleitung.MapDelete("", (long id, string regelId, Behebungen behebungen) => { behebungen.Neu(id, regelId); return Results.NoContent(); });
    }

    private static Anleitungsbild Hole(long id, string regelId, Aktenablage akten, Bearbeitungen bearbeitungen, Behebungen behebungen, Anleitungssatz satz, Listen listen)
    {
        akten.Hole(id);
        var alle = bearbeitungen.Befunde(id).ToDictionary(b => b.Ergebnis.Regel.Id);
        return alle.TryGetValue(regelId, out var befund) && Anleitungsbild.Zu(befund, satz, listen, alle, behebungen.Hole(id, regelId)) is { } bild ? bild : throw new Abgelehnt(404, "Zu diesem Befund gibt es keine Anleitung.");
    }
}
