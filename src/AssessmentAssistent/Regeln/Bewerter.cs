namespace AssessmentAssistent.Regeln;

/// <param name="Betroffen">Anzahl Systeme mit einer Abweichung.</param>
/// <param name="Geprueft">Anzahl Systeme mit einer Aussage, also ohne «nicht prüfbar» und «nicht anwendbar».</param>
public sealed record Ergebnis(Regel Regel, Status Status, string Gelesen, string Grund, int Betroffen, int Geprueft,
    IReadOnlyList<Einzelergebnis> Einzeln, IReadOnlyList<Auffaelligkeit>? Auffaellig = null);

/// <summary>Gleiches Programm und gleiches Modul über der Schwelle.</summary>
/// <param name="Code">Der häufigste Fehlercode.</param>
public sealed record Auffaelligkeit(string Programm, string Modul, string Code, int Anzahl, int Worker);

/// <summary>Bewertet alle Regeln über alle Systeme einer Akte. Gleiche Eingabe ergibt immer das gleiche Ergebnis.</summary>
public static class Bewerter
{
    public static IReadOnlyList<Ergebnis> Bewerte(Regelsatz satz, IReadOnlyList<SystemDaten> systeme, Schwellen schwellen)
    {
        var geordnet = systeme.OrderBy(s => s.System, StringComparer.Ordinal).ToArray();
        return [.. satz.Regeln.Select(r => FasseZusammen(r, geordnet, satz.Ausnahmen, schwellen))];
    }

    /// <summary>Bis zu drei Abweichungen: nach Schwere, bei gleicher Schwere nach Regel-ID.</summary>
    public static IReadOnlyList<Ergebnis> Vorschlag(IEnumerable<Ergebnis> ergebnisse, IReadOnlySet<string> akzeptiert) =>
        [.. ergebnisse.Where(e => e.Status == Status.Abweichend && !akzeptiert.Contains(e.Regel.Id))
            .OrderBy(e => e.Regel.Schwere).ThenBy(e => e.Regel.Id, StringComparer.Ordinal).Take(3)];

    private static Ergebnis FasseZusammen(Regel regel, SystemDaten[] systeme, IReadOnlyList<Ausnahme> ausnahmen, Schwellen schwellen)
    {
        var (modus, name) = regel.GiltFuer switch
        {
            "citrix-worker" => ("Worker", "Worker"),
            "verwaltungsserver" => ("Verwaltungsserver", "Verwaltungsserver"),
            "entra-id" => ("EntraId", "Entra ID"),
            _ => throw new ArgumentException($"Unbekanntes Ziel: {regel.GiltFuer}", nameof(regel)),
        };
        SystemDaten[] passend = [.. systeme.Where(s => s.Modus == modus)];
        if (regel.Ereignis is not null && passend.Length > 0) return Ereignisse.Pruefe(regel, ausnahmen, passend, schwellen);
        // Von weiteren Workern liest der Sammler nur Ereignisse. Für andere Regeln sind sie keine Lücke, solange ein Worker voll gelesen ist.
        if (passend.Any(s => !NurEreignisse(s))) passend = [.. passend.Where(s => !NurEreignisse(s))];
        Einzelergebnis[] einzeln = [.. passend.Select(s => Pruefer.Pruefe(regel, s))];
        if (einzeln.Length == 0) return new(regel, Status.NichtPruefbar, "", $"ZIP «{name}» fehlt", 0, 0, einzeln);

        int Anzahl(Status s) => einzeln.Count(e => e.Status == s);
        var status = Anzahl(Status.Abweichend) > 0 ? Status.Abweichend
            : Anzahl(Status.NichtPruefbar) > 0 ? Status.NichtPruefbar
            : Anzahl(Status.Erfuellt) > 0 ? Status.Erfuellt : Status.NichtAnwendbar;
        return new(regel, status, Werte(einzeln), Luecken(einzeln),
            Anzahl(Status.Abweichend), Anzahl(Status.Abweichend) + Anzahl(Status.Erfuellt), einzeln);
    }

    private static bool NurEreignisse(SystemDaten s) => s.Bereiche.Count == 1 && s.Bereiche.ContainsKey(Ereignisse.Bereich);

    private static string Werte(Einzelergebnis[] einzeln)
    {
        var gruppen = einzeln.Where(e => e.Gelesen.Length > 0).GroupBy(e => e.Gelesen, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal).ToArray();
        return gruppen.Length == 1 ? gruppen[0].Key : string.Join(", ", gruppen.Select(g => $"{g.Key} ({Systeme(g.Count())})"));
    }

    // Auch neben einer Abweichung muss sichtbar bleiben, dass einzelne Systeme keine Aussage zuliessen.
    internal static string Luecken(IReadOnlyList<Einzelergebnis> einzeln)
    {
        var offen = einzeln.Where(e => e.Status == Status.NichtPruefbar).ToArray();
        return offen.Length == 0 ? "" : $"{Systeme(offen.Length)} nicht prüfbar: "
            + string.Join("; ", offen.Select(e => e.Grund).Distinct().Order(StringComparer.Ordinal));
    }

    private static string Systeme(int anzahl) => anzahl == 1 ? "1 System" : $"{anzahl} Systeme";
}
