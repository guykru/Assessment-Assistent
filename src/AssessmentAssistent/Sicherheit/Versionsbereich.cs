using System.Text.Json.Serialization;

namespace AssessmentAssistent.Sicherheit;

/// <param name="Von">Leer heisst von Anfang an.</param>
public sealed record Versionsbereich([property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] Produktversion? Von, Produktversion Bis, bool BisEingeschlossen)
{
    /// <summary>Leer, wenn eine Grenze keine Version ist oder der Bereich verkehrt herum steht.</summary>
    public static Versionsbereich? Lies(string? von, string? bis, bool bisEingeschlossen)
    {
        var anfang = von is null or "" or "0" or "unspecified" ? null : Produktversion.Lies(von);
        if (Produktversion.Lies(bis) is not { } ende || (anfang is null && von is not (null or "" or "0" or "unspecified"))) return null;
        return anfang?.CompareTo(ende) switch
        {
            > 0 => null,
            0 when !bisEingeschlossen => new(null, ende, false), // Google schreibt «alles vor X» mit gleichem Beginn und Ende
            _ => new(anfang, ende, bisEingeschlossen),
        };
    }

    public bool Enthaelt(Produktversion version) =>
        (Von is null || version.CompareTo(Von) >= 0) && version.CompareTo(Bis) is var bis && (bis < 0 || (bis == 0 && BisEingeschlossen));
}
