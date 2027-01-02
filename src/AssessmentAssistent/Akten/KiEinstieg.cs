using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Akten;

/// <summary>Ein Befund, zu dem die KI etwas sagen kann oder schon etwas gesagt hat.</summary>
/// <param name="Moeglich">Er weicht ab und lässt sich analysieren. Sonst ist nur eine frühere Analyse da.</param>
public sealed record KiBefund(string RegelId, string Titel, Schwere Schwere, Status Status, int Anzahl, int Systeme, bool FuerServer, bool Moeglich, bool Akzeptiert, DateTime? AnalyseVom);

/// <summary>Was der Reiter «KI» einer Akte zeigt. Liest nur und überträgt nichts.</summary>
public sealed class KiEinstieg(Datenbank db)
{
    /// <summary>Zuerst was offen ist, nach Schwere und Anzahl. Akzeptiertes und was nicht mehr abweicht steht nur da, wenn es eine Analyse gibt.</summary>
    public IReadOnlyList<KiBefund> Befunde(long akteId) => db.Lesen(v =>
    {
        Aktenablage.Hole(v, akteId);
        var analysen = v.Lies("SELECT regel_id, am FROM ki_analyse WHERE akte_id=$1", r => (Regel: r.GetString(0), Am: r.Zeit(1)), akteId).ToDictionary(a => a.Regel, a => a.Am);
        return (IReadOnlyList<KiBefund>)[.. Bearbeitungen.Befunde(v, akteId).Where(b => Zaehlt(b) || analysen.ContainsKey(b.Ergebnis.Regel.Id)).Select(b =>
        {
            var (e, moeglich) = (b.Ergebnis, Angaben.Moeglich(b.Ergebnis));
            var vorkommen = moeglich ? e.Vorkommen ?? [] : [];
            return new KiBefund(e.Regel.Id, b.Titel, e.Regel.Schwere, e.Status, Ereignisse.Summe(vorkommen.Select(x => x.Anzahl)), vorkommen.Select(x => x.System).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                e.Regel.NurServer, moeglich, b.Akzeptiert, analysen.TryGetValue(e.Regel.Id, out var am) ? am : null);
        }).OrderBy(b => !b.Moeglich).ThenBy(b => b.Akzeptiert).ThenBy(b => b.Schwere).ThenByDescending(b => b.Anzahl).ThenBy(b => b.RegelId, StringComparer.Ordinal)];
    });

    /// <summary>Dieselbe Zählung steht beim Reiter.</summary>
    internal static bool Zaehlt(Befund b) => b.Offen && Angaben.Moeglich(b.Ergebnis);
}
