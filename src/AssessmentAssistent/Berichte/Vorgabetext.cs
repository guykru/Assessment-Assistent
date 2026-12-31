using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Berichte;

/// <summary>Beschreibt die Vorgabe einer Regel in den Worten der Oberfläche, siehe «vorgabe» in 04-befunde.js.</summary>
public static class Vorgabetext
{
    public static string Aus(Bedingung b)
    {
        var oder = string.Join(" oder ", b.Sollwerte);
        return b.Vergleich switch
        {
            Vergleich.Gleich => oder,
            Vergleich.Mindestens => "mindestens " + oder,
            Vergleich.Hoechstens => "höchstens " + oder,
            Vergleich.Enthaelt => "enthält " + string.Join(", ", b.Sollwerte),
            Vergleich.Fehlt when b.Sollwerte.Count == 0 => "nicht gesetzt",
            Vergleich.EnthaeltMuster => "Eintrag wie " + string.Join(" und ", b.Sollwerte),
            Vergleich.NurMuster => "nur Einträge wie " + string.Join(", ", b.Sollwerte),
            Vergleich.Fehlt or Vergleich.FehltMuster => "ohne " + string.Join(", ", b.Sollwerte.Take(3)) + (b.Sollwerte.Count > 3 ? $" und {b.Sollwerte.Count - 3} weitere" : ""),
            Vergleich.Anzahl => "Anzahl " + oder,
            _ => throw new ArgumentOutOfRangeException(nameof(b)),
        };
    }

    /// <summary>Nur für Regeln zu Ereignissen.</summary>
    public static string Aus(Regel r, Schwellen s) => r.Ereignis!.AbEinem ? "Schon ab einem Ereignis"
        : !r.NurServer ? Schwelle(s) : $"Ab {s.MindestensAnzahl}-mal auf demselben Server oder auf {s.MindestensWorker} {(s.MindestensWorker == 1 ? "Server" : "Servern")}";

    public static string Aus(Programmvorgabe p, string? behobenAb) => behobenAb is null ? $"Keine Lücke, deren Korrektur seit {p.Frist} Tagen bekannt ist" : behobenAb;

    public static string Schwelle(Schwellen s) => $"Ab {s.MindestensWorker} {(s.MindestensWorker == 1 ? "Worker" : "Workern")} oder {s.MindestensAnzahl}-mal";

    /// <summary>Leer bei Bewertungen von früher.</summary>
    public static string Mindestdauer(Schwellen s) => s.MindestensTage is { } tage ? $"«kein Ereignis» erst ab {tage} {(tage == 1 ? "gelesenem Tag" : "gelesenen Tagen")}" : "";
}
