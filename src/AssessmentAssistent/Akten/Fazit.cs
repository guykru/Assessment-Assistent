using AssessmentAssistent.Berichte;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Akten;

/// <summary>Die Antwort auf «Wie steht es?» aus festen Sätzen. Rechnet nur mit der Bewertung, ohne KI.</summary>
/// <param name="Fehlt">Welche Bereiche noch nicht gelesen sind. Leer, wenn nichts fehlt.</param>
/// <param name="Dringend">Es gibt offene Befunde mit der Schwere «hoch».</param>
public sealed record Fazit(string Satz, string Fehlt, bool Dringend)
{
    /// <summary>Ab so vielen Befunden derselben Aufgabe lohnt sich der zweite Satz.</summary>
    private const int GenugFuerAufgabe = 2;

    public static Fazit Aus(IReadOnlyList<Befund> befunde, IReadOnlyList<Aufgabe> aufgaben, IReadOnlyList<Bereichszeile> bereiche)
    {
        // Bereiche ohne bewertete Regel stammen aus Bewertungen von früher. Dort fehlt nichts, was hier zählt.
        string[] fehlen = [.. bereiche.Where(b => b.Zahlen is not null && b.Lage == Bereichslage.NichtGelesen).Select(b => Berichtssammler.Name(b.Bereich))];
        var ohne = bereiche.Where(b => b.Lage == Bereichslage.NichtInstalliert).Select(b => b.Bereich).ToHashSet();
        var offen = befunde.Count(b => b.Offen);
        var dringend = aufgaben.Sum(a => a.Dringend);
        var luecke = fehlen.Length > 0 || befunde.Any(b => b.Ergebnis.Status == Status.NichtPruefbar && !ohne.Contains(b.Ergebnis.Regel.Bereich));

        var satz = dringend > 0 ? (dringend == 1 ? "1 dringender Befund." : $"{dringend} dringende Befunde.") + Hauptaufgabe(aufgaben, dringend)
            : offen > 0 ? $"Nichts Dringendes. {(offen == 1 ? "1 Befund bleibt" : $"{offen} Befunde bleiben")} zu prüfen."
            : !befunde.Any(b => b.Ergebnis.Status is Status.Erfuellt or Status.Abweichend) ? "Es liess sich nichts prüfen."
            : luecke ? "Bisher keine offenen Abweichungen, aber nicht alles liess sich prüfen." : "Keine offenen Abweichungen.";
        return new(satz, fehlen.Length == 0 ? "" : $"{Aufzaehlung(fehlen)} {(fehlen.Length == 1 && fehlen[0] is not ("Programme" or "Versionen" or "Ereignisse" or "Verbindungen") ? "ist" : "sind")} noch nicht gelesen.", dringend > 0);
    }

    private static string Hauptaufgabe(IReadOnlyList<Aufgabe> aufgaben, int dringend)
    {
        var groesste = aufgaben.MaxBy(a => a.Dringend)!;
        if (groesste.Dringend < GenugFuerAufgabe) return "";
        var wer = groesste.Dringend == dringend ? "Alle" : $"{groesste.Dringend} davon";
        return groesste.Wendung is { } wendung ? $" {wer} behebt {wendung}." : $" {wer} gehören zur Aufgabe «{groesste.Titel}».";
    }

    internal static string Aufzaehlung(IReadOnlyList<string> namen) => namen.Count < 2 ? string.Concat(namen) : $"{string.Join(", ", namen.SkipLast(1))} und {namen[^1]}";
}
