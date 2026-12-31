namespace AssessmentAssistent.Regeln;

/// <param name="Ereignis">Quelle und ID, leer beim Befund selbst und beim Start.</param>
/// <param name="Selbst">Das Ereignis, um das es im Befund geht.</param>
public sealed record Ablaufschritt(DateTime Zeit, string Text, string Ereignis, bool Selbst);

/// <summary>Ein anderer Befund, der oft kurz davor auf demselben Worker auftrat. Beteiligt, nie bewiesen.</summary>
/// <param name="Bekannt">So viele Vorfälle mit Zeitpunkt sind bekannt, höchstens 20 je Gruppe.</param>
/// <param name="Ablauf">Der neuste Vorfall als Beispiel.</param>
/// <param name="OhneBeide">Worker, die beide Ereignisse gelesen und keines davon gemeldet haben.</param>
public sealed record Ausloeser(string RegelId, string Titel, int Treffer, int Bekannt, string System, IReadOnlyList<Ablaufschritt> Ablauf, IReadOnlyList<string> OhneBeide);

/// <param name="Davor">Regeln, deren Ereignis kurz davor auf demselben Worker auftrat.</param>
public sealed record Vorfall(string System, DateTime Zeit, string Grund, string Code, IReadOnlyList<Verweis> Davor);

public sealed record Verweis(string RegelId, string Titel);

/// <summary>Ein Fund von Defender. Derselbe Fund steht zweimal da, wenn er nur auf einem Teil der Worker bereinigt ist.</summary>
/// <param name="Aktion">Die letzte Aktion, leer wenn Defender keine meldet.</param>
public sealed record Fund(string Name, string Einstufung, IReadOnlyList<string> Worker, DateTime? Zuletzt, bool Bereinigt, string Aktion, bool Gescheitert, string Code);

/// <param name="Bluescreen">Nur beim Neustart: der Befund, der den Stoppcode erklärt.</param>
/// <param name="EinzelheitenFehlen">Ein älterer Sammler hat diese Ereignisse nur gezählt.</param>
public sealed record Zusammenhangsbild(IReadOnlyList<Ausloeser> Ausloeser, IReadOnlyList<Vorfall> Vorfaelle, IReadOnlyList<Fund> Funde, bool EinzelheitenFehlen, Verweis? Bluescreen = null);

/// <summary>Verbindet Befunde zu Ereignissen über Worker und Zeit. Reine Logik: Zeitliche Nähe beweist nichts, deshalb zählen nur feste Paare.</summary>
public static class Zusammenhang
{
    /// <summary>Erfahrungswerte fleXunite.</summary>
    private static readonly TimeSpan Davor = TimeSpan.FromMinutes(10), NachStart = TimeSpan.FromMinutes(5);
    private const int MindestensTreffer = 2, HoechstensVorfaelle = 20, HoechstensSchritte = 8;
    /// <summary>Ein Sammler vor 1.9 kennt die Art des Neustarts nicht. «keine Angabe» wäre dort eine falsche Aussage.</summary>
    private const string NichtGelesen = "nicht gelesen";
    private const string Defender = "Microsoft-Windows-Windows Defender", Dienste = "Service Control Manager", Citrix = "Citrix Desktop Service";
    private static readonly EreignisId Kernel = new("Microsoft-Windows-Kernel-Power", 41), Bluescreen = new("Microsoft-Windows-WER-SystemErrorReporting", 1001), KeinNetz = new("NETLOGON", 5719),
        Datentraeger = new("disk", 153), Dateisystem = new("Ntfs", 55);

    /// <summary>Was einen Befund technisch auslösen kann. Beide Seiten nennen ein Ereignis, an dem die Regel zu erkennen ist.</summary>
    private static readonly (EreignisId Befund, EreignisId[] Ausloeser)[] Paare =
    [
        (Kernel, [Bluescreen, new("Microsoft-Windows-Resource-Exhaustion-Detector", 2004), Datentraeger, Dateisystem]),
        (new(Dienste, 7000), [new(Dienste, 7009), KeinNetz]),
        (new("Microsoft-Windows-GroupPolicy", 1058), [KeinNetz]),
        (new(Citrix, 1022), [KeinNetz]),
        (new(Citrix, 1002), [KeinNetz]),
        (new("Microsoft-Windows-User Profiles Service", 1542), [Datentraeger, Dateisystem]),
        (new(Defender, 2001), [KeinNetz]),
    ];

    private static readonly EreignisId Start = new("EventLog", 6005), Erkannt = new(Defender, 1116), Gelungen = new(Defender, 1117);
    private static readonly EreignisId[] Gescheitert = [new(Defender, 1008), new(Defender, 1118), new(Defender, 1119)];
    /// <summary>Nur diese Aktionen beheben laut Microsoft einen Fund. «Zulassen», «keine» und «Blockieren» nicht.</summary>
    private static readonly string[] Behoben = ["Bereinigen", "Quarantäne", "Entfernen"];
    private static readonly string[] Stufen = ["schwerwiegend", "hoch", "mittel", "niedrig"];

    /// <param name="ergebnis">Ergebnis derselben Regel über dieselben Worker.</param>
    public static Zusammenhangsbild? Rechne(Ergebnis ergebnis, Regelsatz satz, IReadOnlyList<SystemDaten> worker)
    {
        var regel = ergebnis.Regel;
        if (regel.Ereignis is not { } b || ergebnis.Vorkommen is not { Count: > 0 } vorkommen) return null;
        var starts = Starts(worker);
        bool Neustart(Regel r) => r.Ereignis!.Ereignisse.Contains(Kernel);
        bool Stopp(Regel r) => r.Ereignis!.Ereignisse.Contains(Bluescreen);
        var ausloeser = Paare.Where(p => b.Ereignisse.Contains(p.Befund)).SelectMany(p => p.Ausloeser).Select(e => satz.Regeln.FirstOrDefault(r => r.NurServer == regel.NurServer && r.Ereignis?.Ereignisse.Contains(e) == true)).OfType<Regel>()
            .Select(r => (Regel: r, Punkte: Ereignisse.Punkte(OhneNachbar(r), satz.Ausnahmen, worker).ToLookup(p => p.System))).ToArray();

        var vorfaelle = Neustart(regel) ? Neustarts(regel, satz, worker, ausloeser.FirstOrDefault(a => Stopp(a.Regel)).Punkte)
            : [.. vorkommen.SelectMany(v => v.Zeitpunkte.Select(t => new Vorfall(v.System, t, v.Grund, v.Code, [])))];
        var eindeutig = worker.ToDictionary(s => s.System, Ereignisse.Eindeutig);
        Ereignispunkt[] Kurz(Vorfall v, ILookup<string, Ereignispunkt> punkte) => !eindeutig[v.System](v.Zeit) ? [] : [.. punkte[v.System].Where(p => eindeutig[v.System](p.Zeit) && p.Zeit <= v.Zeit && v.Zeit - p.Zeit <= Davor)];
        // Den Bluescreen meldet Windows erst nach dem Neustart. Er steht deshalb beim Vorfall selbst.
        bool Trifft(Vorfall v, Regel r, ILookup<string, Ereignispunkt> punkte) => Stopp(r) ? v.Grund == "Bluescreen" : Kurz(v, punkte).Length > 0;
        vorfaelle = [.. vorfaelle.Select(v => v with { Davor = [.. ausloeser.Where(a => !Stopp(a.Regel) && Trifft(v, a.Regel, a.Punkte)).Select(a => new Verweis(a.Regel.Id, a.Regel.Titel))] })
            .OrderByDescending(v => v.Zeit).ThenBy(v => v.System, StringComparer.Ordinal)];

        Ausloeser[] oft = [.. ausloeser.Select(a => (a.Regel, a.Punkte, Vorfaelle: vorfaelle.Where(v => Trifft(v, a.Regel, a.Punkte)).ToArray()))
            .Where(a => a.Vorfaelle.Length >= MindestensTreffer && a.Vorfaelle.Length * 2 >= vorfaelle.Length).OrderByDescending(a => a.Vorfaelle.Length)
            .Select(a => new Ausloeser(a.Regel.Id, a.Regel.Titel, a.Vorfaelle.Length, vorfaelle.Length, a.Vorfaelle[0].System,
                Stopp(a.Regel) ? [] : Ablauf(a.Vorfaelle[0], regel, a.Regel, Kurz(a.Vorfaelle[0], a.Punkte), starts[a.Vorfaelle[0].System]),
                [.. worker.Where(s => b.Ereignisse.Concat(a.Regel.Ereignis!.Ereignisse).All(e => Ereignisse.IstGelesen(e, s)) && !vorkommen.Any(v => v.System == s.System) && !a.Punkte.Contains(s.System)).Select(s => s.System)]))];
        var funde = b.Ereignisse.Any(e => e == Erkannt || Gescheitert.Contains(e)) ? Funde(worker) : [];
        var fehlen = worker.Any(s => Ereignisse.OhneEinzelheiten(s, b.Ereignisse));
        Vorfall[] zeigen = Neustart(regel) || vorfaelle.Any(v => v.Davor.Count > 0) ? [.. vorfaelle.Take(HoechstensVorfaelle)] : [];
        return oft.Length == 0 && zeigen.Length == 0 && funde.Length == 0 && !fehlen ? null : new(oft, zeigen, funde, fehlen,
            ausloeser.Where(a => Stopp(a.Regel)).Select(a => new Verweis(a.Regel.Id, a.Regel.Titel)).FirstOrDefault());
    }

    /// <summary>Wie oft ein Ereignis innert weniger Minuten nach einem Start des Workers kam.</summary>
    public static IReadOnlyList<Vorkommen>? MitStart(Ergebnis ergebnis, IReadOnlyList<SystemDaten> worker)
    {
        if (ergebnis.Vorkommen is not { } vorkommen || ergebnis.Regel.Ereignis!.Ereignisse.Contains(Kernel)) return ergebnis.Vorkommen;
        var (starts, eindeutig) = (Starts(worker), worker.ToDictionary(s => s.System, Ereignisse.Eindeutig));
        // Der Dienst, der den Start meldet, läuft nicht als Erster
        return [.. vorkommen.Select(v => v with { NachStart = v.Zeitpunkte.Count(z => eindeutig[v.System](z) && starts[v.System].Any(t => z >= t.AddMinutes(-1) && z - t <= NachStart)) })];
    }

    /// <summary>«Nicht neben» verhindert doppelte Befunde. Als Auslöser zählt das Ereignis gerade dann, wenn das andere folgt.</summary>
    private static Regel OhneNachbar(Regel r) => r with { Ereignis = r.Ereignis! with { NichtNeben = null } };

    private static ILookup<string, DateTime> Starts(IReadOnlyList<SystemDaten> worker) =>
        worker.SelectMany(s => Ereignisse.Punkte(s, [Start]).Select(p => p.Zeit).Concat(Ereignisse.LetzterStart(s) is { } t ? [t] : []).Where(Ereignisse.Eindeutig(s)).Select(t => (s.System, Zeit: t))).ToLookup(x => x.System, x => x.Zeit);

    /// <summary>Windows meldet einen Neustart als 41 und als 6008. Nur 41 sagt, wie es dazu kam.</summary>
    private static Vorfall[] Neustarts(Regel regel, Regelsatz satz, IReadOnlyList<SystemDaten> worker, ILookup<string, Ereignispunkt>? bluescreens)
    {
        Ereignispunkt[] alle = [.. Ereignisse.Punkte(regel, satz.Ausnahmen, worker)], kernel = [.. alle.Where(p => p.Ereignis == Kernel)];
        bool Nahe(Ereignispunkt a, Ereignispunkt c, TimeSpan abstand) => a.System == c.System && (a.Zeit - c.Zeit).Duration() <= abstand;
        return [.. kernel.Concat(alle.Where(p => p.Ereignis != Kernel && !kernel.Any(k => Nahe(p, k, NachStart)))).Select(p =>
            p.Grund != "Bluescreen" && bluescreens?[p.System].FirstOrDefault(s => Nahe(p, s, Davor)) is { } s ? new Vorfall(p.System, p.Zeit, "Bluescreen", s.Code, []) : new Vorfall(p.System, p.Zeit, p.Ereignis == Kernel && p.Grund.Length == 0 ? NichtGelesen : p.Grund, p.Code, []))];
    }

    private static Ablaufschritt[] Ablauf(Vorfall v, Regel regel, Regel ausloeser, Ereignispunkt[] davor, IEnumerable<DateTime> starts) =>
        [.. starts.Where(t => t <= v.Zeit && v.Zeit - t <= Davor).OrderDescending().Take(1).Select(t => new Ablaufschritt(t, regel.NurServer ? "Server gestartet" : "Worker gestartet", "", false))
            .Concat(davor.GroupBy(p => p.Ereignis).Select(g => new Ablaufschritt(g.Max(p => p.Zeit), ausloeser.Titel, $"{g.Key.Quelle} {g.Key.Id}", false)))
            .OrderBy(s => s.Zeit).ThenBy(s => s.Ereignis, StringComparer.Ordinal).TakeLast(HoechstensSchritte - 1).Append(new(v.Zeit, regel.Titel, "", true))];

    private static Fund[] Funde(IReadOnlyList<SystemDaten> worker) =>
        [.. worker.SelectMany(s => Ereignisse.Punkte(s, [Erkannt, Gelungen, .. Gescheitert])).Where(p => p.Name.Length > 0).GroupBy(p => (p.System, p.Name)).Select(g =>
        {
            DateTime? Letzter(Func<Ereignispunkt, bool> welche) => g.Where(welche).Select(p => (DateTime?)p.Zeit).Max();
            var behoben = Letzter(p => p.Ereignis == Gelungen && Behoben.Contains(p.Grund));
            // In derselben Sekunde steht die Reihenfolge nicht fest: Eine gescheiterte Aktion zählt dann als offen
            var bereinigt = behoben is { } t && !(Letzter(p => p.Ereignis == Erkannt) > t) && !(Letzter(p => Gescheitert.Contains(p.Ereignis)) >= t);
            var aktion = g.Where(p => p.Ereignis != Erkannt && (!bereinigt || Behoben.Contains(p.Grund))).OrderByDescending(p => p.Zeit).ThenByDescending(p => p.Ereignis != Gelungen).FirstOrDefault();
            return (g.Key.System, g.Key.Name, Einstufung: g.Select(p => p.Einstufung).FirstOrDefault(e => e.Length > 0) ?? "", Zuletzt: Letzter(_ => true), Bereinigt: bereinigt, Aktion: aktion?.Grund ?? "", Gescheitert: !bereinigt && aktion is not null && aktion.Ereignis != Gelungen, Code: bereinigt ? "" : aktion?.Code ?? "");
        }).GroupBy(f => (f.Name, f.Einstufung, f.Bereinigt, f.Aktion, f.Gescheitert, f.Code))
            .Select(g => new Fund(g.Key.Name, g.Key.Einstufung, [.. g.Select(f => f.System).Order(StringComparer.Ordinal)], g.Max(f => f.Zuletzt), g.Key.Bereinigt, g.Key.Aktion, g.Key.Gescheitert, g.Key.Code))
            .OrderBy(f => f.Bereinigt).ThenBy(f => Array.IndexOf(Stufen, f.Einstufung) is >= 0 and var i ? i : Stufen.Length).ThenBy(f => f.Name, StringComparer.Ordinal).ThenBy(f => f.Aktion, StringComparer.Ordinal).ThenBy(f => f.Code, StringComparer.Ordinal)];
}
