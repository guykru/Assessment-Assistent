namespace AssessmentAssistent.Regeln;

/// <summary>
/// Verbindet abweichende Befunde über dasselbe Konto. Verglichen wird nur innerhalb desselben gelesenen Systems:
/// Gleiche Namen aus zwei Domänen sind zwei Konten.
/// </summary>
public static class Kontenbefunde
{
    /// <summary>Listen, die keine auffälligen Konten nennen: Richtlinien, Anwendungen und die Konten, von denen es zu wenige gibt.</summary>
    private static readonly string[] KeineKonten = ["ad/Richtlinien/Kennwort/Namen", "mandant/Anwendungen/Namen", "mandant/CloudAdmins/Namen", Mandant.PfadGeheimnisse + "Namen", Mandant.PfadZertifikate + "Namen"];

    public static bool NenntKonten(Regel regel) => regel.Einzelheiten is { } pfad && pfad.EndsWith("/Namen", StringComparison.Ordinal) && !KeineKonten.Contains(pfad);

    /// <summary>Bei den Operatoren nennt der Sammler die Gruppe hinter dem Konto.</summary>
    private static string Schluessel(string konto) => (konto.EndsWith("-Operatoren)", StringComparison.Ordinal) ? konto[..konto.LastIndexOf(" (", StringComparison.Ordinal)] : konto).ToUpperInvariant();

    /// <summary>Der Name für einen Befehl in der eigenen Domäne. Leer bei Konten aus einer anderen: Dort träfe der Befehl ein gleichnamiges Konto.</summary>
    public static string? Anmeldename(string konto)
    {
        var name = konto;
        if (name.EndsWith("-Operatoren)", StringComparison.Ordinal)) name = name[..name.LastIndexOf(" (", StringComparison.Ordinal)];
        if (name.EndsWith(Deaktiviert, StringComparison.Ordinal)) name = name[..^Deaktiviert.Length];
        return name.Contains('\\') || name.StartsWith("Fremdes Konto (", StringComparison.Ordinal) ? null : name;
    }

    private const string Deaktiviert = " (deaktiviert)";

    /// <returns>Je Regel: Konto und die übrigen Regeln, die es auch nennen. Konten ohne weiteren Befund fehlen.</returns>
    public static Dictionary<string, Dictionary<string, string[]>> Rechne(IReadOnlyList<Ergebnis> ergebnisse)
    {
        var nennungen = ergebnisse.Where(e => e.Status == Status.Abweichend && NenntKonten(e.Regel))
            .SelectMany(e => e.Einzeln.Where(x => x.Status == Status.Abweichend).SelectMany(x => (x.Einzelheiten ?? []).Select(konto => (e.Regel.Id, e.Regel.Bereich, x.System, Konto: konto)))).Distinct().ToArray();
        var jeKonto = nennungen.ToLookup(n => (n.Bereich, n.System, Schluessel(n.Konto)), n => n.Id);
        return nennungen.GroupBy(n => n.Id).ToDictionary(g => g.Key, g => g.GroupBy(n => n.Konto)
            .Select(k => (Konto: k.Key, Andere: k.SelectMany(n => jeKonto[(n.Bereich, n.System, Schluessel(n.Konto))]).Where(id => id != g.Key).Distinct().Order(StringComparer.Ordinal).ToArray()))
            .Where(k => k.Andere.Length > 0).ToDictionary(k => k.Konto, k => k.Andere));
    }
}
