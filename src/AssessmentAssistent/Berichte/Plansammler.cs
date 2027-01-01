using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Berichte;

/// <param name="Systeme">Namen der betroffenen Systeme, oder «Active Directory», «Entra ID» und «Citrix».</param>
public sealed record Planmassnahme(int Nummer, string Titel, Schwere Schwere, Aufwand? Aufwand, int Befunde, IReadOnlyList<string> Systeme, IReadOnlyList<string> Schritte);

/// <param name="Massnahme">Nummer auf dem Blatt «Massnahmen». Leer, wenn die Abweichung bewusst akzeptiert ist.</param>
/// <param name="Seither">«neu», «unverändert» oder «nicht vergleichbar». Leer ohne früheres Assessment.</param>
public sealed record Planbefund(int? Massnahme, string RegelId, string Titel, string Bereich, Schwere Schwere, string Gelesen, string Vorgabe, bool Erfahrungswert, int Betroffen, int Geprueft,
    IReadOnlyList<string> Systeme, string Empfehlung, string Quelle, string? AkzeptiertWeil, string Seither);

/// <param name="NichtPruefbar">So viele Regeln liessen sich nicht prüfen, auch weil etwas nicht gelesen ist.</param>
public sealed record Planinhalt(string Kunde, DateTime DatenVom, string Regelstand, IReadOnlyList<Planmassnahme> Massnahmen, IReadOnlyList<Planbefund> Befunde, int NichtPruefbar,
    Vergleichsakte? VerglichenMit, bool Demo)
{
    public string Dateiname => Berichtsinhalt.Dateiname(Kunde, "Massnahmenplan", DateOnly.FromDateTime(DatenVom), "xlsx", Demo);
}

/// <summary>Stellt den Massnahmenplan aus der gespeicherten Bewertung zusammen. Kontonamen bleiben in der App, der Plan geht durch viele Hände.</summary>
public sealed class Plansammler(Datenbank db, Vergleiche vergleiche, Listen listen)
{
    public Planinhalt Sammle(long akteId)
    {
        var vergleich = vergleiche.Lies(akteId, null);
        var seither = vergleich.Bild?.Zeilen.ToDictionary(z => z.RegelId, z => z.Stand switch { Vergleichsstand.Neu => "neu", Vergleichsstand.Unveraendert => "unverändert", _ => "nicht vergleichbar" });
        return db.Lesen(v =>
        {
            var akte = Aktenablage.Hole(v, akteId);
            var bewertung = Berichtssammler.VerlangeBewertung(v, akteId);
            var befunde = Bearbeitungen.Befunde(v, akteId).ToDictionary(b => b.Ergebnis.Regel.Id);
            var aufgaben = Aufgaben.Aus([.. befunde.Values], listen.Aufgaben);
            Planmassnahme[] massnahmen = [.. aufgaben.Select((a, i) =>
            {
                Befund[] eigene = [.. a.RegelIds.Select(id => befunde[id])];
                return new Planmassnahme(i + 1, a.Titel, a.Schwere, a.Aufwand, eigene.Length, [.. eigene.SelectMany(Systeme).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)],
                    a.Schritte.Count > 0 ? a.Schritte : Schritte(eigene[0]));
            })];
            var nummern = aufgaben.SelectMany((a, i) => a.RegelIds.Select(id => (id, Nummer: i + 1))).ToDictionary(x => x.id, x => x.Nummer);
            return new Planinhalt(akte.Name, akte.DatenVom!.Value, bewertung.Regelstand, massnahmen,
                [.. befunde.Values.Where(b => b.Ergebnis.Status == Status.Abweichend)
                    .Select(b => Zeile(b, nummern.TryGetValue(b.Ergebnis.Regel.Id, out var n) ? n : null, bewertung.Schwellen, seither?.GetValueOrDefault(b.Ergebnis.Regel.Id) ?? ""))
                    .OrderBy(b => b.Massnahme ?? int.MaxValue).ThenBy(b => b.Schwere).ThenBy(b => b.RegelId, StringComparer.Ordinal)],
                befunde.Values.Count(b => b.Ergebnis.Status == Status.NichtPruefbar), vergleich.Mit, db.IstDemo);
        });
    }

    /// <summary>Hat der Berater die Massnahme selbst beschrieben, gilt sein Text.</summary>
    private static IReadOnlyList<string> Schritte(Befund b) => b.Massnahme == b.Ergebnis.Regel.Massnahme && b.Ergebnis.Regel.Schritte is { Count: > 0 } schritte ? schritte : [b.Massnahme];

    private static IEnumerable<string> Systeme(Befund b) => b.Ergebnis.Regel.Bereich is "ad" or Mandant.Einstellungen or Verbindungsfehler.Bereich ? [Berichtssammler.Name(b.Ergebnis.Regel.Bereich)]
        : b.Ergebnis.Einzeln.Where(e => e.Status == Status.Abweichend).Select(e => e.System).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase);

    private static Planbefund Zeile(Befund b, int? massnahme, Schwellen schwellen, string seither)
    {
        var (e, r) = (b.Ergebnis, b.Ergebnis.Regel);
        var vorgabe = r.Pruefung is not null ? Worte.Soll(r) : r.Ereignis is not null ? Vorgabetext.Aus(r, schwellen) : r.Programm is { } p ? Vorgabetext.Aus(p, e.BehobenAb) : "";
        return new(massnahme, r.Id, b.Titel, Berichtssammler.Name(r.Bereich), r.Schwere, Worte.Gelesen(e), vorgabe, r.Erfahrungswert || r.Ereignis is not null, e.Betroffen, e.Geprueft,
            [.. Systeme(b)], b.Massnahme, r.Quelle, b.Akzeptiert ? b.AkzeptiertWeil : null, seither);
    }
}
