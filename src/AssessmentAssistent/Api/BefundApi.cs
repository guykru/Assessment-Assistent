using AssessmentAssistent.Akten;
using AssessmentAssistent.Anleitungen;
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

        app.MapGet("/api/regeln", (Regelsatz satz, Listen listen, Anleitungssatz anleitungen, Einstellungen einstellungen) => new
        {
            satz.Stand,
            Anzahl = satz.Regeln.Count,
            Veraltet = RegelLader.Veraltet(satz, DateOnly.FromDateTime(DateTime.Now), einstellungen.Lesen().WarnfristTage)
                .Concat(listen.Veraltet(DateOnly.FromDateTime(DateTime.Now), einstellungen.Lesen().WarnfristTage))
                .Concat(anleitungen.Veraltet(DateOnly.FromDateTime(DateTime.Now), einstellungen.Lesen().WarnfristTage)),
            einstellungen.Lesen().WarnfristTage,
            satz.Fehler,
            Regeln = satz.Regeln.Select(r => new
            {
                r.Id, r.Titel, r.Bereich, r.Schwere, r.Begruendung, r.Massnahme, r.Quelle, r.QuelleStandard, r.GeprueftAm,
                Vorgabe = r.Pruefung is not null ? Worte.Soll(r) : Vorgabetext.Aus(r, einstellungen.Lesen()),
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
        new { Name = "Fehlercodes", Eintraege = l.Codes.Select(c => new { Text = $"{Codename(c.Art)} {c.Code}, {(c.Titel.Length > 0 ? c.Titel : c.Name)}", Wert = c.Text, c.Quelle, c.GeprueftAm }) },
    ];

    private static object Liste(long id, Status? status, Schwere? schwere, string? bereich, bool? akzeptiert,
        Aktenablage akten, Bewertungen bewertungen, Bearbeitungen bearbeitungen, Importe importe, Listen listen, Regelsatz satz, Anleitungssatz anleitungen, Behebungen behebungen, Einstellungen einstellungen)
    {
        var akte = akten.Hole(id);
        var daten = importe.Daten(id);
        SystemDaten[] worker = [.. daten.Where(s => s.Modus == "Worker")], server = [.. daten.Where(s => s.Modus == "Server")];
        Codeeintrag? Code(Regel r, string art, string code) => listen.Code(art, code) is { } c ? r.NurServer ? c.FuerServer() : c : null;
        var (alle, bewertung) = (bearbeitungen.Befunde(id), bewertungen.Aktuelle(id));
        var heutige = satz.Regeln.ToDictionary(r => r.Id);
        var stand = alle.ToDictionary(b => b.Ergebnis.Regel.Id, b => b);
        var aufgaben = Aufgaben.Aus(alle, listen.Aufgaben);
        var begonnen = behebungen.Alle(id);
        var konten = Kontenbefunde.Rechne([.. alle.Select(b => b.Ergebnis)]);
        return new
        {
            akte.DatenVom,
            bewertung?.Regelstand,
            bewertung?.Schwellen,
            Veraltet = Bewertungen.Veraltet(bewertung, satz, einstellungen.Lesen(), einstellungen.Grenzwerte()),
            ListeVom = bewertung?.Programme?.ListeVom,
            // Immer über alle Befunde, unabhängig vom Filter
            Zahlen = alle.GroupBy(b => b.Ergebnis.Regel.Bereich).ToDictionary(g => g.Key,
                g => Enum.GetValues<Status>().ToDictionary(s => s, s => g.Count(b => b.Ergebnis.Status == s))),
            Aufgaben = aufgaben,
            Gruende = Gruende.Aus(alle, daten),
            Auswahl = bearbeitungen.Gewaehlt(id),
            Vorschlag = Aufgaben.Vorschlag(aufgaben),
            Befunde = alle.Where(b => (status is null || b.Ergebnis.Status == status) && (schwere is null || b.Ergebnis.Regel.Schwere == schwere)
                    && (string.IsNullOrEmpty(bereich) || b.Ergebnis.Regel.Bereich == bereich) && (akzeptiert is null || b.Akzeptiert == akzeptiert))
                .Select(b => new
                {
                    b.Ergebnis.Regel, b.Ergebnis.Status, b.Ergebnis.Gelesen, b.Ergebnis.Grund, b.Ergebnis.Betroffen, b.Ergebnis.Geprueft,
                    Einzeln = b.Ergebnis.Einzeln.Select(e => new { e.System, e.Status, e.Gelesen, GelesenWorte = Worte.Gelesen(b.Ergebnis.Regel, e.Gelesen), e.Grund, e.Einzelheiten, e.Rolle }),
                    Name = Worte.Name(b.Ergebnis.Regel, heutige.GetValueOrDefault(b.Ergebnis.Regel.Id)), GelesenWorte = Worte.Gelesen(b.Ergebnis), SollWorte = b.Ergebnis.Regel.Pruefung is null ? null : Worte.Soll(b.Ergebnis.Regel),
                    b.Ergebnis.Auffaellig, b.Ergebnis.Weggelassen,
                    b.Ergebnis.Einzelheiten, b.Ergebnis.EinzelheitenGesamt, b.Ergebnis.Luecken, b.Ergebnis.LueckenGesamt, b.Ergebnis.LueckenAusgenutzt, b.Ergebnis.BehobenAb,
                    b.Ergebnis.Herkunft, b.Ergebnis.Zustand, b.Ergebnis.Zustandsbezug, Verbindungsbezug = b.Ergebnis.Verbindungsbezug?.Select(v => stand.TryGetValue(v.RegelId, out var bei) ? v with { Titel = bei.Titel } : v), ZustandBei = b.Ergebnis.ZustandBei?.Select(v => stand.TryGetValue(v.RegelId, out var anderer) ? v with { Titel = anderer.Titel } : v), WeitereBefunde = konten.GetValueOrDefault(b.Ergebnis.Regel.Id),
                    FuerServer = b.Ergebnis.Regel.NurServer, b.Ergebnis.Eingrenzung, Codeart = Codeart(b.Ergebnis.Regel), Lesestand = b.Ergebnis.Regel.Ereignis is { } ereignis ? Ereignisse.Lesestand(ereignis, b.Ergebnis.Regel.NurServer ? server : worker) : null,
                    Vorkommen = b.Ergebnis.Vorkommen?.Select(v => new { v.System, v.Programm, v.Modul, v.Code, v.Anzahl, v.Benutzer, v.Erstes, v.Letztes, v.Zeitpunkte, v.ProgrammVersion, v.ModulVersion, v.Grund, v.Name, v.Einstufung, v.NachStart, v.Dotnet, v.Dotnetfehler,
                        Ursache = Codeart(b.Ergebnis.Regel) is { } art ? Code(b.Ergebnis.Regel, art, art == Codeeintrag.Neustart ? v.Grund : v.Code) : null }),
                    Zusammenhang = b.Ergebnis.Zusammenhang is { } z ? Zeige(z, (art, code) => Code(b.Ergebnis.Regel, art, code), stand) : null,
                    b.Titel, b.Begruendung, b.Massnahme, b.Bearbeitet, b.Akzeptiert, b.AkzeptiertWeil, b.Hinweis, b.NichtGelesen,
                    Anleitungsbild.Zu(b, anleitungen, listen, stand, begonnen.GetValueOrDefault(b.Ergebnis.Regel.Id))?.Fortschritt,
                    GelesenVorHaekchen = Kontrolle.VorHaekchen(begonnen.GetValueOrDefault(b.Ergebnis.Regel.Id), b.Ergebnis.Regel, daten, TimeZoneInfo.Local),
                    Kontrolle = bewertung is null ? null : Zeige(Kontrolle.Rechne(begonnen.GetValueOrDefault(b.Ergebnis.Regel.Id), b.Ergebnis, daten, satz.Ausnahmen, bewertung.Schwellen, TimeZoneInfo.Local), b.Ergebnis.Regel),
                }),
        };
    }

    private static object? Zeige(Kontrolle? k, Regel r)
    {
        // Von Konten ist nur die Anzahl gemerkt, von Ereignissen, wie oft sie vorkamen
        string Wert(string w) => w.Length == 0 ? "" : r.Ereignis is not null ? w + "-mal" : r.Einzelheiten is not null ? w : Worte.Gelesen(r, w);
        return k is null ? null : new
        {
            k.Stand, k.Weg, k.Behebend, k.Gelesen, k.RegelGeaendert, k.Tage, k.Noetig,
            Systeme = k.Systeme.Select(z => new { z.System, z.Rolle, z.Stand, z.Grund, Vorher = Wert(z.Vorher), z.VorherGelesen, Nachher = Wert(z.Nachher), z.NachherGelesen }),
        };
    }

    /// <param name="stand">Alle Befunde nach Regel: Ein Verweis nennt Titel und Ergebnis, auch wenn der Filter den Befund ausblendet.</param>
    private static object Zeige(Zusammenhangsbild z, Func<string, string, Codeeintrag?> ursache, Dictionary<string, Befund> stand) => new
    {
        z.Ausloeser, z.EinzelheitenFehlen, z.Bluescreen, z.Richtlinien,
        Vorfaelle = z.Vorfaelle.Select(v => new { v.System, v.Zeit, v.Grund, v.Code, v.Davor, Ursache = ursache(Codeeintrag.Neustart, v.Grund.Length > 0 ? v.Grund : "keine Angabe"), Stoppcode = ursache(Codeeintrag.Bluescreen, v.Code) }),
        Funde = z.Funde.Select(f => new { f.Name, f.Einstufung, f.Worker, f.Zuletzt, f.Bereinigt, f.Aktion, f.Gescheitert, f.Code, Ursache = ursache(Codeeintrag.Defender, f.Code) }),
        Verweise = z.Ausloeser.Select(a => a.RegelId).Concat(z.Vorfaelle.SelectMany(v => v.Davor).Select(d => d.RegelId)).Concat(z.Bluescreen is { } s ? [s.RegelId] : []).Distinct().Where(stand.ContainsKey)
            .ToDictionary(id => id, id => new { stand[id].Titel, stand[id].Ergebnis.Status }),
    };

    private static string Codename(string art) => art switch
    {
        Codeeintrag.Bluescreen => "Bluescreen", Codeeintrag.Absturz => "Absturz", Codeeintrag.Neustart => "Neustart", Codeeintrag.Dienst => "Dienst",
        Codeeintrag.Richtlinie => "Gruppenrichtlinie", Codeeintrag.Einstellung => "Einstellung aus Gruppenrichtlinie", Codeeintrag.Netzanmeldung => "Netzanmeldung", _ => "Defender",
    };

    /// <summary>Welche Codes ein Ereignis nennt. Leer, wenn die Liste dazu nichts enthält.</summary>
    internal static string? Codeart(Regel regel) => regel.Ereignis?.Ereignisse.Select(e => (e.Quelle, e.Id) switch
    {
        ("Application Error", 1000) => Codeeintrag.Absturz,
        ("Microsoft-Windows-WER-SystemErrorReporting", 1001) => Codeeintrag.Bluescreen,
        ("Microsoft-Windows-Kernel-Power", 41) => Codeeintrag.Neustart,
        ("Service Control Manager", 7000 or 7001) => Codeeintrag.Dienst,
        ("Microsoft-Windows-GroupPolicy", 1058) => Codeeintrag.Richtlinie,
        (_, 4098) when e.Quelle.StartsWith("Group Policy ", StringComparison.Ordinal) => Codeeintrag.Einstellung,
        ("NETLOGON", 5719) => Codeeintrag.Netzanmeldung,
        ("Microsoft-Windows-Windows Defender", 1008 or 1118 or 1119 or 2001 or 2003 or 3002) => Codeeintrag.Defender,
        _ => null,
    }).FirstOrDefault(a => a is not null);

    private static IResult Erledigt(Action arbeit)
    {
        arbeit();
        return Results.NoContent();
    }
}
