using System.Globalization;
using AssessmentAssistent.Berichte;

namespace AssessmentAssistent.Regeln;

/// <summary>Wie Oberfläche und Berichte Einstellung und Werte nennen. Reist mit der Regel in der Bewertung mit, damit die Worte zum damaligen Soll passen.</summary>
/// <param name="Werte">Wort je gelesenem Wert, zum Beispiel «0» zu «aus».</param>
/// <param name="Einheit">Einzahl und Mehrzahl, zum Beispiel «Tag» und «Tage».</param>
/// <param name="Soll">Ersetzt die übersetzten Sollwerte, wo mehrere dasselbe bedeuten.</param>
public sealed record Anzeige(string Name, IReadOnlyDictionary<string, string>? Werte = null, IReadOnlyList<string>? Einheit = null, string? Soll = null);

/// <summary>Übersetzt Werte in Worte. Was keine Übersetzung hat, bleibt, wie der Sammler es gelesen hat.</summary>
public static class Worte
{
    private const string NichtGesetzt = "nicht gesetzt, Standard ";

    /// <param name="aktuell">Dieselbe Regel im heutigen Regelsatz. Bewertungen von früher kennen den Namen noch nicht.</param>
    public static string? Name(Regel gespeichert, Regel? aktuell) =>
        gespeichert.Pruefung is null ? null : (gespeichert.Anzeige ?? aktuell?.Anzeige)?.Name ?? gespeichert.Pruefung.Pfade[0].Split('/').Last(t => t != "Wert");

    public static string Gelesen(Regel regel, string roh) =>
        roh.StartsWith(NichtGesetzt, StringComparison.Ordinal) ? NichtGesetzt + Wert(regel.Anzeige, roh[NichtGesetzt.Length..]) : Wert(regel.Anzeige, roh);

    /// <summary>Das Gelesene über alle Systeme, zum Beispiel «aus (3 Systeme), ein (1 System)».</summary>
    public static string Gelesen(Ergebnis e) => e.Regel.Anzeige is null || e.Einzeln.Count == 0 ? e.Gelesen
        : Bewerter.Werte([.. e.Einzeln.Select(x => x with { Gelesen = Gelesen(e.Regel, x.Gelesen) })]);

    public static string Soll(Regel regel) => regel.Anzeige?.Soll
        ?? Vorgabetext.Aus(regel.Pruefung! with { Sollwerte = [.. regel.Pruefung.Sollwerte.Select(s => Wert(regel.Anzeige, s))] });

    private static string Wert(Anzeige? a, string roh)
    {
        if (a?.Werte?.FirstOrDefault(w => w.Key.Equals(roh, StringComparison.OrdinalIgnoreCase)).Value is { } wort) return wort;
        return a?.Einheit is [var eins, var viele] && decimal.TryParse(roh, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var zahl) ? $"{roh.Replace('.', ',')} {(zahl == 1 ? eins : viele)}" : roh;
    }
}
