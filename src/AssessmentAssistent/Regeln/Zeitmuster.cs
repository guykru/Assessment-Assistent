namespace AssessmentAssistent.Regeln;

/// <summary>In dieser Reihenfolge zeigt die App sie an.</summary>
public enum Musterart { Richtlinien, Abstand, Start, Benutzer, Ueberall }

/// <summary>Eine Beobachtung zu einem Ereignis, keine Ursache.</summary>
/// <param name="Minuten">Nur bei Abstand, gerundet auf 5, unter 10 Minuten auf 1.</param>
/// <param name="Treffer">Bei Richtlinien und Start: so viele der vergleichbaren Zeitpunkte passen.</param>
public sealed record Ereignismuster(Musterart Art, int Minuten = 0, int Treffer = 0, int Vergleichbar = 0);

/// <summary>Dasselbe Ereignis auf einem System.</summary>
/// <param name="Benutzer">0, wenn das Ereignis keinen Benutzer nennt.</param>
/// <param name="Zeitpunkte">Höchstens die letzten 20.</param>
public sealed record Musterquelle(string System, int Anzahl, int Benutzer, int NachStart, IReadOnlyList<DateTime> Zeitpunkte);

/// <summary>Erkennt Muster in Zeitpunkten und Anzahlen. Reine Logik, alle Zahlen sind Erfahrungswerte fleXunite.</summary>
public static class Zeitmuster
{
    private const int TrefferRichtlinien = 3, TrefferStart = 2, MindestensZeitpunkte = 6, MindestensBenutzer = 3, MindestensWorker = 3, MindestensLaeufe = 3;
    private const double Streuung = 0.2, Anteil = 0.8;
    internal static readonly TimeSpan NachLauf = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Zusammen = TimeSpan.FromMinutes(1), Kleinster = TimeSpan.FromMinutes(5), Groesster = TimeSpan.FromHours(12), KleinsterLauf = TimeSpan.FromMinutes(30);

    /// <param name="quellen">Je betroffenes System eine.</param>
    /// <param name="systeme">Alle Systeme, auf denen das Ereignis gelesen ist.</param>
    public static IReadOnlyList<Ereignismuster> Rechne(IReadOnlyList<Musterquelle> quellen, IReadOnlyList<SystemDaten> systeme, bool server)
    {
        if (quellen.Count == 0) return [];
        var liste = new List<Ereignismuster>();
        var richtlinien = quellen.Select(q => NachRichtlinien(q.System, q.Zeitpunkte, systeme)).ToArray();
        var (treffer, vergleichbar) = (richtlinien.Sum(r => r.Treffer), richtlinien.Sum(r => r.Vergleichbar));
        if (treffer >= TrefferRichtlinien && treffer * 2 >= vergleichbar) liste.Add(new(Musterart.Richtlinien, 0, treffer, vergleichbar));
        if (Abstand(quellen) is { } abstand) liste.Add(new(Musterart.Abstand, abstand));
        var (start, bekannt) = (quellen.Sum(q => q.NachStart), quellen.Sum(q => q.Zeitpunkte.Count));
        if (start >= TrefferStart && start * 2 >= bekannt) liste.Add(new(Musterart.Start, 0, start, bekannt));
        if (server) return liste;
        if (quellen.All(q => q.Benutzer == q.Anzahl) && Ereignisse.Summe(quellen.Select(q => q.Benutzer)) >= MindestensBenutzer) liste.Add(new(Musterart.Benutzer));
        var betroffen = quellen.Select(q => q.System).ToHashSet();
        if (systeme.Count >= MindestensWorker && systeme.All(s => betroffen.Contains(s.System)) && quellen.Max(q => q.Anzahl) <= 2L * quellen.Min(q => q.Anzahl)) liste.Add(new(Musterart.Ueberall));
        return liste;
    }

    /// <summary>Ohne Muster steht nichts in der gespeicherten Bewertung.</summary>
    internal static IReadOnlyList<Ereignismuster>? OderNichts(IReadOnlyList<Ereignismuster> muster) => muster.Count == 0 ? null : muster;

    /// <summary>Ergänzt die Muster je Programm und Modul.</summary>
    internal static IReadOnlyList<Auffaelligkeit>? MitMuster(Ergebnis e, IReadOnlyList<SystemDaten> systeme)
    {
        if (e.Auffaellig is not { Count: > 0 } auffaellig || e.Vorkommen is not { } vorkommen) return e.Auffaellig;
        SystemDaten[] gelesen = [.. systeme.Where(s => e.Regel.Ereignis!.Ereignisse.Any(x => Ereignisse.IstGelesen(x, s, e.Regel.Ereignis!.Protokoll)))];
        static bool Gleich(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
        return [.. auffaellig.Select(a => a with
        {
            Muster = OderNichts(Rechne([.. vorkommen.Where(v => Gleich(v.Programm, a.Programm) && Gleich(v.Modul, a.Modul)).GroupBy(v => v.System).Select(g =>
            {
                Vorkommen[] alle = [.. g];
                // Bei mehreren Einträgen könnte derselbe Benutzer in jedem vorkommen
                return new Musterquelle(g.Key, Ereignisse.Summe(alle.Select(v => v.Anzahl)), alle.Length == 1 ? alle[0].Benutzer : 0, alle.Sum(v => v.NachStart), [.. alle.SelectMany(v => v.Zeitpunkte)]);
            })], gelesen, e.Regel.NurServer)),
        })];
    }

    /// <summary>Wie viele Zeitpunkte kurz nach einer Aktualisierung der Richtlinien auf demselben System liegen.</summary>
    public static (int Treffer, int Vergleichbar) NachRichtlinien(string system, IReadOnlyList<DateTime> zeitpunkte, IReadOnlyList<SystemDaten> systeme)
    {
        if (systeme.FirstOrDefault(s => s.System == system) is not { } s || Laeufe(s) is not { } l) return (0, 0);
        DateTime[] vergleichbar = [.. Vergleichbar(s, l.Ab, zeitpunkte)];
        return (vergleichbar.Count(z => Trifft(z, l.Zeiten)), vergleichbar.Length);
    }

    internal static IEnumerable<DateTime> Vergleichbar(SystemDaten s, DateTime ab, IEnumerable<DateTime> zeitpunkte)
    {
        var eindeutig = Ereignisse.Eindeutig(s);
        return zeitpunkte.Where(z => z >= ab && eindeutig(z));
    }

    internal static bool Trifft(DateTime zeit, IEnumerable<DateTime> laeufe) => laeufe.Any(l => l <= zeit && zeit - l <= NachLauf);

    /// <summary>Leer, wenn nichts gelesen ist oder die Aktualisierungen so dicht folgen, dass Treffer meist Zufall wären.</summary>
    internal static (DateTime Ab, DateTime[] Zeiten)? Laeufe(SystemDaten s)
    {
        if (!s.Daten.TryGetValue(Ereignisse.Bereich, out var daten) || Ereignisse.Feld(daten, "Richtlinienlaeufe") is not { } l || Ereignisse.Zeit(l, "AeltesterEintrag") is not { } ab) return null;
        var eindeutig = Ereignisse.Eindeutig(s);
        DateTime[] alle = [.. Ereignisse.Zeitpunkte(l).Order()];
        return alle.Length < MindestensLaeufe || Median(Abstaende(alle)) < KleinsterLauf ? null : (ab, [.. alle.Where(eindeutig)]);
    }

    private static int? Abstand(IReadOnlyList<Musterquelle> quellen)
    {
        TimeSpan[] mediane = [.. quellen.Select(q => Regelmaessig(q.Zeitpunkte)).OfType<TimeSpan>().Order()];
        if (mediane.Length == 0 || mediane.Length * 2 < quellen.Count || mediane[^1] > mediane[0] * (1 + Streuung)) return null;
        var minuten = Median(mediane).TotalMinutes;
        return (int)(minuten < 10 ? Math.Round(minuten) : Math.Round(minuten / 5) * 5);
    }

    private static TimeSpan? Regelmaessig(IReadOnlyList<DateTime> zeitpunkte)
    {
        var zeiten = new List<DateTime>();
        foreach (var z in zeitpunkte.Order()) if (zeiten.Count == 0 || z - zeiten[^1] > Zusammen) zeiten.Add(z);
        if (zeiten.Count < MindestensZeitpunkte) return null;
        var abstaende = Abstaende(zeiten);
        var median = Median(abstaende);
        return median >= Kleinster && median <= Groesster && abstaende.Count(a => (a - median).Duration() <= median * Streuung) >= abstaende.Length * Anteil ? median : null;
    }

    private static TimeSpan[] Abstaende(IReadOnlyList<DateTime> geordnet) => [.. geordnet.Skip(1).Select((z, i) => z - geordnet[i])];

    private static TimeSpan Median(IReadOnlyList<TimeSpan> werte)
    {
        TimeSpan[] geordnet = [.. werte.Order()];
        return (geordnet[(geordnet.Length - 1) / 2] + geordnet[geordnet.Length / 2]) / 2;
    }
}
