using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;

namespace AssessmentAssistent.Regeln;

/// <summary>Eintrag aus «listen/aufgaben.yaml».</summary>
/// <param name="Wendung">Womit das Fazit die Aufgabe nennt: «4 davon behebt ein Update der Programme.»</param>
/// <param name="Regeln">Kennungen oder ein Muster wie «PRG-*».</param>
/// <param name="Aufwand">Gilt nur, wenn kein Befund einen eigenen nennt. Erfahrungswert fleXunite.</param>
public sealed record Aufgabenvorlage(string Id, string Titel, string? Wendung, IReadOnlyList<string> Regeln, Aufwand? Aufwand, IReadOnlyList<string> Schritte)
{
    /// <summary>Statt der Schritte, wenn nur gewöhnliche Server betroffen sind. Leer, wenn dieselben passen.</summary>
    public IReadOnlyList<string> SchritteServer { get; init; } = [];
}

/// <param name="Dringend">So viele der Befunde haben die Schwere «hoch».</param>
/// <param name="Schritte">Für die ganze Aufgabe. Leer, wenn der Befund zu keiner Vorlage gehört.</param>
public sealed record Aufgabe(string Id, string Titel, string? Wendung, Schwere Schwere, int Dringend, Aufwand? Aufwand, IReadOnlyList<string> RegelIds, IReadOnlyList<string> Schritte);

/// <summary>Fasst offene Befunde zusammen, die jemand in einem Arbeitsgang erledigt. Reine Logik, nichts davon wird gespeichert.</summary>
public static class Aufgaben
{
    /// <summary>Eine genaue Kennung geht vor einem Muster.</summary>
    public static Aufgabenvorlage? Vorlage(string regelId, IReadOnlyList<Aufgabenvorlage> vorlagen) =>
        vorlagen.FirstOrDefault(v => v.Regeln.Contains(regelId)) ?? vorlagen.FirstOrDefault(v => v.Regeln.Any(r => r.Contains('*') && Muster.Passt(r, regelId)));

    /// <summary>Bis zu drei Befunde für das Gespräch: der schwerste aus jeder der ersten Aufgaben. Gibt es weniger Aufgaben, folgen deren nächste Befunde.</summary>
    public static IReadOnlyList<string> Vorschlag(IReadOnlyList<Aufgabe> aufgaben) =>
        [.. aufgaben.SelectMany((a, nr) => a.RegelIds.Select((id, platz) => (id, platz, nr))).OrderBy(x => x.platz).ThenBy(x => x.nr).Select(x => x.id).Take(3)];

    /// <summary>Die Reihenfolge ist ein Erfahrungswert von fleXunite: Schwere, dringende Befunde, kleiner Aufwand, Anzahl.</summary>
    public static IReadOnlyList<Aufgabe> Aus(IReadOnlyList<Befund> befunde, IReadOnlyList<Aufgabenvorlage> vorlagen) =>
        [.. befunde.Where(b => b.Offen).GroupBy(b => Vorlage(b.Ergebnis.Regel.Id, vorlagen)?.Id ?? b.Ergebnis.Regel.Id, StringComparer.Ordinal).Select(g =>
            {
                var vorlage = vorlagen.FirstOrDefault(v => v.Id == g.Key);
                Befund[] eigene = [.. g.OrderBy(b => b.Ergebnis.Regel.Schwere).ThenBy(b => b.Ergebnis.Regel.Id, StringComparer.Ordinal)];
                return new Aufgabe(g.Key, vorlage?.Titel ?? eigene[0].Titel, vorlage?.Wendung, eigene[0].Ergebnis.Regel.Schwere, eigene.Count(b => b.Ergebnis.Regel.Schwere == Schwere.Hoch),
                    eigene.Max(b => b.Ergebnis.Regel.Aufwand) ?? vorlage?.Aufwand, [.. eigene.Select(b => b.Ergebnis.Regel.Id)], vorlage is null ? [] : vorlage.SchritteServer.Count > 0 && eigene.All(b => b.Ergebnis.Regel.NurServer) ? vorlage.SchritteServer : vorlage.Schritte);
            })
            .OrderBy(a => a.Schwere).ThenByDescending(a => a.Dringend).ThenBy(a => a.Aufwand ?? Aufwand.Mittel).ThenByDescending(a => a.RegelIds.Count).ThenBy(a => a.Id, StringComparer.Ordinal)];
}
