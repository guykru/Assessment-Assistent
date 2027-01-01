using System.Text;
using System.Text.Json.Serialization;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Api;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Anleitungen;

/// <summary>Ein Schritt zu einer Ursache, die die App schon kennt. Er steht vor den allgemeinen Prüfungen.</summary>
/// <param name="Id">Aus Art, Code der Liste und Nummer, nie aus Namen im ZIP: Daran hängt das Häkchen.</param>
/// <param name="RegelId">Der andere Befund, den der Text nennt. Leer, wenn es dort nichts zu tun gibt.</param>
/// <param name="Gruppe">Überschrift, wenn mehrere Ursachen bekannt sind.</param>
public sealed record ErsterSchritt(string Id, string Text, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RegelId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Gruppe = null);

/// <summary>Was die Auswertung eines Ereignisses schon weiss. Reine Logik, die Reihenfolge ist ein Erfahrungswert fleXunite.</summary>
public static class ErsteSchritte
{
    private const string Outlook = "OUTLOOK.EXE";

    /// <param name="alle">Alle Befunde nach Regel, für Verweise auf den Auslöser.</param>
    public static IReadOnlyList<ErsterSchritt> Zu(Befund befund, Listen listen, IReadOnlyDictionary<string, Befund> alle)
    {
        var e = befund.Ergebnis;
        if (e.Status != Status.Abweichend || e.Regel.Ereignis is null || e.Vorkommen is not { Count: > 0 } vorkommen) return [];
        Codeeintrag? Code(string art, string code) => listen.Code(art, code) is { } c ? e.Regel.NurServer ? c.FuerServer() : c : null;
        var system = e.Regel.NurServer ? "Server" : "Worker";

        if (e.Zusammenhang?.Funde is { Count: > 0 } funde) return Funde(funde, e.Regel.NurServer, system, c => Code(Codeeintrag.Defender, c));
        var art = BefundApi.Codeart(e.Regel);
        if (art == Codeeintrag.Neustart && e.Zusammenhang?.Vorfaelle is { Count: > 0 } vorfaelle) return Neustarts(vorfaelle, c => Code(Codeeintrag.Neustart, c));

        var schritte = new List<ErsterSchritt>();
        if (e.Eingrenzung is { } bild && e.Auffaellig?.Any(a => Gleich(a.Programm, Outlook)) == true) schritte.AddRange(Eingegrenzt(bild));
        else schritte.AddRange([.. Ausloeser(befund, alle), .. Richtlinien(e.Zusammenhang?.Richtlinien, system)]);
        // Bei Abstürzen und Bluescreens erklärt der Code nur, was geschah
        if (art is not (null or Codeeintrag.Absturz or Codeeintrag.Bluescreen)) schritte.AddRange(Codes(vorkommen, e.Auffaellig ?? [], c => Code(art, c)));
        return schritte;
    }

    private static IEnumerable<ErsterSchritt> Eingegrenzt(Eingrenzungsbild b)
    {
        // Je nach Verdacht bedeutet der gleiche Platz etwas anderes
        var fall = b.Verdaechtige.Count > 0 ? "addin" : b.VergleichAddin.Length > 0 ? "unterschied" : "offen";
        return b.Schritte.Select((s, i) => new ErsterSchritt($"zuerst-outlook-{fall}-{i + 1}", s));
    }

    /// <summary>Zuerst den Auslöser beheben. Ist es dieselbe Ursache, verschwinden beide Befunde.</summary>
    private static ErsterSchritt[] Ausloeser(Befund befund, IReadOnlyDictionary<string, Befund> alle)
    {
        if (befund.Ergebnis.Zusammenhang?.Ausloeser.FirstOrDefault(a => a.Ablauf.Count > 0) is not { } a) return [];
        var ziel = alle.GetValueOrDefault(a.RegelId) is { Ergebnis.Status: Status.Abweichend or Status.NichtPruefbar } ? a.RegelId : null;
        var vor = $"zuerst-ausloeser-{Form(a.RegelId)}-";
        return [new(vor + "1", $"Zuerst den Befund «{a.Titel}» beheben.", ziel), new(vor + "2", "Danach neu lesen. Verschwinden beide Befunde, war es dieselbe Ursache."), new(vor + "3", $"Bleibt dieser Befund: {befund.Massnahme}")];
    }

    private static ErsterSchritt[] Richtlinien(Richtlinienbezug? b, string system)
    {
        if (b is null) return [];
        var (mehrere, dienste) = (b.Programme.Count > 1, Aufzaehlung([.. b.Programme.Select(p => $"«{p}»")]));
        return
        [
            new("zuerst-richtlinien-1", $"Auf {b.Systeme[0].System} als Administrator «gpresult /h $env:TEMP\\richtlinien.html /f» ausführen und im Bericht nachsehen, welche Richtlinie {(mehrere ? "die Dienste" : "den Dienst")} {dienste} einstellt. Den Bericht danach löschen."),
            new("zuerst-richtlinien-2", $"Diese Einstellung auf einem {system} ausnehmen und einen halben Tag warten."),
            new("zuerst-richtlinien-3", $"{(mehrere ? "Bleiben die Dienste" : "Bleibt der Dienst")} dort aktiv, die Richtlinie berichtigen. Sonst liegt es nicht an ihr."),
        ];
    }

    private static ErsterSchritt[] Codes(IReadOnlyList<Vorkommen> vorkommen, IReadOnlyList<Auffaelligkeit> auffaellig, Func<string, Codeeintrag?> code)
    {
        // Nur was auffällt, hat in der Auswertung eine Ursache
        var bekannt = vorkommen.Where(v => v.Code.Length > 0 && auffaellig.Any(a => Gleich(a.Programm, v.Programm) && Gleich(a.Modul, v.Modul))).Select(v => code(v.Code)).OfType<Codeeintrag>()
            .DistinctBy(c => c.Code).Where(c => c.Schritte.Count > 0).ToArray();
        return [.. bekannt.SelectMany(c => c.Schritte.Select((s, i) => new ErsterSchritt($"zuerst-{c.Art}-{Form(c.Code)}-{i + 1}", s, Gruppe: bekannt.Length > 1 ? $"Fehler {c.Code}: {c.Titel}" : null)))];
    }

    private static ErsterSchritt[] Neustarts(IReadOnlyList<Vorfall> vorfaelle, Func<string, Codeeintrag?> code)
    {
        var arten = vorfaelle.GroupBy(v => v.Grund.Length > 0 ? v.Grund : "keine Angabe").Select(g => (Art: g.Key, Eintrag: code(g.Key), Systeme: g.Select(v => v.System).Distinct().ToArray())).ToArray();
        return [.. arten.Where(a => a.Eintrag is not null).SelectMany(a => a.Eintrag!.Schritte.Select((s, i) =>
            new ErsterSchritt($"zuerst-neustart-{Form(a.Eintrag.Code)}-{i + 1}", s, Gruppe: arten.Length > 1 ? $"{a.Art} ({Aufzaehlung(a.Systeme)})" : null)))];
    }

    private static ErsterSchritt[] Funde(IReadOnlyList<Fund> funde, bool server, string system, Func<string, Codeeintrag?> code)
    {
        Fund[] offen = [.. funde.Where(f => !f.Bereinigt)];
        Codeeintrag[] codes = [.. offen.Select(f => code(f.Code)).OfType<Codeeintrag>().DistinctBy(c => c.Code)];
        IEnumerable<ErsterSchritt> zuerst = codes.Length > 0 ? codes.SelectMany(c => c.Schritte.Select((s, i) => new ErsterSchritt($"zuerst-fund-{Form(c.Code)}-{i + 1}", s)))
            : offen.Length > 0 ? [new("zuerst-fund-scan", $"{Aufzaehlung([.. offen.SelectMany(f => f.Worker).Distinct()])} {(server ? "in einem Wartungsfenster" : "in den Wartungsmodus nehmen und")} vollständig scannen: Start-MpScan -ScanType FullScan.")] : [];
        return
        [
            .. zuerst, new("zuerst-fund-pruefen", $"Auf dem {system} prüfen: Get-MpThreatDetection zeigt Datei und Ergebnis."),
            new("zuerst-fund-herkunft", $"Klären, wie die Datei auf den {system} kam.{(server ? " Liegt sie in einer Freigabe, auch die Geräte prüfen, die darauf zugreifen." : " Liegt sie im Image oder im Profil, dort entfernen.")}"),
        ];
    }

    private static bool Gleich(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Höchstens fünf Einträge, wie in den Auswertungen.</summary>
    private static string Aufzaehlung(IReadOnlyList<string> namen) => Fazit.Aufzaehlung(namen.Count > 5 ? [.. namen.Take(4), $"{namen.Count - 4} weitere"] : namen);

    private static string Form(string code)
    {
        var b = new StringBuilder();
        foreach (var z in code.ToLowerInvariant()) b.Append(char.IsAsciiLetterOrDigit(z) ? z : '-');
        return b.ToString();
    }
}
