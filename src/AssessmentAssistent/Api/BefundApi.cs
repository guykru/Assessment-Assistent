using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Import;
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
            Regeln = satz.Regeln.Select(r => new
            {
                r.Id, r.Titel, r.Bereich, r.Schwere, r.Begruendung, r.Massnahme, r.Quelle, r.QuelleStandard, r.GeprueftAm,
                Vorgabe = r.Pruefung is { } p ? Vorgabetext.Aus(p) : Vorgabetext.Aus(r.Ereignis!, einstellungen.Lesen()),
                Erfahrungswert = r.Erfahrungswert || r.Ereignis is not null,
            }),
            satz.Ausnahmen,
            Listen = Zeige(listen),
        });
    }

    private static object[] Zeige(Listen l) =>
    [
        new { Name = "Support-Ende", Eintraege = l.Termine.Select(t => new { Text = t.Produkt, Wert = t.Anzeige, t.Quelle, t.GeprueftAm }) },
        new { Name = "Möglicher Ballast", Eintraege = new[]
        {
            new { Text = "Dienste", Wert = string.Join(", ", l.Ballast.Dienste), l.Ballast.Quelle, l.Ballast.GeprueftAm },
            new { Text = "Aufgaben", Wert = string.Join(", ", l.Ballast.Aufgaben), l.Ballast.Quelle, l.Ballast.GeprueftAm },
        } },
        new { Name = "Rollen Entra ID", Eintraege = new[] { new { Text = "Rollen mit hohen Rechten", Wert = string.Join(", ", l.HoheRollen.Select(r => r.Name)), Quelle = l.RollenQuelle, GeprueftAm = l.RollenGeprueftAm } } },
        new { Name = "Fehlercodes", Eintraege = l.Codes.Select(c => new { Text = $"{(c.Art == Codeeintrag.Bluescreen ? "Bluescreen" : "Absturz")} {c.Code}, {c.Name}", Wert = c.Text, c.Quelle, c.GeprueftAm }) },
    ];

    private static object Liste(long id, Status? status, Schwere? schwere, string? bereich, bool? akzeptiert,
        Aktenablage akten, Bewertungen bewertungen, Bearbeitungen bearbeitungen, Importe importe, Listen listen)
    {
        var akte = akten.Hole(id);
        SystemDaten[] worker = [.. importe.Daten(id).Where(s => s.Modus == "Worker")];
        var (alle, bewertung) = (bearbeitungen.Befunde(id), bewertungen.Aktuelle(id));
        return new
        {
            akte.DatenVom,
            bewertung?.Regelstand,
            bewertung?.Schwellen,
            ListeVom = bewertung?.Programme?.ListeVom,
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
                    b.Ergebnis.Einzelheiten, b.Ergebnis.EinzelheitenGesamt, b.Ergebnis.Luecken, b.Ergebnis.LueckenGesamt, b.Ergebnis.LueckenAusgenutzt, b.Ergebnis.BehobenAb,
                    b.Ergebnis.Eingrenzung, Codeart = Codeart(b.Ergebnis.Regel), Lesestand = b.Ergebnis.Regel.Ereignis is { } ereignis ? Ereignisse.Lesestand(ereignis, worker) : null,
                    Vorkommen = b.Ergebnis.Vorkommen?.Select(v => new { v.System, v.Programm, v.Modul, v.Code, v.Anzahl, v.Benutzer, v.Erstes, v.Letztes, v.Zeitpunkte, v.ProgrammVersion, v.ModulVersion,
                        Ursache = Codeart(b.Ergebnis.Regel) is { } art ? listen.Code(art, v.Code) : null }),
                    b.Titel, b.Begruendung, b.Massnahme, b.Bearbeitet, b.Akzeptiert, b.AkzeptiertWeil, b.Hinweis,
                }),
        };
    }

    /// <summary>Welche Codes ein Ereignis nennt. Leer, wenn die Liste dazu nichts enthält.</summary>
    private static string? Codeart(Regel regel) => regel.Ereignis?.Ereignisse.Select(e => (e.Quelle, e.Id) switch
    {
        ("Application Error", 1000) => Codeeintrag.Absturz,
        ("Microsoft-Windows-WER-SystemErrorReporting", 1001) => Codeeintrag.Bluescreen,
        _ => null,
    }).FirstOrDefault(a => a is not null);

    private static IResult Erledigt(Action arbeit)
    {
        arbeit();
        return Results.NoContent();
    }
}
