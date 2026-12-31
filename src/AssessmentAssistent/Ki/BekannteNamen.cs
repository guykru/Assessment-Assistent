using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Sicherheit;

namespace AssessmentAssistent.Ki;

/// <summary>Die mitgelieferte Liste, wie <see cref="BekannteNamen"/> sie liest.</summary>
public sealed record Namensliste(IReadOnlyDictionary<string, string> Namen);

/// <summary>Namen, die von Herstellern stammen und deshalb keinen Kunden verraten. Der Schlüssel gilt ohne Gross- und Kleinschreibung, der Wert ist die Schreibweise der Liste.</summary>
public static class BekannteNamen
{
    private const string Datei = "bekannte-namen.yaml", Richtlinie = "Group Policy ";

    /// <param name="ausRegeln">Quellen aus den mitgelieferten Regeln, nie aus einer Akte: Die kann von anderen stammen.</param>
    public static IReadOnlyDictionary<string, string> Lade(string listenordner, IReadOnlySet<string> ausRegeln)
    {
        var ausListe = Listen.Lies(listenordner, Datei, w => Listen.Eintraege(Listen.Felder(w, "gruppen"), "gruppen").SelectMany(e =>
        {
            var f = Listen.Felder(e, "gruppe", "quelle", "stand_der_quelle", "namen");
            Listen.Pflicht(f, "gruppe");
            Listen.LiesQuelle(f);
            Listen.Datum(f);
            return Listen.Texte(f, "namen");
        }).ToArray());
        var alle = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // Der Sammler nennt bei Einstellungen aus Gruppenrichtlinien den Bereich ohne «Group Policy»
        foreach (var name in ausListe.Concat(Produkte.Laden(listenordner).Select(p => p.Name)).Concat(ausRegeln)
            .Concat(ausRegeln.Where(q => q.StartsWith(Richtlinie, StringComparison.OrdinalIgnoreCase)).Select(q => q[Richtlinie.Length..])))
            alle.TryAdd(name, name);
        return alle;
    }
}
