using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Auswertungen;

public sealed record Wert(string Text, IReadOnlyList<string> Worker);

/// <param name="Meiste">Leer bei Gleichstand. Dann stehen alle Werte in Andere.</param>
public sealed record Unterschied(string Merkmal, Wert? Meiste, IReadOnlyList<Wert> Andere);

public sealed record Vergleichsbild(int Worker, int Gleich, IReadOnlyList<Unterschied> Unterschiede, IReadOnlyList<string> NichtVerglichen);

/// <summary>Vergleicht Worker untereinander, die gleich eingerichtet sein sollten. Kein Urteil, welcher Wert richtig ist.</summary>
public static class Unterschiede
{
    private static readonly (string Name, string Titel)[] Bereiche = [("version", "Versionen"), ("fslogix", "FSLogix"), ("defender", "Defender"), (Zustand.Bereich, Arbeitsspeicher)];

    private const string Arbeitsspeicher = "Arbeitsspeicher";

    /// <param name="Feld">Ort in den Daten, um Lücken zu erkennen.</param>
    private sealed record Angabe(string Merkmal, string Feld, string Text);

    public static Vergleichsbild Berechne(IReadOnlyList<SystemDaten> worker)
    {
        SystemDaten[] alle = [.. worker.Where(w => Bereiche.Any(b => w.Bereiche.ContainsKey(b.Name))).OrderBy(w => w.System, StringComparer.Ordinal)];
        if (alle.Length < 2) return new(alle.Length, 0, [], []);

        var (gleich, anders, luecken) = (0, new List<Unterschied>(), new List<string>());
        foreach (var (name, titel) in Bereiche)
        {
            if (!alle.Any(w => w.Bereiche.ContainsKey(name))) continue;
            luecken.AddRange(alle.Where(w => !w.Bereiche.TryGetValue(name, out var b) || (name == Zustand.Bereich ? Zustand.ArbeitsspeicherGB(w) is null : b.Status != Bereichsstand.Gelesen))
                .GroupBy(w => w.Bereiche.GetValueOrDefault(name)?.Grund is { Length: > 0 } g ? g : "nicht gelesen")
                .Select(g => $"{titel}, {g.Key}{(g.Count() == alle.Length ? "" : ": " + string.Join(", ", g.Select(w => w.System)))}"));
            Vergleiche([.. alle.Where(w => w.Bereich(name) is not null)], name, w => Angaben(w, name), Fehlt(name));
        }
        // Updates gelten nur für einen Build. Zwischen verschiedenen wäre jedes ein Unterschied.
        foreach (var g in alle.Where(w => w.Bereich("version").Feld("Updates") is not null && w.Build().Length > 0).GroupBy(w => w.Build()).OrderBy(g => g.Key, StringComparer.Ordinal))
            Vergleiche([.. g], "version", w => w.Bereich("version").Feld("Updates").Texte().Distinct().Select(kb => new Angabe($"Update {kb}, Build {g.Key}", "Updates", "installiert")), "fehlt");
        return new(alle.Length, gleich, anders, luecken);

        void Vergleiche(SystemDaten[] beteiligte, string bereich, Func<SystemDaten, IEnumerable<Angabe>> lesen, string fehlt)
        {
            if (beteiligte.Length < 2) return;
            var werte = beteiligte.Select(w => (Worker: w, Angaben: lesen(w).GroupBy(a => a.Merkmal, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => string.Join(", ", g.Select(a => a.Text).Distinct().Order(StringComparer.OrdinalIgnoreCase)), StringComparer.OrdinalIgnoreCase))).ToArray();
            foreach (var a in beteiligte.SelectMany(lesen).DistinctBy(a => a.Merkmal, StringComparer.OrdinalIgnoreCase))
            {
                var bekannt = werte.Where(w => w.Angaben.ContainsKey(a.Merkmal) || !Unbekannt(w.Worker, bereich, a.Feld))
                    .Select(w => (w.Angaben.GetValueOrDefault(a.Merkmal, fehlt), w.Worker.System)).Gruppiert();
                if (bekannt.Sum(w => w.Worker.Count) < 2) continue;
                if (bekannt.Count == 1) { gleich++; continue; }
                var eindeutig = bekannt[0].Worker.Count > bekannt[1].Worker.Count;
                anders.Add(new(a.Merkmal, eindeutig ? bekannt[0] : null, eindeutig ? [.. bekannt.Skip(1)] : bekannt));
            }
        }
    }

    /// <summary>Der Wert fehlt, aber der Sammler konnte ihn vielleicht nicht sehen.</summary>
    private static bool Unbekannt(SystemDaten w, string bereich, string feld) =>
        w.Verborgen(bereich, feld) || w.Bereiche[bereich] is { Status: Bereichsstand.Teilweise, NichtLesbar.Count: 0 };

    private static string Fehlt(string bereich) => bereich == "version" ? "nicht installiert" : "nicht gesetzt";

    private static IEnumerable<Angabe> Angaben(SystemDaten w, string bereich)
    {
        var daten = w.Bereich(bereich);
        if (bereich == Zustand.Bereich)
        {
            // Platz, Uhr und Neustart ändern sich laufend. Nur die Ausstattung sagt etwas über die Einrichtung.
            if (Zustand.ArbeitsspeicherGB(w) is { } gb) yield return new(Arbeitsspeicher, "ArbeitsspeicherMB", $"{gb} GB");
        }
        else if (bereich == "fslogix")
        {
            foreach (var schluessel in daten.Felder())
            {
                // Die Nummern der Konten gelten nur innerhalb eines Laufs
                if (schluessel.Name.Contains("\\Konto-", StringComparison.Ordinal)) continue;
                foreach (var p in ((JsonElement?)schluessel.Value).Felder())
                    yield return new($"FSLogix: {Kurz(schluessel.Name)}\\{p.Name}", $"{schluessel.Name}/{p.Name}", Anzeige(p.Value));
            }
        }
        else if (bereich == "defender")
        {
            var e = daten.Feld("Einstellungen");
            string[] ids = [.. e.Feld("AttackSurfaceReductionRules_Ids").Texte()], stufen = [.. e.Feld("AttackSurfaceReductionRules_Actions").Texte()];
            var paare = ids.Length > 0 && ids.Length == stufen.Length;
            if (paare) yield return new("Defender: AttackSurfaceReductionRules", "Einstellungen/AttackSurfaceReductionRules_Ids", string.Join(", ", ids.Zip(stufen, (i, s) => $"{i}={s}").Order(StringComparer.OrdinalIgnoreCase)));
            foreach (var p in e.Felder())
                if (!paare || p.Name is not ("AttackSurfaceReductionRules_Ids" or "AttackSurfaceReductionRules_Actions")) yield return new($"Defender: {p.Name}", $"Einstellungen/{p.Name}", Anzeige(p.Value));
            // Stände und Zeiten ändern sich laufend. Nur Ja und Nein sagt etwas über die Einrichtung.
            foreach (var p in daten.Feld("Zustand").Felder().Where(p => p.Value.ValueKind is JsonValueKind.True or JsonValueKind.False))
                yield return new($"Defender: {p.Name}", $"Zustand/{p.Name}", Anzeige(p.Value));
        }
        else
        {
            var win = daten.Feld("Windows");
            if ($"{win.Feld("ProductName").Text()}, {win.Feld("Build").Text().Replace("10.0.", "", StringComparison.Ordinal)}".Trim(',', ' ') is { Length: > 0 } windows) yield return new("Windows", "Windows", windows);
            foreach (var p in daten.Feld("Office").Felder().Where(p => p.Value.ValueKind != JsonValueKind.Null)) yield return new($"Office: {p.Name}", $"Office/{p.Name}", Anzeige(p.Value));
            foreach (var p in daten.Feld("Programme").Liste())
            {
                var (name, version) = (p.Text("Name"), p.Text("Version"));
                if (version.Length > 0 && name.EndsWith(version, StringComparison.Ordinal) && name[..^version.Length].TrimEnd(' ', '-') is { Length: > 0 } kurz) name = kurz;
                if (name.Length > 0) yield return new(name + (p.Text("Bit32") == "true" ? " (32 Bit)" : ""), "Programme", version.Length > 0 ? version : "ohne Version");
            }
        }
    }

    private static string Kurz(string schluessel) => schluessel.Replace(@"HKLM\SOFTWARE\Policies\FSLogix", "Richtlinie", StringComparison.OrdinalIgnoreCase).Replace(@"HKLM\SOFTWARE\FSLogix\", "", StringComparison.OrdinalIgnoreCase);

    private static string Anzeige(JsonElement wert)
    {
        var text = string.Join(", ", ((JsonElement?)wert).Texte().Order(StringComparer.OrdinalIgnoreCase));
        return text.Length > 0 ? text : "leer";
    }
}
