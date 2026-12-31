using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Anleitungen;

/// <summary>«KontrolleOffen» heisst nicht «behoben»: Das zeigt erst das neue Lesen.</summary>
public enum Fortschrittsstand { NichtBegonnen, Begonnen, KontrolleOffen }

public sealed record Fortschritt(int Erledigt, int Gesamt, Fortschrittsstand Stand);

/// <param name="Zuerst">Schritte zu einer Ursache, die die App kennt. Leer, wenn sie keine kennt.</param>
/// <param name="Werte">Aus dem ZIP, je Platzhalter die häufigsten zuerst. Die Oberfläche prüft sie, bevor sie in einem Befehl stehen.</param>
/// <param name="Erledigt">Nur Schritte, die es noch gibt.</param>
public sealed record Anleitungsbild(Anleitung Anleitung, IReadOnlyList<ErsterSchritt> Zuerst, IReadOnlyDictionary<string, string[]> Werte, IReadOnlyDictionary<string, DateTime> Erledigt, DateTime? Begonnen, Fortschritt Fortschritt)
{
    private const string Dienste = "Service Control Manager";

    public bool Kennt(string schritt) => Kennungen().Contains(schritt);

    /// <summary>Der Schritt ändert etwas: Ab ihm zählt die Kontrolle.</summary>
    public bool Behebt(string schritt) => Zuerst.Any(s => s.Id == schritt) || Anleitung.Schritte.Any(s => s.Id == schritt && s.Phase == Phase.Beheben);

    private IEnumerable<string> Kennungen() => Zuerst.Select(s => s.Id).Concat(Anleitung.Schritte.Select(s => s.Id)).Append(Anleitungsschritt.Kontrolle);

    /// <summary>Leer, wenn es nichts zu beheben gibt oder die Anleitung noch fehlt.</summary>
    public static Anleitungsbild? Zu(Befund befund, Anleitungssatz anleitungen, Listen listen, IReadOnlyDictionary<string, Befund> alle, Behebung? behebung)
    {
        var e = befund.Ergebnis;
        if (e.Status != Status.Abweichend || anleitungen.Zu(e.Regel) is not { } anleitung) return null;
        var bild = new Anleitungsbild(anleitung, ErsteSchritte.Zu(befund, listen, alle), Platzhalter(e), new Dictionary<string, DateTime>(), behebung?.Begonnen, new(0, 0, default));
        var kennungen = bild.Kennungen().ToHashSet();
        var erledigt = behebung?.Erledigt.Where(s => kennungen.Contains(s.Key)).ToDictionary() ?? [];
        bool Einer(Phase phase) => anleitung.Schritte.Any(s => s.Phase == phase && erledigt.ContainsKey(s.Id));
        // Bei Ereignissen trifft nur eine Ursache zu. Deshalb genügt je ein Schritt.
        var stand = erledigt.Count == 0 ? Fortschrittsstand.NichtBegonnen
            : (Einer(Phase.Beheben) || bild.Zuerst.Any(s => erledigt.ContainsKey(s.Id))) && Einer(Phase.Pruefen) && !erledigt.ContainsKey(Anleitungsschritt.Kontrolle) ? Fortschrittsstand.KontrolleOffen : Fortschrittsstand.Begonnen;
        return bild with { Erledigt = erledigt, Fortschritt = new(erledigt.Count, kennungen.Count, stand) };
    }

    private static Dictionary<string, string[]> Platzhalter(Ergebnis e)
    {
        var dienst = e.Regel.Ereignis?.Ereignisse.Any(x => x.Quelle == Dienste) == true;
        string[] programme = [.. (e.Auffaellig ?? []).OrderByDescending(a => a.Anzahl).Select(a => a.Programm).Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)];
        var anzahl = (e.Vorkommen ?? []).ToLookup(v => v.System, v => v.Anzahl);
        return new()
        {
            [AnleitungLader.System] = [.. e.Einzeln.Where(x => x.Status == Status.Abweichend).Select(x => x.System).Distinct().OrderByDescending(s => anzahl[s].Sum()).ThenBy(s => s, StringComparer.Ordinal)],
            [AnleitungLader.Dienst] = dienst ? programme : [], [AnleitungLader.Programm] = dienst ? [] : programme,
        };
    }
}
