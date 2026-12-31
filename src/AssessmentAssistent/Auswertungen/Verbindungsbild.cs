using System.Text.Json.Serialization;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Auswertungen;

/// <param name="Auffaellig">Nicht erreichbar, langsam oder an einem anderen Standort, nach den Regeln der Bewertung.</param>
/// <param name="AndererStandort">Nur beim Domänencontroller: sein Standort, wenn er nicht der des Workers ist.</param>
public sealed record Verbindungszelle(string Art, string Name, [property: JsonConverter(typeof(JsonStringEnumConverter))] Zielstand Stand, decimal? Millisekunden, IReadOnlyList<int> Geschlossen, IReadOnlyList<int> Ports, string Grund, string AndererStandort, bool Auffaellig);

/// <param name="Grund">Leer, wenn gemessen. Sonst, warum nicht oder was daran fehlt.</param>
public sealed record Verbindungszeile(string System, IReadOnlyList<Verbindungszelle> Ziele, string Grund);

/// <summary>Was die Worker beim Lesen erreichten. Zeigt nur, was der Sammler gemessen hat, und bewertet nicht selbst.</summary>
public sealed record Verbindungsbild(DateTime? Von, DateTime? Bis, IReadOnlyList<Verbindungszeile> Worker)
{
    /// <param name="ergebnisse">Die gespeicherte Bewertung. Leer, solange keine da ist.</param>
    public static Verbindungsbild Berechne(IReadOnlyList<SystemDaten> systeme, IReadOnlyList<Ergebnis> ergebnisse)
    {
        SystemDaten[] worker = [.. systeme.Where(s => s.Modus == "Worker" && !Bewerter.NurEreignisse(s)).OrderBy(s => s.System, StringComparer.Ordinal)];
        DateTime[] zeiten = [.. worker.Select(s => s.Bereich(Verbindungen.Bereich) is { } v ? Ereignisse.Zeit(v, "GelesenAm") : null).OfType<DateTime>()];
        // Die Grenze steht in der Regel, nicht hier. Ohne diese Regel gilt nichts als langsam.
        decimal? grenze = ergebnisse.Select(e => e.Regel.Pruefung).FirstOrDefault(p => p?.Pfade[0] == Verbindungen.PfadDauer) is { } p && decimal.TryParse(p.Sollwerte[0], out var g) ? g : null;
        return new(zeiten.Length == 0 ? null : zeiten.Min(), zeiten.Length == 0 ? null : zeiten.Max(), [.. worker.Select(s =>
        {
            var hier = s.Bereich(Verbindungen.Bereich).Feld("Standort").Text();
            var stand = s.Bereiche.GetValueOrDefault(Verbindungen.Bereich);
            return new Verbindungszeile(s.System, [.. Verbindungen.Ziele(s).Select(z =>
            {
                var fremd = z.Standort.Length > 0 && hier.Length > 0 && !z.Standort.Equals(hier, StringComparison.OrdinalIgnoreCase) ? z.Standort : "";
                var langsam = z.Art == Verbindungen.Profil && z.Millisekunden is { } ms && grenze is { } hoechstens && Math.Floor(ms) > hoechstens;
                return new Verbindungszelle(z.Art, z.Name, z.Stand, z.Millisekunden, [.. z.Ports.Where(x => !x.Erreichbar).Select(x => x.Port)], [.. z.Ports.Select(x => x.Port)], z.Grund, fremd,
                    z.Stand == Zielstand.NichtErreichbar || fremd.Length > 0 || langsam);
            })], stand is null ? Umgebungsbild.AlterSammler : stand.Grund);
        })]);
    }
}
