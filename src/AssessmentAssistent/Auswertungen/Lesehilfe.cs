using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Auswertungen;

/// <summary>Liest Felder aus den Daten des Sammlers. Fehlt etwas oder hat es eine andere Form, ist das Ergebnis leer.</summary>
internal static class Lesehilfe
{
    public static JsonElement? Feld(this JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var w) && w.ValueKind != JsonValueKind.Null ? w : null;

    public static JsonElement? Feld(this JsonElement? e, string name) => e?.Feld(name);

    public static string Text(this JsonElement? e) => e switch
    {
        null => "",
        { ValueKind: JsonValueKind.String } w => w.GetString()!,
        { ValueKind: JsonValueKind.Object or JsonValueKind.Array } => "",
        { } w => w.GetRawText(),
    };

    public static string Text(this JsonElement e, string name) => e.Feld(name).Text();

    // PowerShell 5.1 schreibt eine Liste mit einem Eintrag teils als Einzelwert.
    public static IEnumerable<JsonElement> Liste(this JsonElement? e) =>
        e is null ? [] : e.Value.ValueKind == JsonValueKind.Array ? e.Value.EnumerateArray() : [e.Value];

    public static IEnumerable<string> Texte(this JsonElement? e) => e.Liste().Select(x => ((JsonElement?)x).Text()).Where(t => t.Length > 0);

    public static IEnumerable<JsonProperty> Felder(this JsonElement? e) => e is { ValueKind: JsonValueKind.Object } o ? o.EnumerateObject() : [];

    /// <summary>Leer, wenn der Bereich fehlt oder nicht gelesen wurde.</summary>
    public static JsonElement? Bereich(this SystemDaten s, string name) =>
        s.Bereiche.TryGetValue(name, out var b) && b.Status != Bereichsstand.NichtGelesen && s.Daten.TryGetValue(name, out var d) ? d : null;

    public static bool Verborgen(this SystemDaten s, string bereich, string feld) =>
        s.Bereiche.TryGetValue(bereich, out var b) && b.NichtLesbar.Any(n => feld.Equals(n, StringComparison.OrdinalIgnoreCase) || feld.StartsWith(n + "/", StringComparison.OrdinalIgnoreCase) || feld.StartsWith(n + "\\", StringComparison.OrdinalIgnoreCase));

    /// <summary>Dritte Stelle des Builds: «20348» aus «10.0.20348.2849».</summary>
    public static string Build(this SystemDaten s) => s.Bereich("version").Feld("Windows").Feld("Build").Text().Split('.') is { Length: >= 3 } t ? t[2] : "";

    /// <summary>Gleiche Texte zusammengefasst, je mit den Workern. Der häufigste zuerst.</summary>
    public static IReadOnlyList<Wert> Gruppiert(this IEnumerable<(string Text, string Worker)> werte) =>
        [.. werte.GroupBy(w => w.Text, StringComparer.OrdinalIgnoreCase)
            .Select(g => new Wert(g.First().Text, [.. g.Select(w => w.Worker).Distinct().Order(StringComparer.Ordinal)]))
            .OrderByDescending(w => w.Worker.Count).ThenBy(w => w.Text, StringComparer.OrdinalIgnoreCase)];
}
