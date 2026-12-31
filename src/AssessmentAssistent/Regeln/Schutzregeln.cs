using System.Text.Json;
using System.Text.Json.Nodes;

namespace AssessmentAssistent.Regeln;

/// <summary>
/// Defender liefert die Regeln zur Verringerung der Angriffsfläche als zwei Listen, Kennungen und Stufen. Erst zusammen sagen sie,
/// ob eine Regel schützt oder nur protokolliert. Das Ergebnis steht als Bereich «asr» neben den gelesenen Daten: Kennung und Stufe in Worten.
/// </summary>
public static class Schutzregeln
{
    public const string Bereich = "asr";
    private const string Defender = "defender", Kennungen = "AttackSurfaceReductionRules_Ids", Stufen = "AttackSurfaceReductionRules_Actions";

    // https://learn.microsoft.com/en-us/defender-endpoint/enable-attack-surface-reduction
    private static readonly Dictionary<string, string> Worte = new() { ["0"] = "Aus", ["1"] = "Blockiert", ["2"] = "Protokolliert", ["5"] = "Nicht eingerichtet", ["6"] = "Warnt" };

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
        if (stand.NichtLesbar.Any(n => n.Equals("Einstellungen", StringComparison.OrdinalIgnoreCase) || n.Contains("AttackSurfaceReductionRules", StringComparison.OrdinalIgnoreCase)))
            return (Fehlt(Pruefer.NichtLesbar(stand, ["Einstellungen", Kennungen])), []);

        string[] ids = Texte(s.Daten[Defender], Kennungen), stufen = Texte(s.Daten[Defender], Stufen);
        if (ids.Length != stufen.Length) return (Fehlt("Schutzregeln und Stufen passen nicht zusammen"), []);
        var ergebnis = new JsonObject();
        foreach (var gruppe in ids.Zip(stufen).GroupBy(p => p.First.ToLowerInvariant()))
            ergebnis[gruppe.Key] = gruppe.Select(p => p.Second).Distinct().ToArray() is [var stufe] && Worte.TryGetValue(stufe, out var wort) ? wort
                : new JsonObject { ["Offen"] = "Stufe der Schutzregel ist nicht eindeutig" };
        // Nennt der Sammler, was fehlt, und gehört es nicht hierher, ist die Liste vollständig. Sonst bleibt «teilweise»: Fehlt dann eine Regel, ist das keine Aussage.
        var vollstaendig = stand.NichtLesbar.Count > 0 && s.Daten[Defender] is { ValueKind: JsonValueKind.Object } d && d.TryGetProperty("Einstellungen", out _);
        return (vollstaendig ? new(Bereichsstand.Gelesen, "", []) : stand with { NichtLesbar = [] }, ergebnis);
    }

    private static Bereichsstand Fehlt(string grund) => new(Bereichsstand.NichtGelesen, grund, []);

    /// <summary>PowerShell 5.1 schreibt eine Liste mit einem Eintrag teils als Einzelwert.</summary>
    private static string[] Texte(JsonElement defender, string feld) =>
        defender.ValueKind != JsonValueKind.Object || !defender.TryGetProperty("Einstellungen", out var e) || e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(feld, out var w) || w.ValueKind == JsonValueKind.Null
            ? [] : [.. (w.ValueKind == JsonValueKind.Array ? w.EnumerateArray() : Enumerable.Repeat(w, 1)).Select(x => x.ToString().Trim())];
}
