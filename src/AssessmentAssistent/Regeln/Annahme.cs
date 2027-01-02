using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AssessmentAssistent.Regeln;

/// <summary>
/// Woran eine bewusste Annahme hängt. Sie gilt weiter, wenn es gleich bleibt oder besser wird, und endet, wenn etwas Neues dazukommt.
/// Von den Einzelheiten nur Prüfsummen, damit kein Kontoname an einer zweiten Stelle steht.
/// </summary>
/// <param name="Systeme">Je abweichendes System der gelesene Wert. Verzeichnis und Mandant zählen als eines, gleich von wo gelesen. Ohne Wert bei Ereignissen und bei Einzelheiten ohne Grenze: Er ist nur deren Anzahl.</param>
/// <param name="Namen">Konten, Ausnahmen oder Programme mit ihrem Modul.</param>
/// <param name="Anzahl">Volle Anzahl der Einzelheiten, auch der nicht genannten.</param>
/// <param name="Ausgenutzt">Nur bei Programmen: so viele Lücken werden laut CISA ausgenutzt. Leer bei Annahmen bis App 0.1.29, sie enden nicht durch das Update.</param>
/// <param name="Schwere">Nur bei Programmen: Sie folgt dort aus den Lücken.</param>
public sealed record Annahme(IReadOnlyDictionary<string, string> Systeme, IReadOnlyList<string> Namen, int Anzahl, string? BehobenAb, int? Ausgenutzt = null, Schwere? Schwere = null)
{
    /// <summary>Erst mehr als doppelt so viele Systeme zählen bei Ereignissen als neu. Erfahrungswert fleXunite.</summary>
    private const int FaktorEreignis = 2;

    /// <summary>Die Dauer einer Verbindung schwankt von Messung zu Messung. Erst mehr als das Doppelte zählt als schlechter. Erfahrungswert fleXunite.</summary>
    private const int FaktorMessung = 2;

    private const string Wert = "Der Wert hat sich seit der Annahme geändert", Mehr = "Seit der Annahme sind mehr Systeme betroffen", Schwerer = "Seit der Annahme ist eine schwerere oder ausgenutzte Lücke dazugekommen", Anderes = "Seit der Annahme ist ein anderes System betroffen";

    public static string Aus(Ergebnis e) => JsonSerializer.Serialize(Von(e));

    private static Annahme Von(Ergebnis e)
    {
        var ereignis = e.Regel.Ereignis is not null;
        var namen = ereignis ? (e.Auffaellig ?? []).Select(a => $"{a.Programm}|{a.Modul}".ToUpperInvariant()) : e.Einzelheiten ?? [];
        var ohneWert = ereignis || e.Einzelheiten is { Count: > 0 } && e.Regel.Pruefung?.Vergleich is not (Vergleich.Hoechstens or Vergleich.Mindestens);
        var systeme = e.Einzeln.Where(x => x.Status == Status.Abweichend).GroupBy(x => e.Regel.Bereich is "ad" or "entra" or Verbindungsfehler.Bereich ? "" : Kurz(x.System.ToUpperInvariant()));
        return new(systeme.OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => ohneWert ? "" : Schlechtester(e.Regel, [.. g.Select(x => x.Gelesen).Distinct().Order(StringComparer.Ordinal)])),
            [.. namen.Select(Kurz).Distinct().Order(StringComparer.Ordinal)], ereignis ? 0 : e.EinzelheitenGesamt, e.BehobenAb, e.Regel.Programm is null ? null : e.LueckenAusgenutzt, e.Regel.Programm is null ? null : e.Regel.Schwere);
    }

    /// <summary>Lesen zwei Verwaltungsserver dasselbe, zählt bei einer Grenze der schlechtere Wert.</summary>
    private static string Schlechtester(Regel regel, string[] werte) => werte.Length > 1 && werte.All(w => Zahl(w) is not null) ? regel.Pruefung?.Vergleich switch
    {
        Vergleich.Hoechstens => werte.MaxBy(Zahl)!,
        Vergleich.Mindestens => werte.MinBy(Zahl)!,
        _ => string.Join('|', werte),
    } : string.Join('|', werte);

    /// <summary>Leer, wenn die Annahme noch gilt. Sonst der Grund, warum nicht.</summary>
    public static string? Bruch(string? gemerkt, Ergebnis jetzt)
    {
        if (gemerkt is null) return Wert;
        var (alt, neu) = (Lies(gemerkt), Von(jetzt));
        if (alt is null) return gemerkt == jetzt.Merkmal ? null : Wert;
        if (neu.Namen.Except(alt.Namen).Any() || neu.Anzahl > alt.Anzahl || neu.BehobenAb != alt.BehobenAb) return Wert;
        // Eine weitere Lücke allein genügt nicht, wenn dieselbe Version sie behebt. Wird sie ausgenutzt oder ist sie schwerer, ist es ein anderes Risiko
        if (neu.Ausgenutzt > alt.Ausgenutzt || neu.Schwere < alt.Schwere) return Schwerer;
        if (jetzt.Regel.Ereignis is not null) return neu.Systeme.Count > alt.Systeme.Count * FaktorEreignis ? Mehr : null;
        if (neu.Systeme.Keys.Except(alt.Systeme.Keys).Any()) return neu.Systeme.Count > alt.Systeme.Count ? Mehr : Anderes;
        // Bis App 0.1.24 fehlte der Wert bei allen Regeln mit Einzelheiten. Eine solche Annahme endet nicht durch das Update
        return neu.Systeme.All(s => s.Value == alt.Systeme[s.Key] || alt.Systeme[s.Key].Length == 0 || NichtSchlechter(jetzt.Regel, alt.Systeme[s.Key], s.Value)) ? null : Wert;
    }

    /// <summary>Leer bei einer Annahme bis App 0.1.22: Dort steht nur der Wert, der auch wie JSON aussehen kann.</summary>
    private static Annahme? Lies(string gemerkt)
    {
        if (!gemerkt.StartsWith('{')) return null;
        try { return JsonSerializer.Deserialize<Annahme>(gemerkt) is { Systeme: not null, Namen: not null } a ? a : null; }
        catch (JsonException) { return null; }
    }

    /// <summary>Bei «mindestens» und «höchstens» ist klar, welche Richtung besser ist.</summary>
    private static bool NichtSchlechter(Regel regel, string alt, string neu) => (regel.Pruefung?.Vergleich, Zahl(alt), Zahl(neu)) switch
    {
        (Vergleich.Hoechstens, { } vorher, { } jetzt) => jetzt <= (regel.Bereich == Verbindungen.Bereich ? vorher * FaktorMessung : vorher),
        (Vergleich.Mindestens, { } vorher, { } jetzt) => jetzt >= vorher,
        _ => false,
    };

    private static decimal? Zahl(string text) => decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var z) ? z : null;

    private static string Kurz(string name) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name)));
}
