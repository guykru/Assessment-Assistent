using System.Text.Json;
using AssessmentAssistent.Akten;

namespace AssessmentAssistent.Regeln;

public enum Vergleichsstand { Neu, Behoben, Unveraendert, NichtVergleichbar }

/// <param name="Damals">Ergebnis in Worten, zum Beispiel «2 von 3 Systemen».</param>
/// <param name="Grund">Warum sich die beiden Ergebnisse nicht vergleichen lassen, sonst leer.</param>
/// <param name="Hinweis">Was beim Lesen zu beachten ist, sonst leer.</param>
/// <param name="Akzeptiert">Die heutige Abweichung ist bewusst akzeptiert.</param>
public sealed record Vergleichszeile(string RegelId, string Titel, string Bereich, Schwere Schwere, Vergleichsstand Stand, string Damals, string Heute, string Grund, string Hinweis, bool Akzeptiert);

/// <param name="Zeilen">Jede Regel, die auf mindestens einer Seite abweicht.</param>
/// <param name="Erfuellt">So viele Regeln waren damals erfüllt und sind es heute.</param>
/// <param name="OhneAussage">So viele weichen nirgends ab und sind nicht auf beiden Seiten erfüllt.</param>
public sealed record Vergleichsbild(IReadOnlyList<Vergleichszeile> Zeilen, int Erfuellt, int OhneAussage);

/// <summary>Vergleicht zwei gespeicherte Bewertungen. Reine Logik. Im Zweifel «nicht vergleichbar»: Ein falsches «behoben» wäre schlimmer als eine Lücke.</summary>
public static class Assessmentvergleich
{
    private const string AnderePruefung = "Die Regel prüft heute anders als damals", BeiwerkUnklar = "Es ist nicht für beide Bewertungen festgehalten, welche Ausnahmen oder Rollen galten";

    public static Vergleichsbild Aus(IReadOnlyList<Befund> damals, Schwellen damalsSchwellen, IReadOnlyList<Befund> heute, Schwellen heuteSchwellen)
    {
        var (alt, neu) = (damals.ToDictionary(b => b.Ergebnis.Regel.Id), heute.ToDictionary(b => b.Ergebnis.Regel.Id));
        var andereSchwellen = damalsSchwellen with { WarnfristTage = heuteSchwellen.WarnfristTage } != heuteSchwellen;
        var (zeilen, erfuellt, ohneAussage) = (new List<Vergleichszeile>(), 0, 0);
        foreach (var id in alt.Keys.Union(neu.Keys))
        {
            var (a, n) = (alt.GetValueOrDefault(id), neu.GetValueOrDefault(id));
            if (Weicht(a) || Weicht(n)) zeilen.Add(Zeile(a, n, andereSchwellen));
            else if (Erfuellt(a) && Erfuellt(n)) erfuellt++;
            else ohneAussage++;
        }
        return new([.. zeilen.OrderBy(z => z.Stand).ThenBy(z => z.Schwere).ThenBy(z => z.RegelId, StringComparer.Ordinal)], erfuellt, ohneAussage);
    }

    private static bool Weicht(Befund? b) => b?.Ergebnis.Status == Status.Abweichend;
    private static bool Erfuellt(Befund? b) => b?.Ergebnis.Status == Status.Erfuellt;

    private static Vergleichszeile Zeile(Befund? alt, Befund? neu, bool andereSchwellen)
    {
        var aktuell = (neu ?? alt)!;
        var regel = aktuell.Ergebnis.Regel;
        var (stand, grund, hinweis) = Urteil(alt?.Ergebnis, neu?.Ergebnis, andereSchwellen);
        return new(regel.Id, aktuell.Titel, regel.Bereich, regel.Schwere, stand, Wert(alt), Wert(neu), grund, hinweis, neu?.Akzeptiert ?? false);
    }

    private static (Vergleichsstand Stand, string Grund, string Hinweis) Urteil(Ergebnis? alt, Ergebnis? neu, bool andereSchwellen)
    {
        static (Vergleichsstand, string, string) Nicht(string grund) => (Vergleichsstand.NichtVergleichbar, grund, "");
        if (alt is null) return Nicht("Diese Regel gab es damals noch nicht");
        if (neu is null) return Nicht("Diese Regel gibt es heute nicht mehr");
        if (Offen(alt) is { } damals) return Nicht("Damals " + damals);
        if (Offen(neu) is { } heute) return Nicht("Heute " + heute);

        var anders = Pruefweise(alt.Regel) != Pruefweise(neu.Regel) || alt.Beiwerk is { } a && neu.Beiwerk is { } n && a != n || andereSchwellen && neu.Regel.Ereignis is { AbEinem: false };
        if (alt.Status == neu.Status) return (Vergleichsstand.Unveraendert, "", anders ? AnderePruefung : "");
        if (anders) return Nicht(AnderePruefung);
        // Bewertungen bis App 0.1.24 halten das nicht fest. Auch eine neue Ausnahme kann den Befund aufgelöst haben
        if (alt.Beiwerk is null != neu.Beiwerk is null) return Nicht(BeiwerkUnklar);
        var (stand, betroffen, andere) = neu.Status == Status.Abweichend ? (Vergleichsstand.Neu, neu, alt) : (Vergleichsstand.Behoben, alt, neu);
        if (OhneSystem(neu.Regel)) return (stand, "", "");

        // Ein ausgetauschter Worker hat nichts behoben, und ein bisher nicht gelesener weicht vielleicht schon lange ab.
        var gelesen = andere.Einzeln.Where(e => e.Status is Status.Erfuellt or Status.Abweichend).Select(e => e.System).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var systeme = betroffen.Einzeln.Where(e => e.Status == Status.Abweichend).Select(e => e.System).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var fehlen = systeme.Count(s => !gelesen.Contains(s));
        var neuer = stand == Vergleichsstand.Neu;
        if (fehlen == systeme.Length) return Nicht(neuer ? "Keines der heute betroffenen Systeme war damals gelesen" : "Keines der damals betroffenen Systeme ist heute gelesen");
        if (fehlen == 0) return (stand, "", "");
        // Ein ausgeschalteter Worker kann noch immer abweichen: «Behoben» gilt erst, wenn jedes damals betroffene System heute erfüllt
        if (!neuer) return Nicht(fehlen == 1 ? "Ein damals betroffenes System ist heute nicht gelesen" : $"{fehlen} damals betroffene Systeme sind heute nicht gelesen");
        return (stand, "", fehlen == 1 ? "Ein heute betroffenes System war damals nicht gelesen" : $"{fehlen} heute betroffene Systeme waren damals nicht gelesen");
    }

    private static string? Offen(Ergebnis e) => e.Status switch { Status.NichtPruefbar => "nicht prüfbar", Status.NichtAnwendbar => "nicht anwendbar", _ => null };

    /// <summary>Verzeichnis, Mandant und Citrix gehören keinem einzelnen System, gleich von wo sie gelesen sind.</summary>
    private static bool OhneSystem(Regel r) => r.Bereich is "ad" or Mandant.Einstellungen or Verbindungsfehler.Bereich;

    private static string Wert(Befund? b) => b?.Ergebnis switch
    {
        null => "–",
        { Status: Status.Abweichend } e when OhneSystem(e.Regel) => "weicht ab",
        { Status: Status.Abweichend } e => $"{e.Betroffen} von {e.Geprueft} {(e.Geprueft == 1 ? "System" : "Systemen")}",
        { Status: Status.Erfuellt } => "erfüllt",
        var e => Offen(e)!,
    };

    /// <summary>Was die Regel prüft, ohne Texte, Quelle und Schwere.</summary>
    private static string Pruefweise(Regel r) => JsonSerializer.Serialize(new { r.Pruefung, r.NurWenn, r.Standardwert, r.Ereignis, r.Programm });
}
