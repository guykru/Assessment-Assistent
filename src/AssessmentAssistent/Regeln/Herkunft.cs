using System.Text.Json;

namespace AssessmentAssistent.Regeln;

/// <summary>Unter welchen Namen eine Einstellung in der Registry steht, wenn eine Richtlinie sie setzt.</summary>
/// <param name="Richtlinie">Unter «Policies\Microsoft\Windows Defender».</param>
/// <param name="Mdm">Unter «Policy Manager». Leer: Der Name ist nicht bekannt.</param>
public sealed record Richtliniennamen(IReadOnlyList<string> Richtlinie, IReadOnlyList<string> Mdm);

public enum Herkunftsart
{
    /// <summary>Gruppenrichtlinie, Configuration Manager oder Defender for Endpoint.</summary>
    Richtlinie,
    Mdm,
    /// <summary>Weder Richtlinie noch Intune: lokal eingestellt oder Standard von Windows.</summary>
    Lokal,
    /// <summary>Nirgends gesetzt, es gilt der Standard des Herstellers.</summary>
    Standard,
    Offen,
    NichtGelesen,
}

/// <param name="Eintraege">Nur bei Ausschlüssen: welche.</param>
public sealed record Herkunftsort(Herkunftsart Art, IReadOnlyList<string> Systeme, IReadOnlyList<string> Eintraege);

/// <param name="Gruppenrichtlinien">Namen der gelesenen Gruppenrichtlinien, die dieselbe Einstellung setzen. Ob sie auf den Systemen wirken, ist nicht bekannt.</param>
/// <param name="RichtlinienGelesen">Nein: Im ZIP des Verwaltungsservers fehlen die Gruppenrichtlinien.</param>
/// <param name="BleibtStehen">Laut Microsoft bleibt der Wert stehen, wenn die Richtlinie entfernt wird.</param>
public sealed record Herkunftsbild(IReadOnlyList<Herkunftsort> Orte, IReadOnlyList<string> Gruppenrichtlinien, bool RichtlinienGelesen, bool BleibtStehen);

/// <summary>Woher der Wert der abweichenden Systeme kommt. Reine Logik, im Zweifel «offen»: Sonst ändert jemand die falsche Richtlinie.</summary>
public static class Herkunft
{
    private const string OrtDefender = @"SOFTWARE\Policies\Microsoft\Windows Defender\", OrtOffice = @"HKLM\SOFTWARE\Policies\FSLogix\";

    public static Herkunftsbild? Rechne(Regel regel, IReadOnlyList<Einzelergebnis> einzeln, IReadOnlyList<SystemDaten> systeme)
    {
        if (regel.Pruefung is not { } pruefung || (regel.Bereich == "defender" ? regel.Herkunft is null : regel.Bereich != "fslogix" || !pruefung.Pfade.All(RegistryPfad))) return null;
        var abweichend = einzeln.Where(e => e.Status == Status.Abweichend).ToArray();
        if (abweichend.Length == 0) return null;

        // Ein Name kann in zwei Rollen vorkommen, zum Beispiel ein Worker und derselbe Rechner als Verwaltungsserver
        SystemDaten Daten(Einzelergebnis e) => systeme.First(s => s.System == e.System && s.Daten.ContainsKey(regel.Bereich));
        var orte = abweichend.SelectMany(e => (regel.Bereich == "defender" ? Defender(regel, pruefung, Daten(e)) : Fslogix(pruefung, e, Daten(e))).Select(o => (e.System, o.Art, o.Eintrag)))
            .GroupBy(o => o.Art).OrderBy(g => g.Key)
            .Select(g => new Herkunftsort(g.Key, [.. g.Select(o => o.System).Distinct()], [.. g.Select(o => o.Eintrag).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)])).ToArray();

        var gelesen = systeme.Where(s => s.Daten.ContainsKey("gpo")).Select(s => s.Daten["gpo"]).ToArray();
        string[] gesucht = regel.Bereich == "defender" ? [.. regel.Herkunft!.Richtlinie.Select(n => OrtDefender + n)] : [.. pruefung.Pfade.Select(p => p.Split('/')).Select(t => $@"{t[1]}\{t[^1]}"["HKLM\\".Length..])];
        string[] namen = [.. gelesen.SelectMany(g => Liste(g, "Richtlinien")).Where(r => Texte(r, "Werte").Any(w => gesucht.Contains(w, StringComparer.OrdinalIgnoreCase)))
            .Select(r => r.TryGetProperty("Name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()! : "").Where(n => n.Length > 0).Distinct().Order(StringComparer.Ordinal)];
        return new(orte, namen, gelesen.Length > 0, orte.Any(o => o.Art == Herkunftsart.Offen) && regel.Bereich == "fslogix");
    }

    /// <summary>Bereich, Schlüssel unter HKLM und Name. Eigene Regeln können auch anderes prüfen, dazu gibt es keine Aussage.</summary>
    private static bool RegistryPfad(string pfad) => pfad.Split('/') is [_, var schluessel, _] && schluessel.StartsWith(@"HKLM\", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<(Herkunftsart Art, string Eintrag)> Defender(Regel regel, Bedingung pruefung, SystemDaten daten)
    {
        var defender = daten.Daten["defender"];
        if (!defender.TryGetProperty("Herkunft", out var h) || h.ValueKind != JsonValueKind.Object) return [(Herkunftsart.NichtGelesen, "")];
        var namen = regel.Herkunft!;
        if (pruefung.Pfade[0].Split('/') is [_, "Einstellungen", var liste] && liste.StartsWith("Exclusion", StringComparison.Ordinal))
        {
            var (richtlinie, mdm) = (Texte(h, "AusschluesseRichtlinie").ToHashSet(StringComparer.OrdinalIgnoreCase), Texte(h, "AusschluesseMdm").ToHashSet(StringComparer.OrdinalIgnoreCase));
            var treffer = (defender.TryGetProperty("Einstellungen", out var e) ? Texte(e, liste) : []).Where(t => pruefung.Sollwerte.Contains(t, StringComparer.OrdinalIgnoreCase));
            return treffer.SelectMany(t => Arten(richtlinie.Contains(t), mdm.Contains(t), mdmBekannt: true).Select(a => (a, t)));
        }
        return Arten(Texte(h, "Richtlinie").Any(n => namen.Richtlinie.Contains(n, StringComparer.OrdinalIgnoreCase)), Texte(h, "Mdm").Any(n => namen.Mdm.Contains(n, StringComparer.OrdinalIgnoreCase)), namen.Mdm.Count > 0)
            .Select(a => (a, ""));
    }

    private static IEnumerable<Herkunftsart> Arten(bool richtlinie, bool mdm, bool mdmBekannt)
    {
        if (richtlinie) yield return Herkunftsart.Richtlinie;
        if (mdm) yield return Herkunftsart.Mdm;
        if (!richtlinie && !mdm) yield return mdmBekannt ? Herkunftsart.Lokal : Herkunftsart.Offen;
    }

    /// <summary>Gruppenrichtlinie, Image und Handarbeit schreiben an denselben Ort. Nur beim Office-Container ist es der Ort für Richtlinien.</summary>
    private static IEnumerable<(Herkunftsart Art, string Eintrag)> Fslogix(Bedingung pruefung, Einzelergebnis e, SystemDaten daten)
    {
        var pfad = pruefung.Pfade.FirstOrDefault(p => p.Split('/') is [_, var schluessel, var name] && daten.Daten["fslogix"].EnumerateObject().Any(k => k.Name.Equals(schluessel, StringComparison.OrdinalIgnoreCase)
            && k.Value.ValueKind == JsonValueKind.Object && k.Value.EnumerateObject().Any(w => w.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && w.Value.ValueKind != JsonValueKind.Null)));
        return [(pfad is null ? Herkunftsart.Standard : pfad.Contains(OrtOffice, StringComparison.OrdinalIgnoreCase) ? Herkunftsart.Richtlinie : Herkunftsart.Offen, "")];
    }

    private static IEnumerable<JsonElement> Liste(JsonElement e, string feld) => e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(feld, out var l) || l.ValueKind == JsonValueKind.Null ? []
        : l.ValueKind == JsonValueKind.Array ? l.EnumerateArray() : [l]; // PowerShell 5.1 schreibt eine Liste mit einem Eintrag teils als Einzelwert

    private static IEnumerable<string> Texte(JsonElement e, string feld) => Liste(e, feld).Where(t => t.ValueKind == JsonValueKind.String).Select(t => t.GetString()!);
}
