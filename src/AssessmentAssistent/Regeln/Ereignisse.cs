using System.Globalization;
using System.Text.Json;

namespace AssessmentAssistent.Regeln;

/// <param name="TageGelesen">Kürzester Zeitraum aller lesbaren Protokolle. Leer, wenn kein Protokoll einen Eintrag hat.</param>
/// <param name="SeitStart">Ältere Einträge stammen aus dem Abbild. Gelesen ist nur die Zeit seit dem letzten Start.</param>
public sealed record Zeitraum(string System, DateTime? AeltesterEintrag, DateTime? LetzterStart, double? TageGelesen, int TageGewaehlt, bool SeitStart = false)
{
    /// <summary>So viele Ereignisse stammen aus der Zeit vor dem letzten Start, vermutlich aus dem Abbild. Sie zählen nirgends mit.</summary>
    public int VorStart { get; init; }
}

public sealed record OhneRegel(string Quelle, int Id, string Stufe, int Anzahl, int Worker, DateTime? Letzte = null, IReadOnlyList<Ereignismuster>? Muster = null);

/// <summary>Welche Protokolle eine Regel braucht und wie weit sie zurückreichen. Ein Worker, auf dem keines gelesen ist, fehlt.</summary>
public sealed record Lesestand(IReadOnlyList<string> Protokolle, IReadOnlyList<Zeitraum> Systeme, Abendspanne? Verlauf = null);

/// <summary>Was ein System seit einem Zeitpunkt zu einer Regel meldete.</summary>
/// <param name="Mindestens">Der Sammler nennt nur die letzten Zeitpunkte. Es können mehr sein.</param>
/// <param name="Alle">Auch, was unter der Schwelle blieb und der Befund deshalb nicht beanstandet.</param>
/// <param name="Tage">So viele Tage sind seither gelesen. Reicht das Protokoll weniger weit zurück, zählt nur das.</param>
/// <param name="Noetig">Ab so vielen Tagen heisst «kein Ereignis» etwas.</param>
/// <param name="SeitStart">Das Protokoll beginnt mit jedem Neustart neu. Solche Worker zählen ihre Tage zusammen.</param>
/// <param name="Luecke">Warum keine Aussage möglich ist, sonst leer.</param>
public sealed record Nachlauf(int Anzahl, bool Mindestens, int Alle, DateTime? Letztes, double Tage, int Noetig, bool SeitStart, string? Luecke);

/// <summary>Ein Ereignis mit bekanntem Zeitpunkt.</summary>
public sealed record Ereignispunkt(string System, EreignisId Ereignis, DateTime Zeit, string Grund, string Code, string Name, string Einstufung);

/// <summary>Wertet die Ereignisse aller Worker aus. Reine Logik wie <see cref="Pruefer"/>.</summary>
public static class Ereignisse
{
    public const string Bereich = "ereignis";
    private const string KeinEreignis = "kein Ereignis", UnterDerSchwelle = ", unter der Schwelle";
    internal const string ZuWenigGelesen = "zu wenig gelesen: ", NurSeitNeustart = "Protokolle nur seit dem letzten Neustart";
    private static readonly string[] Stufen = ["Kritisch", "Fehler", "Warnung"];
    // So nennt der Sammler eine Quelle, die es auf dem System gar nicht gibt. Alles andere ist eine echte Lücke.
    internal static readonly string[] NichtVorhanden = ["Quelle auf diesem System nicht vorhanden", "Protokoll nicht vorhanden"];

    private sealed record Gruppe(string System, EreignisId Ereignis, string Stufe, string Programm, string Modul, string Code, string Textklasse, int Anzahl,
        int Benutzer, DateTime? Erste, DateTime? Letzte, DateTime[] Zeitpunkte, string ProgrammVersion, string ModulVersion,
        string Grund, string Name, string Einstufung, bool NurGezaehlt)
    {
        /// <summary>Anzahl je Stunde. Leer bei Sammlern vor 1.29.</summary>
        public IReadOnlyDictionary<DateTime, int>? JeStunde { get; init; }

        /// <summary>Was sich einem Tag zuordnen lässt. Die Summe kann kleiner sein als die Anzahl.</summary>
        public IReadOnlyDictionary<DateOnly, int> JeTag { get; init; } = new Dictionary<DateOnly, int>();

        /// <summary>Wie oft nach dem Zeitpunkt, und ob es mehr sein können.</summary>
        public (int Anzahl, bool Mindestens) Seit(DateTime ab)
        {
            if (JeStunde is null) return (Math.Max(1, Zeitpunkte.Count(t => t > ab)), Zeitpunkte.All(t => t > ab) && Zeitpunkte.Length < Anzahl);
            var stunde = Ereignisverlauf.Stunde(ab);
            DateTime[] darin = [.. Zeitpunkte.Where(t => Ereignisverlauf.Stunde(t) == stunde)];
            var danach = Summe([.. JeStunde.Where(h => h.Key > stunde).Select(h => h.Value), darin.Count(t => t > ab)]);
            return (Math.Max(1, danach), danach == 0 || JeStunde.GetValueOrDefault(stunde) > darin.Length);
        }
    }

    /// <summary>Alle Treffer mit gleichem Programm und gleichem Modul. Anzahl je Worker.</summary>
    private sealed record Haeufung(string Programm, string Modul, string Code, IReadOnlyDictionary<string, int> JeWorker)
    {
        public int Anzahl => Summe(JeWorker.Values);
    }

    /// <param name="worker">Alle Worker der Akte, nach Name geordnet. Bei einer Regel für Server alle Server.</param>
    public static Ergebnis Pruefe(Regel regel, Regelsatz satz, IReadOnlyList<SystemDaten> worker, Schwellen schwellen)
    {
        var ausnahmen = satz.Ausnahmen;
        var b = regel.Ereignis ?? throw new ArgumentException("Keine Ereignisregel", nameof(regel));
        var server = regel.NurServer;
        var voraussetzung = worker.ToDictionary(s => s, s => Pruefer.Voraussetzung(regel.NurWenn, s));
        // Was vielleicht harmlos ist oder dessen Voraussetzung offen ist, zählt nicht als Befund, bleibt aber als Lücke sichtbar.
        Gruppe[] treffer = [.. worker.Where(s => voraussetzung[s] is null).SelectMany(s => Treffer(b, ausnahmen, s, zweifel: false))];
        var haeufungen = Haeufungen(b, treffer);
        var weggelassen = Weglassen(regel, satz, [.. worker.Where(s => voraussetzung[s] is null)]);
        string Weg(string system) => string.Join("; ", weggelassen.Select(w => (w.Text, Anzahl: w.JeSystem.GetValueOrDefault(system))).Where(w => w.Anzahl > 0).Select(w => $"{w.Anzahl}-mal, {w.Text}"));
        Haeufung[] auffaellig = [.. haeufungen.Where(h => b.AbEinem || h.JeWorker.Count >= schwellen.MindestensWorker
            || (server ? h.JeWorker.Values.Max() : h.Anzahl) >= schwellen.MindestensAnzahl)]; // Server sind verschieden, ihre Zahlen ergeben zusammen keine Häufung

        var dauer = worker.ToDictionary(s => s, s => voraussetzung[s] is { Status: Status.NichtAnwendbar } ? null : Dauer(b, s));
        double? seitStartTage = server ? null : SeitStartTage(worker.Where(s => Luecke(b, s) is null).Select(s => dauer[s]));

        Einzelergebnis[] einzeln = [.. worker.Select(s =>
        {
            var offen = voraussetzung[s];
            if (offen is { Status: Status.NichtAnwendbar }) return new Einzelergebnis(s.System, Status.NichtAnwendbar, "", offen.Value.Grund);
            var anzahl = Summe(auffaellig.Select(h => h.JeWorker.GetValueOrDefault(s.System)));
            if (anzahl > 0) return new Einzelergebnis(s.System, Status.Abweichend, $"{anzahl}-mal", "");
            if (Luecke(b, s) is { } grund) return new(s.System, Status.NichtPruefbar, "", grund);
            if (offen is not null && Treffer(b, ausnahmen, s, zweifel: false).Any()) return new(s.System, Status.NichtPruefbar, "", offen.Value.Grund);
            if (Treffer(b, ausnahmen, s, zweifel: true).Any()) return new(s.System, Status.NichtPruefbar, "", "Vielleicht harmlos, Angaben zu Windows wurden nicht gelesen");
            if (ZuWenig(dauer[s], seitStartTage, schwellen) is { } wenig) return new(s.System, Status.NichtPruefbar, Weg(s.System), ZuWenigGelesen + wenig);
            var darunter = Summe(haeufungen.Select(h => h.JeWorker.GetValueOrDefault(s.System)));
            return new(s.System, Status.Erfuellt, darunter > 0 ? $"{darunter}-mal" : Weg(s.System) is { Length: > 0 } weg ? weg : KeinEreignis, "");
        })];

        int Zahl(Status s) => einzeln.Count(e => e.Status == s);
        var status = auffaellig.Length > 0 ? Status.Abweichend : Zahl(Status.NichtPruefbar) > 0 ? Status.NichtPruefbar
            : Zahl(Status.Erfuellt) > 0 ? Status.Erfuellt : Status.NichtAnwendbar;
        var zuWenig = einzeln.Where(e => e.Grund.StartsWith(ZuWenigGelesen, StringComparison.Ordinal)).Select(e => e.System).ToHashSet(); // steht schon bei den Lücken
        SystemDaten[] kurz = [.. worker.Where(s => dauer[s] is { } d && d.Tage < d.Gewaehlt && !zuWenig.Contains(s.System))];
        var seitStart = seitStartTage is null ? 0 : kurz.Count(s => dauer[s]!.SeitStart);
        string[] gruende = [Bewerter.Luecken(einzeln), .. kurz.Where(s => server || !dauer[s]!.SeitStart).Select(s => $"{s.System}: gelesen {VonTagen(dauer[s]!)}"),
            seitStart == 0 ? "" : $"Protokolle von {seitStart} {(seitStart == 1 ? "Worker" : "Workern")} nur seit dem letzten Neustart, zusammen {Tagezahl(seitStartTage!.Value)} {(seitStartTage < 2 ? "Tag" : "Tage")} gelesen"];
        var gelesen = haeufungen.Length > 0 || weggelassen.Length == 0 ? Gelesen(haeufungen, auffaellig, server)
            : string.Join("; ", weggelassen.Select(w => $"{Menge(w.Eintrag.Anzahl, w.JeSystem.Count, server)}, {w.Text}"));
        return new(regel, status, gelesen, string.Join("; ", gruende.Where(g => g.Length > 0)), Zahl(Status.Abweichend), Zahl(Status.Abweichend) + Zahl(Status.Erfuellt), einzeln,
            [.. auffaellig.Select(h => new Auffaelligkeit(h.Programm, h.Modul, h.Code, h.Anzahl, h.JeWorker.Count))])
        {
            Vorkommen = treffer.Length == 0 ? null : MitDotnet(b, AlleVorkommen(b, treffer), worker),
            Weggelassen = weggelassen.Length == 0 ? null : [.. weggelassen.Select(w => w.Eintrag)],
            Eingrenzung = !server && b.Ereignisse.Any(e => Gleich(e, Programmabsturz)) ? Eingrenzung.Outlook([.. worker.Where(s => voraussetzung[s] is null)]) : null,
        };
    }

    private static readonly EreignisId Programmabsturz = new("Application Error", 1000), Dotnetabsturz = new(".NET Runtime", 1026);
    /// <summary>Erfahrungswert fleXunite: So nah melden Windows und .NET denselben Absturz.</summary>
    private static readonly TimeSpan Gleichzeitig = TimeSpan.FromMinutes(1);

    /// <summary>Was die Regel nicht zählt, je Grund: vom Hersteller als harmlos eingestuft oder schon bei einem anderen Befund.</summary>
    private static (Weggelassen Eintrag, string Text, IReadOnlyDictionary<string, int> JeSystem)[] Weglassen(Regel regel, Regelsatz satz, SystemDaten[] worker)
    {
        var b = regel.Ereignis!;
        var anderer = b.NichtNeben is { } neben ? satz.Regeln.FirstOrDefault(r => r.NurServer == regel.NurServer && r.Ereignis?.Ereignisse.Any(e => Gleich(e, neben)) == true) : null;
        return [.. worker.SelectMany(s =>
            {
                Gruppe[] alle = [.. Alle(b, s)];
                return alle.Where(g => b.Ereignisse.Any(e => Gleich(e, g.Ereignis))).Select(g => (Gruppe: g, Ausnahme: satz.Ausnahmen.FirstOrDefault(a => Trifft(a, g, s) == true), Neben: StehtDaneben(b, g, alle)));
            }).Where(x => x.Ausnahme is not null || x.Neben).GroupBy(x => x.Ausnahme).OrderBy(g => g.Key?.Id, StringComparer.Ordinal).Select(g =>
            {
                var jeSystem = g.GroupBy(x => x.Gruppe.System).ToDictionary(x => x.Key, x => Summe(x.Select(y => y.Gruppe.Anzahl)));
                var eintrag = new Weggelassen(Summe(jeSystem.Values), [.. jeSystem.Keys.Order(StringComparer.Ordinal)], g.Key?.Quelle ?? "", g.Key?.GeprueftAm, g.Key is null ? anderer?.Id ?? "" : "", g.Key is null ? anderer?.Titel ?? "" : "");
                return (eintrag, g.Key is not null ? "laut Hersteller harmlos" : anderer is null ? "steht bei einem anderen Befund" : $"steht bei «{anderer.Titel}»", (IReadOnlyDictionary<string, int>)jeSystem);
            })];
    }

    private static bool StehtDaneben(Ereignisbedingung b, Gruppe g, Gruppe[] alle) =>
        b.NichtNeben is { } neben && alle.Any(n => Gleich(neben, n.Ereignis) && n.Programm.Equals(g.Programm, StringComparison.OrdinalIgnoreCase));

    private static Vorkommen[] MitDotnet(Ereignisbedingung b, Vorkommen[] vorkommen, IReadOnlyList<SystemDaten> worker)
    {
        if (!b.Ereignisse.Any(e => Gleich(e, Programmabsturz))) return vorkommen;
        var systeme = worker.ToDictionary(s => s.System);
        return [.. vorkommen.Select(v => Dotnetfehler(systeme[v.System], v.Programm, v.Zeitpunkte) is { Anzahl: > 0 } d ? v with { Dotnet = d.Anzahl, Dotnetfehler = d.Fehler } : v)];
    }

    /// <summary>Bei wie vielen Abstürzen .NET fast gleichzeitig einen Fehler desselben Programms meldete, und die Art der Fehler.</summary>
    internal static (int Anzahl, string Fehler) Dotnetfehler(SystemDaten s, string programm, IReadOnlyList<DateTime> abstuerze)
    {
        var eindeutig = Eindeutig(s);
        var fehler = Gruppen(s, "Gruppen").Where(g => Gleich(g.Ereignis, Dotnetabsturz) && g.Programm.Equals(programm, StringComparison.OrdinalIgnoreCase)).SelectMany(g => g.Zeitpunkte.Where(eindeutig).Select(t => (Zeit: t, g.Code))).ToArray();
        var nahe = abstuerze.Where(eindeutig).Select(a => fehler.Where(f => (f.Zeit - a).Duration() <= Gleichzeitig).ToArray()).Where(f => f.Length > 0).ToArray();
        return (nahe.Length, string.Join(", ", nahe.SelectMany(f => f).Select(f => f.Code).Where(c => c.Length > 0).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)));
    }

    /// <summary>Zählt nur, was der Befund beanstandet: Ein einzelner Absturz eines anderen Programms ist kein Rückfall.</summary>
    /// <param name="ab">In der Ortszeit des Systems, wie alle Zeitpunkte des Sammlers.</param>
    internal static Nachlauf Seit(Ergebnis e, IReadOnlyList<Ausnahme> ausnahmen, SystemDaten s, DateTime ab, Schwellen schwellen)
    {
        var b = e.Regel.Ereignis ?? throw new ArgumentException("Keine Ereignisregel", nameof(e));
        if (Pruefer.Voraussetzung(e.Regel.NurWenn, s) is { } hindernis) return new(0, false, 0, null, 0, 0, false, hindernis.Grund);
        bool Nach(Gruppe g) => g.Letzte > ab || g.Zeitpunkte.Any(t => t > ab);
        Gruppe[] alle = [.. Treffer(b, ausnahmen, s, zweifel: false)];
        Gruppe[] treffer = [.. alle.Where(g => (e.Auffaellig ?? []).Any(a => a.Programm.Equals(g.Programm, StringComparison.OrdinalIgnoreCase) && a.Modul.Equals(g.Modul, StringComparison.OrdinalIgnoreCase)))];
        (int Anzahl, bool Mindestens)[] Zaehle(Gruppe[] gruppen)
        {
            var jeEreignis = gruppen.Where(Nach).GroupBy(g => g.Ereignis).Select(g => g.Select(x => x.Seit(ab)).ToArray())
                .Select(g => (Anzahl: Summe(g.Select(x => x.Anzahl)), Mindestens: g.Any(x => x.Mindestens))).OrderByDescending(x => x.Anzahl).ToArray();
            return b.Zaehlweise == Zaehlweise.Hoechste ? jeEreignis.Take(1).ToArray() : jeEreignis;
        }
        var gezaehlt = Zaehle(treffer);
        // Was auftrat, gilt auch neben einer Lücke. Ohne Zeitpunkt ist offen, ob es vorher oder nachher war
        var offen = gezaehlt.Length > 0 ? null : Luecke(b, s) is { } luecke ? luecke : alle.Any(g => g.Letzte is null && g.Zeitpunkte.Length == 0) ? "Der Sammler nannte keinen Zeitpunkt"
            : Treffer(b, ausnahmen, s, zweifel: true).Any(Nach) ? "Vielleicht harmlos, Angaben zu Windows wurden nicht gelesen" : null;
        var (dauer, danach) = (Dauer(b, s), GelesenSeit(b, s, ab));
        // Frühere Abende sagen nichts über die Zeit danach
        if (gezaehlt.Length == 0 && danach is 0) offen ??= b.Ereignisse.Select(x => QuelleVon(x, s, b.Protokoll) is { } q ? Text(q, "ZuletztNichtGelesen") : "").FirstOrDefault(g => g.Length > 0);
        var seither = DateTime.TryParse(s.BeginnVon(Bereich), CultureInfo.InvariantCulture, DateTimeStyles.None, out var gelesen) ? Math.Max(0, (gelesen - ab).TotalDays) : 0;
        return new(Summe(gezaehlt.Select(x => x.Anzahl)), gezaehlt.Any(x => x.Mindestens), Summe(Zaehle(alle).Select(x => x.Anzahl)), treffer.Where(Nach).Max(g => g.Letzte ?? g.Zeitpunkte.Max(t => (DateTime?)t)), Math.Min(seither, danach ?? dauer?.Tage ?? 0),
            Math.Max(1, Math.Min(schwellen.MindestensTage ?? 1, dauer?.Gewaehlt ?? int.MaxValue)), !e.Regel.NurServer && dauer is { SeitStart: true }, offen);
    }

    /// <summary>Bei mehreren Abenden gibt es Lücken. Vom ganzen Zeitraum auf die Zeit danach lässt sich darum nicht schliessen.</summary>
    private static double? GelesenSeit(Ereignisbedingung b, SystemDaten s, DateTime ab) =>
        Kuerzestes(b, s) is { } k && Ereignisverlauf.Lesezeiten(k.Protokoll) is { Count: > 0 } zeiten ? Math.Min(k.Tage, Math.Round(zeiten.Where(z => z.Bis > ab).Sum(z => (z.Bis - (z.Von > ab ? z.Von : ab)).TotalDays), 1)) : null;

    private const int HoechstensZeitpunkte = 20;

    /// <summary>Die neusten zuerst.</summary>
    private static Vorkommen[] AlleVorkommen(Ereignisbedingung b, IEnumerable<Gruppe> treffer) =>
        [.. treffer.GroupBy(g => (g.System, Programm: g.Programm.ToUpperInvariant(), Modul: g.Modul.ToUpperInvariant()))
            // Melden mehrere Ereignisse dasselbe Problem, stehen nur die Zeitpunkte des häufigsten da, bei gleicher Anzahl die mit Einzelheiten
            .SelectMany(v => b.Zaehlweise == Zaehlweise.Summe ? v.AsEnumerable() : v.GroupBy(x => x.Ereignis).OrderByDescending(e => Summe(e.Select(x => x.Anzahl)))
                .ThenByDescending(e => e.Any(x => x.Code.Length + x.Grund.Length + x.Name.Length > 0)).ThenBy(e => e.Key.Quelle, StringComparer.Ordinal).ThenBy(e => e.Key.Id).First())
            .GroupBy(g => (g.System, Programm: g.Programm.ToUpperInvariant(), Modul: g.Modul.ToUpperInvariant(), g.Code, g.Grund, g.Name, g.Einstufung)).Select(v =>
        {
            Gruppe[] g = [.. v];
            string Versionen(Func<Gruppe, string> welche) => string.Join(", ", g.Select(welche).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal));
            return new Vorkommen(v.Key.System, Erster(g.Select(x => x.Programm)), Erster(g.Select(x => x.Modul)), v.Key.Code, Summe(g.Select(x => x.Anzahl)), g.Max(x => x.Benutzer), g.Min(x => x.Erste), g.Max(x => x.Letzte),
                [.. g.SelectMany(x => x.Zeitpunkte).OrderDescending().Take(HoechstensZeitpunkte)], Versionen(x => x.ProgrammVersion), Versionen(x => x.ModulVersion), v.Key.Grund, v.Key.Name, v.Key.Einstufung);
        }).OrderByDescending(v => v.Letztes).ThenBy(v => v.System, StringComparer.Ordinal).ThenBy(v => v.Programm, StringComparer.Ordinal).ThenBy(v => v.Modul, StringComparer.Ordinal).ThenBy(v => v.Code, StringComparer.Ordinal).ThenBy(v => v.Grund, StringComparer.Ordinal).ThenBy(v => v.Name, StringComparer.Ordinal)];

    /// <summary>Worker, die mit denen mit Abstürzen vergleichbar sind: 7 Tage gelesen, auch wenn weniger gewählt war.</summary>
    internal static IReadOnlySet<SystemDaten> LangeGenug(IReadOnlyList<EreignisId> ereignisse, IReadOnlyList<SystemDaten> worker)
    {
        var b = new Ereignisbedingung(ereignisse, false, Zaehlweise.Summe, null);
        SystemDaten[] gelesen = [.. worker.Where(s => Luecke(b, s) is null)];
        var zusammen = SeitStartTage(gelesen.Select(s => Dauer(b, s)));
        return gelesen.Where(s => Dauer(b, s) is { } d && (d.Tage >= TageFuerVergleich || (d.SeitStart && zusammen >= TageFuerVergleich))).ToHashSet();
    }

    /// <summary>Erfahrungswert fleXunite.</summary>
    private const int TageFuerVergleich = 7;

    /// <summary>Wie sich eine Häufung auf die Tage verteilt. Gezählt wird wie im Befund.</summary>
    internal static IReadOnlyDictionary<DateOnly, int> JeTag(Regel regel, IReadOnlyList<Ausnahme> ausnahmen, IReadOnlyList<SystemDaten> worker, Auffaelligkeit a)
    {
        if (regel.Ereignis is not { } b) return new Dictionary<DateOnly, int>();
        var gruppen = worker.Where(s => Pruefer.Voraussetzung(regel.NurWenn, s) is null).SelectMany(s => Treffer(b, ausnahmen, s, zweifel: false))
            .Where(g => g.Programm.Equals(a.Programm, StringComparison.OrdinalIgnoreCase) && g.Modul.Equals(a.Modul, StringComparison.OrdinalIgnoreCase));
        return gruppen.GroupBy(g => g.System).SelectMany(w =>
        {
            var jeEreignis = w.GroupBy(g => g.Ereignis).OrderByDescending(e => Summe(e.Select(g => g.Anzahl)));
            return (b.Zaehlweise == Zaehlweise.Hoechste ? jeEreignis.Take(1) : jeEreignis).SelectMany(e => e).SelectMany(g => g.JeTag);
        }).GroupBy(t => t.Key).ToDictionary(t => t.Key, t => Summe(t.Select(x => x.Value)));
    }

    /// <summary>Zeitpunkte einer Regel, ohne Ereignisse, die eine Ausnahme oder die Voraussetzung ausschliesst.</summary>
    internal static IEnumerable<Ereignispunkt> Punkte(Regel regel, IReadOnlyList<Ausnahme> ausnahmen, IReadOnlyList<SystemDaten> worker) => regel.Ereignis is not { } b ? []
        : worker.Where(s => Pruefer.Voraussetzung(regel.NurWenn, s) is null).SelectMany(s => Punkte(Treffer(b, ausnahmen, s, zweifel: false), b.Ereignisse));

    internal static IEnumerable<Ereignispunkt> Punkte(SystemDaten s, IReadOnlyList<EreignisId> ereignisse) => Punkte(Gruppen(s, "Gruppen"), ereignisse);

    private static IEnumerable<Ereignispunkt> Punkte(IEnumerable<Gruppe> gruppen, IReadOnlyList<EreignisId> ereignisse) => gruppen
        .Select(g => (Gruppe: g, Ereignis: ereignisse.FirstOrDefault(e => Gleich(e, g.Ereignis)))).Where(x => x.Ereignis is not null)
        .SelectMany(x => x.Gruppe.Zeitpunkte.Select(t => new Ereignispunkt(x.Gruppe.System, x.Ereignis!, t, x.Gruppe.Grund, x.Gruppe.Code, x.Gruppe.Name, x.Gruppe.Einstufung)));

    /// <summary>
    /// Bei der Umstellung auf Winterzeit kommt eine Stunde zweimal vor. Ob ein Zeitpunkt darin vor oder nach einem anderen liegt,
    /// ist offen. Solche Zeitpunkte bleiben beim Vergleich weg. Ein Sammler vor 1.11 nennt die Stunden nicht.
    /// </summary>
    internal static Func<DateTime, bool> Eindeutig(SystemDaten s)
    {
        var doppelt = s.Daten.TryGetValue(Bereich, out var d) ? Liste(d, "DoppelteStunden").Select(z => Zeit(z)).OfType<DateTime>().ToHashSet() : [];
        return t => !doppelt.Contains(t.Date.AddHours(t.Hour));
    }

    internal static DateTime? LetzterStart(SystemDaten s) => s.Daten.TryGetValue(Bereich, out var d) ? Zeit(d, "LetzterStart") : null;

    /// <summary>Der letzte Start, bei mehreren Abenden der von jedem.</summary>
    internal static IEnumerable<DateTime> LetzteStarts(SystemDaten s) => !s.Daten.TryGetValue(Bereich, out var d) ? [] : new[] { Zeit(d, "LetzterStart") }.OfType<DateTime>().Concat(Liste(d, "Starts").Select(z => Zeit(z)).OfType<DateTime>()).Distinct();

    /// <summary>Ein Sammler vor 1.9 hat diese Ereignisse nur gezählt.</summary>
    internal static bool OhneEinzelheiten(SystemDaten s, IReadOnlyList<EreignisId> ereignisse) =>
        Gruppen(s, "Gruppen").Any(g => g.NurGezaehlt && MitEinzelheiten.Contains(g.Ereignis.Id) && ereignisse.Any(e => Gleich(e, g.Ereignis)));

    private static readonly int[] MitEinzelheiten = [41, 55, 153, 1008, 1058, 1116, 1118, 1119, 1530, 2001, 2003, 2004, 3002, 5013, 7000, 7001];

    internal static bool IstGelesen(EreignisId e, SystemDaten s, string? protokoll = null) => QuelleVon(e, s, protokoll) is { } q && Wahr(q, "Gelesen");
    private static double SeitStartTage(IEnumerable<Lesedauer?> dauer) => Math.Round(dauer.Sum(d => d is { SeitStart: true } ? d.Tage : 0), 1); // Der Sammler liefert Zehntel

    /// <summary>Wie weit die Protokolle jedes Workers zurückreichen.</summary>
    public static IReadOnlyList<Zeitraum> Zeitraeume(IReadOnlyList<SystemDaten> worker) =>
        [.. worker.Where(s => s.Daten.ContainsKey(Bereich)).OrderBy(s => s.System, StringComparer.Ordinal).Select(s =>
        {
            var daten = s.Daten[Bereich];
            var kuerzestes = Liste(daten, "Protokolle").Where(p => Tage(p) is not null).OrderBy(p => Tage(p)).ThenBy(p => Text(p, "Name"), StringComparer.Ordinal)
                .Select(p => (JsonElement?)p).FirstOrDefault();
            return new Zeitraum(s.System, kuerzestes is { } k ? Zeit(k, "AeltesterEintrag") : null, Zeit(daten, "LetzterStart"),
                kuerzestes is { } t ? Tage(t) : null, Zahl(daten, "TageGewaehlt"), kuerzestes is { } p && SeitStart(p, daten)) { VorStart = Summe(Liste(daten, "Protokolle").Select(x => Zahl(x, "VorStart"))) };
        })];

    public static Lesestand Lesestand(Ereignisbedingung b, IReadOnlyList<SystemDaten> worker) => new(
        [.. worker.Where(s => s.Daten.ContainsKey(Bereich)).SelectMany(s => b.Ereignisse.Select(e => QuelleVon(e, s, b.Protokoll)).OfType<JsonElement>().Select(q => Text(q, "Protokoll"))).Where(p => p.Length > 0).Distinct().Order(StringComparer.Ordinal)],
        [.. worker.OrderBy(s => s.System, StringComparer.Ordinal).Select(s => Kuerzestes(b, s) is not { } k ? null
            : new Zeitraum(s.System, Zeit(k.Protokoll, "AeltesterEintrag"), Zeit(s.Daten[Bereich], "LetzterStart"), k.Tage, Zahl(s.Daten[Bereich], "TageGewaehlt"), SeitStart(k.Protokoll, s.Daten[Bereich]))).OfType<Zeitraum>()], Ereignisverlauf.Spanne(worker));

    /// <summary>Warnungen und Fehler, zu denen es weder eine Regel noch eine zutreffende Ausnahme gibt.</summary>
    /// <param name="worker">Worker oder Server. Für jedes System zählen die Regeln, die für es gelten.</param>
    public static IReadOnlyList<OhneRegel> OhneGeprueft(Regelsatz satz, IReadOnlyList<SystemDaten> worker)
    {
        var geregelt = satz.Regeln.Where(r => r.Ereignis is not null).ToLookup(r => r.NurServer, r => r.Ereignis!.Ereignisse);
        var nachStart = Zusammenhang.NachStart(worker);
        SystemDaten[] gelesen = [.. worker.Where(s => s.Daten.ContainsKey(Bereich))];
        IReadOnlyList<Ereignismuster>? Muster(IEnumerable<Gruppe> gruppen) => Zeitmuster.OderNichts(Zeitmuster.Rechne([.. gruppen.GroupBy(g => g.System).Select(g =>
        {
            Gruppe[] alle = [.. g];
            DateTime[] zeiten = [.. alle.SelectMany(x => x.Zeitpunkte)];
            return new Musterquelle(g.Key, Summe(alle.Select(x => x.Anzahl)), alle.Length == 1 ? alle[0].Benutzer : 0, nachStart(g.Key, zeiten), zeiten);
        })], gelesen, gelesen.All(s => s.Modus == "Server")));
        return [.. worker.SelectMany(s => Gruppen(s, "Gruppen").Concat(Gruppen(s, "Weitere"))
                .Where(g => Stufen.Contains(g.Stufe) && !geregelt[s.Modus == "Server"].Any(r => r.Any(e => Gleich(e, g.Ereignis))) && !satz.Ausnahmen.Any(a => Trifft(a, g, s) == true)))
            .GroupBy(g => (Quelle: g.Ereignis.Quelle.ToUpperInvariant(), g.Ereignis.Id, g.Stufe))
            .Select(g => new OhneRegel(Erster(g.Select(x => x.Ereignis.Quelle)), g.Key.Id, g.Key.Stufe, Summe(g.Select(x => x.Anzahl)), g.Select(x => x.System).Distinct().Count(), g.Max(x => x.Letzte), Muster(g)))
            .OrderByDescending(o => o.Anzahl).ThenBy(o => o.Quelle, StringComparer.Ordinal).ThenBy(o => o.Id).ThenBy(o => o.Stufe, StringComparer.Ordinal)];
    }

    /// <param name="zweifel">Nur Ereignisse, bei denen offen ist, ob eine Ausnahme zutrifft. Sonst nur die sicheren.</param>
    private static IEnumerable<Gruppe> Treffer(Ereignisbedingung b, IReadOnlyList<Ausnahme> ausnahmen, SystemDaten s, bool zweifel)
    {
        Gruppe[] alle = [.. Alle(b, s)];
        return alle.Where(g => b.Ereignisse.Any(e => Gleich(e, g.Ereignis)) && !ausnahmen.Any(a => Trifft(a, g, s) == true)
            && ausnahmen.Any(a => Trifft(a, g, s) is null) == zweifel
            && !StehtDaneben(b, g, alle));
    }

    private static Haeufung[] Haeufungen(Ereignisbedingung b, IEnumerable<Gruppe> treffer) =>
        [.. treffer.GroupBy(g => (g.Programm.ToUpperInvariant(), g.Modul.ToUpperInvariant())).Select(h => new Haeufung(
                Erster(h.Select(g => g.Programm)), Erster(h.Select(g => g.Modul)),
                h.Where(g => g.Code.Length > 0).GroupBy(g => g.Code, StringComparer.Ordinal).OrderByDescending(c => Summe(c.Select(g => g.Anzahl))).ThenBy(c => c.Key, StringComparer.Ordinal)
                    .FirstOrDefault()?.Key ?? "",
                h.GroupBy(g => g.System).ToDictionary(w => w.Key, w =>
                {
                    var jeEreignis = w.GroupBy(g => g.Ereignis).Select(e => Summe(e.Select(g => g.Anzahl)));
                    return b.Zaehlweise == Zaehlweise.Hoechste ? jeEreignis.Max() : Summe(jeEreignis);
                })))
            .OrderByDescending(h => h.Anzahl).ThenBy(h => h.Programm, StringComparer.Ordinal).ThenBy(h => h.Modul, StringComparer.Ordinal)];

    /// <summary>Warum ein Worker keine Aussage zulässt. Von gleichwertigen Quellen genügt eine, solange die übrigen nicht vorhanden sind.</summary>
    private static string? Luecke(Ereignisbedingung b, SystemDaten s)
    {
        if (Pruefer.BereichFehlt(Bereich, s) is { } fehlt) return fehlt;
        string[] gruende = [.. b.Ereignisse.Select(e => QuelleVon(e, s, b.Protokoll) is not { } q ? $"{e.Quelle} {e.Id} wurde nicht gelesen"
            : Wahr(q, "Gelesen") && !Text(q, "Grund").StartsWith("Abgeschnitten", StringComparison.Ordinal) ? "" : Text(q, "Grund") is { Length: > 0 } g ? g : $"{e.Quelle} {e.Id} wurde nicht gelesen")];
        return gruende.FirstOrDefault(g => g.Length > 0 && !NichtVorhanden.Contains(g)) ?? (gruende.Contains("") ? null : gruende[0]);
    }

    /// <summary>So weit reicht das kürzeste Protokoll zurück, das die Regel braucht. Hochgerechnet wird nie.</summary>
    /// <param name="SeitStart">Es reicht nur bis zum letzten Start, typisch für Worker, die beim Neustart auf ihr Abbild zurückgehen.</param>
    private sealed record Lesedauer(double Tage, int Gewaehlt, bool SeitStart);

    /// <summary>
    /// Sagt, wie viel gelesen ist, wenn das für «kein Ereignis» nicht genügt. Wer weniger Tage wählt, braucht auch nur diese.
    /// Worker, deren Protokolle mit jedem Neustart neu beginnen, erreichen die Dauer allein nie: Ihre Tage zählen zusammen.
    /// </summary>
    /// <param name="seitStartTage">Leer bei Servern: Sie sind verschieden, jeder zählt für sich.</param>
    private static string? ZuWenig(Lesedauer? d, double? seitStartTage, Schwellen schwellen)
    {
        if (d is null || schwellen.MindestensTage is not { } tage) return null;
        var noetig = Math.Min(tage, d.Gewaehlt);
        if (d.Tage >= noetig) return null;
        if (!d.SeitStart || seitStartTage is not { } zusammen) return VonTagen(d);
        return zusammen >= noetig ? null : $"{NurSeitNeustart}, zusammen {Tagezahl(zusammen)} statt {noetig} {(noetig == 1 ? "Tag" : "Tage")}";
    }

    private static string Tagezahl(double tage) => tage < 1 ? "weniger als 1" : $"{(int)tage}";
    private static string VonTagen(Lesedauer d) => $"{Tagezahl(d.Tage)} von {d.Gewaehlt} Tagen";

    private static Lesedauer? Dauer(Ereignisbedingung b, SystemDaten s) =>
        Kuerzestes(b, s) is { } k ? new(k.Tage, Zahl(s.Daten[Bereich], "TageGewaehlt"), SeitStart(k.Protokoll, s.Daten[Bereich])) : null;

    internal static bool NurSeitStart(Regel regel, SystemDaten s) => regel.Ereignis is { } b && Dauer(b, s) is { SeitStart: true };

    private static (JsonElement Protokoll, double Tage)? Kuerzestes(Ereignisbedingung b, SystemDaten s)
    {
        if (!s.Daten.TryGetValue(Bereich, out var daten)) return null;
        // Mehrere Abende: Eine Quelle kann an weniger Tagen gelesen sein als ihr Protokoll
        var protokolle = b.Ereignisse.Select(e => QuelleVon(e, s, b.Protokoll)).OfType<JsonElement>().Where(q => Wahr(q, "Gelesen")).ToLookup(q => Text(q, "Protokoll"), Tage);
        var kuerzestes = Liste(daten, "Protokolle").Where(p => protokolle.Contains(Text(p, "Name")))
            .Select(p => (Protokoll: p, Tage: new[] { Tage(p) ?? (Wahr(p, "Lesbar") ? 0 : null), protokolle[Text(p, "Name")].Min() }.Min())).Where(p => p.Tage is not null).OrderBy(p => p.Tage).FirstOrDefault(); // Ein leeres Protokoll sagt nichts über die Tage davor
        return kuerzestes.Tage is { } t ? (kuerzestes.Protokoll, t) : null;
    }

    /// <summary>Alte Einträge aus dem Abbild erkennt der Sammler. War das Protokoll im Abbild leer, beginnt es um den Start herum.</summary>
    internal static bool SeitStart(JsonElement protokoll, JsonElement daten)
    {
        if (Wahr(protokoll, "SeitStart")) return true;
        if (Zeit(protokoll, "AeltesterEintrag") is not { } aeltester || Zeit(daten, "LetzterStart") is not { } start || aeltester < start - Startspanne) return false;
        return aeltester <= start + NachBeginn || (GemeinsamerBeginn(daten) is { } beginn && beginn >= start - Startspanne && aeltester >= beginn - Startspanne && aeltester <= beginn + NachBeginn);
    }

    /// <summary>Erfahrungswerte fleXunite.</summary>
    private static readonly TimeSpan Startspanne = TimeSpan.FromMinutes(10), NachBeginn = TimeSpan.FromHours(1);

    /// <summary>Dass zwei Protokolle verschiedener Grösse fast gleichzeitig voll werden, ist kein Zufall: Sie beginnen beide neu, auch wenn der gemeldete Start Stunden davor liegt.</summary>
    private static DateTime? GemeinsamerBeginn(JsonElement daten)
    {
        DateTime? Beginn(string name) => Liste(daten, "Protokolle").Where(p => Text(p, "Name") == name).Select(p => Zeit(p, "AeltesterEintrag")).FirstOrDefault();
        return Beginn("Application") is { } a && Beginn("System") is { } s && (a - s).Duration() <= Startspanne ? a < s ? a : s : null;
    }

    /// <summary>Wie oft ein Ereignis vorkam, das die Schwelle nicht erreicht. Sonst null, auch wenn es gar nicht vorkam.</summary>
    public static string? MengeUnterSchwelle(Ergebnis e) =>
        e.Regel.Ereignis is not null && e.Status == Status.Erfuellt && e.Gelesen.EndsWith(UnterDerSchwelle, StringComparison.Ordinal) ? e.Gelesen[..^UnterDerSchwelle.Length] : null;

    private static string Gelesen(Haeufung[] alle, Haeufung[] auffaellig, bool server)
    {
        if (alle.Length == 0) return KeinEreignis;
        if (auffaellig.Length == 0) return $"{(alle.Length > 1 ? "höchstens " : "")}{Menge(alle[0], server)}{UnterDerSchwelle}";
        var h = auffaellig[0];
        var was = h.Programm + (h.Modul.Length > 0 ? $"{(h.Programm.Length > 0 ? ", " : "")}auffällig in Verbindung mit {h.Modul}" : "");
        var mehr = auffaellig.Length switch { 1 => "", 2 => " und 1 weiteres", var n => $" und {n - 1} weitere" };
        return (was.Length > 0 ? was + ": " : "") + Menge(h, server) + mehr;
    }

    private static string Menge(Haeufung h, bool server) => Menge(h.Anzahl, h.JeWorker.Count, server);
    private static string Menge(int anzahl, int systeme, bool server) => $"{anzahl}-mal auf {systeme} {(server ? "Server" : "Worker")}{(systeme == 1 ? "" : "n")}";

    /// <summary>Leer, wenn alles passt, aber das Gerät nicht bekannt ist.</summary>
    private static bool? Trifft(Ausnahme a, Gruppe g, SystemDaten s) =>
        Gleich(a.Ereignis, g.Ereignis)
        && (a.Code is null || a.Code.Equals(g.Code, StringComparison.OrdinalIgnoreCase))
        && (a.Textklasse is null || a.Textklasse == g.Textklasse)
            ? a.NurAuf is { } art ? IstArt(art, s) : true : false;

    private static bool? IstArt(Geraeteart art, SystemDaten s)
    {
        if (!s.Daten.TryGetValue("version", out var version)) return null;
        if (art == Geraeteart.NurEntra)
        {
            if (Feld(version, "Geraet") is not { } g) return null;
            var (entra, domaene) = (Feld(g, "InEntra")?.ValueKind, Feld(g, "InDomaene")?.ValueKind);
            if (entra == JsonValueKind.False || domaene == JsonValueKind.True) return false;
            return entra is null || domaene is null ? null : true;
        }
        if (Feld(version, "Windows") is not { } w) return null;
        // Build 26100 heisst auch Windows 11 24H2.
        return Text(w, "Build").StartsWith("10.0.26100.", StringComparison.Ordinal)
            && Text(w, "InstallationType").StartsWith("Server", StringComparison.Ordinal);
    }

    /// <summary>Bleibt bei der grössten Zahl stehen: Ein Zähler aus einem ZIP darf die Bewertung nicht abbrechen.</summary>
    internal static int Summe(IEnumerable<int> zahlen) => (int)Math.Min(int.MaxValue, zahlen.Sum(z => (long)z));

    private static bool Gleich(EreignisId a, EreignisId b) => a.Id == b.Id && a.Quelle.Equals(b.Quelle, StringComparison.OrdinalIgnoreCase);

    private static string Erster(IEnumerable<string> namen) => namen.Order(StringComparer.Ordinal).First();

    internal const string Gekuerzt = "Weitere Warnungen und Fehler";

    /// <summary>Was die Regel zählen darf. Mit «protokoll» gehören die weiteren Warnungen und Fehler daraus dazu.</summary>
    private static IEnumerable<Gruppe> Alle(Ereignisbedingung b, SystemDaten s) =>
        b.Protokoll is not { } p ? Gruppen(s, "Gruppen") : Gruppen(s, "Gruppen").Concat(Gruppen(s, "Weitere", p));

    /// <summary>Was der Sammler nicht einzeln abfragt, ist gelesen, wenn er alle Warnungen und Fehler des Protokolls gezählt hat.</summary>
    private static JsonElement? QuelleVon(EreignisId e, SystemDaten s, string? protokoll)
    {
        if (EinzelnGelesen(e, s) is { } einzeln) return einzeln;
        if (protokoll is null || !s.Daten.TryGetValue(Bereich, out var daten) || Liste(daten, "Protokolle").Where(p => Text(p, "Name") == protokoll).Select(p => (JsonElement?)p).FirstOrDefault() is not { } stand) return null;
        var grund = Text(stand, "Grund");
        return JsonSerializer.SerializeToElement(new { Protokoll = protokoll, Gelesen = Wahr(stand, "Lesbar") && !grund.StartsWith(Gekuerzt, StringComparison.Ordinal), Grund = grund });
    }

    private static JsonElement? EinzelnGelesen(EreignisId e, SystemDaten s) => !s.Daten.TryGetValue(Bereich, out var daten) ? null : Liste(daten, "Quellen")
        .Where(q => Text(q, "Quelle").Equals(e.Quelle, StringComparison.OrdinalIgnoreCase) && Liste(q, "Ids").Any(i => i.ValueKind == JsonValueKind.Number && i.TryGetInt32(out var id) && id == e.Id))
        .Select(q => (JsonElement?)q).FirstOrDefault();

    private static IEnumerable<Gruppe> Gruppen(SystemDaten s, string feld, string? protokoll = null) => !s.Daten.TryGetValue(Bereich, out var daten) ? [] : Liste(daten, feld)
        .Where(g => protokoll is null || Text(g, "Protokoll") == protokoll)
        .Select(g => new Gruppe(s.System, new(Text(g, "Quelle"), Zahl(g, "Id")), Text(g, "Stufe"), Text(g, "Programm"), Text(g, "Modul"), Text(g, "Code"), Text(g, "Textklasse"), Zahl(g, "Anzahl"),
            Zahl(g, "AnzahlBenutzer"), Zeit(g, "Erste"), Zeit(g, "Letzte"), Zeitpunkte(g),
            Text(g, "ProgrammVersion"), Text(g, "ModulVersion"), Text(g, "Grund"), Text(g, "Name"), Text(g, "Einstufung"), Feld(g, "Einstufung") is null) { JeStunde = Ereignisverlauf.JeStunde(g), JeTag = Ereignisverlauf.JeTag(g) })
        .Where(g => g.Anzahl > 0);

    internal static DateTime[] Zeitpunkte(JsonElement gruppe) => [.. Liste(gruppe, "Zeitpunkte").Select(z => Zeit(z)).OfType<DateTime>()];

    // PowerShell 5.1 schreibt eine Liste mit einem Eintrag teils als Einzelwert.
    internal static IEnumerable<JsonElement> Liste(JsonElement e, string feld) =>
        Feld(e, feld) is not { } wert ? [] : wert.ValueKind == JsonValueKind.Array ? wert.EnumerateArray() : [wert];

    internal static JsonElement? Feld(JsonElement e, string feld) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(feld, out var wert) && wert.ValueKind != JsonValueKind.Null ? wert : null;

    internal static string Text(JsonElement e, string feld) => Feld(e, feld) is { ValueKind: JsonValueKind.String } t ? t.GetString()! : "";
    internal static int Zahl(JsonElement e, string feld) => Feld(e, feld) is { ValueKind: JsonValueKind.Number } z && z.TryGetInt32(out var n) ? n : 0;
    internal static bool Wahr(JsonElement e, string feld) => Feld(e, feld)?.ValueKind == JsonValueKind.True;
    internal static double? Tage(JsonElement protokoll) => Feld(protokoll, "TageGelesen") is { ValueKind: JsonValueKind.Number } z ? z.GetDouble() : null;
    internal static DateTime? Zeit(JsonElement e, string feld) => Feld(e, feld) is { } t ? Zeit(t) : null;
    /// <summary>Ein leeres Datum von Windows ist das Jahr 1. So weit am Rand liesse sich auch nicht mehr rechnen.</summary>
    private static DateTime? Zeit(JsonElement e) => e.ValueKind == JsonValueKind.String && e.TryGetDateTime(out var zeit) && zeit.Year is >= 1980 and < 9000 ? zeit : null;
}
