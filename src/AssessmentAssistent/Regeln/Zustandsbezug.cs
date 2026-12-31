namespace AssessmentAssistent.Regeln;

public sealed record Einzelwert(string System, string Gelesen);

/// <param name="Betroffen">Systeme mit dem Ereignis, die auch hier abweichen.</param>
/// <param name="OhneEreignis">So viele Systeme haben das Ereignis nicht und sind hier geprüft.</param>
/// <param name="Auch">So viele davon sind hier trotzdem auffällig. Das spricht gegen einen Zusammenhang.</param>
/// <param name="Platz">Gelesen ist der freie Platz auf dem Laufwerk von Windows. Sonst die Belegung der Auslagerungsdatei.</param>
public sealed record Zustandshinweis(string RegelId, string Titel, bool Platz, IReadOnlyList<Einzelwert> Betroffen, int OhneEreignis, int Auch);

public sealed record Speichergruppe(int GB, IReadOnlyList<string> Systeme);

/// <param name="Von">Wann der Zustand der Systeme mit dem Ereignis gelesen ist.</param>
/// <param name="Arbeitsspeicher">Nur bei knappem Speicher und nur, wenn sich die Grössen unterscheiden.</param>
public sealed record Zustandsbezug(DateTime? Von, DateTime? Bis, IReadOnlyList<Zustandshinweis> Hinweise, IReadOnlyList<Speichergruppe> Arbeitsspeicher);

/// <summary>
/// Verbindet Abstürze und knappen Speicher mit dem Zustand beim Lesen. Ein Moment, kein Verlauf: beteiligt, nie bewiesen.
/// Welche Regeln zusammengehören, zeigen Ereignis und Pfad, nicht die Kennung.
/// </summary>
public static class Zustandsbezuege
{
    private static readonly EreignisId Absturz = new("Application Error", 1000), Knapp = new("Microsoft-Windows-Resource-Exhaustion-Detector", 2004);
    private static readonly string[] Pfade = [Zustand.PfadSystem, Zustand.PfadAuslagerung];

    public static IReadOnlyList<Ergebnis> Verbinde(IReadOnlyList<Ergebnis> alle, IReadOnlyList<SystemDaten> systeme)
    {
        Ergebnis[] zustand = [.. Pfade.SelectMany(p => alle.Where(e => e.Status == Status.Abweichend && e.Regel.Pruefung?.Pfade[0] == p))];
        if (zustand.Length == 0) return alle;
        var bezuege = alle.Where(e => e.Status == Status.Abweichend && e.Regel.Ereignis?.Ereignisse.Any(x => x == Absturz || x == Knapp) == true)
            .Select(e => (e.Regel, Bezug: Rechne(e, zustand, systeme))).Where(x => x.Bezug is not null).ToDictionary(x => x.Regel, x => x.Bezug!);
        return [.. alle.Select(e => bezuege.TryGetValue(e.Regel, out var bezug) ? e with { Zustandsbezug = bezug }
            : bezuege.Where(b => b.Value.Hinweise.Any(h => h.RegelId == e.Regel.Id)).Select(b => new Verweis(b.Key.Id, b.Key.Titel)).ToArray() is { Length: > 0 } bei ? e with { ZustandBei = bei } : e)];
    }

    private static Zustandsbezug? Rechne(Ergebnis ereignis, Ergebnis[] zustand, IReadOnlyList<SystemDaten> systeme)
    {
        var rolle = ereignis.Regel.NurServer ? "Server" : "Worker";
        var mit = (ereignis.Vorkommen ?? []).Select(v => v.System).ToHashSet();
        var ohne = ereignis.Einzeln.Where(e => e.Status == Status.Erfuellt && !mit.Contains(e.System)).Select(e => e.System).ToHashSet();
        var hinweise = new List<Zustandshinweis>();
        foreach (var z in zustand)
        {
            Einzelergebnis[] geprueft = [.. z.Einzeln.Where(e => (e.Rolle ?? rolle) == rolle && e.Status is Status.Abweichend or Status.Erfuellt)];
            Einzelwert[] betroffen = [.. geprueft.Where(e => e.Status == Status.Abweichend && mit.Contains(e.System)).Select(e => new Einzelwert(e.System, e.Gelesen))];
            if (betroffen.Length == 0) continue;
            Einzelergebnis[] andere = [.. geprueft.Where(e => ohne.Contains(e.System))];
            hinweise.Add(new(z.Regel.Id, z.Regel.Titel, z.Regel.Pruefung!.Pfade[0] == Zustand.PfadSystem, betroffen, andere.Length, andere.Count(e => e.Status == Status.Abweichend)));
        }
        if (hinweise.Count == 0) return null;

        var namen = hinweise.SelectMany(h => h.Betroffen).Select(b => b.System).ToHashSet();
        var (von, bis) = Zustand.Zeitraum(systeme.Where(s => s.Modus == rolle && namen.Contains(s.System)));
        Speichergruppe[] speicher = !ereignis.Regel.Ereignis!.Ereignisse.Contains(Knapp) ? [] : [.. systeme.Where(s => s.Modus == rolle && (mit.Contains(s.System) || ohne.Contains(s.System)))
            .Select(s => (s.System, GB: Zustand.ArbeitsspeicherGB(s))).Where(s => s.GB is not null).GroupBy(s => s.GB!.Value).OrderBy(g => g.Key).Select(g => new Speichergruppe(g.Key, [.. g.Select(s => s.System)]))];
        return new(von, bis, hinweise, speicher.Length > 1 ? speicher : []);
    }
}
