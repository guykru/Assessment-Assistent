using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Api;

public sealed record TextEingabe(string? Titel, string? Begruendung, string? Massnahme);
public sealed record AnnahmeEingabe(string? Weil);
public sealed record AuswahlEingabe(string[]? RegelIds);

public static class BefundApi
{
    public static void Einbinden(WebApplication app)
    {
        var akte = app.MapGroup("/api/akten/{id:long}");
        akte.MapGet("/befunde", Liste);
        akte.MapPost("/bewerten", (long id, Bewertungen bewertungen, Regelsatz satz) => Erledigt(() => bewertungen.Bewerten(id, satz)));
        akte.MapPut("/befunde/{regelId}", (long id, string regelId, TextEingabe e, Bearbeitungen b) =>
            Erledigt(() => b.Speichern(id, regelId, e.Titel, e.Begruendung, e.Massnahme)));
        akte.MapPut("/befunde/{regelId}/akzeptiert", (long id, string regelId, AnnahmeEingabe e, Bearbeitungen b) =>
            Erledigt(() => b.Akzeptieren(id, regelId, e.Weil ?? "")));
        akte.MapDelete("/befunde/{regelId}/akzeptiert", (long id, string regelId, Bearbeitungen b) => Erledigt(() => b.AkzeptierenAufheben(id, regelId)));
        akte.MapPut("/auswahl", (long id, AuswahlEingabe e, Bearbeitungen b) => Erledigt(() => b.Waehlen(id, e.RegelIds ?? [])));

        app.MapGet("/api/regeln", (Regelsatz satz, Listen listen, Einstellungen einstellungen) => new
        {
            satz.Stand,
            Anzahl = satz.Regeln.Count,
            Veraltet = RegelLader.Veraltet(satz, DateOnly.FromDateTime(DateTime.Now), einstellungen.Lesen().WarnfristTage)
                .Concat(listen.Veraltet(DateOnly.FromDateTime(DateTime.Now), einstellungen.Lesen().WarnfristTage)),
            einstellungen.Lesen().WarnfristTage,
            satz.Fehler,
        });
    }

    private static object Liste(long id, Status? status, Schwere? schwere, string? bereich, bool? akzeptiert,
        Aktenablage akten, Bewertungen bewertungen, Bearbeitungen bearbeitungen)
    {
        var akte = akten.Hole(id);
        var (alle, bewertung) = (bearbeitungen.Befunde(id), bewertungen.Aktuelle(id));
        return new
        {
            akte.DatenVom,
            bewertung?.Regelstand,
            bewertung?.Schwellen,
            // Immer über alle Befunde, unabhängig vom Filter
            Zahlen = alle.GroupBy(b => b.Ergebnis.Regel.Bereich).ToDictionary(g => g.Key,
                g => Enum.GetValues<Status>().ToDictionary(s => s, s => g.Count(b => b.Ergebnis.Status == s))),
            Auswahl = bearbeitungen.Gewaehlt(id),
            Vorschlag = Bewerter.Vorschlag(alle.Select(b => b.Ergebnis), alle.Where(b => b.Akzeptiert).Select(b => b.Ergebnis.Regel.Id).ToHashSet())
                .Select(e => e.Regel.Id),
            Befunde = alle.Where(b => (status is null || b.Ergebnis.Status == status) && (schwere is null || b.Ergebnis.Regel.Schwere == schwere)
                    && (string.IsNullOrEmpty(bereich) || b.Ergebnis.Regel.Bereich == bereich) && (akzeptiert is null || b.Akzeptiert == akzeptiert))
                .Select(b => new
                {
                    b.Ergebnis.Regel, b.Ergebnis.Status, b.Ergebnis.Gelesen, b.Ergebnis.Grund, b.Ergebnis.Betroffen, b.Ergebnis.Geprueft, b.Ergebnis.Einzeln, b.Ergebnis.Auffaellig,
                    b.Ergebnis.Einzelheiten, b.Ergebnis.EinzelheitenGesamt,
                    b.Titel, b.Begruendung, b.Massnahme, b.Bearbeitet, b.Akzeptiert, b.AkzeptiertWeil, b.Hinweis,
                }),
        };
    }

    private static IResult Erledigt(Action arbeit)
    {
        arbeit();
        return Results.NoContent();
    }
}
