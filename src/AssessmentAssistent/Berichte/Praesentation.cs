using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Berichte;

public sealed record Praesentationsbefund(string Titel, string Bereich, Schwere Schwere, string Begruendung, string Massnahme, bool Erfahrungswert);

/// <param name="Weil">Die Begründung des Beraters, wörtlich.</param>
public sealed record Akzeptiert(string Titel, Schwere Schwere, string Weil);

/// <summary>Was der Kunde im Gespräch sieht: eine einzige Akte, ohne Namen von Servern und Konten.</summary>
public sealed record Praesentation(string Kunde, DateTime DatenVom, string Regelstand, IReadOnlyList<Praesentationsbefund> Befunde,
    IReadOnlyList<Bereichszeile> Bereiche, Stabilitaet? Stabilitaet, IReadOnlyList<Akzeptiert> Akzeptiert, bool Demo);

public sealed class Praesentationssammler(Datenbank db)
{
    public Praesentation Sammle(long akteId) => db.Lesen(v =>
    {
        var akte = Aktenablage.Hole(v, akteId);
        var bewertung = Berichtssammler.VerlangeBewertung(v, akteId);
        var (befunde, systeme, auswahl) = (Bearbeitungen.Befunde(v, akteId), Importe.Daten(v, akteId), Bearbeitungen.Gewaehlt(v, akteId));
        Berichtssammler.VerlangeAuswahl(befunde, auswahl);
        var stabilitaet = Uebersicht.Stabilitaet(befunde, systeme, bewertung.Schwellen);

        return new Praesentation(akte.Name, akte.DatenVom!.Value, bewertung.Regelstand,
            [.. auswahl.Select(id => befunde.Single(b => b.Ergebnis.Regel.Id == id))
                .Select(b => new Praesentationsbefund(b.Titel, b.Ergebnis.Regel.Bereich, b.Ergebnis.Regel.Schwere, b.Begruendung, b.Massnahme,
                    b.Ergebnis.Regel.Erfahrungswert || b.Ergebnis.Regel.Ereignis is not null))],
            Uebersicht.Bereiche(befunde, systeme),
            stabilitaet is null ? null : stabilitaet with { Oben = [.. stabilitaet.Oben.Select(h => h with { Modul = "" })] },
            [.. befunde.Where(b => b.Akzeptiert).OrderBy(b => b.Ergebnis.Regel.Schwere).ThenBy(b => b.Ergebnis.Regel.Id, StringComparer.Ordinal)
                .Select(b => new Akzeptiert(b.Titel, b.Ergebnis.Regel.Schwere, b.AkzeptiertWeil!))],
            db.IstDemo);
    });
}
