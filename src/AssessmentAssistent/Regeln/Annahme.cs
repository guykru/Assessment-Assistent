using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AssessmentAssistent.Regeln;

/// <summary>
/// Woran eine bewusste Annahme hängt. Sie gilt weiter, wenn es gleich bleibt oder besser wird, und endet, wenn etwas Neues dazukommt.
/// Von den Einzelheiten nur Prüfsummen, damit kein Kontoname an einer zweiten Stelle steht.
/// </summary>
/// <param name="Werte">Die gelesenen Werte der abweichenden Systeme. Bei Ereignissen leer: Ihre Anzahl ist bei jedem Lesen eine andere.</param>
/// <param name="Namen">Konten, Ausnahmen oder Programme mit ihrem Modul.</param>
/// <param name="Anzahl">Volle Anzahl der Einzelheiten, auch der nicht genannten.</param>
public sealed record Annahme(IReadOnlyList<string> Werte, int Systeme, IReadOnlyList<string> Namen, int Anzahl, string? BehobenAb)
{
    /// <summary>Erst mehr als doppelt so viele Systeme zählen bei Ereignissen als neu. Erfahrungswert fleXunite.</summary>
    private const int FaktorEreignis = 2;

    private const string Wert = "Der Wert hat sich seit der Annahme geändert", Mehr = "Seit der Annahme sind mehr Systeme betroffen";

    public static string Aus(Ergebnis e) => JsonSerializer.Serialize(Von(e));

    private static Annahme Von(Ergebnis e)
    {
        var ereignis = e.Regel.Ereignis is not null;
        var namen = ereignis ? (e.Auffaellig ?? []).Select(a => $"{a.Programm}|{a.Modul}".ToUpperInvariant()) : e.Einzelheiten ?? [];
        // Nennt die Regel Einzelheiten, ist der Wert nur deren Anzahl
        var werte = ereignis || e.Einzelheiten is { Count: > 0 } ? [] : e.Einzeln.Where(x => x.Status == Status.Abweichend).Select(x => x.Gelesen);
        return new([.. werte.Distinct().Order(StringComparer.Ordinal)], e.Betroffen, [.. namen.Select(Kurz).Distinct().Order(StringComparer.Ordinal)], ereignis ? 0 : e.EinzelheitenGesamt, e.BehobenAb);
    }

    /// <summary>Leer, wenn die Annahme noch gilt. Sonst der Grund, warum nicht.</summary>
    public static string? Bruch(string? gemerkt, Ergebnis jetzt)
    {
        if (gemerkt is null) return Wert;
        if (!gemerkt.StartsWith('{')) return gemerkt == jetzt.Merkmal ? null : Wert; // Bis App 0.1.22
        var (alt, neu) = (JsonSerializer.Deserialize<Annahme>(gemerkt)!, Von(jetzt));
        var ereignis = jetzt.Regel.Ereignis is not null;
        if (neu.Namen.Except(alt.Namen).Any() || neu.Anzahl > alt.Anzahl || neu.BehobenAb != alt.BehobenAb || !(NichtSchlechter(jetzt.Regel, alt.Werte, neu.Werte) || !neu.Werte.Except(alt.Werte).Any())) return Wert;
        return neu.Systeme > alt.Systeme * (ereignis ? FaktorEreignis : 1) ? Mehr : null;
    }

    /// <summary>Bei «mindestens» und «höchstens» ist klar, welche Richtung besser ist.</summary>
    private static bool NichtSchlechter(Regel regel, IReadOnlyList<string> alt, IReadOnlyList<string> neu)
    {
        if (regel.Pruefung?.Vergleich is not (Vergleich.Mindestens or Vergleich.Hoechstens) || alt.Count == 0 || neu.Count == 0) return false;
        decimal?[] vorher = [.. alt.Select(Zahl)], jetzt = [.. neu.Select(Zahl)];
        if (vorher.Concat(jetzt).Any(z => z is null)) return false;
        return regel.Pruefung.Vergleich == Vergleich.Hoechstens ? jetzt.Max() <= vorher.Max() : jetzt.Min() >= vorher.Min();
    }

    private static decimal? Zahl(string text) => decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var z) ? z : null;

    private static string Kurz(string name) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name)));
}
