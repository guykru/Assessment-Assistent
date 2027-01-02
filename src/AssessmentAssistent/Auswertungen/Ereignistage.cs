using System.Globalization;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Auswertungen;

/// <param name="OhneTag">So viele Ereignisse nannte der Sammler ohne Tag (vor 1.29).</param>
public sealed record Tageszeile(string RegelId, string Programm, string Modul, IReadOnlyDictionary<string, int> JeTag, int OhneTag);

/// <param name="Stunden">Gelesene Stunden je Tag. Ein Tag, der fehlt, ist nicht gelesen.</param>
public sealed record Gelesenetage(string System, string Rolle, IReadOnlyDictionary<string, double> Stunden);

/// <summary>Was zwischen dem Lesen am Abend und dem Löschen der Protokolle verloren geht.</summary>
public sealed record Nachtluecke(int Stunden, string Liest, string Beginnt);

/// <param name="Ueberschnitten">So viele Abende zählen nicht ganz mit, damit nichts doppelt zählt (Sammler vor 1.29).</param>
public sealed record Ereignistage(int Zeitraum, int Abende, IReadOnlyList<string> Tage, IReadOnlyList<Tageszeile> Zeilen, IReadOnlyList<Gelesenetage> Gelesen, Nachtluecke? Luecke, int Ueberschnitten)
{
    private const int MindestensNaechte = 2;

    /// <summary>Leer, solange von keinem System mehrere Abende vorliegen.</summary>
    public static Ereignistage? Rechne(int zeitraum, IReadOnlyList<SystemDaten> daten, IEnumerable<Ergebnis> ergebnisse, IReadOnlyList<Ausnahme> ausnahmen)
    {
        SystemDaten[] systeme = [.. daten.Where(s => s.Modus is "Worker" or "Server" && s.Daten.ContainsKey(Ereignisse.Bereich))];
        var abende = systeme.SelectMany(s => Ereignisverlauf.Abende(s.Daten[Ereignisse.Bereich])).Distinct().ToArray();
        if (abende.Length < 2) return null;

        // Was ein System mit nur einem ZIP von früher hat, sprengt die Tabelle nicht
        var (letzter, erster) = (DateOnly.FromDateTime(abende.Max()), DateOnly.FromDateTime(Ereignisverlauf.Ab(abende.Max(), zeitraum)));
        var gelesen = systeme.Select(s => (System: s, Zeiten: Ereignisverlauf.Gelesen(new(s.BeginnVon(Ereignisse.Bereich), s.Daten[Ereignisse.Bereich])))).ToArray();
        var stunden = gelesen.Select(g => new Gelesenetage(g.System.System, g.System.Modus, JeTag(g.Zeiten, erster, letzter))).OrderBy(g => g.Rolle == "Worker" ? 0 : 1).ThenBy(g => g.System, StringComparer.Ordinal).ToArray();
        Tageszeile[] zeilen = [.. ergebnisse.SelectMany(e => (e.Auffaellig ?? []).Select(a =>
        {
            var jeTag = Ereignisse.JeTag(e.Regel, ausnahmen, [.. systeme.Where(s => s.Modus == (e.Regel.NurServer ? "Server" : "Worker"))], a).Where(t => t.Key >= erster && t.Key <= letzter).OrderBy(t => t.Key).ToDictionary(t => Text(t.Key), t => t.Value);
            return new Tageszeile(e.Regel.Id, a.Programm, a.Modul, jeTag, Math.Max(0, a.Anzahl - jeTag.Values.Sum()));
        }))];

        // Der Zeitraum beginnt am Abend. Dieser angebrochene Tag steht nur da, wenn es dazu etwas gibt
        var ab = stunden.Any(g => g.Stunden.ContainsKey(Text(erster))) || zeilen.Any(z => z.JeTag.ContainsKey(Text(erster))) ? erster : erster.AddDays(1);
        return new(zeitraum, abende.Select(DateOnly.FromDateTime).Distinct().Count(), [.. Enumerable.Range(0, letzter.DayNumber - ab.DayNumber + 1).Select(i => Text(ab.AddDays(i)))], zeilen, stunden, Nacht(gelesen.SelectMany(g => Naechte(g.Zeiten))),
            systeme.SelectMany(s => Ereignisverlauf.Ueberschnitten(s.Daten[Ereignisse.Bereich])).Select(DateOnly.FromDateTime).Distinct().Count());
    }

    private static Dictionary<string, double> JeTag(IReadOnlyList<Lesezeit> zeiten, DateOnly erster, DateOnly letzter)
    {
        var tage = new Dictionary<string, double>();
        foreach (var z in zeiten)
            for (var t = Spaeter(DateOnly.FromDateTime(z.Von), erster); t <= letzter && t.ToDateTime(default) < z.Bis; t = t.AddDays(1))
            {
                var (von, bis) = (t.ToDateTime(default), t.AddDays(1).ToDateTime(default));
                tage[Text(t)] = Math.Round(tage.GetValueOrDefault(Text(t)) + ((z.Bis < bis ? z.Bis : bis) - (z.Von > von ? z.Von : von)).TotalHours, 1);
            }
        return tage;
    }

    private static DateOnly Spaeter(DateOnly a, DateOnly b) => a > b ? a : b;
    private static string Text(DateOnly tag) => tag.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Länger als ein Tag heisst: Ein Abend fehlt. Das steht schon in der Tabelle.</summary>
    private static IEnumerable<(DateTime Liest, DateTime Beginnt)> Naechte(IReadOnlyList<Lesezeit> zeiten) =>
        zeiten.Zip(zeiten.Skip(1), (a, b) => (Liest: a.Bis, Beginnt: b.Von)).Where(n => (n.Beginnt - n.Liest).TotalHours < 24);

    private static Nachtluecke? Nacht(IEnumerable<(DateTime Liest, DateTime Beginnt)> naechte)
    {
        var alle = naechte.OrderBy(n => n.Beginnt - n.Liest).ToArray();
        if (alle.Select(n => n.Liest.Date).Distinct().Count() < MindestensNaechte) return null;
        var mitte = alle[alle.Length / 2];
        var stunden = (mitte.Beginnt - mitte.Liest).TotalHours;
        return stunden < 1 ? null : new((int)Math.Round(stunden), mitte.Liest.ToString("HH:mm", CultureInfo.InvariantCulture), mitte.Beginnt.ToString("HH:mm", CultureInfo.InvariantCulture));
    }
}
