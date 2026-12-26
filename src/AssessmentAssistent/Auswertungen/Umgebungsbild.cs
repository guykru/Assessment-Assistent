using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Auswertungen;

/// <param name="Luecken">Was fehlt und warum. Nicht gelesen ist nie «in Ordnung».</param>
/// <param name="Inhalt">Leer, wenn es von keinem Worker Daten gibt.</param>
public sealed record Auswertung<T>(IReadOnlyList<string> Luecken, T? Inhalt) where T : class
{
    /// <summary>Steht in der Kundenakte, wenn es keinen Inhalt gibt.</summary>
    public string Kurz { get; init; } = "nicht gelesen";
}

/// <summary>Die fünf Auswertungen zur Umgebung. Hinweise, keine Befunde.</summary>
/// <param name="Worker">Worker, von denen mehr als Ereignisse gelesen wurde.</param>
public sealed record Umgebungsbild(int Worker, Auswertung<Supportbild> Supportende, Auswertung<Vergleichsbild> Unterschiede,
    Auswertung<IReadOnlyList<Zertifikatzeile>> Zertifikate, Auswertung<TeamsEdgeBild> TeamsEdge, Auswertung<Ballastbild> Ballast)
{
    public static Umgebungsbild Berechne(IReadOnlyList<SystemDaten> systeme, Listen listen, Grenzwerte grenzwerte, DateOnly stichtag)
    {
        SystemDaten[] worker = [.. systeme.Where(s => s.Modus == "Worker" && s.Bereiche.Keys.Any(b => b != Ereignisse.Bereich)).OrderBy(s => s.System, StringComparer.Ordinal)];

        var vergleich = Auswertungen.Unterschiede.Berechne(worker);
        string[] ohneUpdates = [.. worker.Where(w => w.Bereich("version") is { } v && v.Feld("Updates") is null && !w.Verborgen("version", "Updates")).Select(w => w.System)];
        return new(worker.Length,
            Mit(Luecken("version", "Windows", "Office", "Programme"), Gelesen("version"), () => Auswertungen.Supportende.Berechne(worker, listen, grenzwerte, stichtag)),
            worker.Length < 2 ? new(["Ein Vergleich braucht mindestens zwei Worker"], null) { Kurz = "nur ein Worker" }
                : new([.. vergleich.NichtVerglichen, .. ohneUpdates.Length == 0 ? Array.Empty<string>() : [Zeile("Updates: mit diesem Sammler nicht gelesen", ohneUpdates)]],
                    Gelesen("version") || Gelesen("fslogix") || Gelesen("defender") ? vergleich : null),
            Mit([.. Luecken("zertifikate"), .. OhneDatum()], Gelesen("zertifikate"), () => Auswertungen.Zertifikate.Berechne(worker, grenzwerte, stichtag)),
            Mit([.. Luecken("teams-edge"), .. Luecken("version", "Programme").Select(l => "Programme: " + l)], Gelesen("teams-edge") || Gelesen("version"), () => Auswertungen.TeamsEdge.Berechne(worker)),
            Mit(Luecken("ballast"), Gelesen("ballast"), () => Auswertungen.Ballast.Berechne(worker, listen.Ballast)));

        bool Gelesen(string bereich) => worker.Any(w => w.Bereich(bereich) is not null);

        Auswertung<T> Mit<T>(IReadOnlyList<string> luecken, bool gelesen, Func<T> berechne) where T : class =>
            new(gelesen || luecken.Count > 0 ? luecken : ["Keine Angaben gefunden"], gelesen ? berechne() : null);

        IEnumerable<string> OhneDatum() =>
            worker.Select(w => (w.System, Anzahl: Auswertungen.Zertifikate.OhneDatum(w))).Where(w => w.Anzahl > 0).Select(w => $"{w.Anzahl} {(w.Anzahl == 1 ? "Zertifikat" : "Zertifikate")} ohne lesbares Ablaufdatum: {w.System}");

        string Zeile(string grund, string[] betroffen) => betroffen.Length == worker.Length ? grund : $"{grund}: {string.Join(", ", betroffen)}";

        // Lücken in anderen Teilen des Bereichs betreffen die Auswertung nicht
        string[] Luecken(string bereich, params string[] teile) =>
            [.. worker.Select(w => (w.System, Grund: Grund(w, bereich, teile))).Where(x => x.Grund is not null).GroupBy(x => x.Grund!).Select(g => Zeile(g.Key, [.. g.Select(x => x.System)])).Order(StringComparer.Ordinal)];
    }

    internal static string? Grund(SystemDaten w, string bereich, string[] teile)
    {
        if (!w.Bereiche.TryGetValue(bereich, out var b)) return "Mit diesem Sammler nicht gelesen";
        if (b.Status == Bereichsstand.Gelesen) return null;
        if (b.Status == Bereichsstand.Teilweise && teile.Length > 0 && b.NichtLesbar.Count > 0 && !teile.Any(t => b.NichtLesbar.Any(n => n == t || n.StartsWith(t + "/", StringComparison.Ordinal)))) return null;
        return b.Grund.Length > 0 ? b.Grund : "Nicht gelesen";
    }
}
