using System.Text.Json;
using System.Text.Json.Nodes;

namespace AssessmentAssistent.Regeln;

/// <summary>
/// Defender kennt je Gefahrenstufe eine Reaktion auf Funde. Das Ergebnis steht als Bereich «gefahren» neben den gelesenen Daten:
/// «Ungeschuetzt» nennt die Stufen, bei denen Defender nichts bereinigt. Ohne solche fehlt der Wert.
/// </summary>
public static class Gefahrenstufen
{
    public const string Bereich = "gefahren";
    private const string Defender = "defender", Einstellungen = "Einstellungen", Endung = "ThreatDefaultAction";
    private static readonly (string Feld, string Name)[] Stufen = [("Low", "Niedrig"), ("Moderate", "Mittel"), ("High", "Hoch"), ("Severe", "Schwerwiegend")];

    // https://learn.microsoft.com/en-us/powershell/module/defender/set-mppreference: Diese drei bereinigen den Fund nicht
    private static readonly Dictionary<string, string> OhneBereinigung = new(StringComparer.OrdinalIgnoreCase)
    {
        ["6"] = "zulassen", ["Allow"] = "zulassen", ["9"] = "keine Aktion", ["NoAction"] = "keine Aktion", ["11"] = "nur melden", ["None"] = "nur melden",
    };

    public static SystemDaten Ergaenze(SystemDaten s)
    {
        var (stand, daten) = Lies(s);
        return s with
        {
            Bereiche = new Dictionary<string, Bereichsstand>(s.Bereiche) { [Bereich] = stand },
            Daten = new Dictionary<string, JsonElement>(s.Daten) { [Bereich] = JsonSerializer.SerializeToElement(daten) },
        };
    }

    private static (Bereichsstand, JsonObject) Lies(SystemDaten s)
    {
        if (Pruefer.BereichFehlt(Defender, s) is { } fehlt) return (Fehlt(fehlt), []);
        var stand = s.Bereiche[Defender];
        if (stand.NichtLesbar.Any(n => n.Equals(Einstellungen, StringComparison.OrdinalIgnoreCase) || n.EndsWith(Endung, StringComparison.OrdinalIgnoreCase)))
            return (Fehlt(Pruefer.NichtLesbar(stand, [Einstellungen, "Severe" + Endung])), []);
        if (s.Daten[Defender] is not { ValueKind: JsonValueKind.Object } d || !d.TryGetProperty(Einstellungen, out var e) || e.ValueKind != JsonValueKind.Object
            || !Stufen.Any(x => e.TryGetProperty(x.Feld + Endung, out _)))
            return (new(Bereichsstand.Gelesen, "", []), new JsonObject { ["Ungeschuetzt"] = new JsonObject { ["Offen"] = "Reaktion auf Funde wurde nicht gelesen" } });
        string[] offen = [.. Stufen.Where(x => e.TryGetProperty(x.Feld + Endung, out _)).Select(x => (x.Name, Wert: e.GetProperty(x.Feld + Endung).ToString().Trim()))
            .Where(x => OhneBereinigung.ContainsKey(x.Wert)).Select(x => $"{x.Name}: {OhneBereinigung[x.Wert]}")];
        return (new(Bereichsstand.Gelesen, "", []), offen.Length == 0 ? [] : new JsonObject { ["Ungeschuetzt"] = new JsonArray([.. offen.Select(o => (JsonNode)o)]) });
    }

    private static Bereichsstand Fehlt(string grund) => new(Bereichsstand.NichtGelesen, grund, []);
}
