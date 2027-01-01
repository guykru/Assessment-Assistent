using System.Text.RegularExpressions;
using AssessmentAssistent.Regeln;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <param name="Vorgeschlagen">Der Name passt zum selben Kunden.</param>
public sealed record Vergleichsakte(long Id, string Name, DateTime DatenVom, bool Vorgeschlagen);

/// <param name="Kandidaten">Bewertete Akten mit älteren Daten: zuerst die mit passendem Namen, dann die neusten.</param>
/// <param name="Mit">Leer, wenn nichts gewählt ist und kein Name passt.</param>
public sealed record Vergleichsergebnis(IReadOnlyList<Vergleichsakte> Kandidaten, Vergleichsakte? Mit, string? RegelstandDamals, string? RegelstandHeute, Vergleichsbild? Bild);

/// <summary>Vergleicht eine Akte mit einer früheren. Liest nur gespeicherte Bewertungen und merkt sich nichts.</summary>
public sealed partial class Vergleiche(Datenbank db)
{
    public Vergleichsergebnis Lies(long akteId, long? mit) => db.Lesen(v =>
    {
        var akte = Aktenablage.Hole(v, akteId);
        var heute = Bewertungen.Aktuelle(v, akteId);
        var kandidaten = heute is null ? [] : Kandidaten(v, akte);
        var gewaehlt = mit is { } id ? kandidaten.FirstOrDefault(k => k.Id == id) ?? throw new Abgelehnt(409, "Mit dieser Akte lässt sich nicht vergleichen. Es braucht eine bewertete Akte mit älteren Daten.")
            : kandidaten.FirstOrDefault(k => k.Vorgeschlagen);
        if (gewaehlt is null || heute is null) return new Vergleichsergebnis(kandidaten, null, null, heute?.Regelstand, null);
        var damals = Bewertungen.Aktuelle(v, gewaehlt.Id)!;
        return new(kandidaten, gewaehlt, damals.Regelstand, heute.Regelstand,
            Assessmentvergleich.Aus(Bearbeitungen.Befunde(v, gewaehlt.Id), damals.Schwellen, Bearbeitungen.Befunde(v, akteId), heute.Schwellen));
    });

    private static IReadOnlyList<Vergleichsakte> Kandidaten(SqliteConnection v, Akte akte)
    {
        var bewertet = v.Lies("SELECT DISTINCT akte_id FROM bewertung", r => r.GetInt64(0)).ToHashSet();
        return [.. Aktenablage.Alle(v).Where(a => bewertet.Contains(a.Id) && a.DatenVom < akte.DatenVom)
            .Select(a => new Vergleichsakte(a.Id, a.Name, a.DatenVom!.Value, GleicherKunde(akte.Name, a.Name))).OrderByDescending(a => a.Vorgeschlagen).ThenByDescending(a => a.DatenVom)];
    }

    /// <summary>Namen sind in der App eindeutig. Ein zweites Assessment heisst deshalb «Muster AG 2027» oder «Muster AG Nachkontrolle».
    /// Nur Jahr und Datum zählen nicht: «Standort 1» und «Standort 2» sind zwei Kunden.</summary>
    internal static bool GleicherKunde(string a, string b)
    {
        string[] Woerter(string name) => [.. Wort().Matches(Datum().Replace(name.ToUpperInvariant(), " ")).Select(m => m.Value)];
        var (kurz, lang) = (Woerter(a), Woerter(b));
        if (kurz.Length > lang.Length) (kurz, lang) = (lang, kurz);
        return kurz.Length > 0 && (kurz.Length == lang.Length || kurz.Length > 1) && lang.Take(kurz.Length).SequenceEqual(kurz);
    }

    [GeneratedRegex(@"(?<![\p{L}\p{N}])(?:(?:19|20)\d{2}(?:[./-]\d{1,2}){1,2}|(?:\d{1,2}[./-]){0,2}(?:19|20)\d{2})(?![\p{L}\p{N}])")]
    private static partial Regex Datum();

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Wort();
}
