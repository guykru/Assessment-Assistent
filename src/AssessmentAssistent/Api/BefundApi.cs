using AssessmentAssistent.Akten;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Api;

public static class BefundApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapPost("/api/akten/{id:long}/bewerten", (long id, Bewertungen bewertungen, Regelsatz satz) =>
        {
            bewertungen.Bewerten(id, satz);
            return Results.NoContent();
        });

        app.MapGet("/api/akten/{id:long}/befunde", (long id, Status? status, Schwere? schwere, string? bereich, Aktenablage akten, Bewertungen bewertungen) =>
        {
            var akte = akten.Hole(id);
            var bewertung = bewertungen.Aktuelle(id);
            var alle = bewertung?.Ergebnisse ?? [];
            return new
            {
                akte.DatenVom,
                bewertung?.Regelstand,
                // Immer über alle Befunde, unabhängig vom Filter
                Zahlen = alle.GroupBy(e => e.Regel.Bereich).ToDictionary(g => g.Key, g => Enum.GetValues<Status>().ToDictionary(s => s, s => g.Count(e => e.Status == s))),
                Befunde = alle.Where(e => (status is null || e.Status == status) && (schwere is null || e.Regel.Schwere == schwere)
                    && (string.IsNullOrEmpty(bereich) || e.Regel.Bereich == bereich)),
            };
        });

        app.MapGet("/api/regeln", (Regelsatz satz, Einstellungen einstellungen) => new
        {
            satz.Stand,
            Anzahl = satz.Regeln.Count,
            Veraltet = RegelLader.Veraltet(satz, DateOnly.FromDateTime(DateTime.Now), einstellungen.Lesen().WarnfristTage).Select(r => r.Id),
            satz.Fehler,
        });
    }
}
