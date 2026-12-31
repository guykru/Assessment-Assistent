using System.Text.Json;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using YamlDotNet.RepresentationModel;

namespace AssessmentAssistent.Tests;

/// <summary>
/// Was der Sammler fest liest, hat eine Regel oder einen begründeten Eintrag in listen/abdeckung.yaml. Schlägt ein Test hier fehl, fehlt ein Entscheid:
/// Regel schreiben, Regel anpassen oder begründen, warum es keine braucht. Ob eine Regel fachlich stimmt, prüft nur ein Mensch an der Quelle.
/// </summary>
public sealed class AbdeckungTests
{
    private sealed record Eintrag(string? Pfad, string? Ereignis, string[] Regeln, string? Grund)
    {
        public bool Deckt(string pfad) => Pfad is not null && Muster.Passt(Pfad.Replace("\\", "\\\\"), pfad);
    }

    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(Start.Programm.Ordner, "regeln"));
    private static readonly Eintrag[] Eintraege = Lies(File.ReadAllText(Path.Combine(Start.Programm.Ordner, "listen", "abdeckung.yaml")));

    /// <summary>Alles, was eine Regel direkt liest.</summary>
    private static readonly HashSet<string> Pfade = Satz.Regeln.Where(r => r.Pruefung is not null)
        .SelectMany(r => r.NurWenn.Append(r.Pruefung!).SelectMany(b => b.Pfade).Concat(r.Einzelheiten is { } e ? [e] : [])).ToHashSet(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Ereignisse = Satz.Regeln.Where(r => r.Ereignis is not null).SelectMany(r => r.Ereignis!.Ereignisse).Select(e => $"{e.Quelle}/{e.Id}").ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static Eintrag[] Lies(string yaml)
    {
        var strom = new YamlStream();
        strom.Load(new StringReader(yaml));
        return [.. ((YamlSequenceNode)((YamlMappingNode)strom.Documents[0].RootNode)["eintraege"]).Cast<YamlMappingNode>().Select(k =>
        {
            Assert.All(k.Children.Keys, f => Assert.Contains(f.ToString(), new[] { "pfad", "ereignis", "regeln", "grund" }));
            string? Text(string feld) => k.Children.TryGetValue(feld, out var w) ? w.ToString() : null;
            return new Eintrag(Text("pfad"), Text("ereignis"), k.Children.TryGetValue("regeln", out var r) ? [.. ((YamlSequenceNode)r).Select(x => x.ToString())] : [], Text("grund"));
        })];
    }

    private static string[] OhneEntscheid(IEnumerable<string> pfade) => [.. pfade.Where(p => !Pfade.Contains(p) && !Eintraege.Any(e => e.Deckt(p)))];

    [Fact]
    public void Jeder_Eintrag_ist_ein_Entscheid()
    {
        Assert.All(Eintraege, e =>
        {
            Assert.True(e.Pfad is null != e.Ereignis is null, "Genau eines von pfad und ereignis");
            Assert.True(e.Regeln.Length > 0 != !string.IsNullOrWhiteSpace(e.Grund), $"{e.Pfad ?? e.Ereignis}: genau eines von regeln und grund");
        });
        Assert.Empty(Eintraege.SelectMany(e => e.Regeln).Except(Satz.Regeln.Select(r => r.Id)));
        Assert.Equal(Eintraege.Length, Eintraege.Select(e => e.Pfad ?? e.Ereignis).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        // Gibt es inzwischen eine Regel dazu, gehört der Eintrag weg
        Assert.Empty(Eintraege.Where(e => e.Pfad is not null && Pfade.Contains(e.Pfad)).Select(e => e.Pfad));
        Assert.Empty(Eintraege.Where(e => e.Ereignis is not null && Ereignisse.Contains(e.Ereignis)).Select(e => e.Ereignis));
    }

    [Fact]
    public void Ein_neuer_Wert_faellt_auf() =>
        Assert.Equal(["entra/Neues", "neuer-bereich/Wert"], OhneEntscheid(["entra/Neues", "entra/Sms", "defender/Zustand/AMRunningMode", "neuer-bereich/Wert"]));

    [SammlerZipsFact]
    [Trait("Category", "Sammlervertrag")]
    public void Alles_was_der_Sammler_liest_hat_einen_Entscheid()
    {
        var systeme = new[] { "worker.zip", "Zentral.zip", "verwaltungsserver.zip", "entra.zip" }.SelectMany(name =>
        {
            using var s = File.OpenRead(Path.Combine(SammlerZipsFactAttribute.Ordner!, name));
            return SammlerZip.Lesen(s).Systeme;
        }).ToArray();
        var pfade = systeme.SelectMany(s => s.Daten).SelectMany(d => Blaetter(d.Value, d.Key)).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToArray();
        Assert.True(pfade.Length > 100);
        Assert.Empty(OhneEntscheid(pfade));

        var ereignisse = systeme.Where(s => s.Daten.ContainsKey("ereignis")).SelectMany(s => Regeln.Ereignisse.Liste(s.Daten["ereignis"], "Quellen"))
            .SelectMany(q => Regeln.Ereignisse.Liste(q, "Ids").Select(id => $"{Regeln.Ereignisse.Text(q, "Quelle")}/{id}")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.True(ereignisse.Count > 40);
        Assert.Empty(ereignisse.Where(e => !Ereignisse.Contains(e) && !Eintraege.Any(x => e.Equals(x.Ereignis, StringComparison.OrdinalIgnoreCase))));

        // Veraltet: Der Sammler liest es nicht mehr. Defender und FSLogix liefern je nach Version andere Namen, die Attrappen kennen nur wenige
        Assert.Empty(Eintraege.Where(e => e.Ereignis is not null && !ereignisse.Contains(e.Ereignis)).Select(e => e.Ereignis));
        Assert.Empty(Eintraege.Where(e => e.Pfad is { } p && !p.StartsWith("defender/", StringComparison.Ordinal) && !p.StartsWith("fslogix/", StringComparison.Ordinal) && !pfade.Any(e.Deckt)).Select(e => e.Pfad));
    }

    private static IEnumerable<string> Blaetter(JsonElement e, string pfad) => e.ValueKind switch
    {
        JsonValueKind.Object => e.EnumerateObject().SelectMany(p => Blaetter(p.Value, $"{pfad}/{p.Name}")),
        JsonValueKind.Array => e.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object).SelectMany(x => Blaetter(x, pfad)).Append(pfad),
        _ => [pfad],
    };
}
