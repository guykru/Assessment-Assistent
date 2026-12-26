using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Auswertungen;

public sealed record Ballastbild(IReadOnlyList<Wert> Dienste, IReadOnlyList<Wert> Aufgaben, IReadOnlyList<Wert> Autostarts);

/// <summary>Kandidaten aus der Liste des Herstellers. Kein Urteil, ob sie gebraucht werden.</summary>
public static class Ballast
{
    public static Ballastbild Berechne(IReadOnlyList<SystemDaten> worker, Ballastliste liste)
    {
        return new(
            NachName(Alle("Dienste", d => d.Text("Start") == "Auto" || d.Text("Laeuft") == "true" ? d.Text("Name") : ""), liste.Dienste),
            NachName(worker.SelectMany(w => w.Bereich("ballast").Feld("Aufgaben").Texte().Select(a => (a, w.System))), liste.Aufgaben),
            NachName(Alle("Autostarts", a => a.Text("Name") is { Length: > 0 } name ? a.Text("Datei") is { Length: > 0 } datei ? $"{name} ({datei})" : name : ""), null));

        IEnumerable<(string, string)> Alle(string feld, Func<System.Text.Json.JsonElement, string> name) =>
            worker.SelectMany(w => w.Bereich("ballast").Feld(feld).Liste().Select(e => (name(e), w.System)));
    }

    private static IReadOnlyList<Wert> NachName(IEnumerable<(string Name, string Worker)> funde, IReadOnlyList<string>? kandidaten) =>
        [.. funde.Where(f => f.Name.Length > 0 && (kandidaten?.Contains(f.Name, StringComparer.OrdinalIgnoreCase) ?? true)).Gruppiert().OrderBy(w => w.Text, StringComparer.OrdinalIgnoreCase)];
}
